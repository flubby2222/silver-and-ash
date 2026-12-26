"""Originale Truhengesten für #1640. Python 3.12, mono."""
from array import array
from math import exp, sin, tau, sqrt
from pathlib import Path
from random import Random
import wave

D = Path(__file__).resolve().parent
ROOT = D.parents[3]
AUDIO = ROOT / 'assets/audio'
SR, T = 44100, 735
NAMES = ['Common','Rare','Epic','Legendary','Vampiric']
BEATS = [50,104,158,212,266]


def file(v,n):
    return D / f'enthuellung-{v}-{n}.wav'


def synth(v,n):
    dark = v == 'b'
    rng = Random(1640)
    end = BEATS[n-1]
    buf = [0.] * ((end+110)*T)

    def tone(tick,hz,level,decay,attack=.004,kind='reed',bend=0):
        pos = round(tick*T)
        # Exponentiell abklingende Zusatzfrequenz, Phase stetig integriert.
        z = 0.
        for i in range(min(len(buf)-pos, round(10*decay*SR))):
            t = i/SR
            ph = tau*hz*(t + bend*.031*(1-exp(-t/.031)))
            env = sin(min(1,t/attack)*tau/4)**2 * exp(-t/decay)
            if kind == 'dust':
                z = .72*z + rng.uniform(-1,1)
                x = z
            elif kind == 'bell':
                x = sin(ph)+(.39*sin(2.71*ph)+.23*sin(4.14*ph))*exp(-17*t)
            elif kind == 'reed':
                x = sin(ph)+.38*sin(2*ph)+.21*sin(3*ph)+.12*sin(5*ph)
            else:
                x = sin(ph)
            buf[pos+i] += level*env*x

    def note(t,midi,gain,length,attack=.005):
        tone(t,440*2**((midi-69)/12),gain*(1.31 if dark and midi>=69 else 1.10 if midi>=72 else 1),length,attack,'bell' if dark else 'reed')

    for j,beat in enumerate(BEATS[:n]):
        root = [57,60,62,64,69][j]
        # Vor dem ersten Schlag fehlt ein kurzer Auftakt von vier Ticks.
        for k,step in enumerate([0,7,3,12,7,15,12,19]):
            t = (beat-54 if j else 0)+k*(54 if j else 50)/8
            if k%2 == 0 and (k or not j):
                tone(t,55 if dark else 85,.74,.069,.003,'skin',1.8)
                note(t,root-12+(7 if k==6 else 0),.74,.092)
            tone(t,0,.24 if k in (2,6) else .087,.031,.002,'dust')
            note(t,root+step+(0 if dark else 12),(.39+.04*j)*(.72+k*.06),.062)
            if j>=2 and k%2:
                note(t+3,root+12+(k%3)*5,.23,.031)
            if j>=3 and k in (1,4,7):
                note(t,root+7,.34,.11)
        # Licht zieht hoch, dann ein trockener Körper mit kurzem Glanz.
        tone(beat-15,460 if dark else 820,.54,.32,.24,'plain',-.86)
        tone(beat,82 if dark else 122,1.52,.113,.002,'skin',1.42)
        tone(beat,1880 if dark else 2420,2.4,.007,.001,'plain',.32)
        tone(beat,0,.62,.042,.002,'dust')
        note(beat,root+12,1.05,.14)
        note(beat,root+19,.71,.105)

    # Nur die Auflösung hängt von der erreichten Stufe ab.
    for i,interval in enumerate([0,7,15,10,19,24]):
        note(end+5+i*4.5,57+interval,.72,.105,.009)
    for i,key in enumerate([45,64,72,81]):
        note(end+30+i*1.25,key,.62 if i<2 else .41,.21,.019)
    for i in range(24*T):
        buf[-1-i] *= sin(i/(24*T)*tau/4)**2
    return array('h',(round(x*32768*(.049 if dark else .047)*10**((6.33 - min(3,i/(64*T))*1.02 - (.87 if dark else 0))/20)) for i,x in enumerate(buf)))


if __name__ == '__main__':
    for v in 'ab':
        for n in range(1,6):
            with wave.open(str(file(v,n)),'wb') as w:
                w.setparams((1,2,SR,0,'NONE',''))
                w.writeframes(synth(v,n))
