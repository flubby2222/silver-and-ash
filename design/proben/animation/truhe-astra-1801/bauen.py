"""Drei Bearbeitungen der Spielspur a1. Python 3, nur Standardbibliothek."""
from array import array
from math import sin, exp, tau, sqrt, log10, tanh
from pathlib import Path
from random import Random
import wave

D = Path(__file__).resolve().parent
ROOT = D.parents[3]
AUDIO = ROOT / 'assets/audio'
T, SR = 735, 44100
NAMES = {1:'Common', 3:'Epic', 5:'Vampiric'}


def source(n):
    return AUDIO / f'kiste-enthuellung-{n}-{NAMES[n].lower()}.wav'


def track(k, n):
    return source(n) if k == 'h' else D / f'{k}-{NAMES[n].lower()}.wav'


def read(path):
    with wave.open(str(path)) as w:
        assert w.getparams()[:3] == (1, 2, SR)
        return array('h', w.readframes(w.getnframes()))


def render(k, n):
    original = read(source(n))
    out = [x / 32768 for x in original]
    rng = Random(1801)
    for j, hz in enumerate([220, 261.6256, 293.6648, 329.6276, 440][:n]):
        beat = (50 + j * 54) * T
        if k == 'a':
            # Umgekehrter Balgzug, mit Luft am oberen Rand.
            wind = 0
            for i in range(24*T):
                u = i / (24*T)
                wind += .085 * (rng.uniform(-1, 1) - wind)
                p = tau * hz * .4 * (.72*u + .14*u*u)
                env = u**1.65 * min(1, (1-u)*30)
                a = beat - 24*T + i
                out[a] = out[a]*(1-.72*env) + env*(.13*sin(p)+.068*sin(2*p)+.19*wind)
        if k == 'b':
            # Kurzer Holzanschlag und gedämpfte, absinkende Oktave.
            dust = 0
            for i in range(36*T):
                t = i / SR
                dust += .32 * (rng.uniform(-1, 1) - dust)
                p = tau * hz/2 * (t + .019*(1-exp(-95*t)))
                env = min(1, i/50) * exp(-16*t)
                knock = .37*sin(p)+.12*sin(2*p)+.32*dust*exp(-70*t)
                out[beat+i] = out[beat+i]*(1-.64*sin(tau*i/(72*T))**2) + knock*env
        if k == 'c' and j == n-1:
            # Ein Bogen mit der Flugbahn, vor dem Schalenbruch zurücknehmen.
            for i in range(35*T):
                u = i / (35*T)
                p = tau * hz/2 * (i/SR - .045*(1-exp(-9*u)))
                bloom = sin(tau*u/2)**2
                env = .22*min(1,i/170)*exp(-6*u)+.143*bloom
                lift = min(1, 1.65*u)
                reed = (1-lift)*sin(p)+.64*sin(2*p)+lift*(.74*sin(4*p)+.21*sin(6*p))
                out[beat+i] = out[beat+i]*(1-.82*bloom)+env*reed
    power = sum(x*x for x in original)
    gain = sqrt(power/sum(x*x for x in out))
    def soft(x):
        return x if abs(x)<26000 else (1 if x>0 else -1)*(26000+6000*tanh((abs(x)-26000)/6000))
    pcm = array('h', (round(soft(x*gain)) for x in out))
    db = 10*log10(sum(x*x for x in pcm)/power)
    assert abs(db) <= 1
    print(k, n, round(db, 3), 'dB RMS', max(map(abs, pcm)))
    with wave.open(str(track(k,n)), 'wb') as w:
        w.setparams((1,2,SR,0,'NONE',''))
        w.writeframes(pcm)


if __name__ == '__main__':
    for k in 'abc':
        for n in NAMES:
            render(k,n)
