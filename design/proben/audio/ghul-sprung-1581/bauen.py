"""Hoerprobe Ansage des Ghul-Sprungs (Issue #1581): zwei Fassungen eines kurzen Knurrens, nur Standardbibliothek.

    python design/proben/audio/ghul-sprung-1581/bauen.py             WAV, wav.sha256, messwerte.md, spektrogramme.png
    python design/proben/audio/ghul-sprung-1581/bauen.py --pruefen   neu bauen, Byte fuer Byte gegen wav.sha256

Ablauf im Spiel (Probe Runde 5, 60 Ticks je Sekunde): Ansage Tick 0 bis 42 (0,7 s), Absprung Tick 42, Treffer Tick 66.
Beide Fassungen setzen bei Tick 0 sofort ein und sind mit dem Absprung am Ziel (Regel 2, "eine Ankuendigung ist eine
Uhr"), danach reisst der Laut in gut 0,1 s ab: Sein Ende ist das Zeichen zum Ausweichen.

    a  "Hochziehen": offene Kehle, Tonhoehe zieht von 56 auf 122 Hz, der Mund geht von o nach a auf.
    b  "Rasseln":    geschlossene Kehle, Tonhoehe bleibt tief, ein gerolltes Grrr wird von 9 auf 26 Stoesse je
                     Sekunde schneller.

Synthese (Stimme als Impulszug durch drei Formanten plus Atem) nach der angenommenen Ghul-Hoerprobe
design/proben/audio/monster/bauen.py, damit es derselbe Ghul bleibt.
"""
import argparse
import hashlib
import importlib.util
import math
import os
import random
import subprocess
import sys
import tempfile
from pathlib import Path

sys.dont_write_bytecode = True
HIER = Path(__file__).resolve().parent
REPO = HIER.parents[3]
sys.path.insert(0, str(REPO / "tools"))
sys.path.insert(0, str(REPO / "tools" / "audio"))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree
import klanganalyse as KA  # noqa: E402
import klangfilm as KF  # noqa: E402  lies() und musik() spielen Datei und Musik wie im Spiel
import spielmix  # noqa: E402

AUDIO = REPO / "assets" / "audio"
AUSHOLEN = AUDIO / "p1-ghul-ankuendigung.wav"
SCHUSS = AUDIO / "p1-schuss-1.wav"
KLANG = 0.631 * 0.7       # SoundBoard.SoundVolume x Master
MUSIK_AB = 20.0           # Sekunde im Katakomben-Stueck, ab der Film und Messung mithoeren


def naehe(meter):
    """Lautstaerke aus der Entfernung wie Core/Audio/Hearing (balance.json: ab 2 m leiser, 30 m still, Kruemmung 1,5)."""
    return 1.0 if meter <= 2 else (1 - (meter - 2) / 28) ** 1.5


# 7 m am Boden, Ohren rund 1,6 m hoch
ANSAGE_LAUT = KLANG * naehe(math.hypot(7.0, 1.6))
ABSPRUNG = 42 / 60.0
SPITZE_MAX_DB = -1.5
# Vergleich in messwerte.md: was der Ghul heute von sich gibt
BESTAND = ["p1-ghul-ankuendigung.wav", "p1-ghul-entdecken.wav", "p1-ghul-entdecken-2.wav",
           "p1-ghul-sterben.wav", "p1-ghul-sterben-2.wav"]


def _monster():
    spec = importlib.util.spec_from_file_location("monster_bauen", REPO / "design" / "proben" / "audio" / "monster" / "bauen.py")
    m = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(m)
    return m


M = _monster()
SR = M.SR


def kehle(n, rng, f0, vokal, q, atem, jitter, shimmer, knarren):
    """Wie M.stimme (Impulszug durch drei Formanten plus Atem), ohne deren Ringschluss: dort bildet die Ableitung
    Sample 0 minus letztes Sample, ein Stoss am Anfang, der je nach Dateilaenge die Mischung Stimme/Atem verschiebt.
    M.stimme bleibt unveraendert, weil die angenommenen Ghul-Klaenge Byte fuer Byte daraus kommen."""
    quelle = []
    ph, periode, jit, amp = 0.0, 0, 1.0, 1.0
    for i in range(n):
        ph += f0(i / SR) * jit / SR
        if ph >= 1.0:
            ph -= 1.0
            periode += 1
            jit = 1 + jitter * rng.gauss(0, 1)
            amp = max(0.2, 1 + shimmer * rng.gauss(0, 1))
            if periode % 2:
                amp *= 1 - knarren
        quelle.append(amp * (math.sin(math.pi * ph / 0.6) ** 2 if ph < 0.6 else 0.0))
    quelle = [quelle[i] - (quelle[i - 1] if i else 0.0) for i in range(n)]
    luft = M.rauschen(n, rng)
    stim, hauch = [0.0] * n, [0.0] * n
    for k, gewicht in enumerate((1.0, 0.7, 0.4)):
        fk = (lambda t, k=k: vokal(t)[k])
        a = M.filt(quelle, "bp", fk, q[k])
        b = M.filt(luft, "bp", fk, q[k])
        stim = [s + gewicht * v for s, v in zip(stim, a)]
        hauch = [s + gewicht * v for s, v in zip(hauch, b)]
    return [s + atem * h for s, h in zip(M.norm(stim), M.norm(hauch))]


def knurren_a(seed=15811):
    """Hochziehen: eine knarrende Stimme, deren Tonhoehe bis zum Absprung beschleunigt steigt; der Mund geht auf."""
    rng = random.Random(seed)
    n = M.sek(0.92)

    def lauf(t):
        return min(1.0, t / ABSPRUNG)

    def f0(t):
        return 56 + 66 * lauf(t) ** 1.7

    def vokal(t):
        u = lauf(t) ** 1.4
        return (380 + 370 * u, 720 + 480 * u, 2300 + 300 * u)

    v = kehle(n, rng, f0, vokal, q=(5.0, 6.5, 8.0), atem=0.32, jitter=0.045, shimmer=0.2, knarren=0.38)
    # sofort da (12 ms, mit leichtem Nachdruck), dann mit Ton und offenem Mund lauter bis zum Absprung, in 0,13 s weg
    h = M.huelle(n, [(0.0, 0.0), (0.012, 1.0), (0.18, 0.8), (ABSPRUNG - 0.02, 1.0), (ABSPRUNG + 0.02, 0.9),
                     (ABSPRUNG + 0.08, 0.28), (ABSPRUNG + 0.13, 0.0)])
    x = M.mal(v, h, M.schwanken(n, rng, 7, 0.1))
    spitze = max(abs(y) for y in x)
    return M.fertig(M.saettigen([y / spitze for y in x], 2.0))


def rasseln_b(seed=15812):
    """Rasseln: tiefe Stimme mit viel Atem, gerollt; die Stoesse werden bis zum Absprung immer dichter."""
    rng = random.Random(seed)
    n = M.sek(0.92)

    def f0(t):
        return 47 + 9 * min(1.0, t / ABSPRUNG)

    def vokal(t):
        u = min(1.0, t / ABSPRUNG)
        return (360 + 90 * u, 780 + 120 * u, 1900)

    v = kehle(n, rng, f0, vokal, q=(3.5, 4.5, 6.0), atem=0.55, jitter=0.055, shimmer=0.25, knarren=0.3)
    # Rollen: Stossfolge 9 -> 26 Hz, Tiefe so, dass kein Stoss als neuer Einsatz zaehlt (Regel 2)
    am, ph = [], 0.0
    for i in range(n):
        lauf = min(1.0, i / SR / ABSPRUNG)
        ph += 9.0 * (26.0 / 9.0) ** lauf / SR
        welle = (0.5 + 0.5 * math.cos(M.TAU * ph)) ** 1.6
        am.append(0.40 + 0.60 * welle)
    h = M.huelle(n, [(0.0, 0.0), (0.012, 0.72), (0.30, 0.74), (ABSPRUNG - 0.02, 1.0), (ABSPRUNG + 0.02, 0.9),
                     (ABSPRUNG + 0.08, 0.26), (ABSPRUNG + 0.13, 0.0)])
    x = M.mal(v, am, h)
    spitze = max(abs(y) for y in x)
    return M.fertig(M.saettigen([y / spitze for y in x], 1.6))


FASSUNGEN = {"a": ("ghul-sprung-a.wav", knurren_a), "b": ("ghul-sprung-b.wav", rasseln_b)}


def auf_lautheit(x, ziel_lufs, ordner):
    """Skaliert auf dieselbe lauteste 400 ms (LUFS) wie das heutige Ausholen, Spitze hoechstens SPITZE_MAX_DB."""
    p = Path(ordner) / "roh.wav"
    spitze = max(abs(v) for v in x)
    x = [v * 0.5 / spitze for v in x]
    M.schreibe(str(p), x)
    spielmix._GEMESSEN.clear()
    ist = spielmix.momentan(p)[0]
    faktor = 10 ** ((ziel_lufs - ist) / 20)
    faktor = min(faktor, 10 ** (SPITZE_MAX_DB / 20) / 0.5)
    return [v * faktor for v in x]


def bauen(ziel):
    ziel = Path(ziel)
    soll = spielmix.momentan(AUSHOLEN)[0]
    with tempfile.TemporaryDirectory() as t:
        for name, f in FASSUNGEN.values():
            M.schreibe(str(ziel / name), auf_lautheit(f(), soll, t))


def pruefsummen(ordner):
    return {name: hashlib.sha256((Path(ordner) / name).read_bytes()).hexdigest() for name, _ in FASSUNGEN.values()}


# ---------------------------------------------------------------- Messen
def huellkurve_db(x, fenster=0.010, schritt=0.005):
    w, s = int(fenster * SR), int(schritt * SR)
    voll = [0.0] * w + x
    return [10 * math.log10(sum(v * v for v in voll[i:i + w]) / w + 1e-12) for i in range(w, len(voll) - w + 1, s)]


def einsaetze(x, fenster):
    """Regel 2: Stellen, an denen der Pegel innerhalb von 50 ms um mehr als 8 dB steigt (hoerbar: bis 30 dB unter max).
    Fenster 10 ms zaehlt bei tiefen, knarrenden Stimmen einzelne Schwingungen mit; 30 ms fasst sie zusammen."""
    e = [-120.0] * 10 + huellkurve_db(x, fenster)
    lauteste, zeiten, letzte = max(e), [], -99
    for i in range(10, len(e)):
        if e[i] > lauteste - 30 and e[i] - min(e[i - 10:i]) > 8:
            if i - letzte > 10:
                zeiten.append((i - 10) * 0.005)
            letzte = i
    return zeiten


def bis_pegel(x, unter_max=10.0):
    """Sekunden bis zum ersten 10-ms-Fenster, das hoechstens `unter_max` dB unter dem lautesten liegt."""
    e = huellkurve_db(x)
    grenze = max(e) - unter_max
    return next(i for i, v in enumerate(e) if v >= grenze) * 0.005


def spektrum_kennzahlen(x):
    summe = [0.0] * (KA.N // 2)
    for ab in range(0, max(1, len(x) - KA.N // 2), KA.N // 2):
        p = KA.spektrum(x, ab / SR)
        summe = [a + b for a, b in zip(summe, p)]
    ges = sum(summe) + 1e-30
    hz = SR / KA.N
    schwerpunkt = sum(i * hz * p for i, p in enumerate(summe)) / ges

    def anteil(von, bis):
        return 100 * sum(summe[int(von / hz):int(bis / hz)]) / ges

    return schwerpunkt, anteil(0, 300), anteil(300, 2000), anteil(2000, SR / 2)


def grundton(x, ab, dauer=0.12):
    """Tonhoehe der Stimmritze per Autokorrelation (35 bis 250 Hz) ab Sekunde `ab`; None ohne klare Periode."""
    q = 8
    rate = SR / q
    tief = M.filt(M.filt(x[M.sek(ab):M.sek(ab + dauer + 0.04)], "lp", 500), "lp", 500)
    d = [abs(v) for v in tief[::q]]          # Huellkurve der Stimmimpulse
    mittel = sum(d) / len(d)
    d = [v - mittel for v in d]
    n = int(dauer * rate)
    werte = []
    for lag in range(int(rate / 250), int(rate / 35) + 1):
        a, b = d[:n], d[lag:lag + n]
        m = min(len(a), len(b))
        oben = sum(a[i] * b[i] for i in range(m))
        unten = math.sqrt(sum(a[i] ** 2 for i in range(m)) * sum(b[i] ** 2 for i in range(m))) + 1e-12
        werte.append((oben / unten, rate / lag))
    beste = max(w for w, _ in werte)
    # die kuerzeste Periode, die fast so gut passt wie die beste (sonst Unteroktave)
    kandidaten = [(w, f) for w, f in werte if w >= 0.85 * beste]
    f = max(kandidaten, key=lambda wf: wf[1])[1]
    return f if beste > 0.3 else None


def messen(pfad):
    x = KA.lese(pfad)
    spielmix._GEMESSEN.clear()
    momentan, _, spitze = spielmix.momentan(pfad)
    rms = 20 * math.log10(M.rms(x) + 1e-12)
    ende = 20 * math.log10(max(abs(v) for v in x[-M.sek(0.05):]) + 1e-12)
    schwer, tief, mitte, hoch = spektrum_kennzahlen(x)
    return {"laenge": len(x) / SR, "spitze": spitze, "rms": rms, "lufs": momentan, "schwer": schwer, "tief": tief,
            "mitte": mitte, "hoch": hoch, "t10": bis_pegel(x), "einsaetze": f"{len(einsaetze(x, 0.030))} / {len(einsaetze(x, 0.010))}", "ende": ende,
            "gipfel": max(range(len(e := huellkurve_db(x, 0.05))), key=e.__getitem__) * 0.005}


def tabelle(zeilen):
    z = ["| Datei | Länge s | Spitze dBFS | RMS dBFS | lauteste 400 ms LUFS | Schwerpunkt Hz | <300 Hz % | 300–2000 Hz % "
         "| >2000 Hz % | da nach s (−10 dB) | lauteste Stelle s | Einsätze (30 / 10 ms) | letzte 50 ms dBFS |",
         "|" + "---|" * 13]
    for name, m in zeilen:
        z.append(f"| {name} | {m['laenge']:.2f} | {m['spitze']:.1f} | {m['rms']:.1f} | {m['lufs']:.1f} | {m['schwer']:.0f} "
                 f"| {m['tief']:.0f} | {m['mitte']:.0f} | {m['hoch']:.0f} | {m['t10']:.3f} | {m['gipfel']:.2f} "
                 f"| {m['einsaetze']} | {m['ende']:.0f} |")
    return "\n".join(z)


def im_mix():
    """Abstand zur Katakomben-Musik und zum Pistolenschuss im selben Fenster, mit den Lautstaerken des Spiels."""
    rate = KF.SR
    ab = round(MUSIK_AB * rate)
    musik = KF.musik(ab + 3 * rate)[0][ab:]

    def pegel(x, von, dauer):
        teil = x[von:von + dauer]
        return 10 * math.log10(sum(v * v for v in teil) / dauer + 1e-12)

    def klang(pfad, laut):
        return [v * laut / 32768 for v in KF.lies(str(pfad))]

    fenster = rate // 10
    schuss = klang(SCHUSS, KLANG)
    z = ["| Datei (aus 7 m) | erste 100 ms gegen Musik dB | erste 0,3 s gegen Musik dB | bei 0,6 s gegen Musik dB "
         "| erste 100 ms gegen Pistolenschuss dB |", "|---|---|---|---|---|"]
    for name, pfad in (("a Hochziehen", HIER / "ghul-sprung-a.wav"), ("b Rasseln", HIER / "ghul-sprung-b.wav"),
                       ("heutiges Ausholen", AUSHOLEN)):
        x = klang(pfad, ANSAGE_LAUT)
        werte = [pegel(x, von, d) - pegel(musik, von, d)
                 for von, d in ((0, fenster), (0, 3 * fenster), (6 * fenster, fenster))]
        werte.append(pegel(x, 0, fenster) - pegel(schuss, 0, fenster))
        z.append(f"| {name} | " + " | ".join(f"{w:+.1f}" for w in werte) + " |")
    return "\n".join(z)


SCHWAECHEN = """## Schwächen und offene Punkte

- Beide sind am Anfang rund 21 bis 23 dB lauter als das heutige Ausholen. Gewollt, damit die Ansage früh da ist; der Mensch
  hat aber die Skelett-Vorbereitung 9 dB leiser gewollt. Wenn zu laut: ein Faktor, ohne den Klang zu ändern.
- a ist wie das Entdecken eine stimmhafte Ghul-Kehle. Unterschieden durch den Anstieg (56 → 122 Hz) und den Abriss.
- b wird mit Stößen schneller, so wie der Schrei der Fledermaus (dort weit höher). Die Stöße sind nur wenige dB tief und
  können in der Musik verschwimmen.
- Ein Pistolenschuss im selben Augenblick liegt rund 10 dB darüber und verdeckt den Anfang.
- Beide enden mit dem Absprung (Tick 42), der Treffer kommt 0,4 s später in die Stille. Soll der Laut bis zum Treffer
  tragen, ist das ein Parameter.
- Wird die Ansage durch Treffer abgebrochen, muss der Einbau den Laut stoppen (Code, nicht Teil der Probe)."""


def spektrogramme():
    """Ein Blatt: oben heutiges Ausholen, darunter a und b, alle auf 1,0 s Zeitachse."""
    dateien = [AUSHOLEN] + [HIER / name for name, _ in FASSUNGEN.values()]
    ein, kette = [], ""
    for i, d in enumerate(dateien):
        ein += ["-i", str(d)]
        kette += (f"[{i}:a]apad,atrim=0:1.0,showspectrumpic=s=600x200:legend=0:scale=log:fscale=log:stop=8000,"
                  f"drawtext=fontfile='C\\:/Windows/Fonts/arialbd.ttf':text='{['heute Ausholen', 'a', 'b'][i]}'"
                  f":fontcolor=white:fontsize=18:x=8:y=6[s{i}];")
    kette += "[s0][s1][s2]vstack=inputs=3"
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-nostdin", *ein, "-filter_complex", kette, "-frames:v", "1",
                    str(HIER / "spektrogramme.png")], check=True, timeout=300)


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--pruefen", action="store_true")
    a = p.parse_args()
    if a.pruefen:
        with tempfile.TemporaryDirectory() as t:
            bauen(t)
            neu = pruefsummen(t)
        alt = dict(z.split()[::-1] for z in (HIER / "wav.sha256").read_text().splitlines())
        falsch = [n for n in neu if neu[n] != alt.get(n)]
        print("Abweichung: " + ", ".join(falsch) if falsch else f"{len(neu)} Dateien bytegleich")
        sys.exit(1 if falsch else 0)
    bauen(HIER)
    (HIER / "wav.sha256").write_text("".join(f"{h}  {n}\n" for n, h in pruefsummen(HIER).items()), encoding="ascii", newline="\n")
    zeilen = [("a Hochziehen", messen(HIER / "ghul-sprung-a.wav")), ("b Rasseln", messen(HIER / "ghul-sprung-b.wav"))]
    zeilen += [(n, messen(AUDIO / n)) for n in BESTAND]
    x = KA.lese(HIER / "ghul-sprung-a.wav")
    ton = ["Grundton a, gemessen bei 0,05 / 0,30 / 0,55 s: "
           + " / ".join(f"{grundton(x, t):.0f} Hz" for t in (0.05, 0.30, 0.55))
           + ". Laut Skript: a zieht 56 → 122 Hz, b bleibt bei 47 → 56 Hz (am gerollten Signal nicht sauber messbar), "
             "heutiges Ausholen 60 → 70 Hz (Anschwellen über 1 s), Entdecken 75 → 105 → 70 Hz (Bogen)."]
    ton.append("\n## Im Spielmix\n\n" + im_mix())
    ton.append("\n" + SCHWAECHEN)
    text = ("# Messwerte Ansage Ghul-Sprung (#1581)\n\nErzeugt von `bauen.py`. Gemessen, nicht gehört.\n\n"
            + tabelle(zeilen) + "\n\n" + "\n".join(ton) + "\n\n![Spektrogramme](spektrogramme.png)\n")
    (HIER / "messwerte.md").write_text(text, encoding="utf-8", newline="\n")
    spektrogramme()
    print(text)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    main()
