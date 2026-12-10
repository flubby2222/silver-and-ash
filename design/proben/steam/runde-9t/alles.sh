#!/bin/sh
# Runde 9t: Wind aus weichen Sinusboegen (verschieden steil, verschieden hoch), Richtung schwankt langsam, Mantel flattert am Saum.
# Grundlage: Runde 9s (alles.sh dort); Standbilder bleiben die von 9r. Urteil zu 9s (2026-12-10): "gleichmaessige Rechteckwelle".
# Aufruf: sh alles.sh jaeger.glb   (Jaeger von 9r: git show origin/main:assets/models/hunter.glb > hunter_1101.glb)
# Umgebung: STUFEN="mantel szene anim streifen" (Vorgabe alle), FORMATE=header (Vorgabe in 9t; main erst nach dem Urteil),
#   STAERKE=2.4 (m/s), TAKT=4 (s), BILDER=0:360:1 (jedes Bild: Flattern mit 2-4 Hz uebersteht kein Mischen ueber zwei Bilder)
#   Funken fliegen gleichmaessig wie in 9r (Urteil des Menschen 2026-12-10: "nicht an den Wind gebunden"). Wind nur fuer den Mantel:
#     BOEGEN=5 BOGEN_DAUER=1.4,4.6 (s) BOGEN_HOEHE=0.35,1.7 BOGEN_SCHIEF=0.3 BOGEN_GRUND=0.45 WELLEN=0.25 BOE_SEED=14
#     GIER=15 (Grad waagerecht, + = auf die Kamera zu) NICK=5 (Grad senkrecht) RICHTUNG_SEED=11
#   Flattern (tools/models/mantel_lib.py, flatter_beschleunigung): FL_A=10 (m/s^2 bei Grundwind) FL_HZ=2.2,4.2 FL_N=3 FL_SAUM=1.5
#     FL_BOE=1.5 (Exponent der Windstaerke: in Boeen mehr) FL_WELLE=0.2 FL_SENK=0.4 FL_SEED=3
# Stufen wie 9s: mantel (Durchdringungs-Check), szene (Delta je Bild), anim (funkenflug --delta, Funken ohne Wind-Schalter wie 9r), streifen (Vergleich 9s/9t + Windkurve)
BL="${BLENDER:-blender}"  # BLENDER=Pfad zu blender.exe, falls nicht im PATH
D="$(cd "$(dirname "$0")" && pwd -W)"  # Windows-Pfad, Blender versteht /d/... nicht
R="$D/../runde-9r"
V9S="$D/../runde-9s"
S="$D/../key-art-9"
T="$(cd "$D/../../../../tools/steam" && pwd -W)"
J="${1:?Pfad zum Jaeger angeben, etwa: git show origin/main:assets/models/hunter.glb > hunter_1101.glb}"
SCHLOSS="${SCHLOSS_GLB:-$S/modelle/schloss_g.glb}"
STUFEN="${STUFEN:-mantel szene anim streifen}"
FORMATE="${FORMATE:-header}"
ansicht() { case "$1" in header) echo kopf ;; main) echo breit ;; esac; }
if [ -z "$ANSICHTEN" ]; then for F in $FORMATE; do ANSICHTEN="$ANSICHTEN $(ansicht "$F")"; done; fi
STAERKE="${STAERKE:-2.4}"; TAKT="${TAKT:-4}"; BILDER="${BILDER:-0:360:1}"
WIND="--wind-art boegen --boegen ${BOEGEN:-5} --bogen-dauer ${BOGEN_DAUER:-1.4,4.6} --bogen-hoehe ${BOGEN_HOEHE:-0.35,1.7} \
 --bogen-schief ${BOGEN_SCHIEF:-0.3} --bogen-grund ${BOGEN_GRUND:-0.45} --wellen ${WELLEN:-0.25} --boe-seed ${BOE_SEED:-14} \
 --gier-grad ${GIER:-15} --nick-grad ${NICK:-5} --richtung-seed ${RICHTUNG_SEED:-11}"
DIAG="wind-art=boegen;boegen=${BOEGEN:-5};bogen-dauer=${BOGEN_DAUER:-1.4,4.6};bogen-hoehe=${BOGEN_HOEHE:-0.35,1.7};bogen-schief=${BOGEN_SCHIEF:-0.3}"
DIAG="$DIAG;bogen-grund=${BOGEN_GRUND:-0.45};wellen=${WELLEN:-0.25};boe-seed=${BOE_SEED:-14};gier-grad=${GIER:-15};nick-grad=${NICK:-5};richtung-seed=${RICHTUNG_SEED:-11}"
FLATTER="--flatter-a ${FL_A:-10} --flatter-hz ${FL_HZ:-2.2,4.2} --flatter-n ${FL_N:-3} --flatter-saum ${FL_SAUM:-1.5} \
 --flatter-boe ${FL_BOE:-1.5} --flatter-welle ${FL_WELLE:-0.2} --flatter-senkrecht ${FL_SENK:-0.4} --flatter-seed ${FL_SEED:-3}"
CACHE="${MANTEL_CACHE:-$D/mantel/cache}"
hat() { case " $STUFEN " in *" $1 "*) return 0 ;; *) return 1 ;; esac; }
mkdir -p "$D/mantel" "$D/delta" "$D/animation" "$D/vergleich"

if hat mantel; then
  "$BL" -b --python "$T/mantel_wind.py" -- "$J" "$D/mantel" --dauer 12 --takt "$TAKT" --staerke "$STAERKE" \
     --kamera-az 0.15 --jaeger-yaw -5 --spiegeln 1 --symmetrie alt $WIND $FLATTER --cache "$CACHE" --check-bilder "$D/mantel/treffer" 2>&1 \
     | grep -E "WIND|DURCHDRING|Treffer|ROT|GRUEN|MANTEL_WIND_FERTIG|Error|Traceback" || true
  "$BL" -b --python "$T/windkurve.py" -- $WIND --dauer 12 --png "$D/windkurve.png" --breite 1600 --hoehe 360 2>&1 | grep -E "PNG|Error" || true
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
       --aus "$D/animation" --name "$F" --tiefe "$TIEFE" --tiefe-ausschnitt "$AUS_T" --hfov "$HFOV" --delta "$D/delta/$A" \
       --anzahl 125 --form partikel --spur 0.6 --nahrest 0.6 --staerke 1.6 --dauer 12 --kmin 3 --neigung 12 2>&1 | grep -E "DELTA|WINDK|FERTIG|Error|Traceback"
  done
fi
if hat streifen; then
  for F in $FORMATE; do
    case "$F" in
      header) JA="600,100,260,330"; SK=2 ;;
      main)   JA="760,140,400,566"; SK=1 ;;
    esac
    # Jaeger vergroessert: 9s mit Boeen (fehlt fuer main: 9s rechnete nur den Header -> dann 9r ohne Wind), 9t, darunter die Windkurve
    VOR="$V9S/animation/$F.mp4"; [ -f "$VOR" ] || VOR="$R/animation/gross/$F.mp4"
    "$BL" -b --python "$T/streifen.py" -- "$D/vergleich/$F-jaeger.png" --videos "$VOR,$D/animation/$F.mp4" \
       --zeiten 0,1,2,3,4,5,6,7,8,9,10,11 --ausschnitt "$JA" --skala "$SK" --diagramm "$DIAG" --dauer 12 --diagramm-hoehe 300 2>&1 | grep -E "STREIFEN|Error|Traceback"
    "$BL" -b --python "$T/streifen.py" -- "$D/vergleich/$F.png" --videos "$VOR,$D/animation/$F.mp4" \
       --zeiten 0,2,4,6,8,10 --diagramm "$DIAG" --dauer 12 --diagramm-hoehe 260 2>&1 | grep -E "STREIFEN|Error|Traceback"
  done
fi
