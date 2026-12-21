"""Durchlaufende Sechzehntel und drei Abschlüsse für die vierte Hörprobe."""
from math import exp, sin, tau

import synth as s


def voice(x, start, f, length, decay, gain, attack=.008, edge=.18, drop=0):
    """Gezupfte Saite mit leicht gespreizten Teiltönen und optionalem Fellanteil."""
    for i in range(min(s.n_of(length), len(x)-start)):
        t = i/s.SR
        phase = tau*(f*t + drop*(1-exp(-t/.019)))
        env = sin(1.570796*min(1, t/attack, (length-t)/(.26*length)))**2
        upper = sin(2.004*phase)+.42*sin(3.018*phase)
        x[start+i] += gain*env*exp(-t/decay)*(sin(phase)+edge*upper*exp(-2*t/decay))


def run(beats, tick, fund):
    # Die absoluten Grenzen vermeiden Rundungsdrift bei wechselndem Metrum.
    x = s.zeros(beats[fund]*tick)
    sizes = [15, 12, 13, 14, 15]
    roots = [110, 110, 130.813, 146.832, 164.814]
    scale = [220, 246.942, 261.626, 293.665, 329.628, 349.228, 415.305, 440]
    for k in range(fund+1):
        start = beats[k-1]*tick if k else 0
        count = sizes[k]
        step = (beats[k]*tick-start)/count
        for j in range(count):
            at = start+round(step*j)
            # Der Bass wandert zwischen Grundton, Oktave und Nachbartönen.
            f = [roots[k], 220, 164.814, 220, 130.813, 164.814][j%6]
            voice(x, at, f, .119, .034, .83 if j%3 == 0 else .52, edge=.36)
            if k >= 1 and j%4 in (1, 3):
                voice(x, at, 82, .17, .044, .72 if j%4 == 3 else .46, drop=1.1)
            if k >= 2 and j%3 != 1:
                degree = min(7, [0, 2, 1, 3, 2, 4][j%6]+k-2+j//6)
                voice(x, at, scale[degree], .175, .058, .48, .013)
            if k >= 3 and j%4 == 2:
                voice(x, at+round(step/2), 659.255 if j%8 == 2 else 523.251,
                      .182, .049, .32, .012, .33)
            if k == 4 and j >= count-6:
                voice(x, at+round(step/2), [196, 220, 261.626][j%3],
                      .067, .021, .37+.05*(j-9), .005, .25, .48)
    # Zweite weiche Blende hält die letzten 50 ms auch beim Wirbel unter −50 dBFS.
    return s.finish(s.fade_edges(s.svf(x, 1650), 5, 155), -21,
                    fade_in_ms=.1, fade_out_ms=220)


def endings():
    chord = s.zeros(s.n_of(2.28))
    for f, gain, attack in [(220,.45,.045), (440,.74,.032), (523.251,.55,.061),
                            (659.255,.6,.075), (880,.31,.095)]:
        voice(chord, 0, f, 2.26, .48, gain, attack, .135)
    call = s.zeros(s.n_of(1.32))
    for j, f in enumerate([329.628, 440, 523.251, 880]):
        at = s.n_of([0, .12, .24, .42][j])
        voice(call, at, f, .88 if j == 3 else .31, .178 if j == 3 else .085,
              1, .022, .31)
        voice(call, at, f/2, .54, .12, .47, .029)
    deep = s.zeros(s.n_of(1.82))
    voice(deep, 0, 110, 1.32, .251, 1, .026, .32, 1.65)
    voice(deep, 0, 55, 1.38, .28, .54, .034)
    for f in [880, 883.1, 1318.51]:
        voice(deep, 0, f, 1.8, .37, .168, .122, .06)
    return {key: s.finish(s.svf(x, 2450), -16, fade_in_ms=.2, fade_out_ms=246)
            for key, x in zip("abc", (chord, call, deep))}
