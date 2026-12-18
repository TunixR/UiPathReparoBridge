import asyncio
import json
import os
import subprocess
import time
import uuid
from collections.abc import AsyncIterator, Awaitable, Callable
from contextlib import asynccontextmanager
from dataclasses import dataclass
from pathlib import Path

import pytest
from aiohttp import web
from fake_reparo import (
    Act,
    Close,
    Continue,
    Fail,
    FakeReparo,
    Observe,
    SendError,
    SendRaw,
    Silence,
    Step,
)

PROBE = Path(__file__).parent / "Probe"
SCREENSHOT_SIZE = (8, 6)
FAILED_EVENT = "Main-ReparoEvent_2"
OUTCOME_LINE = "[Reparo.run] The run ended: "


@dataclass(frozen=True)
class ProbeRun:
    exit_code: int
    lines: list[str]

    @property
    def outcome(self) -> str:
        [line] = [line for line in self.lines if OUTCOME_LINE in line]
        return line.split(OUTCOME_LINE)[1].split(" ")[0]


@pytest.fixture(scope="session")
def probe_dll(tmp_path_factory: pytest.TempPathFactory) -> Path:
    out = tmp_path_factory.mktemp("probe")
    _ = subprocess.run(
        ("dotnet", "build", PROBE, "-o", out), check=True, capture_output=True
    )
    return out / "Probe.dll"


async def run_probe(
    probe_dll: Path,
    url: str,
    robot_key: str,
    *,
    connect_attempts: int = 3,
    silence_timeout: float = 120,
    deadline: float | None = None,
    eval_agent_id: str | None = None,
) -> ProbeRun:
    limits = [str(connect_attempts), str(silence_timeout)]
    if deadline is not None:
        limits.append(str(deadline))
    settings = {"REPARO_BASE_URL": url, "REPARO_ROBOT_KEY": robot_key}
    if eval_agent_id is not None:
        settings["REPARO_EVAL_AGENT_ID"] = eval_agent_id
    probe = await asyncio.create_subprocess_exec(
        "dotnet",
        probe_dll,
        *limits,
        env=os.environ | settings,
        stdout=asyncio.subprocess.PIPE,
    )
    stdout, _ = await probe.communicate()
    assert probe.returncode is not None
    return ProbeRun(probe.returncode, stdout.decode().splitlines())


@dataclass(frozen=True)
class StandInServer:
    url: str
    asked: list[str]


type Handler = Callable[[web.Request], Awaitable[web.StreamResponse]]


@asynccontextmanager
async def serving(handler: Handler) -> AsyncIterator[StandInServer]:
    asked: list[str] = []

    async def record(request: web.Request) -> web.StreamResponse:
        asked.append(request.path)
        return await handler(request)

    app = web.Application()
    _ = app.router.add_route("*", "/{path:.*}", record)
    runner = web.AppRunner(app, shutdown_timeout=0.5)
    await runner.setup()
    await web.TCPSite(runner, "127.0.0.1", 0).start()
    host, port = runner.addresses[0][:2]
    try:
        yield StandInServer(f"http://{host}:{port}", asked)
    finally:
        await runner.cleanup()


def answering(status: int) -> Handler:
    async def answer(_request: web.Request) -> web.StreamResponse:
        return web.Response(status=status)

    return answer


async def never_answering(_request: web.Request) -> web.StreamResponse:
    await asyncio.sleep(3600)
    return web.Response()


async def dropping_after_the_payload(request: web.Request) -> web.StreamResponse:
    ws = web.WebSocketResponse()
    _ = await ws.prepare(request)
    _ = await ws.receive()
    assert request.transport is not None
    request.transport.close()
    return ws


@pytest.mark.parametrize(
    ("answer", "outcome", "success"),
    [
        (Continue(FAILED_EVENT, []), "completed", True),
        (Fail("The button is gone"), "recovery_failed", False),
        (Continue("Main-ReparoEvent_9", []), "continuation_rejected", False),
        (Continue(FAILED_EVENT, [0]), "continuation_rejected", False),
    ],
)
async def test_reparo_gets_the_payload_once_and_the_result_once(
    probe_dll: Path, answer: Step, outcome: str, success: bool
) -> None:
    async with FakeReparo([SendRaw({"type": "ping"}), answer]) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key)

    assert run.outcome == outcome
    assert not any("skipped" in line for line in run.lines)
    assert run.exit_code == (0 if success else 1)
    [payload] = reparo.payloads
    [logged] = payload["ui_log"]
    assert (logged["event_id"], logged["action_type"], logged["ui_group"]) == ("1", "click", "Pending")
    assert (logged["previous_state"], logged["current_state"]) == ("Pending", "[Current state unavailable]")
    assert (payload["errored_act"]["event_id"], payload["errored_act"]["action_type"]) == ("2", "click")
    assert [report.body for report in reparo.reports] == [{"success": success}]


async def test_reparo_sees_the_carried_variables_and_changes_them(
    probe_dll: Path,
) -> None:
    answer = Continue(FAILED_EVENT, [], {"budget": 500, "rate": 1.2345678901234567890123})
    async with FakeReparo([answer]) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key)

    assert run.outcome == "completed"
    [payload] = reparo.payloads
    assert payload["variables"] == {"budget": 400, "rate": 1.2345678901234567890123}
    assert [line for line in run.lines if line.startswith("Resumed ")] == [
        "Resumed budget 500",
        "Resumed rate 1.2345678901234567890123",
        "Resumed password System.Security.SecureString",
    ]


@pytest.mark.parametrize(
    ("script", "outcome"),
    [
        ([Close()], "recovery_unavailable"),
        ([SendError("INTERNAL_ERROR")], "recovery_unavailable"),
        (
            [SendError("INVALID_RECOVERY_PAYLOAD")],
            "recovery_unavailable/payload_rejected",
        ),
        (
            [SendError("UNSUPPORTED_CONTRACT_VERSION")],
            "recovery_unavailable/payload_rejected",
        ),
        (
            [SendRaw({"type": "done", "id": "1", "content": {"success": True}})],
            "recovery_unavailable",
        ),
    ],
)
async def test_a_recovery_that_ends_without_a_usable_done_is_never_tried_again(
    probe_dll: Path, script: list[Step], outcome: str
) -> None:
    async with FakeReparo(script) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key)

    assert run.outcome == outcome
    assert run.exit_code == 1
    assert len(reparo.payloads) == 1
    assert reparo.reports == []


async def test_a_message_the_bridge_does_not_know_is_skipped(probe_dll: Path) -> None:
    script = [
        SendRaw({"type": "news"}),
        SendRaw("not JSON"),
        Continue(FAILED_EVENT, []),
    ]
    async with FakeReparo(script) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key)

    assert run.outcome == "completed"
    skipped = [
        line for line in run.lines if line.startswith("Warning") and "skipped" in line
    ]
    assert len(skipped) == 2


@pytest.mark.parametrize(
    ("ping_interval", "code"),
    [(60.0, "RecoverySilenceTimeout"), (0.2, "RecoveryDeadlineExceeded")],
)
async def test_a_recovery_that_takes_too_long_is_aborted(
    probe_dll: Path, ping_interval: float, code: str
) -> None:
    async with FakeReparo([Silence(30)], ping_interval=ping_interval) as reparo:
        run = await run_probe(
            probe_dll, reparo.url, reparo.robot_key, silence_timeout=1, deadline=2
        )

    assert run.outcome == "recovery_unavailable/timeout"
    assert [abort["error_code"] for abort in reparo.aborts] == [code]
    assert reparo.reports == []


async def test_without_a_deadline_only_silence_ends_a_recovery(
    probe_dll: Path,
) -> None:
    script = [Silence(3), Continue(FAILED_EVENT, [])]
    async with FakeReparo(script, ping_interval=0.2) as reparo:
        run = await run_probe(
            probe_dll, reparo.url, reparo.robot_key, silence_timeout=1
        )

    assert run.outcome == "completed"
    assert reparo.aborts == []


async def test_a_key_rejected_on_the_handshake_is_never_retried(
    probe_dll: Path,
) -> None:
    async with serving(answering(403)) as server:
        run = await run_probe(probe_dll, server.url, "not the key")

    assert run.outcome == "local"
    assert server.asked == ["/recovery/robot_exception/ws"]


async def test_connecting_backs_off_between_attempts_then_gives_up(
    probe_dll: Path,
) -> None:
    async with serving(answering(503)) as server:
        started = time.monotonic()
        run = await run_probe(probe_dll, server.url, "key")
        took = time.monotonic() - started

    assert run.outcome == "recovery_unavailable"
    assert len(server.asked) == 3
    assert took >= 1 + 2


async def test_a_handshake_that_never_answers_counts_as_a_failed_attempt(
    probe_dll: Path,
) -> None:
    async with serving(never_answering) as server:
        run = await run_probe(
            probe_dll, server.url, "key", connect_attempts=2, silence_timeout=1
        )

    assert run.outcome == "recovery_unavailable"
    assert len(server.asked) == 2


async def test_a_connection_dropped_after_the_payload_is_never_opened_again(
    probe_dll: Path,
) -> None:
    async with serving(dropping_after_the_payload) as server:
        run = await run_probe(probe_dll, server.url, "key")

    assert run.outcome == "recovery_unavailable"
    assert any("Reparo dropped the connection" in line for line in run.lines)
    assert server.asked == ["/recovery/robot_exception/ws"]


async def test_reparo_sees_the_screen_and_gets_a_reply_to_each_action(
    probe_dll: Path,
) -> None:
    script = [
        Observe(),
        Act("left_single", [0.5, 0.5]),
        Act("type", content="Señal ✓ 🚀\n"),
        Act("refuse"),
        Continue(FAILED_EVENT, []),
    ]
    async with FakeReparo(script, expected_size=SCREENSHOT_SIZE) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key)

    assert run.outcome == "completed"
    assert [reply for reply in reparo.replies if not isinstance(reply, bytes)] == [
        {"success": True, "action_type": "left_single"},
        {"success": True, "action_type": "type"},
        {"success": False, "action_type": "refuse", "error": "the probe refuses it"},
    ]
    assert sum(isinstance(reply, bytes) for reply in reparo.replies) == 4
    typed = [line for line in run.lines if line.startswith("Acted type ")]
    assert [json.loads(line.removeprefix("Acted type ")) for line in typed] == [
        {"content": "Señal ✓ 🚀\n"}
    ]
    assert run.lines.count("Released") == 1


async def test_a_lost_session_aborts_the_recovery_and_the_run_ends_locally(
    probe_dll: Path,
) -> None:
    script = [Act("lose_session"), Continue(FAILED_EVENT, [])]
    async with FakeReparo(script, expected_size=SCREENSHOT_SIZE) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key)

    assert run.outcome == "local"
    assert run.exit_code == 1
    assert reparo.aborts == [
        {
            "type": "abort",
            "error_code": "EnvironmentFailure",
            "error_description": "the screen is locked or on a secure desktop",
        }
    ]
    assert reparo.reports == []
    assert run.lines.count("Released") == 1


async def test_an_eval_result_from_the_chosen_agent_continues_the_run(
    probe_dll: Path,
) -> None:
    exception_id = str(uuid.uuid4())
    eval_result = {
        "type": "eval_result",
        "content": {
            "success": True,
            "process_finished": False,
            "continue_from_model_event_id": FAILED_EVENT,
            "loop_iteration": [],
            "variables": {},
        },
        "exception_id": exception_id,
        "request_id": "r-1",
    }
    async with FakeReparo([SendRaw(eval_result)]) as reparo:
        run = await run_probe(
            probe_dll, reparo.url, reparo.robot_key, eval_agent_id=reparo.agent_id
        )

    assert run.outcome == "completed"
    assert f"after Recovery {exception_id} " in next(
        line for line in run.lines if OUTCOME_LINE in line
    )
    [payload] = reparo.payloads
    assert payload["recovery_task"] == "Approve the request"


async def test_an_unknown_agent_id_ends_the_run_local(probe_dll: Path) -> None:
    async with FakeReparo([Continue(FAILED_EVENT, [])]) as reparo:
        run = await run_probe(
            probe_dll, reparo.url, reparo.robot_key, eval_agent_id=str(uuid.uuid4())
        )

    assert run.outcome == "local"
    assert reparo.payloads == []


async def test_an_eval_validation_error_ends_the_run_payload_rejected(
    probe_dll: Path,
) -> None:
    script = [SendError("VALIDATION_ERROR", "recovery_task must be a non-empty string")]
    async with FakeReparo(script) as reparo:
        run = await run_probe(
            probe_dll, reparo.url, reparo.robot_key, eval_agent_id=reparo.agent_id
        )

    assert run.outcome == "recovery_unavailable/payload_rejected"
