#!/bin/sh
# Baut die neun Gegenstaende (ItemKind, Issue #1345; Red Thread: #1830) aus den Erzeuger-Skripten nach <Ordner>/models/item_*.glb und ihre
# Kartenbilder nach <Ordner>/karten/<ItemKind>.png (gleiche Namen wie assets/models und assets/hud/karten).
# Aufruf:  tools/models/gegenstaende_bauen.sh <Ordner>      Blender-Pfad: Umgebungsvariable BLENDER (sonst "blender").
set -e
B=${BLENDER:-blender}; O=$1; T=$O/roh
[ -n "$O" ] || { echo "Aufruf: $0 <Ordner>"; exit 2; }
mkdir -p "$O/models" "$O/karten"
"$B" --background --python tools/models/gegenstaende.py -- "$T" IronFlask SilverRosary HuntersEye RedThread >/dev/null
"$B" --background --python tools/models/gegenstaende3.py -- "$T" QuickdrawHolster AshenHeart Leech >/dev/null
"$B" --background --python tools/models/gegenstaende4.py -- "$T" ParryShieldB >/dev/null
"$B" --background --python tools/models/gegenstaende5.py -- "$T" HuntersBootsB1 HuntersBootsB2 >/dev/null
M=$T/modelle
for n in silver_rosary hunters_eye iron_flask leech ashen_heart quickdraw_holster red_thread; do cp "$M/$n.glb" "$O/models/item_$n.glb"; done
cp "$M/parry_shield_b.glb" "$O/models/item_parry_shield.glb"
cp "$M/hunters_boots_b2.glb" "$O/models/item_hunters_boots.glb"
"$B" --background --python tools/models/kartenbild.py -- --out "$O/karten" --modelle "$O/models" \
  --nur HuntersBoots,IronFlask,SilverRosary,QuickdrawHolster,BladeParry,HuntersEye,Leech,AshenHeart,RedThread | grep "^kartenbild"
