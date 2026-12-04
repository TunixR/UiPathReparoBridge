import asyncio
import ctypes
import json
from collections.abc import Callable
from functools import partial

import pytest
from conftest import E2E, RunProcess, run_checked
from fake_reparo import Continue, FakeReparo

pytestmark = pytest.mark.e2e


@pytest.fixture(scope="module")
def approve(
    publish: Callable[[str], RunProcess], tmp_path_factory: pytest.TempPathFactory
) -> RunProcess:
    app = tmp_path_factory.mktemp("app")
    run_checked("dotnet", "build", E2E / "SpendApp", "-o", app)
    return partial(publish("spending_approval"), AppPath=str(app / "SpendApp.exe"))


async def open_the_menu_during_the_recovery(reparo: FakeReparo) -> None:
    await reparo.wait_for_payload()
    user32 = ctypes.windll.user32
    window = user32.FindWindowW(None, "Spending requests")
    page = user32.FindWindowExW(window, None, None, None)
    menu = user32.FindWindowExW(page, None, None, "Actions")
    bm_click = 0x00F5
    user32.PostMessageW(menu, bm_click, 0, 0)


def test_the_robot_approves_the_request(approve: RunProcess) -> None:
    run = approve()

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {"RemainingBudget": 700}


def test_the_run_fails_when_the_ui_changes(approve: RunProcess) -> None:
    run = approve(AppArguments="--changed-ui")

    assert run.returncode == 1
    assert "Click 'Approve'" in run.stderr
    assert "NodeNotFoundException" in run.stderr


async def test_the_failed_event_runs_again_after_a_recovery(
    approve: RunProcess, robot_environment: Callable[..., None]
) -> None:
    async with FakeReparo([Continue("Main-ReparoEvent_2", [])]) as reparo:
        robot_environment(REPARO_BASE_URL=reparo.url, REPARO_ROBOT_KEY=reparo.robot_key)
        menu = asyncio.create_task(open_the_menu_during_the_recovery(reparo))
        run = await asyncio.to_thread(approve, AppArguments="--changed-ui")
        menu.cancel()

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {"RemainingBudget": 700}
    assert [report.body for report in reparo.reports] == [{"success": True}]
