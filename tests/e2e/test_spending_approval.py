import json
from collections.abc import Callable
from functools import partial

import pytest
from conftest import E2E, RunProcess, run_checked

pytestmark = pytest.mark.e2e


@pytest.fixture(scope="module")
def approve(
    publish: Callable[[str], RunProcess], tmp_path_factory: pytest.TempPathFactory
) -> RunProcess:
    app = tmp_path_factory.mktemp("app")
    run_checked("dotnet", "build", E2E / "SpendApp", "-o", app)
    return partial(publish("spending_approval"), AppPath=str(app / "SpendApp.exe"))


def test_the_robot_approves_the_request(approve: RunProcess) -> None:
    run = approve()

    assert run.returncode == 0, run.stderr
    assert json.loads(run.stdout) == {"RemainingBudget": 700}


def test_the_run_fails_when_the_ui_changes(approve: RunProcess) -> None:
    run = approve(AppArguments="--changed-ui")

    assert run.returncode == 1
    assert 'ReparoEvent "Confirm the approval"' in run.stderr
    assert "NodeNotFoundException" in run.stderr
