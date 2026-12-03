"""Runde 48 (Issue #907): Ursache des Knisterns je Verarbeitungsstufe eines Elements. Nimmt ein Element (trocken + Hall aus trocken47.pkl, Einbettung wie im Stueck),
schneidet einen Ausschnitt und misst die Knistern-Stellen (klick_r47.messen, Klickzahl >= 7, Spitze im 4-kHz-Hochpass >= -75 dBFS) nach jeder Stufe, mit der Endverstaerkung des Stuecks
(Stem-Gewinn plus Gesamtverstaerkung aus info47-a.json), damit der Schwellenpegel vergleichbar ist:
  1 trocken (Synthese und Gate/Filter)    2 trocken + Hall    3 + Hochpass 20 Hz und Abtastratenwandlung 22,05 kHz hin und zurueck (ohne ADPCM)    4 + ADPCM (volle PS1-Kette, wie im Stueck)
Aufruf: python diag_quelle_r48.py --tmp <ordner> --info <info47-a.json> --el synth|herz|gegen --von 0 --bis 10
"""
import argparse
import json
import math
import pickle
import sys
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde47"))
sys.path.insert(0, str(HERE.parent / "runde46"))
sys.path.insert(0, str(HERE.parent / "runde45"))
sys.path.insert(0, str(HERE.parent / "runde44"))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))
import bauen_r47 as BA  # noqa: E402
import klick_r47 as KL  # noqa: E402
import ps1_klang as P  # noqa: E402
from synth import SR, lin, n_of  # noqa: E402

PEGEL = -75.0


def ps1_ohne_adpcm(chans, pad_s=1.0):
    n = len(chans[0])
    p = n_of(pad_s)
    ints = [[int(round(v * 32767)) for v in c] for c in chans]
    padded = [c[-p:] + c + c[:p] for c in ints]
    low = P.resample(padded, SR, 22050)
    out = []
    for c in low:
        out.append([v / 32767.0 for v in P.play(c, 22050)[p:p + n]])
    return out


def ps1_nur_ganzzahl(chans):
    return [[round(v * 32767) / 32767.0 for v in c] for c in chans]


def mess(a):
    name, x, v0, v1 = a
    r = KL.messen([x], kreis=False)[0]
    kn = [s for s in r["knisterstellen"] if s[2] >= PEGEL and v0 + 0.5 <= s[0] <= v1 - 0.5]
    return name, kn


def resample_soxr(chans, rate_in, rate_out):
    """Wie P.resample, aber mit soxr (Sperrdaempfung ca. 120 dB) statt der Standardwandlung von swr."""
    import subprocess
    import tempfile
    if rate_in == rate_out:
        return [list(c) for c in chans]
    with tempfile.TemporaryDirectory() as td:
        src, dst = Path(td) / "a.wav", Path(td) / "b.wav"
        P.write_wav(src, chans, rate_in)
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(src), "-af", "aresample=%d:resampler=soxr:precision=28:cutoff=0.90" % rate_out,
                        "-c:a", "pcm_s16le", str(dst)], check=True)
        out, _ = P.read_wav(dst)
    return out


def play_soxr(samples, rate):
    import subprocess
    import tempfile
    with tempfile.TemporaryDirectory() as td:
        src, dst = Path(td) / "a.wav", Path(td) / "b.wav"
        P.write_wav(src, [list(samples)], rate)
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(src), "-af", "aresample=44100:resampler=soxr:precision=28", "-c:a", "pcm_s16le", str(dst)], check=True)
        out, _ = P.read_wav(dst)
    return out[0]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--info", required=True)
    ap.add_argument("--el", default="synth")
    ap.add_argument("--von", type=float, default=0.0)
    ap.add_argument("--bis", type=float, default=10.0)
    ap.add_argument("--voll", action="store_true", help="Kette ueber die volle Schleifenlaenge rechnen (gleiche ADPCM-Bloecke wie im Stueck), dann ausschneiden")
    ap.add_argument("--soxr", action="store_true")
    ap.add_argument("--hoch", action="store_true", help="Aufwaertswandlung mit soxr statt Gauss-Interpolation (nur Diagnose)")
    a = ap.parse_args()
    if a.soxr:
        P.resample = resample_soxr
    if a.hoch:
        P.play = play_soxr
    info = json.load(open(a.info))
    skala = lin(info["stem_gewinn_db"][a.el]) * lin(info["verstaerkung_db"])
    tr = pickle.loads((Path(a.tmp) / "trocken47.pkl").read_bytes())
    el = tr["el"][a.el]
    n = n_of(BA.LAENGE)
    d, w = el["dry"], el["wet"]
    i0, i1 = n_of(a.von), n_of(a.bis)
    st = {}
    fd = [BA.BA.falten2(list(c), n) for c in d]
    st["1 trocken"] = [c[i0:i1] for c in fd]
    mix = BA.BA.einbetten([list(d[0]), list(d[1])], [list(w[0]), list(w[1])], BA.EIN["dry_g"], BA.EIN["wet_g"], BA.EIN["lp_misch"], n)
    src = mix if a.voll else [c[i0:i1] for c in mix]
    cut = (lambda x: [c[i0:i1] for c in x]) if a.voll else (lambda x: x)
    st["2 trocken+Hall"] = [c[i0:i1] for c in mix]
    st["3 + Ganzzahl 16 Bit"] = cut(ps1_nur_ganzzahl(src))
    st["4 + Abtastratenwandlung 22,05 kHz"] = cut(ps1_ohne_adpcm(src))
    st["5 + ADPCM (volle PS1-Kette)"] = cut(P_voll(src))
    jobs = []
    for k, x in st.items():
        for c in (0, 1):
            jobs.append(("%s kanal %d" % (k, c), [v * skala for v in x[c]], a.von, a.bis))
    with ProcessPoolExecutor(max_workers=8) as ex:
        for name, kn in ex.map(mess, jobs):
            print("%-45s Knistern-Stellen %3d (%.3f je s); staerkste %.1f dBFS; Zeiten %s" % (name, len(kn), len(kn) / (a.bis - a.von - 1.0), max([s[2] for s in kn] + [-200.0]), [round(s[0] + 0, 3) for s in kn][:12]), flush=True)


def P_voll(seg):
    import ambiente_hp3 as AMB
    return AMB.ps1_loop(seg)


if __name__ == "__main__":
    main()
