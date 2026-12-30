"""Hörprobe der Mix-Fassung: Vampiric in A, A3 und Mix, dann Common, Epic und Epic als erster Fund nur im Mix.

Ab Projektwurzel: python -B .../runde-3-mix/film.py --capture [--wurzel <Quellbaum mit sauberem src/>]
Ohne --capture wird nur neu geschnitten (Aufnahmen unter tmp/r3/). Schnitt und Beschriftung aus runde-2/film.py.
"""
import sys
sys.dont_write_bytecode = True
import importlib.util
import os
import shutil
import subprocess
from pathlib import Path

HERE = Path(__file__).resolve().parent
R2 = HERE.parent/'runde-2'
sys.path.insert(0, str(R2))  # runde-2/film.py holt "bauen" von dort
_spec = importlib.util.spec_from_file_location('film_r2', R2/'film.py')
film = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(film)

ROOT, NAMES = film.ROOT, film.NAMES
TMP = ROOT/'tmp/r3'
os.environ['TEMP'] = os.environ['TMP'] = str(ROOT/'tmp/t')
PATCHES = dict(a=HERE.parent/'a.patch', a3=R2/'a3.patch', mix=HERE/'mix.patch')
SOUNDS = dict(a=HERE.parent/'a', a3=R2/'a3', mix=HERE/'mix')
SHOTS = dict(a='5', a3='5', mix='513f')
CLIPS = {'5': 'reveal-vampiric', '1': 'reveal-common', '3': 'reveal-epic', 'f': 'first-find'}


def capture(source):
    def run(*cmd):
        subprocess.run(cmd, check=True, cwd=source)

    run('git', 'diff', '--exit-code', '--', 'src')
    for k, patch in PATCHES.items():
        # Die Aufnahme-Szenen (jeder Tick) kommen für alle aus mix.patch: A und A3 passen dort nicht mehr auf main.
        scenes = ['git', 'apply', '--include=src/SilverAndAsh.Core/*', HERE/'mix.patch']
        drawing = ['git', 'apply', '--include=src/SilverAndAsh.Game/*', patch]
        run(*scenes)
        run(*drawing)
        try:
            run('dotnet', 'build', 'src/SilverAndAsh.Game', '-c', 'Debug', '-m:2',
                '-nodeReuse:false', '-p:NuGetAudit=false', f'-p:RestoreSources={ROOT/"tmp/t"}')
            for scene in SHOTS[k]:
                dest = TMP/f'run{k}{scene}'
                dest.mkdir()
                run(source/'src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe',
                    '--clip', f'chest-{CLIPS[scene]}-clip', '--hidden', '--out', dest)
        finally:
            run(*drawing[:2], '-R', *drawing[2:])
            run(*scenes[:2], '-R', *scenes[2:])


class _Counted:
    """runde-2 zählt fest auf 15 Einstellungen; hier sind es sechs."""

    @staticmethod
    def run(cmd, **options):
        return subprocess.run([str(c).replace("/ 15'", f"/ {sum(map(len, SHOTS.values())):02}'") for c in cmd], **options)


def make():
    film.TITLES = dict(a='A    Einatmen', a3='A3    Wirbel', mix='Mix    Kegel und Wirbel')
    film.scenes = SHOTS.__getitem__
    film.track = lambda k, n: Path(f'{SOUNDS[k]}-{NAMES[n].lower()}.wav')
    film.D, film.TMP, film.sp = HERE, TMP, _Counted
    film.make()


if __name__ == '__main__':
    (ROOT/'tmp/t').mkdir(parents=True, exist_ok=True)
    TMP.mkdir(parents=True, exist_ok=True)
    if '--capture' in sys.argv:
        source = Path(sys.argv[sys.argv.index('--wurzel')+1]).resolve() if '--wurzel' in sys.argv else ROOT
        capture(source)
    make()
    if '--keep' not in sys.argv:
        # Nach dem Schnitt die Einzelbilder und Zwischenstücke weg.
        shutil.rmtree(TMP)
