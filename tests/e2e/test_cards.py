import asyncio
import json
import subprocess
from collections.abc import Awaitable, Callable, Iterator
from functools import partial
from pathlib import Path

import pytest
from conftest import RunProcess
from fake_reparo import Act, Continue
from spending_reparo import APPROVES_ITSELF, BRINGS_APPROVE_BACK, SpendingReparo

pytestmark = pytest.mark.e2e

type Recovered = tuple[subprocess.CompletedProcess[str], SpendingReparo]


@pytest.fixture(scope="module")
def approve(publish: Callable[[str], RunProcess], spend_app: Path) -> RunProcess:
    return partial(publish("cards"), AppPath=str(spend_app))


@pytest.fixture
def recover(
    approve: RunProcess, robot_environment: Callable[..., None]
) -> Callable[..., Awaitable[Recovered]]:
    """Runs a workflow whose one failure Reparo answers with `repair`, and then the Continuation."""

    async def recover(
        workflow: str, repair: list[Act], task: str, *passes: int
    ) -> Recovered:
        goes_on = Continue(f"{workflow}-{task}", list(passes))
        async with SpendingReparo([*repair, goes_on]) as reparo:
            robot_environment(
                REPARO_BASE_URL=reparo.url, REPARO_ROBOT_KEY=reparo.robot_key
            )
            run = await asyncio.to_thread(approve, entry=f"{workflow}.xaml")
        return run, reparo

    return recover


@pytest.fixture
def closes_the_application() -> Iterator[None]:
    yield
    subprocess.run(("taskkill", "/f", "/im", "SpendApp.exe"), check=False)


@pytest.mark.parametrize(
    ("repair", "task", "rest"),
    [
        (BRINGS_APPROVE_BACK, "ReparoTask_3", "approve left report"),
        (APPROVES_ITSELF, "ReparoTask_4", "left report"),
        (APPROVES_ITSELF, "ReparoTask_5", "report"),
    ],
    ids=["the-failed-task", "the-same-activity", "a-later-activity"],
)
async def test_the_run_goes_on_in_the_card_with_the_application_still_open(
    recover: Callable[..., Awaitable[Recovered]],
    repair: list[Act],
    task: str,
    rest: str,
) -> None:
    run, reparo = await recover("OpensTheApp", repair, task)

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {
        "EventsRun": f"open budget {rest}",
        "AppProcess": reparo.app_process,
    }
    assert [report.body for report in reparo.reports] == [{"success": True}]


async def test_a_jump_back_in_a_card_that_opened_the_application_loses_the_repair(
    recover: Callable[..., Awaitable[Recovered]],
) -> None:
    run, reparo = await recover("OpensTheApp", BRINGS_APPROVE_BACK, "ReparoTask_2")

    assert run.returncode == 1
    assert "Click 'Approve'" in run.stderr
    assert "NodeNotFoundException" in run.stderr
    assert [report.body for report in reparo.reports] == [{"success": False}]


@pytest.mark.usefixtures("closes_the_application")
async def test_a_jump_back_in_a_card_that_only_attaches_keeps_the_application_open(
    recover: Callable[..., Awaitable[Recovered]],
) -> None:
    run, reparo = await recover(
        "AttachesToTheApp", BRINGS_APPROVE_BACK, "ReparoTask_2"
    )

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {
        "EventsRun": "open budget budget approve left report",
        "AppProcess": reparo.app_process,
    }


@pytest.mark.parametrize(
    ("task", "request_pass", "rest"),
    [("ReparoTask_4", 1, "left105 "), ("ReparoTask_1", 2, "")],
    ids=["the-outer-card", "the-next-pass"],
)
async def test_nested_cards_in_a_loop_continue_at_the_task_and_pass_reparo_names(
    recover: Callable[..., Awaitable[Recovered]],
    task: str,
    request_pass: int,
    rest: str,
) -> None:
    run, _ = await recover("NestedCards", APPROVES_ITSELF, task, request_pass)

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {
        "EventsRun": "limit104 open104 approve104 left104 limit105 open105 "
        f"{rest}limit106 open106 approve106 left106"
    }
