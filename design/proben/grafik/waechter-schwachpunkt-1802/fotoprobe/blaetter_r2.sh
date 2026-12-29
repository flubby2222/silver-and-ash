#!/bin/bash
# blaetter_r2.sh <zielordner>: Vorlage-Blaetter der Runde 2 aus tmp/fotos/{c,d}/ (fotos_r2.sh) und den Modellen in $QUELLE.
P="$(cd "$(dirname "$0")/.." && pwd)"
Z="$(mkdir -p "$1" && cd "$1" && pwd)"
cd "$P/../../../.."
Q="${QUELLE:-$P/modelle}"
C=tmp/fotos/c D=tmp/fotos/d
b() { python tools/blender-start.py --temp tmp/t "$@" 2>&1 | grep -i "error\|traceback"; }
zeile() { local a=""; for n in $3; do a="$a,$2/$n"; done; echo "$1=${a#,}"; }
H="h-2m.png@300:20:560:400*3 h-5m.png@340:110:540:310*3 h-8m.png@370:180:490:300*5 h-8m.png@160:60:694:420*1"
b tools/bildblatt.py -- --out "$Z/r2-hinten.png" --titel "Von hinten im dunklen Raum: Runde 1 (c) und Runde 2 (d)" --spalten "2 m,5 m,8 m (Ausschnitt),8 m (Bildmitte 1:1)" \
  --zeile "$(zeile 'Runde 1: c' $C "$H")" --zeile "$(zeile 'Runde 2: d' $D "$H")"
b tools/bildblatt.py -- --out "$Z/r2-nah.png" --titel "Fassung d aus der Nähe (Spielbild, dreifach vergrößert)" --spalten "1.6 m von hinten,1.8 m schräg hinten,1.8 m andere Seite" \
  --zeile "d=$D/nah-h.png@320:40:560:400*3,$D/nah-l.png@320:40:600:400*3,$D/nah-r.png@280:40:540:400*3"
S="sh-4m.png@320:110:540:350*3 sh2-4m.png@320:110:540:350*3 s-4m.png@320:110:540:350*3 v-4m.png@320:110:540:350*3"
b tools/bildblatt.py -- --out "$Z/r2-seiten.png" --titel "Aus 4 m rundum" --spalten "schräg hinten,schräg hinten andere Seite,Seite,vorn" \
  --zeile "$(zeile 'Runde 1: c' $C "$S")" --zeile "$(zeile 'Runde 2: d' $D "$S")"
b tools/bildblatt.py -- --out "$Z/r2-bewegung.png" --titel "Fassung d in Bewegung" --spalten "Ausholen,Schlag,Lichtring,Taumeln" \
  --zeile "d=$D/ausholen.png@320:90:540:330*3,$D/schlag.png@320:90:540:330*3,$D/ring.png@320:90:540:330*3,$D/taumeln.png@320:90:540:330*3"
cp $D/h-5m.png "$Z/r2-spielbild_5m_d.png"
b tools/rundum-blatt.py -- "$Q/ganz_d.glb" "$Z" --ansichten 0,90,180,215:30 --width 420 --height 700 --name r2-rundum_d.png
[ -f "$Q/flach_d.glb" ] && b tools/rundum-blatt.py -- "$Q/ganz_d.glb" "$Z" --ansichten 180,215,150:15 --ziel 0,1.45,-.35 --ausschnitt .9 --width 520 --height 520 --spalten 3 --vergleich "$Q/flach_d.glb" --name r2-schattierung.png
b tools/rundum-blatt.py -- "$Q/ganz_d.glb" "$Z" --ansichten 180,215,0 --spalten 3 --width 420 --height 520 --vergleich assets/models/gorm.glb,assets/models/crossbow_skeleton_rest.glb --name r2-bestand.png
ls -la "$Z"/r2-*
