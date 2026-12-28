"""Turns the REFramework template Studio ships into a project that approves spending requests, as its author would."""

import json
import re
from pathlib import Path
from zipfile import ZipFile

STEPS = Path(__file__).parent / "reframework/ApproveARequest.xaml"
TEMPLATE = "contentFiles/any/any/pt2/VisualBasic/"

MAIN = "Main.xaml"
PROCESS = "Framework/Process.xaml"
GET_TRANSACTION_DATA = "Framework/GetTransactionData.xaml"
END_OF_FILE = r"(?=</Sequence>\s*</Activity>)"


def user_environment_variable(variable: str) -> str:
    return f"Environment.GetEnvironmentVariable(&quot;{variable}&quot;, EnvironmentVariableTarget.User)"


OPEN_SPEND_APP = f"""<ui:StartProcess DisplayName="Open SpendApp" sap2010:WorkflowViewState.IdRef="StartProcess_1"
  FileName="[{user_environment_variable("SPEND_APP")}]" Arguments="[{user_environment_variable("SPEND_APP_ARGUMENTS")}]" />"""
CLOSE_SPEND_APP = """<ui:KillProcess DisplayName="Close SpendApp" sap2010:WorkflowViewState.IdRef="KillProcess_1"
  ProcessName="SpendApp" />"""
NEXT_QUEUE_ITEM = f"""<ui:GetQueueItem DisplayName="Get transaction item" sap2010:WorkflowViewState.IdRef="GetQueueItem_2"
  QueueType="[{user_environment_variable("SPEND_QUEUE")}]" FolderPath="[{user_environment_variable("SPEND_QUEUE_FOLDER")}]"
  Reference="[{user_environment_variable("SPEND_BATCH")}]" FilterStrategy="StartsWith" TransactionItem="[out_TransactionItem]" />"""
NEXT_REQUEST = f"""<Assign DisplayName="Get transaction item" sap2010:WorkflowViewState.IdRef="Assign_100">
  <Assign.To><OutArgument x:TypeArguments="x:String">[out_TransactionItem]</OutArgument></Assign.To>
  <Assign.Value><InArgument x:TypeArguments="x:String">[{user_environment_variable("SPEND_REQUESTS")}.Split(","c).ElementAtOrDefault(in_TransactionNumber - 1)]</InArgument></Assign.Value>
</Assign>"""


def create_from_template(studio: Path, project: Path, name: str) -> None:
    [template] = (studio / "TemplatePackages").glob(
        "UiPath.Template.REFramework.*.nupkg"
    )
    with ZipFile(template) as package:
        for file in package.namelist():
            if file.startswith(TEMPLATE):
                copy = project / file.removeprefix(TEMPLATE)
                copy.parent.mkdir(parents=True, exist_ok=True)
                copy.write_bytes(package.read(file))
    settings = project / "project.json"
    created = json.loads(settings.read_text("utf-8")) | {
        "name": name,
        "isTemplate": False,
    }
    settings.write_text(json.dumps(created), "utf-8")


def approve_requests_from_a_queue(project: Path) -> None:
    approve_requests(
        project,
        next_item=NEXT_QUEUE_ITEM,
        reference="out_TransactionItem.Reference",
        request="in_TransactionItem.SpecificContent(&quot;Request&quot;).ToString",
    )


def approve_requests_from_a_list(project: Path) -> None:
    approve_requests(
        project,
        next_item=NEXT_REQUEST,
        reference="out_TransactionItem",
        request="in_TransactionItem",
    )
    # SetTransactionStatus.xaml converts its item to a QueueItem, so it compiles with no other type. It takes Nothing.
    item_for_its_status = r"\[TransactionItem\](?=</InArgument>\s*<InOutArgument)"
    replace(project / MAIN, item_for_its_status, "[Nothing]", times=3)
    other_item_types = r'ui:QueueItem(?!" x:Key="in_TransactionItem">\[Nothing\])'
    replace(project / MAIN, other_item_types, "x:String", times=7)
    for file in (GET_TRANSACTION_DATA, PROCESS):
        replace(project / file, "ui:QueueItem", "x:String")
    replace(project / "Data/Config.json", '"MaxRetryNumber": 0', '"MaxRetryNumber": 1')


def approve_requests(
    project: Path, next_item: str, reference: str, request: str
) -> None:
    steps = STEPS.read_text("utf-8").replace("REQUEST", request)
    replace(project / PROCESS, r"<ui:Comment .*?/>", steps)
    replace(project / "Framework/InitAllApplications.xaml", END_OF_FILE, OPEN_SPEND_APP)
    for file in ("CloseAllApplications", "KillAllProcesses"):
        replace(project / f"Framework/{file}.xaml", END_OF_FILE, CLOSE_SPEND_APP)
    get_item = r"<ui:GetQueueItem .*?</ui:GetQueueItem>"
    replace(project / GET_TRANSACTION_DATA, get_item, next_item)
    replace(project / GET_TRANSACTION_DATA, r"\[now\.ToString\]", f"[{reference}]")


def name_the_process(project: Path, case_id: str) -> None:
    named = f'<r:ReparoProcess DisplayName="Approve a spending request" CaseId="[{case_id}]"'
    replace(project / PROCESS, '<r:ReparoProcess DisplayName="Process"', named)


def replace(file: Path, pattern: str, replacement: str, times: int = 1) -> None:
    text = file.read_text("utf-8")
    changed, count = re.subn(pattern, lambda _: replacement, text, flags=re.DOTALL)
    assert count == times, f"{file.name} has {count} of {pattern!r}, not {times}"
    file.write_text(changed, "utf-8")
