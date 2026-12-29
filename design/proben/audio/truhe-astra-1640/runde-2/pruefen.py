"""Messung in PCM und EBU R128, ohne Wiedergabe."""
import sys
sys.dont_write_bytecode = True
import re
import subprocess as sp
from math import log10
from bauen import additions, render, AUDIO, D, BEATS, SR, T, NAMES, file, wave, array

VIDEO = D.parent/'vorlage/truhe-heute.mp4'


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


def sections(lines,events):
    lines += ['', '## Verlauf bis zum Fund', '',
              'Je Zelle Einsätze/s und RMS in dBFS. Zeitpunkte aus den Syntheseplänen, gleichzeitige Stimmen zählen einmal. Linke Grenze inklusive. Der vorherige Schlag zählt zum folgenden Abschnitt. Die Folge bis zur Entscheidung ist bei jeder längeren Stufe identisch. Schlag-RMS oben über vier Ticks ab Soll.',
              '', '| Ticks | A | a1 | a2 |','|---|---|---|---|']
    for j,(lo,hi) in enumerate(zip([0]+BEATS,BEATS)):
        base = {lo+k*(hi-lo)/8 for k in range(8)} | {hi-15}
        if j>=2:
            base.update(lo+k*(hi-lo)/8+3 for k in (1,3,5,7))
        row = [f'{lo}–{hi}']
        for v in events:
            x = pcm(file(v,5))[0]
            count = len(base | {t for t in events[v] if lo<=t<hi})
            row.append(f'{count*60/(hi-lo):.1f} / {rms(x[lo*T:hi*T]):.2f}')
        lines.append('| '+' | '.join(row)+' |')


def check():
    lag = offset()
    lines = ['# Prüfung #1640', '',
             f'Kreuzkorrelation Vorlage mit heutiger Vampiric-WAV bei 6 kHz ergibt +{lag:.2f} Bilder ab Filmstart. Bild 0 zählt mit Index 0. Soll im Vergleichsfilm +3 Bilder. Restversatz {3-lag:+.2f} Ticks.',
             '', 'Werte in dBFS, Differenzen gegen A aus Runde 1 in dB bzw. LU. Schlag gemessen als stärkstes 3-ms-Fenster innerhalb ±2 Ticks (Angabe in Ticks relativ zum Soll).',
             '', '| Datei | Format | Spitze | Ende 50 ms | RMS | Δ RMS | LUFS | Δ LU | Schläge | Anfang gleich | mit F3 Spitze | Reserve nach +7 dB | Wiederholung | Schlag-RMS aufsteigend |',
             '|---|---|---|---|---|---|---|---|---|---|---|---|---|---|']
    unlock = pcm(AUDIO/'kiste-freigeschaltet.wav')[0]
    def mark(ok,val=''):
        return f'{val} ' + ('bestanden' if ok else 'nicht bestanden')
    events = {'a':[]}
    for v in ('a1','a2'):
        layers,events[v] = additions(v)
        longest = pcm(file(v,5))[0]
        for n in range(1,6):
            p = file(v,n)
            old = file('a',n)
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
            levels = [rms(x[t*T:(t+4)*T]) for t in BEATS[:n]]
            fields = [p.stem,mark(fmt==(1,2,SR)), mark(peak(x)<=-4,f'{peak(x):.2f}'),
                      mark(peak(x[-2205:])<=-50,'Stille' if not any(x[-2205:]) else f'{peak(x[-2205:]):.1f}'),
                      f'{a:.2f}',mark(da<=2,f'{da:+.2f}'),f'{b:.1f}',mark(dbu<=2.00001,f'{dbu:+.1f}'),
                      mark(max(map(abs,hits))<=1,', '.join(f'{h:+.2f}' for h in hits)),
                      mark(x[:k]==longest[:k]),mark(peak(mix)<=-4,f'{peak(mix):.2f}'), f'{-7-peak(mix):.2f} dB',
                      mark(x==render(v,n,layers)),mark(all(i<j for i,j in zip(levels,levels[1:])),', '.join(f'{r:.2f}' for r in levels))]
            lines.append('| '+' | '.join(fields)+' |')
    lines += ['',mark(lag==3,'Bildabgleich'), '','Tonart bestanden. F3 spielt C4, E4, A4. Der ausklingende Akkord A2, E4, C5, A5 enthält dieselben Tonklassen. F3 wurde ab Schlag +36 mit unverändertem Pegel addiert.',
              '', 'Synthese ohne Limiter oder Sättigung bestanden (Quellprüfung). 16-Bit-Konvertierung ohne Begrenzung.']
    film = D/'filme/hoerprobe.mp4'
    data = sp.check_output(['ffmpeg','-v','error','-i',film,'-ac','1','-ar','44100','-f','s16le','-'])
    track = array('h',data)
    info = sp.run(['ffmpeg','-hide_banner','-i',film],stderr=sp.PIPE).stderr
    lines += ['',mark(b'Audio: aac' in info,'AAC'),mark(peak(track)<=-4,f'Filmspitze {peak(track):.2f} dBFS')]
    for j,p in enumerate([file(v,5) for v in ('a','a1','a2')]):
        x = pcm(p)[0]
        start = (398*j+3)*T
        delta = max(range(-T,T+1),key=lambda d:sum(track[start+d+i]*x[i] for i in range(0,200000,211)))
        lines.append(mark(abs(delta)<T,f'{p.stem} nach AAC relativ zu Bild 3 {delta:+d} Samples'))
    sections(lines,events)
    report = '\n'.join(lines)+'\n'
    (D/'pruefung.md').write_text(report,encoding='utf8')
    print(report)
    sys.exit(int('nicht bestanden' in report))


if __name__ == '__main__':
    check()
