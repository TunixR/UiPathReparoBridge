import re
import sys
from pathlib import Path

AGENTS_MD = Path(__file__).resolve().parents[1] / "AGENTS.md"
TYPES = "feat fix refactor perf test docs build ci chore revert".split()
MAX_LENGTH = 100

TITLE = re.compile(r"(?P<type>[a-z]+)(\((?P<scope>[^()]*)\))?!?: (?P<summary>\S.*)")
SCOPE_ENTRY = re.compile(r"^- `([a-z][a-z0-9-]*)`: ", re.MULTILINE)
CAPITALISED_WORD = re.compile(r"[A-Z][a-z]+\b")


def listed_scopes() -> list[str]:
    _, commits_onwards = AGENTS_MD.read_text(encoding="utf-8").split("\n## Commits\n")
    commits_section = commits_onwards.split("\n## ")[0]
    return SCOPE_ENTRY.findall(commits_section)


def problems_in(title: str) -> list[str]:
    match = TITLE.fullmatch(title)
    if match is None:
        return ["not `type(scope)!: what`"]
    scopes = listed_scopes()
    problems = []
    if match["type"] not in TYPES:
        problems.append(f"unknown type {match['type']!r}; use one of: {', '.join(TYPES)}")
    if match["scope"] is not None and match["scope"] not in scopes:
        problems.append(f"unknown scope {match['scope']!r}; use none, or one of: {', '.join(scopes)}")
    if CAPITALISED_WORD.match(match["summary"]):
        problems.append("the summary starts with a capital")
    if title.endswith("."):
        problems.append("the summary ends with a period")
    if len(title) > MAX_LENGTH:
        problems.append(f"{len(title)} characters; the limit is {MAX_LENGTH}")
    return problems


if __name__ == "__main__":
    problems = problems_in(sys.argv[1])
    for problem in problems:
        print(f"PR title: {problem}", file=sys.stderr)
    if problems:
        sys.exit("See AGENTS.md, Commits.")
