#!/usr/bin/env python3
"""Misst die Proben aus #1523 gegen die angenommenen Klaenge aus #1458 und schreibt messwerte.md.

Nutzt tools/audio/messen_ordner.py und die Vergleichsklaenge aus dem Referenz-Commit (per git show, nichts davon
wird hier abgelegt). Aufruf (aus dem Repo-Stamm):
    python design/proben/audio/prop-klang2-1523/messen.py
"""
import cmath
import importlib.util
import math
import statistics
import subprocess
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
TMP = REPO / "tmp" / "prop-klang2"
REF_COMMIT = "3cd30d7f"
REF_ORDNER = "design/proben/audio/zerbrechen-1458/streuungen"
REFERENZEN = {"ton-1": "Urne", "holz-gross-1": "Fass", "holz-klein-1": "Eimer/Stuhl", "weich-1": "Kürbis"}
WAFFEN = {"Klinge": "p1-treffer-1", "Pistole": "p1-schuss-1", "Axttreffer": "axt-treffer-hart"}
# Welcher Probe-Klang wird neben welchen angenommenen Klang gestellt
VERGLEICH = {"stein": "ton-1", "sargstapel": "holz-gross-1", "stroh": "weich-1", "eisen": "ton-1",
             "kette": "ton-1", "gitter-schloss": "holz-gross-1", "gitter-schwung": "holz-gross-1"}
MASTER = 0.7


def git_datei(commit, pfad, ziel):
    """Schreibt eine Datei aus einem anderen Commit nach ziel (nur lesen, nichts am Baum aendern)."""
    daten = subprocess.run(["git", "-C", str(REPO), "show", f"{commit}:{pfad}"], capture_output=True, check=True).stdout
    ziel.parent.mkdir(parents=True, exist_ok=True)
    ziel.write_bytes(daten)
    return ziel


def messen_ordner():
    pfad = REPO / "tools" / "audio" / "messen_ordner.py"
    if not pfad.exists():
        pfad = git_datei(REF_COMMIT, "tools/audio/messen_ordner.py", TMP / "messen_ordner.py")
    spec = importlib.util.spec_from_file_location("messen_ordner", pfad)
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


M = messen_ordner()


def referenzen():
    return {n: git_datei(REF_COMMIT, f"{REF_ORDNER}/{n}.wav", TMP / "ref" / f"{n}.wav") for n in REFERENZEN}


def pegel10(x, sr, hop=0.001):
    f, h = int(sr * 0.01), int(sr * hop)
    return [M.dbfs(M.rms(x[i:i + f])) for i in range(0, max(1, len(x) - f), h)]


def fenster(x, sr):
    f = int(sr * 0.1)
    s = best = sum(v * v for v in x[:f])
    for a, c in zip(x, x[f:]):
        s += c * c - a * a
        best = max(best, s)
    return M.dbfs(math.sqrt(best / f))


def fft(a):
    n = len(a)
    if n == 1:
        return a
    g, u = fft(a[0::2]), fft(a[1::2])
    t = [cmath.exp(-2j * math.pi * k / n) * u[k] for k in range(n // 2)]
    return [g[k] + t[k] for k in range(n // 2)] + [g[k] - t[k] for k in range(n // 2)]


def hervortreten(x, sr):
    """Staerkster Einzelton ueber dem Median seiner Umgebung (dB), 150 bis 5000 Hz: hoch = klingt tonal."""
    n = 16384
    y = (x + [0.0] * n)[:n]
    y = [v * (0.5 - 0.5 * math.cos(2 * math.pi * min(i, len(x) - 1) / max(1, min(n, len(x)) - 1)))
         if i < len(x) else 0.0 for i, v in enumerate(y)]
    d = [20 * math.log10(abs(c) + 1e-9) for c in fft([complex(v) for v in y])[:n // 2]]
    best, hz = 0.0, 0.0
    for k in range(int(150 * n / sr), int(5000 * n / sr)):
        if d[k] >= d[k - 1] and d[k] >= d[k + 1]:
            p = d[k] - statistics.median(d[max(0, k - 60):k + 61])
            if p > best:
                best, hz = p, k * sr / n
    return best, hz


def zusatz(pfad):
    x, sr = M.lesen(pfad)
    h = pegel10(x, sr)
    top = max(h)
    anstieg = next(i for i, v in enumerate(h) if v >= top - 6) * 1.0  # ms
    bis20 = (max(i for i, v in enumerate(h) if v > top - 20) + 10) / 1000
    gesamt = sum(v * v for v in x) or 1e-12
    spaet = sum(v * v for v in x[int(sr * 0.2):]) / gesamt * 100
    ton, hz = hervortreten(x, sr)
    return {"x": x, "anstieg": anstieg, "bis20": bis20, "spaet": spaet, "fenster": fenster(x, sr), "ton": ton, "hz": hz}


def blatt(namen, ordner, ziel, dauer=1.3):
    """Alle Spektrogramme in einem Bild (zwei Spalten), damit nur eine kleine Datei ins Repository kommt."""
    ordner.mkdir(parents=True, exist_ok=True)
    teile = []
    for i, n in enumerate(namen):
        (ordner / f"{i}.txt").write_text(n, encoding="utf-8")
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-threads", "2", "-i", str(HERE / f"{n}.wav"), "-lavfi",
                        f"apad=whole_dur={dauer},showspectrumpic=s=480x150:legend=0:scale=log,format=rgb24,"
                        f"drawtext=fontfile='C\\:/Windows/Fonts/arialbd.ttf':textfile={i}.txt:fontsize=16:"
                        "fontcolor=white:box=1:boxcolor=black@0.7:x=4:y=4", "-frames:v", "1", f"{i:02d}.png"],
                       check=True, cwd=ordner)
        teile.append(i)
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-threads", "2", "-i", "%02d.png", "-vf",
                    f"tile=2x{(len(teile) + 1) // 2}:padding=4:color=gray", "-frames:v", "1", str(ziel)],
                   check=True, cwd=ordner)


def main():
    namen = [n for n in (HERE / "wav.sha256").read_text().split() if n.endswith(".wav")]
    proben = {n[:-4]: HERE / n for n in namen}
    refs = referenzen()
    alle = {**{f"Ref {n}": p for n, p in refs.items()}, **proben}
    grund, extra = {}, {}
    for n, p in alle.items():
        grund[n] = M.messe(p)
        extra[n] = zusatz(p)

    t = ["# Hörprobe #1523: Messwerte", "",
         "Erzeugt mit `bauen.py` (feste Seeds, `wav.sha256`), gemessen mit `messen.py` über "
         "`tools/audio/messen_ordner.py`.", "**Alles ungehört:** nur gemessen.", "",
         "Maßstab (`Ref`): die angenommenen Klänge aus #1458, Commit `3cd30d7f`, Fassung 1.", "",
         "Bauen in dieser Reihenfolge: `bauen.py`, `messen.py`, `film.py` (hängt die Zeitmarken unten an).", "",
         "## Aufbau der Fassungen", "",
         "| Klang | A | B |", "|---|---|---|",
         "| Stein-Treffer | ein schwerer breitbandiger Stoß, Grieß, drei kleine Krümel | härterer, hellerer Anschlag, acht "
         "unregelmäßig fallende Krümel |",
         "| Sargstapel | trocken wie das Fass (Körner ohne Tonhöhe): Bruch, Rutschen (0,19 s), stehender Sarg (0,45 s) | "
         "hohle Kästen (gedämpfte Moden 76–171 Hz) in denselben Schüben |",
         "| Stroh | dumpfer Stoß, langes Rascheln, zwei dumpfe Bretter | Bohlen knacken und kippen, leiseres Rascheln |",
         "| Eisen-Treffer | massiv: drei unharmonische Grundmoden (196/233/317 Hz), kurz | Gitterstäbe: acht kurze "
         "Anschläge in 0,26 s |",
         "| Kette | Hängekette: vier Schwünge, tiefere Glieder, 0,94 s | Kerkerkette: Ruck der Kugel, dichtes Rasseln, "
         "0,59 s |",
         "| Gittertür Schloss | Schlüssel kratzt, Riegel schiebt und stößt dumpf an | Schloss fällt an die Stäbe, Riegel "
         "zieht zurück |",
         "| Gittertür Schwung | ächzende Angeln (Haft-Gleit-Stöße 24–74 je s), dumpfer Anschlag | Eisen schleift auf Stein "
         "(wie beim Fallgitter), dumpfer Anschlag |",
         "",
         "Steinklang: `ereignis()`/`griess()` aus `saeule-klang-605/r4`. Holz A: Körner nach Astras Fass-Synthese. Raum: "
         "zwei frühe Reflexionen und 0,18 bis 0,3 s Hall wie in #1458.", "",
         "LUFS −70,0 (z. B. `stein-a`) heißt nur: Datei kürzer als das 400-ms-Messfenster von "
         "EBU R128. Dort gilt das 100-ms-Fenster.", "",
         "## Grundwerte", "",
         M.KOPF.rstrip("\n")]
    for n in alle:
        r = dict(grund[n])
        if n.startswith("Ref "):
            r["datei"] = f"Ref {r['datei']} ({REFERENZEN[n[4:]]})"
        t.append(M.zeile(r).rstrip("\n"))

    t += ["", "## Aufbau und Trockenheit neben dem Vergleichsklang", "",
          "*Anstieg* = ms bis zum 10-ms-Pegel 6 dB unter dem Höchstwert. *bis −20 dB* = letzter Zeitpunkt über "
          "Höchstwert −20 dB. *nach 200 ms* = Anteil der Energie nach 0,2 s. *Fenster* = lautestes 100-ms-Fenster. "
          "*Ton* = stärkster Einzelton über seiner Umgebung (hoch = klingt tonal), dahinter seine Frequenz.", "",
          "| Klang | Länge s | Anstieg ms | bis −20 dB s | nach 200 ms % | Fenster dBFS | Ton dB (Hz) | Vergleich |",
          "|---|---|---|---|---|---|---|---|"]

    def zeile(n, vergleich):
        r, z = grund[n], extra[n]
        return (f"| `{n}` | {r['laenge']:.2f} | {z['anstieg']:.0f} | {z['bis20']:.2f} | {z['spaet']:.0f} | "
                f"{z['fenster']:.1f} | {z['ton']:.0f} ({z['hz']:.0f}) | {vergleich} |")

    for n in REFERENZEN:
        t.append(zeile(f"Ref {n}", "–"))
    for n in proben:
        v = VERGLEICH[n.rsplit("-", 1)[0]]
        t.append(zeile(n, f"`Ref {v}` ({grund['Ref ' + v]['laenge']:.2f} s, "
                          f"{extra['Ref ' + v]['fenster']:.1f} dBFS)"))

    waffen = {k: M.lesen(REPO / "assets" / "audio" / f"{v}.wav")[0] for k, v in WAFFEN.items()}
    sr = 44100
    wf = {k: fenster(x, sr) for k, x in waffen.items()}
    t += ["", "## Neben den Waffenklängen", "",
          "Fenster-Abstand in dB (Probe minus Waffe). *Summe* = höchste Spitze, wenn beide bei Sample 0 beginnen und "
          f"mit {MASTER} (`SoundBoard.MasterVolume`) gespielt werden. Waffenfenster: "
          + ", ".join(f"{k} {v:.1f}" for k, v in wf.items()) + " dBFS.", "",
          "| Klang | zu Klinge | zu Pistole | zu Axttreffer | Summe mit Klinge dBFS | mit Pistole | mit Axt |",
          "|---|---|---|---|---|---|---|"]
    for n in proben:
        x = extra[n]["x"]
        summen = []
        for w in waffen.values():
            m = max(len(x), len(w))
            summen.append(M.dbfs(max(abs(MASTER * ((x[i] if i < len(x) else 0) + (w[i] if i < len(w) else 0)))
                                     for i in range(m))))
        t.append(f"| `{n}` | " + " | ".join(f"{extra[n]['fenster'] - v:+.1f}" for v in wf.values()) + " | "
                 + " | ".join(f"{v:.1f}" for v in summen) + " |")

    blatt(list(proben), TMP / "spektrum", HERE / "spektrogramme.png")
    t += ["", "## Spektrogramme", "",
          "Ein Blatt für alle Fassungen, je Zeile links A, rechts B, Reihenfolge wie in den Tabellen. Zeitachse je Bild "
          "1,3 s (kürzere Klänge enden früher).", "", "![Spektrogramme](spektrogramme.png)", ""]
    (HERE / "messwerte.md").write_text("\n".join(t), encoding="utf-8", newline="\n")
    print("\n".join(t[: t.index("## Spektrogramme")]))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
