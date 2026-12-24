import asyncio
import json
from collections.abc import Callable
from functools import partial
from pathlib import Path

import pytest
from conftest import RunProcess
from fake_reparo import FakeReparo, Fail

pytestmark = pytest.mark.e2e


@pytest.fixture(scope="module")
def decide(publish: Callable[[str], RunProcess], spend_app: Path) -> RunProcess:
    return partial(publish("element_states"), AppPath=str(spend_app))


async def test_reparo_gets_what_each_element_showed_but_never_a_password_fields_text(
    decide: RunProcess, robot_environment: Callable[..., None]
) -> None:
    async with FakeReparo([Fail("the UI log is all this test reads")]) as reparo:
        robot_environment(REPARO_BASE_URL=reparo.url, REPARO_ROBOT_KEY=reparo.robot_key)
        run = await asyncio.to_thread(decide)

    assert run.returncode == 1
    [payload] = reparo.payloads
    logged = [
        (
            entry["event_name"],
            entry["action_type"],
            entry["previous_state"],
            entry["current_state"],
        )
        for entry in payload["ui_log"]
    ]
    assert payload["ui_log"][3]["input"] == "***"
    assert "made-up-pin-4321" not in json.dumps(payload)
    assert logged == [
        ("Write the reason", "type_into", "", "Over budget"),
        ("Mark it urgent", "click", "unchecked", "checked"),
        ("Clear the urgency", "click", "checked", "unchecked"),
        ("Enter the PIN", "type_into", "***", "***"),
        ("Click what isn't there", "none", None, None),
    ]
