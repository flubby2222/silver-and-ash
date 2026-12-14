#!/bin/bash
# Runde 26 (#938): baut die Haltung "gesenkt" (Atlas 1024, mit Hut; 128er-Fassung mit JAEGER_AUFL=128,1024) und prueft wie
# pruefen25.sh: Durchdringung, Hand am Griff, Texturfarben. Aufruf: bash pruefen26.sh [nurpruefen]
cd "$(dirname "$0")" || exit 1
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
HERE="$(pwd -W)"; ROOT="$HERE/../../../../.."
if [ "$1" != "nurpruefen" ]; then
  JAEGER_HALTUNG=gesenkt JAEGER_HUT=an JAEGER_AUFL="${JAEGER_AUFL:-1024}" "$BL" --background --python jaeger26.py 2>&1 \
    | grep -E "^(HALTUNG26|HANDGELENK|DREIECKE)|Error|Traceback" | cut -c1-300
fi
GEMEINSAM="hair:collar,body,coat,jabot;body:coat,belt;belt:coat,buckle;hand_r:sleeve,cuff;leg:coat,boot,belt;boot:coat,boot,belt"
DOLCH="sheath,sheath_fittings,dagger_grip,dagger_guard,dagger_straps:body,coat,belt,arm,hand,hair,leg,boot,bandolier"
GURT="bandolier,charges,charge_caps,charge_straps:body,arm,collar,hair,jabot,hand,pelerine,coat,belt,buckle"
GURT2="charges,charge_caps,charge_straps:bandolier"
PEL="pelerine:body,arm,collar,hair,jabot,hand,head,bandolier,coat"
GEH="hand_r:stock,barrel,fittings,cock"
# Zusatz fuer die gesenkte Haltung: Pistole und Hand gegen Mantel, Hose, Stiefel, Gurt, Pelerine (die Pistole haengt am Oberschenkel)
PIS="pistol,barrel,stock,fittings,cock:coat,leg,boot,belt,pelerine"
HAND="hand_r:coat,leg,belt,pelerine"
pr() { powershell -NoProfile -ExecutionPolicy Bypass -File "$ROOT/tools/models/figur_pruefen.ps1" -Modell "$1" -Durchdringung "$2" -Abstand "$3" -Gehalten "$GEH"; }
for m in "$HERE"/jaeger_final_gesenkt_mit_hut*.glb; do
  echo "===== $(basename "$m")"
  pr "$m" "$GEMEINSAM;$DOLCH;$GURT;$GURT2;$PEL;hand_r:hand_r;hair:hat;hat:hair,head;$PIS;$HAND" ""
done
HAUT="58,36,40;98,64,60;138,100,88;176,138,120;200,166,146;222,194,174"
echo "===== Texturen"
for a in "$HERE"/texturatlas_gesenkt_mit_hut*.png; do
  case "$a" in *1024*) g="--groesse 1024 --max-farben 0";; *) g="--groesse 128 --max-farben 32";; esac
  python "$ROOT/tools/models/textur_pruefen.py" "$a" $g --extra "$HAUT"
done
