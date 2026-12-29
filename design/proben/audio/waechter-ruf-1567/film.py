"""Filme zur Hoerprobe #1567: die Clip-Szenen des Rufs mit dem Ton im Spielmix.

Voraussetzungen (nur auf dem Arbeitsrechner, nichts davon wird eingecheckt):
  1. Bilder: SilverAndAsh.exe --clip <szene> --hidden --out tmp\\clips   (Debug-Build, je Szene einmal)
  2. Klaenge des Spiels: kleines Konsolenprojekt aus cues.cs.txt (verweist auf SilverAndAsh.Core), Aufruf
     <Repo> <szenen> > tmp/cues.json
  3. python -B film.py <tmp/clips/roh> <cues.json> <zielordner> [r2|r3|r4]  (Chor aus runde-2/, -3/, -4/)

Ton: Katakomben-Musik und alle Klaenge, die `SoundCues` in diesem Ablauf liefert (mit Entfernung und Richtung), alles
mit MasterVolume 0,7. Dazu die neuen Klaenge: die Ankuendigung im Tick des Ansagens (RestVolume x Entfernung), der
Schlusspunkt im Tick des Auftauchens; bricht der Ruf ab, faellt die Ankuendigung in 0,12 s auf null. Nicht enthalten:
die Schleifen der Welt (Kerzen), Raylibs genaue Richtungsrechnung.
Ab Runde 3 faellt der abgebrochene Ruf in 0,25 s auf null.
"""
import json
import math
import subprocess
import sys
from array import array
from pathlib import Path

HIER = Path(__file__).resolve().parent
STAMM = HIER.parents[3]
sys.path.insert(0, str(STAMM / "tools" / "audio"))
sys.path.append(str(STAMM / "tools"))
import arbeitsordner  # noqa: E402,F401
import spielton_film as sf  # noqa: E402

SR, FPS = 44100, 30
JE_TICK = SR // 60
ASSETS = STAMM / "assets" / "audio"
MASTER = 0.7
REST = 0.631
MUSIK_AB = 20.0      # s: Stelle in musik-katakomben.ogg, ab der die Filme laufen
ABBRUCH = 0.12       # s
FONT = sf.FONT
SZENEN = (
    ("crypt-warden-summon", "1. Der Ruf allein (Waechter 5 m entfernt)"),
    ("crypt-warden-summon-fight", "2. Der Ruf im Kampf"),
    ("crypt-warden-summon-stunned", "3. Abgebrochen (Betaeubung nach halber Zeit)"),
    ("crypt-warden-summon", "4. Ruf unter Schuessen und Hieben (diese Stoerklaenge sind gestellt)"),
)
STOERER = ((40, "p1-schuss-1.wav"), (62, "p1-treffer-1.wav"), (78, "p1-ghul-sterben.wav"), (95, "p1-schuss-2.wav"),
           (112, "p1-treffer-2.wav"), (128, "p1-schuss-3.wav"), (143, "p1-treffer-3.wav"))

# Ab Runde 2 (Chor): ein Klang je Fassung (Auftauchen inbegriffen), Abbruch linear wie `SoundFades` im Spiel.
RUNDE = None          # "r2", "r3" oder "r4"
_puffer = {}


def dateien(fassung):
    """(Ruf, Schlusspunkt oder None) der Fassung."""
    if RUNDE:
        return HIER / f"runde-{RUNDE[1]}" / f"{RUNDE}-{fassung}-ruf.wav", None
    return HIER / f"{fassung}-1-ankuendigung.wav", HIER / f"{fassung}-2-auftauchen.wav"


def klang(pfad):
    pfad = Path(pfad)
    if pfad not in _puffer:
        roh = subprocess.run(["ffmpeg", "-v", "error", "-nostdin", "-i", str(pfad), "-ac", "1", "-ar", str(SR), "-f",
                              "s16le", "-"], capture_output=True, check=True, timeout=300).stdout
        _puffer[pfad] = [v / 32768.0 for v in array("h", roh)]
    return _puffer[pfad]


def mische(szene, fassung, musik_start):
    """Stereo (links, rechts) einer Szene. Je Datei spielt wie im Spiel nur eine Stimme: ein neuer Einsatz bricht den
    alten ab."""
    n = szene["ticks"] * JE_TICK
    links, rechts = [0.0] * n, [0.0] * n
    musik = klang(ASSETS / "musik-katakomben.ogg")
    a = int(musik_start * SR)
    for i in range(n):
        links[i] = rechts[i] = musik[(a + i) % len(musik)] * REST * MASTER

    einsaetze = {}                                       # Datei -> [(ab, lautstaerke, pan, ende, abblenden)]
    for c in szene["cues"]:
        ab = (c["tick"] - 1) * JE_TICK
        liste = einsaetze.setdefault(ASSETS / c["file"], [])
        if liste and liste[-1][3] > ab:
            liste[-1][3] = ab
        if not c["stop"]:
            liste.append([ab, c["volume"], c["pan"], n, False])
    ansage, punkt = dateien(fassung)
    for r in szene["calls"]:
        ab = (r["tick"] - 1) * JE_TICK
        if r["kind"] == "CryptWardenSummonWindUp":
            einsaetze.setdefault(ansage, []).append([ab, REST * r["volume"], r["pan"], n, False])
        elif r["kind"] == "CryptWardenSummonBroken":
            einsaetze[ansage][-1][3] = ab + int(ABBRUCH * SR)
            einsaetze[ansage][-1][4] = True
        elif punkt is not None:
            einsaetze.setdefault(punkt, []).append([ab, REST * r["volume"], r["pan"], n, False])

    for pfad, liste in einsaetze.items():
        x = klang(pfad)
        for ab, laut, pan, ende, abblenden in liste:
            laenge = min(len(x), ende - ab, n - ab)
            gl, gr = laut * MASTER * min(1.0, 1.0 - pan), laut * MASTER * min(1.0, 1.0 + pan)
            blende = int(ABBRUCH * SR)
            for i in range(max(0, laenge)):
                v = x[i]
                if abblenden and i >= ende - ab - blende:
                    u = min(1.0, (i - (ende - ab - blende)) / blende)
                    v *= 1.0 - u if RUNDE else 0.5 + 0.5 * math.cos(math.pi * u)
                links[ab + i] += v * gl
                rechts[ab + i] += v * gr
    return links, rechts


def schreibe(pfad, links, rechts):
    spitze = max(max(map(abs, links)), max(map(abs, rechts)))
    werte = array("h", [0]) * (2 * len(links))
    werte[0::2] = array("h", (int(round(max(-1.0, min(1.0, v)) * 32767)) for v in links))
    werte[1::2] = array("h", (int(round(max(-1.0, min(1.0, v)) * 32767)) for v in rechts))
    import wave
    with wave.open(str(pfad), "wb") as w:
        w.setnchannels(2)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(werte.tobytes())
    return 20 * math.log10(max(spitze, 1e-6))


def text(inhalt, y, groesse=22):
    sicher = inhalt.replace("\\", "").replace(":", r"\:").replace("'", "")
    return (f"drawtext=fontfile='{FONT}':text='{sicher}':expansion=none:fontcolor=white:fontsize={groesse}"
            f":box=1:boxcolor=black@0.65:boxborderw=8:x=(w-tw)/2:y={y}")


def marke(szene, fassung):
    """Waehrend der Klaenge steht ihr Name im Bild."""
    teile = []
    ab = None
    for r in szene["calls"]:
        t = (r["tick"] - 1) / 60
        if r["kind"] == "CryptWardenSummonWindUp":
            ab = t
        elif r["kind"] == "CryptWardenSummonBroken":
            teile.append((ab, t, "Ruf" if RUNDE else "Ankuendigung"))
            teile.append((t, t + 1.0, f"abgebrochen: Ausblenden in {ABBRUCH:.2f} s".replace(".", ",")))
            ab = None
        else:
            teile.append((ab, t, "Ruf" if RUNDE else "Ankuendigung"))
            teile.append((t, t + 0.8, "Ghule tauchen auf" if RUNDE else "Schlusspunkt: Ghule tauchen auf"))
            ab = None
    if ab is not None:
        teile.append((ab, szene["ticks"] / 60, "Ruf" if RUNDE else "Ankuendigung"))
    return [text(f"{fassung.upper()}  {name}", "h-60") + f":enable='between(t,{a:.3f},{b:.3f})'" for a, b, name in teile]


def film(fassung, bilder, daten, ziel, tmp):
    stuecke = []
    musik_start = MUSIK_AB
    for nr, (name, titel) in enumerate(SZENEN):
        szene = daten[name]
        if titel.startswith("4."):
            stoerer = [{"tick": tick, "file": datei, "volume": REST, "pan": 0.0, "stop": False} for tick, datei in STOERER]
            szene = dict(szene, ticks=300 if RUNDE in ("r3", "r4") else 220, cues=stoerer + [c for c in szene["cues"] if c["tick"] < 150 or c["tick"] > 220])
            szene["cues"].sort(key=lambda c: c["tick"])
        sekunden = szene["ticks"] / 60
        wav = tmp / f"{fassung}-{nr}.wav"
        spitze = schreibe(wav, *mische(szene, fassung, musik_start))
        musik_start += sekunden
        filter_ = ",".join(["scale=960:-2", "fps=30", text(f"Fassung {fassung.upper()} - {titel}", 16)]
                           + marke(szene, fassung))
        teil = tmp / f"{fassung}-{nr}.mp4"
        sf.ffmpeg(tmp, "-framerate", str(FPS), "-i", str((bilder / name / name / "frame-%04d.png").resolve()), "-i", str(wav),
                  "-vf", filter_, "-t", f"{sekunden:.3f}", "-c:v", "libx264", "-preset", "veryfast", "-crf", "21",
                  "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k", "-ar", str(SR), str(teil))
        stuecke.append(teil)
        print(f"  {fassung} {name}: {sekunden:.2f} s, Spitze der Mischung {spitze:.1f} dBFS", flush=True)
    liste = tmp / f"{fassung}.txt"
    liste.write_text("".join(f"file '{p.as_posix()}'\n" for p in stuecke), encoding="ascii")
    aus = ziel / (f"{RUNDE}-film-{fassung}-im-spiel.mp4" if RUNDE else f"film-{fassung}-im-spiel.mp4")
    sf.ffmpeg(tmp, "-f", "concat", "-safe", "0", "-i", str(liste), "-c", "copy", str(aus))
    print(aus)


def einzeln_chor(bilder, ziel, tmp):
    """Runde 2: C und D ohne Musik mit grossem Buchstaben im Titel, dazu der Lichtring zum Vergleich."""
    pegel = REST * MASTER
    bild = {"datei": str(bilder / "crypt-warden-summon" / "crypt-warden-summon" / "frame-0030.png")}

    def abschnitt(titel, unter, farbe, klaenge):
        t, liste = 0.6, []
        for datei, name, laenge in klaenge:
            liste.append({"t": t, "datei": str(datei), "pegel": pegel, "name": name})
            t += laenge + 0.8
        return {"titel": titel, "unter": unter, "farbe": farbe, "bilder": [bild], "laenge": t, "klaenge": liste}

    c, d = dateien("c")[0], dateien("d")[0]
    daten = {"fuss": "Issue #1567, Runde 2 - Klaenge einzeln, Pegel wie im Spiel am Ohr, ohne Musik", "abschnitte": [
        abschnitt("C: gehaltener Chor", "leere Quinte, schwillt an, bricht ab", "0x3a2f4c", [(c, "C", 2.4), (c, "C", 2.4)]),
        abschnitt("D: Chor mit drei Schritten", "drei Tonschritte, dann HA", "0x2f4c46", [(d, "D", 2.5), (d, "D", 2.5)]),
        abschnitt("Zum Vergleich: der Lichtring (im Spiel)", "Ankuendigung", "0x4c3f2f",
                  [(ASSETS / "lichtring-ankuendigung.wav", "Lichtring Ankuendigung", 1.5)]),
    ]}
    liste = tmp / "einzeln.json"
    liste.write_text(json.dumps(daten), encoding="utf-8")
    subprocess.run([sys.executable, "-X", "utf8", "-B", str(STAMM / "tools" / "audio" / "spielton_film.py"), str(liste),
                    str(ziel / "r2-film-klaenge-einzeln.mp4")], check=True, timeout=900)


def einzeln_ende(bilder, ziel, tmp):
    """Runde 3: altes Ende gegen neues Ende, jeder Ruf ganz und ohne Musik."""
    pegel = REST * MASTER
    bild = {"datei": str(bilder / "crypt-warden-summon" / "crypt-warden-summon" / "frame-0030.png")}

    def abschnitt(titel, unter, farbe, datei, name, laenge):
        t, liste = 0.6, []
        for _ in range(2):
            liste.append({"t": t, "datei": str(datei), "pegel": pegel, "name": name})
            t += laenge + 0.8
        return {"titel": titel, "unter": unter, "farbe": farbe, "bilder": [bild], "laenge": t, "klaenge": liste}

    daten = {"fuss": "Issue #1567, Runde 3 - Pegel wie im Spiel am Ohr, ohne Musik", "abschnitte": [
        abschnitt("Altes Ende (C aus Vorlage 58)", "bricht beim Auftauchen ab", "0x3a2f4c",
                  HIER / "runde-2" / "r2-c-ruf.wav", "C alt", 2.4),
        abschnitt("Neues Ende C1 (kurz)", "klingt rund 1 s aus", "0x2f4c46", dateien("c1")[0], "C1", 3.4),
        abschnitt("Neues Ende C2 (lang)", "klingt rund 1,4 s aus", "0x4c3f2f", dateien("c2")[0], "C2", 3.9),
    ]}
    liste = tmp / "einzeln.json"
    liste.write_text(json.dumps(daten), encoding="utf-8")
    subprocess.run([sys.executable, "-X", "utf8", "-B", str(STAMM / "tools" / "audio" / "spielton_film.py"), str(liste),
                    str(ziel / "r3-film-ende-alt-gegen-neu.mp4")], check=True, timeout=900)


def einzeln_auf_a(bilder, ziel, tmp):
    """Runde 4: C2 aus Runde 3 gegen D1 und D2, je zweimal und ohne Musik."""
    pegel = REST * MASTER
    bild = {"datei": str(bilder / "crypt-warden-summon" / "crypt-warden-summon" / "frame-0030.png")}

    def abschnitt(titel, unter, farbe, datei, name):
        t, liste = 0.6, []
        for _ in range(2):
            liste.append({"t": t, "datei": str(datei), "pegel": pegel, "name": name})
            t += 3.9 + 0.8
        return {"titel": titel, "unter": unter, "farbe": farbe, "bilder": [bild], "laenge": t, "klaenge": liste}

    daten = {"fuss": "Issue #1567, Runde 4 - Pegel wie im Spiel am Ohr, ohne Musik", "abschnitte": [
        abschnitt("Vorher: C2 aus Vorlage 59", "Stimmen gehen am Ende a - o - u", "0x3a2f4c",
                  HIER / "runde-3" / "r3-c2-ruf.wav", "C2"),
        abschnitt("Neu: D1 (kurz)", "bleibt auf A, rund 1 s Ausklang", "0x2f4c46", dateien("d1")[0], "D1"),
        abschnitt("Neu: D2 (lang)", "bleibt auf A, rund 1,4 s Ausklang", "0x4c3f2f", dateien("d2")[0], "D2"),
    ]}
    liste = tmp / "einzeln.json"
    liste.write_text(json.dumps(daten), encoding="utf-8")
    subprocess.run([sys.executable, "-X", "utf8", "-B", str(STAMM / "tools" / "audio" / "spielton_film.py"), str(liste),
                    str(ziel / "r4-film-enden-im-vergleich.mp4")], check=True, timeout=900)


def einzeln(bilder, ziel, tmp):
    """Die Klaenge ohne Musik und Kampf, am Ohr wie im Spiel (RestVolume x 0,7), dazu der Lichtring zum Vergleich."""
    pegel = REST * MASTER
    bild = {"datei": str(bilder / "crypt-warden-summon" / "crypt-warden-summon" / "frame-0060.png")}

    def abschnitt(titel, unter, farbe, klaenge):
        t, liste = 0.6, []
        for datei, name, laenge in klaenge:
            liste.append({"t": t, "datei": str(datei), "pegel": pegel, "name": name})
            t += laenge + 0.8
        return {"titel": titel, "unter": unter, "farbe": farbe, "bilder": [bild], "laenge": t, "klaenge": liste}

    a1, a2 = HIER / "a-1-ankuendigung.wav", HIER / "a-2-auftauchen.wav"
    b1, b2 = HIER / "b-1-ankuendigung.wav", HIER / "b-2-auftauchen.wav"
    daten = {"fuss": "Issue #1567 - Klaenge einzeln, Pegel wie im Spiel am Ohr, ohne Musik", "abschnitte": [
        abschnitt("Fassung A: die Stimme", "Ankuendigung (2 s), dann Schlusspunkt", "0x3a2f4c",
                  [(a1, "A Ankuendigung", 2.2), (a2, "A Schlusspunkt", 0.6)]),
        abschnitt("Fassung B: das Eisen", "Ankuendigung (2 s), dann Schlusspunkt", "0x2f4c46",
                  [(b1, "B Ankuendigung", 2.2), (b2, "B Schlusspunkt", 0.6)]),
        abschnitt("Zum Vergleich: der Lichtring (im Spiel)", "Ankuendigung, dann Ausloesung", "0x4c3f2f",
                  [(ASSETS / "lichtring-ankuendigung.wav", "Lichtring Ankuendigung", 1.5),
                   (ASSETS / "lichtring-ausloesung.wav", "Lichtring Ausloesung", 1.3)]),
    ]}
    liste = tmp / "einzeln.json"
    liste.write_text(json.dumps(daten), encoding="utf-8")
    aus = ziel / "film-klaenge-einzeln.mp4"
    subprocess.run([sys.executable, "-X", "utf8", "-B", str(STAMM / "tools" / "audio" / "spielton_film.py"), str(liste),
                    str(aus)], check=True, timeout=900)


def main():
    bilder, cues, ziel = Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve(), Path(sys.argv[3]).resolve()
    ziel.mkdir(parents=True, exist_ok=True)
    tmp = bilder.parent / "film"
    tmp.mkdir(parents=True, exist_ok=True)
    daten = json.loads(cues.read_text(encoding="utf-8-sig"))
    global RUNDE, ABBRUCH
    RUNDE = sys.argv[4] if len(sys.argv) > 4 else None
    if RUNDE in ("r3", "r4"):
        ABBRUCH = 0.25
    for fassung in {"r2": ("c", "d"), "r3": ("c1", "c2"), "r4": ("d1", "d2")}.get(RUNDE, ("a", "b")):
        film(fassung, bilder, daten, ziel, tmp)
    {"r2": einzeln_chor, "r3": einzeln_ende, "r4": einzeln_auf_a}.get(RUNDE, einzeln)(bilder, ziel, tmp)


if __name__ == "__main__":
    main()
