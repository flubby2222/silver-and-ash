#!/bin/bash
# fotos.sh <heute a b c>; Umgebung VIEWS (Liste der Ansichten). Ausgabe tmp/fotos/<variante>/<ansicht>.png, nach aufbauen.py und dem Bau.
P="$(cd "$(dirname "$0")/.." && pwd)"
cd "$P/../../../.."
mkdir -p tmp/t
export TEMP="$(cygpath -w $PWD/tmp/t)" TMP="$(cygpath -w $PWD/tmp/t)" TMPDIR="$PWD/tmp/t"
M=tmp/foto/out/assets/models
cp tmp/build/assets/models/models.sha256 $M/models.sha256
for v in a b c; do
  cp "$P/modelle/mark_$v.glb" $M/
  echo "$(sha256sum $M/mark_$v.glb | cut -d' ' -f1) $(stat -c %s $M/mark_$v.glb) mark_$v.glb" >> $M/models.sha256
done
: "${VIEWS:=h-2m h-5m h-8m sh-4m s-4m v-4m ausholen schlag ring}"
for v in "$@"; do
  mkdir -p tmp/fotos/$v
  for view in $VIEWS; do
    rm -rf tmp/fotos/lauf; mkdir -p tmp/fotos/lauf
    m=$v; [ $v = heute ] && m=
    MARK=$m timeout 90 nice -n 10 tmp/foto/out/Fotoprobe.exe --photo $view --hidden --window 854x480 --out "$(cygpath -w $PWD/tmp/fotos/lauf)" > tmp/fotos/$v/$view.txt 2>&1
    code=$?
    f=$(ls tmp/fotos/lauf/*.png 2>/dev/null | head -1)
    if [ -n "$f" ]; then mv "$f" tmp/fotos/$v/$view.png; else echo "FEHLT $v $view code $code"; fi
  done
  echo "fertig $v"
done
rm -rf tmp/fotos/lauf
