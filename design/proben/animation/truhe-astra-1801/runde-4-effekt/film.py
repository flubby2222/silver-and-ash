"""Runde 4: die drei Fassungen aufnehmen, den Film schneiden und die Gegenüberstellung bauen.

Ab Projektwurzel: python -B .../runde-4-effekt/film.py --capture [--wurzel <Quellbaum mit sauberem src/, Stand main>]
Ohne --capture wird nur neu geschnitten (Aufnahmen unter tmp/r4/). --keep behält die Einzelbilder, --messen nimmt zusätzlich die Vergleiche für messen.py auf (4 m, ohne Effekt), --nur e2:common,e3:common nimmt nur diese neu auf.
Schnitt und Beschriftung aus runde-2/film.py, Ton unverändert aus runde-3-mix.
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

ROOT = film.ROOT
TMP = ROOT/'tmp/r4'
os.environ['TEMP'] = os.environ['TMP'] = str(ROOT/'tmp/t')
TITLES = dict(e1='E1    Pixelkegel', e2='E2    Rücklaufende Strahlen', e3='E3    Funkenwirbel')
FILM = ('vampiric', 'common')  # im Film, in dieser Reihenfolge
SIDE = 'vampiric-side'  # für die Gegenüberstellung schräg
SCENE = {'vampiric': '5', 'common': '1'}


def run(*cmd, cwd):
    subprocess.run([str(c) for c in cmd], check=True, cwd=cwd)


def clip(source, k, scene):
    """Ein Clip; jedes Bild muss 1280x720 sein: Ein verstecktes Fenster kann sich während des Laufs verstellen."""
    size = (1280).to_bytes(4, 'big') + (720).to_bytes(4, 'big')
    for _ in range(4):
        dest = TMP/k/scene
        shutil.rmtree(dest, ignore_errors=True)
        dest.mkdir(parents=True)
        run(source/'src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe',
            '--clip', f'chest-reveal-{scene}-clip', '--hidden', '--out', dest, cwd=source)
        if all(f.read_bytes()[16:24] == size for f in dest.glob('*/frame-*.png')):
            return
        print(k, scene, 'falsche Bildgröße, noch einmal', flush=True)
    raise SystemExit(f'{k} {scene}: Bildgröße nach vier Läufen falsch')


def capture(source, measure, only):
    run('git', 'diff', '--exit-code', '--', 'src', cwd=source)
    scenes = HERE/'szenen.patch'
    run('git', 'apply', scenes, cwd=source)
    try:
        # heute: nur die Aufnahme-Szenen. leer (--messen): ohne Atem-Effekt, als Vergleich für messen.py.
        wanted = dict(heute=('vampiric', SIDE), **{k: (*FILM, SIDE) for k in TITLES})
        if measure:
            wanted = {k: (*v, 'vampiric-far') for k, v in wanted.items()} | dict(leer=('vampiric', 'vampiric-far'))
        if only:  # z. B. e2:common,e2:vampiric – nur diese neu, der Rest aus dem letzten Lauf mit --keep
            wanted = {k: tuple(s for s in v if f'{k}:{s}' in only) for k, v in wanted.items()}
            wanted = {k: v for k, v in wanted.items() if v}
        for k, shots in wanted.items():
            patch = None if k == 'heute' else HERE/f'{k}.patch'
            if patch:
                run('git', 'apply', patch, cwd=source)
            try:
                run('dotnet', 'build', 'src/SilverAndAsh.Game', '-c', 'Debug', '-m:2',
                    '-nodeReuse:false', '-p:NuGetAudit=false', cwd=source)
                for scene in shots:
                    clip(source, k, scene)
                    print('aufgenommen', k, scene, flush=True)
            finally:
                if patch:
                    run('git', 'apply', '-R', patch, cwd=source)
    finally:
        run('git', 'apply', '-R', scenes, cwd=source)


def frame(k, scene, tick):
    folder, = (TMP/k/scene).glob('chest-*-clip')
    return folder/f'frame-{tick:04d}.png'


def sheet(rows, out, crop='400:420:440:150', zoom=2):
    """rows: Liste von Zeilen, je Zeile Liste von (Bild, Beschriftung). Gleicher Ausschnitt, gleiche Vergrößerung."""
    tiles = [tile for row in rows for tile in row]
    cols = len(rows[0])
    args = ['ffmpeg', '-v', 'error', '-nostdin', '-y']
    for path, _ in tiles:
        args += ['-i', path]
    graph = ''
    for i, (_, label) in enumerate(tiles):
        graph += (f'[{i}]crop={crop},scale=iw*{zoom}:ih*{zoom}:flags=neighbor,format=rgb24,'
                  'pad=iw+6:ih+52:3:49:color=0x100f16,'
                  f"drawtext=fontfile=arialbd.ttf:text='{label}':fontsize=28:fontcolor=0xffdea6:x=14:y=11[c{i}];")
    widths = '|'.join(f'{"+".join(["w0"]*(i % cols)) or 0}_{"+".join(["h0"]*(i//cols)) or 0}' for i in range(len(tiles)))
    graph += ''.join(f'[c{i}]' for i in range(len(tiles))) + f'xstack=inputs={len(tiles)}:layout={widths}'
    run(*args, '-filter_complex', graph, '-frames:v', '1', out, cwd=film.FONT)


def compare():
    # Der Atem vor Schlag 5 hat die Farbe von Schlag 4: daneben die heutigen Strahlen genau dieses Schlags.
    today = (frame('heute', 'vampiric', 228), 'Heute   Strahlen beim 4. Schlag')
    ticks = dict(e1=251, e2=249, e3=250)
    sheet([[(frame(k, 'vampiric', ticks[k]), f'{TITLES[k][:2]}   Atem vor dem 5. Schlag'), today] for k in TITLES], HERE/'vergleich.png')
    sheet([[(frame(k, 'vampiric-side', ticks[k]), f'{TITLES[k][:2]}   45 Grad') for k in TITLES]
           + [(frame('heute', 'vampiric-side', 228), 'Heute, 45 Grad')]], HERE/'schraeg.png')


class _Counted:
    """runde-2 zählt fest auf 15 Einstellungen; hier sind es sechs."""

    @staticmethod
    def run(cmd, **options):
        return subprocess.run([str(c).replace("/ 15'", "/ 06'") for c in cmd], **options)


def make():
    for k in TITLES:
        for scene in FILM:
            link = TMP/f'run{k}{SCENE[scene]}'
            shutil.rmtree(link, ignore_errors=True)
            shutil.copytree(TMP/k/scene, link, copy_function=os.link)
    film.TITLES = TITLES
    film.scenes = lambda k: ''.join(SCENE[s] for s in FILM)
    film.track = lambda k, n: HERE.parent/'runde-3-mix'/f'mix-{film.NAMES[n].lower()}.wav'
    film.D, film.TMP, film.sp = HERE, TMP, _Counted
    film.make()


if __name__ == '__main__':
    (ROOT/'tmp/t').mkdir(parents=True, exist_ok=True)
    TMP.mkdir(parents=True, exist_ok=True)
    if '--capture' in sys.argv:
        source = Path(sys.argv[sys.argv.index('--wurzel')+1]).resolve() if '--wurzel' in sys.argv else ROOT
        only = sys.argv[sys.argv.index('--nur')+1].split(',') if '--nur' in sys.argv else []
        capture(source, '--messen' in sys.argv, only)
    make()
    compare()
    if '--keep' not in sys.argv:
        shutil.rmtree(TMP)
