#!/bin/sh
# Runde 10 (Issue #1447): Key-Art-Header mit dem ueberholten Jaeger (#1411). Ein Format zuerst: nur der Header.
# Komposition, Kamera, Licht, Schloss, Logo und Zuschnitt wie Runde 9r (Variante l9q); die Szene ist key-art-9/szene.py, Variante n10.
# Aufruf: sh alles.sh <arbeitsordner>     (grosser Zwischenkram: Modelle, Master-Bilder; nicht einchecken)
# Umgebung: BLENDER=<pfad>   STUFEN="jaeger render schnitt vergleich" (Vorgabe alle)   FASSUNGEN="a b" (Vorgabe beide)
#   Fassung a: der angenommene Jaeger, unveraendert.  Fassung b: dazu der wehende linke Mantelschoss von Runde 9r (nur in dieser Szene).
BL="${BLENDER:-blender}"
D="$(cd "$(dirname "$0")" && pwd)"
W="$(cd "$D/../../../.." && pwd)"
T="$W/tools/steam"
mkdir -p "${1:?Arbeitsordner angeben}"
A="$(cd "$1" && (pwd -W 2>/dev/null || pwd))"
STUFEN="${STUFEN:-jaeger render schnitt vergleich}"
FASSUNGEN="${FASSUNGEN:-a b}"
export BLENDER="$BL" SCHILD_CACHE="$A/schild-cache"
hat() { case " $STUFEN " in *" $1 "*) return 0 ;; *) return 1 ;; esac; }

# 1) Eingaben: Schloss G (#939), alter Jaeger (Stand Runde 9r), neuer Jaeger als Key-Art-Fassung (1024er Atlas)
[ -s "$A/schloss_g.glb" ] || git -C "$W" show origin/feat/schloss-key-art-939:design/proben/grafik/schloss-key-art/runde-6/modelle/schloss_g.glb > "$A/schloss_g.glb" || exit 1
[ -s "$A/alt_9r.glb" ] || git -C "$W" show fb4d31b5:assets/models/hunter.glb > "$A/alt_9r.glb" || exit 1
if hat jaeger; then
  # JAEGER_AUS und JAEGER_ATLAS sind Pflicht: ohne sie ueberschreibt das Skript das angenommene jaeger_1411.glb.
  JAEGER_AUFL=128,1024 JAEGER_AUS="$A/a.glb" JAEGER_ATLAS="$A/atlas" JAEGER_UV="$A/uv.png" \
    "$BL" -b --python "$W/design/proben/grafik/jaeger-1411/jaeger_1411.py" > "$A/jaeger.log" 2>&1 || exit 1
  for n in a a_keyart; do
    python "$W/tools/models/mantel_spiegeln.py" "$A/$n.glb" "$A/${n}_sp.glb" || exit 1
    "$BL" -b --python "$W/tools/models/mantel_ausweichen.py" -- "$A/${n}_sp.glb" "$A/${n}_fertig.glb" \
      --abstand 0.006 --radius 0.08 --glaetten 3 --bis-y 1.05 --lauf 10 >> "$A/jaeger.log" 2>&1 || exit 1
  done
fi

# 2) Master der Kopf-Ansicht (3840 x 1240, 40 Proben), je Fassung etwa 8 bis 12 Minuten
export SCHLOSS_GLB="$A/schloss_g.glb"
if hat render; then
  for f in $FASSUNGEN; do
    if [ "$f" = b ]; then X="--schoss $A/alt_9r.glb"; else X=""; fi
    JAEGER_GLB="$A/a_keyart_fertig.glb" sh "$D/../key-art-9/rendern.sh" n10 kopf 3840 40 "$A/master-$f" $X
  done
  # Vergleichsmaster mit dem alten Jaeger (Szene wie Runde 9r), nur wenn er fehlt
  [ -s "$A/alt-master/key-art-kopf.png" ] || JAEGER_GLB="$A/alt_9r.glb" sh "$D/../key-art-9/rendern.sh" n9q kopf 3840 40 "$A/alt-master"
fi

# 3) Header schneiden, Logo wie Runde 9r (nur Schriftzug, Silber, so gross wie moeglich)
if hat schnitt; then
  for f in $FASSUNGEN; do
    "$BL" -b --python "$T/zuschnitt.py" -- --dir "$A/master-$f" --tabelle "$D/../logo-final/ausschnitte-final.json" --variante l9q \
      --aus "$A/schnitt-$f" --logo-stil B_L1B4 --logo-modul schild --nur-schrift --metall silber --schrift-faktor 2.4 --nur header \
      > "$A/schnitt-$f.log" 2>&1 || exit 1
    cp "$A/schnitt-$f/header.png" "$D/header-$f.png"
    cp "$A/schnitt-$f/pruefung.txt" "$D/pruefung-$f.txt"
  done
fi

# 4) Vergleich alt|neu in Originalgroesse und Ausschnitt Kopf / beide Haende aus den Mastern (alt, a, b)
if hat vergleich; then
  for f in $FASSUNGEN; do
    "$BL" -b --python "$T/vergleich.py" -- nebeneinander "$W/store/steam/header_capsule.png" "$D/header-$f.png" "$D/vergleich-alt-neu-$f.png" > /dev/null 2>&1 || exit 1
  done
  M="$A/alt-master/key-art-kopf.png"
  for f in $FASSUNGEN; do M="$M,$A/master-$f/key-art-kopf.png"; done
  "$BL" -b --python "$T/ausschnitt_reihe.py" -- "$D/kopf-und-haende.png" --bilder "$M" \
    --kasten 2680,370,2950,550 --kasten 2690,700,2860,900 --kasten 2960,380,3140,600 --faktor 3 > /dev/null 2>&1 || exit 1
  "$BL" -b --python "$T/ausschnitt_reihe.py" -- "$D/figur.png" --bilder "$M" --kasten 2600,270,3180,1240 --faktor 1 > /dev/null 2>&1 || exit 1
fi
echo "ALLES FERTIG"
