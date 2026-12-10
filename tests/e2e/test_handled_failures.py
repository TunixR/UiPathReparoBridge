import asyncio
import json
from collections.abc import Callable
from functools import partial
from pathlib import Path

import pytest
from conftest import RunProcess
from fake_reparo import FakeReparo

pytestmark = pytest.mark.e2e


@pytest.fixture(scope="module")
def handled(publish: Callable[[str], RunProcess], spend_app: Path) -> RunProcess:
    return partial(publish("handled_failures"), AppPath=str(spend_app))


@pytest.mark.parametrize(
    ("entry", "outputs"),
    [
        ("TryCatch.xaml", {"Caught": True}),
        ("RetryScope.xaml", {"RemainingBudget": 700}),
    ],
)
async def test_a_handler_in_the_event_resolves_a_failure_reparo_never_sees(
    handled: RunProcess,
    robot_environment: Callable[..., None],
    entry: str,
    outputs: dict[str, object],
) -> None:
    async with FakeReparo([]) as reparo:
        robot_environment(REPARO_BASE_URL=reparo.url, REPARO_ROBOT_KEY=reparo.robot_key)
        run = await asyncio.to_thread(handled, entry=entry)

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout or "{}") == outputs
    assert reparo.payloads == []


def test_the_global_exception_handler_never_runs_at_a_level_a_block_schedules(
    handled: RunProcess, robot_environment: Callable[..., None], tmp_path: Path
) -> None:
    log = tmp_path / "calls.txt"
    robot_environment(REPARO_E2E_GEH_LOG=str(log))
    calls = {}
    for entry in ("Plain", "Blocks", "PlainInCard", "BlocksInCard"):
        log.write_text("", "utf-8")
        run = handled(entry=f"{entry}.xaml")
        assert run.returncode == 1, run.stderr
        # Append Line writes a byte order mark into an empty file.
        calls[entry] = log.read_text("utf-8-sig").splitlines()

    # The handler runs at each level a UiPath parent schedules without a fault callback, so never at one a Bridge
    # block schedules. An Activity in the card's Sequence still gets a call.
    assert calls == {
        "Plain": [
            "Throw",
            "Fail here",
            "Fail",
            "Approve the request",
            "Approve a spending request",
        ],
        "Blocks": ["Throw", "Approve a spending request"],
        "PlainInCard": [
            "Throw",
            "Fail here",
            "Fail",
            "Approve the request",
            "Use SpendApp",
            "Approve a spending request",
        ],
        "BlocksInCard": ["Throw", "Approve the request", "Approve a spending request"],
    }
