"""Misst fremde WAV-Dateien als Messvorlage (#907 Runde 3). Nur lesend, nur Zahlen: Nichts wird kopiert, abgespielt oder in ein Stueck
uebernommen. Aufruf (Python mit -I): python -I messen_vorlagen.py <ausgabe.md> <wav> [<wav> ...]
Je Datei: Dauer, Spitzenpegel, Anstieg (von -20 dB unter der Spitze bis zur Spitze), Abfall (Spitze bis -20 / -40 dB), Grundton,
sechs staerkste Teiltoene (Hz, Verhaeltnis zum Grundton, Pegel gegen die staerkste Spitze), Spektralschwerpunkt und Anteil > 3 kHz
je fuer den Anschlag (30 ms ab Spitze) und den Koerper (ab 40 ms nach der Spitze).
"""
import math
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))   # noetig, weil "python -I" das Skriptverzeichnis nicht aufnimmt
import messlib as L  # noqa: E402


def messen(pfad):
    x, sr = L.lese_wav(pfad)
    return messen_signal(x, sr, Path(pfad).name)


def messen_signal(x, sr, name):
    """Gleiche Messung fuer ein Signal im Speicher (eigene Klaenge, Vorher/Nachher)."""
    peak = max(abs(v) for v in x)
    rise, tpeak, d20, d40 = L.huell_kennzahlen(x, sr)
    ip = max(range(len(x)), key=lambda i: abs(x[i]))
    N = 16384
    body0 = ip + int(0.04 * sr)
    if body0 + 2048 > len(x):
        body0 = max(0, len(x) - 4096)
    spb = L.spektrum(x, body0, N)
    pk = L.spitzen(spb, sr, N, anzahl=24, bereich_db=45.0, fmin=25.0, fmax=12000.0)
    NA = 2048
    spa = L.spektrum(x, max(0, ip - int(0.002 * sr)), NA)
    sca, hia = L.schwerpunkt_und_hoehen(spa, sr, NA)
    scb, hib = L.schwerpunkt_und_hoehen(spb, sr, N)
    if not pk:
        return dict(name=name, dur=len(x) / sr, peak=L.db(peak), rise=rise, d20=d20, d40=d40, f0=None, teil=[], sca=sca, hia=hia, scb=scb, hib=hib)
    top = pk[0][1]
    f0 = min((p for p in pk if p[1] > top - 12.0 and p[0] < 1500.0), key=lambda p: p[0], default=pk[0])[0]
    teil = sorted(pk[:6], key=lambda p: p[0])
    return dict(name=name, dur=len(x) / sr, peak=L.db(peak), rise=rise, d20=d20, d40=d40, f0=f0,
                teil=[(f, f / f0, d - top) for f, d in teil], sca=sca, hia=hia, scb=scb, hib=hib)


def zeile(m):
    fm = lambda v: "-" if v is None else "%.0f" % v
    t = "; ".join("%.0f Hz (x%.2f, %.0f dB)" % p for p in m["teil"])
    return "| %s | %.2f | %.1f | %.0f | %s | %s | %s | %s | %.0f / %.0f | %.0f%% / %.0f%% |" % (
        m["name"], m["dur"], m["peak"], m["rise"], fm(m["d20"]), fm(m["d40"]),
        "-" if m["f0"] is None else "%.1f" % m["f0"], t, m["sca"], m["scb"], m["hia"], m["hib"])


def main():
    out = Path(sys.argv[1])
    rows = []
    for p in sys.argv[2:]:
        m = messen(p)
        rows.append(m)
        print(zeile(m), flush=True)
    kopf = ["| Datei | Dauer s | Spitze dBFS | Anstieg ms | Abfall -20 dB ms | Abfall -40 dB ms | Grundton Hz | Teiltoene (Hz, Verhaeltnis, dB) | Schwerpunkt Hz Anschlag / Koerper | Anteil > 3 kHz Anschlag / Koerper |",
            "|---|---|---|---|---|---|---|---|---|---|"]
    out.write_text("\n".join(kopf + [zeile(m) for m in rows]) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
