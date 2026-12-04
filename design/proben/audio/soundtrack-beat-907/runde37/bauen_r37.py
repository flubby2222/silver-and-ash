"""Runde 37 (Issue #907): drei actionlastige Boss-Kampf-Fassungen. Basis (musik-boss, 120 BPM), Kick und Hi-Hat wie r36-a, OHNE Orgel;
dazu je Fassung eigene neue Klaenge (klang_r37.py). Keine Snare, keine Gitarre, kein Bass-Stoss, keine Orgel.
  1  Kriegstrommel   Toms im 3-3-2-Galopp, Kick in Achteln, Rascheln auf den Sechzehntel-Zwischenschlaegen, Gong-Schlaege auf den Abschnitten.
  2  Sog             Risers vor jedem Abschnitt, Kick-Wirbel zum Abschnitt hin, Amboss-Schlaege auf den Zwischenschlaegen, Gong-Schlaege.
  3  Treiber         synkopierter Kick, Hi-Hat in Sechzehnteln, gezupfter Arpeggio-Synth auf den Akkordtoenen (einzige Fassung mit Lead-artigem Klang).
Aufruf (Pfade D:/...): python bauen_r37.py --tmp <ordner> --aus <ordner> --basis <basis120.pkl> [--was kampf|klaenge|alles] [--fassung 1,2,3]
"""
import argparse
import json
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parent / "runde31"))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))

import bauen_r31 as B  # noqa: E402
import klang_r37 as KN  # noqa: E402
from synth import SR, lin, n_of  # noqa: E402

BAR, STEP = B.BAR, B.STEP
ALLE = ("kick", "hat", "tom", "kette", "amboss", "arp", "riser", "schlag")
B.ZIEL.update({"tom": ("spitze", -8.0), "schlag": ("spitze", -16.5), "riser": ("rms", -32.0), "kette": ("spitze", -11.0),
               "amboss": ("spitze", -14.0), "arp": ("spitze", -10.0)})
B.PAN.update(tom=0.0, kette=-0.4, amboss=0.35, arp=0.4, riser=0.0, schlag=0.0)
B.SEND.update(tom=0.10, kette=0.05, amboss=0.30, arp=0.25, riser=0.0, schlag=0.35)
STAND = {"f": 1}
STIMMEN_JE = {1: ("kick", "hat", "tom", "kette", "schlag"), 2: ("kick", "hat", "amboss", "riser", "schlag"), 3: ("kick", "hat", "arp", "schlag")}
_orig_klaenge = B.Klaenge


class Klaenge37(_orig_klaenge):
    def hole(self, key):
        a = key.split(":")
        if key not in self.roh and a[0] in ("tom", "schlag", "riser", "kette", "amboss", "arp"):
            if a[0] == "tom":
                self.roh[key] = KN.tom(int(a[1]))
            elif a[0] == "schlag":
                self.roh[key] = KN.schlag()
            elif a[0] == "riser":
                self.roh[key] = KN.riser(int(a[1]) * STEP)
            elif a[0] == "kette":
                self.roh[key] = KN.kette()
            elif a[0] == "amboss":
                self.roh[key] = KN.amboss(int(a[1]))
            else:
                self.roh[key] = KN.arp(int(a[1]))
        return super().hole(key) if a[0] not in ("tom", "schlag", "riser", "kette", "amboss", "arp") else self.roh[key]


B.Klaenge = Klaenge37


# --- Muster -------------------------------------------------------------------------------------------------------------------------------
def pat(m, k, key, skala=1.0):
    """Muster aus 16 Zeichen im Takt k; key ist ein String oder eine Funktion (laufende Nummer im Takt) -> String."""
    out, nr = [], 0
    for i, c in enumerate(m):
        if c != ".":
            kk = key(nr) if callable(key) else key
            out.append((k * BAR + i * STEP, kk, int(c) / 9.0 * skala))
            nr += 1
    return out


def bereich(a, e):
    return range(a, e + 1)


def wurzel(k):
    return B.grundton(k)


def stueck1():
    ev = {v: [] for v in ALLE}
    for k in bereich(2, 31):
        if k < 8:
            kick, hat, tom = "9...9...9...9...", "..7...7...7...7.", "..........9.7.9."
        elif k < 16:
            kick, hat, tom = "9..7..9.9..7..9.", "7.5.7.5.7.5.7.5.", "9..9..9.9..9..9."
        elif k < 24:
            kick, hat, tom = "9.7.9.7.9.7.9.7.", "9.5.9.5.9.5.9.5.", "9..9..9.9..9..9."
        else:
            kick, hat, tom = "9.9.9.9.9.9.9.9.", "9.5.9.5.9.5.9.5.", "9..9..9.9..9..9."
        if k in (15, 23, 31):
            tom = "..9..9..5.6.7899"
            kick = "9...9...9.9.9.99"
        r = wurzel(k)
        ev["kick"] += pat(kick, k, "kick")
        ev["hat"] += pat(hat, k, "hat")
        ev["tom"] += pat(tom, k, lambda n, r=r: "tom:%d" % (r if n % 2 == 0 else r + 7))
        if k >= 12:
            ev["kette"] += pat(".5.5.5.5.5.5.5.5", k, "kette")
    for k in (2, 8, 16, 24):
        ev["schlag"].append((k * BAR, "schlag", 1.0))
    return ev


def stueck2():
    ev = {v: [] for v in ALLE}
    aufbau = {6: 0, 7: 1, 14: 0, 15: 1, 22: 0, 23: 1, 30: 0, 31: 1}
    for k in bereich(2, 31):
        if k in aufbau:
            kick = ("9...9...9...9.9." if aufbau[k] == 0 else "5.5.6.6.77889999")
        elif k < 8:
            kick = "9...9...9...9..."
        elif k < 16:
            kick = "9..9..9..9..9..."
        elif k < 24:
            kick = "9.9...9.9.9...9."
        else:
            kick = "9...9.9.9...9.9."
        hat = "..7...7...7...7." if k < 8 else ("..9.5.9...9.5.9." if k < 16 else ".5.7.5.7.5.7.5.7")
        am = None if k < 8 else ("...7.....7....7." if k < 16 else "..7..7..7..7..7.")
        ev["kick"] += pat(kick, k, "kick")
        ev["hat"] += pat(hat, k, "hat")
        if am:
            ev["amboss"] += pat(am, k, "amboss:%d" % (wurzel(k) + 24))
    for k in (0, 6, 14, 22, 30):
        ev["riser"].append((k * BAR, "riser:32", 1.0))
    for k in (2, 8, 16, 24):
        ev["schlag"].append((k * BAR, "schlag", 1.0))
    return ev


ARP_IDX = [0, 2, 3, 2, 1, 2, 3, 4, 0, 2, 3, 2, 1, 2, 3, 2]


def arp_takt(k, dicht, hoch=0):
    r = wurzel(k) + 24 + hoch
    noten = [r, r + B.terz(wurzel(k)), r + 7, r + 12, r + 12 + B.terz(wurzel(k))]
    out = []
    for i, ix in enumerate(ARP_IDX):
        if dicht or i % 2 == 0:
            g = 0.9 if i % 4 == 0 else (0.7 if i % 2 == 0 else 0.5)
            out.append((k * BAR + i * STEP, "arp:%d" % noten[ix], g))
    return out


def stueck3():
    ev = {v: [] for v in ALLE}
    for k in bereich(2, 31):
        ev["kick"] += pat("9..7..9...7..8..", k, "kick")
        ev["hat"] += pat("9353735393537353", k, "hat", 0.8 if k < 8 else 1.0)
        if 16 <= k < 24:
            ev["arp"] += arp_takt(k, False, 12)
        else:
            ev["arp"] += arp_takt(k, k >= 8)
    for k in (8, 16, 24):
        ev["schlag"].append((k * BAR, "schlag", 1.0))
    return ev


STUECKE = {1: stueck1, 2: stueck2, 3: stueck3}


def schluss(ev, f):
    t0 = B.SCHLUSS * BAR
    ev["kick"].append((t0, "kick", 1.0))
    ev["hat"].append((t0, "hat", 1.0))
    ev["schlag"].append((t0, "schlag", 1.0))
    r = wurzel(0)
    if f == 1:
        ev["tom"] += [(t0, "tom:%d" % r, 1.0), (t0 + 2 * STEP, "tom:%d" % (r + 7), 0.8)]
    if f == 2:
        ev["amboss"].append((t0, "amboss:%d" % (r + 24), 1.0))
    if f == 3:
        ev["arp"] += [(t0, "arp:%d" % (r + 24 + iv), 0.9) for iv in (0, 3, 7, 12)]
    for v in ev:
        ev[v].sort()
    return ev


def stueck_ereignisse(f):
    return schluss(STUECKE[f](), f)


B.stueck_ereignisse = stueck_ereignisse


# --- Bauen ------------------------------------------------------------------------------------------------------------------------------
def stem_lufs(ch, tmp, name):
    from synth import write_wav
    w = Path(tmp) / (name + "-m.wav")
    write_wav(w, ch)
    i = B.lufs(str(w).replace("\\", "/"))[0]
    w.unlink()
    return i


def fassung_bauen(f, basis, aus, tmp, stems=False):
    B.STIMMEN = STIMMEN_JE[f]
    L, R, st, ev = B.kampf_mischen(f, basis)
    (L, R), i, pk, g = B.normieren([L, R], -23.0, tmp, "kampf37-%d" % f, spitze_max=-1.0)
    print("Fassung %d: roh %.1f LUFS, Spitze %.1f dBFS, Verstaerkung %.2f dB" % (f, i, pk, g), flush=True)
    ziel = Path(aus) / ("boss-r37-%d.ogg" % f)
    B.ogg_schreiben([L, R], ziel, tmp, sha=True)
    res = {v: round(stem_lufs(list(st[v]), tmp, "s%d%s" % (f, v)), 1) for v in STIMMEN_JE[f]}
    nb = n_of(B.BARS * BAR)
    res["basis"] = round(stem_lufs([list((basis[0] * 3)[:nb]), list((basis[1] * 3)[:nb])], tmp, "b%d" % f), 1)
    print("Stem-LUFS (roh, ueber 68 s):", json.dumps(res), flush=True)
    rd = lambda l: [(round(t, 4), k, round(gg, 3)) for t, k, gg in l]
    json.dump({v: rd(ev[v]) for v in STIMMEN_JE[f]}, open(Path(aus) / ("ereignisse37-%d.json" % f), "w"))
    json.dump({"stem_lufs_roh": res, "g": g, "roh": i}, open(Path(tmp) / ("stems37-%d.json" % f), "w"))


# --- Einzelproben -----------------------------------------------------------------------------------------------------------------------
def probe(name, ev, dauer, aus, tmp):
    kl = B.Klaenge()
    n = n_of(dauer)
    x = B.stem_rendern(ev, kl, n)
    (x,), i, pk, g = B.normieren([x], -20.0, tmp, "probe37-" + name, spitze_max=-1.5)
    f0, f1 = n_of(0.005), n_of(0.5)
    for j in range(f0):
        x[j] *= j / f0
    for j in range(f1):
        x[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / f1)
    B.ogg_schreiben([x], Path(aus) / ("klang-%s.ogg" % name), tmp, sha=False)
    print("klang-%s: roh %.1f LUFS, Verstaerkung %.1f dB, Spitze %.1f dBFS, Laenge %.1f s" % (name, i, g, pk + g, n / SR), flush=True)


def klaenge(aus, tmp):
    probe("tom", pat("9..9..9.9..9..9.", 0, lambda n: "tom:%d" % (40 if n % 2 == 0 else 47)) + pat("9..9..9.9..9..9.", 1, lambda n: "tom:%d" % (36 if n % 2 == 0 else 43)), 4.6, aus, tmp)
    probe("schlag", [(0.0, "schlag", 1.0)], 4.0, aus, tmp)
    probe("riser", [(0.0, "riser:32", 1.0)], 4.2, aus, tmp)
    probe("kette", pat(".5.5.5.5.5.5.5.5", 0, "kette") + pat(".5.5.5.5.5.5.5.5", 1, "kette"), 4.4, aus, tmp)
    probe("amboss", pat("...7.....7....7.", 0, "amboss:64") + pat("..7..7..7..7..7.", 1, "amboss:60"), 4.6, aus, tmp)
    probe("arp", arp_takt(0, True) + arp_takt(1, True), 4.6, aus, tmp)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", required=True)
    ap.add_argument("--was", default="alles", choices=["alles", "kampf", "klaenge"])
    ap.add_argument("--fassung", default="1,2,3")
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    Path(a.tmp).mkdir(parents=True, exist_ok=True)
    basis = B.basis_laden(a.basis)
    if a.was in ("alles", "klaenge"):
        klaenge(a.aus, a.tmp)
    if a.was in ("alles", "kampf"):
        for f in [int(x) for x in a.fassung.split(",")]:
            fassung_bauen(f, basis, a.aus, a.tmp)


if __name__ == "__main__":
    main()
