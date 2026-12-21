"""Hörprobe #1310. python -B bauen.py --runde 2 [Clipordner]"""
import argparse
import random
import subprocess
import sys
from math import exp, sin, tanh, tau
from pathlib import Path

OUT = Path(__file__).resolve().parent
ROOT = OUT.parents[3]
sys.dont_write_bytecode = True
sys.path.insert(0, str(ROOT / "tools/audio"))
import synth as s

T = s.SR // 60
NAMES = "common rare epic legendary vampiric".split()
BEATS = [74, 128, 182, 236, 290]
MELODY = [523.251, 659.255, 698.456, 830.609, 880.]


def iron(k, body, final):
    """Gespannte Eisenplatte. Nur beim Fund schwingt eine tiefe Saite mit."""
    f = MELODY[k]
    bass = [440., 440., 349.228, 329.628, 440.][k]
    length = (1.24+.17*k) if final else (.57+.094*k)
    decay = (.21+.031*k) if final else (.105+.024*k)
    x = s.zeros(s.n_of(length))
    for i in range(len(x)):
        t = i/s.SR
        phase = tau*f*t
        # Leicht gespreizte Moden, hohe Teiltöne verklingen zuerst.
        metal = (.28+.045*k)*sin(2.013*phase)*exp(-t/.19)
        metal += (.09+.066*k)*sin(3.087*phase)*exp(-t/(.10+.031*k))
        metal += (.03+.076*k)*sin(4.63*phase)*exp(-t/(.06+.013*k*k))
        if final:
            support = .56*(1-exp(-t/.045))*sin(tau*bass*t)*exp(-t/(decay*1.12))
        else:
            # Reibung zur kleinen Sekunde bleibt bis zum Abdämpfen stehen.
            support = .21*sin(phase*2**(1/12))*exp(-t/decay)
        x[i] = metal + support + sin(phase)*exp(-t/decay)
    s.add_into(x, s.normalize(body, .74))
    # Erst die Ränder formen, dann den Restgleichanteil abführen.
    x = s.fade_edges(x, 1.6, 340 if final else 180)
    x = [tanh((.53+.16*k)*v) for v in x]
    return s.finish(x, [-11, -10, -9, -8, -7.5][k], fade_in_ms=.05,
                    fade_out_ms=15)


def grain(n, hz, q, seed):
    noise = s.white(n, random.Random(seed))
    band = s.svf(noise, hz, q, "bp")
    return s.normalize(s.svf(band, max(1800, 1.45*hz)), 1)


def velvet(k, body, final):
    """Gedämpfte Platte mit langsamerem Bogen und frei ausklingender Saite."""
    f = MELODY[k]
    bass = [440., 440., 349.228, 329.628, 440.][k]
    n = s.n_of(1.34+.17*k if final else .62+.086*k)
    decay = .23+.03*k if final else .124+.022*k
    x = s.zeros(n)
    for i in range(n):
        t = i/s.SR
        phase = tau*f*t
        upper = .21*sin(2.006*phase)*exp(-t/.145) + .065*sin(3.04*phase)*exp(-t/.081)
        if final:
            support = (.42+.04*k)*(1-exp(-t/.045))*sin(tau*bass*t)*exp(-t/(1.1*decay))
        else:
            support = .145*sin(phase*2**(1/12))*exp(-t/decay)
        x[i] = upper + support + sin(phase)*exp(-t/decay)
    s.add_into(x, s.normalize(body, .49))
    x = s.fade_edges(s.svf(x, 2150), 23, 370 if final else 180)
    return s.finish(x, -13, fade_in_ms=.1)


def drive(k):
    # 5 Achtel à 180 ms je 54 Ticks. Vom ersten Schlag rückwärts
    # zählen, damit auch der Auftakt vor Common im Raster sitzt.
    step = 54*T//5
    n = BEATS[k]*T
    x = s.zeros(n)
    notes = [[110, 165, 220, 165, 130.81], [110, 220, 165, 196, 220],
             [130.81, 220, 261.63, 196, 246.94], [146.83, 220, 293.66, 261.63, 329.63],
             [164.81, 246.94, 329.63, 415.30, 329.63]]
    for j in range(-14, 10*k):
        offset = BEATS[0]*T+j*(step//2)
        stage = max(0, 1+j//10)
        slot = j%10
        weak = slot%2
        if weak and slot not in [9, 5, 3, 7, 1][:stage+1]:
            continue
        f = notes[stage][slot//2] if not weak else 440
        size = step//2 if weak else step
        wood = grain(size, 980 if weak else 640, 3, 100+j)
        pulse = []
        for i in range(size):
            t = i/s.SR
            phase = tau*f*t
            string = (sin(phase)+.29*sin(2.01*phase))*exp(-t/(.021 if weak else .042))
            drum = sin(tau*(83*t+.52*(1-exp(-t/.012)))) if slot in (0, 6) else 0
            pulse.append(string + .68*(wood[i]+drum)*exp(-t/.018))
        gain = -31 if weak else (-24 if slot in (0, 6) else -26)
        y = s.finish(s.fade_edges(pulse, 5, 42), gain, fade_in_ms=.2)
        if offset < 0:
            y, offset = y[-offset:], 0
        s.add_into(x, y, offset)
    return s.finish(s.fade_edges(x, 9, 150), -24, fade_in_ms=.1)


def stroke(k, soft=False):
    # Die Druckwelle sinkt nach dem Aufprall auf denselben Grundton.
    n = s.n_of([.44, .55, .70, .88, 1.24][k])
    crack = grain(n, 2450, 1.2, 410+k)
    stone = grain(n, [840, 620, 480, 345, 265][k], 5, 720+k)
    throat = grain(n, 735, 3, 900+k)
    decay = [.046, .066, .091, .124, .179][k]
    x = []
    for i in range(n):
        t = i/s.SR
        phase = tau*(68*t + (1.1+.19*k)*(1-exp(-t/.019)))
        pressure = sin(phase) + .42*sin(2.07*phase)*exp(-t/.074)
        grit = stone[i] + .38*throat[i]
        rasp = 1 + .16*k*sin(tau*32*t)
        body = (.26+.18*k)*pressure + 1.65*grit*rasp
        if soft:
            x.append((body+.25*crack[i])*exp(-t/decay))
        else:
            x.append(1.35*crack[i]*exp(-t/.012) +
                     tanh((.77+.34*k)*body)*exp(-t/decay))
    return s.finish(s.svf(x, 3900), [-11, -10, -9, -8, -7.5][k],
                    fade_in_ms=.65, fade_out_ms=105)


def fracture(shards):
    # Kurze Bruchfront, dahinter frei schwingende Platten bzw. Bretter.
    x = s.zeros(s.n_of(1.13 if shards else .54))
    rng = random.Random(1310)
    for j, ms in enumerate([0, 13, 47, 105, 187, 305, 492, 678] if shards else [0, 8, 24]):
        off = round(ms*44.1)
        n = len(x)-off
        f = rng.uniform(390, 870) if shards else [137, 224, 945][j]
        dust = grain(n, 4100 if shards else 1550, 1, 21+j)
        d = (.093 if j < 5 else .047) if shards else .061
        for i in range(n):
            t = i/s.SR
            plate = sin(tau*f*t) + .56*sin(tau*f*2.39*t) + .24*sin(tau*f*4.18*t)
            x[off+i] += min(1, t/.0007)*exp(-ms/310)*(
                2.8*dust[i]*exp(-t/.018) + plate*exp(-t/d))
    return s.finish(x, -10 if shards else -11.5, fade_out_ms=100)


def glint():
    x = s.zeros(132*T)
    for j, tick in enumerate([0, 9, 24, 49, 80, 93]):
        n = 38*T
        air = grain(n, [1780, 3020, 2210, 1390, 2530, 1880][j], 26, j)
        for i, a in enumerate(air):
            t = i/s.SR
            x[tick*T+i] += a*(1-exp(-t/.041))*exp(-t/.101)*(1-j*.11)
    return s.finish(x, -24, fade_in_ms=10, fade_out_ms=120)


def flashes(k):
    # Zeitkurve aus r2_kiste_zeit.flash_starts mit dem R5-Starttick.
    end = BEATS[k]-12
    t, ticks = 12, []
    while t < end-18:
        if all(not b-3 <= t <= b+1 for b in BEATS[:k]):
            ticks.append(t)
        t += round(4+6*((t-12)/(end-12))**2)
    ticks.append(end-14)
    assert len(ticks) == [8, 19, 27, 36, 45][k]
    x = s.zeros((ticks[-1]-12+9)*T)
    for j, tick in enumerate(ticks):
        n = 5*T
        air = grain(n, [980, 1610, 1210, 2080, 1470][j%5], 2, j+31)
        flick = [a*(i/270)*exp(-i/270) for i, a in enumerate(air)]
        gain = -21 - (j%3) - (5 if min(abs(tick-b) for b in BEATS)<11 else 0)
        s.add_into(x, s.finish(flick, gain), (tick-12)*T)
    return x


def save(name, x):
    assert max(map(abs, x)) < .45
    path = OUT / (name+".wav")
    s.write_wav(path, [x])
    return path


def unlocks():
    def note(track, start, hz, attack, decay, gain):
        for i in range(len(track)-start):
            t = i/s.SR
            phase = tau*hz*t
            env = sin(min(1, t/attack)*tau/4)**2 * exp(-t/decay)
            warm = (.21*sin(2*phase)+.065*sin(3*phase))*exp(-t/.084)
            track[start+i] += gain*env*(sin(phase)+warm)

    n = 84*T
    motif = s.zeros(n)
    for tick, hz, gain in [(0, 261.626, .72), (8, 329.628, .82), (18, 440, 1)]:
        note(motif, tick*T, hz, .021, .162 if tick else .103, gain)
    motif = s.finish(motif, -20, fade_in_ms=.1, fade_out_ms=290)

    air = grain(n, 830, .75, 601)
    opening = [v*(1-exp(-i/(.12*s.SR)))**2*exp(-i/(.164*s.SR)) for i,v in enumerate(air)]
    opening = s.normalize(s.svf(opening, 1400), .32)
    note(opening, 16*T, 880, .058, .174, 1)
    opening = s.finish(opening, -20, fade_in_ms=10, fade_out_ms=280)

    dust = s.zeros(n)
    for j, tick in enumerate((2, 6, 13, 23, 36, 47)):
        puff = grain(8*T, 130+14*j, .82, 610+j)
        puff = [a*exp(-i/960) for i,a in enumerate(puff)]
        s.add_into(dust, s.fade_edges(puff, 10, 52), tick*T, 1-j*.12)
    dust = s.finish(s.svf(s.svf(dust, 320), 320), -35)
    return {"f1": motif, "f2": opening, "f3": s.add_into(motif.copy(), dust)}


def fanfare():
    import runde4

    # Gleiche Einsätze wie B, aber keine Oktavdopplung und nur ein Ausklang.
    call = s.zeros(132*T)
    for j, (tick, f) in enumerate(zip((0, 7.2, 14.4, 25.2), (329.628, 440, 523.251, 880))):
        length = (.163, .163, .223, .61)[j]
        runde4.voice(call, round(tick*T), f, length, .115 if j == 3 else .132,
                     1, .026, .23)
    return s.finish(s.svf(call, 2450), -16, fade_in_ms=.2)


def fifth():
    import runde4
    import pegel
    import struct
    call = fanfare()
    shimmer = grain(len(call), 2050, 1.35, 13105)
    for i in range(len(call)):
        t = i/s.SR
        shimmer[i] *= (1-exp(-t/.22))*exp(-t/.59)
    variants = {"b1": s.normalize(glint(), s.lin(-29)), "b2": s.zeros(len(call)),
                "b3": s.finish(shimmer, -30, fade_in_ms=80, fade_out_ms=440)}
    for key, layer in variants.items():
        s.add_into(layer, call)
        save("r5-fund-"+key, layer)

    # Runde 4 ohne Fund und Funkeln neu mischen, ohne die alten Dateien zu schreiben.
    hits = [velvet(j, stroke(j, True), False) for j in range(4)]
    for k, ticks in [(0, 242), (4, 518)]:
        mix = s.zeros(ticks*T)
        s.add_into(mix, s.finish(s.fade_edges(s.svf(fracture(False), 1600), 14, 80), -16))
        s.add_into(mix, runde4.run(BEATS, T, k))
        s.add_into(mix, s.finish(s.svf(flashes(k), 1350), -29), 12*T)
        for beat, hit in zip(BEATS, hits[:k]+[velvet(k, stroke(k, True), True)]):
            s.add_into(mix, hit, beat*T)
        if k == 4:
            s.add_into(mix, s.normalize(s.svf(fracture(True), 2300), s.lin(-19)), 366*T)
        stem = f"front_stufe{k+1}_{NAMES[k]}"
        picture = OUT/"clips"/f"r4_{stem}_a.mp4"
        for key in (variants if k else ["b1"]):
            version = s.add_into(mix.copy(), variants[key], (BEATS[k]+26)*T)
            assert max(map(abs, version)) < s.lin(-12)
            if k:
                save("r5-ablauf-5-fund-vampiric-"+key, version)
            pcm = struct.pack(f"<{len(version)}h", *(round(v*32767) for v in version))
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", picture,
                            "-f", "s16le", "-ar", str(s.SR), "-ac", "1", "-i", "pipe:0",
                            "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-c:a", "aac",
                            "-b:a", "192k", OUT/"clips"/f"r5_{stem}_{key}.mp4"], input=pcm, check=True)
    pegel.fifth()


def sixth():
    import pegel
    from array import array
    import wave

    # Nur die ausklingenden Stimmen reichen über die Freischaltung hinaus.
    # Den gesamten vorigen Abschnitt direkt aus der gewählten B2-Probe nehmen.
    reference = OUT/"r5-ablauf-5-fund-vampiric-b2.wav"
    picture = OUT/"clips/r5_front_stufe5_vampiric_b2.mp4"
    cut = 366*T
    with wave.open(str(reference)) as w:
        assert w.getparams()[:4] == (1, 2, s.SR, 518*T)
        prefix = array("h", w.readframes(cut))
    mix = s.zeros(518*T)
    mix[:cut] = [v/32767 for v in prefix]
    s.add_into(mix, velvet(4, stroke(4, True), True)[cut-BEATS[4]*T:], cut)
    s.add_into(mix, fanfare()[50*T:], cut)
    for key, sound in unlocks().items():
        save("r6-frei-"+key, sound)
        wav = save("r6-ablauf-5-fund-vampiric-"+key, s.add_into(mix.copy(), sound, cut))
        target = OUT/"clips"/f"r6_front_stufe5_vampiric_{key}.mp4"
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", picture, "-i", wav,
                        "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-c:a", "alac",
                        target], check=True)
    pegel.sixth()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--runde", choices=range(1, 7), type=int, default=1)
    parser.add_argument("source", nargs="?", type=Path, default=(
        ROOT.parent / "anim-1309/design/proben/animation/kiste-oeffnen-1309/clips"))
    args = parser.parse_args()
    if args.runde in (5, 6):
        return sixth() if args.runde == 6 else fifth()
    source = args.source
    r3 = args.runde >= 3
    r4 = args.runde == 4
    if r4:
        import runde4
        endings = runde4.endings()
        for key, sound in endings.items():
            save("r4-fund-"+key, sound)
    prefix = f"r{args.runde}-" if args.runde > 1 else ""
    tone = velvet if r3 else iron
    (OUT/"clips").mkdir(exist_ok=True)
    lid, light, glass = fracture(False), glint(), fracture(True)
    if prefix:
        light = s.normalize(light, s.lin(-29))
        glass = s.normalize(s.svf(glass, 2300), s.lin(-19))
    if r3:
        lid = s.finish(s.fade_edges(s.svf(lid, 1600), 14, 80), -16)
    for name, x in zip(["deckel", "funkeln", "scherben"], [lid, light, glass]):
        save(prefix+"begleit-"+name, x)
    hits = []
    for k, name in enumerate(NAMES):
        body = stroke(k, r3)
        last = tone(k, body, True) if prefix else body
        save(prefix+f"schlag-{k+1}-{name}", last)
        seq = flashes(k)
        if r3:
            seq = s.finish(s.svf(seq, 1350), -29)
        if k == 4:
            save(prefix+"begleit-blitzfolge", seq)
        mix = s.zeros([242, 296, 350, 404, 518][k]*T)
        s.add_into(mix, lid)
        if r3:
            rhythm = runde4.run(BEATS, T, k) if r4 else drive(k)
            save(prefix+f"unterbau-{k+1}-{name}", rhythm)
            s.add_into(mix, rhythm)
        s.add_into(mix, seq, 12*T)
        phrase = s.zeros((BEATS[k]-BEATS[0])*T+len(last))
        for beat, hit in zip(BEATS, hits+[last]):
            s.add_into(phrase, hit, (beat-BEATS[0])*T)
        s.add_into(mix, phrase, BEATS[0]*T)
        if prefix and k == 4:
            save(prefix+"tonfolge", phrase)
        elif k < 4:
            hits.append(tone(k, body, False) if prefix else body)
        s.add_into(mix, light, (BEATS[k]+26)*T)
        if k == 4:
            s.add_into(mix, glass, 366*T)
        base = prefix+f"ablauf-{k+1}-fund-{name}"
        for key in ("abc" if r4 and k == 4 else "a"):
            version = mix.copy()
            if r4:
                s.add_into(version, endings[key], (BEATS[k]+26)*T)
            wav = save(base, version) if key == "a" else None
            if r4 and k == 4:
                wav = save(base+"-"+key, version)
            if k%2:
                continue
            video = f"r5_front_stufe{k+1}_{name}" + ("_schwarz" if k==4 else "") + ".mp4"
            picture = OUT/"clips"/("r2_"+video) if r3 else source/video
            target = f"r4_front_stufe{k+1}_{name}_{key}.mp4" if r4 else prefix.replace("-", "_")+video
            subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", picture, "-i", wav,
                            "-map", "0:v", "-map", "1:a", "-c:v", "copy", "-c:a", "aac",
                            "-b:a", "192k", OUT/"clips"/target], check=True)
    script = "pegel.py" if r3 else "messen.py"
    subprocess.run([sys.executable, "-B", OUT/script, str(args.runde)], check=True)


if __name__ == "__main__":
    main()
