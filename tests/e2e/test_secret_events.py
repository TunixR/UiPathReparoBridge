import asyncio
import json
import subprocess
from collections.abc import Callable
from functools import partial
from pathlib import Path

import pytest
from conftest import RunProcess
from fake_reparo import Continue
from spending_reparo import BRINGS_APPROVE_BACK, SpendingReparo

pytestmark = pytest.mark.e2e

PIN = "made-up-pin-7315"


@pytest.fixture(scope="module")
def sign_in(publish: Callable[[str], RunProcess], spend_app: Path) -> RunProcess:
    return partial(
        publish("sign_in"),
        AppPath=str(spend_app),
        PinAsset="ReparoE2EPin",
        PinFolder="Shared",
    )


async def test_the_robot_types_the_pin_and_reparo_never_gets_it(
    sign_in: RunProcess, robot_environment: Callable[..., None]
) -> None:
    repair = [*BRINGS_APPROVE_BACK, Continue("Main-ReparoEvent_4", [])]
    async with SpendingReparo(repair) as reparo:
        robot_environment(REPARO_BASE_URL=reparo.url, REPARO_ROBOT_KEY=reparo.robot_key)
        run = await asyncio.to_thread(sign_in, AppArguments="--pin --changed-ui")

    assert run.returncode == 0, run.stderr
    [payload] = reparo.payloads
    assert PIN not in json.dumps(payload)
    typed = payload["ui_log"][0]
    assert typed["event_name"] == "Enter the PIN"
    assert [typed[field] for field in ("input", "previous_state", "current_state")] == ["***"] * 3


@pytest.fixture
def analyzer_errors(uipath: dict[str, Path]) -> Callable[[Path], list[str]]:
    def analyzer_errors(project: Path) -> list[str]:
        studio = uipath["StudioDir"] / "UiPath.Studio.CommandLine.exe"
        command = (studio, "analyze", "-p", project)
        output = subprocess.run(command, check=False, capture_output=True, text=True).stdout
        # A flat object between two "#json" marks: each finding's fields, with the finding's GUID before each name.
        findings = json.loads(output.split("#json")[1])
        severities = {key: value for key, value in findings.items() if key.endswith("-ErrorSeverity")}
        errors = [key for key, severity in severities.items() if severity == "Error"]
        return [findings[key.replace("ErrorSeverity", "ErrorCode")] for key in errors]

    return analyzer_errors


def test_the_workflow_analyzer_allows_the_secret_only_in_the_event_that_types_it(
    project_file: Callable[[str], Path], analyzer_errors: Callable[[Path], list[str]]
) -> None:
    project = project_file("sign_in")
    assert analyzer_errors(project) == []

    main = project.parent / "Main.xaml"
    workflow = main.read_text("utf-8")
    pin = '<Variable x:TypeArguments="s:SecureString" Name="pin" />'
    on_process = f"<r:ReparoProcess.Variables>{pin}</r:ReparoProcess.Variables>"
    body = "<r:ReparoProcess.Body>"
    main.write_text(workflow.replace(pin, "").replace(body, on_process + body), "utf-8")
    assert set(analyzer_errors(project)) == {"ST-SEC-008"}
