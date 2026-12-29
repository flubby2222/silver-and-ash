"""Gemeinsames der Uebergangs-Proben (Issue #1208): lesen, mischen, messen. Alles 44,1 kHz stereo, float."""
import math
import re
import subprocess
from array import array
from pathlib import Path

SR = 44100
REPO = Path(__file__).resolve().parents[4]
# Spiellautstaerke der Musik auf main: Datei x SoundBoard.RestVolume (0,631) x MasterVolume (0,7).
SPIEL = 0.631 * 0.7


def lies(pfad, faktor=1.0):
    roh = subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-i", str(pfad), "-ar", str(SR), "-ac", "2", "-f", "f32le",
                          "-"], check=True, capture_output=True, timeout=600).stdout
    x = array("f", roh)
    if faktor != 1.0:
        x = array("f", (v * faktor for v in x))
    return x


def stille(sekunden):
    return array("f", bytes(4 * 2 * round(sekunden * SR)))


def lege(ziel, t, quelle, ab=0.0, dauer=None, huelle=None, pegel=1.0, schleife=True):
    """Mischt quelle (ab Sekunde ab, dauer Sekunden) bei Sekunde t in ziel. huelle(sek seit t) -> 0..1 (None = 1).
    Die Huellkurve wird in Schritten von 64 Werten gerechnet und dazwischen linear gefuehrt."""
    n_q = len(quelle) // 2
    n_z = len(ziel) // 2
    start = round(t * SR)
    erst = round(ab * SR)
    anzahl = n_z - start if dauer is None else min(round(dauer * SR), n_z - start)
    if not schleife:
        anzahl = min(anzahl, n_q - erst)
    schritt = 64
    for k0 in range(0, anzahl, schritt):
        k1 = min(k0 + schritt, anzahl)
        g0 = pegel * (huelle(k0 / SR) if huelle else 1.0)
        g1 = pegel * (huelle(k1 / SR) if huelle else 1.0)
        if g0 == 0.0 and g1 == 0.0:
            continue
        dg = (g1 - g0) / (k1 - k0)
        for k in range(k0, k1):
            g = g0 + dg * (k - k0)
            j = (erst + k) % n_q
            i = start + k
            ziel[2 * i] += quelle[2 * j] * g
            ziel[2 * i + 1] += quelle[2 * j + 1] * g
    return ziel


def rampe(von, nach, ab, dauer, form="linear"):
    """Huellkurve: bis ab der Wert von, dann in dauer Sekunden nach."""
    def h(s):
        if s <= ab:
            return von
        if s >= ab + dauer:
            return nach
        u = (s - ab) / dauer
        if form == "cos":
            u = (1 - math.cos(math.pi * u)) / 2
        return von + (nach - von) * u
    return h


def mal(*huellen):
    def h(s):
        v = 1.0
        for f in huellen:
            v *= f(s)
        return v
    return h


def ffmpeg_pipe(x, filt, ausgabe=("-f", "null", "-")):
    return subprocess.run(["ffmpeg", "-hide_banner", "-nostdin", "-nostats", "-f", "f32le", "-ar", str(SR), "-ac", "2",
                           "-i", "-", "-af", filt, *ausgabe], input=x.tobytes(), check=True, capture_output=True, timeout=600)


def lufs(x):
    r = ffmpeg_pipe(x, "ebur128=framelog=quiet")
    return float(re.findall(r"I:\s+(-?[\d.]+) LUFS", r.stderr.decode("utf-8", "replace"))[-1])


def momentan(x):
    """Momentane Lautheit (400 ms) alle 100 ms: [(Zeit s, LUFS)]."""
    r = ffmpeg_pipe(x, "apad=pad_dur=0.4,ebur128=metadata=1,ametadata=mode=print:key=lavfi.r128.M:file=-")
    text = r.stdout.decode("utf-8", "replace")
    zeiten = [float(v) for v in re.findall(r"pts_time:(-?[\d.]+)", text)]
    werte = [float(v) for v in re.findall(r"lavfi\.r128\.M=(-?[\d.]+)", text)]
    return list(zip(zeiten, werte))


def spitze_rms(x):
    """(Spitze dBFS, Effektivwert dBFS)."""
    sp = max(max(x), -min(x))
    qm = math.fsum(v * v for v in x) / len(x)
    return 20 * math.log10(sp + 1e-12), 10 * math.log10(qm + 1e-20)


def baender(x):
    """Anteil der Energie je Band in dB unter der Gesamtenergie (Filter zweimal, 24 dB je Oktave)."""
    ges = spitze_rms(x)[1]
    out = {}
    for name, filt in (("<150", "lowpass=f=150,lowpass=f=150"),
                       ("150-600", "highpass=f=150,highpass=f=150,lowpass=f=600,lowpass=f=600"),
                       ("600-3k", "highpass=f=600,highpass=f=600,lowpass=f=3000,lowpass=f=3000"),
                       (">3k", "highpass=f=3000,highpass=f=3000")):
        roh = ffmpeg_pipe(x, filt, ("-f", "f32le", "-")).stdout
        out[name] = spitze_rms(array("f", roh))[1] - ges
    return out


def schwerpunkt(x):
    r = ffmpeg_pipe(x, "pan=mono|c0=0.5*c0+0.5*c1,aspectralstats=win_size=4096:measure=centroid,"
                       "ametadata=mode=print:file=-")
    w = [float(v) for v in re.findall(r"centroid=([\d.eE+-]+)", r.stdout.decode("utf-8", "replace"))]
    w = sorted(v for v in w if v > 0)
    return w[len(w) // 2]


def huellkurve(x, fenster=0.01):
    """Effektivwert in dB je Fenster (mono)."""
    n = round(fenster * SR)
    out = []
    for a in range(0, len(x) // 2 - n + 1, n):
        s = 0.0
        for i in range(a, a + n):
            v = 0.5 * (x[2 * i] + x[2 * i + 1])
            s += v * v
        out.append(10 * math.log10(s / n + 1e-12))
    return out


def anschlaege(env, anstieg=6.0, fenster=3, sperre=8):
    """Zahl der Stellen, an denen der Pegel innerhalb von 30 ms um mehr als anstieg dB steigt (Sperre 80 ms)."""
    n, frei = 0, 0
    for i in range(fenster, len(env)):
        if i >= frei and env[i] - min(env[i - fenster:i]) >= anstieg and env[i] > -60:
            n += 1
            frei = i + sperre
    return n
