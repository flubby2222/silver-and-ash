"""Runde 39 (Issue #907): Boss-Kampf-Track r38-a (Basis, Kick, Hi-Hat, Arp a) mit Arp 10 dB leiser und je Fassung einem SCHWEREN Klang.
Kick-, Hi-Hat- und Arp-Muster, Arp-Klang (r38-a), Tempo und Aufbau unveraendert (Ereignislisten aus bauen_r38/bauen_r37).
  0  nur Arp 10 dB leiser (Vergleich, kein schwerer Klang)
  1  Reese     (klang_r39.reese)  dunkles, schwebendes Brummen, durchgehend
  2  Falt      (klang_r39.falt)   Akkordgeruest in langen Toenen, gefaltet/verzerrt, breit
  3  Pumpe     (klang_r39.pumpe)  Tiefton, dessen Pegel und Filter im Takt des Kicks einbrechen
Aufruf (Pfade D:/...): python bauen_r39.py --tmp <ordner> --aus <ordner> --basis <basis120.pkl> [--was alles|stems|kampf|klaenge] [--heavy-lufs -25.5]
"""
import argparse
import json
import math
import pickle
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parent / "runde38"))
sys.path.insert(0, str(HERE.parent / "runde37"))
sys.path.insert(0, str(HERE.parent / "runde34"))
sys.path.insert(0, str(HERE.parent / "runde32"))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))

import bauen_r38 as R38  # noqa: E402  (patcht bauen_r31/bauen_r37 wie in r38)
import klang_r39 as K  # noqa: E402
import messen_r32 as M32  # noqa: E402
from synth import SR, lin, n_of, write_wav  # noqa: E402

B = R38.B
BAR, STEP = B.BAR, B.STEP
NAMEN = {1: "reese", 2: "falt", 3: "pumpe"}
ARP_DB = -10.0          # Arp-Stem gegenueber r38-a
ARP_STEM_R38A = -26.3   # Stem-LUFS des Arps in r38-a (info38-a.json)


def p_(x):
    return str(x).replace("\\", "/")


def heavy_stems(tmp, ev):
    """Rendert die drei schweren Klaenge (je einmal, in den Temp-Ordner gecacht). Rueckgabe {1: (L, R), 2: ..., 3: ...}."""
    cache = Path(tmp) / "heavy39.pkl"
    if cache.exists():
        return pickle.loads(cache.read_bytes())
    n = n_of(B.BARS * BAR)
    out = {}
    m = K.reese(n)
    out[1] = (m, list(m))
    out[2] = (K.falt(n, -1.0), K.falt(n, 1.0))
    m = K.pumpe(ev["kick"], n)
    out[3] = (m, list(m))
    cache.write_bytes(pickle.dumps(out))
    return out


def stem_lufs(ch, tmp, name):
    return R38.stem_lufs(ch, tmp, name)


def stem_baender(ch, tmp, name, von=None, bis=None):
    w = Path(tmp) / (name + "-b.wav")
    write_wav(w, ch)
    b = M32.baender(p_(w), von, bis)
    w.unlink()
    return b


def mischen(basis, heavy, tmp, heavy_lufs, tag):
    """Rueckgabe: L, R, info, ereignisse, stems (kick/hat/arp/heavy stereo, vor Blenden und Normierung)."""
    n = n_of(B.BARS * BAR)
    ev = R38.ereignisse()
    B.STIMMEN = ("kick", "hat")
    L, R, st, _ = B.kampf_mischen(3, basis)
    res = R38.arp_stem(ev["arp"], n, "a")
    al, ar = res[0], res[1]
    g0 = stem_lufs([al, ar], tmp, "arp39-" + tag)
    gdb = (ARP_STEM_R38A + ARP_DB) - g0
    al = [x * lin(gdb) for x in al]
    ar = [x * lin(gdb) for x in ar]
    info = dict(arp_stem_lufs=round(stem_lufs([al, ar], tmp, "arp39m-" + tag), 2), arp_gain_db=round(gdb, 2), arp_hall_anteil=round(R38.anteil(res), 3),
                arp_schwerpunkt_hz=round(R38.ME.schwerpunkt(R38.mono_von(al, ar))),
                kick_stem_lufs=round(stem_lufs(list(st["kick"]), tmp, "k39-" + tag), 2), hat_stem_lufs=round(stem_lufs(list(st["hat"]), tmp, "h39-" + tag), 2))
    stems = {"kick": st["kick"], "hat": st["hat"], "arp": (al, ar)}
    chans = [(al, ar)]
    if heavy is not None:
        hl, hr = heavy
        g1 = stem_lufs([hl, hr], tmp, "heavy39-" + tag)
        gh = heavy_lufs - g1
        hl = [x * lin(gh) for x in hl]
        hr = [x * lin(gh) for x in hr]
        info.update(heavy_stem_lufs=round(stem_lufs([hl, hr], tmp, "heavy39m-" + tag), 2), heavy_gain_db=round(gh, 2))
        chans.append((hl, hr))
        stems["heavy"] = (hl, hr)
    for l, r in chans:
        a, b = list(l), list(r)
        R38.blenden(a, b, n)
        L = [x + y for x, y in zip(L, a)]
        R = [x + y for x, y in zip(R, b)]
    return L, R, info, ev, stems


def fassung(f, basis, heavy, aus, tmp, heavy_lufs):
    L, R, info, ev, stems = mischen(basis, heavy, tmp, heavy_lufs, str(f))
    (L, R), i, pk, g = B.normieren([L, R], -23.0, tmp, "kampf39-%d" % f, spitze_max=-1.0)
    info.update(roh_lufs=round(i, 2), spitze_roh_dbfs=round(pk, 2), verstaerkung_db=round(g, 2))
    name = "boss-r39-%d.ogg" % f
    B.ogg_schreiben([L, R], Path(aus) / name, tmp, sha=True)
    rd = lambda l: [(round(t, 4), k, round(gg, 3)) for t, k, gg in l]
    json.dump({s: rd(ev[s]) for s in ("kick", "hat", "arp")}, open(Path(aus) / ("ereignisse39-%d.json" % f), "w"))
    print(f, json.dumps(info), flush=True)
    json.dump(info, open(Path(tmp) / ("info39-%d.json" % f), "w"))
    return info, stems, g


def probe(f, stems, g_norm, aus, tmp):
    """Einzelprobe: der schwere Klang allein, Takte 10-13 (8 s, ein Akkordwechsel E -> A); bei der Pumpe mit dem Kick-Stem, sonst sieht man das Pumpen nicht."""
    i0, i1 = n_of(10 * BAR), n_of(14 * BAR)
    hl, hr = stems["heavy"]
    L, R = hl[i0:i1], hr[i0:i1]
    if f == 3:
        kl, kr = stems["kick"]
        L = [a + b for a, b in zip(L, kl[i0:i1])]
        R = [a + b for a, b in zip(R, kr[i0:i1])]
    mono = f != 2
    if mono:   # Mono-Datei misst 3 LU leiser als zwei gleiche Kanaele: gleich als ein Kanal normieren
        (L,), i, pk, g = B.normieren([L], -20.0, tmp, "probe39-%d" % f, spitze_max=-1.5)
        R = L
    else:
        (L, R), i, pk, g = B.normieren([L, R], -20.0, tmp, "probe39-%d" % f, spitze_max=-1.5)
    n = len(L)
    f0, f1 = n_of(0.005), n_of(0.5)
    for j in range(f0):
        L[j] *= j / f0
        R[j] *= j / f0
    for j in range(f1):
        w = 0.5 - 0.5 * math.cos(math.pi * j / f1)
        L[n - 1 - j] *= w
        R[n - 1 - j] *= w
    B.ogg_schreiben([L] if mono else [L, R], Path(aus) / ("klang-%s.ogg" % NAMEN[f]), tmp, sha=False)
    print("klang-%s: roh %.1f LUFS, Verstaerkung %.1f dB, Spitze %.1f dBFS, Laenge %.1f s" % (NAMEN[f], i, g, pk + g, n / SR), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", required=True)
    ap.add_argument("--was", default="alles", choices=["alles", "stems", "kampf", "klaenge"])
    ap.add_argument("--heavy-lufs", type=float, default=-24.2)
    ap.add_argument("--fassung", default="0,1,2,3")
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    Path(a.tmp).mkdir(parents=True, exist_ok=True)
    basis = B.basis_laden(a.basis)
    ev = R38.ereignisse()
    heavy = heavy_stems(a.tmp, ev)
    if a.was == "stems":
        for f, (l, r) in heavy.items():
            print(NAMEN[f], [round(v, 1) for v in stem_baender([l, r], a.tmp, "heavy-" + NAMEN[f])], flush=True)
        return
    for f in [int(x) for x in a.fassung.split(",")]:
        info, stems, g = fassung(f, basis, None if f == 0 else heavy[f], a.aus, a.tmp, a.heavy_lufs)
        if f and a.was in ("alles", "klaenge"):
            probe(f, stems, g, a.aus, a.tmp)


if __name__ == "__main__":
    main()
