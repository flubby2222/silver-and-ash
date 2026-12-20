"""Blätter und GIF direkt aus den fertigen Filmen."""
from pathlib import Path
import subprocess

root = Path(__file__).resolve().parent
ticks = [-12,25,49,57,60,67,91,116,144]
phases = ['RUHE','LASTWECHSEL','AUSHOLEN','SCHWUNG','TREFFER','NACHSCHWUNG','OFFEN','AUFRICHTEN','RUHE']
for view in ('spiel','seite'):
    def export(filters, name, *args):
        subprocess.run(['ffmpeg','-loglevel','error','-y','-i','warden_'+view+'.mp4',
                        '-vf',filters,*args,name],cwd=root,check=True)
    filters = ["select='"+'+'.join(f'eq(n,{t+24})' for t in ticks)+"'",
               'pad=854:536:0:56:color=0x141923','tile=3x3:padding=6:margin=6:color=0x090d14']
    for i,(t,name) in enumerate(zip(ticks,phases)):
        x,y = 6+860*(i%3),6+542*(i//3)
        color = 'f7b755' if t==60 else 'a5bdce'
        filters.append(f'drawbox=x={x}:y={y}:w=7:h=56:color=0x{color}:t=fill')
        for dx,label,c in [(26,f'TICK {t:03}',color),(215,name,'f1f0eb'),(664,view.upper(),'94a1af')]:
            filters.append(r"drawtext=fontfile='C\:/Windows/Fonts/consolab.ttf'"
                           f":text='{label}':fontsize=27:fontcolor=0x{c}:x={x+dx}:y={y+16}")
    export(','.join(filters),'blatt_'+view+'.png','-frames:v','1')
    export("select='not(mod(n,2))',setpts=N/(30*TB),split[a][b];"
           "[a]palettegen=stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=4",
           'warden_'+view+'.gif','-r','30','-loop','0')