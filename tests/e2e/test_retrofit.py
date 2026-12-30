import asyncio
import json
import re
from collections.abc import Callable
from functools import partial
from pathlib import Path

import pytest
from conftest import RunProcess
from fake_reparo import Continue
from spending_reparo import APPROVES_ITSELF, SpendingReparo

pytestmark = pytest.mark.e2e


@pytest.fixture(scope="module")
def approve_each(
    publish: Callable[..., RunProcess], add_blocks: Callable[[Path], str], spend_app: Path
) -> RunProcess:
    run = publish("approvals_without_blocks", change=add_blocks)
    return partial(run, AppPath=str(spend_app))


def test_a_retrofitted_process_still_does_its_work(approve_each: RunProcess) -> None:
    run = approve_each(AppArguments="--list")

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {"RemainingBudget": 500}


async def test_a_retrofitted_process_recovers_from_a_classic_click_that_fails_in_a_card(
    approve_each: RunProcess, robot_environment: Callable[..., None]
) -> None:
    approves_it_and_goes_on = [*APPROVES_ITSELF, Continue("Main-ReparoTask_3", [2])]
    async with SpendingReparo(approves_it_and_goes_on) as reparo:
        robot_environment(REPARO_BASE_URL=reparo.url, REPARO_ROBOT_KEY=reparo.robot_key)
        run = await asyncio.to_thread(approve_each, AppArguments="--list --changed-ui")

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {"RemainingBudget": 500}
    [payload] = reparo.payloads
    assert payload["errored_act"]["event_name"] == "Approve the request #1"
    assert payload["variables"] == {
        "pending": "104 105 106",
        "amount": 200,
        "budget": 700,
        "request": "105",
        "request_list": ["104", "105", "106"],
        "text": None,
    }
    assert [logged["event_name"] for logged in payload["ui_log"]] == [
        "Open the requests",
        "Set request_list (retrofit)",
        "Click 'Open request' #0",
        "Read the amount #0",
        "Read the remaining budget #0",
        "Approve the request #0",
        "Click 'Open request' #1",
        "Read the amount #1",
        "Read the remaining budget #1",
    ]
    assert [report.body for report in reparo.reports] == [{"success": True}]


def test_studio_marks_what_the_report_says_to_rebuild_and_nothing_else(
    project_file: Callable[[str], Path],
    add_blocks: Callable[[Path], str],
    studio: RunProcess,
) -> None:
    project = project_file("left_to_rebuild").parent
    report = add_blocks(project)

    validated = studio(project, "validate", "--min-severity", "error")

    message = json.loads(validated.stdout)["Data"]["message"]
    _, *errors = message.splitlines()
    marked = re.findall(r"RP-VAL-\d+: '(.+?)'", message)
    misplaced = [error for error in errors if "can only be placed inside a loop" in error]
    to_rebuild = re.findall(r"REBUILD [^']*'(.+?)'", report)
    assert len(to_rebuild) == 7
    assert sorted(marked) == sorted(to_rebuild)
    assert len(misplaced) == report.count("RP-RET-009")
    assert len(errors) == len(marked) + len(misplaced)
