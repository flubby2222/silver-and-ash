"""Turns the output of the fight bot into the tables of docs/balancing.md.

    python tools/fight-table.py full.txt [...]        runs up to Gorm (fight --seeds): per weapon wins, mean time, mean damage
    python tools/fight-table.py rooms.txt [...]       room comparison (fight --room all): combat rooms together, Gorm alone

A developer tool, not part of the game: it only reads the files and prints.
"""
import collections
import re
import sys

RUN = re.compile(r"^seed \d+ (\w+): (\w+) after (\d+):([\d.]+) .*last damage ([^|]+?) \| damage taken (\d+)")


def full_runs(lines):
    runs = collections.defaultdict(list)
    for line in lines:
        match = RUN.match(line)
        if match:
            weapon, end, minutes, seconds, last, damage = match.groups()
            runs[weapon].append((end == "WON", int(minutes) * 60 + float(seconds), int(damage), last))
    if not runs:
        return
    print("| weapon | wins | time s | damage taken | lost to |")
    print("|---|---|---|---|---|")
    for weapon, results in runs.items():
        count = len(results)
        wins = sum(won for won, _, _, _ in results)
        time = sum(seconds for _, seconds, _, _ in results) / count
        damage = sum(taken for _, _, taken, _ in results) / count
        lost = ", ".join(last for won, _, _, last in results if not won) or "-"
        print(f"| {weapon} | {wins}/{count} | {time:.0f} | {damage:.0f} | {lost} |")


def rooms(lines):
    # [survived, fought, cleared, seconds of the cleared, damage of all]
    totals = collections.defaultdict(lambda: [0, 0, 0, 0.0, 0.0])
    for line in lines:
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
        return
    print("| rooms | way | reaction s | fights | cleared | deaths | time s | damage taken |")
    print("|---|---|---|---|---|---|---|---|")
    for (kind, way, reaction), (survived, fought, cleared, seconds, damage) in sorted(totals.items()):
        time = f"{seconds / cleared:.1f}" if cleared else "-"
        print(f"| {kind} | {way} | {reaction} | {fought} | {cleared} | {fought - survived} | {time} | {damage / fought:.0f} |")


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    for path in sys.argv[1:]:
        with open(path, encoding="utf-8", errors="replace") as file:
            text = file.read().splitlines()
        print(f"## {path}")
        full_runs(text)
        rooms(text)
