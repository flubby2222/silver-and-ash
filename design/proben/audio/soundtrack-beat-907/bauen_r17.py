"""Hoerprobe Soundtrack mit Beat, Runde 17 (Issue #907): Fassung r15-c (Kurzer Tick) deutlich lauter, zwei Stufen.

Aufruf:  python bauen_r17.py --aus <ordner> --tmp <ordner> --stufen a,b,c0 [--pegel]     (braucht SILVERASH_MUSIK_CACHE)
Urteil des Menschen zu Runde 16: "mach mal +6db und +8 verglichen mit +0" (+0 = r15-c).
Der Klang ist der von r15-c; nur der Abgleich-Trimm (r15: -6 dB gegen den Effektivwert der alten Stimme) wird kleiner:
  a: 0 dB (= +6 dB gegenueber r15-c), b: +2 dB (= +8 dB); c0: -6 dB, Nachbau von r15-c als Gegenprobe (wird nicht abgegeben).
Alles andere (Kit, Noten, Mischkette) wie Runde 15/16; MIX0 wird nur einmal gesetzt; Lautheit auf die von `runde15/hub-r15-c-2x.ogg`.
Je Stueck werden die tatsaechlich benutzten Mischpegel und die wirkliche Aenderung am Tick durch den Schlagwerk-Bus ausgegeben.
Mit --pegel nur die Pegeltabelle je Instrument (Fensterpegel vor der Kette, Abstand zur Chorflaeche), ohne Bau.
"""
import argparse
import math
import os
import pickle
import sys
from multiprocessing import Pool
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r15 as B15  # noqa: E402,I001
import bauen_r11 as B11  # noqa: E402
import bauen_r9 as B9  # noqa: E402
import bauen_r8 as B8  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r3 as R  # noqa: E402

TRIM = {"a": 0.0, "b": 2.0, "c0": -6.0}
for k, v in TRIM.items():
    B15.BAUER[k] = B15.klang_c
    B15.PAR[k] = B15.PAR["c"]
    B15.TRIM_DB[k] = v
B15.NAME = "hub-r17-%s-2x"
REF = HERE / "runde15" / "hub-r15-c-2x.ogg"


_orig_bus = B15.B14.schlagwerk_bus
_ev = []


def _bus_mit_messung(neu, tmp, protokoll, orig_bus_pegel):
    """Wie `schlagwerk_bus`, gibt zusaetzlich die benutzten Mischpegel und die Aenderung am Tick durch den Bus aus."""
    print("benutzte Mischpegel (R.MIX, dB, positiv = leiser, drums = Korrektur):", {k: round(v, 2) for k, v in R.MIX.items()}, flush=True)
    bus = B15.B14.summe(neu["kick"], neu["snare"], neu["toms"], neu["hat"])
    z = B15.B14.kompressor(bus, tmp, B15.B14.KOMP["schlag"])
    d = B15.B14.fensterpegel(z) - B15.B14.fensterpegel(bus)
    ein = aus = sn = 0.0
    n = 0
    for t, nm, g in _ev:
        if nm not in B15.STIMMEN:
            continue
        i0 = max(0, R.n_of(t) - 220)
        i1 = i0 + 2646   # 60 ms
        ein += sum(v * v for v in bus[0][i0:i1])
        aus += sum(v * v for v in z[0][i0:i1])
        sn += sum(v * v for v in neu["snare"][0][i0:i1])
        n += 1
    g_tick = 10 * math.log10(ein / aus)
    print("Tick-Fenster (%d Ereignisse, 60 ms): Bus-Kompressor nimmt %.2f dB, Trimm danach %+.2f dB, wirkliche Aenderung am Tick durch den Bus %+.2f dB; "
          "Snare-Spur dort %.2f dBFS (mittlere Leistung)" % (n, g_tick, -d, -g_tick - d, 10 * math.log10(sn / 2646 / n)), flush=True)
    return _orig_bus(neu, tmp, protokoll, orig_bus_pegel)


B15.B14.schlagwerk_bus = _bus_mit_messung


def pegel(pool, rs0, motiv_b, pk_a, kit0, ev, stufen):
    mix = B8.mit_stufe(B15.B14.B_R9B)
    roh0 = B8.trocken_roh(rs0, motiv_b, pk_a, kit0)
    tab = {"r9-b": B8.trocken_pegel(roh0, B8.einheiten(pool, roh0), mix)}
    for st in stufen:
        kit, faktor = B15.kit_fassung(kit0, ev, st)
        rs, k, pk0, pk1 = B11.drums_neu(rs0, kit, ev)
        roh = B8.trocken_roh(rs, motiv_b, pk_a, kit)
        tab["r17-" + st] = B8.trocken_pegel(roh, B8.einheiten(pool, roh), dict(mix, drums=mix["drums"] + 20 * math.log10(k)))
    for k, v in tab.items():
        print(k, " | ".join("%s %.1f (Abstand zur Chorflaeche %+.1f)" % (i, d, d - v["Chorfläche"]) for i, d in v.items()), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--stufen", default="a,b")
    ap.add_argument("--pegel", action="store_true")
    a = ap.parse_args()
    out, tmp = Path(a.aus), Path(a.tmp)
    B7.setup()
    cache = os.environ["SILVERASH_MUSIK_CACHE"]
    rs0, motiv_b = pickle.loads((Path(cache) / "roh-r8.pkl").read_bytes())
    pk_a = max(abs(v) for v in rs0["motiv"])
    kit0 = R.kit()
    ev = [(t, nm, g * B11.GAINS[nm]) for t, nm, g in B7.drum_events7()]
    ziel = B9._lufs_datei(["-i", str(REF)])
    print("Ziel-Lautheit (%s) %.2f LUFS" % (REF.name, ziel), flush=True)
    stufen = a.stufen.split(",")
    sha = []
    _ev.extend(ev)
    with Pool(8) as pool:
        B8.MIX0.update(R.MIX)
        if a.pegel:
            pegel(pool, rs0, motiv_b, pk_a, kit0, ev, stufen)
            return
        for st in stufen:
            B15.stueck(st, rs0, motiv_b, pk_a, kit0, ev, tmp, out, ziel, sha, pool)
            print("=== %s fertig" % st, flush=True)
    with open(out / ("wav-r17-%s.sha256" % a.stufen.replace(",", "-")), "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
