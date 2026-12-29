"""Startet Blender ohne Fenster mit einem Python-Skript (Issue #500).

    python tools/blender-start.py --temp tmp/t skript.py [-- Argumente fuer das Skript]

    --temp ORDNER    TEMP, TMP und TMPDIR von Blender (wird angelegt). Ohne ihn schreibt Blender nach C:.
    --blend DATEI    .blend, die vor dem Skript geladen wird
    --threads N      Zahl der Threads (Blender -t), sonst alle Kerne
    --blender EXE    anderes Blender; sonst die Umgebungsvariable BLENDER, dann PATH, dann die neueste Fassung unter
                     "Blender Foundation" in den Programm-Ordnern

Blender laeuft mit niedrigem Vorrang (BELOW_NORMAL, wie 'nice -n 10'), die Ausgabe erscheint wie gewohnt.
Rueckgabewert ist der von Blender. Ein Python-Fehler im Skript ergibt 1 (--python-exit-code 1); ohne das endet Blender
trotz Abbruch mit 0, und man beurteilt veraltete Bilder. sys.exit(n) im Skript ergibt n. 2: gar nicht gestartet.
"""

import argparse
import glob
import os
import re
import shutil
import subprocess
import sys


def installierte():
    """blender.exe unter den Programm-Ordnern, die neueste Fassung zuletzt."""
    wurzeln = [os.environ.get("ProgramFiles"), r"C:\Program Files", r"D:\Program Files"]
    funde = set()
    for wurzel in filter(None, wurzeln):
        funde.update(glob.glob(os.path.join(wurzel, "Blender Foundation", "Blender*", "blender.exe")))
    return sorted(funde, key=lambda p: [int(z) for z in re.findall(r"\d+", os.path.basename(os.path.dirname(p)))])


def blender_finden(angegeben):
    """Der Pfad zu Blender oder None. Ein ausdruecklich genannter Pfad wird nie still durch einen anderen ersetzt."""
    genannt = angegeben or os.environ.get("BLENDER")
    if genannt:
        return genannt if os.path.isfile(genannt) else shutil.which(genannt)
    gefunden = shutil.which("blender")
    if gefunden:
        return gefunden
    fassungen = installierte()
    return fassungen[-1] if fassungen else None


def befehl(blender, skript, blend=None, threads=None, argumente=()):
    teile = [blender, "--background"]
    if threads:
        teile += ["-t", str(threads)]
    if blend:
        teile.append(blend)
    teile += ["--python-exit-code", "1", "--python", skript]
    if argumente:
        teile += ["--", *argumente]
    return teile


def main(argv):
    if "--" in argv:
        trenner = argv.index("--")
        eigene, argumente = argv[:trenner], argv[trenner + 1:]
    else:
        eigene, argumente = argv, []
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter,
                                     usage="%(prog)s --temp ORDNER [Optionen] SKRIPT [-- ARGUMENTE]")
    parser.add_argument("skript")
    parser.add_argument("--temp", required=True)
    parser.add_argument("--blend")
    parser.add_argument("--threads", type=int)
    parser.add_argument("--blender")
    args = parser.parse_args(eigene)

    blender = blender_finden(args.blender)
    if not blender:
        parser.error(f"Blender nicht gefunden: {args.blender or os.environ.get('BLENDER') or 'kein Ort passt'}")
    for datei in filter(None, (args.skript, args.blend)):
        if not os.path.isfile(datei):
            parser.error(f"Datei fehlt: {datei}")

    temp = os.path.abspath(args.temp)
    os.makedirs(temp, exist_ok=True)
    umgebung = dict(os.environ, TEMP=temp, TMP=temp, TMPDIR=temp)
    vorrang = getattr(subprocess, "BELOW_NORMAL_PRIORITY_CLASS", 0)
    ohne_fenster = getattr(subprocess, "CREATE_NO_WINDOW", 0)

    sys.stdout.flush()
    # The handles are passed on by name: without them a process without a window would lose its output.
    lauf = subprocess.run(befehl(blender, args.skript, args.blend, args.threads, argumente), env=umgebung,
                          stdin=subprocess.DEVNULL, stdout=sys.stdout, stderr=sys.stderr,
                          creationflags=vorrang | ohne_fenster)
    code = lauf.returncode
    # A crash code like 0xC0000005 does not fit into a signed exit code; the same bits, seen as signed, do.
    return code - (1 << 32) if code >= 1 << 31 else code


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))
