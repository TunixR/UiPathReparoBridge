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

type RunProcess = Callable[..., subprocess.CompletedProcess[str]]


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


@pytest.fixture(scope="session", params=["net8.0", "net10.0"])
def target_framework(request: pytest.FixtureRequest) -> str:
    return request.param


@pytest.fixture(scope="session")
def project_file(
    target_framework: str, feed: None, tmp_path_factory: pytest.TempPathFactory
) -> Callable[[str], Path]:
    def project_file(name: str) -> Path:
        project = tmp_path_factory.mktemp(name) / "project.json"
        [source] = (folder / name for folder in PROJECTS if (folder / name).exists())
        shutil.copytree(source, project.parent, dirs_exist_ok=True)
        settings = json.loads(project.read_text("utf-8"))
        settings["dotNetVersion"] = target_framework
        settings["dependencies"]["Reparo.UiPathBridge.Activities"] = f"[{VERSION}]"
        project.write_text(json.dumps(settings), "utf-8")
        return project

    return project_file


@pytest.fixture(scope="session")
def run_in_studio(
    project_file: Callable[[str], Path],
) -> Iterator[Callable[[str], RunProcess]]:
    uip = shutil.which("uip")
    if uip is None:
        pytest.fail("No uip: run npm install -g @uipath/cli @uipath/rpa-tool")
    folders: list[Path] = []

    def run_in_studio(name: str) -> RunProcess:
        folder = project_file(name).parent
        folders.append(folder)

        def run(**arguments: object) -> subprocess.CompletedProcess[str]:
            inputs = folder / "inputs.json"
            inputs.write_text(json.dumps(arguments), "utf-8")
            command = (uip, "rpa", "run", "--file-path", "Main.xaml")
            options = ("--project-dir", folder, "--input-arguments-file", inputs)
            return subprocess.run(
                (*command, *options),
                check=False,
                capture_output=True,
                encoding="utf-8",
                cwd=folder,
            )

        return run

    yield run_in_studio
    # uip leaves its Studio running, and that locks the project's folder for the next test run.
    command = (uip, "rpa", "instances", "list", "--output", "json")
    for studio in json.loads(subprocess.check_output(command))["Data"]:
        if Path(studio["ProjectDirectory"]) in folders:
            # uip also lists Studios that were killed, and Windows may have given their id to another process.
            only_studio = ("/FI", "IMAGENAME eq UiPath.Studio*")
            run_checked("taskkill", "/F", "/FI", f"PID eq {studio['ProcessId']}", *only_studio)


@pytest.fixture(scope="session")
def add_blocks(tmp_path_factory: pytest.TempPathFactory) -> Callable[[Path], None]:
    """Move the blocks reparo-retrofit adds into the project, as its author would."""

    def add_blocks(project: Path) -> None:
        copies = tmp_path_factory.mktemp("retrofit") / "copies"
        run_checked("dotnet", "run", "--project", RETROFIT, "--", project, "--out", copies)
        shutil.copytree(copies, project, dirs_exist_ok=True)

    return add_blocks


@pytest.fixture(scope="session")
def publish(
    target_framework: str,
    uipath: dict[str, Path],
    project_file: Callable[[str], Path],
    tmp_path_factory: pytest.TempPathFactory,
) -> Callable[..., RunProcess]:
    def publish(name: str, change: Callable[[Path], None] | None = None) -> RunProcess:
        source = project_file(name)
        if change:
            change(source.parent)
        packages = tmp_path_factory.mktemp("packages")
        version = f"{VERSION}.{target_framework}"
        options = ("-g", "Custom", "-f", packages, "-v", version, "-t", "300")
        studio = uipath["StudioDir"] / "UiPath.Studio.CommandLine.exe"
        # Studio also exits with 1 when it published with a Warning, so only the package says whether it did.
        subprocess.run((studio, "publish", "-p", source, *options), check=False)
        [package] = packages.iterdir()
        # A Studio too old for this .NET packs for an older one without a word.
        project_name = json.loads(source.read_text("utf-8"))["name"]
        library = f"lib/{target_framework}-windows7.0/{project_name}.dll"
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

    return publish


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
