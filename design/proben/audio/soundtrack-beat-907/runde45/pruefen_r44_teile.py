"""Hilfsfunktionen fuer pruefen_r45.py: Naht-Pruefung, Einsatzmessung und Herzschlag-Messung der Basis (unveraenderte Kopie aus runde44/pruefen_r44.py, das beim Import laeuft)."""
import math
from synth import SR, n_of

BAR = 2.0


def pr_naht(chs):
    n = len(chs[0])
    sprung = []
    for c in chs:
        d = sorted(abs(c[i] - c[i - 1]) for i in range(1, n, 1))
        p999 = d[int(0.999 * (len(d) - 1))]
        j = abs(c[0] - c[-1])
        sprung.append((j, p999))
    ok1 = all(j <= pk for j, pk in sprung)
    # Huellkurve in 50-ms-Fenstern (Mono), Sprung an der Naht gegen das Innere
    w = n_of(0.05)
    mono = [0.5 * (a + b) for a, b in zip(chs[0], chs[1])]
    rms = [10.0 * math.log10(max(1e-12, sum(x * x for x in mono[i:i + w]) / w)) for i in range(0, n - w + 1, w)]
    inn = sorted(abs(rms[i] - rms[i - 1]) for i in range(1, len(rms)))
    p99 = inn[int(0.99 * (len(inn) - 1))]
    # Naht: letztes Fenster zum ersten
    nahts = abs(rms[-1] - rms[0])
    return ok1 and nahts <= p99, sprung, nahts, p99


def einsaetze(x, schwelle_rel=0.05, ruhe=0.03):
    """Einsatzzeiten (s) im Mono-Stem: erstes Sample ueber schwelle_rel * Maximum nach mindestens `ruhe` s darunter (kreisfoermig ab Beginn des Stems)."""
    pk = max(abs(v) for v in x)
    s = schwelle_rel * pk
    nr = n_of(ruhe)
    out, still = [], nr          # Anfang: so tun, als sei vorher Ruhe (Naht wird unten extra behandelt)
    for i, v in enumerate(x):
        if abs(v) > s:
            if still >= nr:
                out.append(i / SR)
            still = 0
        else:
            still += 1
    return out


def herzschlaege(mono, ts=(22.0, 46.0, 58.0)):
    """Einsatz der Herzschlag-Trommel in der Basis: groesster Anstieg der tiefpassgefilterten Huellkurve (70 Hz, 20 ms) im Fenster +-1 s."""
    k = 1 - math.exp(-2 * math.pi * 70 / SR)
    res = []
    for T in ts:
        i0, i1 = n_of(T - 1.0) % len(mono), n_of(T + 1.0)
        y1 = y2 = 0.0
        e = []
        for i in range(i0, i1):
            y1 += k * (mono[i] - y1)
            y2 += k * (y1 - y2)
            e.append(abs(y2))
        h, w = n_of(0.005), n_of(0.02)
        env = [(sum(e[j:j + w]) / w) for j in range(0, len(e) - w, h)]
        best = max(range(2, len(env) - 2), key=lambda j: env[j + 2] - env[j])
        res.append(T - 1.0 + best * h / SR)
    return res
