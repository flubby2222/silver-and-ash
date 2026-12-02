"""Runde 33 (Issue #907): Fassung 1 aus Runde 31 ohne Snare und ohne Gitarren-Rolle, in zwei Fassungen:
  a  Lead ausgebaut: der Lead (Klang aus Runde 31, unveraendert) spielt auch die Stellen der Gitarre, mit neuen Figuren (Ruf, Antwort, Antrieb, Lauf, Pause).
  b  Orgel statt Gitarre: synthetisch angedeutete Orgel (klang_r33.py) auf den Gitarren-Stellen; der Lead bleibt wie in Runde 31.
Basis, Kick, Hi-Hat, Bass (gleiche Klang-Funktionen und Parameter), Aufbau-Tabelle, Hall, Duck und Laenge (68 s) kommen aus bauen_r31.py.
Aufruf (Pfade D:/...):
  python bauen_r33.py --tmp <ordner> --aus <ordner> --basis <basis120.pkl> [--was kampf|klaenge|alles] [--var a,b] [--stems]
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
import klang_r33 as O  # noqa: E402
from synth import SR, lin, n_of  # noqa: E402

VAR = {"v": "a"}
STEP, BAR = B.STEP, B.BAR

# --- Lead (Fassung a): neue Figuren, (Schritt, Laenge in Schritten, Akkordton r/t/f/o), nur Akkordtoene der Basis; Luecken sind Pausen
LEAD_FIG = {
    "ruf": [(0, 3, "o"), (3, 1, "f"), (4, 2, "t"), (6, 2, "r"), (8, 8, "t")],
    "antwort": [(2, 2, "f"), (4, 2, "o"), (6, 2, "f"), (10, 6, "t")],
    "antrieb": [(0, 3, "r"), (3, 3, "t"), (6, 2, "f"), (8, 3, "r"), (11, 3, "t"), (14, 2, "f")],
    "lauf": [(0, 2, "r"), (2, 2, "t"), (4, 2, "f"), (6, 2, "o"), (8, 8, "o")],
    "lang": [(0, 10, "o"), (12, 4, "f")],
}
LEAD_TAKTE = {12: "lang", 13: "antwort", 14: "ruf", 15: "antwort", 16: "ruf", 17: "antwort", 18: "antrieb", 19: "antrieb",
              20: "ruf", 21: "antwort", 22: "antrieb", 23: "lang",
              26: "ruf", 27: "antwort", 28: "antrieb", 29: "lauf", 30: "ruf", 31: "lang"}      # 24, 25: Pause


def lead_neu():
    ev = []
    for k, fig in LEAD_TAKTE.items():
        rb = B.grundton(k) + 24
        iv = {"r": 0, "t": B.terz(B.grundton(k)), "f": 7, "o": 12}
        for s, ln, c in LEAD_FIG[fig]:
            ev.append((k * BAR + s * STEP, "lead:%d:%d" % (rb + iv[c], ln), 0.9))
    return ev


# --- Orgel (Fassung b): (Schritt, Art oh gehalten / os gestossen, Laenge in Schritten, Anschlag)
ORG_FIG = {
    "H": [(0, "oh", 16, 0.9)],
    "HS": [(0, "oh", 12, 0.9), (12, "os", 2, 0.8), (14, "os", 2, 0.85)],
    "S1": [(0, "os", 2, 0.9), (3, "os", 2, 0.8), (6, "os", 3, 0.85), (10, "os", 2, 0.8), (12, "os", 3, 0.85)],
    "S2": [(0, "os", 3, 0.9), (4, "os", 2, 0.8), (6, "os", 2, 0.8), (8, "os", 3, 0.85), (12, "os", 2, 0.8), (14, "os", 2, 0.85)],
}
ORG_TAKTE = {12: "H", 13: "H", 14: "HS", 15: "S1", 18: "H", 19: "HS", 20: "S1", 21: "S2", 22: "S1", 23: "HS",
             26: "S1", 27: "S2", 28: "HS", 29: "S1", 30: "S2", 31: "H"}        # gleiche Takte wie die Gitarre in Fassung 1


def orgel_ereignisse():
    ev = []
    for k, fig in ORG_TAKTE.items():
        for s, art, ln, g in ORG_FIG[fig]:
            ev.append((k * BAR + s * STEP, "%s:%d:%d" % (art, B.grundton(k), ln), g))
    ev.append((B.SCHLUSS * BAR, "oh:%d:28" % B.grundton(0), 1.0))                 # Schlussakkord, 3,5 s
    return ev


# Pegelziele (RMS dBFS auf Skala der Basis), mit Stem-Pegeln gegen den Kick-Stem abgeglichen
ZIEL_ORG = {"oh": -22.0, "os": -20.0}
ZIEL_LEAD = {"a": -20.5, "b": -25.0}

_orig_klaenge = B.Klaenge


class Klaenge33(_orig_klaenge):
    def hole(self, key):
        a = key.split(":")
        if a[0] in ("oh", "os") and key not in self.roh:
            self.roh[key] = O.orgel(int(a[1]), int(a[2]) * STEP, a[0])
        return super().hole(key)


_orig_stueck = B.stueck_ereignisse


def stueck33(f):
    ev = _orig_stueck(f)
    ev["snare"] = []
    ev["gitarre"] = []
    if VAR["v"] == "a":
        ev["lead"] = [e for e in ev["lead"] if e[0] >= B.SCHLUSS * BAR] + lead_neu()
    else:
        ev["gitarre"] = orgel_ereignisse()
    for v in B.STIMMEN:
        ev[v].sort()
    return ev


B.Klaenge = Klaenge33
B.stueck_ereignisse = stueck33
B.PAN["gitarre"] = -0.3
B.SEND["gitarre"] = 0.3


def setze_variante(v):
    VAR["v"] = v
    B.ZIEL["oh"] = ("rms", ZIEL_ORG["oh"])
    B.ZIEL["os"] = ("rms", ZIEL_ORG["os"])
    B.ZIEL["lead"] = ("rms", ZIEL_LEAD[v])


def kampf_bauen33(v, basis, aus, tmp, stems):
    setze_variante(v)
    L, R, st, ev = B.kampf_mischen(1, basis)
    (L, R), i, pk, g = B.normieren([L, R], -23.0, tmp, "kampf33%s" % v)
    print("Variante %s: roh %.1f LUFS, Spitze %.1f dBFS, Verstaerkung %.1f dB" % (v, i, pk, g), flush=True)
    B.ogg_schreiben([L, R], Path(aus) / ("kampf-r33-%s.ogg" % v), tmp, sha=True)
    if stems:
        gl = lin(g)
        sd = Path(tmp) / ("stems%s" % v)
        sd.mkdir(exist_ok=True)
        n_ = len(L)
        B.write_wav(sd / "basis.wav", [[x * gl for x in (basis[0] * 3)[:n_]], [x * gl for x in (basis[1] * 3)[:n_]]])
        for s in B.STIMMEN:
            if s != "snare":
                name = "orgel" if (s == "gitarre" and v == "b") else s
                if s == "gitarre" and v == "a":
                    continue
                B.write_wav(sd / (name + ".wav"), [[x * gl for x in st[s][0]], [x * gl for x in st[s][1]]])
    json.dump({s: [(round(t, 4), k, round(gg, 3)) for t, k, gg in ev[s]] for s in B.STIMMEN}, open(Path(aus) / ("ereignisse33%s.json" % v), "w"))


def probe_bauen33(name, aus, tmp):
    """klang-orgel: gehaltener Akkord (Em, 3,5 s), dann die gestossene Figur ueber C und D (zwei Takte); klang-lead-figur: Lead allein, vier Takte aus Fassung a."""
    kl = B.Klaenge()
    ev = []
    if name == "orgel":
        setze_variante("b")
        ev.append((0.0, "oh:40:28", 0.95))
        for j, (root, fig) in enumerate([(36, "S1"), (38, "S2")]):
            for s, art, ln, g in ORG_FIG[fig]:
                ev.append((3.5 + j * BAR + s * STEP, "%s:%d:%d" % (art, root, ln), g))
        ev.append((3.5 + 2 * BAR, "oh:40:12", 0.95))
        n = n_of(3.5 + 2 * BAR + 1.5 + 0.6)
        ziel = -20.0
        datei = "klang-orgel.ogg"
    else:
        setze_variante("a")
        for j, k in enumerate((20, 21, 22, 23)):
            for t, key, g in LEAD_EREIGNISSE[k]:
                ev.append((j * BAR + t, key, g))
        n = n_of(4 * BAR + 1.6)
        ziel = -20.0
        datei = "klang-lead-figur.ogg"
    x = B.stem_rendern(ev, kl, n)
    (x,), i, pk, g = B.normieren([x], ziel, tmp, "probe33" + name, spitze_max=-0.5)
    f0, f1 = n_of(0.005), n_of(0.4)
    for j in range(f0):
        x[j] *= j / f0
    for j in range(f1):
        x[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / f1)
    B.ogg_schreiben([x], Path(aus) / datei, tmp, sha=False)
    print("%s: roh %.1f LUFS, Verstaerkung %.1f dB, Spitze %.1f, Laenge %.1f s" % (datei, i, g, pk + g, n / SR), flush=True)


LEAD_EREIGNISSE = {}
for _k in LEAD_TAKTE:
    LEAD_EREIGNISSE[_k] = [(t - _k * BAR, key, g) for t, key, g in lead_neu() if _k * BAR <= t < (_k + 1) * BAR]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", required=True)
    ap.add_argument("--was", default="alles", choices=["alles", "kampf", "klaenge"])
    ap.add_argument("--var", default="a,b")
    ap.add_argument("--stems", action="store_true")
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    Path(a.tmp).mkdir(parents=True, exist_ok=True)
    basis = B.basis_laden(a.basis)
    if a.was in ("alles", "klaenge"):
        probe_bauen33("orgel", a.aus, a.tmp)
        probe_bauen33("lead-figur", a.aus, a.tmp)
    if a.was in ("alles", "kampf"):
        for v in a.var.split(","):
            kampf_bauen33(v, basis, a.aus, a.tmp, a.stems)


if __name__ == "__main__":
    main()
