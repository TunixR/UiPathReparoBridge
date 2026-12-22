import asyncio
import os
import subprocess
from collections.abc import Awaitable, Callable
from pathlib import Path
from xml.etree import ElementTree

import pytest
from conftest import RunProcess
from fake_reparo import Continue, Fail, FakeReparo, Step

pytestmark = pytest.mark.e2e

BPMN = "{http://www.omg.org/spec/BPMN/20100524/MODEL}"

type Ran = tuple[subprocess.CompletedProcess[str], FakeReparo, list[str]]


@pytest.fixture
def robot_log() -> Callable[[], str]:
    """Reads what the Robot has added to its Execution logs since the test started."""
    folder = Path(os.path.expandvars(r"%LOCALAPPDATA%\UiPath\Logs"))
    before = {log: log.stat().st_size for log in folder.glob("*_Execution.log")}

    def robot_log() -> str:
        logs = sorted(folder.glob("*_Execution.log"))
        return "".join(
            log.read_bytes()[before.get(log, 0) :].decode("utf-8", "replace")
            for log in logs
        )

    return robot_log


@pytest.fixture(scope="module")
def expenses(publish: Callable[[str], RunProcess]) -> RunProcess:
    return publish("subprocesses")


@pytest.fixture
def file_expenses(
    expenses: RunProcess, robot_environment: Callable[..., None], tmp_path: Path
) -> Callable[..., Awaitable[Ran]]:
    """Runs a Subprocess whose file fails its first `failures` times, while Reparo answers with `script`."""

    async def file_expenses(
        script: list[Step], invoke: str, file: str = "", failures: int = 1
    ) -> Ran:
        steps = tmp_path / "steps.txt"
        async with FakeReparo(script) as reparo:
            robot_environment(
                REPARO_BASE_URL=reparo.url,
                REPARO_ROBOT_KEY=reparo.robot_key,
                REPARO_MODEL_FORMAT="bpmn",
            )
            run = await asyncio.to_thread(
                expenses,
                Invoice="INV-42",
                Invoke=invoke,
                File=file,
                Steps=str(steps),
                Failures=failures,
            )
        # Append Line writes a byte order mark into an empty file.
        return run, reparo, steps.read_text("utf-8-sig").splitlines()

    return file_expenses


async def test_a_file_without_a_process_runs_whole_again_when_reparo_names_its_subprocess(
    file_expenses: Callable[..., Awaitable[Ran]],
) -> None:
    run, reparo, steps = await file_expenses(
        [Continue("Main-ReparoSubprocess_1", [])], "written"
    )

    assert run.returncode == 0, run.stderr
    assert steps == ["signed in", "signed in", "went on"]
    [payload] = reparo.payloads
    failed = payload["errored_act"]
    assert failed["task_id"] == "Main-ReparoSubprocess_1"
    assert failed["action_type"] == "invoke_workflow_file"
    assert failed["input"] == "WithoutProcess.xaml"
    assert failed["error_code"] == "UiElementTimeout"
    calls = ElementTree.fromstring(payload["model"]).iter(f"{BPMN}callActivity")
    assert [(call.get("id"), call.get("calledElement")) for call in calls] == [
        ("Main-ReparoSubprocess_1", "WithoutProcess"),
        ("Main-ReparoSubprocess_2", None),
        ("Main-ReparoSubprocess_3", None),
        ("Main-ReparoSubprocess_4", "Shared_x002F_OwnProcess"),
        ("Main-ReparoSubprocess_5", "Shared_x002F_OwnProcess"),
    ]
    assert [report.body for report in reparo.reports] == [{"success": True}]


async def test_a_ui_failure_in_an_isolated_file_without_a_process_never_reaches_reparo(
    file_expenses: Callable[..., Awaitable[Ran]],
) -> None:
    run, reparo, steps = await file_expenses(
        [], "computed isolated", "WithoutProcess.xaml"
    )

    assert run.returncode == 1
    assert steps == ["signed in"]
    assert reparo.payloads == []


@pytest.mark.parametrize("invoke", ["instrumented", "instrumented isolated"])
async def test_a_file_with_its_own_process_recovers_as_its_own_run_of_the_same_case(
    file_expenses: Callable[..., Awaitable[Ran]], invoke: str
) -> None:
    run, reparo, steps = await file_expenses(
        [Continue("Shared_x002F_OwnProcess-ReparoTask_1", [])], invoke
    )

    assert run.returncode == 0, run.stderr
    assert steps == ["signed in", "signed in", "went on"]
    [payload] = reparo.payloads
    assert payload["process_name"] == "Sign in"
    assert payload["errored_act"]["case_id"] == "INV-42"
    assert payload["errored_act"]["task_id"] == "Shared_x002F_OwnProcess-ReparoTask_2"
    [noted] = payload["ui_log"]
    assert noted["task_id"] == "Shared_x002F_OwnProcess-ReparoTask_1"
    assert [report.body for report in reparo.reports] == [{"success": True}]


@pytest.mark.parametrize(
    ("invoke", "file", "warned"),
    [
        ("instrumented", "", False),
        ("instrumented isolated", "", False),
        ("computed", "Shared/OwnProcess.xaml", True),
        ("computed isolated", "Shared/OwnProcess.xaml", False),
        ("computed isolated", "Shared/ClassicOwnProcess.xaml", False),
        ("computed", "ThroughWithoutProcess.xaml", False),
        ("computed isolated", "ThroughWithoutProcess.xaml", False),
    ],
)
async def test_a_failure_that_escapes_a_files_own_run_is_never_handed_over_again(
    file_expenses: Callable[..., Awaitable[Ran]],
    robot_log: Callable[[], str],
    invoke: str,
    file: str,
    warned: bool,
) -> None:
    run, reparo, steps = await file_expenses(
        [Fail("nothing helps")], invoke, file, failures=9
    )

    assert run.returncode == 1
    assert steps == ["signed in"]
    assert [payload["process_name"] for payload in reparo.payloads] == ["Sign in"]
    assert [payload["errored_act"]["case_id"] for payload in reparo.payloads] == [
        "INV-42"
    ]
    assert [report.body for report in reparo.reports] == [{"success": False}]
    log = robot_log()
    assert "[Reparo.recovery] Not handed to Reparo: " in log
    assert "it is a Process bug" not in log
    assert (
        "has a Reparo Process, but the Subprocess isn't Instrumented" in log
    ) == warned
    assert "has no Reparo Process around what failed" not in log
