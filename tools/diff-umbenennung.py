"""Compare the test lists of two states and show only new, gone and renamed tests (issue #749).

For a pull request that moves or renames tests: the counts alone do not say whether a test got lost.

Usage (from anywhere):

    python tools/diff-umbenennung.py <old list> <new list>

Each list is the output of `dotnet test --list-tests` as it is (only the lines indented by four spaces count, so build
messages do not disturb) or a file with one test name per line. UTF-8 and UTF-16 (PowerShell 5.1 `>`) are read. The
order of the lines does not matter; a name that stands twice counts twice.

A gone and a new name are shown as one renamed test if
  - method and arguments are the same and only the class or namespace differs (moved), or
  - class and arguments are the same and most words of the method name are the same.
Everything else is listed as new or gone - also a changed data row of a theory. A pair is a guess from the names: both
names are shown, so read them.

Exit code: 0 = the same tests, 1 = there are differences, 2 = no comparison (file missing, no test name in it).
"""

from __future__ import annotations

import argparse
import re
import sys
from collections import Counter
from difflib import SequenceMatcher
from pathlib import Path

SAME_WORDS = 0.6  # share of equal words from which two method names in one class count as one renamed test
INDENT = "    "  # dotnet test --list-tests indents every test name by four spaces
PLAIN_NAME = re.compile(r"^[\w+`]+(\.[\w+`<>]+)+(\(.*\))?$")
WORD = re.compile(r"[A-Z]+(?![a-z])|[A-Z]?[a-z]+|\d+")


def fail(message: str):
    print(f"diff-umbenennung: {message}", file=sys.stderr)
    raise SystemExit(2)


def read_names(path: Path) -> list[str]:
    try:
        data = path.read_bytes()
    except OSError as error:
        fail(f"cannot read {path.name}: {error.strerror or error}")
    encoding = "utf-16" if data[:2] in (b"\xff\xfe", b"\xfe\xff") else "utf-8-sig"
    lines = data.decode(encoding, errors="replace").splitlines()
    names = [line.strip() for line in lines if line.startswith(INDENT) and line.strip()]
    if not names:
        # A plain list. Anything else (the output of a build that failed, say) must not pass as a list.
        names = [line.strip() for line in lines if line.strip()]
        for name in names:
            if not PLAIN_NAME.match(name):
                fail(f"{path.name} is no list of test names: '{name[:80]}'")
    if not names:
        fail(f"{path.name} holds no test name")
    return names


def split(name: str) -> tuple[str, str, str]:
    """(class with namespace, method, arguments)"""
    path, bracket, arguments = name.partition("(")
    cls, _, method = path.rpartition(".")
    return cls, method, bracket + arguments


def likeness(old: str, new: str) -> float:
    """How likely the two names are one test: 0 = not; a moved test ranks above a renamed one."""
    old_class, old_method, old_arguments = split(old)
    new_class, new_method, new_arguments = split(new)
    if old_arguments != new_arguments:
        return 0.0
    if old_method == new_method:
        return 2.0 + SequenceMatcher(None, old_class, new_class, autojunk=False).ratio()
    if old_class != new_class:
        return 0.0
    words = SequenceMatcher(None, [w.lower() for w in WORD.findall(old_method)],
                            [w.lower() for w in WORD.findall(new_method)], autojunk=False).ratio()
    return words if words >= SAME_WORDS else 0.0


def compare(old: list[str], new: list[str]) -> tuple[list[tuple[str, str]], list[str], list[str]]:
    """(renamed pairs, new names, gone names), each sorted."""
    gone = sorted((Counter(old) - Counter(new)).elements())
    added = sorted((Counter(new) - Counter(old)).elements())
    candidates = sorted((-score, i, j) for i, was in enumerate(gone) for j, now in enumerate(added)
                        if (score := likeness(was, now)) > 0)
    taken_old: set[int] = set()
    taken_new: set[int] = set()
    renamed = []
    for _, i, j in candidates:
        if i not in taken_old and j not in taken_new:
            taken_old.add(i)
            taken_new.add(j)
            renamed.append((gone[i], added[j]))
    return (sorted(renamed),
            [name for j, name in enumerate(added) if j not in taken_new],
            [name for i, name in enumerate(gone) if i not in taken_old])


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    parser.add_argument("old", type=Path, help="test list of the old state")
    parser.add_argument("new", type=Path, help="test list of the new state")
    args = parser.parse_args()
    old, new = read_names(args.old), read_names(args.new)
    renamed, added, gone = compare(old, new)
    for title, entries in (("renamed", [f"{was} -> {now}" for was, now in renamed]), ("new", added), ("gone", gone)):
        if entries:
            print(f"{title}:")
            for entry in entries:
                print(f"  {entry}")
    print(f"old {len(old)} test(s), new {len(new)}: {len(added)} new, {len(gone)} gone, {len(renamed)} renamed")
    return 1 if renamed or added or gone else 0


if __name__ == "__main__":
    for stream in (sys.stdout, sys.stderr):
        stream.reconfigure(encoding="utf-8", errors="replace")
    sys.exit(main())
