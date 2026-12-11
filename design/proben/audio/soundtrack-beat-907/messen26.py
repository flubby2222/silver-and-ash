import subprocess, re, math, sys
bands = [(20, 60), (60, 120), (120, 250), (250, 500), (500, 1000), (1000, 2000), (2000, 4000), (4000, 8000), (8000, 20000)]


def run(f, af):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-nostats", "-i", f, "-af", af, "-f", "null", "-"], capture_output=True, text=True)
    return r.stderr


def bandwerte(f):
    pw, rms = [], []
    for a, b in bands:
        s = run(f, "pan=mono|c0=0.5*c0+0.5*c1,highpass=f=%d:poles=2,lowpass=f=%d:poles=2,volumedetect" % (a, b))
        m = float(re.findall(r"mean_volume: (-?[\d.]+) dB", s)[0])
        rms.append(m)
        pw.append(10 ** (m / 10))
    cen = sum(math.sqrt(a * b) * p for (a, b), p in zip(bands, pw)) / sum(pw)
    return rms, cen


def dauer(f):
    s = run(f, "anull")
    m = re.findall(r"time=(\d+):(\d+):([\d.]+)", s)[-1]
    return int(m[0]) * 3600 + int(m[1]) * 60 + float(m[2])


for f in sys.argv[1:]:
    s = run(f, "ebur128=peak=true:framelog=quiet")
    I = re.findall(r"I:\s+(-?[\d.]+) LUFS", s)[-1]
    lra = re.findall(r"LRA:\s+([\d.]+) LU", s)[-1]
    pk = re.findall(r"Peak:\s+(-?[\d.]+) dBFS", s)[-1]
    s2 = run(f, "volumedetect")
    mean = re.findall(r"mean_volume: (-?[\d.]+) dB", s2)[0]
    print(f.split("/")[-1], "Dauer %.1f s" % dauer(f), "LUFS", I, "LRA", lra, "TruePeak", pk, "Mittel", mean)
    rms, cen = bandwerte(f)
    print("  Band-RMS dBFS:", "; ".join("%d-%d: %.1f" % (a, b, m) for (a, b), m in zip(bands, rms)))
    print("  Schwerpunkt (Bandmitten, grob) %.0f Hz" % cen, flush=True)
