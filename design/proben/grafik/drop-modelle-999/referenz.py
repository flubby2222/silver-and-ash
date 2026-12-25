"""Referenzbild: vorhandene Waffen (Ich-Sicht-Modelle, ohne Hand) und angenommene Beute-Stuecke so, wie das Spiel sie legt.

Aufruf: blender --background --python referenz.py -- <absoluter Ausgabeordner>   (TEMP auf einen Ordner auf D:)
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.dirname(HERE))))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import blatt  # noqa: E402
from psx import save_png  # noqa: E402


def main():
    out = sys.argv[sys.argv.index("--") + 1]
    os.makedirs(out, exist_ok=True)
    blatt.start()
    M = os.path.join(ROOT, "assets", "models")
    teile = {}
    teile["klinge"] = blatt.lade_glb(os.path.join(M, "blade_whole.glb"), "klinge")
    blatt.lege_wie_spiel(teile["klinge"], roll=90.0)
    teile["keule"] = blatt.lade_glb(os.path.join(M, "club.glb"), "keule")
    blatt.lege_wie_spiel(teile["keule"])
    teile["axt"] = blatt.lade_glb(os.path.join(M, "hunters_axe.glb"), "axt")
    blatt.lege_wie_spiel(teile["axt"], roll=-90.0)
    teile["peitsche"] = blatt.lade_glb(os.path.join(M, "whip_rest.glb"), "peitsche")
    blatt.lege_wie_spiel(teile["peitsche"])
    sch = os.path.join(ROOT, "design", "proben", "grafik", "drop-modelle-999", "vergleich")
    for n in ("schluessel_a", "silber_a", "phiole_a"):
        teile[n] = blatt.lade_glb(os.path.join(sch, n + ".glb"), n)
    alle = [o for v in teile.values() for o in v]
    namen = list(teile)
    blatt.verstecke(*teile.values())
    for i, n in enumerate(namen):
        lift = {"schluessel_a": 0.18, "phiole_a": 0.12}.get(n, 0.0)
        y = lift if n in ("schluessel_a", "silber_a", "phiole_a") else 0.0
        blatt.platziere(teile[n], (-1.5 + i * 0.5, y, 0), 25)
    save_png(blatt.spiel(alle + blatt.RAUM, 3.0)[::-1], os.path.join(out, "ref_3m.png"))
    for n in namen:
        blatt.verstecke(teile[n])
    for n in ("keule", "axt", "peitsche", "klinge"):
        blatt.platziere(teile[n], (0, 0, 0), 0)
        lo, hi = blatt.ausdehnung(teile[n])
        print("MASS", n, [round(float(v), 3) for v in hi - lo])
        for v in ("vorn", "schräg oben"):
            save_png(blatt.nah(teile[n], v)[::-1], os.path.join(out, f"ref_{n}_{v.replace(' ', '_').replace('ä','ae')}.png"))
        blatt.verstecke(teile[n])


if __name__ == "__main__":
    main()
