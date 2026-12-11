import subprocess, re, sys, struct, math
def run(f, af):
    return subprocess.run(["ffmpeg","-hide_banner","-nostats","-i",f,"-af",af,"-f","null","-"],capture_output=True,text=True).stderr
def lufs(f):
    s=run(f,"ebur128=framelog=quiet"); return float(re.findall(r"I:\s+(-?[\d.]+) LUFS",s)[-1])
def rms(f):
    s=run(f,"volumedetect"); return float(re.findall(r"mean_volume: (-?[\d.]+) dB",s)[0])
def naht(f, dauer=192.0):
    """Sprung an der Schleifennaht (t = dauer/2): groesster Sprung zwischen Nachbarproben in +-5 ms dort, geteilt durch den Effektivwert der Nachbarproben-Differenzen im Umfeld (+-200 ms ohne die Naht); in dB."""
    r=subprocess.run(["ffmpeg","-v","error","-i",f,"-ac","1","-f","f32le","-ar","44100","-"],capture_output=True).stdout
    x=struct.unpack("<%df"%(len(r)//4),r); sr=44100; n0=int(dauer/2*sr)
    d=lambda i: abs(x[i]-x[i-1])
    near=max(d(i) for i in range(n0-220,n0+220))
    ref=[d(i) for i in list(range(n0-8820,n0-441))+list(range(n0+441,n0+8820))]
    rr=math.sqrt(sum(v*v for v in ref)/len(ref)); mx=max(ref)
    return near, rr, mx, 20*math.log10(near/rr) if near>0 and rr>0 else float("nan")
if __name__=="__main__":
    for f in sys.argv[1:]:
        if f.endswith("-bett.ogg") or True:
            print(f.split("/")[-1],"LUFS %.1f"%lufs(f),"RMS %.1f"%rms(f),flush=True)
