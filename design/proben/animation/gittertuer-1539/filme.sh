#!/bin/sh
# Filme und Blätter zur Gittertür (#1539) aus den Clip-Bildern des Spiels; Aufruf aus der Arbeitskopie, nach dem Bauen.
#   sh design/proben/animation/gittertuer-1539/filme.sh
# Braucht den zerlegten Probekörper (teilen.py nach tmp/gitter/teile). Legt die Einzelbilder unter tmp/clips an und
# lässt vorhandene stehen (nach einer Änderung tmp/clips selbst löschen; nach dem letzten Lauf auch).
set -e
here=design/proben/animation/gittertuer-1539
exe=src/SilverAndAsh.Game/bin/Debug/net10.0/SilverAndAsh.Game.exe
export SA_GATE_GLB="$(cygpath -w "$PWD/tmp/gitter/teile/gittertuer_teile.glb")"
for draft in A B; do
  for view in gate-front gate-back; do
    if [ ! -f "tmp/clips/$draft/$view/frame-0236.png" ]; then
      SA_GATE=$draft "$exe" --clip "$view" --hidden --out "tmp\\clips\\$draft" > /dev/null
    fi
  done
done

# A links, B rechts; unten der Tick seit dem Schlüssel (12 Bilder Vorlauf, 60 Bilder je Sekunde).
label() { printf "scale=854:480:flags=area,drawtext=fontfile='C\\\\:/Windows/Fonts/consola.ttf':text='%s  Tick %%{eif\\\\:max(n-12\\\\,0)\\\\:d}':x=(w-tw)/2:y=8:fontsize=24:fontcolor=white:box=1:boxcolor=black@0.7" "$1"; }
for view in gate-front gate-back; do
  [ "$view" = gate-front ] && name=spielersicht || name=schraeg
  for speed in 1 4; do
    [ "$speed" = 1 ] && kind=echtzeit || kind=4x-langsam
    ffmpeg -y -loglevel error -framerate 60 -i "tmp/clips/A/$view/frame-%04d.png" -framerate 60 -i "tmp/clips/B/$view/frame-%04d.png" \
      -filter_complex "[0]$(label A)[a];[1]$(label B)[b];[a][b]hstack,setpts=$speed*PTS" -r 60 \
      -c:v libx264 -crf 18 -pix_fmt yuv420p "$here/$name-$kind.mp4"
  done
done

# Blätter: Bildnummer = Tick + 12.
for draft in A B; do
  low=$(echo $draft | tr AB ab)
  python tools/animation/bildstreifen.py --ordner "tmp/clips/$draft/gate-front" --bilder 12:217:12 \
    --ausschnitt 520:640:380:0 --skala 0.5 --spalten 6 --aus "$here/blatt-$low-spielersicht.png"
  python tools/animation/bildstreifen.py --ordner "tmp/clips/$draft/gate-back" --bilder 12:217:12 \
    --ausschnitt 960:640:160:0 --skala 0.35 --spalten 6 --aus "$here/blatt-$low-schraeg.png"
done
python tools/animation/bildstreifen.py --ordner tmp/clips/A/gate-front --bilder 12,18,21,26,32,38,44,48,54 \
  --ausschnitt 220:300:420:300 --skala 1.5 --spalten 5 --aus "$here/blatt-schloss.png"
