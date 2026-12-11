"""Runde 34 (Issue #907): Fassung 1 aus Runde 31 ohne Snare und ohne Gitarren-Rolle; Orgel und Lead mit Hall und weicherem Einsatz, in zwei Staerken.
  a  leicht: Orgel-Hall 1,8 s / 30 %, weich angesetzte kurze Akkorde, Stem 3 LU unter dem Kick; Lead-Hall 1,8 s / 25 %, Pegel wie Runde 31.
  b  stark:  Orgel-Hall 3,5 s / 55 %, nur gehaltene Akkorde (je zwei Takte), Stem 5,5 LU unter dem Kick; Lead-Hall 3,5 s / 40 %, 1,6 LU leiser als Runde 31.
Basis, Kick, Hi-Hat, Bass: wie Runde 31/33 (bauen_r31.py, trocken). Der Lead spielt nur seine Stellen aus Runde 31 (Fassung 1).
Aufruf (Pfade D:/...):
  python bauen_r34.py --tmp <ordner> --aus <ordner> --basis <basis120.pkl> [--was kampf|klaenge|alles] [--var a,b] [--stems]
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
import klang_r34 as O  # noqa: E402
from synth import SR, lin, n_of, write_wav  # noqa: E402

STEP, BAR = B.STEP, B.BAR

CFG = {
    "a": dict(o_rt=1.8, o_share=0.30, l_rt=1.8, l_share=0.25, o_kick=-3.0, l_kick=-3.4,
              oh=(0.35, 0.40), ow=(0.09, 0.25), o_lp=3800.0, l_att=0.055, damp=3500.0),
    "b": dict(o_rt=3.5, o_share=0.55, l_rt=3.5, l_share=0.40, o_kick=-5.5, l_kick=-5.0,
              oh=(0.60, 0.50), ow=(0.09, 0.25), o_lp=2800.0, l_att=0.11, damp=3000.0),
}
VAR = {"v": "a"}

# Orgel-Figuren (Schritt, Art, Laenge in Schritten, Anschlag). a: gehalten und weich angesetzte kurze Akkorde; b: nur gehalten
ORG_A = {
    "H": [(0, "oh", 16, 0.9)],
    "HS": [(0, "oh", 12, 0.9), (12, "ow", 2, 0.8), (14, "ow", 2, 0.85)],
    "S1": [(0, "ow", 2, 0.9), (3, "ow", 2, 0.8), (6, "ow", 3, 0.85), (10, "ow", 2, 0.8), (12, "ow", 3, 0.85)],
    "S2": [(0, "ow", 3, 0.9), (4, "ow", 2, 0.8), (6, "ow", 2, 0.8), (8, "ow", 3, 0.85), (12, "ow", 2, 0.8), (14, "ow", 2, 0.85)],
}
ORG_TAKTE = {12: "H", 13: "H", 14: "HS", 15: "S1", 18: "H", 19: "HS", 20: "S1", 21: "S2", 22: "S1", 23: "HS",
             26: "S1", 27: "S2", 28: "HS", 29: "S1", 30: "S2", 31: "H"}          # gleiche Takte wie die Gitarre in Fassung 1
B_PAARE = (12, 14, 18, 20, 22, 26, 28, 30)                                       # b: gehaltener Akkord ueber je zwei Takte (gleicher Grundton)


def orgel_ereignisse(v):
    ev = []
    if v == "a":
        for k, fig in ORG_TAKTE.items():
            for s, art, ln, g in ORG_A[fig]:
                ev.append((k * BAR + s * STEP, "%s:%d:%d" % (art, B.grundton(k), ln), g))
    else:
        for k in B_PAARE:
            assert B.grundton(k) == B.grundton(k + 1)
            ev.append((k * BAR, "oh:%d:32" % B.grundton(k), 0.9))
    ev.append((B.SCHLUSS * BAR, "oh:%d:28" % B.grundton(0), 1.0))
    return ev


_orig_klaenge = B.Klaenge
_orig_stueck = B.stueck_ereignisse
B.ZIEL.update({"oh": ("rms", -22.0), "ow": ("rms", -20.0), "ld": ("rms", -25.0)})


class Klaenge34(_orig_klaenge):
    def hole(self, key):
        a = key.split(":")
        if a[0] in ("oh", "ow") and key not in self.roh:
            c = CFG[VAR["v"]]
            att, rel = c[a[0]]
            self.roh[key] = O.orgel34(int(a[1]), int(a[2]) * STEP, a[0], att, rel, c["o_lp"])
        elif a[0] == "ld" and key not in self.roh:
            self.roh[key] = O.lead_weich(int(a[1]), int(a[2]) * STEP + 0.05, CFG[VAR["v"]]["l_att"])
        return super().hole(key)


def stueck34(f):
    ev = _orig_stueck(f)
    ev["snare"], ev["gitarre"], ev["lead"] = [], [], []          # Orgel und Lead werden getrennt gerendert (eigener Hall)
    return ev


B.Klaenge = Klaenge34
B.stueck_ereignisse = stueck34


def lead_ereignisse():
    """Lead wie in Runde 31 (Fassung 1), Klang nur mit weicherem Einsatz."""
    return [(t, "ld:" + k.split(":", 1)[1], g) for t, k, g in _orig_stueck(1)["lead"]]


# --- Messhilfen -----------------------------------------------------------------------------------------------------------------------------
def leistung(x):
    return sum(v * v for v in x) / max(1, len(x))


def stem_lufs(chans, tmp, name):
    w = Path(tmp) / (name + "-m.wav")
    write_wav(w, chans)
    i, _lra, pk = B.lufs(str(w).replace("\\", "/"))
    w.unlink()
    return i


def ausklang(x, t_ende, db=30.0, fenster=0.05):
    """Zeit in s nach t_ende, bis der kurzzeitige Effektivwert (50 ms) db unter den hoechsten Wert der letzten Sekunde vor t_ende faellt."""
    nw = n_of(fenster)
    rms = lambda i0: math.sqrt(leistung(x[i0:i0 + nw]) + 1e-18)
    i_e = n_of(t_ende)
    ref = max(rms(i) for i in range(max(0, i_e - SR), i_e, nw // 2))
    grenze = ref * 10 ** (-db / 20.0)
    i = i_e
    while i + nw < len(x) and rms(i) > grenze:
        i += nw // 2
    return (i - i_e) / SR if i + nw < len(x) else float("nan")


def mit_hall(mono, rt, share, damp, pan_wert):
    """Rueckgabe: (links, rechts, trocken_links, trocken_rechts, nur_hall_links, nur_hall_rechts); Hall-Anteil = Leistung Hall / (Direkt + Hall)."""
    i0 = next((i for i, v in enumerate(mono) if v != 0.0), 0)
    kern = mono[max(0, i0 - 10):]
    off = max(0, i0 - 10)
    wl = [0.0] * off + O.hall(kern, rt, damp, kanal=0)
    wr = [0.0] * off + O.hall(kern, rt, damp, kanal=1)
    n = len(mono)
    wl, wr = wl[:n], wr[:n]
    dl, dr = B.pan(mono, pan_wert)
    pd = leistung(dl) + leistung(dr)
    pw = leistung(wl) + leistung(wr)
    gw = math.sqrt(share / (1.0 - share) * pd / pw)
    wl = [v * gw for v in wl]
    wr = [v * gw for v in wr]
    # Hall bis zum Ende ausklingen lassen: Mischung ist n lang, Rest wird abgeschnitten (Blende unten)
    return [a + b for a, b in zip(dl, wl)], [a + b for a, b in zip(dr, wr)], dl, dr, wl, wr


def blende_ende(L, R):
    a0, a1 = n_of((B.SCHLUSS + 0.25) * B.BAR), len(L)
    for i in range(a0, a1):
        w = 0.5 + 0.5 * math.cos(math.pi * (i - a0) / (a1 - a0))
        L[i] *= w
        R[i] *= w


def kampf_bauen34(v, basis, aus, tmp, stems):
    VAR["v"] = v
    c = CFG[v]
    n = n_of(B.BARS * B.BAR)
    L, R, st, ev = B.kampf_mischen(1, basis)
    kl = B.Klaenge()
    ev_o, ev_l = orgel_ereignisse(v), lead_ereignisse()
    mo = B.stem_rendern(ev_o, kl, n)
    ml = B.stem_rendern(ev_l, kl, n)
    ol, orr, dol, dor, wol, wor = mit_hall(mo, c["o_rt"], c["o_share"], c["damp"], -0.3)
    ll, lr, dll, dlr, wll, wlr = mit_hall(ml, c["l_rt"], c["l_share"], c["damp"], 0.3)
    kick_l = stem_lufs(list(st["kick"]), tmp, "kick" + v)
    lo = stem_lufs([ol, orr], tmp, "o" + v)
    ll_ = stem_lufs([ll, lr], tmp, "l" + v)
    go, gl_ = lin(kick_l + c["o_kick"] - lo), lin(kick_l + c["l_kick"] - ll_)
    for X, g in ((ol, go), (orr, go), (dol, go), (dor, go), (wol, go), (wor, go), (ll, gl_), (lr, gl_), (dll, gl_), (dlr, gl_), (wll, gl_), (wlr, gl_)):
        X[:] = [x * g for x in X]
    # Blende am Ende: die Basis ist in kampf_mischen schon geblendet; Orgel/Lead/Hall erst hier (Summe nochmal ueber nur ihren Anteil)
    so_l = [a + b for a, b in zip(ol, ll)]
    so_r = [a + b for a, b in zip(orr, lr)]
    blende_ende(so_l, so_r)
    Lo = [a + b for a, b in zip(L, so_l)]
    Ro = [a + b for a, b in zip(R, so_r)]
    (Lo, Ro), i, pk, g = B.normieren([Lo, Ro], -23.0, tmp, "kampf34%s" % v)
    print("Variante %s: roh %.1f LUFS, Spitze %.1f dBFS, Verstaerkung %.1f dB" % (v, i, pk, g), flush=True)
    B.ogg_schreiben([Lo, Ro], Path(aus) / ("kampf-r34-%s.ogg" % v), tmp, sha=True)
    # Stem-Pegel (vor der Normierung relativ zum Kick; nach der Normierung absolut)
    res = {"kick_roh": kick_l, "orgel_roh": stem_lufs([[x for x in ol], [x for x in orr]], tmp, "o2" + v), "lead_roh": stem_lufs([ll, lr], tmp, "l2" + v), "g": g}
    res["orgel_wet_share_gemessen"] = (leistung(wol) + leistung(wor)) / (leistung(wol) + leistung(wor) + leistung(dol) + leistung(dor))
    res["lead_wet_share_gemessen"] = (leistung(wll) + leistung(wlr)) / (leistung(wll) + leistung(wlr) + leistung(dll) + leistung(dlr))
    res["basis_roh"] = stem_lufs([[x for x in (basis[0] * 3)[:n]], [x for x in (basis[1] * 3)[:n]]], tmp, "basis" + v)
    for nm in ("hat", "bass"):
        res[nm + "_roh"] = stem_lufs(list(st[nm]), tmp, nm + v)
    print(json.dumps(res, indent=1), flush=True)
    json.dump(res, open(Path(tmp) / ("stems34%s.json" % v), "w"), indent=1)
    json.dump({"orgel": [(round(t, 4), k, round(gg, 3)) for t, k, gg in ev_o], "lead": [(round(t, 4), k, round(gg, 3)) for t, k, gg in ev_l],
               "kick": [(round(t, 4), k, round(gg, 3)) for t, k, gg in ev["kick"]], "hat": [(round(t, 4), k, round(gg, 3)) for t, k, gg in ev["hat"]],
               "bass": [(round(t, 4), k, round(gg, 3)) for t, k, gg in ev["bass"]]}, open(Path(aus) / ("ereignisse34%s.json" % v), "w"))
    if stems:
        sd = Path(tmp) / ("stems%s" % v)
        sd.mkdir(exist_ok=True)
        gg = lin(g)
        write_wav(sd / "orgel.wav", [[x * gg for x in ol], [x * gg for x in orr]])
        write_wav(sd / "lead.wav", [[x * gg for x in ll], [x * gg for x in lr]])


# --- Einzelproben -------------------------------------------------------------------------------------------------------------------------
def probe_bauen34(name, v, aus, tmp):
    VAR["v"] = v
    c = CFG[v]
    kl = B.Klaenge()
    ev = []
    if name == "orgel":
        if v == "a":
            ev.append((0.0, "oh:40:28", 0.95))
            for j, (root, fig) in enumerate([(36, "S1"), (38, "S2")]):
                for s, art, ln, g in ORG_A[fig]:
                    ev.append((3.5 + j * BAR + s * STEP, "%s:%d:%d" % (art, root, ln), g))
            t_ende, n = 3.5 + 2 * BAR, n_of(12.0)
        else:
            ev.append((0.0, "oh:40:32", 0.95))
            ev.append((4.0, "oh:36:24", 0.95))
            t_ende, n = 7.0, n_of(12.0)
        rt, share, pan_w = c["o_rt"], c["o_share"], -0.3
    else:
        for j, k in enumerate((20, 21, 22)):
            for t, key, g in lead_ereignisse():
                if k * BAR <= t < (k + 1) * BAR:
                    ev.append((j * BAR + t - k * BAR, key, g))
        t_ende, n = 3 * BAR, n_of(10.0)
        rt, share, pan_w = c["l_rt"], c["l_share"], 0.3
    x = B.stem_rendern(ev, kl, n)
    L, R, dl, dr, wl, wr = mit_hall(x, rt, share, c["damp"], pan_w)
    mono = [0.5 * (a + b) for a, b in zip(L, R)]
    ak30 = ausklang(mono, t_ende, 30.0)
    ak40 = ausklang(mono, t_ende, 40.0)
    ak30_trocken = ausklang([0.5 * (a + b) for a, b in zip(dl, dr)], t_ende, 30.0)
    (L, R), i, pk, g = B.normieren([L, R], -20.0, tmp, "probe34" + name + v, spitze_max=-0.5)
    f1 = n_of(0.5)
    for j in range(f1):
        w = 0.5 - 0.5 * math.cos(math.pi * j / f1)
        L[n - 1 - j] *= w
        R[n - 1 - j] *= w
    datei = "klang-%s-%s.ogg" % (name, v)
    B.ogg_schreiben([L, R], Path(aus) / datei, tmp, sha=False)
    pw = leistung(wl) + leistung(wr)
    pdr = leistung(dl) + leistung(dr)
    print("%s: roh %.1f LUFS, Verstaerkung %.1f dB, Spitze %.1f dBFS, Laenge %.1f s, Hall-Anteil %.2f, Ausklang -30 dB %.2f s (trocken %.2f s), -40 dB %.2f s"
          % (datei, i, g, pk + g, n / SR, pw / (pw + pdr), ak30, ak30_trocken, ak40), flush=True)


def hall_pruefen(tmp):
    for v in ("a", "b"):
        c = CFG[v]
        print("Hall %s: Soll %.1f s, gemessen (Impulsantwort, T30 auf 60 dB) %.2f s / %.2f s (links/rechts)"
              % (v, c["o_rt"], O.hall_rt60(c["o_rt"], c["damp"], 0), O.hall_rt60(c["o_rt"], c["damp"], 1)), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", required=True)
    ap.add_argument("--was", default="alles", choices=["alles", "kampf", "klaenge", "hall"])
    ap.add_argument("--var", default="a,b")
    ap.add_argument("--stems", action="store_true")
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    Path(a.tmp).mkdir(parents=True, exist_ok=True)
    if a.was == "hall":
        hall_pruefen(a.tmp)
        return
    basis = B.basis_laden(a.basis)
    for v in a.var.split(","):
        if a.was in ("alles", "klaenge"):
            probe_bauen34("orgel", v, a.aus, a.tmp)
            probe_bauen34("lead", v, a.aus, a.tmp)
        if a.was in ("alles", "kampf"):
            kampf_bauen34(v, basis, a.aus, a.tmp, a.stems)


if __name__ == "__main__":
    main()
