#!/bin/bash
# Runde 21: baut die Endfassung (Gurt unter der Pelerine) mit und ohne Hut (je Atlas 128 und 1024), dazu die Gegenprobe
# (Haltung der rechten Hand aus Runde 20, JAEGER_HAND=20) in einen Temp-Ordner; dann die Pruefungen:
# figur_pruefen.ps1 (Durchdringung, Pelerine gegen Arm/Hals/Bandelier, Hand am Griff mit Kontaktflaechen) und
# textur_pruefen.py (Groesse, Farbzahl, Palette; Haut als gemeldetes Extra).
# Erwartet: Endfassung GESAMT frei, Gegenprobe "Gehalten ... durchdringt".
# Aufruf: bash pruefen21.sh [nurpruefen]
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; ROOT="$HERE/../../../../.."
TMP="${TMPDIR:-/tmp}/jaeger21_gegenprobe"; mkdir -p "$TMP"; T="$(cd "$TMP" && pwd -W)"
if [ "$1" != "nurpruefen" ]; then
  for h in an aus; do
    JAEGER_HUT=$h "$BL" --background --python jaeger21.py 2>&1 \
      | grep -E "^(PELERINE|BANDELIER20|HAND21 (Dreiecke|AO:)|DREIECKE Runde|KONTAKT)|HAND21 rechts|Error|Traceback" | cut -c1-400
  done
  JAEGER_HAND=20 JAEGER_AUS="$T/gegenprobe_r20.glb" JAEGER_ATLAS="$T/atlas" JAEGER_UV="$T/uv.png" \
    "$BL" --background --python jaeger21.py 2>&1 | grep -E "Error|Traceback"
fi
GEMEINSAM="hair:collar,body,coat,jabot;body:coat,belt;belt:coat,buckle;hand_r:sleeve,cuff;leg:coat"
DOLCH="sheath,sheath_fittings,dagger_grip,dagger_guard,dagger_straps:body,coat,belt,arm,hand,hair,leg,bandolier"
GURT="bandolier,charges,charge_caps,charge_straps:body,arm,collar,hair,jabot,hand,pelerine,coat,belt,buckle"
GURT2="charges,charge_caps,charge_straps:bandolier"
PEL="pelerine:body,arm,collar,hair,jabot,hand,head,bandolier,coat"
GEH="hand_r:stock,barrel,fittings,cock"
pr() { powershell -NoProfile -ExecutionPolicy Bypass -File "$ROOT/tools/models/figur_pruefen.ps1" -Modell "$1" -Durchdringung "$2" -Abstand "$3" -Gehalten "$GEH"; }
echo "===== mit Hut (Spielfassung 128)"
pr "$HERE/jaeger_final_gurt_unter_mit_hut.glb" "$GEMEINSAM;$DOLCH;$GURT;$GURT2;$PEL;hand_r:hand_r;hair:hat;hat:hair,head" "pistol,barrel,stock:hat_brim"
echo "===== mit Hut (Key-Art 1024)"
pr "$HERE/jaeger_final_gurt_unter_mit_hut_keyart.glb" "$GEMEINSAM;$DOLCH;$GURT;$GURT2;$PEL;hand_r:hand_r;hair:hat;hat:hair,head" ""
echo "===== ohne Hut (Spielfassung 128)"
pr "$HERE/jaeger_final_gurt_unter_ohne_hut.glb" "$GEMEINSAM;$DOLCH;$GURT;$GURT2;$PEL;hand_r:hand_r;hair_part:head" ""
echo "===== ohne Hut (Key-Art 1024)"
pr "$HERE/jaeger_final_gurt_unter_ohne_hut_keyart.glb" "$GEMEINSAM;$DOLCH;$GURT;$GURT2;$PEL;hand_r:hand_r;hair_part:head" ""
echo "===== GEGENPROBE: Hand wie Runde 20 (muss durchdringen)"
powershell -NoProfile -ExecutionPolicy Bypass -File "$ROOT/tools/models/figur_pruefen.ps1" -Modell "$T/gegenprobe_r20_keyart.glb" -Gehalten "$GEH"
HAUT="58,36,40;98,64,60;138,100,88;176,138,120;200,166,146;222,194,174"
echo "===== Texturen"
for s in mit_hut ohne_hut; do
  python "$ROOT/tools/models/textur_pruefen.py" "texturatlas_gurt_unter_$s.png" --groesse 128 --max-farben 32 --extra "$HAUT"
  python "$ROOT/tools/models/textur_pruefen.py" "texturatlas_gurt_unter_${s}_keyart_1024.png" --groesse 1024 --max-farben 0 --extra "$HAUT"
done
