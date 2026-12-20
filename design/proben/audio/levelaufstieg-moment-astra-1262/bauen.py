"""XP-Sprung und Punktgewinn, nur Synthese, alle Zeiten in ms."""
import struct
import sys
import wave
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.dont_write_bytecode = True
sys.path.insert(0, str(HERE.parents[3] / "tools/audio"))
import brunnenklang as well
import musik_klang as music
import ps1_klang
import synth as s

# MIDI-Ton, Zeit bis zum nächsten Einsatz, Gewicht. Letzter Wert enthält die Ausblendzeit.
SCORES = {
    "j": ([(76, 155, 8), (79, 130, 8), (83, 110, 9), (86, 100, 8),
           (88, 150, 9), (76, 260, 11)],
          [(71, 130, 9), (83, 235, 10)]),
    "k": ([(52, 200, 8), (59, 185, 9), (62, 135, 7), (64, 125, 9),
           (67, 170, 10), (64, 300, 11)],
          [(55, 155, 8), (59, 125, 9), (64, 245, 10)]),
    "l": ([(64, 110, 9), (71, 220, 10), (67, 110, 8), (74, 220, 10),
           (71, 110, 8), (76, 250, 11)],
          [(67, 110, 8), (74, 145, 9), (71, 205, 10)])
}


# Gedämpfte Fassungen von J (Tonfolge, Rhythmus, Länge unverändert):
# Faktor für die Teiltöne 2 bis 4, Grenzfrequenz, Anstieg in s, Pegel Aufstieg/Punkt in dBFS RMS.
DAMP = {"ja": (.70, 3800, .012, -22.5, -24.5),
        "jb": (.45, 2800, .016, -23.0, -25.0),
        "jc": (.25, 2000, .022, -24.0, -26.0)}
for _k in DAMP:
    SCORES[_k] = SCORES["j"]


def note(key, midi, seconds):
    if key in DAMP:
        scale, cutoff, attack, _, _ = DAMP[key]
        parts = [(1, 1, 1), (2, .35*scale, 1.7), (3, .21*scale, 2), (4, .13*scale, 2.4)]
        x = well.teiltoene(seconds, music.hz(midi), parts, 9, attack, cutoff)
        return well.kosinus_aus(s.fade_edges(x, 5, 5), seconds*.45)
    if key == "k":
        # Register aus der Musikbibliothek, weicher Anblasanteil.
        x = music.organ(midi, seconds*.47, regs=((1, 1), (2, .54), (3, .24), (4, .11)),
                        attack=.021, release=seconds*.53, seed={59: 2, 62: 1, 64: 1}.get(midi, 0))
        return s.fade_edges(s.svf(x, 1550), 13, 30)
    # Nur ganzzahlige Verhältnisse. Die oberen Teiltöne treten zuerst zurück.
    if key == "j":
        parts = [(1, 1, 1), (2, .35, 1.7), (3, .21, 2), (4, .13, 2.4)]
        decay, attack, cutoff = 9, .009, 5300
    else:
        parts = [(1, 1, 1), (3, .59, 1.35), (5, .28, 1.7), (7, .14, 2)]
        decay, attack, cutoff = 4, .015, 4600
    x = well.teiltoene(seconds, music.hz(midi), parts, decay, attack, cutoff)
    return well.kosinus_aus(s.fade_edges(x, 5, 5), seconds*.45)


def render(key, score, target):
    x = []
    for midi, step, weight in score:
        y = note(key, midi, (step-15)/1000)
        x.extend(s.normalize(y, weight))
        x.extend([0.] * (s.n_of(step/1000)-len(y)))
    x.extend([0.] * s.n_of(.055))
    raw = [round(v) for v in s.normalize(x, 22000)]
    y = ps1_klang.process([raw], rate=music.PS1_RATE)[0]
    gain = 32768*s.lin(target)/(sum(v*v for v in y)/len(y))**.5
    print(key, target, "dBFS RMS", "Faktor", round(gain, 5))
    return struct.pack(f"<{len(y)}h", *(round(v*gain) for v in y))


def save(name, pcm):
    with wave.open(str(HERE/name), "wb") as w:
        w.setparams((1, 2, s.SR, 0, "NONE", "NONE"))
        w.writeframes(pcm)


if __name__ == "__main__":
    only = sys.argv[1:]
    for key, (level, point) in SCORES.items():
        if (only and key not in only) or (not only and key in DAMP):
            continue  # ohne Argument nur j, k, l; die Dateien von j/k/l bleiben unverändert
        la, lb = DAMP[key][3:] if key in DAMP else (-22, -24)
        a = render(key, level, la)
        b = render(key, point, lb)
        save(key+"1-levelaufstieg.wav", a)
        save(key+"2-skillpunkt-erhalten.wav", b)
        save(f"satz-{key}-folge.wav", bytes(2*s.SR).join((a, b, a+b)))
