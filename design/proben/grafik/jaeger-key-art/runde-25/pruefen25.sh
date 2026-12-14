#!/bin/bash
# Runde 25 (#938): baut die Endfassung (Gesicht hager, Augen "mehr", ruhige Schatten; sonst wie Runde 24) mit und ohne Hut, je Atlas 128 und 1024,
# dann die Pruefungen:
# figur_pruefen.ps1 (Durchdringung inkl. Hose gegen Mantel/Stiefel/Gurt und Stiefel gegen Mantel, Pelerine, Hand am
# Griff) und textur_pruefen.py (Groesse, Farbzahl, Palette; Haut als gemeldetes Extra).
# leg:body steht absichtlich nicht in der Liste: die obersten Hosenringe stecken unter dem Gurt im Rumpf (wie in Runde 21).
# Aufruf: bash pruefen25.sh [nurpruefen]
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; ROOT="$HERE/../../../../.."
if [ "$1" != "nurpruefen" ]; then
  for h in an aus; do
    JAEGER_HUT=$h "$BL" --background --python jaeger25.py 2>&1 \
      | grep -E "^(GESICHT2.|DREIECKE Runde)|Error|Traceback" | cut -c1-300
  done
  # zweite Staerke ("etwas Weiss") nur ohne Hut, fuer den Vergleich
  JAEGER_AUGEN=etwas JAEGER_HUT=aus "$BL" --background --python jaeger25.py 2>&1 | grep -E "^GESICHT2.|Error|Traceback"
fi
GEMEINSAM="hair:collar,body,coat,jabot;body:coat,belt;belt:coat,buckle;hand_r:sleeve,cuff;leg:coat,boot,belt;boot:coat,boot,belt"
DOLCH="sheath,sheath_fittings,dagger_grip,dagger_guard,dagger_straps:body,coat,belt,arm,hand,hair,leg,boot,bandolier"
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
HAUT="58,36,40;98,64,60;138,100,88;176,138,120;200,166,146;222,194,174"
echo "===== Texturen"
for s in mit_hut ohne_hut; do
  python "$ROOT/tools/models/textur_pruefen.py" "texturatlas_gurt_unter_$s.png" --groesse 128 --max-farben 32 --extra "$HAUT"
  python "$ROOT/tools/models/textur_pruefen.py" "texturatlas_gurt_unter_${s}_keyart_1024.png" --groesse 1024 --max-farben 0 --extra "$HAUT"
done
