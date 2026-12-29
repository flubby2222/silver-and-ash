#!/usr/bin/env bash
# Filmt die Axt aus dem echten Spiel (verborgen), heute und neu mit derselben Axt und Faust, und baut Filme, Blatt und Messwerte.
# Aufruf (Git Bash): bash bauen.sh [<Arbeitsordner für Einzelbilder, Vorgabe: <wurzel>/.arbeit/lauf>]
#   [<Ausgabeordner, Vorgabe: Lieferordner>] [<Name der neuen Haltung in den Bildern, Vorgabe: neu>]
# Die Einzelbilder werden am Ende gelöscht; BILDER_BEHALTEN=1 lässt sie stehen.
# Braucht: den Probecode in src/ (dieser Branch), dotnet, ffmpeg, Blenders Python (BLENDER_PY, für die Messung).
set -euo pipefail
HIER="$(cd "$(dirname "$0")" && pwd -W 2>/dev/null || pwd)"
LIEFER="$(cd "$HIER/.." && pwd -W 2>/dev/null || pwd)"
WURZEL="$(cd "$LIEFER/../../../.." && pwd -W 2>/dev/null || pwd)"
LAUF="${1:-$WURZEL/.arbeit/lauf}"
AUSGABE="${2:-$LIEFER}"
NAME="${3:-neu}"
# Auch Zwischendateien bleiben im Arbeitsordner.
mkdir -p "$LAUF/tmp" "$AUSGABE"
export TMP="$LAUF/tmp" TEMP="$LAUF/tmp" TMPDIR="$LAUF/tmp"
PY="${BLENDER_PY:-/d/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe}"
SPIEL="$WURZEL/src/SilverAndAsh.Game/bin/Debug/net10.0"
SCHRIFT="fontfile='C\:/Windows/Fonts/arial.ttf':fontcolor=white:box=1:boxcolor=black@0.6"

mkdir -p "$LAUF"
dotnet build "$WURZEL/src/SilverAndAsh.Game" -c Debug --nologo -v q -nodeReuse:false -p:UseSharedCompilation=false
dotnet build "$HIER/foto/AxtSzenen.csproj" -p:CoreDll="$SPIEL/SilverAndAsh.Core.dll" -o "$LAUF/hook" --nologo -v q -nodeReuse:false -p:UseSharedCompilation=false \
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

# Filme: heute neben neu in der Zeichenauflösung 854x480, Echtzeit (dreimal hintereinander) und Zeitlupe (ein Viertel).
for szene in quick charged hit; do
    name=$([ $szene = quick ] && echo schlag || { [ $szene = charged ] && echo aufgeladen || echo treffer; })
    for tempo in echtzeit zeitlupe; do
        if [ $tempo = echtzeit ]; then schleife=2; faktor=1; else schleife=0; faktor=4; fi
        ffmpeg -v error -y \
            -stream_loop $schleife -framerate 60 -i "$LAUF/heute-$szene/axe-$szene/frame-%04d.png" \
            -stream_loop $schleife -framerate 60 -i "$LAUF/neu-$szene/axe-$szene/frame-%04d.png" \
            -filter_complex "[0]scale=854:480:flags=neighbor,drawtext=$SCHRIFT:text=heute:x=250:y=12:fontsize=20[a];[1]scale=854:480:flags=neighbor,drawtext=$SCHRIFT:text='$NAME':x=240:y=12:fontsize=20[b];[a][b]hstack,setpts=$faktor*PTS" \
            -r 60 -c:v libx264 -crf 20 -pix_fmt yuv420p -movflags +faststart "$AUSGABE/film-$name-$tempo.mp4"
    done
done

# Blätter: gleiche Ticks, je Block oben heute, darunter neu, vier Ticks breit. Ticks zählen ab dem ersten Bild des Schwungs.
blatt() { # <szene> <ausgabe> <acht Ticks relativ zum Schwungbeginn, oder absolut als a<bild>>
    local szene=$1 aus=$2; shift 2
    local beginn i=0 art t bild marke
    beginn=$(awk 'NR>1 && $2+0 < vor {print $1; exit} {vor=$2+0}' "$LAUF/neu-$szene.log")
    for t in "$@"; do
        for art in heute neu; do
            if [ "${t:0:1}" = a ]; then bild=${t:1}; marke="Bild $bild"; else bild=$((beginn + t)); marke="Tick $t"; fi
            ffmpeg -v error -y -i "$LAUF/$art-$szene/axe-$szene/frame-$(printf %04d "$bild").png" \
                -vf "scale=427:240,drawtext=$SCHRIFT:text='$([ $art = neu ] && echo "$NAME" || echo $art)  $marke':x=6:y=222:fontsize=15" "$LAUF/zelle-$art-$i.png"
        done
        i=$((i + 1))
    done
    local reihen=() block
    for block in 0 4; do
        for art in heute neu; do
            ffmpeg -v error -y -i "$LAUF/zelle-$art-$block.png" -i "$LAUF/zelle-$art-$((block + 1)).png" \
                -i "$LAUF/zelle-$art-$((block + 2)).png" -i "$LAUF/zelle-$art-$((block + 3)).png" \
                -filter_complex "hstack=inputs=4,pad=iw:ih+$([ $art = neu ] && echo 8 || echo 0):0:0:white" "$LAUF/reihe-$art-$block.png"
            reihen+=(-i "$LAUF/reihe-$art-$block.png")
        done
    done
    ffmpeg -v error -y "${reihen[@]}" -filter_complex "vstack=inputs=4" "$aus"
}
blatt quick "$AUSGABE/blatt-schlag.png" a10 2 5 9 12 17 24 31
# Aufgeladen trifft einen Ghoul: Ticks 9 bis 15 steht die Uhr (Treffer-Halt), deshalb dort nur eine Spalte.
blatt charged "$AUSGABE/blatt-aufgeladen.png" a60 a105 3 6 9 18 24 31

"$PY" -X utf8 -u -I "$HIER/messen.py" "$WURZEL" "$LAUF"/{heute,neu}-{quick,charged,hit}.log | tee "$AUSGABE/messwerte.txt"

# Ruhehaltung: Fotos der rest-*-Szenen (alt = Haltung aus #1064, neu = diese Runde) und die Regeln der Art Bible daran.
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
} | tee -a "$AUSGABE/messwerte.txt"
ffmpeg -v error -y -i "$LAUF/ruhe/alt/rest-axe.png" -i "$LAUF/ruhe/neu/rest-axe.png" \
    -filter_complex "[0]drawtext=$SCHRIFT:text=alt:x=380:y=12:fontsize=24[a];[1]drawtext=$SCHRIFT:text='$NAME':x=360:y=12:fontsize=24,pad=iw+8:ih:8:0:white[b];[a][b]hstack" \
    "$AUSGABE/ruhe-alt-neu.png"

if [ -z "${BILDER_BEHALTEN:-}" ]; then
    for szene in quick charged hit; do
        for art in heute neu; do rm -rf "${LAUF:?}/$art-$szene"; done
    done
    rm -rf "${LAUF:?}/ruhe" "${LAUF:?}/tmp" "$LAUF"/zelle-*.png "$LAUF"/reihe-*.png
fi
