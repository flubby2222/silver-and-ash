"""Messung Runde 11 (#907): Schlag-Stems r9-b gegen r11-a/b (Rauschanteil, Flachheit, Anteil ueber 1,4 und 3 kHz, Spitzen),
Lautheit und Pegel der Doppeldateien, Regel-20-(2)-Kennzahlen der Snare (r5-a-Kit gegen r4-b-Vorlage). Nur Messung."""
import array
import math
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import messen_r11 as M  # noqa: E402
import bauen_r9 as B9  # noqa: E402

SR = 44100


def laden(pfad, mono=True):
    r = subprocess.run(["ffmpeg", "-v", "error", "-i", str(pfad), "-f", "f32le", "-ac", "1" if mono else "2", "-ar", str(SR), "-"],
                       capture_output=True, check=True)
    a = array.array("f")
    a.frombytes(r.stdout)
    return list(a)


def db(v):
    return 20 * math.log10(max(v, 1e-12))


def anteil(P, N, lo, hi=SR / 2):
    df = SR / N
    tot = sum(P[int(40 / df):int(16000 / df)])
    return 100.0 * sum(P[int(lo / df):int(min(hi, 16000) / df)]) / max(tot, 1e-30)


def stem(pfad, name):
    x = laden(pfad)
    N = 8192
    P = M.leistung_mittel(x, N=N, hop=16384)
    pk = M.spitzen3(P, N)
    rms = math.sqrt(sum(v * v for v in x) / len(x))
    print("%-10s RMS %.1f dBFS | Spitze %.1f dBFS | Rauschanteil %.1f %% | Flachheit %.1f dB | Energie >1,4 kHz %.1f %% | >3 kHz %.1f %% | Spitzen(30-1000 Hz) %s | Schwerpunkt %.0f Hz"
          % (name, db(rms), db(max(abs(v) for v in x)), M.rauschanteil(P, N), M.flachheit(P, N), anteil(P, N, 1400), anteil(P, N, 3000),
             [(round(f, 1), round(d, 1)) for f, d in pk], M.schwerpunkt(P, N)), flush=True)


def datei(pfad, name):
    x = laden(pfad, mono=False)
    l = x[0::2]
    lufs = B9._lufs_datei(["-i", str(pfad)])
    n = len(l)
    fs = lambda a, b: db(math.sqrt(sum(v * v for v in l[int(a * SR):int(b * SR)]) / max(1, int(b * SR) - int(a * SR))))
    # Naht der Doppelung bei der halben Laenge
    h = n // 2
    sprung = abs(l[h] - l[h - 1])
    d = sorted(abs(l[i] - l[i - 1]) for i in range(1, h))
    p999 = d[int(0.999 * (len(d) - 1))]
    print("%-8s Lautheit %.2f LUFS | Dauer %.2f s | Pegel +-1 s um die Naht (%.1f s): %.1f dBFS (davor 2 s %.1f, danach 2 s %.1f) | Nahtsprung %.5f gegen 99,9-%%-Nachbar %.5f: %s"
          % (name, lufs, n / SR, h / SR, fs(h / SR - 1, h / SR + 1), fs(h / SR - 2, h / SR), fs(h / SR, h / SR + 2), sprung, p999,
             "ok" if sprung <= p999 else "NICHT ok"), flush=True)


def regel20():
    import bauen_r7 as B7
    import bauen_r3 as R
    import bauen_r4 as R4
    import messen_vorlagen2 as MV
    B7.setup()
    kit = R.kit()
    for nm, x in (("snare r4-b (R4.snare4 Standard)", R4.snare4()), ("snare r9-b/kit5a (235 Hz)", kit["snare"]), ("ghost kit5a", kit["ghost"])):
        m = MV.messen_trommel_signal(x, SR, nm)
        print("%-34s Spitze %.1f dB | Anstieg %.0f | Abfall auf -20 dB %s ms | Schwerpunkt %.0f Hz | Anteil >3 kHz %.1f %%" % (
            nm, m["peak"], m["rise"], m["d20"], m["sc"], m["hi"] * 100 if m["hi"] <= 1 else m["hi"]), flush=True)
    import bauen_r11 as B11
    for nm in ("snare", "ghost"):
        x = B11.ersatz(nm)
        m = MV.messen_trommel_signal(x, SR, nm + " r11-Ersatz (ungeregelt)")
        print("%-34s Spitze %.1f dB | Anstieg %.0f | Abfall auf -20 dB %s ms | Schwerpunkt %.0f Hz | Anteil >3 kHz %.1f %%" % (
            nm + " r11-Ersatz (ungeregelt)", m["peak"], m["rise"], m["d20"], m["sc"], m["hi"] * 100 if m["hi"] <= 1 else m["hi"]), flush=True)


if __name__ == "__main__":
    print("## Schlag-Stems", flush=True)
    stem(HERE / "runde9" / "stems" / "hub-r9-b-schlag.ogg", "r9-b")
    stem(HERE / "stems" / "hub-r11-a-schlag.ogg", "r11-a")
    stem(HERE / "stems" / "hub-r11-b-schlag.ogg", "r11-b")
    print("## Doppeldateien", flush=True)
    datei(HERE / "runde9" / "hub-r9-b-2x.ogg", "r9-b")
    datei(HERE / "hub-r11-a-2x.ogg", "r11-a")
    datei(HERE / "hub-r11-b-2x.ogg", "r11-b")
    print("## Regel 20 (2)", flush=True)
    regel20()
    print("FERTIG", flush=True)
