import asyncio
import json
from collections.abc import Callable
from dataclasses import dataclass
from datetime import UTC, datetime, timedelta
from functools import partial
from pathlib import Path
from xml.etree import ElementTree

import pytest
from conftest import RunProcess
from fake_reparo import Act, Continue, DeferredPoint, FakeReparo, Fail
from screen import centre_of, monitor_size

pytestmark = pytest.mark.e2e

WINDOW = "Spending requests"
WINDOW_SELECTOR = "<wnd app='spendapp.exe' title='Spending requests' />"
IDREF = "{http://schemas.microsoft.com/netfx/2010/xaml/activities/presentation}WorkflowViewState.IdRef"
BLOCKS = {
    "Main-ReparoProcess_1": "Approve a spending request",
    "Main-ReparoActivity_1": "Open the request",
    "Main-ReparoEvent_1": "Open request 104",
    "Main-ReparoActivity_2": "Approve the request",
    "Main-ReparoEvent_2": "Confirm the approval",
    "Main-ReparoEvent_3": "Read the remaining budget",
}


def xaml_blocks(model: str) -> dict[str, str]:
    return {
        element.attrib[IDREF]: element.attrib["DisplayName"]
        for element in ElementTree.fromstring(model).iter()
        if "Reparo.UiPathBridge.Activities;" in element.tag and IDREF in element.attrib
    }


@pytest.fixture(scope="module")
def approve(publish: Callable[[str], RunProcess], spend_app: Path) -> RunProcess:
    return partial(publish("spending_approval"), AppPath=str(spend_app))


@dataclass(frozen=True)
class Labelled(DeferredPoint):
    """The control in the spending app's window that shows `text`."""

    text: str


REPAIR = [
    Act("left_single", Labelled("Find an action")),
    Act("type", content="approve\n"),
    Continue("Main-ReparoEvent_2", [], {"attempts": 10}),
]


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
    async with SpendingReparo(REPAIR) as reparo:
        robot_environment(REPARO_BASE_URL=reparo.url, REPARO_ROBOT_KEY=reparo.robot_key)
        run = await asyncio.to_thread(approve, AppArguments="--changed-ui")

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {"RemainingBudget": 700, "ApprovalAttempts": 11}
    [payload] = reparo.payloads
    assert payload["variables"] == {"attempts": 0}
    assert xaml_blocks(payload["model"]) == BLOCKS
    assert [reply for reply in reparo.replies if not isinstance(reply, bytes)] == [
        {"success": True, "action_type": "left_single"},
        {"success": True, "action_type": "type"},
    ]
    assert [report.body for report in reparo.reports] == [{"success": True}]


async def test_a_run_from_studio_continues_with_the_workflow_file_as_the_model(
    run_in_studio: Callable[[str], RunProcess],
    spend_app: Path,
    robot_environment: Callable[..., None],
) -> None:
    approve = partial(run_in_studio("spending_approval"), AppPath=str(spend_app))
    async with SpendingReparo(REPAIR) as reparo:
        robot_environment(REPARO_BASE_URL=reparo.url, REPARO_ROBOT_KEY=reparo.robot_key)
        run = await asyncio.to_thread(approve, AppArguments="--changed-ui")

    assert run.returncode == 0, run.stdout
    [payload] = reparo.payloads
    assert xaml_blocks(payload["model"]) == BLOCKS
    assert [report.body for report in reparo.reports] == [{"success": True}]


async def test_reparo_gets_the_chosen_model_and_the_ui_log_up_to_the_failure(
    approve: RunProcess, robot_environment: Callable[..., None]
) -> None:
    started = datetime.now(UTC)
    async with SpendingReparo([Fail("the payload is all this test reads")]) as reparo:
        robot_environment(
            REPARO_BASE_URL=reparo.url,
            REPARO_ROBOT_KEY=reparo.robot_key,
            REPARO_MODEL_FORMAT="compact",
        )
        run = await asyncio.to_thread(approve, AppArguments="--changed-ui")

    assert run.returncode == 1
    [payload] = reparo.payloads
    assert payload["model"].startswith("process Approve a spending request\n")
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


@pytest.fixture(scope="module")
def approve_each(publish: Callable[[str], RunProcess], spend_app: Path) -> RunProcess:
    return partial(publish("spending_approvals"), AppPath=str(spend_app))


def test_the_robot_approves_what_the_budget_allows_and_rejects_the_rest(
    approve_each: RunProcess,
) -> None:
    run = approve_each(AppArguments="--list")

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {"RemainingBudget": 500}


async def test_reparo_continues_the_loop_at_the_next_request(
    approve_each: RunProcess, robot_environment: Callable[..., None]
) -> None:
    approves_it_and_goes_on = [
        Act("left_single", Labelled("Find an action")),
        Act("type", content="approve\n"),
        Act("left_single", Labelled("Approve")),
        Continue("Main-ReparoEvent_2", [2]),
    ]
    async with SpendingReparo(approves_it_and_goes_on) as reparo:
        robot_environment(REPARO_BASE_URL=reparo.url, REPARO_ROBOT_KEY=reparo.robot_key)
        run = await asyncio.to_thread(approve_each, AppArguments="--list --changed-ui")

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {"RemainingBudget": 500}
    [payload] = reparo.payloads
    assert payload["variables"] == {
        "requests": ["104", "105", "106"],
        "request": "105",
        "amount": 200,
        "budget": 700,
    }
    assert [logged["event_name"] for logged in payload["ui_log"]] == [
        "Read the pending requests",
        "Open the request #0",
        "Read the amount #0",
        "Read the remaining budget #0",
        "Confirm the approval #0",
        "Open the request #1",
        "Read the amount #1",
        "Read the remaining budget #1",
    ]
    assert payload["errored_act"]["event_name"] == "Confirm the approval #1"
    assert [report.body for report in reparo.reports] == [{"success": True}]
