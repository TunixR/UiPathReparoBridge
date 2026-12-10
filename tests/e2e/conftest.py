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
BRIDGE = E2E.parents[1] / "src/Reparo.UiPathBridge.Activities"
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
def publish(
    request: pytest.FixtureRequest,
    uipath: dict[str, Path],
    feed: None,
    tmp_path_factory: pytest.TempPathFactory,
) -> Callable[[str], RunProcess]:
    def publish(name: str) -> RunProcess:
        project = tmp_path_factory.mktemp(name) / "project.json"
        shutil.copytree(E2E / name, project.parent, dirs_exist_ok=True)
        settings = json.loads(project.read_text("utf-8"))
        settings["dotNetVersion"] = request.param
        settings["dependencies"]["Reparo.UiPathBridge.Activities"] = f"[{VERSION}]"
        project.write_text(json.dumps(settings), "utf-8")
        packages = tmp_path_factory.mktemp("packages")
        version = f"{VERSION}.{request.param}"
        options = ("-g", "Custom", "-f", packages, "-v", version, "-t", "300")
        studio = uipath["StudioDir"] / "UiPath.Studio.CommandLine.exe"
        run_checked(studio, "publish", "-p", project, *options)
        [package] = packages.iterdir()
        # A Studio too old for this .NET packs for an older one without a word.
        library = f"lib/{request.param}-windows7.0/{settings['name']}.dll"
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
