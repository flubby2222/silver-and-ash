"""Unabhängige Prüfung der fertigen Mono-WAVs. Kein Import des Bauplans."""
import cmath
import math
import statistics
import subprocess
import sys
import wave
from functools import cache
from pathlib import Path
import struct

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT / "tools/audio"))
import messen_ordner as meter
from musik_erzeugen import SCALE

ASSETS = ROOT / 'assets/audio'
SR = 44100
NAMES = "C Cis D Dis E F Fis G Gis A Ais H".split()


@cache
def factors(n):
    return [cmath.exp(-2j*math.pi*k/n) for k in range(n//2)]


def fft(x):
    if len(x) == 1:
        return x
    a = fft(x[::2])
    b = [v*w for v, w in zip(fft(x[1::2]), factors(len(x)))]
    return [u+v for u, v in zip(a, b)] + [u-v for u, v in zip(a, b)]


def power(x, n):
    win = [v*(1-math.cos(2*math.pi*i/len(x))) for i, v in enumerate(x)]
    return [abs(z)**2 for z in fft(win + [0.]*(n-len(win)))[:n//2]]


def pitch(x):
    # Stärkster Spektralpeak mit parabolischer Interpolation auf logarithmischer Skala.
    p = power(x, 8192)
    k = max(range(2, len(p)-1), key=p.__getitem__)
    a, b, c = [math.log(v+1e-20) for v in p[k-1:k+2]]
    hz = (k + .5*(a-c)/(a-2*b+c or 1))*SR/8192
    return 69 + 12*math.log2(hz/440)


def events(x):
    # 5-ms-Raster, kurze Einbrüche innerhalb einer Schwingung überbrücken.
    spans = []
    for i in range(0, len(x), 220):
        if meter.dbfs(meter.rms(x[i:i+220])) > -40:
            if not spans or i-spans[-1][1] >= 440:
                spans.append([i, i+220])
            else:
                spans[-1][1] = i+220
    result = []
    for start, end in spans:
        if end-start < .035*SR:
            raise ValueError(f"Unklarer Impuls bei {start/SR}")
        windows = [pitch(x[j:j+2205]) for j in range(start, end-2204, 882)]
        result.append((start/SR, windows or [pitch(x[start:end])]))
    return result


def read(path):
    with wave.open(str(path)) as w:
        return w.getparams()[:3], w.readframes(w.getnframes())


def music_clip(name):
    data = subprocess.check_output(["ffmpeg", "-v", "error", "-ss", "42", "-i",
                                    str(ASSETS/name), "-t", "6", "-ac", "1", "-ar",
                                    str(SR), "-f", "s16le", "-"])
    return [v/32768 for v in struct.unpack(f"<{len(data)//2}h", data)]


def bands(x):
    low = meter.biquad(x, SR, 300, False)
    mid = meter.biquad(meter.biquad(x, SR, 300, True), SR, 3000, False)
    high = meter.biquad(x, SR, 3000, True)
    return [meter.dbfs(meter.rms(y)) for y in (low, mid, high)]


def main():
    refs = [meter.messe(ASSETS/(name+".wav")) for name in
            ("p1-schuss-1", "p1-treffer-1", "p1-schwung-1", "p1-dash",
             "armbrust-schuss", "p1-gorm-treffer-kopf", "peitsche-schlag")]
    lo, hi = min(r["rms"] for r in refs), max(r["rms"] for r in refs)
    music = {name: music_clip(name) for name in ("musik-katakomben.ogg", "musik-boss-r43.ogg")}
    lines = ["# Rückmessung · XP und Skillpunkt", "", "## Kampfgeräusche aus assets/audio", "",
             meter.KOPF.rstrip(), *(meter.zeile(r).rstrip() for r in refs), "",
             "## Verfahren", "",
             "Pegelbereich aus den ungerundeten RMS-Extremen oben. Anschläge ab −40 dBFS "
             "in 220-Sample-Blöcken nach zwei leisen Blöcken oder am Anfang. "
             "FFT mit 8192 Punkten und interpoliertem Maximum in 50-ms-Hann-Fenstern "
             "alle 20 ms. Pro Einsatz müssen alle Fenster höchstens 40 Cent vom gleichen "
             "Ton aus E Fis G A H C D abweichen. Die Frequenzangabe ist der Median.", "",
             "Musik ab 42 s in Mono bei Originalpegel. Jeweils gleich lange Abschnitte "
             "und Addition ohne Kompressor. Die drei Werte je Spur sind RMS in dBFS "
             "unter 300 Hz, von 300 bis 3000 Hz und darüber (Butterworth aus messen_ordner). "
             "Ein Band mit Effekt ≥ 6 dB über Musik und Mischung ≥ 3 dB über Musik genügt. "
             "Die Mischung muss unter Vollaussteuerung bleiben. Die Folgen enthalten die "
             "Einzeldateien zweimal, einschließlich der beiden Pausen.", ""]
    keys = sys.argv[1:] or ["j", "k", "l"]
    extra = bool(sys.argv[1:])  # Gedämpfte Fassungen: an die vorhandenen Berichte anhängen
    if extra:
        lines = ["", "## Gedämpfte Fassungen von J: " + ", ".join(keys), "",
                 "Gleiche Kriterien wie oben, Musik wie oben."]
    failures = []
    rows = []
    for key in keys:
        clips = []
        groups = []
        for index, name in enumerate((key+"1-levelaufstieg.wav", key+"2-skillpunkt-erhalten.wav",
                                      f"satz-{key}-folge.wav")):
            path = HERE/name
            fmt, pcm = read(path)
            x, sr = meter.lesen(path)
            r = meter.messe(path)
            rows.append(meter.zeile(r))
            lines.extend([f"## {name}", "", "| Kriterium | Messung | Ergebnis |", "|---|---|---|"])

            def check(label, value, ok):
                status = "bestanden" if ok else "nicht bestanden"
                lines.append(f"| {label} | {value} | {status} |")
                if not ok:
                    failures.append(name+" "+label+" "+str(value))

            check("Mono, 16 Bit, 44100 Hz", fmt, fmt == (1, 2, SR))
            ev = events(x)
            notes = [round(statistics.median(w)) for _, w in ev]
            detail = ", ".join(f"{NAMES[m%12]}{m//12-1} {440*2**((statistics.median(w)-69)/12):.1f}"
                               for (_, w), m in zip(ev, notes))
            error = max((abs(v-m)*100 for (_, w), m in zip(ev, notes) for v in w), default=999)
            check("Tonvorrat e-Moll · Hz", f"{detail} · max. {error:.1f} Cent",
                  error <= 40 and all(m%12 in SCALE for m in notes))
            if index < 2:
                clips.append(pcm)
                groups.append(notes)
                a, b = [(.8, 1.5), (.3, .7)][index]
                check(f"Dauer {a}–{b} s", f"{r['laenge']:.4f} s", a <= r["laenge"] <= b)
                check("Klarer Beginn und mehrere Töne", f"{len(ev)} Einsätze, erster bei "
                      + (f"{ev[0][0]*1000:.0f} ms" if ev else "–"),
                      len(ev) >= (4 if not index else 2) and ev[0][0] <= .025)
            else:
                first, second = clips
                expected = bytes(2*SR).join((first, second, first+second))
                check("Dauer und PCM inklusive 2 × 1 s Pause", f"{len(pcm)//2} / {len(expected)//2} Samples",
                      pcm == expected)
                check("Tonfolge zweimal identisch", f"{len(notes)} Töne", notes == sum(groups, [])*2)
                boundary = (len(pcm)-len(second))//2
                pre = x[boundary-round(.05*SR):boundary]
                left = meter.dbfs(meter.rms(x[boundary-round(.25*SR):boundary-round(.05*SR)]))
                right = meter.dbfs(meter.rms(x[boundary:boundary+round(.05*SR)]))
                pair_start = boundary-len(first)//2
                starts = [round(t*SR) for t, _ in ev]
                offsets = [min((abs(t-s) for t in starts), default=SR)*1000/SR
                           for s in (pair_start, boundary)]
                check("Direktfolge · beide Einsätze ≤ 25 ms vom Soll, 50 ms Stille vor Punkt, "
                      "beidseits über −35 dBFS", f"{offsets[0]:.1f} / {offsets[1]:.1f} ms, "
                      f"{left:.1f} / {meter.dbfs(meter.rms(pre)):.1f} / {right:.1f} dBFS",
                      max(offsets) <= 25 and not any(pre) and min(left, right) > -35)
            check(f"RMS {lo:.1f} bis {hi:.1f} dBFS", f"{r['rms']:.2f}", lo <= r["rms"] <= hi)
            check("Spitze ≤ −6 dBFS", f"{r['spitze']:.2f}", r["spitze"] <= -6)
            full = sum(abs(v) >= 32767/32768 for v in x)
            check("Kein Clipping", f"{full} Vollaussteuerungen", full == 0)
            end = max(map(abs, x[-2205:]))
            check("Stille letzte 50 ms", f"Spitze {meter.dbfs(end):.1f} dBFS", end == 0)
            jump = max(abs(a-b) for a, b in zip(x, x[1:]))
            check("Knacktest · Randwerte null, Samplesprung < 0,10 FS",
                  f"{x[0]}, {x[-1]}, Δ {jump:.5f}", x[0] == x[-1] == 0 and jump < .10)
            fx = bands(x)
            for track, clip in music.items():
                bed = clip[:len(x)]
                mix = [a+b for a, b in zip(x, bed, strict=True)]
                bg, both = bands(bed), bands(mix)
                peak = meter.dbfs(max(map(abs, mix)))
                ok = any(f-m >= 6 and z-m >= 3 for f, m, z in zip(fx, bg, both))
                values = " · ".join(label+" "+"/".join(f"{v:.1f}" for v in row)
                                    for label, row in (("Effekt", fx), ("Musik", bg), ("Mix", both)))
                check(track, f"{values} · Mixspitze {peak:.1f} dBFS", ok and peak < 0)
            lines.append("")
    if not extra:
      lines += ["## Grenzen", "", "Das Verfahren misst dominante Töne und Pegel. Der Sprungtest "
              "erkennt grobe Diskontinuitäten, kann Knacken nicht sicher ausschließen. Die "
              "zwei Musikausschnitte bilden weder alle Spielphasen noch gleichzeitige Treffer, "
              "die tatsächliche Spielmischung oder Lautsprecher ab. Ob der Reset als Belohnung "
              "wirkt und der zweite Einsatz als eigener Punktgewinn verstanden wird, kann nur "
              "eine Hörprobe klären. Nichts wurde abgespielt."]
    mode = "a" if extra else "w"
    with open(HERE/"messwerte.md", mode, encoding="utf-8") as f:
        f.write(("" if extra else meter.KOPF)+"".join(rows))
    with open(HERE/"pruefung.md", mode, encoding="utf-8") as f:
        f.write("\n".join(lines)+"\n")
    if failures:
        raise SystemExit("\n".join(failures))
    print("Alle Tests bestanden.")


if __name__ == "__main__":
    main()
