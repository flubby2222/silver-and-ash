"""Baut die Tueren und Steinrahmen des Spiels (Issue #1574, Fassung A). Aufgerufen von door.py (Holz- und verschlossene
Tuer) und boss_portal.py (Bosstor); von Hand fuer Zwischenstaende:

  blender --background --python tools/models/tuer_bauen.py -- <Ausgabeordner> [--nur name,...] [--ohne-schatten]
          [--farben heute|altholz] [--form schlank|voll]

Dateien: door_normal (leaf_a, leaf_b), door_locked (leaf und lock; die Eisentuer ist dieselbe Datei ohne lock), door_boss
(leaf_a, leaf_b), door_frame_{normal,locked,boss}_{a,b,c,d} (portal_front, portal_back). Fluegel: tuer_fluegel_schlank.py,
Stein: tuer_rahmen_schlank.py (beide auf tuer_fluegel.py und tuer_rahmen.py), gemeinsames Werkzeug: tuer_werkzeug.py; gemessen wird mit tuer_messen.py. Die Fluegelfarben "heute" sind die
des Spiels; "altholz" ist die abgelehnte Fassung B der Probe. Die Form "schlank" hat hoechstens 400 Dreiecke je Datei; "voll"
ist die erste Fassung (808 bis 1560 je Tuer), vom Menschen als zu viel abgelehnt und nur als Baustein aufgehoben. Alles per Skript, nichts heruntergeladen."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tuer_werkzeug as WZ  # noqa: E402
import bpy  # noqa: E402
import tuer_fluegel as FL  # noqa: E402
import tuer_fluegel_schlank as FS  # noqa: E402
import tuer_rahmen as RA  # noqa: E402
import tuer_rahmen_schlank as RS  # noqa: E402


def ohne_schloss(netz):
    """Schattierung des Blattes ohne den Knoten lock: Die Eisentuer ist dieselbe Datei ohne Schloss und duerfte sonst dessen
    Schatten behalten. Nur das Schloss selbst (|z| > 0,1) sieht das ganze Netz."""
    ganz, blatt = WZ.PB.Netz(), WZ.PB.Netz()
    ganz.flaechen = netz.flaechen
    blatt.flaechen = [f for f in netz.flaechen if f["node"] != "lock"]
    alt = WZ.PB.schattierung

    def fn(P, N, _netz, boden=True, **kw):
        am_schloss = abs(P[:, 2]) > 0.1
        ao, sch = alt(P, N, blatt, boden, **kw)
        ao[am_schloss], sch[am_schloss] = alt(P[am_schloss], N[am_schloss], ganz, boden, **kw)
        return ao, sch
    return alt, fn


def fluegel_malen(maler, schatten):
    def fn(netz, normalen):
        alt, neu = ohne_schloss(netz)
        if any(f["node"] == "lock" for f in netz.flaechen):
            WZ.PB.schattierung = neu
        try:
            bild, uv, z = WZ.PB.malen(netz, maler, WZ.PALETTE, normalen, ppm=64.0, schattiert=schatten, boden=True, schmutz=0.10)
        finally:
            WZ.PB.schattierung = alt
        print("  Fluegel: %.0f px/m" % z["ppm"])
        return bild, uv, z["atlas"]
    return fn


def bauen(ziel, nur=None, schatten=True, farben="heute", schlank=True):
    """Baut nach ziel; nur: Anfaenge der Dateinamen (None: alle)."""
    WZ.farben_setzen(farben)
    ziel = os.path.abspath(ziel)                              # Blender loest Bildpfade sonst gegen C: auf
    F, R = (FS, RS) if schlank else (FL, RA)
    os.makedirs(ziel, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    will = lambda n: nur is None or any(n.startswith(x) for x in nur)      # noqa: E731
    for name, bau, maler in (("door_normal", F.holztuer, F.maler_holztuer), ("door_locked", F.eisentuer, F.maler_eisentuer),
                             ("door_boss", F.bosstor, F.maler_bosstor)):
        if will(name):
            n = WZ.PB.Netz()
            bau(n)
            WZ.ausgeben(n, name, ziel, fluegel_malen(maler(), schatten))
    for v in WZ.wanddateien():
        kachel = WZ.wandkachel(v)
        for art, name in (("spitz", "door_frame_normal"), ("schulter", "door_frame_locked"), ("boss", "door_frame_boss")):
            if not will("%s_%s" % (name, v)):
                continue
            n = WZ.PB.Netz()
            if art == "boss":
                R.bossportal(n)
                m = R.maler_boss(kachel)
            else:
                if art == "spitz":
                    R.einzelrahmen(n, R.spitz_vorn(), *([] if schlank else [FL.S_N]), FL.P_N, FL.PF_N, FL.NISCHE)
                else:
                    R.einzelrahmen(n, R.schulter_vorn(), *([] if schlank else [FL.S_L]), FL.P_L, FL.PF_L, FL.NISCHE)
                m = R.maler_einzel(kachel, art)
            WZ.ausgeben(n, "%s_%s" % (name, v), ziel, lambda nz, no: WZ.rahmen_malen(nz, no, m, schatten=schatten))


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    wert = lambda name, sonst: a[a.index(name) + 1] if name in a else sonst      # noqa: E731
    nur = wert("--nur", None)
    bauen(a[0], nur.split(",") if nur else None, "--ohne-schatten" not in a, wert("--farben", "heute"),
          wert("--form", "schlank") == "schlank")


if __name__ == "__main__":
    main()
