"""Misst, ob die Bossmusik mit einem Lautstaerke-Faktor zusammen mit Schuss und Gorms Ansagen uebersteuert (Issue #1251).

Aufruf: python boss_pegel.py <assets/audio> [Faktor ...]   (ohne Faktor: 1.41 1.99)
Rechnet wie der Mischer: Musik x Faktor + Geraeusche im vollen Pegel, alles x Master 0,7 (SoundBoard.MasterVolume).
Die Geraeusche setzen an jeder 0,2-s-Stelle der Schleife ein; ausgegeben wird die schlechteste Spitze je Fall und die Zahl
der Stellen ueber 0 dBFS. Nur Standardbibliothek und ffmpeg; dauert etwa zwei Minuten je Faktor.
"""
import array
import math
import subprocess
import sys

A = sys.argv[1]
FACTORS = [float(x) for x in sys.argv[2:]] or [1.41, 1.99]
MASTER = 0.7   # SoundBoard.MasterVolume
STEP = 4410 * 2  # Frames zwischen zwei Einsatzstellen (0,2 s)


def dec(name, channels):
    raw = subprocess.run(["ffmpeg", "-v", "quiet", "-i", f"{A}/{name}", "-f", "s16le", "-ac", str(channels), "-ar", "44100", "-"],
                         capture_output=True).stdout
    samples = array.array("h")
    samples.frombytes(raw)
    return [v / 32768 for v in samples]


def to_stereo(mono):
    out = [0] * (2 * len(mono))
    out[0::2] = mono
    out[1::2] = mono
    return out


def peak_at(base, sounds, offset):
    """Spitze der Summe, wenn alle sounds (Stereo-Listen) im Frame offset gemeinsam einsetzen."""
    peak = 0.0
    end = offset * 2 + max(len(s) for s in sounds)
    for i in range(offset * 2, end):
        v = base[i % len(base)] + sum(s[i - offset * 2] for s in sounds if i - offset * 2 < len(s))
        peak = max(peak, abs(v))
    return peak


def db(x):
    return 20 * math.log10(x) if x > 0 else -99


music = dec("musik-boss-r43.ogg", 2)
shot = to_stereo(dec("p1-schuss-1.wav", 1)[:44100])
windup = to_stereo(dec("p1-gorm-ankuendigung-schwung.wav", 1)[:44100])
slam = to_stereo(dec("p1-gorm-aufschlag.wav", 1)[:44100])
CASES = (("music+shot", [shot]), ("music+Gorm wind-up", [windup]), ("music+Gorm slam", [slam]),
         ("music+shot+Gorm wind-up same moment", [shot, windup]), ("music+shot+slam+wind-up", [shot, windup, slam]))
for factor in FACTORS:
    base = [v * factor for v in music]
    top = max(abs(v) for v in base)
    print(f"factor {factor}: music alone peak {db(top):.1f} dBFS (before master), {db(top * MASTER):.1f} after master {MASTER}")
    for name, sounds in CASES:
        peaks = [peak_at(base, sounds, off) * MASTER for off in range(0, len(music) // 2, STEP)]
        worst = max(peaks)
        print(f"  {name}: worst peak after master {db(worst):.1f} dBFS ({worst:.3f}), positions over 0 dBFS: {sum(p > 1.0 for p in peaks)}/{len(peaks)}")
