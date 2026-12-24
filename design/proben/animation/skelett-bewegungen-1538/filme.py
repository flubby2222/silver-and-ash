"""Baut die Filme der Probe #1538 aus den Bildern von aufnehmen.sh (h264, yuv420p, 60 Bilder je Sekunde).

  python filme.py <bilder> <tabellen> <zielordner> [film...]

Jeder Film: Spielersicht nah, 9 m, von der Seite, dann ein Ausschnitt von der Seite viermal langsamer. Beim Ausweichen,
beim Abbruch und in der Ecke stehen A (links) und B (rechts) nebeneinander.
"""
import os
import subprocess
import sys

SCHRIFT = "fontfile='C\\:/Windows/Fonts/consolab.ttf'"

# Film: (Szenen, Ausschnitt der Zeitlupe in Ticks, Ueberschriften)
FILME = {
    "stehen": (["stehen"], (20, 120), [""]),
    "gehen": (["gehen"], (30, 110), [""]),
    "anlegen-schuss": (["schuss"], (22, 118), [""]),
    "treffer": (["treffer"], (16, 92), [""]),
    "ausweichen-ab": (["ausweichen-a", "ausweichen-b"], (72, 180), ["A Knochensprung", "B Flucht"]),
    "abbruch-ab": (["abbruch-a", "abbruch-b"], (50, 140), ["A Knochensprung", "B Flucht"]),
    "ecke-ab": (["ecke-a", "ecke-b"], (70, 170), ["A Knochensprung", "B Flucht"]),
}
ANSICHTEN = [("nah", "Spielersicht nah"), ("neun", "9 m"), ("seite", "von der Seite")]


def marken_von(tabellen, szene):
    pfad = os.path.join(tabellen, szene + ".marken")
    with open(pfad, encoding="utf-8") as f:
        return [(int(z.split(" ", 1)[0]), z.split(" ", 1)[1].strip()) for z in f if z.strip()]


def text(wort, x, y, groesse=18, wann=None):
    t = f"drawtext={SCHRIFT}:text='{wort}':x={x}:y={y}:fontsize={groesse}:fontcolor=white:borderw=2:bordercolor=black"
    if wann:
        t += f":enable='between(n,{wann[0]},{wann[1]})'"
    return t


def abschnitt(bilder, tabellen, szenen, titel, ansicht, ansicht_wort, ziel, langsam=None):
    eingaben, ketten = [], []
    laengen = [len([f for f in os.listdir(os.path.join(bilder, f"{s}-{ansicht}", "bew")) if f.endswith(".png")])
               for s in szenen]
    lang = max(laengen)
    zwei = len(szenen) > 1
    for i, (szene, ueber) in enumerate(zip(szenen, titel)):
        eingaben += ["-framerate", "60", "-i", os.path.join(bilder, f"{szene}-{ansicht}", "bew", "frame-%04d.png")]
        kette = [f"tpad=stop_mode=clone:stop={lang - laengen[i]}",
                 "crop=640:440:107:14" if zwei else "crop=826:456:14:12"]
        if ueber:
            kette.append(text(ueber, 10, 34))
        # das Wort zum laufenden Abschnitt, unten
        marken = marken_von(tabellen, szene)
        for k, (t, wort) in enumerate(marken):
            ende = marken[k + 1][0] - 1 if k + 1 < len(marken) else lang
            if wort != "Blick":
                kette.append(text(wort, 10, "h-30", 20, (t, ende)))
        kopf = ansicht_wort + ("  4x langsamer" if langsam else "")
        if i == 0:
            kette.append(text(kopf, 10, 10, 16))
        if langsam:
            kette.append(f"trim=start_frame={langsam[0]}:end_frame={min(langsam[1], lang)},setpts=4*(PTS-STARTPTS)")
        ketten.append(f"[{i}:v]" + ",".join(kette) + f"[v{i}]")
    if zwei:
        ketten.append("[v0]pad=644:ih:0:0:black[l];[l][v1]hstack[aus]")
        aus = "[aus]"
    else:
        aus = "[v0]"
    subprocess.run(["ffmpeg", "-y", "-v", "error", *eingaben, "-filter_complex", ";".join(ketten), "-map", aus,
                    "-r", "60", "-c:v", "libx264", "-preset", "medium", "-crf", "26", "-pix_fmt", "yuv420p", ziel], check=True)


def main():
    bilder, tabellen, ziel = sys.argv[1:4]
    os.makedirs(ziel, exist_ok=True)
    for name in sys.argv[4:] or FILME:
        szenen, lupe, titel = FILME[name]
        stuecke = []
        for ansicht, wort in ANSICHTEN:
            stueck = os.path.join(bilder, f"_{name}-{ansicht}.mp4")
            abschnitt(bilder, tabellen, szenen, titel, ansicht, wort, stueck)
            stuecke.append(stueck)
        stueck = os.path.join(bilder, f"_{name}-lupe.mp4")
        abschnitt(bilder, tabellen, szenen, titel, "seite", "von der Seite", stueck, langsam=lupe)
        stuecke.append(stueck)
        liste = os.path.join(bilder, f"_{name}.txt")
        with open(liste, "w", encoding="utf-8") as f:
            f.writelines(f"file '{os.path.basename(s)}'\n" for s in stuecke)
        aus = os.path.join(ziel, name + ".mp4")
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", liste, "-c", "copy",
                        "-movflags", "+faststart", aus], check=True)
        for s in stuecke + [liste]:
            os.remove(s)
        print(f"{aus}: {os.path.getsize(aus) / 1e6:.1f} MB")


if __name__ == "__main__":
    main()
