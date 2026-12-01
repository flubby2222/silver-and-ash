"""Messung Runde 12 (#907): Tom E / Tom B, r9-b (kit5a) gegen die synthetischen Ersatz-Toms (nur Messung, trockene Einzelklaenge).
Je Klang: Grundton (staerkste Spitze 30-1000 Hz, ganzer Klang), Tonhoehenverlauf (Spitze nahe f0 in Fenstern 0-25, 25-60, 60-150, 150-300 ms),
Ausklingzeit auf -20 dB (Huellkurve 1 ms RMS, Zeit vom Maximum bis zum letzten Mal ueber -20 dB), Rauschanteil (messen_r11), Obertonanteil
(Energieanteil ausserhalb f0 +- 12 %, 40 Hz - 16 kHz), Schwerpunkt, Spitze der ersten 10 ms im Verhaeltnis zum Gesamt-RMS (Anschlagschaerfe)."""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import messen_r11 as M  # noqa: E402
import messlib as L  # noqa: E402

SR = 44100


def verlauf(x, f0, fenster=((0, 25), (25, 60), (60, 150), (150, 300))):
    """Spitze nahe f0 (0,7 f0 bis 1,5 f0) je Zeitfenster; Fenster mit Nullauffuellung auf 16384 fuer feine Frequenzaufloesung."""
    out = []
    N = 16384
    for a, b in fenster:
        s, e = int(a * SR / 1000), int(b * SR / 1000)
        seg = x[s:e]
        han = [0.5 - 0.5 * math.cos(2 * math.pi * i / max(1, len(seg) - 1)) for i in range(len(seg))]
        seg = [v * h for v, h in zip(seg, han)] + [0.0] * (N - len(seg))
        f = L.fft(seg)
        P = [abs(f[k]) ** 2 for k in range(N // 2)]
        df = SR / N
        k0, k1 = int(0.7 * f0 / df), int(1.5 * f0 / df)
        k = max(range(k0, k1), key=lambda i: P[i])
        out.append((a, b, round(k * df, 1)))
    return out


def ausklang20(x, ms=1.0):
    n = int(ms * SR / 1000)
    env = [math.sqrt(sum(v * v for v in x[i:i + n]) / n) for i in range(0, len(x) - n, n)]
    mx = max(env)
    i0 = env.index(mx)
    lim = mx * 10 ** (-20 / 20)
    last = i0
    for i in range(i0, len(env)):
        if env[i] > lim:
            last = i
    return (last - i0) * ms + ms, i0 * ms


def obertonanteil(x, f0, N=65536):
    P = M.leistung(x, N)
    df = SR / N
    tot = sum(P[int(40 / df):int(16000 / df)])
    ein = sum(P[int(0.88 * f0 / df):int(1.12 * f0 / df) + 1])
    return 100.0 * (1.0 - ein / max(tot, 1e-30))


def klang(x, name, f0):
    m = M.stimme(x, name)
    d20, tmax = ausklang20(x)
    sp = max(abs(v) for v in x[:int(0.01 * SR)])
    rms = math.sqrt(sum(v * v for v in x) / len(x))
    return dict(name=name, f0=m["f0"], rausch=m["rausch"], d20=d20, tmax=tmax, ober=obertonanteil(x, f0), verlauf=verlauf(x, f0),
                schwerp=m["schwerp"], anschlag=20 * math.log10(max(sp, 1e-12) / rms), dauer=len(x) / SR, spitzen=m["spitzen"])


def zeile(k):
    return ("%-14s Grundton %.1f Hz | Verlauf %s | Abfall auf -20 dB %.0f ms (Maximum bei %.0f ms) | Rauschanteil %.1f %% | Obertonanteil %.1f %% | "
            "Schwerpunkt %.0f Hz | Anschlag/RMS %.1f dB | Spitzen %s") % (
        k["name"], k["f0"], " ".join("%d-%d ms: %.1f" % v for v in k["verlauf"]), k["d20"], k["tmax"], k["rausch"], k["ober"], k["schwerp"], k["anschlag"], k["spitzen"])


if __name__ == "__main__":
    import bauen_r7 as B7
    import bauen_r3 as R
    B7.setup()
    kit = R.kit()
    which = sys.argv[1:] or ["alt"]
    if "alt" in which:
        for nm, f0 in (("tomE", 82.4), ("tomB", 61.8)):
            print(zeile(klang(kit[nm], nm + " r9-b", f0)), flush=True)
    if "neu" in which:
        import bauen_r12 as B12
        for st in "ab":
            for nm, f0 in (("tomE", 82.4), ("tomB", 61.8)):
                print(zeile(klang(B12.ersatz(nm, st), nm + " r12-" + st, f0)), flush=True)
