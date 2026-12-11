"""Messung des Tonwechsels im Chor-Motiv, Runde 7 (#907): r5-a (Einsatz 0,16 s, Ausklang 0,5 s), Fassung b (0,11 s / 0,34 s) und Fassung a (0,06 s / 0,18 s).

Aufruf:  python messen_uebergang_r7.py [motiv-stem-a.ogg motiv-stem-b.ogg]
Gemessen wird an der Frage (E G Fis E H, 120 BPM), trocken, nach derselben Vokalformung wie im Stueck:
  - Anstiegszeit 10 -> 90 % und Abfallzeit 90 -> 10 % der Huellkurve (Gleitmittel des Betrags, 8 ms) einer einzelnen Note E4 (1,4 s)
  - Ueberblendzeit: Dauer, in der die ausklingende Note noch ueber 10 % und die einsetzende schon ueber 10 % liegt (nominell, aus den Huellkurven)
  - Knackser-Pruefung: groesster Sprung zwischen zwei Samples in +-60 ms um jeden Noteneinsatz, gegen das 99,9-%-Nachbarsample der ganzen Spur
"""
import math
import subprocess
import sys
import wave
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import bauen_r6 as B  # noqa: E402
import bauen_r7 as B7  # noqa: E402
from bauen_r6 import R, K, B5  # noqa: E402
from synth import SR, add_wrapped, hp1, n_of, zeros  # noqa: E402


def huelle(x, ms=8.0):
    w = max(1, n_of(ms / 1000.0))
    a = [abs(v) for v in x]
    s = sum(a[:w])
    out = [0.0] * len(x)
    for i in range(len(x)):
        if i + w < len(x):
            s += a[i + w]
        if i - 1 >= 0:
            s -= a[i - 1]
        out[i] = s / w
    return out


def geformt6(x, off_s=16.0):
    return hp1(B.choir_post6(zeros(n_of(1.0)) + x, R.FORMANT, B5.LOW_MOTIV, 1.0, 3, n_of(96.0), n_of(off_s)), 20.0)


def einzelnote(att, rel):
    """Gewinn der Huellkurve = Huelle der Note / Huelle derselben Note mit 1 ms Einsatz und 3 s Haltezeit (gleiche Samen und Phasen,
    das Schweben der drei verstimmten Quellen kuerzt sich heraus). Anstieg 10 -> 90 % ab Beginn, Abfall 90 -> 10 % ab Ende der Haltezeit (1,4 s)."""
    x = huelle(geformt6(B.chor_stimme6(64, 1.4, 1.0, 1, att, rel)))
    ref = huelle(geformt6(B.chor_stimme6(64, 3.0, 1.0, 1, 0.001, 0.5)))
    g = [a / max(b, 1e-6) for a, b in zip(x, ref)]
    def erste(v0, ab, bis, auf):
        for i in range(ab, bis):
            if (g[i] >= v0) if auf else (g[i] <= v0):
                return i
        return None
    r10, r90 = erste(0.1, n_of(0.004), n_of(0.6), True), erste(0.9, n_of(0.004), n_of(0.6), True)
    f90, f10 = erste(0.9, n_of(1.35), len(x), False), erste(0.1, n_of(1.35), len(x), False)
    return 1000.0 * (r90 - r10) / SR, 1000.0 * (f10 - f90) / SR


def knackser(att, rel):
    B7.setup()
    ph = B.phrases()["frage"]
    buf = zeros(n_of(8 * R.BAR + 4.0))
    ons = []
    for k, (b, s, mi, ln, v) in enumerate(ph):
        t = (b * 16 + s) * R.STEP
        ons.append(n_of(t))
        add_wrapped(buf, B.chor_stimme6(mi, ln * R.STEP, v, k, att, rel), n_of(t), 1.0)
    pad = 4.0
    x = hp1(B.choir_post6(buf[-n_of(pad):] + buf, R.FORMANT, B5.LOW_MOTIV, pad, 3, n_of(96.0), n_of(16.0)), 20.0)
    pk = max(abs(v) for v in x)
    x = [v / pk for v in x]
    return sprung_je_einsatz(x, ons)


def sprung_je_einsatz(x, ons):
    d = sorted(abs(x[i] - x[i - 1]) for i in range(1, len(x)))
    p999 = d[int(0.999 * (len(d) - 1))]
    w = n_of(0.06)
    inn = set()
    for o in ons:
        inn.update(range(max(1, o - w), min(len(x), o + w)))
    mx_in = max(abs(x[i] - x[i - 1]) for i in inn)
    mx_out = max(abs(x[i] - x[i - 1]) for i in range(1, len(x)) if i not in inn)
    return mx_in, mx_out, p999


def stem_lesen(pfad):
    wav = Path(pfad).with_suffix(".tmp.wav")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(pfad), "-ac", "1", str(wav)], check=True)
    with wave.open(str(wav)) as w:
        raw = w.readframes(w.getnframes())
    wav.unlink()
    import array
    a = array.array("h", raw)
    return [v / 32768.0 for v in a]


def main():
    print("| Variante | Einsatz 10-90 % (ms) | Ausklang 90-10 % (ms) | Einsatz nominell (ms) | Ausklang nominell (ms) | Ueberblendung alt/neu nominell (ms) | groesster Sprung in +-60 ms um die Einsaetze | groesster Sprung sonst | 99,9-%-Nachbar |")
    print("|---|---|---|---|---|---|---|---|---|")
    for nm, att, rel in (("r5-a", B.ALT_ATT, B.ALT_REL), ("Fassung b", B7.ATT_B, B7.REL_B), ("Fassung a", B7.ATT_A, B7.REL_A)):
        an, ab = einzelnote(att, rel)
        mx, gm, p999 = knackser(att, rel)
        # Cosinus 10 -> 90 %: u = 0,2048 -> 0,7952, also 0,5904 der Zeit
        print("| %s | %.0f | %.0f | %.0f | %.0f | %.0f | %.5f | %.5f | %.5f |" % (nm, an, ab, 590.4 * att, 590.4 * rel, 1000 * rel, mx, gm, p999), flush=True)
    B7.setup()
    ons = [n_of(t) for t, _, _, _ in B.motiv_notes6()]
    for pfad in sys.argv[1:]:
        x = stem_lesen(pfad)
        o = [v for v in ons if v < len(x) - 10]
        mx, gm, p999 = sprung_je_einsatz(x, o)
        print("Motiv-Stem %s (Datei, Vollaussteuerung 1,0): groesster Sprung um Einsaetze %.5f, sonst %.5f, 99,9-%%-Nachbar %.5f" % (Path(pfad).name, mx, gm, p999))


if __name__ == "__main__":
    main()
