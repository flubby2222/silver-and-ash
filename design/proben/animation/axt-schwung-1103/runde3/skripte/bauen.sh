#!/usr/bin/env bash
# Runde 3: filmt den Schwung aus dem echten Spiel (verborgen), stellt ihn neben heute und Runde 2 und misst.
# Aufruf (Git Bash): bash bauen.sh [<Arbeitsordner, Vorgabe: <wurzel>/tmp/r3/lauf>]
# Die Einzelbilder werden am Ende gelöscht; BILDER_BEHALTEN=1 lässt sie stehen.
# Heute und Runde 2 kommen aus den Filmen in ../../runde2/ (links heute, rechts Runde 2, Bild n = Bild n der Szene).
# Braucht: den Probecode in src/ (dieser Branch), dotnet, ffmpeg, Blenders Python (BLENDER_PY, für die Messung).
set -euo pipefail
HIER="$(cd "$(dirname "$0")" && pwd -W 2>/dev/null || pwd)"
RUNDE="$(cd "$HIER/.." && pwd -W 2>/dev/null || pwd)"
LIEFER="$(cd "$RUNDE/.." && pwd -W 2>/dev/null || pwd)"
WURZEL="$(cd "$LIEFER/../../../.." && pwd -W 2>/dev/null || pwd)"
LAUF="${1:-$WURZEL/tmp/r3/lauf}"
R2="$LIEFER/runde2"
NAME="Runde 3"
mkdir -p "$LAUF/tmp"
export TMP="$LAUF/tmp" TEMP="$LAUF/tmp" TMPDIR="$LAUF/tmp"
PY="${BLENDER_PY:-/d/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe}"
SPIEL="$WURZEL/src/SilverAndAsh.Game/bin/Debug/net10.0"
SCHRIFT="fontfile='C\:/Windows/Fonts/arial.ttf':fontcolor=white:box=1:boxcolor=black@0.6"

dotnet build "$WURZEL/src/SilverAndAsh.Game" -c Debug --nologo -v q -nodeReuse:false -p:UseSharedCompilation=false
dotnet build "$LIEFER/skripte/foto/AxtSzenen.csproj" -p:CoreDll="$SPIEL/SilverAndAsh.Core.dll" -o "$LAUF/hook" --nologo -v q -nodeReuse:false -p:UseSharedCompilation=false \
    -p:BaseIntermediateOutputPath="$LAUF/hook-obj/"

export AXT_MODELL="$LIEFER/modell/axt_faust_probe.glb"
for szene in quick charged hit; do
    for art in heute neu; do
        rm -rf "${LAUF:?}/$art-$szene" "$LAUF/$art-$szene.log"
        AXT_SCHWUNG=$art AXT_LOG="$LAUF/$art-$szene.log" DOTNET_STARTUP_HOOKS="$LAUF/hook/AxtSzenen.dll" \
            "$SPIEL/SilverAndAsh.Game.exe" --clip "axe-$szene" --hidden --out "$LAUF/$art-$szene" > "$LAUF/$art-$szene.txt" 2>&1
        echo "$art $szene: $(ls "$LAUF/$art-$szene/axe-$szene" | wc -l) Bilder"
    done
done

# Filme: heute | Runde 2 | Runde 3 in 854x480 je Bild, Echtzeit (dreimal hintereinander) und Zeitlupe (ein Viertel).
szenenname() { [ "$1" = quick ] && echo schlag || { [ "$1" = charged ] && echo aufgeladen || echo treffer; }; }
for szene in quick charged hit; do
    name=$(szenenname $szene)
    for tempo in echtzeit zeitlupe; do
        if [ $tempo = echtzeit ]; then schleife=2; faktor=1; else schleife=0; faktor=4; fi
        ffmpeg -v error -y -i "$R2/film-$name-$tempo.mp4" \
            -stream_loop $schleife -framerate 60 -i "$LAUF/neu-$szene/axe-$szene/frame-%04d.png" \
            -filter_complex "[1]scale=854:480:flags=neighbor,drawtext=$SCHRIFT:text='$NAME':x=240:y=12:fontsize=20,pad=iw+6:ih:6:0:white,setpts=$faktor*PTS[b];[0][b]hstack" \
            -r 60 -c:v libx264 -crf 20 -pix_fmt yuv420p -movflags +faststart "$RUNDE/film-$name-$tempo.mp4"
    done
done

# Blätter: Spalten sind Ticks ab dem ersten Bild des Schwungs (a<n> = Bild n), Zeilen heute, Runde 2, Runde 3.
blatt() { # <szene> <ausgabe> <Ticks ...>
    local szene=$1 aus=$2; shift 2
    local beginn i=0 t bild marke name art schnitt
    name=$(szenenname "$szene")
    beginn=$(awk 'NR>1 && $2+0 < vor {print $1 - 1; exit} {vor=$2+0}' "$LAUF/neu-$szene.log")  # erstes Bild = Tick 1
    local heute=() alt=() neu=()
    for t in "$@"; do
        if [ "${t:0:1}" = a ]; then bild=${t:1}; marke="Bild $bild"; else bild=$((beginn + t)); marke="Tick $t"; fi
        for art in heute r2; do
            schnitt=$([ $art = heute ] && echo 0 || echo 854)
            ffmpeg -v error -y -i "$R2/film-$name-echtzeit.mp4" -frames:v 1 \
                -vf "select=eq(n\,$bild),crop=854:480:$schnitt:0,scale=427:240,drawtext=$SCHRIFT:text='$([ $art = heute ] && echo heute || echo Runde 2)  $marke':x=6:y=222:fontsize=15" "$LAUF/zelle-$art-$i.png"
        done
        ffmpeg -v error -y -i "$LAUF/neu-$szene/axe-$szene/frame-$(printf %04d "$bild").png" \
            -vf "scale=427:240,drawtext=$SCHRIFT:text='$NAME  $marke':x=6:y=222:fontsize=15" "$LAUF/zelle-neu-$i.png"
        heute+=(-i "$LAUF/zelle-heute-$i.png"); alt+=(-i "$LAUF/zelle-r2-$i.png"); neu+=(-i "$LAUF/zelle-neu-$i.png")
        i=$((i + 1))
    done
    ffmpeg -v error -y "${heute[@]}" -filter_complex "hstack=inputs=$i" "$LAUF/reihe-heute.png"
    ffmpeg -v error -y "${alt[@]}" -filter_complex "hstack=inputs=$i" "$LAUF/reihe-r2.png"
    ffmpeg -v error -y "${neu[@]}" -filter_complex "hstack=inputs=$i,pad=iw:ih+8:0:0:white" "$LAUF/reihe-neu.png"
    ffmpeg -v error -y -i "$LAUF/reihe-heute.png" -i "$LAUF/reihe-r2.png" -i "$LAUF/reihe-neu.png" \
        -filter_complex "[2]pad=iw:ih+8:0:8:white[n];[0][1][n]vstack=inputs=3" "$aus"
}
blatt quick "$RUNDE/blatt-schlag.png" 3 8 9 10 11 12 24
# Aufgeladen trifft einen Ghoul: ab Tick 9 steht die Uhr für 7 Ticks (Treffer-Halt).
blatt charged "$RUNDE/blatt-aufgeladen.png" a105 3 8 9 12 18 24

{
    "$PY" -X utf8 -u -I "$LIEFER/skripte/messen.py" "$WURZEL" "$LAUF"/{heute,neu}-{quick,charged,hit}.log
    echo "== Ticks 8 bis 12, Nachschlag und Pistole"
    "$PY" -X utf8 -u -I "$HIER/ticks.py" "$WURZEL" "$LAUF"/{heute,neu}-{quick,charged,hit}.log
} | tee "$RUNDE/messwerte.txt"

foto() { # <ziel> <szene> <ruhe-schlüssel oder leer>
    rm -rf "${LAUF:?}/ruhe/$1"
    AXT_KEYS="$3" DOTNET_STARTUP_HOOKS= "$SPIEL/SilverAndAsh.Game.exe" --photo "$2" --hidden --out "$LAUF/ruhe/$1" > "$LAUF/ruhe-$1.txt" 2>&1
}
mkdir -p "$LAUF/ruhe"
foto welt rest-world ""
foto neu rest-axe ""
foto neu-arm rest-sleeve-axe ""
foto alt rest-axe "rest=0,0,0,0,0,0,1"
foto alt-arm rest-sleeve-axe "rest=0,0,0,0,0,0,1"
{
    echo "== Ruhehaltung, Regeln der Art Bible (tools/waffenhaltung_pruefen.py am Spielfoto)"
    for art in alt neu; do
        python "$WURZEL/tools/waffenhaltung_pruefen.py" --welt "$LAUF/ruhe/welt/rest-world.png" \
            --foto "$LAUF/ruhe/$art/rest-axe.png" --referenz "$LAUF/ruhe/$art-arm/rest-sleeve-axe.png" \
            --name "Jagdaxt $art" || true
    done
} | tee -a "$RUNDE/messwerte.txt"
ffmpeg -v error -y -i "$R2/ruhe-alt-neu.png" -i "$LAUF/ruhe/neu/rest-axe.png" \
    -filter_complex "[1]drawtext=$SCHRIFT:text='$NAME':x=360:y=12:fontsize=24,pad=iw+8:ih:8:0:white[b];[0][b]hstack" \
    "$RUNDE/ruhe-alt-r2-r3.png"

if [ -z "${BILDER_BEHALTEN:-}" ]; then
    for szene in quick charged hit; do
        for art in heute neu; do rm -rf "${LAUF:?}/$art-$szene"; done
    done
    rm -rf "${LAUF:?}/ruhe" "$LAUF"/zelle-*.png "$LAUF"/reihe-*.png
fi
