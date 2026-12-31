import asyncio
import json
import os
import subprocess
import time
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
    Freeze,
    Observe,
    SendError,
    SendRaw,
    Silence,
    Step,
)

PROBE = Path(__file__).parent / "Probe"
SCREENSHOT_SIZE = (8, 6)
FAILED_TASK = "Main-ReparoTask_2"
PROBE_ACTIONS = {"refuse", "lose_session", "take_two_seconds"}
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
    probe: dict[str, str] | None = None,
) -> ProbeRun:
    limits = [str(connect_attempts), str(silence_timeout)]
    if deadline is not None:
        limits.append(str(deadline))
    settings = {"REPARO_BASE_URL": url, "REPARO_ROBOT_KEY": robot_key} | (probe or {})
    process = await asyncio.create_subprocess_exec(
        "dotnet",
        probe_dll,
        *limits,
        env=os.environ | settings,
        stdout=asyncio.subprocess.PIPE,
    )
    stdout, _ = await process.communicate()
    assert process.returncode is not None
    return ProbeRun(process.returncode, stdout.decode().splitlines())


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
        (Continue(FAILED_TASK, []), "completed", True),
        (Fail("The button is gone"), "recovery_failed", False),
        (Continue("Main-ReparoTask_9", []), "continuation_rejected", False),
        (Continue(FAILED_TASK, [0]), "continuation_rejected", False),
    ],
)
async def test_reparo_gets_the_payload_once_and_the_result_once(
    probe_dll: Path, answer: Step, outcome: str, success: bool
) -> None:
    async with FakeReparo([answer]) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key)

    assert run.outcome == outcome
    assert run.exit_code == (0 if success else 1)
    [payload] = reparo.payloads
    [logged] = payload["ui_log"]
    assert (
        logged["event_id"],
        logged["task_id"],
        logged["action_type"],
        logged["ui_group"],
    ) == (
        "1",
        "Main-ReparoTask_1",
        "click",
        "Pending",
    )
    assert (logged["previous_state"], logged["current_state"]) == (
        "Pending",
        "[Current state unavailable]",
    )
    errored = payload["errored_act"]
    assert (errored["event_id"], errored["task_id"], errored["action_type"]) == (
        "2",
        FAILED_TASK,
        "click",
    )
    assert [report.body for report in reparo.reports] == [{"success": success}]


async def test_reparo_sees_the_carried_variables_and_changes_them(
    probe_dll: Path,
) -> None:
    answer = Continue(
        FAILED_TASK, [], {"budget": 500, "rate": 1.2345678901234567890123}
    )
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
        Continue(FAILED_TASK, []),
    ]
    async with FakeReparo(script) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key)

    assert run.outcome == "completed"
    skipped = [
        line for line in run.lines if line.startswith("Warning") and "skipped" in line
    ]
    assert len(skipped) == 2


async def test_a_recovery_that_passes_its_deadline_is_aborted(probe_dll: Path) -> None:
    async with FakeReparo([Silence(30)]) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key, deadline=2)

    assert run.outcome == "recovery_unavailable/timeout"
    assert [abort["error_code"] for abort in reparo.aborts] == [
        "RecoveryDeadlineExceeded"
    ]
    assert reparo.reports == []


SLOW_ACTION = {
    "type": "action",
    "content": {"action_type": "take_two_seconds", "action_inputs": {}},
}


@pytest.mark.parametrize("asked_first", [[], [SendRaw(SLOW_ACTION)]])
async def test_a_server_that_answers_no_ping_ends_the_recovery(
    probe_dll: Path, asked_first: list[Step]
) -> None:
    async with FakeReparo([*asked_first, Freeze(30)]) as reparo:
        started = time.monotonic()
        run = await run_probe(
            probe_dll, reparo.url, reparo.robot_key, silence_timeout=1
        )
        took = time.monotonic() - started

    assert run.outcome == "recovery_unavailable/timeout"
    assert took < 10
    assert any("Reparo was silent for 1 s" in line for line in run.lines)


async def test_reparo_may_think_for_longer_than_the_silence_timeout(
    probe_dll: Path,
) -> None:
    script = [Silence(4), Continue(FAILED_TASK, [])]
    async with FakeReparo(script) as reparo:
        run = await run_probe(
            probe_dll, reparo.url, reparo.robot_key, silence_timeout=1
        )

    assert run.outcome == "completed"
    assert reparo.aborts == []


async def test_pings_are_answered_while_the_robot_observes_and_acts(
    probe_dll: Path,
) -> None:
    script = [Act("take_two_seconds"), Continue(FAILED_TASK, [])]
    async with FakeReparo(script, ping_interval=0.1, pong_timeout=0.8) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key)

    assert run.outcome == "completed"


@pytest.mark.parametrize(
    ("job", "code", "outcome"),
    [
        ({"PROBE_STOP_AFTER": "1"}, "JobStopped", "stopped"),
        ({"PROBE_KILL_AFTER": "1"}, "JobKilled", "killed"),
    ],
)
async def test_a_stop_or_a_kill_during_a_recovery_aborts_it(
    probe_dll: Path, job: dict[str, str], code: str, outcome: str
) -> None:
    async with FakeReparo([Silence(30)], ping_interval=0.2) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key, probe=job)

    assert run.outcome == outcome
    assert [abort["error_code"] for abort in reparo.aborts] == [code]
    assert reparo.reports == []


async def test_a_stop_before_reparo_has_the_failure_ends_the_recovery_without_connecting_again(
    probe_dll: Path,
) -> None:
    async with serving(answering(503)) as server:
        run = await run_probe(
            probe_dll, server.url, "key", probe={"PROBE_STOP_AFTER": "0.5"}
        )

    assert run.outcome == "stopped"
    assert server.asked == ["/recovery/robot_exception/ws"]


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


async def breaking_the_protocol_after_the_payload(
    request: web.Request,
) -> web.StreamResponse:
    ws = web.WebSocketResponse()
    _ = await ws.prepare(request)
    _ = await ws.receive()
    assert request.transport is not None
    text_frame_of_one_byte_that_is_not_utf8 = b"\x81\x01\xff"
    request.transport.write(text_frame_of_one_byte_that_is_not_utf8)
    _ = await ws.receive()
    return ws


async def test_a_broken_frame_is_not_taken_for_silence(probe_dll: Path) -> None:
    async with serving(breaking_the_protocol_after_the_payload) as server:
        run = await run_probe(probe_dll, server.url, "key")

    assert run.outcome == "recovery_unavailable"
    assert not any("Reparo was silent" in line for line in run.lines)


async def test_reparo_gets_the_ten_vision_actions_and_the_inputs_of_each(
    probe_dll: Path,
) -> None:
    async with FakeReparo([Continue(FAILED_TASK, [])]) as reparo:
        _ = await run_probe(probe_dll, reparo.url, reparo.robot_key)

    [payload] = reparo.payloads
    offered = {
        action["name"]: action["input_schema"]["required"]
        for action in payload["recovery_actions"]
    }
    assert {name: offered[name] for name in offered if name not in PROBE_ACTIONS} == {
        "click": ["point"],
        "double_click": ["point"],
        "right_click": ["point"],
        "hover": ["point"],
        "type_text": ["content"],
        "hotkey": ["key"],
        "key_down": ["key"],
        "key_up": ["key"],
        "scroll": ["direction", "point"],
        "drag": ["start", "end"],
    }


async def test_reparo_sees_the_screen_and_gets_a_reply_to_each_action(
    probe_dll: Path,
) -> None:
    script = [
        Observe(),
        Act("click", point={"x": 4, "y": 3}),
        Act("type_text", content="Señal ✓ 🚀\n"),
        Act("refuse"),
        Continue(FAILED_TASK, []),
    ]
    async with FakeReparo(script, expected_size=SCREENSHOT_SIZE) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key)

    assert run.outcome == "completed"
    assert [
        reply
        for reply in reparo.replies
        if isinstance(reply, dict) and "action_type" in reply
    ] == [
        {"success": True, "action_type": "click"},
        {"success": True, "action_type": "type_text"},
        {"success": False, "action_type": "refuse", "error": "the probe refuses it"},
    ]
    assert len(reparo.observations) == 4
    acted = [
        line.removeprefix("Acted ").split(" ", maxsplit=1)
        for line in run.lines
        if line.startswith("Acted ")
    ]
    assert [(name, json.loads(inputs)) for name, inputs in acted] == [
        ("click", {"point": {"x": 4, "y": 3}}),
        ("type_text", {"content": "Señal ✓ 🚀\n"}),
        ("refuse", {}),
    ]
    assert run.lines.count("Released") == 1


async def test_a_screen_that_cannot_be_captured_is_answered_with_text_alone(
    probe_dll: Path,
) -> None:
    script = [Observe(), Continue(FAILED_TASK, [])]
    blind = {"PROBE_TEXT": "The screen could not be captured.", "PROBE_BLIND": "1"}
    async with FakeReparo(script) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key, probe=blind)

    assert run.outcome == "completed"
    [observation] = reparo.observations
    assert (observation.text, observation.image) == (blind["PROBE_TEXT"], None)


async def test_a_recovery_logs_its_milestones_at_information_and_its_steps_at_trace(
    probe_dll: Path,
) -> None:
    script = [
        Act("type_text", content="Over budget"),
        Act("refuse"),
        Continue(FAILED_TASK, []),
    ]
    async with FakeReparo(script, expected_size=SCREENSHOT_SIZE) as reparo:
        run = await run_probe(probe_dll, reparo.url, reparo.robot_key)

    screenshot = (PROBE / "screenshot.jpg").stat().st_size
    assert [
        line.split(" (case_id=")[0] for line in run.lines if "[Reparo.recovery]" in line
    ] == [
        "Information [Reparo.recovery] UI failure handed to Reparo",
        "Verbose [Reparo.recovery] Connecting to Reparo (attempt 1 of 3)",
        "Information [Reparo.recovery] Connected to Reparo",
        f"Verbose [Reparo.recovery] Observation sent: a screenshot of {screenshot} bytes",
        "Verbose [Reparo.recovery] Recovery action type_text done, typed 11 characters",
        f"Verbose [Reparo.recovery] Observation sent: a screenshot of {screenshot} bytes",
        "Verbose [Reparo.recovery] Recovery action refuse refused",
        "Information [Reparo.recovery] Reparo recovered the UI: the run goes on at Task 'Confirm the approval'",
    ]


async def test_the_bridge_never_logs_a_secret_typed_text_a_value_or_the_payload(
    probe_dll: Path,
) -> None:
    typed = "typed-sentinel"
    shown = "shown-sentinel"
    script = [
        Act("type_text", content=typed),
        Act("click", point={"x": 4, "y": 3}),
        Continue(FAILED_TASK, []),
    ]
    async with FakeReparo(script, expected_size=SCREENSHOT_SIZE) as reparo:
        run = await run_probe(
            probe_dll, reparo.url, reparo.robot_key, probe={"PROBE_TEXT": shown}
        )

    [payload] = reparo.payloads
    bridge_lines = [
        line
        for line in run.lines
        if line.startswith(("Verbose ", "Information ", "Warning ", "Error "))
    ]
    never = [
        reparo.robot_key,
        typed,
        shown,
        "1.2345678901234567890123",
        "Pending",
        '"ui_log"',
    ]
    assert "ui_log" in payload
    assert {observation.text for observation in reparo.observations} == {shown}
    assert bridge_lines
    assert [line for line in bridge_lines if any(text in line for text in never)] == []


async def test_a_lost_session_aborts_the_recovery_and_the_run_ends_locally(
    probe_dll: Path,
) -> None:
    script = [Act("lose_session"), Continue(FAILED_TASK, [])]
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
