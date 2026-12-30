"""Turns the output of the fight bot into the tables of docs/balancing.md.

    python tools/fight-table.py full.txt [...]        runs up to Gorm (fight --seeds): per weapon wins, mean time, mean damage
    python tools/fight-table.py rooms.txt [...]       room comparison (fight --room all): combat rooms together, Gorm alone

The files may be UTF-8 or UTF-16 (what ">" of Windows PowerShell 5.1 writes). A file without a single run or room
line ends the tool with an error.

A developer tool, not part of the game: it only reads the files and prints.
"""
import codecs
import collections
import re
import sys

RUN = re.compile(r"^seed \d+ (\w+): (\w+) after (\d+):([\d.]+) .*last damage ([^|]+?) \| damage taken (\d+)")


def read_lines(path):
    with open(path, "rb") as file:
        raw = file.read()
    utf16 = raw.startswith((codecs.BOM_UTF16_LE, codecs.BOM_UTF16_BE))
    return raw.decode("utf-16" if utf16 else "utf-8-sig", errors="replace").splitlines()


def full_runs(lines):
    runs = collections.defaultdict(list)
    for line in lines:
        match = RUN.match(line)
        if match:
            weapon, end, minutes, seconds, last, damage = match.groups()
            runs[weapon].append((end == "WON", int(minutes) * 60 + float(seconds), int(damage), last))
    if not runs:
        return False
    print("| weapon | wins | time s | damage taken | lost to |")
    print("|---|---|---|---|---|")
    for weapon, results in runs.items():
        count = len(results)
        wins = sum(won for won, _, _, _ in results)
        time = sum(seconds for _, seconds, _, _ in results) / count
        damage = sum(taken for _, _, taken, _ in results) / count
        lost = ", ".join(last for won, _, _, last in results if not won) or "-"
        print(f"| {weapon} | {wins}/{count} | {time:.0f} | {damage:.0f} | {lost} |")
    return True


def rooms(lines):
    # [survived, fought, cleared, seconds of the cleared, damage of all]
    totals = collections.defaultdict(lambda: [0, 0, 0, 0.0, 0.0])
    for line in lines:
        # A table row begins with its first stroke; "GORM <weapon> | ..." lines of whole runs are none (issue #1803).
        if not line.startswith("|"):
            continue
        cells = [cell.strip() for cell in line.split("|")[1:-1]]
        if len(cells) != 10 or cells[0] in ("room", "all rooms") or cells[0].startswith("---"):
            continue
        room, way, reaction = cells[:3]
        survived, fought = (int(part) for part in cells[3].split()[0].split("/"))
        cleared = int(cells[4].split("/")[0])
        total = totals[("Gorm" if room.startswith("boss/") else "combat", way, reaction)]
        total[0] += survived
        total[1] += fought
        total[2] += cleared
        total[3] += 0.0 if cells[5] == "-" else float(cells[5]) * cleared
        total[4] += float(cells[6]) * fought
    if not totals:
        return False
    print("| rooms | way | reaction s | fights | cleared | deaths | time s | damage taken |")
    print("|---|---|---|---|---|---|---|---|")
    for (kind, way, reaction), (survived, fought, cleared, seconds, damage) in sorted(totals.items()):
        time = f"{seconds / cleared:.1f}" if cleared else "-"
        print(f"| {kind} | {way} | {reaction} | {fought} | {cleared} | {fought - survived} | {time} | {damage / fought:.0f} |")
    return True


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    empty = []
    for path in sys.argv[1:]:
        text = read_lines(path)
        print(f"## {path}")
        found_runs = full_runs(text)
        found_rooms = rooms(text)
        if not (found_runs or found_rooms):
            empty.append(path)
    if empty:
        sys.exit(f"no run or room line in: {', '.join(empty)}")
