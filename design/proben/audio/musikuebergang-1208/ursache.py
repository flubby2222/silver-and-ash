#!/usr/bin/env python3
"""Misst, warum der Rueckweg von „Jagd im Ascheregen" zur Katakomben-Musik nicht passt (Issue #1208).

    python -X utf8 design/proben/audio/musikuebergang-1208/ursache.py --spuren tmp/spuren

Braucht spuren.py vorher. Schreibt nur auf die Konsole (Markdown).
"""
import argparse
import json
import math
from array import array
from collections import Counter
from pathlib import Path

import lib as L

KATA = L.REPO / "assets" / "audio" / "musik-katakomben.ogg"
JAGD_OGG_REF = "origin/feat/kampfmusik-einbau-1208:assets/audio/musik-jagd.ogg"
NAMEN = ["C", "Cis", "D", "Dis", "E", "F", "Fis", "G", "Gis", "A", "B", "H"]
# Akkorde je Takt des Stuecks (bauen_sanfter.hunt) und je 16 s der Katakomben (musik_erzeugen.KATA_CHORDS)
JAGD = [(40, 47, 55), (40, 47, 55), (36, 43, 52), (38, 45, 54), (40, 47, 55), (45, 52, 60), (36, 43, 52), (35, 42, 51)]
BODEN = [(40, 47, 52, 55), (40, 48, 52, 55), (40, 48, 52, 57), (42, 47, 50, 54)]


def pcs(akkord):
    return {n % 12 for n in akkord}


def reiben(a, b):
    """Toene, die im Halbton gegeneinander stehen."""
    return sorted({(x, y) for x in a for y in b if (x - y) % 12 in (1, 11) and x not in b and y not in a})


def akkorde():
    z = ["### Harmonie beim Zurueck (aus den Noten berechnet)", ""]
    falsch = gesamt = gleich = 0
    paare = Counter()
    for takt in range(40):                       # Wechsel auf jeder Taktgrenze des Kampfstuecks
        for phase in range(32):                  # Katakomben an beliebiger Stelle (2-s-Schritte)
            reibung = 0
            for s in (0, 1, 2, 3):               # die 4 s Ueberblendung
                jagd = pcs(JAGD[(takt + s // 2) % 8])
                unten = pcs(BODEN[((phase * 2 + s) % 64) // 16])
                gesamt += 1
                r = reiben(jagd, unten)
                if r:
                    falsch += 1
                    for x, y in r:
                        paare[f"{NAMEN[x]} gegen {NAMEN[y]}"] += 1
                if jagd == unten:
                    gleich += 1
    z.append(f"- Sekunden der Ueberblendung mit mindestens einem Halbton-Gegeneinander: {100 * falsch / gesamt:.0f} %")
    z.append(f"- Sekunden, in denen beide genau denselben Akkord spielen: {100 * gleich / gesamt:.0f} %")
    z.append("- haeufigste Paare: " + ", ".join(f"{p} ({100 * n / gesamt:.0f} %)" for p, n in paare.most_common(4)))
    return z


def anschlaege_im_wechsel(ereignisse):
    """Wie viele Toene des Kampfstuecks beginnen in den 4 s der Ueberblendung (Mittel ueber alle 40 Taktgrenzen)?"""
    zahl = Counter()
    for takt in range(40):
        for t, art in ereignisse:
            if 0 <= (t - takt * 4) % 160 < 8:
                zahl[art] += 1
    return {k: v / 40 for k, v in zahl.items()}


def uebergang(jagd, kata, takt, phase, vorlauf=4.0, dauer=4.0, nachlauf=8.0):
    """Der heutige Wechsel: lineare Ueberblendung ab der Taktgrenze (Sekunde takt*2 des Stuecks)."""
    T = vorlauf
    lang = vorlauf + nachlauf
    a = L.stille(lang)
    b = L.stille(lang)
    L.lege(a, 0.0, jagd, ab=(takt * 2 - T) % 80, huelle=L.rampe(1.0, 0.0, T, dauer))
    L.lege(b, 0.0, kata, ab=(phase - T) % 64, huelle=L.rampe(0.0, 1.0, T, dauer))
    summe = array("f", (p + q for p, q in zip(a, b)))
    return a, b, summe


def teil(x, von, bis):
    return x[2 * round(von * L.SR):2 * round(bis * L.SR)]


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--spuren", required=True)
    o = p.parse_args()
    S = Path(o.spuren)
    jagd = L.lies(S / "jagd.wav", L.SPIEL)
    kata = L.lies(KATA, L.SPIEL)
    ereignisse = json.loads((S / "ereignisse.json").read_text(encoding="utf-8"))["jagd"]
    print("## Ursache: Messungen")
    print()
    import subprocess
    roh = subprocess.run(["git", "show", JAGD_OGG_REF], cwd=L.REPO, check=True, capture_output=True).stdout
    tmp = S / "ref-jagd.ogg"
    tmp.write_bytes(roh)
    ref = L.lies(tmp, L.SPIEL)
    rest = array("f", (p - q for p, q in zip(jagd, ref)))
    print(f"Gegenprobe: neu gerechnete Mischung minus eingebaute OGG = {L.spitze_rms(rest)[1] - L.spitze_rms(ref)[1]:.1f} dB "
          "(Vorbis-Rauschen; die Spuren geben das Stueck wieder).")
    summe = array("f", bytes(len(jagd) * 4))
    for name in ("schlagzeug", "bass", "melodie", "flaeche"):
        x = L.lies(S / f"{name}.wav", L.SPIEL)
        summe = array("f", (p + q for p, q in zip(summe, x)))
    rest = array("f", (p - q for p, q in zip(summe, jagd)))
    print(f"Gegenprobe: Summe der vier Spuren minus Mischung = {L.spitze_rms(rest)[1] - L.spitze_rms(jagd)[1]:.1f} dB.")
    print()

    print("### Tempo, Lautheit, Klang (beide in Spiellautstaerke)")
    print()
    print("| | Katakomben | Jagd im Ascheregen |")
    print("|---|---|---|")
    zeilen = {}
    for name, x, dauer in (("k", kata, 64.0), ("j", jagd, 80.0)):
        env = L.huellkurve(x)
        s = sorted(env)
        zeilen[name] = dict(lufs=L.lufs(x), mmax=max(v for _, v in L.momentan(x)), spitze=L.spitze_rms(x)[0],
                            rms=L.spitze_rms(x)[1], schwer=L.schwerpunkt(x), b=L.baender(x),
                            an=L.anschlaege(env) / dauer, hub=s[int(len(s) * .9)] - s[int(len(s) * .1)])
    k, j = zeilen["k"], zeilen["j"]
    print("| Tempo (aus dem Bau-Skript) | 60 BPM, kein Schlagzeug | 120 BPM |")
    print(f"| Lautheit ganzes Stueck (LUFS) | {k['lufs']:.1f} | {j['lufs']:.1f} |")
    print(f"| lauteste 400 ms (LUFS) | {k['mmax']:.1f} | {j['mmax']:.1f} |")
    print(f"| Spitze (dBFS) | {k['spitze']:.1f} | {j['spitze']:.1f} |")
    print(f"| Spitze ueber Effektivwert (dB) | {k['spitze'] - k['rms']:.1f} | {j['spitze'] - j['rms']:.1f} |")
    print(f"| harte Einsaetze je Sekunde (+6 dB in 30 ms) | {k['an']:.2f} | {j['an']:.2f} |")
    print(f"| Pegelhub 10-ms-Werte, 90. gegen 10. Perzentil (dB) | {k['hub']:.1f} | {j['hub']:.1f} |")
    print(f"| Spektrum-Schwerpunkt, Median (Hz) | {k['schwer']:.0f} | {j['schwer']:.0f} |")
    for b in k["b"]:
        print(f"| Band {b} Hz (dB unter gesamt) | {k['b'][b]:.1f} | {j['b'][b]:.1f} |")
    print()
    for zeile in akkorde():
        print(zeile)
    print()

    print("### Was an der Schnittstelle gleichzeitig klingt (4 s Ueberblendung, Mittel ueber alle 40 Taktgrenzen)")
    print()
    an = anschlaege_im_wechsel(ereignisse)
    print("- Einsaetze des Kampfstuecks, die noch beginnen: " + ", ".join(
        f"{n} {an.get(a, 0):.0f}" for n, a in (("Kick", "kick"), ("Hi-Hat", "hat"), ("Zupfer", "pluck"), ("Bass", "bass"),
                                                ("Tom", "tom"), ("tiefe Stimme", "ash"))))
    print("- in den Katakomben im selben Zeitraum: kein Schlagzeug; Chor gehalten, hoechstens ein Glockenschlag oder ein "
          "Herzschlag-Paar.")
    # Lautheit im Wechsel: Mittel ueber mehrere Taktgrenzen und Katakomben-Stellen
    faelle = [(t, ph) for t in (6, 13, 18, 29, 34) for ph in (4, 20, 36, 52)]
    mitte, grenze6, grenze12, kick_ueber = [], [], [], []
    for takt, phase in faelle:
        a, b, s = uebergang(jagd, kata, takt, phase)
        w = lambda x, v, z: 10 * math.log10(10 ** (L.spitze_rms(teil(x, v, z))[1] / 10))
        vorher = L.lufs(teil(s, 0, 4))
        in_der_mitte = L.lufs(teil(s, 5.5, 6.5))
        nachher = L.lufs(teil(s, 8, 12))
        mitte.append((vorher, in_der_mitte, nachher))
        for liste, db in ((grenze6, 6), (grenze12, 12)):
            zeit = next((u / 10 for u in range(40, 90) if w(a, u / 10, u / 10 + .5) < w(b, u / 10, u / 10 + .5) - db), 9.0)
            liste.append(zeit - 4.0)
        kick_ueber.append(L.spitze_rms(teil(a, 6, 7))[0] - L.spitze_rms(teil(b, 6, 7))[0])
    m = lambda werte: sum(werte) / len(werte)
    print(f"- Lautheit: 4 s davor {m([v[0] for v in mitte]):.1f}, Mitte der Ueberblendung {m([v[1] for v in mitte]):.1f}, "
          f"4 s danach {m([v[2] for v in mitte]):.1f} LUFS ({len(faelle)} Faelle)")
    print(f"- Kampfstueck liegt erst {m(grenze6):.1f} s nach Beginn der Blende 6 dB unter den Katakomben, "
          f"{m(grenze12):.1f} s nach Beginn 12 dB darunter")
    print(f"- Spitzen des Kampfstuecks in Sekunde 2 bis 3 der Blende: {m(kick_ueber):+.1f} dB gegen die Spitzen der Katakomben")
    print()
    print("### Zeit (Werte des Einbaus)")
    print("- 6,0 s Nachlauf, nachdem kein Gegner mehr hinter dem Spieler her ist, 0 bis 2,0 s bis zur Taktgrenze, 4,0 s Blende: 10,0 bis 12,0 s bis zur Ruhe.")


if __name__ == "__main__":
    main()
