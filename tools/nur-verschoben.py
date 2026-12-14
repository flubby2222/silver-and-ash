#!/usr/bin/env python3
"""Belegt, dass Code nur verschoben wurde (Issue #1160).

Aufruf:
    python tools/nur-verschoben.py <alt-rev> <alte-datei> <neue-datei> [<neue-datei> ...]

<alte-datei> ist der Pfad relativ zur Repo-Wurzel, mit "/" (src/SilverAndAsh.Game/Program.cs).
Liest <alte-datei> in der Fassung von <alt-rev> (z. B. origin/main) aus Git und die neuen Dateien aus dem
Arbeitsbaum. Verglichen werden die Zeilen als Mehrfachmenge, ohne Reihenfolge, Einrückung und führende
Zugriffswörter (public, internal, private, static, sealed). Nicht gezählt werden Leerzeilen, reine
Kommentarzeilen, "using"-Zeilen und Zeilen, die nur aus einer Klammer bestehen.

Ausgabe: wie viele Zeilen der alten Datei in den neuen wiedergefunden wurden, dazu
  FEHLT  - Zeilen der alten Datei, die in den neuen Dateien fehlen (oder seltener vorkommen),
  NEU    - Zeilen der neuen Dateien, die es in der alten Datei nicht gab (oder die öfter vorkommen).
Ist die alte Datei selbst eine der neuen (Program.cs wird kleiner), nennt man sie unter den neuen Dateien mit.

Exit-Code 0: nichts fehlt (NEU ist erlaubt, etwa Klassenkopf oder umbenannte Namen - der Mensch liest die Liste).
Exit-Code 1: Zeilen fehlen. Mit --streng zählt auch NEU als Fehler.
Wer Namen umgestellt hat (gameWorld -> session.GameWorld), sieht diese Zeilen in beiden Listen; eine reine
Umbenennung belegt man mit --ersetze alt=neu (mehrfach möglich, auf Wortgrenzen, in den NEUEN Zeilen rückgängig gemacht).
"""
import argparse
import re
import subprocess
import sys
from collections import Counter

MODIFIERS = re.compile(r"^(?:(?:public|internal|private|protected|static|sealed|readonly)\s+)+")


def read_old(rev, path):
    result = subprocess.run(["git", "show", f"{rev}:{path}"], capture_output=True)
    if result.returncode != 0:
        sys.exit(f"git show {rev}:{path} schlug fehl: {result.stderr.decode('utf-8', 'replace').strip()}")
    return result.stdout.decode("utf-8-sig")


def read_new(path):
    with open(path, "rb") as file:
        return file.read().decode("utf-8-sig")


def normalise(text, undo=()):
    lines = []
    for raw in text.replace("\r\n", "\n").split("\n"):
        line = raw.strip()
        if not line or line.startswith("//") or line.startswith("using ") or line in ("{", "}", "};", "},"):
            continue
        line = MODIFIERS.sub("", line)
        for new, old in undo:
            line = re.sub(rf"(?<![\w.]){re.escape(new)}\b", old, line)
        lines.append(line)
    return lines


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description="Belegt, dass Code nur verschoben wurde.")
    parser.add_argument("alt_rev")
    parser.add_argument("alte_datei")
    parser.add_argument("neue_dateien", nargs="+")
    parser.add_argument("--streng", action="store_true", help="auch NEU-Zeilen sind ein Fehler")
    parser.add_argument("--ersetze", action="append", default=[], metavar="ALT=NEU",
                        help="Umbenennung, die nicht als Änderung zählen soll (z. B. gameWorld=session.GameWorld)")
    args = parser.parse_args()

    renames = []
    for pair in args.ersetze:
        old, _, new = pair.partition("=")
        if not old or not new:
            sys.exit(f"--ersetze erwartet ALT=NEU, bekam '{pair}'")
        renames.append((new, old))

    old_lines = normalise(read_old(args.alt_rev, args.alte_datei))
    new_lines = []
    for path in args.neue_dateien:
        new_lines += normalise(read_new(path), renames)

    old_count, new_count = Counter(old_lines), Counter(new_lines)
    missing = old_count - new_count
    added = new_count - old_count

    found = len(old_lines) - sum(missing.values())
    print(f"Alte Datei: {len(old_lines)} gezählte Zeilen; davon in den neuen Dateien wiedergefunden: {found}.")
    print(f"Neue Dateien: {len(new_lines)} gezählte Zeilen; davon neu: {sum(added.values())}.")
    for line, count in missing.items():
        print(f"FEHLT x{count}: {line}")
    for line, count in added.items():
        print(f"NEU   x{count}: {line}")
    if missing or (args.streng and added):
        sys.exit(1)
    print("Nichts fehlt.")


if __name__ == "__main__":
    main()
