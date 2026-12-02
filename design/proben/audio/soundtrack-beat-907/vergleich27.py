import subprocess, re, sys
import os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import stems27 as S
def comb(a,b):
    s=subprocess.run(["ffmpeg","-hide_banner","-nostats","-i",a,"-i",b,"-filter_complex","amix=inputs=2:normalize=0,ebur128=framelog=quiet","-f","null","-"],capture_output=True,text=True).stderr
    return float(re.findall(r"I:\s+(-?[\d.]+) LUFS",s)[-1])
R6="D:/SilverAsh-Audio-Tmp-R26/tmp%d/stems/song-r26-%d-2x-%s.ogg"; R7="D:/SilverAsh-Audio-Tmp-R27/tmp%s/stems/song-r27-3-%s-2x-%s.ogg"
P="D:/Game/.claude/worktrees/agent-a8b98e880070f2bd6/design/proben/audio/soundtrack-beat-907/"
rows=[("r26-1",lambda k:R6%(1,1,k),P+"runde26/song-r26-1-2x.ogg"),("r26-3",lambda k:R6%(3,3,k),P+"runde26/song-r26-3-2x.ogg"),("r26-4",lambda k:R6%(4,4,k),P+"runde26/song-r26-4-2x.ogg")]
for x in "abc": rows.append(("r27-3-"+x,(lambda x:lambda k:R7%(x,x,k))(x),P+"runde27/song-r27-3-%s-2x.ogg"%x))
for n,f,fin in rows:
    b=S.lufs(f("bett")); bb=comb(f("bass"),f("schlag")); sc=S.lufs(f("schlag")); ba=S.lufs(f("bass"))
    nh=S.naht(fin)
    print("%s | Flaeche %.1f | Bass %.1f | Schlag %.1f | Beat+Bass %.1f | Flaeche-(Beat+Bass) %+.1f | Naht Sprung %.5f, Umfeld-eff %.5f, Umfeld-max %.5f, %.1f dB"%(n,b,ba,sc,bb,b-bb,nh[0],nh[1],nh[2],nh[3]),flush=True)
