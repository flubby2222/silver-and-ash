"""Vergleichsblatt: je Zeile dieselbe Szene, links main, rechts neu. Nur ffmpeg, ganzzahlige Vergroesserung.
Aufruf: python blatt.py <aus.png> <ordner-main> <ordner-neu> szene[+hud][@x:y:w:h:faktor] ...
"+hud" nimmt das Bild mit Anzeigen (<szene>-screen.png)."""
import subprocess, sys

out, before, after, *scenes = sys.argv[1:]
FONT = "C\\:/Windows/Fonts/arialbd.ttf"
inputs, filters, rows = [], [], []
for i, spec in enumerate(scenes):
    name, _, crop = spec.partition("@")
    pair = []
    name, hud, _ = name.partition("+hud")
    shot = name + ("-screen" if hud is not None and hud else "") + ".png"
    for j, (folder, title) in enumerate(((before, "main"), (after, "neu"))):
        k = 2 * i + j
        inputs += ["-i", f"{folder}/{name}/{shot}"]
        chain = "format=rgb24"
        if crop:
            x, y, w, h, f = (int(v) for v in crop.split(":"))
            chain += f",crop={w}:{h}:{x}:{y},scale={w * f}:{h * f}:flags=neighbor"
            title += f"  (Ausschnitt {f}x)"
        chain += (f",pad=858:ih+28:(ow-iw)/2:28:color=0x606060,drawtext=fontfile='{FONT}':text='{title}  -  {name}'"
                  ":x=8:y=6:fontsize=18:fontcolor=white")
        filters.append(f"[{k}]{chain}[t{k}]")
        pair.append(f"[t{k}]")
    filters.append("".join(pair) + f"hstack[r{i}]")
    rows.append(f"[r{i}]")
filters.append("".join(rows) + (f"vstack=inputs={len(rows)}" if len(rows) > 1 else "null") + "[o]")
subprocess.run(["ffmpeg", "-v", "error", "-y", *inputs, "-filter_complex", ";".join(filters), "-map", "[o]",
                "-frames:v", "1", out], check=True)
print(out)
