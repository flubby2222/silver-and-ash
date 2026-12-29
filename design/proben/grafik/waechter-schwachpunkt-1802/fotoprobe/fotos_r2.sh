#!/bin/bash
# fotos_r2.sh <c d e ...>: Fotos der Runde 2, nach aufbauen.py und dem Bau. c = Runde 1. Umgebung: VIEWS (Ansichten), QUELLE
# (Ordner mit mark_<v>.glb und warden_<v>.glb, sonst modelle/). Tauscht im bin-Ordner Zusatzstueck und Figur; Ausgabe tmp/fotos/<v>/.
P="$(cd "$(dirname "$0")/.." && pwd)"
cd "$P/../../../.."
mkdir -p tmp/t
export TEMP="$(cygpath -w $PWD/tmp/t)" TMP="$(cygpath -w $PWD/tmp/t)" TMPDIR="$PWD/tmp/t"
M=tmp/foto/out/assets/models
Q="${QUELLE:-$P/modelle}"
: "${VIEWS:=h-2m h-5m h-8m nah-h nah-l nah-r sh-4m sh2-4m s-4m v-4m v-2m ausholen schlag ring taumeln}"
eintragen() { echo "$(sha256sum "$1" | cut -d' ' -f1) $(stat -c %s "$1") $(basename "$1")" >> $M/models.sha256; }
for v in "$@"; do
  mkdir -p tmp/fotos/$v
  grep -v ' warden_r6.glb$' tmp/build/assets/models/models.sha256 > $M/models.sha256
  if [ -f "$Q/warden_$v.glb" ]; then cp "$Q/warden_$v.glb" $M/warden_r6.glb; else cp tmp/build/assets/models/warden_r6.glb $M/warden_r6.glb; fi
  eintragen $M/warden_r6.glb
  if [ -f "$Q/mark_$v.glb" ]; then cp "$Q/mark_$v.glb" $M/; else cp "$P/modelle/mark_$v.glb" $M/; fi
  eintragen $M/mark_$v.glb
  for view in $VIEWS; do
    rm -rf tmp/fotos/lauf; mkdir -p tmp/fotos/lauf
    T=0; [ $view = taumeln ] && T=1
    TAUMELN=$T MARK=$v timeout 90 nice -n 10 tmp/foto/out/Fotoprobe.exe --photo $view --hidden --window 854x480 --out "$(cygpath -w $PWD/tmp/fotos/lauf)" > tmp/fotos/$v/$view.txt 2>&1
    code=$?
    f=$(ls tmp/fotos/lauf/*.png 2>/dev/null | head -1)
    if [ -n "$f" ]; then mv "$f" tmp/fotos/$v/$view.png; else echo "FEHLT $v $view code $code"; fi
  done
  echo "fertig $v"
done
rm -rf tmp/fotos/lauf
