"""Speicherbelegung je Tick: welche Methoden von Core legen im Kampf wie viele Bytes an? (Issue #661)

  python -X utf8 tools/belegung.py [--stand <git-stand>] [--raum combat/pillars] [--seeds 1..3] [--tiefe 1]
                                   [--gegner 1] [--zeilen 40] [--arbeit tmp/belegung] [--nur-summe]
                                   [--bot "boss --seeds 1..3"]

Kopiert Core und den Bot des Standes (ohne --stand: den Arbeitsordner) nach --arbeit, setzt in der KOPIE an den Anfang
jeder Methode von Core einen Messpunkt und laesst den Bot die Raeume kaempfen (BotRun fight --room). Gezaehlt werden nur
Bytes innerhalb von GameWorld.Tick (was der Bot selbst anlegt, zaehlt nicht), nur in Ticks mit mindestens --gegner lebenden
Gegnern, die nicht mehr versteckt sind. Ein zweiter Lauf ohne Messpunkte (allein mit --nur-summe) zeigt die wahre Summe.

Ausgabe: Bytes je Tick (Mittel, Median, groesster Tick), Pruefsumme ueber die Orte aller Figuren je Tick (gleich heisst:
gleicher Spielverlauf) und die Methoden nach eigenen Bytes ("eigen" ohne, "gesamt" mit den Methoden, die sie aufruft),
danach dieselben fuer den groessten Tick. Dazu aus dem Lauf ohne Messpunkte, wie lange die Ticks dauern, wie oft und wie
lange die Speicherbereinigung (Garbage Collection) dabei anhielt, und die zehn Ticks mit den meisten Bytes (Issue #1733). Ein Iterator (yield) und seine Bytes zaehlen bei der Methode, die ihn aufruft.
--bot spielt statt der Raeume einen anderen Modus des Bots, etwa ganze Ebenen.

Fuer vorher/nachher als --stand den Commit nennen, von dem der Branch abgeht (git merge-base HEAD origin/main), nicht
origin/main: Der wandert, sobald eine andere Sitzung holt, und dann vergleicht man fremde Aenderungen mit.
"""
import argparse, io, os, shutil, subprocess, sys, tarfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PARTS = ['src/SilverAndAsh.Core', 'tools/SilverAndAsh.BotRun', 'assets/rooms', 'assets/models', 'assets/balance.json', 'Directory.Build.props', 'global.json']
TICK = 'world.Tick(input);'
QUIET = ['-c', 'Release', '-m:2', '-nodeReuse:false', '-v', 'q', '-nologo', '-p:TreatWarningsAsErrors=false', '-p:WarningLevel=0',
         '-p:EnforceCodeStyleInBuild=false', '-p:RunAnalyzers=false']


def run(*command):
    done = subprocess.run(command, capture_output=True, text=True, encoding='utf-8', errors='replace')
    if done.returncode:
        sys.exit(f'{" ".join(command[:4])} endete mit {done.returncode}:\n{(done.stdout + done.stderr)[-4000:]}')
    return done


def copy(ref, target):
    """Die Teile des Standes nach target; ein alter Inhalt dort ist die eigene Kopie vom letzten Mal."""
    if os.path.isdir(target):
        if not os.path.exists(os.path.join(target, 'BELEGUNG')):
            sys.exit(f'{target} ist keine Messkopie dieses Skripts - anderen Ordner mit --arbeit nennen.')
        shutil.rmtree(target)
    os.makedirs(target)
    open(os.path.join(target, 'BELEGUNG'), 'w').close()
    if ref:
        packed = subprocess.run(['git', '-C', ROOT, 'archive', ref, '--', *PARTS], capture_output=True)
        if packed.returncode:
            sys.exit(packed.stderr.decode('utf-8', 'replace'))
        with tarfile.open(fileobj=io.BytesIO(packed.stdout)) as tar:
            tar.extractall(target, filter='data')
        return
    for part in PARTS:
        source, goal = os.path.join(ROOT, part), os.path.join(target, part)
        os.makedirs(os.path.dirname(goal), exist_ok=True)
        if os.path.isdir(source):
            shutil.copytree(source, goal, ignore=shutil.ignore_patterns('bin', 'obj'))
        else:
            shutil.copy2(source, goal)


def build(ref, work, measured):
    """Eine Kopie mit (measured) oder ohne Messpunkte, gebaut; gibt den Pfad des Bots zurueck."""
    target = os.path.join(work, 'gemessen' if measured else 'schlicht')
    copy(ref, target)
    core = os.path.join(target, 'src', 'SilverAndAsh.Core')
    tool = os.path.join(work, 'instrument')
    run('dotnet', 'build', os.path.join(ROOT, 'tools', 'belegung', 'instrument'), '-o', tool, *QUIET)
    print(run('dotnet', os.path.join(tool, 'Instrument.dll'), core, *([] if measured else ['plain'])).stdout.strip())
    shutil.copy2(os.path.join(ROOT, 'tools', 'belegung', 'AllocationProbe.cs'), core)
    play = os.path.join(target, 'tools', 'SilverAndAsh.BotRun', 'Play.cs')
    with open(play, encoding='utf-8', newline='') as file:
        text = file.read()
    if text.count(TICK) != 1:
        sys.exit(f'In Play.cs steht "{TICK}" {text.count(TICK)}-mal statt einmal - das Skript anpassen.')
    with open(play, 'w', encoding='utf-8', newline='') as file:
        file.write(text.replace(TICK, f'var begun = AllocationProbe.Begin(world); {TICK} AllocationProbe.End(world, begun);'))
    out = os.path.join(target, 'bot')
    run('dotnet', 'build', os.path.join(target, 'tools', 'SilverAndAsh.BotRun'), '-o', out, *QUIET)
    return os.path.join(out, 'SilverAndAsh.BotRun.dll'), target


def play(bot, target, bot_args, enemies):
    """Laesst den Bot spielen; gibt seine Ausgabe und die Messzeilen zurueck."""
    result = os.path.join(target, 'messung.txt')
    env = dict(os.environ, BELEGUNG_AUSGABE=result, BELEGUNG_GEGNER=str(enemies))
    done = subprocess.run(['dotnet', bot, *bot_args, '--repo', target], capture_output=True, text=True, encoding='utf-8',
                          errors='replace', env=env)
    if done.returncode not in (0, 1) or not os.path.exists(result):
        sys.exit(f'Der Bot endete mit {done.returncode}:\n{(done.stdout + done.stderr)[-4000:]}')
    with open(result, encoding='utf-8') as file:
        return done.stdout, [line.rstrip('\n').split('\t') for line in file]


def summary(name, rows):
    checksum = next(row for row in rows if row[0] == 'checksum')
    ticks = next(row for row in rows if row[0] == 'ticks')
    print(f'{name}: {ticks[1]} Ticks gezaehlt, Bytes je Tick: Mittel {ticks[2]}, Median {ticks[3]}, groesster {ticks[4]}; '
          f'Pruefsumme {checksum[1]} ueber {checksum[2]} Ticks')


def pauses(rows):
    """Dauer der Ticks, Pausen der Speicherbereinigung und die Ticks mit den meisten Bytes."""
    times = next(row for row in rows if row[0] == 'times')
    over = next(row for row in rows if row[0] == 'over')
    print(f'Dauer je Tick in ms: Median {times[1]}, 99 % {times[2]}, 99,9 % {times[3]}, laengster {times[4]}; '
          f'Speicherbereinigung in diesen Ticks: {times[5]} mal, davon Stufe 1 und 2 {times[6]}, Stufe 2 {times[7]}, zusammen {times[8]} ms')
    print(f'Ticks ueber 100 000 Bytes: {over[1]}, ueber 500 000 Bytes: {over[2]}')
    print('\n| groesste Ticks: Bytes | ms | Spiel | Tick |\n|---|---|---|---|')
    for _, size, took, world, tick in (row for row in rows if row[0] == 'large'):
        print(f'| {size} | {took} | {world} | {tick} |')


def main():
    ask = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ask.add_argument('--stand')
    ask.add_argument('--raum', default='combat/pillars')
    ask.add_argument('--seeds', default='1..3')
    ask.add_argument('--tiefe', default='1')
    ask.add_argument('--gegner', type=int, default=1)
    ask.add_argument('--zeilen', type=int, default=40)
    ask.add_argument('--arbeit', default=os.path.join(ROOT, 'tmp', 'belegung'))
    ask.add_argument('--nur-summe', action='store_true')
    ask.add_argument('--bot')
    args = ask.parse_args()
    work = os.path.abspath(args.arbeit)
    bot_args = args.bot.split() if args.bot else ['fight', '--room', args.raum, '--seeds', args.seeds, '--depth', args.tiefe]
    commit = subprocess.run(['git', '-C', ROOT, 'rev-parse', '--short', args.stand or 'HEAD'], capture_output=True, text=True).stdout.strip()
    print(f'Stand: {commit}' + ('' if args.stand else ' und der Arbeitsordner'))

    bot, target = build(args.stand, work, measured=False)
    output, rows = play(bot, target, bot_args, args.gegner)
    print(output)
    summary('Ohne Messpunkte', rows)
    pauses(rows)
    if args.nur_summe:
        return

    bot, target = build(args.stand, work, measured=True)
    _, rows = play(bot, target, bot_args, args.gegner)
    summary('Mit Messpunkten', rows)
    methods = sorted((row for row in rows if row[0] == 'method'), key=lambda row: -float(row[1]))
    print('\n| eigen B/Tick | gesamt B/Tick | Aufrufe/Tick | Methode | Stelle |\n|---|---|---|---|---|')
    for _, own, whole, calls, _, name, place in methods[:args.zeilen]:
        print(f'| {own} | {whole} | {calls} | {name} | {place} |')
    print('\n| groesster Tick: eigen B | Methode | Stelle |\n|---|---|---|')
    for row in sorted(methods, key=lambda row: -int(row[4]))[:10]:
        print(f'| {row[4]} | {row[5]} | {row[6]} |')


main()
