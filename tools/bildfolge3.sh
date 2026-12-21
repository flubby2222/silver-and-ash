#!/bin/sh
# Schleife aus Einzelbildern (Karten-Bildfenster 126 x 44) und mp4:  tools/bildfolge3.sh <Ordner> <Name> <Dateiname-mp4> <bilder/s> [Wiederholungen]
# Name = AshenHeart oder Leech (Eintrag in <Ordner>/ansichten3.json); Modelle <snake>_00..11 baut gegenstaende3.py.
B="/d/Program Files/Blender Foundation/Blender 5.3/blender.exe"; D=$1; N=$2; OUT=$3; FPS=$4; REP=${5:-5}
SNAKE=$(echo $N | sed -E 's/([a-z])([A-Z])/\1_\2/g' | tr A-Z a-z)
K="00 01 02 03 04 05 06 07 08 09 10 11"
ARGS=""; for k in $K; do ARGS="$ARGS $N#$((10#$k))"; done
"$B" --background --python tools/models/gegenstaende3.py -- $D $ARGS 2>&1 | grep -i "error\|Traceback"
python - "$D" "$N" "$SNAKE" <<'PY'
import json, sys
d, n, sn = sys.argv[1:4]
t = [e for e in json.load(open(d + "/ansichten3.json")) if e["name"] == n][0]
ks = ["%02d" % k for k in range(12)]
out = []
for k in ks:
    e = dict(t); e["name"] = "%s_%s" % (n, k); e["modell"] = "%s_%s" % (sn, k); e["rahmen"] = ["%s_%s" % (sn, q) for q in ks]
    out.append(e)
json.dump(out, open(d + "/folge_%s.json" % n, "w"))
PY
mkdir -p $D/folge/$N
"$B" --background --python tools/models/kartenbild.py -- --out $D/folge/$N --modelle $D/modelle --tabelle $D/folge_$N.json 2>&1 | grep -c "^kartenbild"
FF=$(which ffmpeg)
"$FF" -y -loglevel error -framerate $FPS -i $D/folge/$N/${N}_%02d.png -f lavfi -i color=c=0x1c1626:s=126x44 \
  -filter_complex "[1][0]overlay=shortest=1,loop=loop=$REP:size=12:start=0,scale=756:264:flags=neighbor,format=yuv420p" $OUT
