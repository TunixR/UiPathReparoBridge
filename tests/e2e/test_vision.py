import subprocess
from pathlib import Path

import pytest

pytestmark = pytest.mark.e2e

VISION_TESTS = Path(__file__).parents[1] / "Reparo.UiPathBridge.Vision.Tests"


def test_the_vision_modality_drives_this_desktop() -> None:
    """CI runs these on its hosted desktop when its probe passes; this machine runs them either way."""
    command = ("dotnet", "test", VISION_TESTS, "-f", "net10.0-windows")
    run = subprocess.run(command, check=False, capture_output=True, text=True)

    assert run.returncode == 0, run.stdout[-6000:]
