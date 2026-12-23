import subprocess
import sys
from pathlib import Path

import pytest

SCRIPT = Path(__file__).parents[2] / "scripts/check_message_codes.py"


@pytest.mark.parametrize(
    ("codes", "entries", "complaint"),
    [
        (["RP-VAL-001", "RP-VAL-002"], ["RP-VAL-001", "RP-VAL-002"], ""),
        (["RP-VAL-001"], [], "RP-VAL-001: no entry in the guide"),
        ([], ["RP-VAL-001"], "RP-VAL-001: an entry in the guide, but not in src"),
        (["RP-VAL-001"] * 2, ["RP-VAL-001"], "RP-VAL-001: 2 times in src"),
        (["RP-VAL-001"], ["RP-VAL-001"] * 2, "RP-VAL-001: 2 times in the guide"),
    ],
)
def test_each_code_needs_one_place_in_src_and_one_entry_in_the_guide(
    tmp_path: Path, codes: list[str], entries: list[str], complaint: str
) -> None:
    (tmp_path / "src").mkdir()
    (tmp_path / "docs/guides").mkdir(parents=True)
    (tmp_path / "src/Rules.cs").write_text("".join(f'"{code}"\n' for code in codes))
    (tmp_path / "docs/guides/messages.md").write_text(
        "".join(f"### {code}\n" for code in entries)
    )

    check = subprocess.run(
        [sys.executable, SCRIPT, tmp_path], capture_output=True, text=True, check=False
    )

    assert check.stderr.strip() == complaint
    assert check.returncode == (1 if complaint else 0)
