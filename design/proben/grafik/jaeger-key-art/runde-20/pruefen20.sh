#!/bin/bash
# Runde 20: baut beide Gurt-Fassungen (ueber / unter der Pelerine) mit und ohne Hut (je Atlas 128 und 1024), dann die
# Pruefungen: figur_pruefen.ps1 (Durchdringung, Pelerine gegen Arm/Hals/Bandelier, Hand am Griff mit Kontaktflaechen)
# und textur_pruefen.py (Groesse, Farbzahl, Palette; Haut als gemeldetes Extra).
# Aufruf: bash pruefen20.sh [nurpruefen]
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; ROOT="$HERE/../../../../.."
if [ "$1" != "nurpruefen" ]; then
  for g in ueber unter; do
    for h in an aus; do
      JAEGER_GURT=$g JAEGER_HUT=$h "$BL" --background --python jaeger20.py 2>&1 \
        | grep -E "^(PELERINE|BANDELIER20|HAND20 Drei|DREIECKE Runde|KONTAKT)|Error|Traceback"
    done
  done
fi
GEMEINSAM="hair:collar,body,coat,jabot;body:coat,belt;belt:coat,buckle;hand_r:sleeve,cuff;leg:coat"
DOLCH="sheath,sheath_fittings,dagger_grip,dagger_guard,dagger_straps:body,coat,belt,arm,hand,hair,leg,bandolier"
GURT="bandolier,charges,charge_caps,charge_straps:body,arm,collar,hair,jabot,hand,pelerine,coat,belt,buckle"
GURT2="charges,charge_caps,charge_straps:bandolier"
PEL="pelerine:body,arm,collar,hair,jabot,hand,head,bandolier,coat"
GEH="hand_r:stock,barrel,fittings,cock"
pr() { powershell -NoProfile -ExecutionPolicy Bypass -File "$ROOT/tools/models/figur_pruefen.ps1" -Modell "$HERE/$1" -Durchdringung "$2" -Abstand "$3" -Gehalten "$GEH"; }
for g in ueber unter; do
  echo "===== Gurt $g, mit Hut (Spielfassung 128)"
  pr "jaeger_final_gurt_${g}_mit_hut.glb" "$GEMEINSAM;$DOLCH;$GURT;$GURT2;$PEL;hair:hat;hat:hair,head" "pistol,barrel,stock:hat_brim"
  echo "===== Gurt $g, mit Hut (Key-Art 1024)"
  pr "jaeger_final_gurt_${g}_mit_hut_keyart.glb" "$GEMEINSAM;$DOLCH;$GURT;$GURT2;$PEL;hair:hat;hat:hair,head" ""
  echo "===== Gurt $g, ohne Hut"
  pr "jaeger_final_gurt_${g}_ohne_hut.glb" "$GEMEINSAM;$DOLCH;$GURT;$GURT2;$PEL;hair_part:head" ""
done
HAUT="58,36,40;98,64,60;138,100,88;176,138,120;200,166,146;222,194,174"
echo "===== Texturen"
for g in ueber unter; do
  for s in mit_hut ohne_hut; do
    python "$ROOT/tools/models/textur_pruefen.py" "texturatlas_gurt_${g}_$s.png" --groesse 128 --max-farben 32 --extra "$HAUT"
    python "$ROOT/tools/models/textur_pruefen.py" "texturatlas_gurt_${g}_${s}_keyart_1024.png" --groesse 1024 --max-farben 0 --extra "$HAUT"
  done
done
