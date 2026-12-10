#!/bin/sh
# Alles neu bauen, wenn der Jaeger getauscht ist (Mantel, #1074) - Standard: Fassung B (nur Schriftzug), Silber, so gross wie moeglich (Obergrenze K=2.4).
# Aufruf: sh alles.sh <jaeger.glb>        (Jaeger von main: git show origin/main:assets/models/hunter.glb > hunter.glb)
# Umgebung:
#   FASSUNG=b|a|c   b nur Schriftzug (Vorgabe), a Schild, c ohne Logo      METALL=silber|gold      K=1.35 (Schrift-Faktor)
#   STUFEN="render tiefe schnitt anim kapseln"   (Vorgabe alle; z. B. STUFEN="schnitt anim" ohne neues Rendering)
#   ANIM_FORMATE="header main"                    TROCKEN=1  nur die Schritte ausgeben und Eingaben pruefen, nichts rechnen
# Stufen: render = n9h (kopf, breit; ohne Asche) und n9g (kopf, breit, kapsel, lib; mit Asche), je ca. 13 min; tiefe = Tiefenkarten fuer die Animation;
#         schnitt = Standbilder mit und ohne Logo (Header, Main); anim = Funkenflug; kapseln = alle Formate als Standbild.
D="$(cd "$(dirname "$0")" && pwd)"
S="$D/../key-art-9"
T="$D/../../../../tools/steam"
J="${1:?Pfad zum Jaeger angeben, etwa: git show origin/main:assets/models/hunter.glb > hunter.glb}"
STUFEN="${STUFEN:-render tiefe schnitt anim kapseln}"
ANIM_FORMATE="${ANIM_FORMATE:-header main}"
export JAEGER_GLB="$J" FASSUNG="${FASSUNG:-b}" METALL="${METALL:-silber}" K="${K:-2.4}"
mkdir -p "$D/tiefe-j" "$D/tiefe-o"
fehler=0
pruefe() { [ -e "$1" ] || { echo "  FEHLT: $1"; fehler=1; }; }
schritt() {
  b="$1"; shift
  echo "[$b] $*"
  if [ -n "$TROCKEN" ]; then return 0; fi
  "$@"
}
hat() { case " $STUFEN " in *" $1 "*) return 0 ;; *) return 1 ;; esac; }
echo "Jaeger: $J  Fassung $FASSUNG  Metall $METALL  Faktor $K  Stufen: $STUFEN"
pruefe "$J"; pruefe "$S/szene.py"; pruefe "$S/rendern.sh"
if hat render; then
  schritt "n9h" sh "$S/rendern.sh" n9qh kopf,breit 3840 40 "$D/master-h"
  schritt "n9g" sh "$S/rendern.sh" n9q kopf,breit,kapsel,lib 3840 40 "$D/master-g"
fi
if hat tiefe; then
  pruefe "$T/tiefenkarte.sh"
  schritt "tiefe kopf" sh "$T/tiefenkarte.sh" n9qh kopf "$D/tiefe-j" 3840 "$J"
  schritt "tiefe breit" sh "$T/tiefenkarte.sh" n9qh breit "$D/tiefe-o" 3840 "$J"
fi
if hat schnitt; then
  pruefe "$D/master-h/key-art-kopf.png"; pruefe "$D/master-h/maske-breit.png"
  schritt "ohne" sh "$D/schnitt.sh" ohne
  if [ "$FASSUNG" != "c" ]; then schritt "standbild" sh "$D/schnitt.sh" standbild; fi
fi
if hat anim; then
  pruefe "$D/tiefe-j/tiefe-kopf.exr"; pruefe "$D/tiefe-o/tiefe-breit.exr"; pruefe "$T/funkenflug.py"
  for F in $ANIM_FORMATE; do schritt "anim $F" sh "$D/animieren.sh" "$F"; done
fi
if hat kapseln; then
  pruefe "$D/master-g/key-art-kapsel.png"; pruefe "$D/master-g/maske-lib.png"
  schritt "kapseln" sh "$D/schnitt.sh" kapseln
fi
if [ "$fehler" = 1 ]; then echo "Eingaben fehlen"; exit 1; fi
echo "ALLES FERTIG"
