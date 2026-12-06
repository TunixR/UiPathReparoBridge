import asyncio
import json
from collections.abc import Callable
from dataclasses import dataclass
from functools import partial

import pytest
from conftest import E2E, RunProcess, run_checked
from fake_reparo import Act, Continue, DeferredPoint, FakeReparo
from screen import centre_of, monitor_size

pytestmark = pytest.mark.e2e

WINDOW = "Spending requests"


@pytest.fixture(scope="module")
def approve(
    publish: Callable[[str], RunProcess], tmp_path_factory: pytest.TempPathFactory
) -> RunProcess:
    app = tmp_path_factory.mktemp("app")
    run_checked("dotnet", "build", E2E / "SpendApp", "-o", app)
    return partial(publish("spending_approval"), AppPath=str(app / "SpendApp.exe"))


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
    assert json.loads(run.stdout) == {"RemainingBudget": 700}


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
        Continue("Main-ReparoEvent_2", []),
    ]
    async with SpendingReparo(script) as reparo:
        robot_environment(REPARO_BASE_URL=reparo.url, REPARO_ROBOT_KEY=reparo.robot_key)
        run = await asyncio.to_thread(approve, AppArguments="--changed-ui")

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {"RemainingBudget": 700}
    assert [reply for reply in reparo.replies if not isinstance(reply, bytes)] == [
        {"success": True, "action_type": "left_single"},
        {"success": True, "action_type": "type"},
    ]
    assert [report.body for report in reparo.reports] == [{"success": True}]
