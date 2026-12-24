#!/bin/sh
# Filme und Standbild zu den Angeln der Gittertür (#1547): links Runde 1 um die Achse aus #1539, rechts das neue Modell.
# Aufruf aus der Arbeitskopie, nach dem Bauen des Spiels (Debug):
#   sh design/proben/grafik/gittertuer-angeln-1547/filme.sh
# Die Einzelbilder liegen unter tmp/clips und werden am Ende gelöscht.
set -e
here=design/proben/grafik/gittertuer-angeln-1547
exe=src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe
blender="${BLENDER:-/d/Program Files/Blender Foundation/Blender 5.3/blender.exe}"

# Der Probekörper "vorher": die abgenommene Runde 1 mit zerlegtem Schloss (Skript aus #1539).
mkdir -p tmp/gitter/teile
python -I design/proben/animation/gittertuer-1539/teilen.py design/proben/grafik/props-paket3-1473/modell/gittertuer.glb tmp/gitter/teile > /dev/null

export SA_GATE=A
for view in gate-front gate-back; do
  if [ ! -f "tmp/clips/vorher/$view/frame-0236.png" ]; then
    SA_GATE_OLD=1 SA_GATE_GLB="$(cygpath -w "$PWD/tmp/gitter/teile/gittertuer_teile.glb")" \
      "$exe" --clip "$view" --hidden --out "tmp\\clips\\vorher" > /dev/null
  fi
  if [ ! -f "tmp/clips/nachher/$view/frame-0236.png" ]; then
    SA_GATE_OLD=0 SA_GATE_GLB="$(cygpath -w "$PWD/$here/modell/gittertuer.glb")" \
      "$exe" --clip "$view" --hidden --out "tmp\\clips\\nachher" > /dev/null
  fi
done
if [ ! -f tmp/clips/angel/frame-0168.png ]; then
  "$blender" --background --factory-startup --python-exit-code 1 --python "$here/film_angel.py" -- tmp/clips/angel > /dev/null
fi

font="fontfile='C\\:/Windows/Fonts/consola.ttf':fontcolor=white:box=1:boxcolor=black@0.7:fontsize=24"
# Unten der Tick seit dem Schlüssel (12 Bilder Vorlauf, 60 Bilder je Sekunde).
label() { printf "drawtext=%s:text='%s  Tick %%{eif\\\\:max(n-12\\\\,0)\\\\:d}':x=(w-tw)/2:y=%s" "$font" "$1" "$2"; }
for view in gate-front gate-back; do
  [ "$view" = gate-front ] && name=spielersicht || name=schraeg
  ffmpeg -y -loglevel error -framerate 60 -i "tmp/clips/vorher/$view/frame-%04d.png" \
    -framerate 60 -i "tmp/clips/nachher/$view/frame-%04d.png" \
    -filter_complex "[0]scale=854:480:flags=area,$(label vorher 8)[a];[1]scale=854:480:flags=area,$(label nachher 8)[b];[a][b]hstack" \
    -r 60 -c:v libx264 -crf 18 -pix_fmt yuv420p "$here/$name-echtzeit.mp4"
done
# Nahansicht: je Spalte ein Modell (oben Schnitt von oben, unten von der Spielerseite), viermal langsamer.
ffmpeg -y -loglevel error -framerate 60 -i "tmp/clips/angel/frame-%04d.png" \
  -vf "drawtext=$font:text='vorher':x=w/4-tw/2:y=8,drawtext=$font:text='nachher':x=3*w/4-tw/2:y=8,$(label "4x langsamer" h-36),setpts=4*PTS" \
  -r 60 -c:v libx264 -crf 18 -pix_fmt yuv420p "$here/angeln-4x-langsam.mp4"

# Standbild geschlossen: ganzes Bild und die Tür doppelt groß.
ffmpeg -y -loglevel error -i tmp/clips/vorher/gate-front/frame-0012.png -i tmp/clips/nachher/gate-front/frame-0012.png \
  -filter_complex "[0]split[a0][a1];[1]split[b0][b1];
    [a0]scale=854:480:flags=area,drawtext=$font:text='vorher':x=(w-tw)/2:y=8[a];
    [b0]scale=854:480:flags=area,drawtext=$font:text='nachher':x=(w-tw)/2:y=8[b];
    [a1]crop=360:560:460:0,scale=854:1328:flags=neighbor[c];[b1]crop=360:560:460:0,scale=854:1328:flags=neighbor[d];
    [a][b]hstack[o];[c][d]hstack[u];[o][u]vstack" -frames:v 1 "$here/geschlossen.png"

# Wie viel sich geschlossen geändert hat (Bild 12 = Tick 0, ganzes Spielbild).
python - <<'EOF'
import subprocess
def roh(p):
    return subprocess.run(["ffmpeg", "-loglevel", "error", "-i", p, "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                          capture_output=True, check=True).stdout
a, b = (roh("tmp/clips/%s/gate-front/frame-0012.png" % w) for w in ("vorher", "nachher"))
assert len(a) == len(b) == 1280 * 720 * 3, len(a)
orte = [i // 3 for i in range(0, len(a), 3) if max(abs(a[i + k] - b[i + k]) for k in range(3)) > 16]
xs, ys = [o % 1280 for o in orte], [o // 1280 for o in orte]
print("GESCHLOSSEN: %d von %d Pixeln anders (%.2f %%), x %s..%s, y %s..%s" % (
    len(orte), 1280 * 720, 100.0 * len(orte) / (1280 * 720), min(xs, default=0), max(xs, default=0), min(ys, default=0), max(ys, default=0)))
EOF
rm -rf tmp/clips tmp/gitter
