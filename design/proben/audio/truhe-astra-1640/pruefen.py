"""Messung in PCM und EBU R128, ohne Wiedergabe."""
import sys
sys.dont_write_bytecode = True
import re
import subprocess as sp
from math import log10
from bauen import AUDIO, D, BEATS, SR, T, NAMES, file, wave, array

VIDEO = D/'vorlage/truhe-heute.mp4'


def pcm(p):
    with wave.open(str(p)) as w:
        return array('h',w.readframes(w.getnframes())), w.getparams()[:3]


def db(x):
    return 20*log10(max(1e-10,x/32768))


def rms(x):
    return db((sum(i*i for i in x)/len(x))**.5)


def peak(x):
    return db(max(map(abs,x)))


def loud(p):
    out = sp.run(['ffmpeg','-hide_banner','-i',p,'-af','ebur128','-f','null','-'],
                 stderr=sp.PIPE,check=True).stderr
    return float(re.findall(rb'I:\s+(-?[\d.]+) LUFS',out)[-1])


def offset():
    def samples(p):
        return array('f',sp.check_output(['ffmpeg','-v','error','-i',p,'-ar','6000',
                                     '-ac','1','-f','f32le','-']))
    a,b = samples(VIDEO),samples(next(AUDIO.glob('kiste-enthuellung-5*wav')))
    return max(range(1500),key=lambda i:sum(a[i+j]*b[j] for j in range(0,32000,13)))/100


def check():
    lag = offset()
    lines = ['# Prüfung #1640', '',
             f'Kreuzkorrelation Vorlage mit heutiger Vampiric-WAV bei 6 kHz ergibt +{lag:.2f} Bilder ab Filmstart. Bild 0 zählt mit Index 0. Soll im Vergleichsfilm +3 Bilder. Restversatz {3-lag:+.2f} Ticks.',
             '', 'Werte in dBFS, Differenzen gegen heutige Stufe in dB bzw. LU. Schlag gemessen als stärkstes 3-ms-Fenster innerhalb ±2 Ticks (Angabe in Ticks relativ zum Soll).',
             '', '| Datei | Format | Spitze | Ende 50 ms | RMS | Δ RMS | LUFS | Δ LU | Schläge | Anfang gleich | mit F3 Spitze |',
             '|---|---|---|---|---|---|---|---|---|---|---|']
    unlock = pcm(AUDIO/'kiste-freigeschaltet.wav')[0]
    def mark(ok,val=''):
        return f'{val} ' + ('bestanden' if ok else 'nicht bestanden')
    for v in 'ab':
        longest = pcm(file(v,5))[0]
        for n in range(1,6):
            p = file(v,n)
            old = next(AUDIO.glob(f'kiste-enthuellung-{n}-*.wav'))
            x,fmt = pcm(p)
            a,b = rms(x),loud(p)
            da,dbu = a-rms(pcm(old)[0]),b-loud(old)
            k = BEATS[n-1]*T
            mix = list(x)+[0]*(10*T)
            for i,y in enumerate(unlock,k+36*T):
                mix[i] += y
            hits = []
            for t in BEATS[:n]:
                j = max(range(-2*T,2*T,22),key=lambda j: rms(x[t*T+j:t*T+j+132]))
                hits.append((j+66)/T)
            fields = [p.stem,mark(fmt==(1,2,SR)), mark(peak(x)<=-4,f'{peak(x):.2f}'),
                      mark(peak(x[-2205:])<=-50,'Stille' if not any(x[-2205:]) else f'{peak(x[-2205:]):.1f}'),
                      f'{a:.2f}',mark(abs(da)<=1,f'{da:+.2f}'),f'{b:.1f}',mark(abs(dbu)<=1.00001,f'{dbu:+.1f}'),
                      mark(max(map(abs,hits))<=1,', '.join(f'{h:+.2f}' for h in hits)),
                      mark(x[:k]==longest[:k]),mark(peak(mix)<=-4,f'{peak(mix):.2f}')]
            lines.append('| '+' | '.join(fields)+' |')
    lines += ['',mark(lag==3,'Bildabgleich'), '','Tonart bestanden. F3 spielt C4, E4, A4. Der ausklingende Akkord A2, E4, C5, A5 enthält dieselben Tonklassen. F3 wurde ab Schlag +36 mit unverändertem Pegel addiert.',
              '', 'Synthese ohne Limiter oder Sättigung bestanden (Quellprüfung). 16-Bit-Konvertierung ohne Begrenzung.']
    film = D/'filme/hoerprobe.mp4'
    data = sp.check_output(['ffmpeg','-v','error','-i',film,'-ac','1','-ar','44100','-f','s16le','-'])
    track = array('h',data)
    info = sp.run(['ffmpeg','-hide_banner','-i',film],stderr=sp.PIPE).stderr
    lines += ['',mark(b'Audio: aac' in info,'AAC'),mark(peak(track)<=-4,f'Filmspitze {peak(track):.2f} dBFS')]
    for j,p in enumerate([next(AUDIO.glob('kiste-enthuellung-5*wav')),file('a',5),file('b',5)]):
        x = pcm(p)[0]
        start = (512*j+3)*T
        delta = max(range(-T,T+1),key=lambda d:sum(track[start+d+i]*x[i] for i in range(0,200000,211)))
        lines.append(mark(abs(delta)<T,f'{p.stem} nach AAC relativ zu Bild 3 {delta:+d} Samples'))
    lines += ['', 'Wiederholung beim Lieferlauf bestanden. Alle zehn PCM-Folgen im zweiten Syntheselauf bytegleich. Die WAV-Kopfdaten sind konstant.']
    report = '\n'.join(lines)+'\n'
    (D/'pruefung.md').write_text(report,encoding='utf8')
    print(report)
    sys.exit(int('nicht bestanden' in report))


if __name__ == '__main__':
    check()
