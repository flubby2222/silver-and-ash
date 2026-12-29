"""Vergleichsblatt aus Foto-Laeufen: je Zeile eine Szene, je Spalte ein Stand. Nur ffmpeg, ganzzahlige Vergroesserung.

Aufruf:
  python tools/vergleichsblatt.py <aus.png> "Titel=<ordner>" ["Titel=<ordner>" ...] -- <szene>[+hud][@x:y:w:h:faktor] ...

Jeder <ordner> enthaelt je Szene einen Unterordner <szene>/ (so, wie `--photo <szene> --out <ordner>/<szene>` ihn anlegt).
"+hud" nimmt das Bild mit Anzeigen (<szene>-screen.png), "@..." einen Ausschnitt in Bildpunkten, hart vergroessert.
Beispiel:
  python tools/vergleichsblatt.py blatt.png "heute=.arbeit/a" "neu=.arbeit/b" -- rest-crossbow rest-crossbow@380:300:427:140:2
"""
import subprocess
import sys

FONT = "C\\:/Windows/Fonts/arialbd.ttf"


def size(path):
    out = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "stream=width,height", "-of", "csv=p=0", path],
                         check=True, capture_output=True, text=True).stdout
    return tuple(int(v) for v in out.strip().split(","))


def main(args):
    if "--" not in args or args.index("--") < 2 or args[-1] == "--":
        sys.exit(__doc__)
    cut = args.index("--")
    out, columns, scenes = args[0], [c.split("=", 1) for c in args[1:cut]], args[cut + 1:]
    cells = []
    for spec in scenes:
        name, _, crop = spec.partition("@")
        name, hud, _ = name.partition("+hud")
        shot = name + ("-screen" if hud else "") + ".png"
        crop = [int(v) for v in crop.split(":")] if crop else None
        for title, folder in columns:
            cells.append((title, name, f"{folder}/{name}/{shot}", crop))
    width = max(c[2] * c[4] if c else size(path)[0] for _, _, path, c in cells) + 4
    inputs, filters, rows = [], [], []
    for row in range(len(scenes)):
        labels = ""
        for col in range(len(columns)):
            k = row * len(columns) + col
            title, name, path, crop = cells[k]
            inputs += ["-i", path]
            chain = "format=rgb24"
            if crop:
                x, y, w, h, f = crop
                chain += f",crop={w}:{h}:{x}:{y},scale={w * f}:{h * f}:flags=neighbor"
                title += f"  ({f}x)"
            chain += (f",pad={width}:ih+28:(ow-iw)/2:28:color=0x606060,drawtext=fontfile='{FONT}'"
                      f":text='{title}  -  {name}':x=8:y=6:fontsize=18:fontcolor=white")
            filters.append(f"[{k}]{chain}[t{k}]")
            labels += f"[t{k}]"
        filters.append(labels + (f"hstack=inputs={len(columns)}" if len(columns) > 1 else "null") + f"[r{row}]")
        rows.append(f"[r{row}]")
    filters.append("".join(rows) + (f"vstack=inputs={len(rows)}" if len(rows) > 1 else "null") + "[o]")
    subprocess.run(["ffmpeg", "-v", "error", "-y", *inputs, "-filter_complex", ";".join(filters), "-map", "[o]",
                    "-frames:v", "1", out], check=True)
    print(out)


if __name__ == "__main__":
    main(sys.argv[1:])
