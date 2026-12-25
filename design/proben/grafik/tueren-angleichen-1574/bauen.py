"""Baut alle sechs Tuerfluegel und die Rahmen der Eisen- und der Gittertuer (#1574, Runde 3).

  blender --background --python-exit-code 1 --python bauen.py -- <Ausgabeordner> [--staerke heute|A|B] [--nur name,...]
          [--ohne-schatten]

Fluegel: door_normal, door_locked, door_boss (Bausteine ../tueren-1574), door_merchant, door_loot, door_gate (angleichen.py),
alle in der gewaehlten Malstaerke (stil.py). Rahmen: door_frame_locked_{a,b,c,d}, vorn der Rahmen der Holztuer (rahmen_tief.py)."""
import os
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HIER)
import angleichen as AN  # noqa: E402  (setzt den Suchpfad auf tueren-1574)
import bpy  # noqa: E402
import fluegel_schlank as FS  # noqa: E402
import rahmen_tief as RT  # noqa: E402
import stil  # noqa: E402
import werkzeug as WZ  # noqa: E402
from werkzeug import PB  # noqa: E402

FLUEGEL = {"door_normal": (FS.holztuer, FS.maler_holztuer), "door_locked": (RT.eisentuer, FS.maler_eisentuer),
           "door_boss": (FS.bosstor, FS.maler_bosstor), **AN.STUECKE}


def eisen_malen(maler, schatten):
    """Wie tueren.fluegel_malen: Das Blatt sieht das Schloss nicht, denn die Eisentuer ist dieselbe Datei ohne lock."""
    def fn(netz, normalen):
        blatt = PB.Netz()
        blatt.flaechen = [f for f in netz.flaechen if f["node"] != "lock"]
        alt = PB.schattierung

        def neu(P, N, ganz, boden=True, **kw):
            am_schloss = abs(P[:, 2]) > 0.1
            ao, sch = alt(P, N, blatt, boden, **kw)
            ao[am_schloss], sch[am_schloss] = alt(P[am_schloss], N[am_schloss], ganz, boden, **kw)
            return ao, sch
        PB.schattierung = neu
        try:
            bild, uv, z = PB.malen(netz, maler, WZ.PALETTE, normalen, ppm=64.0, schattiert=schatten, boden=True, schmutz=0.10)
        finally:
            PB.schattierung = alt
        return bild, uv, z["atlas"]
    return fn


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    ziel, schatten = os.path.abspath(a[0]), "--ohne-schatten" not in a
    rahmen = ["door_frame_locked_" + v for v in WZ.wanddateien()]
    nur = a[a.index("--nur") + 1].split(",") if "--nur" in a else list(FLUEGEL) + rahmen
    stil.einschalten(a[a.index("--staerke") + 1] if "--staerke" in a else "B")
    WZ.farben_setzen("heute")
    os.makedirs(ziel, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for name in nur:
        n = PB.Netz()
        if name in FLUEGEL:
            bau, maler = FLUEGEL[name]
            bau(n)
            malen = eisen_malen(maler(), schatten) if name == "door_locked" else AN.malen(maler(), schatten, AN.LOSE.get(name, ()))
            z = WZ.ausgeben(n, name, ziel, malen)
        else:
            m = RT.rahmen(n, WZ.wandkachel(name[-1]))
            z = WZ.ausgeben(n, name, ziel, lambda nz, no: WZ.rahmen_malen(nz, no, m, schatten=schatten))
        for netz in list(bpy.data.meshes):
            bpy.data.meshes.remove(netz)
        assert sum(z["dreiecke"].values()) <= 400, "%s ueber 400 Dreiecke" % name


main()
