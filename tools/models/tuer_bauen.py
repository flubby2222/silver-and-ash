"""Baut die Tueren und Steinrahmen des Spiels (Issue #1574). Aufgerufen von door.py (Holz-, Eisen-, Haendler-, Beuteraum-
und Gittertuer) und boss_portal.py (Bosstor); von Hand fuer Zwischenstaende:

  blender --background --python tools/models/tuer_bauen.py -- <Ausgabeordner> [--nur name,...] [--ohne-schatten]
          [--farben heute|altholz] [--form schlank|voll] [--staerke heute|A|B] [--eisenrahmen tief|schulter]

Fluegel: door_normal (leaf_a, leaf_b), door_locked (leaf und lock; die Eisentuer ist dieselbe Datei ohne lock), door_boss
(leaf_a, leaf_b), door_merchant, door_loot und door_gate (Knoten in tuer_weitere.py). Stein: door_frame_{normal,locked,
boss}_{a,b,c,d} (portal_front, portal_back); door_frame_locked traegt Eisen- und Gittertuer, vorn der Rahmen der Holztuer,
hinten eine offene Nische (tuer_rahmen_tief.py). Formen: tuer_fluegel_schlank.py und tuer_rahmen_schlank.py (auf
tuer_fluegel.py und tuer_rahmen.py), Malweise der Fluegel: tuer_stil.py, gemeinsames Werkzeug: tuer_werkzeug.py; gemessen
wird mit tuer_messen.py.

Voreinstellung ist, was der Mensch am 25.12.2026 abgenommen hat. Als Bausteine aufgehoben: Farben "altholz" (abgelehnte
Fassung B der ersten Probe), Form "voll" (808 bis 1560 Dreiecke je Tuer, zu viel), Staerke "heute" und "A" (mehr Comic-Look)
und der Eisenrahmen "schulter" (eigener Schulterbogen der Eisentuer). Alles per Skript, nichts heruntergeladen."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import tuer_werkzeug as WZ  # noqa: E402
import bpy  # noqa: E402
import tuer_fluegel as FL  # noqa: E402
import tuer_fluegel_schlank as FS  # noqa: E402
import tuer_rahmen as RA  # noqa: E402
import tuer_rahmen_schlank as RS  # noqa: E402
import tuer_rahmen_tief as RT  # noqa: E402
import tuer_stil  # noqa: E402
import tuer_weitere as WT  # noqa: E402

HOECHSTENS = 400                                             # Dreiecke je Datei, Richtwert der Art Bible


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


def einzelner_rahmen(n, art, kachel, schlank):
    """Rahmen einer Zelle: "spitz" (Holztuer), "tief" (Eisen- und Gittertuer) oder "schulter" (frueherer Eisenrahmen)."""
    if art == "tief":
        return RT.rahmen(n, kachel)
    R = RS if schlank else RA
    if art == "spitz":
        R.einzelrahmen(n, R.spitz_vorn(), *([] if schlank else [FL.S_N]), FL.P_N, FL.PF_N, FL.NISCHE)
    else:
        R.einzelrahmen(n, R.schulter_vorn(), *([] if schlank else [FL.S_L]), FL.P_L, FL.PF_L, FL.NISCHE)
    return R.maler_einzel(kachel, art)


def bauen(ziel, nur=None, schatten=True, farben="heute", schlank=True, staerke="B", eisenrahmen="tief"):
    """Baut nach ziel; nur: Anfaenge der Dateinamen (None: alle)."""
    WZ.farben_setzen(farben)
    ziel = os.path.abspath(ziel)                              # Blender loest Bildpfade sonst gegen C: auf
    eisenrahmen = eisenrahmen if schlank else "schulter"
    F, R = (FS, RS) if schlank else (FL, RA)
    os.makedirs(ziel, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    will = lambda n: nur is None or any(n.startswith(x) for x in nur)      # noqa: E731

    def ausgeben(n, name, malen):
        z = WZ.ausgeben(n, name, ziel, malen)
        for netz in list(bpy.data.meshes):                    # Namen frei machen, sonst heisst der naechste Knoten leaf.001
            bpy.data.meshes.remove(netz)
        assert not schlank or sum(z["dreiecke"].values()) <= HOECHSTENS, "%s ueber %d Dreiecke" % (name, HOECHSTENS)

    eisentuer = RT.eisentuer if eisenrahmen == "tief" else F.eisentuer
    fluegel = {"door_normal": (F.holztuer, F.maler_holztuer), "door_locked": (eisentuer, F.maler_eisentuer),
               "door_boss": (F.bosstor, F.maler_bosstor), **WT.STUECKE}
    with tuer_stil.staerke(staerke):
        for name, (bau, maler) in fluegel.items():
            if will(name):
                n = WZ.PB.Netz()
                bau(n)
                malen = fluegel_malen(maler(), schatten) if name == "door_locked" else WT.malen(maler(), schatten, WT.LOSE.get(name, ()))
                ausgeben(n, name, malen)
    for v in WZ.wanddateien():
        kachel = WZ.wandkachel(v)
        for art, name in (("spitz", "door_frame_normal"), (eisenrahmen, "door_frame_locked"), ("boss", "door_frame_boss")):
            if not will("%s_%s" % (name, v)):
                continue
            n = WZ.PB.Netz()
            if art == "boss":
                R.bossportal(n)
                m = R.maler_boss(kachel)
            else:
                m = einzelner_rahmen(n, art, kachel, schlank)
            ausgeben(n, "%s_%s" % (name, v), lambda nz, no: WZ.rahmen_malen(nz, no, m, schatten=schatten))


def main():
    a = sys.argv[sys.argv.index("--") + 1:]
    wert = lambda name, sonst: a[a.index(name) + 1] if name in a else sonst      # noqa: E731
    nur = wert("--nur", None)
    bauen(a[0], nur.split(",") if nur else None, "--ohne-schatten" not in a, wert("--farben", "heute"),
          wert("--form", "schlank") == "schlank", wert("--staerke", "B"), wert("--eisenrahmen", "tief"))


if __name__ == "__main__":
    main()
