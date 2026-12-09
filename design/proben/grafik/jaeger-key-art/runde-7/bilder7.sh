#!/bin/sh
# Runde 3: erzeugt Modell und Bilder. Aufruf aus diesem Ordner: sh bilder2.sh [kurz]
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
D="$PWD"
"$BL" --background --python "$D/jaeger7.py" | grep DREIECKE
for v in hinten schraeg; do "$BL" --background --python buehne7.py -- gegenlicht erhoben "$D/gegenlicht_$v.png" $v >/dev/null 2>&1; done
HUT_NAH=1 "$BL" --background --python buehne7.py -- gegenlicht erhoben "$D/hut_nah.png" schraeg >/dev/null 2>&1
for v in hinten schraeg; do "$BL" --background --python buehne7.py -- silhouette erhoben "$D/silhouette_$v.png" $v >/dev/null 2>&1; done
[ "$1" = "kurz" ] && exit 0
"$BL" --background --python buehne7.py -- gegenlicht erhoben "$D/spielaufloesung.png" hinten 854x480 >/dev/null 2>&1
for v in hinten schraeg seite vorn oben; do "$BL" --background --python buehne7.py -- ansicht erhoben "$D/ansicht_$v.png" $v >/dev/null 2>&1; done
JAEGER_BEIDE=1 "$BL" --background --python buehne7.py -- gegenlicht erhoben "$D/runde6_7.png" hinten >/dev/null 2>&1
JAEGER_BEIDE=1 "$BL" --background --python buehne7.py -- gegenlicht erhoben "$D/runde6_7_schraeg.png" schraeg >/dev/null 2>&1
for w in spiel figur; do for v in seite schraeg; do "$BL" --background --python buehne7.py -- vergleich erhoben "$D/zz_${w}_$v.png" $w $v >/dev/null 2>&1; done; done
"$BL" --background --python blatt.py -- "$D/vergleich_aermel_pistole.png" 700 700 "$D/zz_spiel_seite.png" "$D/zz_figur_seite.png" "$D/zz_spiel_schraeg.png" "$D/zz_figur_schraeg.png" >/dev/null 2>&1
"$BL" --background --python buehne7.py -- groesse erhoben "$D/groesse.png" crypt_warden_rest.glb ghoul.glb >/dev/null 2>&1
rm -f zz_*.png
