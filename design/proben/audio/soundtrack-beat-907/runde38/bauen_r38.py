"""Runde 38 (Issue #907): Boss-Kampf-Track r37-3 (Basis, Kick, Hi-Hat, Arp) OHNE Gong; nur der Arp-Klang aendert sich (Urteil r37: mehr Hall, etwas dunkler).
Tom, Rascheln, Gong, Riser, Amboss entfallen. Kick-/Hi-Hat-Muster, Arp-Tonfolge und -Dichte, Tempo, Aufbau wie r37-3 (Ereignislisten kommen aus bauen_r37).
  ref  r37-3 ohne Gong, Arp unveraendert (nur zum Vergleich, landet in der Probe nicht).
  a    "etwas": Hall-Anteil ~33 %, Nachhallzeit 1,8 s, Tiefpass ~ein Drittel dunkler.
  b    "deutlich": Hall-Anteil ~52 %, Nachhallzeit 3 s, ~halb so hell.
Aufruf (Pfade D:/...): python bauen_r38.py --tmp <ordner> --aus <ordner> --basis <basis120.pkl> [--was tune|kampf|klaenge|alles] [--var a,b]
"""
import argparse
import json
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parent / "runde37"))
sys.path.insert(0, str(HERE.parent / "runde34"))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))

import bauen_r37 as R37  # noqa: E402  (patcht bauen_r31 wie in r37)
import klang_r34 as O  # noqa: E402
import klang_r37 as KN  # noqa: E402
import klang_r38 as K38  # noqa: E402
import messen_r38 as ME  # noqa: E402
from synth import SR, lin, n_of, reverb  # noqa: E402

B = R37.B
BAR, STEP = B.BAR, B.STEP

# k: Skalierung der Tiefpass-Huellkurve (r37 = 1), nach: fester Nachfilter, damp/hall_lp: Daempfung des Halls
CFG = {
    "a": dict(rt=1.8, share=0.33, damp=3000.0, hall_lp=5000.0, k=0.55, nach=None),
    "b": dict(rt=3.0, share=0.52, damp=2000.0, hall_lp=3500.0, k=0.50, nach=None),
}


def ereignisse():
    """r37-3 ohne Gong: die Listen von Kick, Hi-Hat und Arp bleiben unveraendert."""
    ev = R37.schluss(R37.stueck3(), 3)
    ev["schlag"] = []
    return ev


B.stueck_ereignisse = lambda f: ereignisse()


def mit_hall(mono, rt, share, damp, hall_lp, pan_wert):
    """(links, rechts, trocken_l, trocken_r, hall_l, hall_r); Hall-Anteil = Leistung Hall / (Direkt + Hall) ueber beide Kanaele."""
    i0 = next((i for i, v in enumerate(mono) if v != 0.0), 0)
    off = max(0, i0 - 10)
    kern = mono[off:]
    wl = ([0.0] * off + O.hall(kern, rt, damp, kanal=0, lp_hz=hall_lp))[:len(mono)]
    wr = ([0.0] * off + O.hall(kern, rt, damp, kanal=1, lp_hz=hall_lp))[:len(mono)]
    dl, dr = B.pan(mono, pan_wert)
    pd = ME.leistung(dl) + ME.leistung(dr)
    pw = ME.leistung(wl) + ME.leistung(wr)
    gw = math.sqrt(share / (1.0 - share) * pd / pw)
    wl = [v * gw for v in wl]
    wr = [v * gw for v in wr]
    return [a + b for a, b in zip(dl, wl)], [a + b for a, b in zip(dr, wr)], dl, dr, wl, wr


def arp_ref(mono):
    """r37: trocken (Pan 0,4) plus Anteil am gemeinsamen Hall (Send 0,25, 1,3 s, 4 kHz, -10 dB). Rueckgabe wie mit_hall."""
    n = len(mono)
    dl, dr = B.pan(mono, B.PAN["arp"])
    send = [v * B.SEND["arp"] for v in mono]
    g = lin(-10.0)
    wl = [g * v for v in reverb(send, rt60=1.3, size=1.0, damp_hz=4000.0, tail=0.5, seed=8)[:n]]
    wr = [g * v for v in reverb(send, rt60=1.3, size=1.0, damp_hz=4000.0, tail=0.5, seed=9)[:n]]
    return [a + b for a, b in zip(dl, wl)], [a + b for a, b in zip(dr, wr)], dl, dr, wl, wr


def arp_mono(ev_arp, n, v):
    """Roher Arp-Stem (mono) mit dem Klang der Variante (v = ref, a, b)."""
    orig = KN.arp
    try:
        if v != "ref":
            c = CFG[v]
            KN.arp = lambda m: K38.arp38(m, c["k"], c["nach"])
        kl = B.Klaenge()
        return B.stem_rendern(ev_arp, kl, n)
    finally:
        KN.arp = orig


def arp_stem(ev_arp, n, v):
    mono = arp_mono(ev_arp, n, v)
    if v == "ref":
        return arp_ref(mono)
    c = CFG[v]
    return mit_hall(mono, c["rt"], c["share"], c["damp"], c["hall_lp"], B.PAN["arp"])


def anteil(res):
    _, _, dl, dr, wl, wr = res
    pw = ME.leistung(wl) + ME.leistung(wr)
    pd = ME.leistung(dl) + ME.leistung(dr)
    return pw / (pw + pd)


def mono_von(L, R):
    return [0.5 * (a + b) for a, b in zip(L, R)]


def blenden(L, R, n):
    """Dieselben Blenden wie am Ende von B.kampf_mischen (Ausblenden ab Schluss, Einblenden 10 ms)."""
    a0, a1 = n_of((B.SCHLUSS + 0.25) * BAR), n
    for i in range(a0, a1):
        w = 0.5 + 0.5 * math.cos(math.pi * (i - a0) / (a1 - a0))
        L[i] *= w
        R[i] *= w
    f0 = n_of(0.01)
    for i in range(f0):
        L[i] *= i / f0
        R[i] *= i / f0


def tune():
    """Schwerpunkt von r37-Arp (mit Send-Hall) und a/b an einem Ausschnitt (Takte 8-11), ohne Pegelanpassung."""
    ev = ereignisse()["arp"]
    ev = [(t - 8 * BAR, k, g) for t, k, g in ev if 8 * BAR <= t < 12 * BAR]
    n = n_of(4 * BAR + 4.0)
    for v in ("ref", "a", "b"):
        res = arp_stem(ev, n, v)
        sg, hf = ME.schwerpunkt(mono_von(res[0], res[1]), mit_anteil=True)
        print("%s: Schwerpunkt Gesamt %.0f Hz, trocken %.0f Hz, Leistung ueber 1 kHz %.1f %%, Hall-Anteil %.3f" % (v, sg, ME.schwerpunkt(mono_von(res[2], res[3])), 100 * hf, anteil(res)), flush=True)


def stem_lufs(ch, tmp, name):
    return R37.stem_lufs(ch, tmp, name)


def build_mix(basis, v, tmp, ziel_stem=None):
    """Rueckgabe: L, R, Info, Ereignisse. ref = r37-3 ohne Gong; sonst Mischung ohne Arp plus Arp-Stem (trocken+Hall) auf ziel_stem LUFS."""
    n = n_of(B.BARS * BAR)
    ev = ereignisse()
    info = {}
    if v == "ref":
        B.STIMMEN = ("kick", "hat", "arp")
        L, R, st, _ = B.kampf_mischen(3, basis)
        info["arp_stem_lufs"] = round(stem_lufs(list(st["arp"]), tmp, "ref-arp"), 2)
        res_ref = arp_ref(arp_mono(ev["arp"], n, "ref"))
        info["arp_hall_anteil"] = round(anteil(res_ref), 3)
        info["arp_stem_mit_sendhall_lufs"] = round(stem_lufs([res_ref[0], res_ref[1]], tmp, "ref-arp-h"), 2)
        info["arp_schwerpunkt_hz"] = round(ME.schwerpunkt(mono_von(res_ref[0], res_ref[1])))
        info["arp_ueber_1khz_prozent"] = round(100 * ME.schwerpunkt(mono_von(res_ref[0], res_ref[1]), mit_anteil=True)[1], 1)
        info["arp_trocken_schwerpunkt_hz"] = round(ME.schwerpunkt(mono_von(res_ref[2], res_ref[3])))
        info["kick_stem_lufs"] = round(stem_lufs(list(st["kick"]), tmp, "ref-kick"), 2)
        info["hat_stem_lufs"] = round(stem_lufs(list(st["hat"]), tmp, "ref-hat"), 2)
        return L, R, info, ev
    B.STIMMEN = ("kick", "hat")
    L, R, st, _ = B.kampf_mischen(3, basis)
    res = arp_stem(ev["arp"], n, v)
    al, ar = res[0], res[1]
    g0 = stem_lufs([al, ar], tmp, "arp-" + v)
    gdb = ziel_stem - g0
    al = [x * lin(gdb) for x in al]
    ar = [x * lin(gdb) for x in ar]
    info.update(arp_stem_lufs=round(ziel_stem, 2), arp_gain_db=round(gdb, 2), arp_hall_anteil=round(anteil(res), 3),
                arp_schwerpunkt_hz=round(ME.schwerpunkt(mono_von(al, ar))), arp_ueber_1khz_prozent=round(100 * ME.schwerpunkt(mono_von(al, ar), mit_anteil=True)[1], 1), arp_trocken_schwerpunkt_hz=round(ME.schwerpunkt(mono_von(res[2], res[3]))),
                kick_stem_lufs=round(stem_lufs(list(st["kick"]), tmp, "k-" + v), 2), hat_stem_lufs=round(stem_lufs(list(st["hat"]), tmp, "h-" + v), 2))
    ach, bch = list(al), list(ar)
    blenden(ach, bch, n)
    L = [x + y for x, y in zip(L, ach)]
    R = [x + y for x, y in zip(R, bch)]
    info["hall_t60_pruefung_s"] = round(O.hall_rt60(CFG[v]["rt"], CFG[v]["damp"], 0), 2)
    return L, R, info, ev


def fassung(v, basis, aus, tmp, ziel_stem):
    L, R, info, ev = build_mix(basis, v, tmp, ziel_stem)
    (L, R), i, pk, g = B.normieren([L, R], -23.0, tmp, "kampf38-" + v, spitze_max=-1.0)
    info.update(roh_lufs=round(i, 2), spitze_roh_dbfs=round(pk, 2), verstaerkung_db=round(g, 2))
    ziel_dir = Path(tmp) if v == "ref" else Path(aus)
    name = "ref-r37-3-ohne-gong.ogg" if v == "ref" else "boss-r38-%s.ogg" % v
    B.ogg_schreiben([L, R], ziel_dir / name, tmp, sha=(v != "ref"))
    rd = lambda l: [(round(t, 4), k, round(gg, 3)) for t, k, gg in l]
    json.dump({s: rd(ev[s]) for s in ("kick", "hat", "arp")}, open(ziel_dir / ("ereignisse38-%s.json" % v), "w"))
    print(v, json.dumps(info), flush=True)
    json.dump(info, open(Path(tmp) / ("info38-%s.json" % v), "w"))
    return info


def probe(v, aus, tmp):
    ev = R37.arp_takt(0, True) + R37.arp_takt(1, True)
    n = n_of(8.0)
    res = arp_stem(ev, n, v)
    L, R = res[0], res[1]
    (L, R), i, pk, g = B.normieren([L, R], -20.0, tmp, "probe38" + v, spitze_max=-1.0)
    f0, f1 = n_of(0.005), n_of(0.5)
    for j in range(f0):
        L[j] *= j / f0
        R[j] *= j / f0
    for j in range(f1):
        w = 0.5 - 0.5 * math.cos(math.pi * j / f1)
        L[n - 1 - j] *= w
        R[n - 1 - j] *= w
    B.ogg_schreiben([L, R], Path(aus) / ("klang-arp-%s.ogg" % v), tmp, sha=False)
    print("klang-arp-%s: roh %.1f LUFS, Verstaerkung %.1f dB, Spitze %.1f dBFS, Laenge %.1f s, Hall-Anteil %.3f" % (v, i, g, pk + g, n / SR, anteil(res)), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", required=True)
    ap.add_argument("--was", default="alles", choices=["alles", "tune", "kampf", "klaenge"])
    ap.add_argument("--var", default="a,b")
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    Path(a.tmp).mkdir(parents=True, exist_ok=True)
    var = a.var.split(",")
    if a.was == "tune":
        tune()
        return
    basis = B.basis_laden(a.basis)
    if a.was in ("alles", "klaenge"):
        for v in var:
            probe(v, a.aus, a.tmp)
    if a.was in ("alles", "kampf"):
        ref = fassung("ref", basis, a.aus, a.tmp, None)
        for v in var:
            fassung(v, basis, a.aus, a.tmp, ref["arp_stem_lufs"])


if __name__ == "__main__":
    main()
