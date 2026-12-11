"""Messwerkzeug Runde 11 (#907): Rauschanteil und Tonhoehe je Schlagwerk-Stimme (nur Standardbibliothek + messlib).

Rauschanteil (Mass): Anteil der Energie im Band 40 Hz bis 16 kHz, der NICHT in Spektralspitzen liegt. Eine Spitze ist ein Bin, dessen
Leistung mehr als das 10fache des laufenden Medians (+-100 Bins) betraegt; dazu gehoeren die zusammenhaengenden Nachbarbins bis
13 dB unter der Spitze. Alles andere (Rauschband, Hall-Schleier, diffuse Energie) zaehlt als Rauschen. Teiltoene ohne harmonische Ordnung
(Fell-Moden) zaehlen als tonal, solange sie Linien bilden. Zweites Mass: spektrale Flachheit (geometrisches / arithmetisches Mittel der
Leistung, 100 Hz bis 12 kHz, in dB; 0 dB = weisses Rauschen, stark negativ = Linien).
Tonhoehe: staerkste Spitze zwischen 30 und 1000 Hz (parabolisch verfeinert) sowie die staerksten drei Spitzen.
"""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import messlib as L  # noqa: E402

SR = 44100


def leistung(x, N=65536, start=0):
    seg = x[start:start + N]
    seg = seg + [0.0] * (N - len(seg))
    han = [0.5 - 0.5 * math.cos(2 * math.pi * i / N) for i in range(N)]
    f = L.fft([s * h for s, h in zip(seg, han)])
    return [abs(f[k]) ** 2 for k in range(N // 2)]


def leistung_mittel(x, N=8192, hop=16384):
    """Mittleres Leistungsspektrum (Hann) ueber viele Fenster, nur Fenster mit Energie."""
    acc = [0.0] * (N // 2)
    n = 0
    han = [0.5 - 0.5 * math.cos(2 * math.pi * i / N) for i in range(N)]
    for s in range(0, len(x) - N, hop):
        seg = x[s:s + N]
        if sum(v * v for v in seg) < 1e-9:
            continue
        f = L.fft([a * h for a, h in zip(seg, han)])
        for k in range(N // 2):
            acc[k] += abs(f[k]) ** 2
        n += 1
    return [v / max(1, n) for v in acc]


def rauschanteil(P, N, sr=SR, fmin=40.0, fmax=16000.0, w=100):
    df = sr / N
    k0, k1 = int(fmin / df), min(len(P) - 1, int(fmax / df))
    tonal = [False] * len(P)
    # laufender Median ueber +-w Bins (alle w/4 Bins neu bestimmt, dazwischen gehalten: genuegt fuer die Grenze)
    med = [0.0] * len(P)
    step = max(1, w // 4)
    for k in range(k0, k1 + 1, step):
        win = sorted(P[max(0, k - w):k + w + 1])
        m = win[len(win) // 2]
        for j in range(k, min(k + step, k1 + 1)):
            med[j] = m
    k = k0
    while k <= k1:
        if P[k] > 10.0 * med[k] and P[k] >= P[k - 1] and P[k] >= P[k + 1]:
            lim = P[k] / 20.0
            a = k
            while a > k0 and P[a - 1] > lim and P[a - 1] <= P[a] * 1.0001:
                a -= 1
            b = k
            while b < k1 and P[b + 1] > lim and P[b + 1] <= P[b] * 1.0001:
                b += 1
            for j in range(a, b + 1):
                tonal[j] = True
        k += 1
    tot = sum(P[k0:k1 + 1])
    ton = sum(P[j] for j in range(k0, k1 + 1) if tonal[j])
    return 100.0 * (1.0 - ton / max(tot, 1e-30))


def flachheit(P, N, sr=SR, fmin=100.0, fmax=12000.0):
    df = sr / N
    seg = [max(v, 1e-30) for v in P[int(fmin / df):int(fmax / df)]]
    gm = math.exp(sum(math.log(v) for v in seg) / len(seg))
    am = sum(seg) / len(seg)
    return 10 * math.log10(gm / am)


def spitzen3(P, N, sr=SR, fmin=30.0, fmax=1000.0):
    sp = [math.sqrt(v) for v in P]
    pk = L.spitzen(sp, sr, N, anzahl=3, bereich_db=40.0, fmin=fmin, fmax=fmax)
    return pk


def schwerpunkt(P, N, sr=SR, fmin=200.0, fmax=16000.0):
    df = sr / N
    k0, k1 = int(fmin / df), int(fmax / df)
    return sum(k * df * P[k] for k in range(k0, k1)) / max(1e-30, sum(P[k0:k1]))


def stimme(x, name, N=65536):
    P = leistung(x, N)
    pk = spitzen3(P, N)
    return dict(name=name, rausch=rauschanteil(P, N), flach=flachheit(P, N), f0=pk[0][0] if pk else None,
                spitzen=[(round(f, 1), round(d, 1)) for f, d in pk], schwerp=schwerpunkt(P, N), dauer=len(x) / SR)


def zeile(m):
    return "%-8s Rauschanteil %5.1f %% | Flachheit %6.1f dB | Grundton %s Hz | Spitzen %s | Schwerpunkt %.0f Hz | Dauer %.2f s" % (
        m["name"], m["rausch"], m["flach"], "%.1f" % m["f0"] if m["f0"] else "-", m["spitzen"], m["schwerp"], m["dauer"])


if __name__ == "__main__":
    import bauen_r7 as B7
    import bauen_r3 as R
    B7.setup()
    kit = R.kit()
    for nm in ("kick", "snare", "ghost", "tomE", "tomB", "hat"):
        print(zeile(stimme(kit[nm], nm)), flush=True)
