import re
import sys
from collections import Counter
from pathlib import Path

CODE = r"RP-[A-Z]+-\d{3}"
root = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).parents[1]
source = Counter(
    code
    for file in (root / "src").rglob("*.cs")
    if not {"bin", "obj"} & set(file.parts)
    for code in re.findall(CODE, file.read_text("utf-8-sig"))
)
guide = (root / "docs/guides/messages.md").read_text("utf-8")
entries = Counter(re.findall(rf"^### ({CODE})$", guide, re.MULTILINE))

errors = [f"{code}: no entry in the guide" for code in source.keys() - entries.keys()]
errors += [
    f"{code}: an entry in the guide, but not in src"
    for code in entries.keys() - source.keys()
]
errors += [
    f"{code}: {times} times in {place}"
    for place, codes in (("src", source), ("the guide", entries))
    for code, times in codes.items()
    if times > 1
]
sys.exit("\n".join(sorted(errors)) or 0)
