"""Runde 46 (Issue #907): Raum-Messung. Misst an einer Datei oder einem Stem (nur Standardbibliothek, FFT aus messlib):
  schwerpunkt_hz   Spektralschwerpunkt des mittleren Leistungsspektrums (Mono-Mitte, 4096er Fenster, Hann, alle 0,25 s)
  schwerpunkt_ab200_hz  Schwerpunkt der Leistung ab 200 Hz
  ueber3k_pct      Anteil der Leistung ueber 3 kHz
  f95_hz           Frequenz, unter der 95 % der Leistung liegen
  hoehen_db        Pegel 3-8 kHz minus Pegel 0,3-1 kHz (Hoehenabfall, je kleiner desto dunkler)
  breite_db        Seite/Mitte-Leistung in dB (Stereobreite; -inf = mono, 0 dB = sehr breit)
  korr_lr          Korrelation linker/rechter Kanal
  abfall_db_s      blinder Nachhall-Schaetzer: Median der Abfallraten (dB je s) aller fallenden Huellkurven-Strecken (>= 0,6 s, Fall >= 6 dB) im Band 0,2-3 kHz; rt60 = 60 / Rate
Aufruf: python messraum_r46.py <datei.ogg|wav> [...]
"""
import array
import math
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent))
import messlib as ML  # noqa: E402

SR = 44100


def lade(pfad, kanaele=2, filt=None):
    cmd = ["ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(pfad).replace("\\", "/")]
    if filt:
        cmd += ["-af", filt]
    cmd += ["-f", "f32le", "-ac", str(kanaele), "-ar", str(SR), "-"]
    raw = subprocess.run(cmd, capture_output=True, check=True).stdout
    a = array.array("f")
    a.frombytes(raw)
    return [list(a[c::kanaele]) for c in range(kanaele)]


def mono(st):
    return [0.5 * (a + b) for a, b in zip(*st)] if len(st) == 2 else list(st[0])


def mittel_leistung(x, N=4096, hop=0.25):
    """Mittleres Leistungsspektrum (Liste N/2) ueber alle Fenster mit Hann."""
    acc = [0.0] * (N // 2)
    h = int(hop * SR)
    han = [0.5 - 0.5 * math.cos(2 * math.pi * i / N) for i in range(N)]
    nf = 0
    for s in range(0, max(1, len(x) - N), h):
        seg = x[s:s + N]
        if len(seg) < N:
            break
        f = ML.fft([a * b for a, b in zip(seg, han)])
        for k in range(N // 2):
            acc[k] += abs(f[k]) ** 2
        nf += 1
    return [v / max(1, nf) for v in acc]


def kennzahlen_spektrum(p, N=4096):
    tot = sum(p) + 1e-30
    df = SR / N
    sc = sum(k * df * v for k, v in enumerate(p)) / tot
    hi = sum(v for k, v in enumerate(p) if k * df >= 3000.0) / tot
    cum = 0.0
    f95 = 0.0
    for k, v in enumerate(p):
        cum += v
        if cum >= 0.95 * tot:
            f95 = k * df
            break

    def band(a, b):
        return sum(v for k, v in enumerate(p) if a <= k * df < b) + 1e-30
    hoehen = 10 * math.log10(band(3000, 8000) / band(300, 1000))
    return sc, 100.0 * hi, f95, hoehen


def schwerpunkt_ab(p, lo=200.0, N=4096):
    """Spektralschwerpunkt nur der Leistung ab lo Hz (Hz): zeigt, wie hell die Anteile ueber dem Grundton-Bereich sind."""
    df = SR / N
    den = sum(v for k, v in enumerate(p) if k * df >= lo) + 1e-30
    return sum(k * df * v for k, v in enumerate(p) if k * df >= lo) / den


def breite(st):
    if len(st) < 2:
        return -99.0, 1.0
    l, r = st
    m = sum(((a + b) * 0.5) ** 2 for a, b in zip(l, r)) + 1e-30
    s = sum(((a - b) * 0.5) ** 2 for a, b in zip(l, r)) + 1e-30
    sl, sr_ = sum(a * a for a in l), sum(b * b for b in r)
    lr = sum(a * b for a, b in zip(l, r)) / math.sqrt(sl * sr_ + 1e-30)
    return 10 * math.log10(s / m), lr


def abfall_blind(x, fenster=0.05):
    """Median der Abfallraten (dB/s) ueber fallende Strecken der Huellkurve (Leistung in 50-ms-Fenstern)."""
    w = int(fenster * SR)
    e = [10 * math.log10(max(1e-14, sum(v * v for v in x[i:i + w]) / w)) for i in range(0, len(x) - w, w)]
    # leicht glaetten (3 Fenster)
    e = [sum(e[max(0, i - 1):i + 2]) / len(e[max(0, i - 1):i + 2]) for i in range(len(e))]
    raten = []
    i = 0
    while i < len(e) - 2:
        j = i
        while j + 1 < len(e) and e[j + 1] <= e[j] + 0.3:
            j += 1
        dt = (j - i) * fenster
        if dt >= 0.6 and e[i] - e[j] >= 6.0:
            raten.append((e[i] - e[j]) / dt)
        i = max(j, i + 1)
    if not raten:
        return None, 0
    raten.sort()
    return raten[len(raten) // 2], len(raten)


def messen(pfad, stereo=None, blind=True):
    st = stereo if stereo is not None else lade(pfad)
    m = mono(st)
    p = mittel_leistung(m)
    sc, hi, f95, hoehen = kennzahlen_spektrum(p)
    bw, lr = breite(st)
    res = dict(schwerpunkt_hz=round(sc, 1), schwerpunkt_ab200_hz=round(schwerpunkt_ab(p), 1), ueber3k_pct=round(hi, 3), f95_hz=round(f95, 0), hoehen_db=round(hoehen, 1), breite_db=round(bw, 1), korr_lr=round(lr, 3))
    if blind:
        band = lade(pfad, 1, "highpass=f=200,lowpass=f=3000")[0] if pfad else m
        r, n = abfall_blind(band)
        res.update(abfall_db_s=None if r is None else round(r, 1), rt60_blind_s=None if r is None else round(60.0 / r, 2), strecken=n)
    return res


if __name__ == "__main__":
    for d in sys.argv[1:]:
        print(d, messen(d))
