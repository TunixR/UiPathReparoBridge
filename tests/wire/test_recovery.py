import asyncio
import os
import subprocess
import time
from collections.abc import AsyncIterator
from contextlib import asynccontextmanager
from dataclasses import dataclass
from pathlib import Path

import pytest
from aiohttp import web
from fake_reparo import (
    Close,
    Continue,
    Fail,
    FakeReparo,
    SendError,
    SendRaw,
    Silence,
    Step,
)

PROBE = Path(__file__).parent / "Probe"
FAILED_EVENT = "Main-ReparoEvent_1"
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
    deadline: float = 600,
) -> ProbeRun:
    limits = (str(connect_attempts), str(silence_timeout), str(deadline))
    settings = {"REPARO_BASE_URL": url, "REPARO_ROBOT_KEY": robot_key}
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


@dataclass
class RefusingServer:
    url: str
    asked: list[str]


@asynccontextmanager
async def answering_every_request_with(status: int) -> AsyncIterator[RefusingServer]:
    """A server that refuses every WebSocket handshake with `status`."""
    server = RefusingServer(url="", asked=[])

    async def refuse(request: web.Request) -> web.Response:
        server.asked.append(request.path)
        return web.Response(status=status)

    app = web.Application()
    _ = app.router.add_route("*", "/{path:.*}", refuse)
    runner = web.AppRunner(app)
    await runner.setup()
    await web.TCPSite(runner, "127.0.0.1", 0).start()
    host, port = runner.addresses[0][:2]
    server.url = f"http://{host}:{port}"
    try:
        yield server
    finally:
        await runner.cleanup()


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
    assert not [line for line in run.lines if "skipped" in line]
    assert run.exit_code == (0 if success else 1)
    assert len(reparo.payloads) == 1
    assert [report.body for report in reparo.reports] == [{"success": success}]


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


async def test_a_key_rejected_after_the_handshake_is_never_retried(
    probe_dll: Path,
) -> None:
    async with FakeReparo([Continue(FAILED_EVENT, [])]) as reparo:
        run = await run_probe(probe_dll, reparo.url, "not the key")

    assert run.outcome == "local"
    assert not [line for line in run.lines if "retrying" in line]
    assert reparo.payloads == []


async def test_a_key_rejected_on_the_handshake_is_never_retried(
    probe_dll: Path,
) -> None:
    async with answering_every_request_with(403) as server:
        run = await run_probe(probe_dll, server.url, "not the key")

    assert run.outcome == "local"
    assert server.asked == ["/recovery/robot_exception/ws"]


async def test_connecting_backs_off_between_attempts_then_gives_up(
    probe_dll: Path,
) -> None:
    async with answering_every_request_with(503) as server:
        started = time.monotonic()
        run = await run_probe(probe_dll, server.url, "key")
        took = time.monotonic() - started

    assert run.outcome == "recovery_unavailable"
    assert len(server.asked) == 3
    assert took >= 1 + 2
