"""Messwerte der Probe #1567: schreibt messwerte.md und je Datei spektrogramm-<name>.png.

    python -B messen.py
"""
import math
import subprocess
import sys
from pathlib import Path

HIER = Path(__file__).resolve().parent
STAMM = HIER.parents[3]
sys.path.insert(0, str(STAMM / "tools" / "audio"))
sys.path.append(str(STAMM / "tools"))
import arbeitsordner  # noqa: E402,F401
from spielmix import momentan  # noqa: E402

ASSETS = STAMM / "assets" / "audio"
SR = 44100
NORMAL_DB = 20 * math.log10(0.631 * 0.7)     # RestVolume x MasterVolume
BAENDER = (("unter 300 Hz", None, 300), ("300-1000 Hz", 300, 1000), ("1-3 kHz", 1000, 3000), ("ueber 3 kHz", 3000, None))
RUF = [HIER / f"{n}.wav" for n in ("a-1-ankuendigung", "a-2-auftauchen", "b-1-ankuendigung", "b-2-auftauchen")]
VERGLEICH = [ASSETS / f"{n}.wav" for n in ("lichtring-ankuendigung", "lichtring-ausloesung", "p1-ghul-ankuendigung",
                                           "p1-gorm-ankuendigung-wurf", "p1-schuss-1", "p1-treffer-1", "p1-ghul-sterben")]
KAMPF = ("p1-schuss-1", "p1-treffer-1", "p1-ghul-entdecken", "p1-ghul-ankuendigung", "p1-ghul-sterben")


def dekodiere(pfad, filter_=None):
    befehl = ["ffmpeg", "-v", "error", "-i", str(pfad)]
    if filter_:
        befehl += ["-af", filter_]
    befehl += ["-ac", "1", "-ar", str(SR), "-f", "s16le", "-"]
    roh = subprocess.run(befehl, capture_output=True, check=True).stdout
    return [v / 32768.0 for v in memoryview(roh).cast("h")]


def db(v):
    return 20 * math.log10(max(v, 1e-6))


def rms(x):
    return math.sqrt(sum(v * v for v in x) / max(1, len(x)))


def band(pfad, lo, hi):
    teile = []
    if lo:
        teile += [f"highpass=f={lo}"] * 2
    if hi:
        teile += [f"lowpass=f={hi}"] * 2
    return dekodiere(pfad, ",".join(teile))


def fenster(x, sekunden=0.1):
    n = int(sekunden * SR)
    return [db(rms(x[i:i + n])) for i in range(0, max(1, len(x) - n + 1), n)]


def einsaetze(x):
    """Stellen, an denen der 10-ms-Pegel innerhalb von 50 ms um mehr als 8 dB steigt (Audio Bible Regel 2)."""
    n = SR // 100
    p = [-90.0] * 5 + [max(-90.0, db(rms(x[i:i + n]))) for i in range(0, len(x) - n + 1, n)]
    stellen = []
    for i in range(5, len(p)):
        if p[i] > -50 and p[i] - min(p[i - 5:i]) > 8:
            if not stellen or i - stellen[-1] > 5:
                stellen.append(i)
            else:
                stellen[-1] = i
    return [round((i - 5) * 0.01, 2) for i in stellen]


def quantil(werte, q):
    w = sorted(werte)
    return w[min(len(w) - 1, int(q * len(w)))]


def hoerweite(meter):
    """Lautstaerke nach Entfernung wie Hearing (nah 2 m, Reichweite 30 m, Rolloff 1.5)."""
    t = min(1.0, max(0.0, (meter - 2.0) / 28.0))
    return db((1.0 - t) ** 1.5)


def spektrogramm(pfad):
    ziel = HIER / f"spektrogramm-{pfad.stem}.png"
    subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", str(pfad), "-lavfi",
                    "apad=whole_dur=2.2,showspectrumpic=s=480x270:legend=1:stop=6000:fscale=lin:drange=90", str(ziel)],
                   check=True)
    return ziel.name


def main():
    z = ["# Messwerte #1567: Ruf des Gruftwaechters", "",
         "Gemessen an den Dateien und in Spielfaktoren; gehoert worden ist nichts, die Zahlen sagen nicht, ob es gut",
         "klingt. Neu bauen: `python -B bauen.py`, `python -B messen.py`. Filme: `film.py` (Aufruf im Kopf).", "",
         "## Fassungen", "",
         "| Klang | A: die Stimme | B: das Eisen |", "|---|---|---|",
         "| Ankuendigung (2 s) | hohle Kehle wie beim Tod des Waechters, aber steigend (eine Quinte) und mit oeffnendem "
         "Mund (u nach a), darunter reissender Boden | unharmonisch singendes Eisen, eine Terz aufwaerts, pulst immer "
         "schneller, darunter leises Grollen |",
         "| Schlusspunkt (0,6 s) | Erde bricht auf: dumpfer Stoss und Brocken, ohne Ton | kurzer Eisenschlag auf den "
         "Toenen des Endes, etwas Geroell |", "",
         "Beide steigen ohne zweiten Einsatz bis zu dem Tick an, in dem die Ghule auftauchen, und fallen dann in 0,12 s "
         "auf null. Beim Abbruch blendet der Film die Ankuendigung in 0,12 s aus.", "",
         "## Schwaechen", "",
         "- Die erste halbe Sekunde liegt unter Schuss, Hieb und Ghul-Klaengen (4 bis 26 dB darunter im Band "
         "300-3000 Hz); erkennbar wird der Ruf im Kampf vor allem in der zweiten Haelfte.",
         "- B hat oberhalb von 1,5 kHz wenig; ihr Schlusspunkt hat abklingende Teiltoene und kann als Glocke oder "
         "Blech gehoert werden.",
         "- A ist eine synthetische Stimme und kann als Summen oder Brummen statt als Rufen gehoert werden.",
         "- Die Armhaltung (beide Arme) ist noch nicht auf dem Zweig; die Filme zeigen die bisherige Haltung.",
         "- Im Spiel haelt `SoundPlayer` einen Klang hart an (`StopSound`); das Ausblenden beim Abbruch braucht beim "
         "Einbau Code.", "",
         "## Je Datei", "",
         "Spiel = lauteste 400 ms in der Datei plus RestVolume 0,631 x MasterVolume 0,7 (-7,1 dB), am Ohr (bis 2 m).", "",
         "| Datei | Laenge s | Spitze dBFS | Mittel dBFS | LUFS Datei | LUFS Spiel | letzte 50 ms dBFS | Einsaetze bei s |",
         "|---|---|---|---|---|---|---|---|"]
    for pfad in RUF + VERGLEICH:
        x = dekodiere(pfad)
        lufs = momentan(pfad)[0]
        spitze = db(max(map(abs, x)))
        z.append(f"| {pfad.stem} | {len(x) / SR:.2f} | {spitze:.1f} | {db(rms(x)):.1f} | {lufs:.1f} | {lufs + NORMAL_DB:.1f}"
                 f" | {db(rms(x[-SR // 20:])):.0f} | {', '.join(str(v) for v in einsaetze(x)) or '-'} |")
    z += ["", "Uebersteuerung: kein Sample der neuen Dateien ueber -1,5 dBFS (Spalte Spitze).", "",
          "## Verlauf der Ankuendigung (Effektivwert je 0,25 s, dBFS in der Datei)", "",
          "| Datei | " + " | ".join(f"{i * 0.25:.2f}" for i in range(9)) + " |", "|---" * 10 + "|"]
    for pfad in (RUF[0], RUF[2], VERGLEICH[0]):
        werte = fenster(dekodiere(pfad), 0.25)
        werte = (werte + [None] * 9)[:9]
        z.append(f"| {pfad.stem} | " + " | ".join("-" if v is None else f"{v:.0f}" for v in werte) + " |")
    z += ["", "## Frequenzverteilung (Anteil am Gesamtpegel, dB)", "",
          "| Datei | " + " | ".join(b[0] for b in BAENDER) + " |", "|---" * (len(BAENDER) + 1) + "|"]
    for pfad in RUF + VERGLEICH[:3]:
        ganz = rms(dekodiere(pfad))
        z.append(f"| {pfad.stem} | " + " | ".join(f"{db(rms(band(pfad, lo, hi)) / ganz):.1f}" for _, lo, hi in BAENDER) + " |")

    z += ["", "## Verdeckung im Spielmix", "",
          "Band 300-3000 Hz, Fenster 100 ms, in Spielfaktoren. Zahl: Klang minus Stoerer in dB (positiv = Klang darueber).",
          f"Klang bei 5 m ({hoerweite(5):.1f} dB, Abstand im Filmclip) und bei 12 m ({hoerweite(12):.1f} dB).",
          "Musik: Katakomben ueber das ganze Stueck, Median und das laute Zehntel (90-%-Wert) der Fenster.",
          "Kampf: lautestes 100-ms-Fenster des jeweiligen Klangs am Ohr (schlimmster Fall, dauert nur kurz).", ""]
    musik = [v + NORMAL_DB for v in fenster(band(ASSETS / "musik-katakomben.ogg", 300, 3000))]
    kampf = {n: max(fenster(band(ASSETS / f"{n}.wav", 300, 3000))) + NORMAL_DB for n in KAMPF}
    z.append(f"Musik im Band: Median {quantil(musik, 0.5):.0f} dBFS, 90 % {quantil(musik, 0.9):.0f} dBFS.")
    z += ["", "| Datei | Abstand | Abschnitt | gegen Musik Median | gegen Musik 90 % | "
          + " | ".join(f"gegen {n}" for n in KAMPF) + " |", "|---" * (5 + len(KAMPF)) + "|"]
    for pfad in (RUF[0], RUF[2], VERGLEICH[0], RUF[1], RUF[3]):
        werte = fenster(band(pfad, 300, 3000))
        ansage = "ankuendigung" in pfad.stem
        abschnitte = (("0-0,5 s", werte[0:5]), ("0,5-1 s", werte[5:10]), ("1-2 s", werte[10:20])) if ansage \
            else (("erste 0,3 s", werte[0:3]),)
        for meter in (5, 12):
            for name, teil in abschnitte:
                if not teil:
                    continue
                pegel = 10 * math.log10(sum(10 ** (v / 10) for v in teil) / len(teil)) + NORMAL_DB + hoerweite(meter)
                z.append(f"| {pfad.stem} | {meter} m | {name} | {pegel - quantil(musik, 0.5):+.0f} | "
                         f"{pegel - quantil(musik, 0.9):+.0f} | " + " | ".join(f"{pegel - kampf[n]:+.0f}" for n in KAMPF) + " |")
    z += ["", "## Spektrogramme (bis 6 kHz, Zeitachse 2,2 s)", ""]
    for pfad in RUF + VERGLEICH[:1]:
        bild = spektrogramm(pfad)
        z += [f"### {pfad.stem}", "", f"![{pfad.stem}]({bild})", ""]
    (HIER / "messwerte.md").write_text("\n".join(z) + "\n", encoding="utf-8", newline="\n")
    print("\n".join(z[:-18]))


if __name__ == "__main__":
    main()
