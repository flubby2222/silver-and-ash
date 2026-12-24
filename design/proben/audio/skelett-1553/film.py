#!/usr/bin/env python3
"""Drei Hoerprobenfilme zu #1553 aus vorhandenen Bewegungsfilmen; es wird nichts neu aufgenommen.

  python design/proben/audio/skelett-1553/film.py --skelett <ergebnis-Ordner von skelett-bewegungen-1538> \
         --tode <Ordner mit tod-skelett.mp4 und waechter-r2.mp4> [--arbeit tmp/film] [--nur 1 2 3]

Die Klaenge sitzen samplegenau auf den Ticks der Filme (60 Bilder je Sekunde) und laufen mit dem Spielpegel
(MasterVolume 0.7). Die Tode stammen aus origin/chore/tode-skelett-waechter-1264
(ergebnis/tod-skelett.mp4 und runde2/ergebnis/tod-waechter-r2.mp4).
"""
import argparse
import json
import shutil
import subprocess
import sys
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
ASSETS = REPO / "assets" / "audio"
sys.path.insert(0, str(REPO / "tools" / "audio"))
import synth as s  # noqa: E402

SR = s.SR
MASTER = 0.7
BILD_B, BILD_H, LEISTE = 960, 488, 56
SCHRIFT = "C\\:/Windows/Fonts/consolab.ttf"
ZEITEN = json.loads((HERE / "zeiten.json").read_text(encoding="utf-8"))
_cache = {}


def lies(pfad):
    if pfad not in _cache:
        r = subprocess.run(["ffmpeg", "-v", "error", "-i", str(pfad), "-ac", "1", "-ar", str(SR), "-f", "s16le", "-"],
                           capture_output=True, check=True).stdout
        _cache[pfad] = [v / 32768.0 for v in memoryview(r).cast("h")]
    return _cache[pfad]


def ton(name):
    """Name ohne Pfad: eigene Probe oder Spielklang (assets/audio)."""
    eigen = HERE / f"{name}.wav"
    return lies(eigen if eigen.exists() else ASSETS / f"{name}.wav")


def schritte(name):
    """Bild-Ticks der Fussaufsetzer aus zeiten.json; zwei Fuesse binnen 3 Ticks zaehlen als ein Schritt."""
    aus = []
    for t in sorted(e[0] for e in ZEITEN[name]["schritte"]):
        if not aus or t - aus[-1] > 3:
            aus.append(t)
    return aus


class Szene:
    """Ein Ausschnitt aus einem Quellfilm: Bilder [ab, ab+anzahl), Klaenge und Worte auf Ticks im Ausschnitt."""

    def __init__(self, titel, quelle, ab, anzahl, schnitt=None):
        self.titel, self.quelle, self.ab, self.anzahl, self.schnitt = titel, quelle, ab, anzahl, schnitt
        self.klaenge = []  # (tick, name, jaeger)
        self.marken = []   # (tick, wort)

    def klang(self, tick, name, jaeger=False):
        self.klaenge.append((tick, name, jaeger))
        return self


class Filme:
    def __init__(self, skelett, tode):
        self.anlegen = skelett / "anlegen-schuss.mp4"
        self.treffer = skelett / "treffer.mp4"
        self.gehen = skelett / "gehen.mp4"
        self.ausweichen = skelett / "ausweichen-ab.mp4"
        self.tod = tode / "tod-skelett.mp4"
        self.waechter = tode / "waechter-r2.mp4"


# Zuschnitte: rechte Haelfte (Flucht), Spalte A (Tod des Skeletts), "B neu" (Waechter); die Beschriftungen der
# Bewegungsfassungen werden abgeschnitten, damit sie nicht mit den Klangfassungen verwechselt werden
FLUCHT = "crop=642:390:642:50"
TOD_A = "crop=640:328:640:32"
WAECHTER = "crop=854:416:854:64"


def sz_anlegen(f, v):
    z = Szene(f"Skelett {v.upper()}  Anlegen und Schuss", f.anlegen, 0, 150)
    return z.klang(24, f"ansage-{v}").klang(84, f"schuss-{v}")


def sz_gehen(f, v, anzahl=210):
    z = Szene(f"Skelett {v.upper()}  Gehen", f.gehen, 0, anzahl)
    for i, t in enumerate(x for x in schritte("gehen") if x < anzahl - 10):
        z.klang(t, f"schritt-{v}-{i % 3 + 1}")
    return z


def sz_flucht(f, v):
    z = Szene(f"Skelett {v.upper()}  Flucht und neuer Schuss", f.ausweichen, 0, 405, FLUCHT)
    z.klang(77, f"flucht-{v}")
    for i, t in enumerate(x for x in schritte("ausweichen-b") if 80 <= x <= 272):
        z.klang(t, f"schritt-{v}-{i % 3 + 1}")
    return z.klang(295, f"ansage-{v}").klang(355, f"schuss-{v}")


def sz_treffer(f, v):
    z = Szene(f"Skelett {v.upper()}  Treffer", f.treffer, 0, 206)
    z.klang(20, f"treffer-{v}-1").klang(58, f"treffer-{v}-2").klang(96, f"ansage-{v}")
    return z.klang(118, f"treffer-{v}-3").klang(156, f"schuss-{v}")


def sz_tod(f, v, seite=False):
    if seite:
        z = Szene(f"Skelett {v.upper()}  Tod von der Seite", f.tod, 141, 118, TOD_A)
        return z.klang(0, f"tod-{v}")
    z = Szene(f"Skelett {v.upper()}  Tod", f.tod, 0, 141, TOD_A)
    return z.klang(22, f"tod-{v}")


def sz_waechter(f, v, ansicht):
    ab, anzahl, tod = {"nah": (0, 184, 22), "fern": (184, 184, 22), "Seite": (368, 162, 0)}[ansicht]
    z = Szene(f"Gruftwaechter {v.upper()}  Tod  {ansicht}", f.waechter, ab, anzahl, WAECHTER)
    z.klang(tod, f"waechter-tod-{v}")
    for t, wort in ((26, "Stab auf Stein"), (32, "Knie"), (87, "Nachruck"), (100, "Flackern"), (117, "Licht aus")):
        z.marken.append((tod + t, f"{wort}  (Tick {t})"))
    return z


def film_1(f):
    teile = []
    for bau in (sz_anlegen, sz_gehen, sz_flucht, sz_treffer, sz_tod):
        teile += [bau(f, "a"), bau(f, "b")]
    return teile + [sz_tod(f, "a", True), sz_tod(f, "b", True)], None


def film_2(f):
    return [sz_waechter(f, v, a) for a in ("nah", "Seite", "fern") for v in "ab"], None


def film_3(f):
    """Dieselben Klaenge neben Schuss, Hieb, Schritt und Musik des Spiels."""
    teile = []
    for v in "ab":
        anlegen = sz_anlegen(f, v).klang(58, "p1-schuss-1", True)
        treffer = sz_treffer(f, v)
        treffer.klang(20, "p1-schuss-2", True).klang(46, "p1-schwung-1", True).klang(58, "p1-treffer-1", True)
        treffer.klang(118, "p1-schuss-3", True)
        gehen = sz_gehen(f, v, 120)
        for i, t in enumerate((8, 38, 68, 98)):
            gehen.klang(t, f"p1-schritt-{'lr'[i % 2]}1", True)
        tod = sz_tod(f, v).klang(22, "p1-treffer-2", True)
        waechter = sz_waechter(f, v, "nah").klang(22, "p1-treffer-3", True)
        for z in (anlegen, treffer, gehen, tod, waechter):
            z.titel += "  mit Musik und Waffen"
        teile += [anlegen, treffer, gehen, tod, waechter]
    return teile, ASSETS / "musik-katakomben.ogg"


def text(wort, y, farbe, groesse, von=None, bis=None, x="16"):
    an = "" if von is None else f":enable='between(t,{von:.3f},{bis:.3f})'"
    return f"drawtext=fontfile='{SCHRIFT}':text='{wort}':x={x}:y={y}:fontsize={groesse}:fontcolor={farbe}{an}"


def bild(z, ziel):
    ketten = [f"trim=start_frame={z.ab}:end_frame={z.ab + z.anzahl}", "setpts=PTS-STARTPTS"]
    if z.schnitt:
        ketten.append(z.schnitt)
    ketten += [f"scale={BILD_B}:{BILD_H}:force_original_aspect_ratio=decrease:flags=neighbor",
               f"pad={BILD_B}:{BILD_H}:(ow-iw)/2:(oh-ih)/2:black",
               f"pad={BILD_B}:{BILD_H + 2 * LEISTE}:0:{LEISTE}:black", text(z.titel, 16, "white", 26)]
    unten = LEISTE + BILD_H
    for tick, name, jaeger in z.klaenge:
        dauer = max(0.3, len(ton(name)) / SR)
        von, bis = tick / 60.0, tick / 60.0 + dauer
        # der naechste Name derselben Zeile loest ab, sonst stehen zwei uebereinander
        danach = [t / 60.0 for t, _, j in z.klaenge if j == jaeger and t > tick]
        bis = min([bis] + [d - 0.001 for d in danach])
        if jaeger:
            ketten.append(text(f"Jaeger  {name}", unten + 18, "0x60d0ff", 20, von, bis, "620"))
        else:
            ketten.append(text(name, unten + 12, "0xffd040", 30, von, bis))
    for i, (tick, wort) in enumerate(z.marken):
        bis = z.marken[i + 1][0] / 60.0 if i + 1 < len(z.marken) else z.anzahl / 60.0
        ketten.append(text(wort, unten + 18, "white", 20, tick / 60.0, bis, "360"))
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", str(z.quelle), "-vf", ",".join(ketten), "-frames:v",
                    str(z.anzahl), "-an", "-r", "60", "-c:v", "libx264", "-preset", "veryfast", "-crf", "21",
                    "-pix_fmt", "yuv420p", str(ziel)], check=True)


def spur(teile, musik):
    gesamt = sum(z.anzahl for z in teile)
    out = s.zeros(round(gesamt * SR / 60))
    start = 0
    lage = []
    for z in teile:
        for tick, name, _ in z.klaenge:
            i = round((start + tick) * SR / 60)
            s.add_into(out, ton(name), i, MASTER)
            lage.append((i, name))
        start += z.anzahl
    if musik:
        m = lies(musik)[8 * SR:8 * SR + len(out)]
        m = s.fade_edges(m, 200.0, 600.0)
        s.add_into(out, m, 0, MASTER)
    return out, lage


def baue(nr, teile, musik, arbeit, ziel):
    ordner = arbeit / f"film{nr}"
    ordner.mkdir(parents=True, exist_ok=True)
    liste = []
    for i, z in enumerate(teile):
        p = ordner / f"{i:02d}.mp4"
        bild(z, p)
        liste.append(f"file '{p.name}'")
    (ordner / "liste.txt").write_text("\n".join(liste) + "\n", encoding="ascii")
    x, lage = spur(teile, musik)
    spitze = max(map(abs, x))
    wav = ordner / "ton.wav"
    s.write_wav(wav, [x])
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-f", "concat", "-safe", "0", "-i", str(ordner / "liste.txt"),
                    "-i", str(wav), "-c:v", "copy", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart",
                    str(ziel)], check=True)
    pruefe(ziel, x, lage)
    shutil.rmtree(ordner)
    print(f"{ziel.name}: {len(x) / SR:.1f} s, {len(teile)} Szenen, {len(lage)} Klaenge, Spitze {s.db(spitze):.1f} dBFS")


def pruefe(film, soll, lage):
    """Liest die Tonspur aus dem fertigen Film zurueck: an jedem Einsatz muss sie ohne Versatz zur Sollspur passen."""
    ist = lies(film)
    _cache.pop(film)
    schlecht = []
    for i, name in lage:
        a = soll[i:i + 2048]
        guete = {}
        for v in range(-96, 97, 8):
            b = ist[i + v:i + v + 2048] if i + v >= 0 else []
            if len(b) == len(a):
                guete[v] = sum(p * q for p, q in zip(a, b))
        v = max(guete, key=guete.get)
        e = (sum(p * p for p in a) * sum(q * q for q in ist[i + v:i + v + 2048])) ** 0.5
        if abs(v) > 8 or (e > 0 and guete[v] / e < 0.8):
            schlecht.append((name, round(i / SR, 2), v, round(guete[v] / e, 2) if e else 0))
    print(f"  Tonprobe: {len(lage) - len(schlecht)} von {len(lage)} Einsaetzen liegen richtig", schlecht or "")


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--skelett", type=Path, required=True)
    p.add_argument("--tode", type=Path, required=True)
    p.add_argument("--arbeit", type=Path, default=REPO / "tmp" / "film")
    p.add_argument("--nur", type=int, nargs="*", default=[1, 2, 3])
    a = p.parse_args()
    f = Filme(a.skelett.resolve(), a.tode.resolve())
    namen = {1: "film-1-skelett-ab.mp4", 2: "film-2-waechter-ab.mp4", 3: "film-3-mit-musik-und-waffen.mp4"}
    bauer = {1: film_1, 2: film_2, 3: film_3}
    for nr in a.nur:
        teile, musik = bauer[nr](f)
        baue(nr, teile, musik, a.arbeit, HERE / namen[nr])


if __name__ == "__main__":
    main()
