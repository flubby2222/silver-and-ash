"""Baut beide Entwuerfe in allen Zustaenden (Issue #1575).

Aufruf: blender --background --python-exit-code 1 --python teleporter_entwuerfe.py -- [--ordner ZIEL] [--nur lichtkrone_aktiv,...] [--flach]
Schreibt je Zustand <entwurf>_<zustand>.glb und .png nach modell/, dazu modell/kennzahlen.json. --flach: ohne gebackene Schattierung
(nur fuer das Vergleichsbild). Knoten wie im Spiel (TeleporterLook): body und crystal; crystal leuchtet, wenn freigeschaltet.
"""
import os
import sys

import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bau  # noqa: E402
import lichtkrone  # noqa: E402
import spiegelkreis  # noqa: E402

ZUSTAENDE = ("ruhend", "aktiv", "gebrauch")
ENTWUERFE = {"lichtkrone": lichtkrone, "spiegelkreis": spiegelkreis}


def main():
    arg = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    ordner = os.path.abspath(arg[arg.index("--ordner") + 1]) if "--ordner" in arg else os.path.join(bau.HIER, "modell")
    nur = arg[arg.index("--nur") + 1].split(",") if "--nur" in arg else None
    zahlen = []
    for name, modul in ENTWUERFE.items():
        for zustand in ZUSTAENDE:
            voll = "%s_%s" % (name, zustand)
            if nur and voll not in nur:
                continue
            bpy.ops.wm.read_factory_settings(use_empty=True)
            netz, maler, ohne = modul.bauen(zustand)
            z = bau.PB.bauen(netz, voll, bau.PALETTE, maler, ordner, schattiert="--flach" not in arg, ohne=ohne, schmutz=.16)
            zahlen.append(z)
            print("STUECK", voll, {k: v for k, v in z.items() if k != "objekte"})
    if not nur:
        bau.PB.kennzahlen_schreiben(zahlen, os.path.join(ordner, "kennzahlen.json"))


main()
