"""Runde 32 (Issue #907): Fassung 1 aus Runde 31, Snare ersatzlos entfernt, E-Gitarre durch einen Zerr-Synth ersetzt (a oder b, siehe klang_r32.py).

Alles andere ist bauen_r31.py (Basis, Kick, Hi-Hat, Bass, Lead, Muster, Aufbau, Duck, Hall, Normierung); hier werden nur drei Stellen ueberschrieben:
  1. keine Snare-Ereignisse (auch kein Fuell-Wirbel, kein Schlag im Schlussakkord), Kick/Hi-Hat-Muster unveraendert,
  2. die Gitarren-Schluessel gp/go erzeugen den Zerr-Synth der gewaehlten Variante,
  3. Pegelziele fuer gp/go (Effektivwert statt Spitze, weil der Synth gehalten oder verzerrt ist).
Aufruf (Pfade D:/...):
  python bauen_r32.py --tmp <ordner> --aus <ordner> --basis <basis120.pkl> [--was kampf|klaenge|alles] [--var a,b] [--stems]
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
import klang_r32 as Z  # noqa: E402
from synth import SR, lin, n_of  # noqa: E402

VAR = {"v": "a"}
# Pegelziel je Klang (RMS in dBFS auf der Basis-Skala) fuer gp/go; zum Abgleich mit dem Kick-Stem in den Stems gemessen
ZIEL_GP = {"a": -18.5, "b": -22.0}
ZIEL_GO = {"a": -18.5, "b": -22.0}


class Klaenge32(B.Klaenge):
    def hole(self, key):
        a = key.split(":")
        if a[0] in ("gp", "go") and key not in self.roh:
            self.roh[key] = Z.rolle(VAR["v"], a[0], int(a[1]))
        return super().hole(key)


_orig_stueck = B.stueck_ereignisse


def _ohne_snare(f):
    ev = _orig_stueck(f)
    ev["snare"] = []
    return ev


B.Klaenge = Klaenge32
B.stueck_ereignisse = _ohne_snare


def setze_variante(v):
    VAR["v"] = v
    B.ZIEL["gp"] = ("rms", ZIEL_GP[v])
    B.ZIEL["go"] = ("rms", ZIEL_GO[v])


def kampf_bauen32(v, basis, aus, tmp, stems):
    setze_variante(v)
    L, R, st, ev = B.kampf_mischen(1, basis)
    (L, R), i, pk, g = B.normieren([L, R], -23.0, tmp, "kampf32%s" % v)
    print("Variante %s: roh %.1f LUFS, Spitze %.1f dBFS, Verstaerkung %.1f dB" % (v, i, pk, g), flush=True)
    B.ogg_schreiben([L, R], Path(aus) / ("kampf-r32-%s.ogg" % v), tmp, sha=True)
    if stems:
        gl = lin(g)
        sd = Path(tmp) / ("stems%s" % v)
        sd.mkdir(exist_ok=True)
        n_ = len(L)
        B.write_wav(sd / "basis.wav", [[x * gl for x in (basis[0] * 3)[:n_]], [x * gl for x in (basis[1] * 3)[:n_]]])
        for s in B.STIMMEN:
            if s != "snare":
                B.write_wav(sd / (s + ".wav"), [[x * gl for x in st[s][0]], [x * gl for x in st[s][1]]])
    json.dump({s: [(round(t, 4), k, round(gg, 3)) for t, k, gg in ev[s]] for s in B.STIMMEN}, open(Path(tmp) / ("ereignisse32%s.json" % v), "w"))


def probe_bauen32(v, aus, tmp):
    """Klang allein: vier Takte der Gitarren-Figur aus Fassung 1 (Grundtoene E3, C3, D3, A2), 9,8 s."""
    setze_variante(v)
    kl = B.Klaenge()
    n = n_of(4 * B.BAR + 1.8)
    ev = []
    for j, (k, rb) in enumerate([(0, 0), (1, 4), (2, 6), (3, 12)]):
        for t, key, g in B.gitarre_ereignisse(1, k, rb):
            ev.append((j * B.BAR + t, key, g))
    x = B.stem_rendern(ev, kl, n)
    (x,), i, pk, g = B.normieren([x], -21.0, tmp, "probe32" + v, spitze_max=-0.5)
    f0, f1 = n_of(0.005), n_of(0.4)
    for j in range(f0):
        x[j] *= j / f0
    for j in range(f1):
        x[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / f1)
    B.ogg_schreiben([x], Path(aus) / ("klang-zerrsynth-%s.ogg" % v), tmp, sha=False)
    print("klang-zerrsynth-%s: roh %.1f LUFS, Verstaerkung %.1f dB, Spitze %.1f, Laenge %.1f s" % (v, i, g, pk + g, n / SR), flush=True)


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
    for v in a.var.split(","):
        if a.was in ("alles", "klaenge"):
            probe_bauen32(v, a.aus, a.tmp)
        if a.was in ("alles", "kampf"):
            kampf_bauen32(v, basis, a.aus, a.tmp, a.stems)


if __name__ == "__main__":
    main()
