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
def studio() -> Path:
    for programs in (r"%LOCALAPPDATA%\Programs", "%PROGRAMFILES%"):
        folder = Path(os.path.expandvars(programs), "UiPath/Studio")
        if (folder / "UiRobot.exe").exists():
            return folder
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


@pytest.fixture(scope="session", params=["net8.0"])
def publish(
    request: pytest.FixtureRequest,
    studio: Path,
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
        publish = (studio / "UiPath.Studio.CommandLine.exe", "publish", "-p", project)
        run_checked(*publish, *options)
        [package] = packages.iterdir()
        # A Studio too old for this .NET packs for an older one without a word.
        library = f"lib/{request.param}-windows7.0/{settings['name']}.dll"
        assert library in ZipFile(package).namelist()

        def run(**arguments: object) -> subprocess.CompletedProcess[str]:
            execute = (studio / "UiRobot.exe", "execute", "-f", package, "-i")
            command = (*execute, json.dumps(arguments))
            return subprocess.run(command, check=False, capture_output=True, text=True)

        return run

    return publish
