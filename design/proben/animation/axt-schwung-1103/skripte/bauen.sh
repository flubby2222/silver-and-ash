#!/usr/bin/env bash
# Filmt die Axt aus dem echten Spiel (verborgen), heute und neu mit derselben Axt und Faust, und baut Filme, Blatt und Messwerte.
# Aufruf (Git Bash): bash bauen.sh [<Arbeitsordner für Einzelbilder, Vorgabe: <wurzel>/.arbeit/lauf>]
# Braucht: den Probecode in src/ (dieser Branch), dotnet, ffmpeg, Blenders Python (BLENDER_PY, für die Messung).
set -euo pipefail
HIER="$(cd "$(dirname "$0")" && pwd -W 2>/dev/null || pwd)"
LIEFER="$(cd "$HIER/.." && pwd -W 2>/dev/null || pwd)"
WURZEL="$(cd "$LIEFER/../../../.." && pwd -W 2>/dev/null || pwd)"
LAUF="${1:-$WURZEL/.arbeit/lauf}"
PY="${BLENDER_PY:-/d/Program Files/Blender Foundation/Blender 5.3/5.3/python/bin/python.exe}"
SPIEL="$WURZEL/src/SilverAndAsh.Game/bin/Debug/net10.0"
SCHRIFT="fontfile='C\:/Windows/Fonts/arial.ttf':fontcolor=white:box=1:boxcolor=black@0.6"

mkdir -p "$LAUF"
dotnet build "$WURZEL/src/SilverAndAsh.Game" -c Debug --nologo -v q
dotnet build "$HIER/foto/AxtSzenen.csproj" -p:CoreDll="$SPIEL/SilverAndAsh.Core.dll" -o "$LAUF/hook" --nologo -v q \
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
            -filter_complex "[0]scale=854:480:flags=neighbor,drawtext=$SCHRIFT:text=heute:x=250:y=12:fontsize=20[a];[1]scale=854:480:flags=neighbor,drawtext=$SCHRIFT:text=neu:x=260:y=12:fontsize=20[b];[a][b]hstack,setpts=$faktor*PTS" \
            -r 60 -c:v libx264 -crf 20 -pix_fmt yuv420p -movflags +faststart "$LIEFER/film-$name-$tempo.mp4"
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
                -vf "scale=427:240,drawtext=$SCHRIFT:text='$art  $marke':x=6:y=222:fontsize=15" "$LAUF/zelle-$art-$i.png"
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
blatt quick "$LIEFER/blatt-schlag.png" a10 2 5 9 12 17 24 31
# Aufgeladen trifft einen Ghoul: Ticks 9 bis 15 steht die Uhr (Treffer-Halt), deshalb dort nur eine Spalte.
blatt charged "$LIEFER/blatt-aufgeladen.png" a60 a105 3 6 9 18 24 31

"$PY" -X utf8 -u -I "$HIER/messen.py" "$WURZEL" "$LAUF"/{heute,neu}-{quick,charged,hit}.log | tee "$LIEFER/messwerte.txt"
