"""Stem-Verhaeltnis und Naht eines Stuecks (Runde 28): Flaeche gegen Beat+Bass+Gitarre in LU, Naht-Sprung in der Doppelschleife.

Aufruf: python vergleich28.py <stems-ordner> <name> <fertige-ogg>     (Stems <name>-bett|bass|schlag|motiv.ogg, Pfade mit D:/)
"""
import os
import re
import subprocess
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import stems27 as S  # noqa: E402


def dauer(f):
    s = subprocess.run(["ffmpeg", "-hide_banner", "-i", f], capture_output=True, text=True).stderr
    h, m, sec = re.findall(r"Duration: (\d+):(\d+):([\d.]+)", s)[0]
    return int(h) * 3600 + int(m) * 60 + float(sec)


def mix(files):
    ins = []
    for f in files:
        ins += ["-i", f]
    s = subprocess.run(["ffmpeg", "-hide_banner", "-nostats"] + ins + ["-filter_complex", "amix=inputs=%d:normalize=0,ebur128=framelog=quiet" % len(files), "-f", "null", "-"],
                       capture_output=True, text=True).stderr
    return float(re.findall(r"I:\s+(-?[\d.]+) LUFS", s)[-1])


if __name__ == "__main__":
    ordner, name, fin = sys.argv[1:4]
    st = {k: "%s/%s-%s.ogg" % (ordner, name, k) for k in ("bett", "bass", "schlag", "motiv")}
    L = {k: S.lufs(v) for k, v in st.items()}
    bb = mix([st["bass"], st["schlag"]])
    bbg = mix([st["bass"], st["schlag"], st["motiv"]])
    print("%s | Flaeche %.1f | Bass %.1f | Schlag %.1f | Gitarre %.1f | Beat+Bass %.1f | Beat+Bass+Gitarre %.1f | Flaeche-(Beat+Bass) %+.1f | Flaeche-(Beat+Bass+Gitarre) %+.1f | Gitarre-(Beat+Bass) %+.1f"
          % (name, L["bett"], L["bass"], L["schlag"], L["motiv"], bb, bbg, L["bett"] - bb, L["bett"] - bbg, L["motiv"] - bb))
    d = dauer(fin)
    nh = S.naht(fin, d)
    print("Naht (Dauer %.2f s): Sprung %.5f, Umfeld-eff %.5f, Umfeld-max %.5f, %.1f dB" % (d, nh[0], nh[1], nh[2], nh[3]))
