"""Einzelproben Runde 13 (#907): Snare und Geisterschlag der Fassungen a und b solo, je vier Schlaege, Kette wie im Stueck, jede Datei auf -20 LUFS.

Aufruf:  python bauen_einzelproben_r13.py --aus <ordner> --tmp <ordner>
Vergleich: die alten Klaenge (r9-b) liegen in einzelproben-r9b/ (03-snare, 04-geisterschlag).
"""
import argparse
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_einzelproben as E  # noqa: E402,I001
import bauen_r13 as B13  # noqa: E402
import bauen_r3 as R  # noqa: E402
import bauen_r7 as B7  # noqa: E402
from synth import write_wav  # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    ap.add_argument("--tmp", required=True)
    a = ap.parse_args()
    out = Path(a.aus)
    out.mkdir(parents=True, exist_ok=True)
    Path(a.tmp).mkdir(parents=True, exist_ok=True)
    B7.setup()
    kit0 = R.kit()
    for st in "ab":
        for nm, fn, vel in (("snare", "snare", 1.0), ("ghost", "geisterschlag", 0.5)):
            kit = dict(kit0, **{nm: B13.ersatz(nm, st)})
            ch = E.schlaege(kit, nm, vel, 0.0, R.DRUM_SEND)
            l0 = E.lufs_von(ch, a.tmp, "m")
            g = min(E.ZIEL_LUFS - l0, E.SPITZE_MAX_DB - E.spitze_db(ch))
            ch = [[v * E.lin(g) for v in c] for c in ch]
            l1 = E.lufs_von(ch, a.tmp, "n")
            wav = Path(a.tmp) / ("%s-%s.wav" % (st, fn))
            write_wav(wav, ch)
            R.ogg(wav, out / ("%s-%s.ogg" % (st, fn)))
            wav.unlink()
            print("%s-%s: %.2f s, vorher %.2f LUFS, Verstaerkung %+.2f dB, nachher %.2f LUFS, Spitze %.2f dBFS, Schwerpunkt %.0f Hz"
                  % (st, fn, len(ch[0]) / E.SR, l0, g, l1, E.spitze_db(ch), E.schwerpunkt(ch)), flush=True)
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
