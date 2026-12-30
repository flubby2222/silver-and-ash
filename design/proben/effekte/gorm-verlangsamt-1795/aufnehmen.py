"""Probe #1795: nimmt alle Clips auf (heute, A, B, ohne Zeichen), misst und baut den Film. Debug-Build, --hidden.

  python -X utf8 aufnehmen.py <SilverAndAsh.Game.exe> <arbeitsordner> [--nur <take>,...] [--kein-film]

Einzelbilder liegen nur im Arbeitsordner und werden gelöscht; behalten wird jedes 10. unter sicht/.
Gemessen wird mit dem Python von Blender (NumPy): messen.py.
"""
import os, shutil, subprocess, sys

hier = os.path.dirname(os.path.abspath(__file__))
exe = os.path.abspath(sys.argv[1])
arbeit = os.path.abspath(sys.argv[2])
nur = sys.argv[sys.argv.index('--nur') + 1].split(',') if '--nur' in sys.argv else None
BLENDER_PY = r'D:\Program Files\Blender Foundation\Blender 5.3\5.3\python\bin\python.exe'

# (name, SA_SLOWSIGN, szene)
TAKES = [(f'{mod}-{szene}', '' if mod == 'heute' else mod, f'p1795-{szene}')
         for szene in ('near', 'far', 'both') for mod in ('leer', 'off', 'heute', 'a', 'b')]
TAKES += [('heute-chill', '', 'p1795-chill'), ('heute-ghoul', '', 'p1795-ghoul')]


def lauf(befehl, **kw):
    subprocess.run(befehl, check=True, creationflags=subprocess.BELOW_NORMAL_PRIORITY_CLASS, **kw)


bilder = os.path.join(arbeit, 'bilder')
for name, mod, szene in TAKES:
    if nur and name not in nur:
        continue
    ziel = os.path.join(bilder, name)
    shutil.rmtree(ziel, ignore_errors=True)
    os.makedirs(ziel)
    lauf([exe, '--clip', szene, '--hidden', '--out', ziel], env=dict(os.environ, SA_SLOWSIGN=mod),
         stdout=subprocess.DEVNULL, timeout=600)
    ordner = os.path.join(ziel, szene)
    sicht = os.path.join(arbeit, 'sicht', name)
    shutil.rmtree(sicht, ignore_errors=True)
    os.makedirs(sicht)
    alle = sorted(os.listdir(ordner))
    for datei in alle[::5]:
        shutil.copy(os.path.join(ordner, datei), sicht)
    print(name, len(alle), 'Bilder', flush=True)

for szene in ('near', 'far', 'both'):
    for mod in ('heute', 'a', 'b'):
        ohne = 'leer' if mod == 'heute' else 'off'
        a, b = (os.path.join(bilder, f'{m}-{szene}', f'p1795-{szene}') for m in (ohne, mod))
        if os.path.isdir(a) and os.path.isdir(b):
            lauf([BLENDER_PY, '-I', os.path.join(hier, 'messen.py'), a, b, f'{mod}-{szene}'])

if '--kein-film' not in sys.argv:
    lauf([sys.executable, '-X', 'utf8', os.path.join(hier, 'film.py'), arbeit])
