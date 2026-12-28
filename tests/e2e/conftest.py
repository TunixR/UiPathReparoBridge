import json
import os
import shutil
import subprocess
import time
from collections.abc import Callable, Iterator
from pathlib import Path
from zipfile import ZipFile

import pytest

E2E = Path(__file__).parent
PROJECTS = (E2E, E2E.parents[1] / "examples")
BRIDGE = E2E.parents[1] / "src/Reparo.UiPathBridge.Activities"
RETROFIT = E2E.parents[1] / "src/Reparo.UiPathBridge.Retrofit"
FEED = E2E.parents[1] / "artifacts/e2e"
USER_FEEDS = os.path.expandvars(r"%APPDATA%\NuGet\NuGet.Config")

# New on each run, because Studio and the UiPath Robot never look again at a version they have.
VERSION = f"0.1.0-e2e.{int(time.time())}"

TARGET_FRAMEWORK = "net10.0"

type RunProcess = Callable[..., subprocess.CompletedProcess[str]]


def install_bridge(project: Path) -> None:
    settings = json.loads(project.read_text("utf-8"))
    settings["dotNetVersion"] = TARGET_FRAMEWORK
    settings["dependencies"]["Reparo.UiPathBridge.Activities"] = f"[{VERSION}]"
    project.write_text(json.dumps(settings), "utf-8")


def run_checked(*command: str | Path) -> None:
    subprocess.run(command, check=True)


@pytest.fixture(scope="session")
def uipath() -> dict[str, Path]:
    try:
        import winreg

        settings = r"Software\UiPath\UiPath Studio"
        with winreg.OpenKey(winreg.HKEY_CURRENT_USER, settings) as key:
            folders = ("StudioDir", "RobotDir")
            return {name: Path(winreg.QueryValueEx(key, name)[0]) for name in folders}
    except (ImportError, OSError):
        pytest.fail("No UiPath Robot: install Studio and sign in to it")


@pytest.fixture(scope="session")
def feed() -> Iterator[None]:
    source = ("reparo-e2e", "--configfile", USER_FEEDS)
    remove = ("dotnet", "nuget", "remove", "source", *source)
    version = f"-p:Version={VERSION}"
    run_checked("dotnet", "pack", BRIDGE, "-c", "Release", "-o", FEED, version)
    # A killed run leaves its source behind.
    subprocess.run(remove, check=False)
    run_checked("dotnet", "nuget", "add", "source", FEED, "--name", *source)
    yield
    run_checked(*remove)


@pytest.fixture(scope="session")
def project_file(
    feed: None, tmp_path_factory: pytest.TempPathFactory
) -> Callable[[str], Path]:
    def project_file(name: str) -> Path:
        project = tmp_path_factory.mktemp(name) / "project.json"
        [source] = (folder / name for folder in PROJECTS if (folder / name).exists())
        shutil.copytree(source, project.parent, dirs_exist_ok=True)
        install_bridge(project)
        return project

    return project_file


@pytest.fixture(scope="session")
def studio() -> Iterator[RunProcess]:
    uip = shutil.which("uip")
    if uip is None:
        pytest.fail("No uip: run npm install -g @uipath/cli @uipath/rpa-tool")
    folders: set[Path] = set()

    def studio(folder: Path, *command: str | Path) -> subprocess.CompletedProcess[str]:
        folders.add(folder)
        return subprocess.run(
            (uip, "rpa", *command, "--project-dir", folder),
            check=False,
            capture_output=True,
            encoding="utf-8",
            cwd=folder,
        )

    yield studio
    # uip leaves its Studio running, and that locks the project's folder for the next test run.
    command = (uip, "rpa", "instances", "list", "--output", "json")
    for running in json.loads(subprocess.check_output(command))["Data"]:
        if Path(running["ProjectDirectory"]) in folders:
            # uip also lists Studios that were killed, and Windows may have given their id to another process.
            only_studio = ("/FI", "IMAGENAME eq UiPath.Studio*")
            run_checked("taskkill", "/F", "/FI", f"PID eq {running['ProcessId']}", *only_studio)


@pytest.fixture(scope="session")
def run_in_studio(
    project_file: Callable[[str], Path], studio: RunProcess
) -> Callable[[str], RunProcess]:
    def run_in_studio(name: str) -> RunProcess:
        folder = project_file(name).parent

        def run(**arguments: object) -> subprocess.CompletedProcess[str]:
            inputs = folder / "inputs.json"
            inputs.write_text(json.dumps(arguments), "utf-8")
            options = ("--file-path", "Main.xaml", "--input-arguments-file", inputs)
            return studio(folder, "run", *options)

        return run

    return run_in_studio


@pytest.fixture(scope="session")
def add_blocks(tmp_path_factory: pytest.TempPathFactory) -> Callable[[Path], str]:
    """Move the blocks reparo-retrofit adds into the project, as its author would."""

    def add_blocks(project: Path) -> str:
        copies = tmp_path_factory.mktemp("retrofit") / "copies"
        command = ("dotnet", "run", "--project", RETROFIT, "--", project, "--out", copies)
        report = subprocess.check_output(command, encoding="utf-8")
        shutil.copytree(copies, project, dirs_exist_ok=True)
        return report

    return add_blocks


@pytest.fixture(scope="session")
def publish(
    publish_project: Callable[[Path], RunProcess], project_file: Callable[[str], Path]
) -> Callable[..., RunProcess]:
    def publish(name: str, change: Callable[[Path], object] | None = None) -> RunProcess:
        source = project_file(name)
        if change:
            change(source.parent)
        return publish_project(source)

    return publish


@pytest.fixture(scope="session")
def publish_project(
    uipath: dict[str, Path], tmp_path_factory: pytest.TempPathFactory
) -> Callable[[Path], RunProcess]:
    def publish_project(source: Path) -> RunProcess:
        packages = tmp_path_factory.mktemp("packages")
        options = ("-g", "Custom", "-f", packages, "-v", VERSION, "-t", "300")
        studio = uipath["StudioDir"] / "UiPath.Studio.CommandLine.exe"
        # Studio also exits with 1 when it published with a Warning, so only the package says whether it did.
        subprocess.run((studio, "publish", "-p", source, *options), check=False)
        [package] = packages.iterdir()
        # A Studio too old for this .NET packs for an older one without a word.
        project_name = json.loads(source.read_text("utf-8"))["name"]
        library = f"lib/{TARGET_FRAMEWORK}-windows7.0/{project_name}.dll"
        assert library in ZipFile(package).namelist()

        def run(
            entry: str | None = None, **arguments: object
        ) -> subprocess.CompletedProcess[str]:
            robot = uipath["RobotDir"] / "UiRobot.exe"
            command = (robot, "execute", "-f", package, "-i", json.dumps(arguments))
            entry_point = ("--entry", entry) if entry else ()
            return subprocess.run(
                (*command, *entry_point), check=False, capture_output=True, text=True
            )

        return run

    return publish_project


@pytest.fixture(scope="session")
def spend_app(tmp_path_factory: pytest.TempPathFactory) -> Path:
    app = tmp_path_factory.mktemp("app")
    run_checked("dotnet", "build", E2E / "SpendApp", "-o", app)
    return app / "SpendApp.exe"


@pytest.fixture
def robot_environment() -> Iterator[Callable[..., None]]:
    """Set environment variables where a UiPath Robot that already runs sees them."""
    import winreg

    access = winreg.KEY_READ | winreg.KEY_WRITE
    with winreg.OpenKey(winreg.HKEY_CURRENT_USER, "Environment", access=access) as key:
        before: dict[str, str | None] = {}

        def set_variables(**variables: str) -> None:
            for name, value in variables.items():
                if name not in before:
                    try:
                        before[name] = winreg.QueryValueEx(key, name)[0]
                    except FileNotFoundError:
                        before[name] = None
                winreg.SetValueEx(key, name, 0, winreg.REG_SZ, value)

        yield set_variables
        for name, value in before.items():
            if value is None:
                winreg.DeleteValue(key, name)
            else:
                winreg.SetValueEx(key, name, 0, winreg.REG_SZ, value)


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
