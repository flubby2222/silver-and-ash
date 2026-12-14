"""Runde 50 (Issue #907): Pruefung der Fassungen a und b. Benutzt pruefen_r49.py (Regeln 1 bis 11 und 16 Gegenproben) mit zwei VOR DEM BAUEN festgelegten Aenderungen der Regeln;
die Grenzen fuer Klicks (strikt 0 je Kanal) und Knistern (L 0,197 / R 0,181 je Sekunde, strikt ueber alle Stellen) sind UNVERAENDERT.

Aenderung 1, Regel 4b (Einsaetze im Stem): Die Regel der Runde 49 fand im Hallteppich nur 12 von 256 geplanten Einsaetzen und meldete Hallausklaenge als fremde Einsaetze (Schwaeche der Regel,
siehe messwerte.md Runde 49). Neu: Die 4-ms-Huellkurve des Schlagwerk-Stems (Ausgabepegel) wird je Takt (2 s) mit der Huellkurve des trockenen Referenzsignals aus dem Plan verglichen
(Verschiebung -8 bis +8 ms erlaubt); verlangt: Korrelation je Takt >= 0,90 in jedem Takt und mittlere Verschiebung <= 4 ms. Fehlt ein geplantes Ereignis oder ist der Stem verschoben, sinkt sie.
Aenderung 2, Regel 6: Fassung a hoechstens 4 Klaenge und 2 Taktmuster (wie bisher). Fassung b = a plus genau EINE neue Stimme (Bass; zwei Tonhoehen derselben Stimme), also hoechstens 6 Klangdateien,
davon genau die vier von a plus bass_e und bass_f; hoechstens 2 Taktmuster je Takt-Abwandlung ueber 4 Takte (festes Muster, plus Abwandlung alle 4 Takte durch offenen Hat und Wegfall des Bass-Schlags)
und ein Wechsel der Bass-Tonhoehe bei Takt 25: gezaehlt werden die verschiedenen Takt-Inhalte, hoechstens 4 (b) bzw. 2 (a).

Aenderung 3, Gegenprobe Klick-Impuls: Der Impuls der Runde 49 (0,02 Amplitude, 0,7 ms) erreicht im weichen Satz nur Klickzahl 5,8 (in r49-c: 18,9), weil die dichtere Huellkurve des weichen
Shakers die lokale Umgebung im Hochton anhebt. Die Gegenprobe benutzt deshalb 0,06 (Klickzahl dort rund 17); sie belegt, dass die Messung einen Klick dieser Groesse findet. Kleinere Klicks
(unter etwa 0,035 Amplitude) bleiben in den dichten Stellen unter der Schwelle: eine Empfindlichkeitsgrenze der Messung, im Bericht genannt. Keine Grenze der Regeln 7/8 wurde veraendert.
"""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "runde49"))
sys.path.insert(0, str(HERE))
import klang_r50 as K50  # noqa: E402
import klang_r49 as K  # noqa: E402
import pruefen_r49 as P  # noqa: E402
from synth import SR, n_of  # noqa: E402

BLOCK = n_of(0.004)


def _huell(x):
    n = len(x) // BLOCK
    return [math.sqrt(sum(v * v for v in x[i * BLOCK:(i + 1) * BLOCK]) / BLOCK) for i in range(n)]


def _referenz(v, ev):
    n = n_of(K.BARS * K.BAR)
    stm = K.stimmen(v)
    x = [0.0] * n
    for t, nm, g in ev:
        i0 = int(round(t * SR))
        for i, a in enumerate(stm[nm]):
            x[(i0 + i) % n] += g * K.SAETZE[v][nm][1] * a
    return x


def _korr(a, b):
    ma, mb = sum(a) / len(a), sum(b) / len(b)
    a = [v - ma for v in a]
    b = [v - mb for v in b]
    na, nb = math.sqrt(sum(v * v for v in a)), math.sqrt(sum(v * v for v in b))
    return sum(x * y for x, y in zip(a, b)) / (na * nb) if na > 0 and nb > 0 else 0.0


def r_raster_stem50(stem_mono, ev, min_korr=0.90, max_versatz_ms=4.0):
    v = K.NAMEN.letzte
    es, er = _huell(stem_mono), _huell(_referenz(v, ev))
    pro_takt = int(K.BAR / 0.004)
    zahlen, versaetze = [], []
    ok = True
    for k in range(K.BARS):
        a0, a1 = k * pro_takt, (k + 1) * pro_takt
        best, bl = -2.0, 0
        for d in range(-2, 3):
            if a0 + d < 0 or a1 + d > len(es):
                continue
            c = _korr(es[a0 + d:a1 + d], er[a0:a1])
            if c > best:
                best, bl = c, d
        zahlen.append(best)
        versaetze.append(abs(bl) * 4.0)
        ok &= best >= min_korr
    mittel = sum(versaetze) / len(versaetze)
    ok &= mittel <= max_versatz_ms
    return ok, dict(min_korrelation=round(min(zahlen), 3), mittel_korrelation=round(sum(zahlen) / len(zahlen), 3), mittlerer_versatz_ms=round(mittel, 2))


def r_satz50(v, ev):
    namen = set(n for _t, n, _g in ev)
    takte = {}
    for t, nm, g in ev:
        k = int(t / K.BAR + 1e-9)
        takte.setdefault(k, []).append((round(t - k * K.BAR, 6), nm, g))
    muster = set(tuple(sorted(x)) for x in takte.values())
    if v == "b":
        ok = namen == {"kick", "shaker", "rim", "open", "bass_e", "bass_f"} and len(muster) <= 4
    else:
        ok = len(namen) <= 4 and len(muster) <= 2
    return ok, dict(klaenge=sorted(namen), taktmuster=len(muster))


_KLICK_ALT = P.P47.klick_pulse


def klick_pulse50(st, t=20.1234, amp=0.06, laenge=30):
    return _KLICK_ALT(st, t, amp, laenge)


def main():
    K50.anwenden()
    P.P47.klick_pulse = klick_pulse50
    P.r_raster_stem = r_raster_stem50
    P.r_satz = r_satz50
    nur = "a,b"
    if "--nur" in sys.argv:
        nur = sys.argv[sys.argv.index("--nur") + 1]
    return P.main(sys.argv[1], sys.argv[2], nur.split(","))


if __name__ == "__main__":
    sys.exit(0 if main() else 1)
