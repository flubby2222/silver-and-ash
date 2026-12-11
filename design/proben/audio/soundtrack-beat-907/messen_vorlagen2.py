"""Misst fremde WAV-Dateien als Messvorlage, Runde 4 (#907): Tonquellen und Trommeln. Nur lesend, nur Zahlen; nichts wird kopiert,
abgespielt oder uebernommen. Aufruf (Python mit -I):
    python -I messen_vorlagen2.py ton   <ausgabe.md> <wav> ...
    python -I messen_vorlagen2.py trommel <ausgabe.md> <wav> ...
Ton: Grundton (Oberwellen-Suche), Anstieg, Abfall -20/-40 dB, Teiltoene 1-10 (Pegel dB gegen den staerksten, Abweichung Cent vom
ganzzahligen Vielfachen), Tonanteil (Energie innerhalb +-35 Cent der Vielfachen), Schwerpunkt, Anteil > 3 kHz, Bewegung (Pegel- und
Frequenzschwankung des Grundtons ueber 1 s, Spitze-Spitze).
Trommel: Koerper-Grundton, Anstieg, Abfall, Koerper-zu-Rauschen (60-500 Hz gegen > 1 kHz in den ersten 80 ms), Anteil > 3 kHz,
Schwerpunkt, Teppich (Abfall des Anteils > 2 kHz auf -20 / -40 dB).
Die Funktionen messen_ton_signal / messen_trommel_signal messen auch eigene Klaenge im Speicher (gleiche Messung).
"""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))                                  # noetig, weil "python -I" das Skriptverzeichnis nicht aufnimmt
sys.path.insert(0, str(HERE.parents[3] / "tools" / "audio"))
import messlib as L  # noqa: E402
from synth import svf  # noqa: E402

N = 16384


def _bin(f, sr, n):
    return f * n / sr


def _peak_near(sp, sr, n, f, cents=60.0):
    """Staerkste Spitze (parabolisch verfeinert) im Bereich +-cents um f. Rueckgabe (Hz, dB) oder None."""
    lo = int(math.floor(_bin(f * 2 ** (-cents / 1200.0), sr, n)))
    hi = int(math.ceil(_bin(f * 2 ** (cents / 1200.0), sr, n)))
    lo, hi = max(2, lo), min(len(sp) - 3, hi)
    if hi <= lo:
        return None
    k = max(range(lo, hi + 1), key=lambda i: sp[i])
    a, b, c = math.log(max(sp[k - 1], 1e-12)), math.log(max(sp[k], 1e-12)), math.log(max(sp[k + 1], 1e-12))
    den = a - 2 * b + c
    off = 0.5 * (a - c) / den if den != 0 else 0.0
    off = max(-0.5, min(0.5, off))          # bei flachem Spektrum nie ausserhalb des Messfensters
    return (k + off) * sr / n, L.db(sp[k])


def grundton(sp, sr, n):
    """Grundton ueber eine Oberwellen-Suche: Kandidaten sind Spektralspitzen und ihre Teiler, bewertet nach der Zahl und Staerke der
    Teiltoene auf ganzzahligen Vielfachen (1..8); der tiefste Kandidat mit mindestens 90 % der besten Wertung gewinnt."""
    pk = L.spitzen(sp, sr, n, anzahl=12, bereich_db=40.0, fmin=40.0, fmax=3000.0)
    if not pk:
        return None
    top = pk[0][1]
    cands = set()
    for f, _ in pk[:6]:
        for d in (1, 2, 3, 4):
            if 40.0 <= f / d <= 1500.0:
                cands.add(round(f / d, 1))
    best = []
    for c in cands:
        s = 0.0
        for k in range(1, 9):
            p = _peak_near(sp, sr, n, c * k, 30.0)
            if p:
                s += max(0.0, 40.0 + p[1] - top)
        best.append((s, c))
    if not best:
        return pk[0][0]
    mx = max(s for s, _ in best)
    c = min(c for s, c in best if s >= 0.9 * mx)
    p = _peak_near(sp, sr, n, c, 50.0)
    return p[0] if p else c


def teiltoene(sp, sr, n, f0, anzahl=10):
    out = []
    for k in range(1, anzahl + 1):
        if k * f0 > sr / 2 - 300:
            out.append(None)
            continue
        p = _peak_near(sp, sr, n, k * f0, 60.0)
        out.append(None if p is None else (p[0], p[1], L.cent(p[0], k * f0)))
    return out


def tonanteil(sp, sr, n, f0):
    tot = ton = 0.0
    for kb, v in enumerate(sp):
        f = kb * sr / n
        if f < 40.0 or f > 12000.0:
            continue
        e = v * v
        tot += e
        k = max(1, round(f / f0))
        if abs(L.cent(f, k * f0)) <= 35.0:
            ton += e
    return 100.0 * ton / max(tot, 1e-30)


def bewegung(x, sr, f0, start, dauer=1.0):
    """Frequenz- und Pegelschwankung des Grundtons (Spitze-Spitze nach Abzug des Trends), Fenster 4096, Schritt 2048."""
    nw = 4096
    fr, pg = [], []
    pos = start
    while pos + nw <= len(x) and pos < start + int(dauer * sr):
        sp = L.spektrum(x, pos, nw)
        p = _peak_near(sp, sr, nw, f0, 60.0)
        if p and p[0] > 0.0:
            fr.append(L.cent(p[0], f0))
            pg.append(p[1])
        pos += 2048
    if len(fr) < 4:
        return None, None

    def pp(v):
        n_ = len(v)
        xm = (n_ - 1) / 2.0
        ym = sum(v) / n_
        sl = sum((i - xm) * (y - ym) for i, y in enumerate(v)) / sum((i - xm) ** 2 for i in range(n_))
        r = [y - (ym + sl * (i - xm)) for i, y in enumerate(v)]
        return max(r) - min(r)
    return pp(fr), pp(pg)


def messen_ton_signal(x, sr, name, f0_fest=None):
    """f0_fest: bekannter Grundton in Hz (eigene Klaenge); sonst Oberwellen-Suche (bei Chorklaengen mit Vibrato unzuverlaessig)."""
    peak = max(abs(v) for v in x)
    rise, tpeak, d20, d40 = L.huell_kennzahlen(x, sr)
    ip = max(range(len(x)), key=lambda i: abs(x[i]))
    start = max(0, min(ip + int(0.05 * sr), len(x) - N)) if len(x) > N else 0
    sp = L.spektrum(x, start, N)
    f0 = f0_fest or grundton(sp, sr, N)
    if f0 is None:
        return dict(name=name, dur=len(x) / sr, peak=L.db(peak), rise=rise, d20=d20, d40=d40, f0=None)
    t = teiltoene(sp, sr, N, f0)
    ref = max(p[1] for p in t if p)
    sc, hi = L.schwerpunkt_und_hoehen(sp, sr, N)
    fv, pv = bewegung(x, sr, f0, start)
    return dict(name=name, dur=len(x) / sr, peak=L.db(peak), rise=rise, d20=d20, d40=d40, f0=f0,
                lev=[None if p is None else p[1] - ref for p in t], cent=[None if p is None else p[2] for p in t],
                ton=tonanteil(sp, sr, N, f0), sc=sc, hi=hi, fv=fv, pv=pv)


def messen_trommel_signal(x, sr, name):
    peak = max(abs(v) for v in x)
    rise, tpeak, d20, d40 = L.huell_kennzahlen(x, sr)
    ip = max(range(len(x)), key=lambda i: abs(x[i]))
    n80 = 4096
    seg = x[ip:ip + int(0.08 * sr)]
    seg = seg + [0.0] * (n80 - len(seg)) if len(seg) < n80 else seg[:n80]
    sp = L.spektrum(seg, 0, n80)
    pk = L.spitzen(sp, sr, n80, anzahl=3, bereich_db=40.0, fmin=60.0, fmax=500.0)
    fb = pk[0][0] if pk else None
    e = lambda lo, hi: sum(v * v for kb, v in enumerate(sp) if lo <= kb * sr / n80 < hi)
    eb, er = e(60.0, 500.0), e(1000.0, sr / 2)
    sc, hi = L.schwerpunkt_und_hoehen(sp, sr, n80)
    hp = svf(list(x[:min(len(x), int(2.0 * sr))]), 2000.0, 0.707, "hp")
    hrise, htp, h20, h40 = L.huell_kennzahlen(hp, sr)
    return dict(name=name, dur=len(x) / sr, peak=L.db(peak), rise=rise, d20=d20, d40=d40, fb=fb,
                bn=10 * math.log10(max(eb, 1e-30) / max(er, 1e-30)), sc=sc, hi=hi, t20=h20, t40=h40)


def _fm(v, fmt="%.0f"):
    return "-" if v is None else fmt % v


def zeile_ton(m):
    if m.get("f0") is None:
        return "| %s | %.2f | %.1f | %.0f | %s | %s | - | - | - | - | - | - |" % (m["name"], m["dur"], m["peak"], m["rise"], _fm(m["d20"]), _fm(m["d40"]))
    lev = " ".join("-" if v is None else "%.0f" % v for v in m["lev"])
    cen = " ".join("-" if (c is None or l is None or l < -30.0) else "%+.0f" % c for c, l in zip(m["cent"], m["lev"]))
    return "| %s | %.2f | %.1f | %.0f | %s | %s | %.1f | %s | %s | %.0f%% | %.0f / %.0f%% | %s / %s |" % (
        m["name"], m["dur"], m["peak"], m["rise"], _fm(m["d20"]), _fm(m["d40"]), m["f0"], lev, cen, m["ton"], m["sc"], m["hi"],
        _fm(m["fv"], "%.0f"), _fm(m["pv"], "%.1f"))


def zeile_trommel(m):
    return "| %s | %.2f | %.1f | %.0f | %s | %s | %s | %.1f | %.0f%% | %.0f | %s / %s |" % (
        m["name"], m["dur"], m["peak"], m["rise"], _fm(m["d20"]), _fm(m["d40"]), _fm(m["fb"], "%.0f"), m["bn"], m["hi"], m["sc"],
        _fm(m["t20"]), _fm(m["t40"]))


KOPF_TON = ["| Datei | Dauer s | Spitze dBFS | Anstieg ms | Abfall -20 dB ms | Abfall -40 dB ms | Grundton Hz | Teiltöne 1-10 (dB gegen den stärksten) | Abweichung Cent (Teiltöne über -30 dB) | Tonanteil | Schwerpunkt Hz / Anteil > 3 kHz | Bewegung 1 s: Frequenz Cent / Pegel dB (Spitze-Spitze) |",
            "|---|---|---|---|---|---|---|---|---|---|---|---|"]
KOPF_TROMMEL = ["| Datei | Dauer s | Spitze dBFS | Anstieg ms | Abfall -20 dB ms | Abfall -40 dB ms | Körper-Grundton Hz | Körper zu Rauschen dB (60-500 Hz gegen > 1 kHz, erste 80 ms) | Anteil > 3 kHz (erste 80 ms) | Schwerpunkt Hz | Teppich (> 2 kHz): Abfall -20 / -40 dB ms |",
                "|---|---|---|---|---|---|---|---|---|---|---|"]


def main():
    art = sys.argv[1]
    out = Path(sys.argv[2])
    rows = []
    for p in sys.argv[3:]:
        x, sr = L.lese_wav(p)
        name = Path(p).stem.replace("Cymatics - ", "")
        try:
            m = messen_ton_signal(x, sr, name) if art == "ton" else messen_trommel_signal(x, sr, name)
            z = zeile_ton(m) if art == "ton" else zeile_trommel(m)
        except Exception as ex:  # eine Datei darf die Messreihe nicht abbrechen
            z = "| %s | Messfehler: %s |" % (name, ex)
        rows.append(z)
        print(z, flush=True)
    out.write_text("\n".join((KOPF_TON if art == "ton" else KOPF_TROMMEL) + rows) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
