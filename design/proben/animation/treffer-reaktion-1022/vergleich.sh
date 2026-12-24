#!/bin/sh
# Baut aus den Bildfolgen von film.sh die Vergleichsfilme. Aufruf im Wurzelordner:
#   sh design/proben/animation/treffer-reaktion-1022/vergleich.sh <Bildordner> <Zielordner> [taumeln_b.mp4]
# taumeln_b.mp4: origin/chore/taumeln-probe-1089:design/proben/animation/taumeln-1089/ergebnis/ghul_b_spieler.mp4
set -e
IN="$1"; OUT="$2"; TAUMEL="$3"; TMP="$IN/_teile"; mkdir -p "$TMP" "$OUT"
FONT='C\:/Windows/Fonts/consolab.ttf'
SPALTE_W=480; SPALTE_H=420

text() { printf "drawtext=fontfile='%s':text='%s':fontcolor=white:fontsize=20:box=1:boxcolor=black@0.6:boxborderw=5:x=8:y=8" "$FONT" "$1"; }

# Ein Ausschnitt, auf Spaltengröße gebracht (ohne Weichzeichnen) und beschriftet.
spalte() { printf "[%s:v]crop=%s,scale=%s:%s:flags=neighbor,%s,pad=iw+4:ih:0:0:color=white[p%s];" "$1" "$2" "$SPALTE_W" "$SPALTE_H" "$(text "$3")" "$1"; }

fuss() { printf "pad=iw:ih+36:0:0:color=black,drawtext=fontfile='%s':text='%s':fontcolor=white:fontsize=20:x=10:y=h-27,setpts=%s*PTS,fps=60,format=yuv420p[v]" "$FONT" "$1" "$2"; }

bau() { # datei, filter, eingaben...
  ziel="$1"; f="$2"; shift 2
  ffmpeg -nostdin -loglevel error -y "$@" -filter_complex "$f" -map '[v]' -c:v libx264 -crf 27 -preset slow "$ziel"
}

bild() { printf '%s/%s-%s/%s/frame-%%04d.png' "$IN" "$1" "$2" "$2"; }

# Drei Spalten heute | A | B. $1 Liste, $2 Szene, $3 Ausschnitt, $4 Titel, $5 Tempo (1|4), $6 Kürzel für A, $7 Kürzel für B
drei() {
  n=$(($(cat "$TMP/zaehler") + 1)); echo $n >"$TMP/zaehler"
  a="${6:-a}"; b="${7:-b}"
  if [ "$5" = 4 ]; then tempo="Zeitlupe 1/4"; else tempo="Echtzeit"; fi
  f="$(spalte 0 "$3" heute)$(spalte 1 "$3" A)$(spalte 2 "$3" B)[p0][p1][p2]hstack=3,$(fuss "$4 - $tempo" "$5")"
  bau "$TMP/$n.mp4" "$f" -framerate 60 -i "$(bild heute "$2")" -framerate 60 -i "$(bild "$a" "$2")" -framerate 60 -i "$(bild "$b" "$2")"
  echo "file '$n.mp4'" >>"$TMP/$1.txt"
  if [ "$5" = 1 ]; then echo "file '$n.mp4'" >>"$TMP/$1.txt"; fi
}

kette() { ffmpeg -nostdin -loglevel error -y -f concat -safe 0 -i "$TMP/$1.txt" -c copy -movflags +faststart "$OUT/$1.mp4"; }

rm -f "$TMP"/*.txt; echo 100 >"$TMP/zaehler"
G38='360:315:460:215'; GNAH='480:420:400:170'; GWEIT='480:420:400:170'
F4='360:315:460:150'; FNAH='480:420:400:100'

# Ghul
for t in 1 4; do
  drei ghul treffer-ghul-vorn "$G38" "Ghul lauert, Pistole von vorn" $t
  drei ghul treffer-ghul-seite "$G38" "Treffer von der Seite (dreht sich zum Angreifer)" $t
  drei ghul treffer-ghul-hinten "$G38" "Treffer von hinten (dreht sich zum Angreifer)" $t
  drei ghul treffer-ghul-keule "$GNAH" "Keule - die Pose wartet auf den Hieb, Hit-Stop" $t
  drei ghul treffer-ghul-serie "$GNAH" "drei Treffer in 34 Ticks - Pistole, Klinge, Klinge" $t
done
for t in 1 4; do
  drei ghul treffer-ghul-kriechen "$GWEIT" "Treffer im Kriechen - der Gang laeuft darunter weiter" $t
done
kette ghul

# Fledermaus (heute kennt keine Richtung, deshalb steht heute bei Seite und hinten wie von vorn)
for t in 1 4; do
  drei fledermaus treffer-fledermaus "$F4" "Fledermaus, Pistole von vorn" $t
  # Seite und hinten: die Fledermaus blickt immer zum Spieler; der Angreifer ist hier nur angenommen.
  for richtung in seite hinten; do
    if [ "$richtung" = seite ]; then wort="Stoss von der Seite"; else wort="Stoss von hinten"; fi
    n=$(($(cat "$TMP/zaehler") + 1)); echo $n >"$TMP/zaehler"
    if [ "$t" = 4 ]; then tempo="Zeitlupe 1/4"; else tempo="Echtzeit"; fi
    f="$(spalte 0 "$F4" heute)$(spalte 1 "$F4" A)$(spalte 2 "$F4" B)[p0][p1][p2]hstack=3,$(fuss "Angreifer nur angenommen, $wort - $tempo" $t)"
    bau "$TMP/$n.mp4" "$f" -framerate 60 -i "$(bild heute treffer-fledermaus)" \
      -framerate 60 -i "$IN/a-$richtung-treffer-fledermaus/treffer-fledermaus/frame-%04d.png" \
      -framerate 60 -i "$IN/b-$richtung-treffer-fledermaus/treffer-fledermaus/frame-%04d.png"
    echo "file '$n.mp4'" >>"$TMP/fledermaus.txt"
    if [ "$t" = 1 ]; then echo "file '$n.mp4'" >>"$TMP/fledermaus.txt"; fi
  done
  drei fledermaus treffer-fledermaus-keule "$FNAH" "Keule - Pose beim Auftreffen" $t
  drei fledermaus treffer-fledermaus-serie "$FNAH" "drei Treffer in 34 Ticks" $t
done
kette fledermaus

# Nebeneinander: Treffer A | Treffer B | Taumeln B | Stun | eigener Angriff (Ghul), Treffer A | B | Kreischen (Fledermaus)
for t in 1 4; do
  n=$(($(cat "$TMP/zaehler") + 1)); echo $n >"$TMP/zaehler"
  if [ "$t" = 4 ]; then tempo="Zeitlupe 1/4"; else tempo="Echtzeit"; fi
  SPALTE_W=340; SPALTE_H=300
  f="$(spalte 0 "$G38" "Treffer A")$(spalte 1 "$G38" "Treffer B")[2:v]crop=260:230:275:200,scale=$SPALTE_W:$SPALTE_H:flags=neighbor,$(text "Taumeln B (andere Darstellung)"),pad=iw+4:ih:0:0:color=white,tpad=stop_mode=clone:stop_duration=2[p2];$(spalte 3 "$G38" "Stun")$(spalte 4 "$GNAH" "eigener Angriff")[p0][p1][p2][p3][p4]hstack=5:shortest=1,$(fuss "Ghul - $tempo" $t)"
  bau "$TMP/$n.mp4" "$f" -framerate 60 -i "$(bild a treffer-ghul-vorn)" -framerate 60 -i "$(bild b treffer-ghul-vorn)" \
    -ss 0.2 -t 0.9 -i "$TAUMEL" -framerate 60 -i "$(bild heute treffer-vg-ghul-stun)" -framerate 60 -i "$(bild heute treffer-vg-ghul-angriff)"
  echo "file '$n.mp4'" >>"$TMP/unterscheiden-ghul.txt"
  if [ "$t" = 1 ]; then echo "file '$n.mp4'" >>"$TMP/unterscheiden-ghul.txt"; fi
  n=$(($(cat "$TMP/zaehler") + 1)); echo $n >"$TMP/zaehler"
  SPALTE_W=480; SPALTE_H=420
  f="$(spalte 0 "$F4" "Treffer A")$(spalte 1 "$F4" "Treffer B")$(spalte 2 "$F4" "Kreischen vor dem Sturzflug")[p0][p1][p2]hstack=3:shortest=1,$(fuss "Fledermaus - $tempo" $t)"
  bau "$TMP/$n.mp4" "$f" -framerate 60 -i "$(bild a treffer-fledermaus)" -framerate 60 -i "$(bild b treffer-fledermaus)" \
    -framerate 60 -i "$(bild heute treffer-vg-fledermaus-kreischen)"
  echo "file '$n.mp4'" >>"$TMP/unterscheiden-fledermaus.txt"
  if [ "$t" = 1 ]; then echo "file '$n.mp4'" >>"$TMP/unterscheiden-fledermaus.txt"; fi
done
kette unterscheiden-ghul
kette unterscheiden-fledermaus
ls -l "$OUT"/*.mp4
rm -rf "$TMP"
