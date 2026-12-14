#!/bin/sh
# Erzeugt Modelle und alle Bilder des Probestuecks. Aufruf aus dem Ordner dieses Skripts: sh bilder.sh
BL="D:/Program Files/Blender Foundation/Blender 5.3/blender.exe"
D="$PWD"
"$BL" --background --python "$D/jaeger.py" | grep DREIECKE
for p in erhoben gesenkt; do
 for v in hinten schraeg; do "$BL" --background --python buehne.py -- gegenlicht $p "$D/gegenlicht_${p}_$v.png" $v >/dev/null; done
 "$BL" --background --python buehne.py -- gegenlicht $p "$D/spielaufloesung_$p.png" hinten 854x480 >/dev/null
 for v in hinten schraeg seite vorn oben; do "$BL" --background --python buehne.py -- ansicht $p "$D/ansicht_${p}_$v.png" $v >/dev/null; done
 for w in spiel figur; do for v in seite schraeg; do "$BL" --background --python buehne.py -- vergleich $p "$D/zz_${w}_$v.png" $w $v >/dev/null; done; done
 "$BL" --background --python blatt.py -- "$D/vergleich_aermel_pistole_$p.png" 700 700 "$D/zz_spiel_seite.png" "$D/zz_figur_seite.png" "$D/zz_spiel_schraeg.png" "$D/zz_figur_schraeg.png" >/dev/null
 "$BL" --background --python buehne.py -- groesse $p "$D/groesse_$p.png" crypt_warden_rest.glb ghoul.glb >/dev/null
done
rm -f zz_*.png
