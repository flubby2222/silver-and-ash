"""Vergleichsblatt aus Spielfotos: je Zeile eine Szene, je Spalte ein Stand, mit Beschriftung (ffmpeg).

Aufruf: python blatt.py <aus.png> <fotos> <stand=Titel>,... <szene=Titel[@x:y:w:h]> ...
  "szene!" nimmt das Bild mit Oberflaeche (<szene>-screen.png).
  <fotos>/<stand>/<szene>/<szene>.png; ohne Ausschnitt das ganze Bild (854 x 480).
  "faust-/rest-axe" sucht die Szene unter faust-<stand> (Vorsatz fuer eine ganze Zeile).
"""
import subprocess
import sys

SCHRIFT = "C\\:/Windows/Fonts/arial.ttf"
KOPF, FUSS = 34, 26


def main():
    aus, fotos, staende, *szenen = sys.argv[1:]
    staende = [s.split("=") for s in staende.split(",")]
    ein, flt, zeilen, n = [], [], [], 0
    for r, sz in enumerate(szenen):
        name, titel = sz.split("=")
        titel, _, c = titel.partition("@")
        x, y, w, h = map(int, c.split(":")) if c else (0, 0, 854, 480)
        vorsatz, _, name = name.rpartition("/")
        datei = name.rstrip("!") + ("-screen" if name.endswith("!") else "")
        name, teile = name.rstrip("!"), []
        for stand, st in staende:
            ein += ["-i", f"{fotos}/{vorsatz}{stand}/{name}/{datei}.png"]
            flt.append(f"[{n}]crop={w}:{h}:{x}:{y},scale=854:-2:flags=neighbor,pad=iw+6:ih+{FUSS}:3:{FUSS}:0x16141c,"
                       f"drawtext=fontfile='{SCHRIFT}':text='{st} - {titel}':fontsize=18:fontcolor=0xd8d4cc:x=8:y=4[c{n}]")
            teile.append(f"[c{n}]")
            n += 1
        flt.append("".join(teile) + (f"hstack={len(teile)}" if len(teile) > 1 else "null") + f"[z{r}]")
        zeilen.append(f"[z{r}]")
    flt.append("".join(zeilen) + (f"vstack={len(zeilen)}" if len(zeilen) > 1 else "null"))
    subprocess.run(["ffmpeg", "-v", "error", "-y", *ein, "-filter_complex", ";".join(flt), aus], check=True)


if __name__ == "__main__":
    main()
