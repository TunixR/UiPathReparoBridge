import asyncio
import os
from pathlib import Path

import pytest
from fake_reparo import Continue, Fail, FakeReparo, SendRaw, Step

PROBE = Path(__file__).parent / "Probe"
FAILED_EVENT = "Main-ReparoEvent_1"


@pytest.mark.parametrize(
    ("answer", "recovered"),
    [(Continue(FAILED_EVENT, []), True), (Fail("The button is gone"), False)],
)
async def test_reparo_gets_the_payload_once_and_the_result_once(
    answer: Step, recovered: bool
) -> None:
    async with FakeReparo([SendRaw({"type": "ping"}), answer]) as reparo:
        settings = {"REPARO_BASE_URL": reparo.url, "REPARO_ROBOT_KEY": reparo.robot_key}
        command = ("dotnet", "run", "--project", PROBE)
        probe = await asyncio.create_subprocess_exec(*command, env=os.environ | settings)
        exit_code = await probe.wait()

    assert exit_code == (0 if recovered else 1)
    assert len(reparo.payloads) == 1
    assert [report.body for report in reparo.reports] == [{"success": recovered}]
