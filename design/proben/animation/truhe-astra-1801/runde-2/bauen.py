"""A1 bis A3, aus dem Spielklang und synthetischen Atemgeräuschen."""
from array import array
from math import sin, cos, exp, tau, sqrt, log10, tanh
from pathlib import Path
from random import Random
import wave

D = Path(__file__).resolve().parent
ROOT = D.parents[4]
AUDIO = ROOT/'assets/audio'
T, SR = 735, 44100
NAMES = dict(enumerate(('Common','Rare','Epic','Legendary','Vampiric'),1))
NOTES = (220,261.625565,293.664768,329.627557,440)


def track(k,n):
    return (D.parent if k=='a' else D)/f'{k}-{NAMES[n].lower()}.wav'


def read(path):
    with wave.open(str(path)) as w:
        assert w.getparams()[:3] == (1,2,SR)
        return array('h',w.readframes(w.getnframes()))


def render(k,n):
    source = read(AUDIO/f'kiste-enthuellung-{n}-{NAMES[n].lower()}.wav')
    out = [x/32768 for x in source]
    rng = Random(1801)
    for j,hz in enumerate(NOTES[:n]):
        last = j == n-1
        beat = (50+54*j)*T
        strength = 1 if last else (j+1)/5
        span = {'a1':28 if last else 15+3*j,
                'a2':31 if last else 10+3*j,
                'a3':29 if last else 14+3*j}[k]
        rest = 4 if last and k=='a2' else 0
        length = (span-rest)*T
        wind = low = 0
        for i in range(span*T):
            ix = beat-span*T+i
            if i>=length:
                out[ix] = 0
                continue
            t = i/SR
            u = i/length
            wind += .18*(rng.uniform(-1,1)-wind)
            low += .027*(wind-low)
            air = wind-low
            gain = .48+.52*strength
            fade = min(1,(length-i)/260)
            if k=='a1':
                # Rücklauf des vorigen Grundtons, im letzten Drittel schneller.
                root = NOTES[max(0,j-1)]
                p = tau*root*t*(.5+.5*u*u/3)
                env = u**1.45
                tone = .18*sin(p)+.077*sin(2*p)+.038*sin(3*p)+.29*air
                cover = .86*u
            elif k=='a2':
                # Ein ruhiger Bogen mit weichem Abbruch vor der Dunkelphase.
                p = tau*hz*t*(.42+.04*u)
                env = sin(tau*u/4)**2 * min(1,(1-u)*7)
                tone = .163*sin(p)+.061*sin(2*p)+.43*air
                cover = min(1,u*2) * (1 if last else .78)
            else:
                # Gegenläufige Klangfarben in der Drehung, ohne zweiten Anschlag.
                p = tau*hz*t*(.63-.065*u)
                sweep = .5-.5*cos(tau*u*(1.1+strength*1.1))
                env = sin(tau*u/4)**1.4
                tone = (.21-.11*sweep)*sin(p)+.106*sweep*sin(2*p)+.035*sin(3*p)+.22*sweep*air
                cover = .85*sin(tau*u/4)
            out[ix] = out[ix]*(1-cover)+gain*env*tone*fade
        # Körper unter dem vorhandenen Anschlag, exakt ab dem Bild des Schlags.
        for i in range(12*T):
            t = i/SR
            if i < 44:
                out[beat+i] *= 1-cover*(1-i/44)**2
            env = min(1,i/120)*exp(-23*t)*min(1,(12*T-i)/440)
            out[beat+i] += (.064+.061*strength)*env*sin(tau*hz*.5*t)
    power = sum(x*x for x in source)
    gain = sqrt(power/sum(x*x for x in out))
    def limit(x):
        return x if abs(x)<=26500 else (1 if x>0 else -1)*(26500+5600*tanh((abs(x)-26500)/5600))
    pcm = array('h',(round(limit(gain*x)) for x in out))
    db = 10*log10(sum(x*x for x in pcm)/power)
    assert abs(db)<1
    print(k,n,round(db,4),'dB RMS',max(map(abs,pcm)))
    with wave.open(str(track(k,n)),'wb') as w:
        w.setparams((1,2,SR,0,'NONE',''))
        w.writeframes(pcm)


if __name__=='__main__':
    for k in ('a1','a2','a3'):
        for n in NAMES:
            render(k,n)
