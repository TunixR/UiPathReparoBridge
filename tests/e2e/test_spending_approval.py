import asyncio
import json
from collections.abc import Callable
from dataclasses import dataclass
from datetime import UTC, datetime, timedelta
from functools import partial
from pathlib import Path

import pytest
from conftest import RunProcess
from fake_reparo import Act, Continue, DeferredPoint, FakeReparo, Fail
from screen import centre_of, monitor_size

pytestmark = pytest.mark.e2e

WINDOW = "Spending requests"
WINDOW_SELECTOR = "<wnd app='spendapp.exe' title='Spending requests' />"


@pytest.fixture(scope="module")
def approve(publish: Callable[[str], RunProcess], spend_app: Path) -> RunProcess:
    return partial(publish("spending_approval"), AppPath=str(spend_app))


@dataclass(frozen=True)
class Labelled(DeferredPoint):
    """The control in the spending app's window that shows `text`."""

    text: str


class SpendingReparo(FakeReparo):
    """Reads where things are off the spending app's window, as Reparo reads them off a screenshot."""

    def screenshot_size(self) -> tuple[int, int]:
        return monitor_size()

    async def locate(self, target: DeferredPoint) -> list[float]:
        assert isinstance(target, Labelled)
        return list(centre_of(WINDOW, target.text))


def test_the_robot_approves_the_request(approve: RunProcess) -> None:
    run = approve()

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {"RemainingBudget": 700, "ApprovalAttempts": 1}


def test_the_run_fails_when_the_ui_changes(approve: RunProcess) -> None:
    run = approve(AppArguments="--changed-ui")

    assert run.returncode == 1
    assert "Click 'Approve'" in run.stderr
    assert "NodeNotFoundException" in run.stderr


async def test_reparo_repairs_the_changed_ui_and_the_run_completes(
    approve: RunProcess, robot_environment: Callable[..., None]
) -> None:
    script = [
        Act("left_single", Labelled("Find an action")),
        Act("type", content="approve\n"),
        Continue("Main-ReparoEvent_2", [], {"attempts": 10}),
    ]
    async with SpendingReparo(script) as reparo:
        robot_environment(REPARO_BASE_URL=reparo.url, REPARO_ROBOT_KEY=reparo.robot_key)
        run = await asyncio.to_thread(approve, AppArguments="--changed-ui")

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {"RemainingBudget": 700, "ApprovalAttempts": 11}
    [payload] = reparo.payloads
    assert payload["variables"] == {"attempts": 0}
    assert [reply for reply in reparo.replies if not isinstance(reply, bytes)] == [
        {"success": True, "action_type": "left_single"},
        {"success": True, "action_type": "type"},
    ]
    assert [report.body for report in reparo.reports] == [{"success": True}]


async def test_reparo_gets_the_ui_log_of_the_run_up_to_its_failure(
    approve: RunProcess, robot_environment: Callable[..., None]
) -> None:
    started = datetime.now(UTC)
    async with SpendingReparo([Fail("the UI log is all this test reads")]) as reparo:
        robot_environment(REPARO_BASE_URL=reparo.url, REPARO_ROBOT_KEY=reparo.robot_key)
        run = await asyncio.to_thread(approve, AppArguments="--changed-ui")

    assert run.returncode == 1
    [payload] = reparo.payloads
    [opened] = payload["ui_log"]
    closed = datetime.fromisoformat(opened.pop("timestamp"))
    assert started - timedelta(seconds=1) <= closed <= datetime.now(UTC)
    assert opened == {
        "case_id": "1",
        "activity_id": "Main-ReparoActivity_1",
        "activity_name": "Open the request",
        "event_id": "1",
        "event_name": "Open request 104",
        "model_event_id": "Main-ReparoEvent_1",
        "action_type": "click",
        "application": WINDOW,
        "input": None,
        "ui_element_target": WINDOW_SELECTOR + "<wnd ctrlname='Openrequest104' />",
        "ui_group": "root",
        "previous_state": "Open request 104",
        "current_state": "Open request 104",
    }
    errored = payload["errored_act"]
    assert (errored["event_id"], errored["action_type"], errored["input"]) == ("2", "click", None)
    assert errored["application"] == WINDOW
