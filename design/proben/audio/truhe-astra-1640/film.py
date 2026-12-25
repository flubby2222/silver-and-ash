"""Vergleich im Bild der Vorlage, danach Stufenpaare und Materialvergleich."""
import sys
sys.dont_write_bytecode = True
import subprocess as sp
from io import BytesIO
from bauen import AUDIO, D, T, NAMES, BEATS, wave, file
from pruefen import VIDEO

out = D/'filme/hoerprobe.mp4'
out.parent.mkdir(exist_ok=True)
wood = sp.check_output(['git','show','3cd30d7f:design/proben/audio/zerbrechen-1458/streuungen/holz-gross-1.wav'],cwd=D)
args = ['ffmpeg','-v','error','-y','-i',VIDEO]
filters = []
pairs = []
clips = [('Heute',5,next(AUDIO.glob('kiste-enthuellung-5*.wav'))),('A',5,file('a',5)),('B',5,file('b',5))]
for n in range(1,5):
    clips.extend((v.upper(),n,file(v,n)) for v in 'ab')
clips.append(('Materialvergleich',0,'pipe:0'))
for i,(label,n,p) in enumerate(clips):
    args += ['-i',p]
    if n:
        title = label+'    /    '+NAMES[n-1]
        frames = 512 if n==5 else BEATS[n-1]+135
    else:
        title = 'Holz    /    Fass    /    #1458'
        with wave.open(BytesIO(wood)) as w:
            frames = round(60*w.getnframes()/w.getframerate())+30
    start = 0 if n==5 else (3+BEATS[n-1]+9 if n else 0)
    count = 378 if n==5 else 1
    filters.append(f"[0:v]trim=start_frame={start}:end_frame={start+count},setpts=PTS-STARTPTS,"
                   f"tpad=stop_mode=clone:stop={frames-count},drawbox=y=0:w=iw:h=86:c=0x10111b:t=fill,"
                   f"drawtext=fontfile=arialbd.ttf:text='{title}':fontsize=35:fontcolor=0xffdb94:x=30:y=23,"
                   f"drawtext=fontfile=arialbd.ttf:text='{i+1:02} / 12':fontsize=24:fontcolor=white:x=w-tw-34:y=30[v{i}]")
    delay = 50 if n==5 else 150
    gain = .95
    filters.append(f'[{i+1}:a]aformat=sample_rates=44100:channel_layouts=mono,volume={gain},'
                   f'adelay={delay},apad,atrim=end_sample={frames*T},asetpts=PTS-STARTPTS[a{i}]')
    pairs.append(f'[v{i}][a{i}]')
filters.append(''.join(pairs)+f'concat=n={len(clips)}:v=1:a=1[v][a]')
sp.run(args+['-filter_complex',';'.join(filters),'-map','[v]','-map','[a]','-c:v','libx264',
             '-preset','veryfast','-crf','18','-pix_fmt','yuv420p','-c:a','aac','-b:a','192k',
             '-movflags','+faststart',out],input=wood,check=True,cwd="C:/Windows/Fonts",timeout=120)
