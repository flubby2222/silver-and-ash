#!/usr/bin/env python3
"""Film zur Hoerprobe #1540 (hoerprobe-combo.mp4) und messwerte.md.

    sh design/proben/audio/combo-1540/werkzeug/aufnehmen.sh      (Spielbilder nach tmp/combo, Ereignislisten)
    python design/proben/audio/combo-1540/bauen.py               (Klaenge)
    python design/proben/audio/combo-1540/film.py

Die Bilder sind echte Kaempfe nach den Regeln des Spiels. Jeder Ton sitzt auf dem Tick, in dem das Spiel das Ereignis
meldet (werkzeug/ereignisse-*.txt); Waffen- und Trefferklaenge sind die aus assets/audio, alles mit Faktor 0,7
(SoundBoard.MasterVolume). Ohne Musik. Goldrahmen und Text ueber dem Fadenkreuz sind nur angedeutet.
"""
import math
import shutil
import subprocess
import sys
import wave
from array import array
from pathlib import Path

sys.dont_write_bytecode = True
HERE = Path(__file__).resolve().parent
REPO = HERE.parents[3]
TMP = REPO / "tmp" / "combo"
FILMTMP = TMP / "film"
ZIEL = HERE / "hoerprobe-combo.mp4"
sys.path.insert(0, str(HERE))
from bauen import biquad, max100  # noqa: E402

SR, FPS, SPT, MASTER = 44100, 60, 735, 0.7
B, H, KOPF = 960, 540, 120
FONT = r"C\:/Windows/Fonts/arialbd.ttf"
GOLD = bytes((245, 190, 45))


def lese(pfad):
    with wave.open(str(pfad), "rb") as w:
        assert (w.getframerate(), w.getnchannels(), w.getsampwidth()) == (SR, 1, 2), pfad
        return [v / 32768 for v in array("h", w.readframes(w.getnframes()))]


def asset(name):
    return lese(REPO / "assets" / "audio" / f"{name}.wav")


def neu(name):
    return lese(HERE / f"{name}.wav")


def bildpfad(szene, k):
    return TMP / f"c-{szene}" / szene / f"frame-{k:04d}.png"


def dekodiere(szene):
    """Alle Bilder der Szene als Liste von rgb24-Bytes."""
    p = subprocess.Popen(["ffmpeg", "-v", "error", "-framerate", str(FPS), "-i",
                          str(TMP / f"c-{szene}" / szene / "frame-%04d.png"), "-f", "rawvideo", "-pix_fmt", "rgb24", "-"],
                         stdout=subprocess.PIPE)
    out = []
    while True:
        d = p.stdout.read(B * H * 3)
        if len(d) < B * H * 3:
            break
        out.append(d)
    assert p.wait() == 0 and out
    return out


def ereignisse(szene):
    out = []
    for z in (HERE / "werkzeug" / f"ereignisse-{szene}.txt").read_text(encoding="utf-8").splitlines():
        _, tick, name, *rest = z.split()
        out.append((int(tick), name, rest))
    return out


# --- Spielklaenge je Ereignis (Zuordnung aus Core/Audio/SoundCues.cs und SoundPack.cs) ---------------------------

SPIEL = {
    "ShotFired": ["p1-schuss-1", "p1-schuss-2", "p1-schuss-3"],
    "MeleeSwung": ["p1-schwung-1", "p1-schwung-2"],
    "TargetHitBy Blade": ["p1-treffer-1", "p1-treffer-2", "p1-treffer-3"],
    "GhoulDied": ["p1-ghul-sterben", "p1-ghul-sterben-2"],
    "GhoulNoticed": ["p1-ghul-entdecken", "p1-ghul-entdecken-2"],
    "GhoulWindUp": ["p1-ghul-ankuendigung"],
    "PlayerHit": ["p1-schmerz"],
}


def spielklaenge(szene):
    """[(Tick, Samples)]; je Klangsatz hoechstens einmal pro Tick, Dateien im Wechsel wie im Spiel."""
    zaehler, gehabt, out = {}, set(), []
    for tick, name, rest in ereignisse(szene):
        key = f"TargetHitBy {rest[0]}" if name == "TargetHitBy" else name
        if key not in SPIEL or (tick, key) in gehabt:
            continue
        gehabt.add((tick, key))
        dateien = SPIEL[key]
        out.append((tick, asset(dateien[zaehler.get(key, 0) % len(dateien)])))
        zaehler[key] = zaehler.get(key, 0) + 1
    return out


def bonus_ticks(szene):
    return [t for t, n, r in ereignisse(szene) if n == "GhoulHit" and r[2] == "CRIT"]


def kill_tick(szene):
    tode = [t for t, n, _ in ereignisse(szene) if n == "GhoulDied"]
    assert len(tode) == 3 and len(set(tode)) == 1, tode
    return tode[0]


def bereit_spannen(szene):
    """Ticks, in denen der Gegner fuer den zweiten Treffer markiert ist: vom ersten Treffer bis zum Bonus."""
    bonus, offen, out = set(bonus_ticks(szene)), None, []
    for t, n, _ in ereignisse(szene):
        if n != "GhoulHit":
            continue
        if t in bonus:
            out.append((offen, t))
            offen = None
        else:
            offen = t
    return out


# --- Bild -----------------------------------------------------------------------------------------------------

def balken(bild):
    """Lebensbalken suchen: oberste duenne rote Zeilengruppe in der Bildmitte -> (x0, y0, x1, y1) oder None."""
    zeilen = []
    for y in range(60, 330):
        xs = [x for x in range(440, 520) if bild[(y * B + x) * 3] > 130 and bild[(y * B + x) * 3 + 1] < 80
              and bild[(y * B + x) * 3 + 2] < 70]
        if len(xs) >= 14:
            if zeilen and y > zeilen[-1][0] + 1:
                break
            zeilen.append((y, min(xs), max(xs)))
        elif zeilen:
            break
    if not zeilen or len(zeilen) > 8:
        return None
    return 454, zeilen[0][0], 505, zeilen[-1][0]


def rahmen(bild, kasten):
    x0, y0, x1, y1 = kasten
    x0, y0, x1, y1 = x0 - 5, y0 - 5, x1 + 5, y1 + 5
    b = bytearray(bild)
    for y in range(y0, y1 + 1):
        for x in range(x0, x1 + 1):
            if x < x0 + 3 or x > x1 - 3 or y < y0 + 3 or y > y1 - 3:
                i = (y * B + x) * 3
                b[i:i + 3] = GOLD
    return bytes(b)


# --- Aufbau ---------------------------------------------------------------------------------------------------

class Film:
    def __init__(self):
        self.bilder = []      # rgb24 je Einzelbild
        self.klaenge = []     # (Startsample, Samples)
        self.texte = []       # (Text, Groesse, x, y, Farbe, von, bis)
        self.lampen = []      # (von, bis)
        self.marken = []      # (Name, von s, bis s)
        self.mess = []        # (Name, Startsample, neuer Klang, Spielklaenge der Szene als [(Startsample, Samples)])

    def text(self, t, groesse, x, y, farbe, von, bis):
        self.texte.append((t, groesse, x, y, farbe, von, bis))

    def kopf(self, titel, unter, von, bis, farbe="white"):
        self.text(titel, 40, "20", 16, farbe, von, bis)
        self.text(unter, 22, "20", 76, "0xd8d0c0", von, bis)

    def klang(self, bild_nr, x):
        self.klaenge.append((bild_nr * SPT, x))

    def neuer(self, bild_nr, x):
        self.klang(bild_nr, x)
        self.lampen.append((bild_nr, bild_nr + max(18, len(x) // SPT)))

    def tafel(self, sek, zeilen):
        a = len(self.bilder)
        self.bilder += [bytes((28, 22, 34)) * (B * H)] * round(sek * FPS)
        for i, (t, groesse, farbe) in enumerate(zeilen):
            self.text(t, groesse, "(w-tw)/2", KOPF + 90 + 62 * i, farbe, a, len(self.bilder) - 1)

    def standbild(self, bild, titel, unter, dateien, farbe, pause=0.6):
        """Klang allein: stehendes Spielbild, die Dateien nacheinander."""
        a = len(self.bilder)
        n = round(0.7 * FPS)
        for name, x in dateien:
            nr = a + n
            self.neuer(nr, [v * MASTER for v in x])
            self.marken.append((name, nr / FPS, nr / FPS + len(x) / SR))
            n += math.ceil(len(x) / SPT) + round(pause * FPS)
        self.bilder += [bild] * (n + round(0.2 * FPS))
        self.kopf(titel, unter, a, len(self.bilder) - 1, farbe)

    def szene(self, szene, titel, unter, neue, farbe, name, kill=False, zaehlen=False, frames=None):
        """Kampfszene: neue = [(Tick, Samples)] des neuen Klangs."""
        a = len(self.bilder)
        roh = frames[szene]
        if szene != "kombo-hand":
            roh = [roh[1]] + roh[1:]      # Bild 0 zeigt die Ghule noch auf ihren Startplaetzen
        vor, nach = 36, 24
        bilder = [roh[0]] * vor + list(roh) + [roh[-1]] * nach
        for von, bis in bereit_spannen(szene) if not kill else []:
            for k in range(von + 1, bis + 1):
                kasten = balken(roh[k])
                assert kasten, (szene, k)
                bilder[vor + k] = rahmen(roh[k], kasten)
        self.bilder += bilder
        ende = len(self.bilder) - 1
        self.kopf(titel, unter, a, ende, farbe)
        basis = a + vor + 1          # Bild k+1 zeigt das Ergebnis von Tick k
        spiel = []
        for t, x in spielklaenge(szene):
            x = [v * MASTER for v in x]
            self.klang(basis + t, x)
            spiel.append(((basis + t) * SPT, x))
        for i, (t, x) in enumerate(neue):
            x = [v * MASTER for v in x]
            self.neuer(basis + t, x)
            self.mess.append((f"{name} (Tick {t})", (basis + t) * SPT, x, spiel))
            if zaehlen:
                bis = basis + neue[i + 1][0] - 1 if i + 1 < len(neue) else ende
                self.text(f"{i + 1} / {len(neue)}", 40, "(w-tw)/2", KOPF + 40, "0xffd070", basis + t, bis)
        if kill:
            t = neue[0][0]
            self.text("Triple kill +50% XP", 28, "(w-tw)/2", KOPF + 215, "0xf0e6c8", basis + t, basis + t + 66)
        self.marken.append((name, a / FPS, (ende + 1) / FPS))
        self.text("Goldrahmen und Text nur angedeutet (noch nicht im Spiel)", 14, "w-tw-12", KOPF - 19,
                  "0x908898", a, ende)


BLAU, ROT, GRAU, WEISS = "0x9fc4ff", "0xff9f9f", "0xc0bcc8", "white"
MK = {"a": "Gruftchor", "b": "Totenglocke"}
HW = {"a": "Stahlkreuz", "b": "Knochenstoß"}
FARBE = {"a": BLAU, "b": ROT}


def aufbauen():
    frames = {s: dekodiere(s) for s in ("kombo-drei", "kombo-hand", "kombo-zehn")}
    drei, zehn = frames["kombo-drei"][36], frames["kombo-zehn"][12]
    f = Film()
    f.tafel(3.0, [("Hörprobe #1540  –  bitte mit Ton", 40, WEISS),
                  ("Zwei neue Klänge, je Fassung A und B", 28, GRAU),
                  ("1  jeder allein    2  im Kampf    3  Handwechsel zehnmal", 28, GRAU)])
    for v in "ab":
        f.standbild(drei, f"MEHRFACH-KILL  –  Fassung {v.upper()}", f"1 allein, zweimal  |  {MK[v]}",
                    [(f"Mehrfach-Kill {v.upper()} allein", neu(f"mehrfach-{v}"))] * 2, FARBE[v])
    for v in "ab":
        f.standbild(zehn, f"HANDWECHSEL  –  Fassung {v.upper()}", f"1 allein, drei Streuungen  |  {HW[v]}",
                    [(f"Handwechsel {v.upper()}-{i} allein", neu(f"handwechsel-{v}-{i}")) for i in (1, 2, 3)], FARBE[v])
    t = kill_tick("kombo-drei")
    for v in "ab":
        f.szene("kombo-drei", f"MEHRFACH-KILL  –  Fassung {v.upper()}", f"2 im Kampf: ein Hieb, drei Ghule  |  {MK[v]}",
                [(t, neu(f"mehrfach-{v}"))], FARBE[v], f"Mehrfach-Kill {v.upper()} im Kampf", kill=True, frames=frames)
    for v in "ab":
        f.szene("kombo-hand", f"HANDWECHSEL  –  Fassung {v.upper()}",
                f"2 im Kampf: Pistole, dann Klinge  |  {HW[v]}",
                [(t, neu(f"handwechsel-{v}-1")) for t in bonus_ticks("kombo-hand")], FARBE[v],
                f"Handwechsel {v.upper()} im Kampf", frames=frames)
    for v in "ab":
        ticks = bonus_ticks("kombo-zehn")
        assert len(ticks) == 10, ticks
        f.szene("kombo-zehn", f"HANDWECHSEL  –  Fassung {v.upper()}",
                f"3 zehnmal: 5x trifft die Klinge zuletzt, dann 5x die Pistole  |  {HW[v]}",
                [(t, neu(f"handwechsel-{v}-{i % 3 + 1}")) for i, t in enumerate(ticks)], FARBE[v],
                f"Handwechsel {v.upper()} zehnmal", zaehlen=True, frames=frames)
    for titel, datei in (("Kopftreffer", "p1-gorm-treffer-kopf"), ("Levelaufstieg", "levelaufstieg"),
                         ("Fund (Ausrüstung)", "p1-aufheben-ausruestung")):
        a = len(f.bilder)
        x = [v * MASTER for v in asset(datei)]
        f.klang(a + 40, x)
        f.bilder += [drei] * (40 + math.ceil(len(x) / SPT) + 20)
        f.kopf(f"Zum Vergleich: {titel}", "schon im Spiel, nicht neu", a, len(f.bilder) - 1, GRAU)
        f.marken.append((f"Vergleich {titel}", (a + 40) / FPS, (a + 40 + len(x) / SPT) / FPS))
    return f


def mischen(f):
    ton = [0.0] * (len(f.bilder) * SPT)
    for start, x in f.klaenge:
        assert start + len(x) <= len(ton) + SPT * 60, start
        for i, v in enumerate(x):
            if start + i < len(ton):
                ton[start + i] += v
    spitze = max(abs(v) for v in ton)
    assert spitze < 0.99, f"Uebersteuert: {spitze}"
    with wave.open(str(FILMTMP / "ton.wav"), "wb") as w:
        w.setparams((1, 2, SR, 0, "NONE", ""))
        w.writeframes(array("h", (round(v * 32767) for v in ton)).tobytes())
    return ton


def schreiben(f):
    filter_ = [f"pad={B}:{H + KOPF}:0:{KOPF}:color=0x1c1622"]
    for i, (text, groesse, x, y, farbe, a, b) in enumerate(f.texte):
        (FILMTMP / f"t{i}.txt").write_text(text, encoding="utf-8")
        rand = ":borderw=3:bordercolor=black" if y > KOPF else ""
        filter_.append(f"drawtext=fontfile='{FONT}':textfile=t{i}.txt:expansion=none:fontcolor={farbe}:fontsize={groesse}:"
                       f"x={x}:y={y}{rand}:enable='between(n,{a},{b})'")
    wann = "+".join(f"between(n,{a},{b})" for a, b in f.lampen)
    (FILMTMP / "lampe.txt").write_text("NEUER KLANG", encoding="utf-8")
    filter_.append(f"drawbox=x=752:y=18:w=196:h=42:color=0xe0a020:t=fill:enable='{wann}'")
    filter_.append(f"drawtext=fontfile='{FONT}':textfile=lampe.txt:fontcolor=black:fontsize=23:x=771:y=28:enable='{wann}'")
    filter_.append("format=yuv420p")
    (FILMTMP / "filter.txt").write_text("[0:v]" + ",".join(filter_) + "[v]", encoding="utf-8")
    p = subprocess.Popen(["ffmpeg", "-y", "-v", "error", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{B}x{H}",
                          "-framerate", str(FPS), "-i", "-", "-i", "ton.wav", "-/filter_complex", "filter.txt",
                          "-map", "[v]", "-map", "1:a", "-c:v", "libx264", "-preset", "medium", "-crf", "25",
                          "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k", "-movflags", "+faststart", str(ZIEL)],
                         stdin=subprocess.PIPE, cwd=FILMTMP)
    for bild in f.bilder:
        p.stdin.write(bild)
    p.stdin.close()
    assert p.wait() == 0


# --- Messen ---------------------------------------------------------------------------------------------------

def rms_db(x):
    return 10 * math.log10(sum(v * v for v in x) / len(x) + 1e-12)


def band(x, datei_art):
    """Das Band, in dem der neue Klang sein Gewicht hat: A der Handwechsel 1-5 kHz, B unter 300 Hz, Mehrfach 150-3000."""
    lo, hi = datei_art
    if lo:
        x = biquad(biquad(x, "hp", lo), "hp", lo)
    return biquad(biquad(x, "lp", hi), "lp", hi)


def verdeckung(f):
    """Je Einsatz: neuer Klang gegen alle Spielklaenge zur selben Zeit (erste 80 bzw. 400 ms), gesamt und im Band."""
    zeilen = ["| Einsatz | neu dB | Rest dB | Abstand ganz dB | Abstand im Band dB |", "|---|---|---|---|---|"]
    for name, start, x, spiel in f.mess:
        mehrfach = name.startswith("Mehrfach")
        n = round((0.4 if mehrfach else 0.08) * SR)
        lang = n + 4410
        rest = [0.0] * lang
        for s, y in spiel:
            for i in range(max(0, start - s), min(len(y), start + lang - s)):
                rest[s + i - start] += y[i]
        neu_ = (x + [0.0] * lang)[:lang]
        b = (150, 3000) if mehrfach else ((1000, 5000) if " A " in name else (0, 300))
        ganz = rms_db(neu_[:n]) - rms_db(rest[:n])
        imband = rms_db(band(neu_, b)[:n]) - rms_db(band(rest, b)[:n])
        zeilen.append(f"| {name} | {rms_db(neu_[:n]):.1f} | {rms_db(rest[:n]):.1f} | {ganz:+.1f} | {imband:+.1f} |")
    return "\n".join(zeilen)


def main():
    FILMTMP.mkdir(parents=True, exist_ok=True)
    f = aufbauen()
    ton = mischen(f)
    schreiben(f)
    marken = "\n".join(["| von s | bis s | was |", "|---|---|---|"]
                       + [f"| {a:.2f} | {b:.2f} | {n} |" for n, a, b in f.marken])
    text = (f"## Film\n\n`{ZIEL.name}`, {len(ton) / SR:.1f} s, Spitze der Tonspur vor AAC "
            f"{20 * math.log10(max(abs(v) for v in ton)):.1f} dBFS.\n\n{marken}\n\n"
            "## Hörbarkeit in der Kampfszene\n\nPegel des neuen Klangs gegen die Summe der Spielklänge zur selben Zeit "
            "(Handwechsel erste 80 ms, Mehrfach-Kill erste 400 ms), ohne Musik. Band: Mehrfach 150–3000 Hz, "
            "Handwechsel A 1–5 kHz, B unter 300 Hz. Positiv = der neue Klang ist lauter als der Rest.\n\n"
            + verdeckung(f) + "\n")
    (TMP / "film.md").write_text(text, encoding="utf-8")
    print(text)
    shutil.rmtree(FILMTMP)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
