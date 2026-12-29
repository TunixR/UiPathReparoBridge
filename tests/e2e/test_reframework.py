import asyncio
import json
import os
from collections.abc import Awaitable, Callable, Sequence
from dataclasses import dataclass
from pathlib import Path
from uuid import uuid4

import pytest
from conftest import RunProcess, install_bridge
from fake_reparo import Continue, Fail, Step
from reframework_project import (
    approve_requests_from_a_list,
    approve_requests_from_a_queue,
    create_from_template,
    name_the_process,
)
from spending_reparo import BRINGS_APPROVE_BACK, SpendingReparo, brings_back

pytestmark = pytest.mark.e2e

OPEN = "Framework_x002F_Process-ReparoTask_3"
APPROVE = "Framework_x002F_Process-ReparoTask_7"
NO_APPROVE_BUTTON = "--behind-search Approve"
UP_TO_APPROVE = [
    f"Framework_x002F_Process-ReparoTask_{number}" for number in range(1, 6)
]
REPAIR = [*BRINGS_APPROVE_BACK, Continue(APPROVE, [])]


@dataclass(frozen=True)
class Job:
    reparo: SpendingReparo
    references: list[str]
    records: list[dict[str, object]]

    def ended_transactions(self) -> list[tuple[object, object]]:
        return [
            (record["logF_TransactionID"], record["logF_TransactionStatus"])
            for record in self.records
            if "logF_TransactionStatus" in record
        ]

    def system_exceptions(self) -> list[str]:
        messages = (str(record["message"]) for record in self.records)
        return [
            message for message in messages if message.startswith("System exception.")
        ]


type ProcessRequests = Callable[..., Awaitable[Job]]
type Supplied = tuple[list[str], dict[str, str]]


@dataclass(frozen=True)
class Source:
    supply_fixture: str
    edit_project: Callable[[Path], None]
    case_id: str


SOURCES = {
    "list": Source("list_requests", approve_requests_from_a_list, "in_TransactionItem"),
    "queue": Source(
        "queue_requests",
        approve_requests_from_a_queue,
        "in_TransactionItem.Reference",
    ),
}


@pytest.fixture(scope="module")
def list_requests() -> Callable[[Sequence[str]], Supplied]:
    return lambda requests: (list(requests), {"SPEND_REQUESTS": ",".join(requests)})


@pytest.fixture(scope="module")
def queue_requests(
    publish: Callable[[str], RunProcess],
) -> Callable[[Sequence[str]], Supplied]:
    folder, _, queue = os.environ.get("REPARO_E2E_QUEUE", "").rpartition("/")
    if not (folder and queue):
        pytest.fail(
            "No queue: set REPARO_E2E_QUEUE to its folder and name, as in Shared/ReparoE2E"
        )
    dispatch = publish("queue_dispatcher")

    def queue_requests(requests: Sequence[str]) -> Supplied:
        batch = f"{uuid4()}-"
        run = dispatch(
            Queue=queue, QueueFolder=folder, Batch=batch, Requests=",".join(requests)
        )
        assert run.returncode == 0, run.stderr
        return [batch + request for request in requests], {
            "SPEND_QUEUE": queue,
            "SPEND_QUEUE_FOLDER": folder,
            "SPEND_BATCH": batch,
        }

    return queue_requests


@pytest.fixture(scope="module", params=SOURCES.values(), ids=SOURCES.keys())
def source(request: pytest.FixtureRequest) -> Source:
    return request.param


@pytest.fixture(scope="module")
def supply_requests(
    source: Source, request: pytest.FixtureRequest
) -> Callable[[Sequence[str]], Supplied]:
    return request.getfixturevalue(source.supply_fixture)


@pytest.fixture(scope="module")
def write_project(
    source: Source,
    uipath: dict[str, Path],
    tmp_path_factory: pytest.TempPathFactory,
) -> Callable[[str], Path]:
    def write_project(name: str) -> Path:
        # The UiPath Robot runs the first package it gets of a name and version.
        name = f"{name}_{source.supply_fixture}"
        project = tmp_path_factory.mktemp(name)
        create_from_template(uipath["StudioDir"], project, name)
        install_bridge(project / "project.json")
        source.edit_project(project)
        return project

    return write_project


@pytest.fixture(scope="module")
def without_blocks(
    write_project: Callable[[str], Path],
    feed: None,
    publish_project: Callable[[Path], RunProcess],
) -> RunProcess:
    return publish_project(write_project("SpendingWithoutBlocks") / "project.json")


@pytest.fixture(scope="module")
def with_blocks(
    source: Source,
    write_project: Callable[[str], Path],
    feed: None,
    add_blocks: Callable[[Path], str],
    publish_project: Callable[[Path], RunProcess],
) -> RunProcess:
    project = write_project("SpendingWithBlocks")
    before = {file: file.read_bytes() for file in project.rglob("*") if file.is_file()}
    add_blocks(project)
    changed = [
        file
        for file in project.rglob("*")
        if file.is_file() and file.read_bytes() != before.get(file)
    ]
    assert changed == [project / "Framework/Process.xaml"]
    name_the_process(project, source.case_id)
    return publish_project(project / "project.json")


@pytest.fixture
def process_requests(
    supply_requests: Callable[[Sequence[str]], Supplied],
    with_blocks: RunProcess,
    spend_app: Path,
    robot_environment: Callable[..., None],
    robot_log: Callable[[], str],
) -> ProcessRequests:
    async def process_requests(
        script: Sequence[Step],
        *requests: str,
        app: str = "",
        project: RunProcess = with_blocks,
    ) -> Job:
        references, environment = await asyncio.to_thread(supply_requests, requests)
        logged = len(robot_log())
        async with SpendingReparo(script) as reparo:
            robot_environment(
                **environment,
                SPEND_APP=str(spend_app),
                SPEND_APP_ARGUMENTS=f"--list {app}",
                REPARO_BASE_URL=reparo.url,
                REPARO_ROBOT_KEY=reparo.robot_key,
            )
            run = await asyncio.to_thread(project)
        assert run.returncode == 0, run.stderr
        lines = robot_log()[logged:].splitlines()
        records = [json.loads(line[line.index("{") :]) for line in lines if "{" in line]
        return Job(reparo, references, records)

    return process_requests


async def test_a_ui_failure_reparo_recovers_ends_the_transaction_successful(
    process_requests: ProcessRequests,
) -> None:
    job = await process_requests(
        REPAIR,
        "104",
        app=NO_APPROVE_BUTTON,
    )

    assert job.ended_transactions() == [(job.references[0], "Success")]
    [payload] = job.reparo.payloads
    assert payload["process_name"] == "Approve a spending request"
    assert payload["errored_act"]["task_id"] == APPROVE
    assert payload["errored_act"]["case_id"] == job.references[0]
    assert payload["variables"] == {"request": "104", "amount": 300, "text": "300"}
    assert [report.body for report in job.reparo.reports] == [{"success": True}]


async def test_after_a_failed_recovery_the_transaction_is_retried_as_without_reparo(
    process_requests: ProcessRequests, without_blocks: RunProcess
) -> None:
    without_reparo = await process_requests(
        [], "104", app=NO_APPROVE_BUTTON, project=without_blocks
    )
    job = await process_requests([Fail("nothing helps")], "104", app=NO_APPROVE_BUTTON)

    attempts = len(without_reparo.system_exceptions())
    assert attempts >= 2
    [reference] = job.references
    assert job.ended_transactions() == [(reference, "ApplicationException")] * attempts
    assert job.system_exceptions() == [
        message.replace("at Source: Click 'Approve'", "at Source: Approve the request")
        for message in without_reparo.system_exceptions()
    ]
    failures = [
        (
            payload["errored_act"]["case_id"],
            payload["errored_act"]["task_id"],
            [logged["task_id"] for logged in payload["ui_log"]],
        )
        for payload in job.reparo.payloads
    ]
    assert failures == [(reference, APPROVE, UP_TO_APPROVE)] * attempts
    reports = [report.body for report in job.reparo.reports]
    assert reports == [{"success": False}] * attempts


async def test_a_business_rule_exception_never_reaches_reparo(
    process_requests: ProcessRequests,
) -> None:
    job = await process_requests([], "106")

    assert job.ended_transactions() == [(job.references[0], "BusinessException")]
    assert job.reparo.payloads == []
    assert job.reparo.reports == []


async def test_a_business_rule_exception_after_a_recovery_reports_no_success(
    process_requests: ProcessRequests,
) -> None:
    job = await process_requests(
        [*brings_back("Open request 106"), Continue(OPEN, [])],
        "106",
        app='--behind-search "Open request 106"',
    )

    assert job.ended_transactions() == [(job.references[0], "BusinessException")]
    [payload] = job.reparo.payloads
    assert payload["errored_act"]["task_id"] == OPEN
    assert [report.body for report in job.reparo.reports] == [{"success": False}]


async def test_each_transaction_in_a_job_gets_its_own_recovery(
    process_requests: ProcessRequests,
) -> None:
    job = await process_requests(
        REPAIR,
        "104",
        "105",
        app=NO_APPROVE_BUTTON,
    )

    assert job.ended_transactions() == [(each, "Success") for each in job.references]
    recovered = [payload["errored_act"]["case_id"] for payload in job.reparo.payloads]
    assert recovered == job.references
    assert [report.body for report in job.reparo.reports] == [{"success": True}] * 2
