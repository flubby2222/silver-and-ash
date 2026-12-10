#!/bin/sh
# Runde 9s: der Mantel des Jaegers bewegt sich im selben Wind wie die Funken. Standbilder bleiben die von 9r (unveraendert).
# Aufruf: sh alles.sh jaeger.glb   (der Jaeger von 9r = assets/models/hunter.glb auf main nach PR #1101,
#   md5 0fdb4522...; ausgeleitet mit  git show origin/main:assets/models/hunter.glb > hunter_1101.glb)
# Umgebung: STUFEN="mantel szene anim streifen" (Vorgabe alle), ANSICHTEN="kopf breit", STAERKE=2.4 (m/s), TAKT=4 (s)
#   Boeen (tools/steam/windkurve.py, gleich fuer Mantel und Funken): BOE_S=0.8 (Schwankung), BOE_HZ=0.25, BOE_SEED=5, BOE_FORM=1.6
#   BILDER=0:360:2 (gerenderte Mantelbilder; dazwischen mischt funkenflug linear)
#   FORMATE="header main" (Vorgabe beide). FORMATE=header rechnet nur den Header (Szene nur Ansicht kopf, anim und
#   streifen nur header). Regel seit 2026-12-10: erst ein Format rechnen, Urteil abwarten, dann die uebrigen.
# Erste Fassung mit gleichmaessigem Wind (BOE_S=0) liegt in gleichmaessig/ (vom Menschen als zu steif beurteilt).
# Stufen:
#   mantel   tools/steam/mantel_wind.py: Mantelsaum (tools/models/mantel_lib.py) 12 s als Schleife im Funkenwind, harter Durchdringungs-Check
#   szene    tools/steam/mantel_szene.py: Key-Art-Szene n9qh je Ansicht mit 1920 px Breite, je Bild nur das Mantelfenster neu, Delta gegen Ruhe
#   anim     tools/steam/funkenflug.py mit --delta: Funkenflug wie 9r (gleiche Parameter) ueber dem bewegten Hintergrund
#   streifen tools/steam/streifen.py: Vorher (9r) oben, Nachher (9s) unten, ganzes Bild und Jaeger vergroessert
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd -W)"  # Windows-Pfad, Blender versteht /d/... nicht
R="$D/../runde-9r"
S="$D/../key-art-9"
T="$(cd "$D/../../../../tools/steam" && pwd -W)"
J="${1:?Pfad zum Jaeger angeben, etwa: git show origin/main:assets/models/hunter.glb > hunter_1101.glb}"
SCHLOSS="${SCHLOSS_GLB:-$S/modelle/schloss_g.glb}"
STUFEN="${STUFEN:-mantel szene anim streifen}"
FORMATE="${FORMATE:-header main}"
ansicht() { case "$1" in header) echo kopf ;; main) echo breit ;; esac; }
if [ -z "$ANSICHTEN" ]; then for F in $FORMATE; do ANSICHTEN="$ANSICHTEN $(ansicht "$F")"; done; fi
STAERKE="${STAERKE:-2.4}"; TAKT="${TAKT:-4}"; BILDER="${BILDER:-0:360:2}"
BOE="--boe-schwankung ${BOE_S:-0.8} --boe-hz ${BOE_HZ:-0.25} --boe-seed ${BOE_SEED:-5} --boe-form ${BOE_FORM:-1.6}"
CACHE="${MANTEL_CACHE:-$D/mantel/cache}"
hat() { case " $STUFEN " in *" $1 "*) return 0 ;; *) return 1 ;; esac; }
mkdir -p "$D/mantel" "$D/delta" "$D/animation" "$D/vergleich-9r-9s"

if hat mantel; then
  # Windrichtung: Bild-links der Kamera (Mittel aus kopf 1,1 Grad und breit -0,8 Grad), Jaeger-Drehung -5 Grad, gespiegelt (wie n9qh)
  "$BL" -b --python "$T/mantel_wind.py" -- "$J" "$D/mantel" --dauer 12 --takt "$TAKT" --staerke "$STAERKE" \
     --kamera-az 0.15 --jaeger-yaw -5 --spiegeln 1 --symmetrie alt $BOE --cache "$CACHE" --check-bilder "$D/mantel/treffer" 2>&1 \
     | grep -E "WIND|DURCHDRING|Treffer|ROT|GRUEN|MANTEL_WIND_FERTIG|Error|Traceback" || true
fi
if hat szene; then
  for A in $ANSICHTEN; do
    MANTEL_BILDER="$BILDER" MANTEL_NPY="$D/mantel/mantel_funkenwind.npy" MANTEL_RUHE="$D/mantel/mantel_ruhe.npy" MANTEL_AUS="$D/delta" TEMP="$D/delta/tmp-$A" \
    "$BL" -b --python "$T/mantel_szene.py" -- --szene "$S/szene.py" --variante n9qh --ansichten "$A" --breite 1920 --samples 40 \
       --aus "$D/delta/tmp-$A" --jaeger "$J" --schloss "$SCHLOSS" 2>&1 | grep -E "MANTEL|Fertig|Error|Traceback|rror"
  done
fi
if hat anim; then
  for F in $FORMATE; do
    case "$F" in
      header) A=kopf; TIEFE="$R/tiefe-j/tiefe-kopf.exr"; AUS_T="653,0,2650,1238"; HFOV=80 ;;
      main)   A=breit; TIEFE="$R/tiefe-o/tiefe-breit.exr"; AUS_T="38,0,3763,2157"; HFOV=58 ;;
    esac
    "$BL" -b --python "$T/funkenflug.py" -- --hintergrund "$R/standbild/ohne/$F.png" --mit-logo "$R/standbild/gross/$F.png" \
       --aus "$D/animation" --name "$F" --tiefe "$TIEFE" --tiefe-ausschnitt "$AUS_T" --hfov "$HFOV" --delta "$D/delta/$A" $BOE \
       --anzahl 125 --form partikel --spur 0.6 --nahrest 0.6 --staerke 1.6 --dauer 12 --kmin 3 --neigung 12 2>&1 | grep -E "DELTA|FERTIG|Error|Traceback"
  done
fi
if hat streifen; then
  # Formattabelle: Jaeger-Ausschnitt (x,y,b,h im Format) und Vergroesserung
  for F in $FORMATE; do
    case "$F" in
      header) JA="600,100,260,330"; SK=2 ;;
      main)   JA="760,140,400,566"; SK=1 ;;
    esac
    "$BL" -b --python "$T/streifen.py" -- "$D/vergleich-9r-9s/$F.png" --videos "$R/animation/gross/$F.mp4,$D/animation/$F.mp4"        --zeiten 0,2,4,6,8,10 2>&1 | grep -E "STREIFEN|Error|Traceback"
    # Jaeger vergroessert: 9r, (gleichmaessiger Wind, falls vorhanden), 9s mit Boeen
    V="$R/animation/gross/$F.mp4"
    [ -f "$D/gleichmaessig/animation/$F.mp4" ] && V="$V,$D/gleichmaessig/animation/$F.mp4"
    "$BL" -b --python "$T/streifen.py" -- "$D/vergleich-9r-9s/$F-jaeger.png" --videos "$V,$D/animation/$F.mp4"        --zeiten 0,1,2,3,4,5,6,7,8,9,10,11 --ausschnitt "$JA" --skala "$SK" 2>&1 | grep -E "STREIFEN|Error|Traceback"
  done
fi
