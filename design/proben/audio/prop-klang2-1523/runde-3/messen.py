#!/usr/bin/env python3
"""Misst Runde 3 zu #1523 (Gittertuer A1/A2) gegen neu A aus Runde 2 und schreibt messwerte.md.

    python design/proben/audio/prop-klang2-1523/runde-3/messen.py
"""
import importlib.util
import math
import statistics
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
R2 = HERE.parent / "runde-2"
spec = importlib.util.spec_from_file_location("messen_r2", R2 / "messen.py")
Z = importlib.util.module_from_spec(spec)
spec.loader.exec_module(Z)
R, M, SR = Z.R, Z.M, 44100

# Name -> (Datei, Quietschen von s, bis s, Anschlag bei s)
PROBEN = {
    "neu A Schloss (Runde 2)": (R2 / "gitter-schloss-a.wav", 0.11, 0.37, 0.395),
    "A1/A2 Schloss": (HERE / "gitter-schloss.wav", 0.11, 0.37, 0.395),
    "neu A Schwung (Runde 2)": (R2 / "gitter-schwung-a.wav", 0.1, 0.85, 0.94),
    "A1 Schwung": (HERE / "gitter-schwung-a1.wav", 0.1, 0.85, 0.94),
    "A2 Schwung": (HERE / "gitter-schwung-a2.wav", 0.1, 1.76, 1.87),
}


def streuung_db(x, fenster_s):
    """Standardabweichung des Pegels in dB ueber aufeinander folgende Fenster: 0 = vollkommen gleichmaessig."""
    f = int(SR * fenster_s)
    return statistics.pstdev(M.dbfs(M.rms(x[i : i + f])) for i in range(0, len(x) - f, f))


def grundton(x):
    """Grundfrequenz je 46 ms per Autokorrelation; dazu die Klarheit (1 = streng periodisch)."""
    n, lo, hi = 2048, int(SR / 1500), int(SR / 300)
    werte, klar = [], []
    for start in range(0, len(x) - n + 1, n):
        w = x[start : start + n]
        r = {}
        for k in range(lo - 1, hi + 2):
            a, b = w[: n - k], w[k:]
            r[k] = sum(p * q for p, q in zip(a, b)) / math.sqrt(sum(p * p for p in a) * sum(q * q for q in b) or 1.0)
        spitzen = [k for k in range(lo, hi + 1) if r[k] >= r[k - 1] and r[k] >= r[k + 1]]
        if spitzen:
            beste = max(r[k] for k in spitzen)
            k = next(k for k in spitzen if r[k] >= 0.85 * beste)
            werte.append(SR / k)
            klar.append(r[k])
    return werte, klar


def messe(datei, von, bis, anschlag):
    x = M.lesen(datei)[0]
    q = x[int(von * SR) : int(bis * SR)]
    mittel, hoch = Z.anteile(q)
    ganz_mittel, _ = Z.anteile(x)
    hz, klar = grundton(q)
    schritte = [abs(1200 * math.log2(b / a)) for a, b in zip(hz, hz[1:])]
    n = 1
    while n < len(q):
        n *= 2
    e = [abs(c) ** 2 for c in R.fft([complex(v) for v in q + [0.0] * (n - len(q))])[: n // 2]]
    schwer = sum(k * SR / n * v for k, v in enumerate(e)) / (sum(e) or 1.0)
    i = int(anschlag * SR)
    return {"laenge": len(x) / SR, "spitze": M.dbfs(max(map(abs, x))), "mittel": mittel, "hoch": hoch,
            "ganz": ganz_mittel, "schwer": schwer, "lv50": streuung_db(q, 0.05), "lv10": streuung_db(q, 0.01),
            "hz": hz, "schritt": statistics.median(schritte), "klar": statistics.median(klar),
            "fq": R.fenster(x[:i], SR), "fa": R.fenster(x[i:], SR),
            "ende": M.dbfs(max(map(abs, x[-SR // 20 :]))), "ton": R.hervortreten(x, SR)}


def main():
    w = {n: messe(*v) for n, v in PROBEN.items()}
    t = ["# Hörprobe #1523, Runde 3: Gittertür dumpfer, gleichmäßiger, länger", "",
         "Urteil: „Wir nehmen A, Das quitschen soll aber etwas abgedumpft werden und gleichmäßiger, vllt auch länger, "
         "sein.“ **Alles ungehört:** nur gemessen. Bauen: `bauen.py`, `messen.py`, `film.py`.", "",
         "A1 = Länge wie neu A, A2 = Quietschen 1,9 s statt 0,97 s. Sonst gleich; das Aufschließen ist für beide "
         "dieselbe Datei (`gitter-schloss.wav`). Riegel und Anschlag: Seeds und Bausteine wie neu A, gleicher Pegel.",
         "", "## Vorher und nachher: das Quietschen allein", "",
         "Gemessen nur im Ausschnitt des Quietschens. *Schwerpunkt* = Frequenzschwerpunkt. *Schwankung* = "
         "Standardabweichung des Pegels über 50-ms- und 10-ms-Fenster (kleiner = gleichmäßiger). *Tonschritt* = "
         "mittlerer (Median) Sprung der Grundfrequenz von Fenster zu Fenster in Cent (100 = ein Halbton). "
         "*Klarheit* = Periodizität (1 = reiner Ton).", "",
         "| Klang | 2–5 kHz % | über 5 kHz % | Schwerpunkt Hz | Schwankung 50 ms dB | Schwankung 10 ms dB | "
         "Tonschritt Cent | Grundton Hz | Klarheit |", "|---|---|---|---|---|---|---|---|---|"]
    for n, m in w.items():
        t.append(f"| {n} | {m['mittel']:.1f} | {m['hoch']:.1f} | {m['schwer']:.0f} | {m['lv50']:.1f} | "
                 f"{m['lv10']:.1f} | {m['schritt']:.0f} | {min(m['hz']):.0f}–{max(m['hz']):.0f} | {m['klar']:.2f} |")
    t += ["", "## Ganze Datei", "",
          "| Klang | Länge s | Spitze dBFS | Fenster Quietschen dBFS | Fenster Anschlag dBFS | 2–5 kHz % | Ton dB (Hz) "
          "| letzte 50 ms dBFS |", "|---|---|---|---|---|---|---|---|"]
    for n, m in w.items():
        assert m["ende"] <= -50 and m["spitze"] <= -1, (n, m["ende"], m["spitze"])
        t.append(f"| {n} | {m['laenge']:.2f} | {m['spitze']:.1f} | {m['fq']:.1f} | {m['fa']:.1f} | {m['ganz']:.1f} | "
                 f"{m['ton'][0]:.0f} ({m['ton'][1]:.0f}) | {m['ende']:.0f} |")
    R.HERE = HERE
    R.blatt(["gitter-schwung-a1", "gitter-schwung-a2"], R.TMP / "spektrum-r3", HERE / "spektrogramme.png", 2.6)
    t += ["", "## Spektrogramme", "", "Links A1, rechts A2 (Zeitachse 2,6 s).", "",
          "![Spektrogramme](spektrogramme.png)", ""]
    (HERE / "messwerte.md").write_text("\n".join(t), encoding="utf-8", newline="\n")
    print("\n".join(t[t.index("## Vorher und nachher: das Quietschen allein") :]))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
