"""Drei einstimmige Jingles aus der Klangbibliothek des Spiels."""
import sys
import wave
import struct
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE.parents[3] / "tools/audio"))
import musik_klang as k
import musik_erzeugen as music
import ps1_klang
import synth as s

# MIDI-Töne, Abstände in ms, relative Akzente. Der Zielton bekommt 245 ms.
MOTIVE = {
    "g": [
        ([59, 64, 67, 66, 59, 64], [125, 125, 250, 125, 125], [8, 9, 10, 7, 8, 11]),
        ([59, 64, 67, 64], [100, 100, 150], [7, 9, 8, 10]),
        ([59, 64], [125], [8, 10])],
    "h": [
        ([64, 62, 59, 64, 67, 71], [180, 110, 220, 110, 180], [10, 7, 9, 7, 8, 10]),
        ([59, 64, 67, 71], [120, 100, 145], [10, 7, 8, 10]),
        ([64, 62, 59], [145, 110], [9, 7, 10])],
    "i": [
        ([55, 59, 64, 55, 59, 69, 64], [125, 125, 190, 125, 125, 190], [8, 7, 10, 8, 8, 9, 11]),
        ([55, 59, 64], [125, 125], [8, 7, 10]),
        ([69, 64], [180], [8, 10])]
}
NAMES = ["levelaufstieg", "boon-gewaehlt", "skillpunkt-vergeben"]


def voice(style, midi, ms):
    release = ms * .00053
    dur = ms / 1000 - release
    attack = {"g": .019, "h": .012, "i": .026}[style]
    # Fester Start je Tonhöhe, damit die kurze Stimme nicht durch Phasenauslöschung kippt.
    args = dict(attack=attack, release=release, seed=1262 if style != "g" else (7 if midi == 64 else 4))
    raw = k.choir_raw(midi, dur, **args)
    form = music.choir_post(raw, (.3, .15, .06), .5, 0)
    choir = s.hp1([a + .48*b for a, b in zip(raw, form)], 130)
    pipe = k.organ(midi, dur, regs=((1, 1), (2, .34), (3, .13)), **args)
    ratio = {"g": .78, "h": .15, "i": .5}[style]
    x = [ratio*a + (1-ratio)*b for a, b in zip(s.normalize(choir, 1), s.normalize(pipe, 1))]
    x = s.svf(s.hp1(x, 120), {"g": 780, "h": 1850, "i": 950}[style])
    return s.fade_edges(s.normalize(x, 1), 9, 20)


def render(style, score, target):
    notes, steps, accents = score
    x = s.zeros(s.n_of((sum(steps) + 305)/1000))
    start = 0
    for midi, step, weight in zip(notes, steps + [255], accents, strict=True):
        s.add_into(x, voice(style, midi, step-10), s.n_of(start/1000), weight)
        start += step
    pcm = [round(v) for v in s.normalize(x, 21000)]
    y = ps1_klang.process([pcm], rate=k.PS1_RATE)[0]
    gain = 32768 * s.lin(target) / (sum(v*v for v in y)/len(y))**.5
    print(style, notes, accents, target, round(gain, 5))
    return struct.pack(f"<{len(y)}h", *(round(v*gain) for v in y))


def save(name, pcm):
    with wave.open(str(HERE/name), "wb") as w:
        w.setparams((1, 2, s.SR, 0, "NONE", "NONE"))
        w.writeframes(pcm)


if __name__ == "__main__":
    for key, scores in MOTIVE.items():
        clips = []
        for n, score in enumerate(scores):
            clips.append(render(key, score, -25 if n else -23))
            save(f"{key}{n+1}-{NAMES[n]}.wav", clips[-1])
        save(f"satz-{key}-folge.wav", bytes(2*s.SR).join(clips))
