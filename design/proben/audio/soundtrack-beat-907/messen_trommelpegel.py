"""Schlagwerkpegel im fertigen Stueck: Runde 1 Fassung c gegen Runde 4 (#907, Schritt 3). Misst nur, aendert nichts.
Runde 1 c wird mit den Mitteln von bauen_musik.py neu gerechnet (gleiche Skalierung sc und gleicher Endfaktor g wie die ganze Mischung),
einmal als ganzes Stueck, einmal nur mit dem Schlagwerk (ohne Bett, ohne Bass). Aufruf (Cache-Ordner in SILVERASH_MUSIK_CACHE):
    python messen_trommelpegel.py"""
import math
import os
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parents[3] / "tools" / "audio"))
import ambiente_hp3 as AMB  # noqa: E402
import bauen_musik as M  # noqa: E402
import musik_klang as K  # noqa: E402
from synth import lin  # noqa: E402


def rms_db(chans):
    n = len(chans[0])
    return 10.0 * math.log10(sum(v * v for c in chans for v in c) / (len(chans) * n) + 1e-20)


def spitze_db(chans):
    return 20.0 * math.log10(max(abs(v) for c in chans for v in c) + 1e-12)


def main():
    cache = Path(os.environ["SILVERASH_MUSIK_CACHE"]) / "b907-r1c-roh.pkl"
    raw = M.rohspuren("c", cache)
    full = M.mischen_stereo("c", raw, True)
    sc = lin(K.PEAK_DB) / max(max(abs(v) for v in c) for c in full)
    out_f = AMB.ps1_loop([[v * sc for v in c] for c in full])
    mean_db = rms_db(out_f)
    pk = max(max(abs(v) for v in c) for c in out_f)
    g = min(lin(M.TARGET_MEAN_DB - mean_db), lin(M.PEAK_LIMIT_DB) / pk)
    print("Runde 1 c ganzes Stueck: sc %.3f g %.3f RMS %.1f Spitze %.1f dBFS" % (sc, g, rms_db([[v * g for v in c] for c in out_f]),
                                                                       spitze_db([[v * g for v in c] for c in out_f])))
    # nur Schlagwerk: Bett leer, Bass leer
    leer = dict(raw)
    leer["choir"] = [0.0] * len(raw["choir"])
    leer["bell"] = [0.0] * len(raw["bell"])
    alt = M.schlagwerk

    def ohne_bass(key, n):
        b, d, h = alt(key, n)
        return [0.0] * n, d, h
    M.schlagwerk = ohne_bass
    nur = M.mischen_stereo("c", leer, True)
    M.schlagwerk = alt
    s = AMB.ps1_loop([[v * sc for v in c] for c in nur])
    s = [[v * g for v in c] for c in s]
    print("Runde 1 c nur Schlagwerk (Bassdrum, Snare, Geisterschlag, Klang, Hats; ohne Bass): RMS %.1f Spitze %.1f dBFS" % (rms_db(s), spitze_db(s)))


if __name__ == "__main__":
    main()
