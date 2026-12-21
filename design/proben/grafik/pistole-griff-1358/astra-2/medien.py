"""python medien.py FOTOORDNER CLIPORDNER – die Spielaufnahmen zu Blatt und Film montieren."""
from pathlib import Path
import subprocess
import sys

out = Path(__file__).resolve().parent
photos, clips = map(Path, sys.argv[1:])
font = r"drawtext=fontfile='C\:/Windows/Fonts/arial.ttf'"
ffmpeg = ["ffmpeg", "-loglevel", "error", "-y"]

def label(text, x, y=10, size=32, color="white"):
    return f"{font}:text='{text}':fontsize={size}:x={x}:y={y}:fontcolor={color}"

inputs = ["-i", out.parent/"astra/vergleich.png"]
for name in ("rest-blade-pistol", "pistol-recoil", "hud-reload-mid"):
    inputs.extend(["-i", photos/name/(name+".png")])
(out/"FINAL.png").write_bytes((photos/"rest-blade-pistol/rest-blade-pistol.png").read_bytes())
titles = [label("Runde 2  /  FINAL", 10, size=28)]
for name, x in zip(("Ruhe", "Schuss", "Nachladen"), (300, 870, 1440)):
    titles.append(label(name, x, size=30, color="yellow"))
sheet = (
    "[0:v]drawbox=x=0:y=320:w=146:h=45:color=black@1:t=fill,"
    + label("Runde 1", 10, 330) + "[old];"
    "[1:v][2:v][3:v]hstack=inputs=3,scale=1708:320:flags=lanczos,"
    + ",".join(titles) + "[new];[old][new]vstack=inputs=2"
)
subprocess.run(ffmpeg+inputs+["-filter_complex",sheet,"-frames:v","1",out/"vergleich.png"],check=True)

def speed(text):
    return (f"{font}:text='{text}':fontcolor=white:fontsize=19:x=(w-text_w)/2:y=16"
            ":box=1:boxcolor=black@0.55:boxborderw=6")

inputs = []
for scene in ("pistol-shot", "pistol-reload"):
    inputs.extend(["-framerate","30","-i",clips/scene/scene/"frame-%04d.png"])
movie = (
    "[0:v][1:v]concat=n=2:v=1:a=0,split=2[a][b];"
    "[a]"+speed("Echtzeit")+"[r];"
    "[b]setpts=4*PTS,fps=30,"+speed("Zeitlupe   1/4")+"[s];"
    "[r][s]concat=n=2:v=1:a=0"
)
subprocess.run(ffmpeg+inputs+["-filter_complex",movie,"-c:v","libx264","-threads","2",
               "-crf","14","-pix_fmt","yuv420p","-movflags","+faststart",
               out/"schuss-und-nachladen.mp4"],check=True)
