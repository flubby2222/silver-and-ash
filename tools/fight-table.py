"""Turns the output of the fight bot into the tables of docs/balancing.md.

    python tools/fight-table.py full.txt [...]        runs up to Gorm (fight --seeds): per weapon wins, mean time, mean damage
    python tools/fight-table.py rooms.txt [...]       room comparison (fight --room all): combat rooms together, Gorm alone

Every run counts, also one that ends STUCK or at the TICK LIMIT; "lost to" names those as such. The GORM and WARDEN
ROOMS lines at the end of a fight run become tables of their own.

The files may be UTF-8 or UTF-16 (what ">" of Windows PowerShell 5.1 writes). A file without a single line it reads,
or with a GORM or WARDEN ROOMS line of a form it does not know, ends the tool with an error.

A developer tool, not part of the game: it only reads the files and prints.
"""
import codecs
import collections
import re
import sys

RUN = re.compile(
    r"^seed \d+ (\w+): (WON|LOST|STUCK \(no progress\)|TICK LIMIT) after (\d+):([\d.]+) "
    r".*last damage ([^|]+?) \| damage taken (\d+)"
)
# A run that did not end with the death of the player was not lost to his last damage.
UNFINISHED = {"STUCK (no progress)": "stuck", "TICK LIMIT": "tick limit"}
WARDEN = re.compile(
    r"^WARDEN ROOMS (\w+): (\d+) entered, (\d+) cleared, (\d+) deaths \| ([\d.]+) s and ([\d.]+) damage per room"
    r" \| calls: (\d+) announced, (\d+) broken off, (\d+) done with (\d+) ghouls \((\d+) with fewer\)"
    r" \| blows of called ghouls landed: (\d+), (\d+) within \d+ s after they were out, the soonest after ([\d.]+) s$"
)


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
            runs[weapon].append((end == "WON", int(minutes) * 60 + float(seconds), int(damage), UNFINISHED.get(end, last)))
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


def gorm(lines):
    header = None
    rows = []
    for line in lines:
        if not line.startswith("GORM "):
            continue
        weapon, _, rest = line[len("GORM "):].partition(" ")
        cells = [cell.strip() for cell in rest.split("|")[1:-1]]
        if cells[:1] == ["Gorm fell"]:
            header = cells
        elif header is not None and len(cells) == len(header):
            rows.append([weapon, *cells])
        else:
            sys.exit(f"GORM line of an unknown form: {line}")
    if not rows:
        return False
    print("| weapon | " + " | ".join(header) + " |")
    print("|---" * (len(header) + 1) + "|")
    for row in rows:
        print("| " + " | ".join(row) + " |")
    return True


def wardens(lines):
    rows = []
    for line in lines:
        if not line.startswith("WARDEN ROOMS "):
            continue
        match = WARDEN.match(line)
        if not match:
            sys.exit(f"WARDEN ROOMS line of an unknown form: {line}")
        weapon, entered, cleared, deaths, seconds, damage, announced, broken, done, ghouls, fewer, blows, soon, soonest = match.groups()
        rows.append(
            f"| {weapon} | {entered} | {cleared} | {deaths} | {seconds} | {damage} | {announced}/{broken}/{done} "
            f"| {ghouls} | {fewer} | {blows}/{soon} | {soonest if int(blows) else '-'} |"
        )
    if not rows:
        return False
    print("| weapon | warden rooms entered | cleared | deaths | time per room s | damage per room "
          "| calls announced/broken off/done | ghouls called | calls with fewer | called ghoul blows all/soon | soonest s |")
    print("|---|---|---|---|---|---|---|---|---|---|---|")
    for row in rows:
        print(row)
    return True


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    empty = []
    for path in sys.argv[1:]:
        text = read_lines(path)
        print(f"## {path}")
        # Every reader reads every file: a list, so that none is left out once one has found something.
        found = [reader(text) for reader in (full_runs, rooms, gorm, wardens)]
        if not any(found):
            empty.append(path)
    if empty:
        sys.exit(f"no run or room line in: {', '.join(empty)}")
