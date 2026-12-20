"""Drei Motive für den Levelaufstieg. Zeiten in Millisekunden, Tonhöhen in MIDI."""
from math import cos, exp, sin, sqrt, tau
from pathlib import Path
from random import Random
import struct
import subprocess
import sys
import wave

ROOT = Path(__file__).resolve().parent
SR = 44100
NAMES = ("levelaufstieg", "boon-gewaehlt", "skillpunkt-vergeben")

# Einsatz, Tonhöhe, Dauer, Gewicht. Überlappungen ergeben die Gegenstimmen.
SCORES = {
    "d": [
        (1500, [(0, 50, 690, .55), (5, 65, 245, .72), (160, 69, 195, .8),
                (295, 68, 155, .73), (401, 69, 160, .85), (502, 72, 179, .9),
                (595, 57, 805, .48), (620, 76, 255, 1), (797, 74, 650, .88),
                (835, 65, 570, .48)]),
        (850, [(0, 57, 710, .5), (0, 69, 196, .76), (115, 72, 196, .84),
               (235, 74, 560, 1)]),
        (760, [(0, 50, 664, .55), (0, 68, 155, .65), (97, 69, 199, 1),
               (235, 65, 470, .86)]),
    ],
    "e": [
        (1350, [(0, 45, 490, .89), (12, 64, 310, .69), (157, 72, 235, .75),
                (253, 69, 255, .67), (350, 52, 396, .74), (365, 71, 247, .8),
                (450, 74, 242, .85), (526, 76, 290, .92), (675, 57, 617, 1),
                (688, 72, 570, .93), (712, 64, 519, .56)]),
        (780, [(0, 52, 360, .68), (8, 64, 270, .8), (140, 72, 248, .79),
               (229, 76, 490, .91), (244, 57, 440, .71)]),
        (690, [(0, 69, 232, .84), (85, 64, 243, .72), (199, 57, 438, 1),
               (208, 72, 377, .52)]),
    ],
    "f": [
        (1560, [(0, 52, 923, .61), (0, 71, 460, .74), (142, 72, 451, .82),
                (292, 76, 432, .87), (427, 78, 397, .8), (534, 79, 418, .97),
                (586, 59, 890, .56), (683, 76, 820, 1), (758, 67, 709, .58)]),
        (890, [(0, 59, 795, .61), (0, 71, 321, .74), (93, 72, 338, .82),
               (202, 76, 630, 1)]),
        (810, [(0, 78, 314, .72), (91, 79, 340, .75), (169, 52, 563, .63),
               (195, 71, 560, 1)]),
    ],
}


def ramp(x):
    return .5 - .5 * cos(tau * .5 * min(1, x))


def render(style, duration, notes, target):
    samples = [0.] * round(SR * duration / 1000)
    rng = Random(1262)
    for start, key, length, weight in notes:
        offset = round(SR * start / 1000)
        size = round(SR * length / 1000)
        hz = 440 * 2 ** ((key - 69) / 12)
        noise = 0.
        for i in range(size):
            t, u = i / SR, i / size
            phase = tau * hz * t
            noise += .19 * (rng.uniform(-1, 1) - noise)
            if style == "d":
                # Bogenstrich mit kurzem Reibegeräusch und wachsendem Obertonanteil.
                env = ramp(t / .056) * ramp((1 - u) / .56)
                bow = .55 + .45 * sin(tau * .5 * u)
                tone = sin(phase) + bow * sum(
                    sin(k * phase) * .75 ** (k - 1) / k for k in range(2, 9))
                tone += .19 * noise * exp(-24 * t)
            elif style == "e":
                # Die Fellspannung fällt nach dem Anschlag rasch auf den Zielton.
                phase += tau * hz * .003 * (1 - exp(-44 * t))
                env = ramp(t / .012) * exp(-3.2 * u) * ramp((1 - u) / .42)
                tone = sin(phase) + exp(-19 * t) * (.31 * sin(2 * phase) + .47 * noise)
            else:
                # Luft schwillt vor dem Tonmaximum an, der Ausklang wird dunkler.
                crest = min(.24 * SR / size, .61)
                env = ramp(u / crest) * ramp((1 - u) / (1 - crest))
                tone = sin(phase) + (1 - u) * (.21 * sin(3 * phase) + 1.1 * noise)
            samples[offset + i] += weight * env * tone

    gain = 10 ** (target / 20) / sqrt(sum(x*x for x in samples) / len(samples))
    pcm = [round(x * gain * 32768) for x in samples]
    if max(map(abs, pcm)) > 32768 * 10 ** (-6 / 20) or any(pcm[-SR // 20:]):
        raise ValueError(f"Pegel oder Ausklang prüfen: {style} {duration}")
    return struct.pack(f"<{len(pcm)}h", *pcm)


def write(name, data):
    with wave.open(str(ROOT / name), "wb") as wav:
        wav.setparams((1, 2, SR, 0, "NONE", "NONE"))
        wav.writeframes(data)


def main():
    for style, scores in SCORES.items():
        clips = []
        for n, (duration, notes) in enumerate(scores, 1):
            data = render(style, duration, notes, -23 if n == 1 else -25)
            write(f"{style}{n}-{NAMES[n-1]}.wav", data)
            clips.append(data)
        write(f"satz-{style}-folge.wav", bytes(2 * SR).join(clips))
    meter = ROOT.parents[3] / "tools/audio/messen_ordner.py"
    subprocess.run([sys.executable, "-B", meter, ROOT, "--tabelle", ROOT / "messwerte.md"],
                   check=True)


if __name__ == "__main__":
    main()
