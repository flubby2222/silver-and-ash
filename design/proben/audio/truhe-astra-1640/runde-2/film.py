"""Vergleich im Bild der Vorlage, danach Stufenpaare."""
import sys
sys.dont_write_bytecode = True
import subprocess as sp
from bauen import AUDIO, D, T, NAMES, BEATS, wave, file
from pruefen import VIDEO

out = D/'filme/hoerprobe.mp4'
out.parent.mkdir(exist_ok=True)
args = ['ffmpeg','-v','error','-y','-i',VIDEO]
filters = []
pairs = []
clips = [('A  Runde 1',5,file('a',5)),('a1',5,file('a1',5)),('a2',5,file('a2',5))]
for n in range(1,5):
    clips.extend((v,n,file(v,n)) for v in ('a1','a2'))
for i,(label,n,p) in enumerate(clips):
    args += ['-i',p]
    title = label+'    /    '+NAMES[n-1]
    frames = 398 if n==5 else BEATS[n-1]+135
    start = 0 if n==5 else 3+BEATS[n-1]+9
    count = 378 if n==5 else 1
    filters.append(f"[0:v]trim=start_frame={start}:end_frame={start+count},setpts=PTS-STARTPTS,"
                   f"tpad=stop_mode=clone:stop={frames-count},drawbox=y=0:w=iw:h=86:c=0x10111b:t=fill,"
                   f"drawtext=fontfile=arialbd.ttf:text='{title}':fontsize=35:fontcolor=0xffdb94:x=30:y=23,"
                   f"drawtext=fontfile=arialbd.ttf:text='{i+1:02} / 11':fontsize=24:fontcolor=white:x=w-tw-34:y=30[v{i}]")
    delay = 50 if n==5 else 150
    gain = .95
    filters.append(f'[{i+1}:a]aformat=sample_rates=44100:channel_layouts=mono,volume={gain},'
                   f'adelay={delay},apad,atrim=end_sample={frames*T},asetpts=PTS-STARTPTS[a{i}]')
    pairs.append(f'[v{i}][a{i}]')
filters.append(''.join(pairs)+f'concat=n={len(clips)}:v=1:a=1[v][a]')
sp.run(args+['-filter_complex',';'.join(filters),'-map','[v]','-map','[a]','-c:v','libx264',
             '-preset','veryfast','-crf','18','-pix_fmt','yuv420p','-c:a','aac','-b:a','192k',
             '-movflags','+faststart',out],check=True,cwd="C:/Windows/Fonts",timeout=120)
