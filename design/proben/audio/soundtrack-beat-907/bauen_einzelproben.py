"""Einzelproben Hub-Stueck r9-b (Issue #907): jede Klangquelle des Stuecks solo, so wie sie im Stueck klingt.

Aufruf:  python bauen_einzelproben.py --aus <ordner> --tmp <ordner>
Umgebungsvariable SILVERASH_MUSIK_CACHE: Ordner mit roh-r8.pkl (Chorbett, Bass, Motiv; erzeugt von `bauen_r10.py --pegel`).

Ausgang ist `bauen_r9.STUFEN["b"]` (r9-b), also Kit `bauen_r5.kit5a`, 120 BPM, dieselben Samen. Je Quelle dieselbe Kette wie im Stueck:
  Schlagwerk, Hi-Hat: Pan (Hi-Hat 0,3), Hall (Send 0,10, Anteil 0,7), Gleichanteil weg, Spitze -3 dB, PS1-Kette (22,05 kHz, ADPCM).
  Stoss/Bass: Pan Mitte, kein Hall, Gleichanteil weg, Spitze -3 dB, PS1-Kette.
  Chorflaeche, Glocke: Pan, Hall (Send 0,5, Anteil 0,7), Gleichanteil weg, Spitze -3 dB, PS1-Kette. Chorflaeche mit Haas-Versatz 13 ms.
  Chor-Motiv: Pan 0,15, Hall (Send 0,5, Anteil 0,7), Gleichanteil weg, KEINE PS1-Kette (wie im Stueck, MOTIV_NACH_KETTE).
Die Ausschnitte tonaler Stimmen werden aus der Spur des Stuecks geschnitten (mit vier bis acht Sekunden Vorlauf fuer den Hall), die Schlaege aus
dem Kit mit denselben Klangdateien, Tonhoehen und Anschlagsstaerken wie im Stueck (Hi-Hat: Wechsel 0,55 / 0,28 wie im Stueck).
Danach wird JEDE Datei einzeln auf -20 LUFS gebracht (Spitze hoechstens -1 dBFS); die Verstaerkung steht in `liste.md`. Das ist nur fuer die
Erkennbarkeit, nicht die Mischung.
"""
import argparse
import json
import math
import os
import pickle
import re
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r9 as B9  # noqa: E402,I001
import bauen_r8 as B8  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r3 as R  # noqa: E402
import bauen_r6 as B6  # noqa: E402
import ambiente_hp3 as AMB  # noqa: E402
import messen_r11 as M  # noqa: E402
from synth import SR, add_wrapped, n_of, write_wav, zeros  # noqa: E402

K = B7.K
ZIEL_LUFS = -20.0
SPITZE_MAX_DB = -1.0
GAINS = {"kick": 1.0, "snare": 0.8, "ghost": 0.8, "tomE": 0.9, "tomB": 0.9, "hat": 0.22}
NOTEN = ["C", "Cis", "D", "Dis", "E", "F", "Fis", "G", "Gis", "A", "B", "H"]


def notenname(m):
    return "%s%d" % (NOTEN[m % 12], m // 12 - 1)


def hz(m):
    return 440.0 * 2 ** ((m - 69) / 12.0)


def lin(db):
    return 10 ** (db / 20.0)


def takte(stellen):
    """1-basierte Takte, in denen etwas passiert, als Bereiche ('4-48', '9-16, 24')."""
    s = sorted(set(int(x) + 1 for x in stellen))
    teile, a, b = [], None, None
    for x in s:
        if a is None:
            a = b = x
        elif x == b + 1:
            b = x
        else:
            teile.append((a, b))
            a = b = x
    if a is not None:
        teile.append((a, b))
    return ", ".join(str(a) if a == b else "%d-%d" % (a, b) for a, b in teile)


def takte_ereignisse(ev, namen):
    return takte(int(t / R.BAR + 1e-9) for t, nm, g in ev if nm in namen)


# --- Ketten ----------------------------------------------------------------------------------------------------------

def mit_hall(dry, send):
    if not send:
        return dry
    wet = R.hall(dry, send)
    return [[a + K.WET * w for a, w in zip(d, ww)] for d, ww in zip(dry, wet)]


def skaliert_auf_spitze(chans, db=K.PEAK_DB):
    pk = max(abs(v) for c in chans for v in c)
    f = lin(db) / pk
    return [[v * f for v in c] for c in chans]


def kette(dry, send, ps1=True):
    """Hall (falls send), Gleichanteil weg, Spitze -3 dB, PS1-Kette (falls ps1)."""
    x = R.kein_gleichanteil(mit_hall(dry, send))
    x = skaliert_auf_spitze(x)
    return AMB.ps1_loop(x) if ps1 else x


def schneiden(chans, a, b, ein=0.004, aus=0.25):
    i0, i1 = n_of(a), n_of(b)
    out = [c[i0:i1] for c in chans]
    fi, fo = n_of(ein), n_of(aus)
    n = len(out[0])
    for c in out:
        for i in range(fi):
            c[i] *= 0.5 - 0.5 * math.cos(math.pi * i / fi)
        for j in range(fo):
            c[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / fo)
    return out


# --- Quellen ---------------------------------------------------------------------------------------------------------

def schlaege(kit, name, vel, pan_pos, send, anzahl=4, abstand=1.0, lead=0.1, tail=2.5, vels=None):
    """Vier Schlaege im Abstand 1 s aus dem Kit; Rueckgabe Stereo-Ausschnitt nach der Kette."""
    t0 = 2.0
    gesamt = t0 + abstand * (anzahl - 1) + tail + 4.0
    R.N = n_of(gesamt)
    buf = zeros(R.N)
    for i in range(anzahl):
        v = vels[i] if vels else vel
        add_wrapped(buf, kit[name], n_of(t0 + i * abstand), v * GAINS[name])
    dry = list(R.pan(buf, pan_pos))
    x = kette(dry, send)
    return schneiden(x, t0 - lead, t0 + abstand * (anzahl - 1) + tail)


def stoesse(kit, name, vel, anzahl=4, abstand=1.0, lead=0.1, tail=1.9):
    t0 = 2.0
    gesamt = max(t0 + abstand * (anzahl - 1) + tail + 4.0, 9.0)
    R.N = n_of(gesamt)
    buf = zeros(R.N)
    for i in range(anzahl):
        add_wrapped(buf, kit[name], n_of(t0 + i * abstand), vel)
    dry = list(R.pan(buf, 0.0))
    x = kette(dry, 0.0)
    return schneiden(x, t0 - lead, t0 + abstand * (anzahl - 1) + tail)


def ausschnitt_spur(x, a, b, vorlauf, art, pn=0.0, haas=False, send=0.0, ps1=True):
    """Ausschnitt [a, b] s aus einer Mono-Spur des Stuecks mit `vorlauf` s davor (Hall, Kette), danach Pan, Hall, Kette wie im Stueck."""
    s0 = max(0.0, a - vorlauf)
    seg = x[n_of(s0):n_of(b + 4.0)]
    R.N = len(seg)
    assert R.N >= n_of(8.0)
    dry = R.stereo(seg, 0.0, pn, haas=haas)
    y = kette(dry, send, ps1=ps1)
    return schneiden(y, a - s0, b - s0)


def glocke(m, vel, k, a=1.0, dauer=7.5):
    """Einzelner Glockenschlag mit dem Samen des Stuecks (K.bell(m, 8 s, vel, seed=k))."""
    n = K.bell(m, max(8.0, 7.0), vel, seed=k)
    R.N = n_of(a + 8.0 + 4.0 + 2.0)
    buf = zeros(R.N)
    add_wrapped(buf, n, n_of(a), 1.0)
    dry = list(R.stereo(buf, 0.0, R.PANS["bell"]))
    y = kette(dry, K.SEND)
    return schneiden(y, a - 0.05, a - 0.05 + dauer)


# --- Pegel, Messung --------------------------------------------------------------------------------------------------

def lufs_von(chans, tmp, name):
    p = Path(tmp) / (name + ".wav")
    write_wav(p, chans)
    try:
        return B9._lufs_datei(["-i", str(p)])
    finally:
        p.unlink()


def spitze_db(chans):
    return 20 * math.log10(max(abs(v) for c in chans for v in c) + 1e-12)


def schwerpunkt(chans):
    mono = [(a + b) / 2 for a, b in zip(*chans)]
    P = M.leistung_mittel(mono, N=8192, hop=8192)
    return M.schwerpunkt(P, 8192, fmin=100.0, fmax=16000.0)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    ap.add_argument("--tmp", required=True)
    a = ap.parse_args()
    out = Path(a.aus)
    out.mkdir(parents=True, exist_ok=True)
    B7.setup()
    B8.MIX0.update(R.MIX)
    kit = R.kit()
    cache = Path(os.environ["SILVERASH_MUSIK_CACHE"])
    rs, motiv_b = pickle.loads((cache / "roh-r8.pkl").read_bytes())
    ev = [(t, nm, g * GAINS[nm]) for t, nm, g in B7.drum_events7()]
    bass_ev = B7.bass_events7()
    bar = R.BAR

    # Pruefung: dieselben Glocken-Samen wie im Stueck
    bell_notes = [((c * B7.CYCLE + b) * bar, 8.0, m, v) for c in range(B7.BARS // B7.CYCLE) for b, m, v in B7.BELLS if (c, b) not in B7.BELL_SKIP]
    R.N = n_of(B7.BARS * bar)
    sumb = zeros(R.N)
    for k, (s, d, m, v) in enumerate(bell_notes):
        add_wrapped(sumb, K.bell(m, max(d, 7.0), v, seed=k), n_of(s), 1.0)
    abw = max(abs(x - y) for x, y in zip(sumb, rs["bell"]))
    print("Pruefung Glocken: max Abweichung Neuaufbau gegen Spur des Stuecks %.3g (Spitze der Spur %.3f)" % (abw, max(abs(v) for v in rs["bell"])), flush=True)
    glocken = {}
    for k, (s, d, m, v) in enumerate(bell_notes):
        glocken.setdefault(m, (k, v, []))[2].append(int(s / bar) + 1)

    proben = []   # (Dateiname, Name, Satz, Ton, Takte, Ausschnitt-Chans)

    def messe_dry(name):
        m = M.stimme(kit[name], name)
        return m

    # Schlagwerk
    m_kick = messe_dry("kick")
    proben.append(("kick", "Kick", "tiefer Paukenschlag mit kurzem Klick, Sinus faellt von 120 auf 41 Hz",
                   "Grundton %.1f Hz, Schwerpunkt %.0f Hz (trocken)" % (m_kick["f0"], m_kick["schwerp"]), takte_ereignisse(ev, ("kick",)) + " (voll ab 4)",
                   lambda: schlaege(kit, "kick", 1.0, 0.0, R.DRUM_SEND)))
    m_s = messe_dry("snare")
    proben.append(("snare", "Snare", "Snare mit Teppichrauschen und Stockanschlag, Koerper um 235 Hz",
                   "Koerper %.1f Hz, Schwerpunkt %.0f Hz (trocken)" % (m_s["f0"], m_s["schwerp"]), takte_ereignisse(ev, ("snare",)) + " (Takt 5 bis 10 blendet ein)",
                   lambda: schlaege(kit, "snare", 1.0, 0.0, R.DRUM_SEND)))
    m_g = messe_dry("ghost")
    proben.append(("geisterschlag", "Geisterschlag", "leiser, kurzer Snare-Schlag zwischen den Hauptschlaegen (hier mit Anschlagsstaerke 0,5, wie im Stueck)",
                   "Koerper %.1f Hz, Schwerpunkt %.0f Hz (trocken)" % (m_g["f0"], m_g["schwerp"]), takte_ereignisse(ev, ("ghost",)),
                   lambda: schlaege(kit, "ghost", 0.5, 0.0, R.DRUM_SEND)))
    m_h = messe_dry("hat")
    proben.append(("hihat", "Hi-Hat", "kurzes Rauschzischen, Band 6 bis 9,5 kHz (Wechsel stark/schwach 0,55 / 0,28 wie im Stueck)",
                   "kein Grundton, Schwerpunkt %.0f Hz (trocken)" % m_h["schwerp"], takte_ereignisse(ev, ("hat",)),
                   lambda: schlaege(kit, "hat", 1.0, R.PANS["hat"], R.DRUM_SEND, vels=(0.55, 0.28, 0.55, 0.28))))
    m_e = messe_dry("tomE")
    proben.append(("tom-e", "Tom E", "Fell-Tom mit Tonhoehe E2, Teiltoene 1 : 1,82 : 2,75 : 3,66, Tonhoehe sinkt kurz",
                   "Grundton %.1f Hz (E2), Schwerpunkt %.0f Hz (trocken)" % (m_e["f0"], m_e["schwerp"]), takte_ereignisse(ev, ("tomE",)),
                   lambda: schlaege(kit, "tomE", 0.8, 0.0, R.DRUM_SEND)))
    m_b = messe_dry("tomB")
    proben.append(("tom-b", "Tom B", "wie Tom E, eine Quinte tiefer (H1), kommt nur im Wirbel vor",
                   "Grundton %.1f Hz (H1), Schwerpunkt %.0f Hz (trocken)" % (m_b["f0"], m_b["schwerp"]), takte_ereignisse(ev, ("tomB",)),
                   lambda: schlaege(kit, "tomB", 0.8, 0.0, R.DRUM_SEND)))
    # Stoesse (Bass-Klaenge)
    for fn, nm, tonk, txt in (("stoss-a-e1", "stossA0", 28, "Sub-Sinus E1 mit leichter Saettigung, Stoss A ueber Em"),
                              ("stoss-b-h1", "stossB0", 35, "Sub-Sinus H1 (eine Quinte hoeher), Stoss B ueber Em"),
                              ("stoss-a-h1", "stossA3", 35, "Sub-Sinus H1, Stoss A ueber H-Dur"),
                              ("stoss-b-fis2", "stossB3", 42, "Sub-Sinus Fis2, Stoss B ueber H-Dur")):
        mk = M.stimme(kit[nm], nm)
        proben.append((fn, "Stoß %s %s" % (nm[5], notenname(tonk)), txt, "Grundton %.1f Hz (%s), Schwerpunkt %.0f Hz (trocken)" % (mk["f0"], notenname(tonk), mk["schwerp"]),
                       takte_ereignisse(bass_ev, (nm,)), (lambda nm=nm: stoesse(kit, nm, 1.0))))
    # tonale Stimmen
    bass_takte = takte(int(t / bar + 1e-9) for t, nm, g in bass_ev)
    proben.append(("bass-linie", "Bass-Linie", "die Stoesse im Stueck: E1 auf Eins, E1 leiser auf der Vier, H1 auf der Fuenf (Ausschnitt Takte 17-20, Akkord Em)",
                   "E1 41,2 Hz / H1 61,7 Hz", bass_takte + " (Ausschnitt 17-20)",
                   lambda: ausschnitt_spur(rs["bass"], 32.0, 40.0, 8.0, "bass")))
    for m in sorted(glocken):
        k, v, taks = glocken[m]
        proben.append(("glocke-%s" % notenname(m).lower(), "Glocke %s" % notenname(m), "einzelner Glockenschlag, metallisch, klingt rund acht Sekunden aus",
                       "Grundton %.1f Hz (%s), Anschlagsstaerke %.1f" % (hz(m), notenname(m), v), "Takt " + ", ".join(str(x) for x in taks),
                       (lambda m=m, v=v, k=k: glocke(m, v, k))))
    proben.append(("chorflaeche", "Chorfläche", "liegende Chorstimmen (Bett), Akkordwechsel Em/A -> H-Dur in der Mitte (Ausschnitt Takte 13-16)",
                   "Em/A: E2 C3 E3 A3, dann H-Dur: H2 Fis3 H3 Dis4", "Takt 1-16 voll, 17-20 blendet aus, 21-28 still, 29-32 blendet ein, 33-40 mit 0,55, ab 43 voll (Ausschnitt 13-16)",
                   lambda: ausschnitt_spur(rs["choir"], 24.0, 32.0, 8.0, "choir", haas=True, send=K.SEND)))
    proben.append(("chor-motiv", "Chor-Motiv", "die singende Hauptstimme: Frage (E4 G4 Fis4 E4 H3) und Beginn der Antwort (Ausschnitt Takte 3-6)",
                   "E4 330 Hz, G4 392 Hz, Fis4 370 Hz, H3 247 Hz", takte(int(t / bar + 1e-9) for t, d, m, v in B6.motiv_notes6()) + " (Ausschnitt 3-6)",
                   lambda: ausschnitt_spur(motiv_b, 3.9, 11.9, 3.9, "motiv", pn=R.PANS["motiv"], send=R.MOTIV_SEND, ps1=False)))
    # Hall allein
    def hall_allein():
        t0 = 2.0
        R.N = n_of(t0 + 3.0 + 4.0 + 2.0)
        buf = zeros(R.N)
        add_wrapped(buf, kit["kick"], n_of(t0), 1.0)
        dry = list(R.pan(buf, 0.0))
        dry = skaliert_auf_spitze(dry)
        wet = [[K.WET * v for v in c] for c in R.hall(dry, R.DRUM_SEND)]
        y = AMB.ps1_loop(skaliert_auf_spitze(R.kein_gleichanteil(wet)))
        return schneiden(y, t0 - 0.05, t0 + 4.0)
    proben.append(("hall-schlagwerk", "Hall des Schlagwerks", "nur der Nachhall (Schroeder-Hall, RT60 2,8 s) eines Kick-Schlags, ohne den Schlag selbst; ein Schlag, keine vier",
                   "kein Grundton (Hall), Schwerpunkt s. Tabelle", "ueberall, wo Schlagwerk spielt (Send 0,10)", hall_allein))

    zeilen = []
    fertig = []
    for i, (fn, name, satz, ton, wo, fk) in enumerate(proben, 1):
        ch = fk()
        l0 = lufs_von(ch, a.tmp, "m%02d" % i)
        g_l = ZIEL_LUFS - l0
        g_p = SPITZE_MAX_DB - spitze_db(ch)
        g = min(g_l, g_p)
        begrenzt = g_p < g_l
        ch = [[v * lin(g) for v in c] for c in ch]
        l1 = lufs_von(ch, a.tmp, "n%02d" % i)
        dat = "%02d-%s" % (i, fn)
        wav = Path(a.tmp) / (dat + ".wav")
        write_wav(wav, ch)
        R.ogg(wav, out / (dat + ".ogg"))
        wav.unlink()
        sp = schwerpunkt(ch)
        dauer = len(ch[0]) / SR
        print("%s: %.2f s, Lautheit vorher %.2f, Verstaerkung %+.2f dB%s, Lautheit nachher %.2f LUFS, Spitze %.2f dBFS, Schwerpunkt %.0f Hz" %
              (dat, dauer, l0, g, " (durch Spitze begrenzt)" if begrenzt else "", l1, spitze_db(ch), sp), flush=True)
        zeilen.append((i, dat, name, satz, ton, wo, dauer, l0, g, begrenzt, l1, spitze_db(ch), sp))
        fertig.append(ch)

    # alle nacheinander
    pause = zeros(n_of(1.0))
    alle = [[], []]
    for ch in fertig:
        for c in range(2):
            alle[c] += ch[c] + pause
    wav = Path(a.tmp) / "00-alle-nacheinander.wav"
    write_wav(wav, alle)
    R.ogg(wav, out / "00-alle-nacheinander.ogg")
    wav.unlink()
    print("00-alle-nacheinander: %.1f s" % (len(alle[0]) / SR), flush=True)

    # liste.md
    z = ["# Einzelproben r9-b (Hub-Stück, #907)", "",
         "Jede Klangquelle des Stücks r9-b solo, so wie sie im Stück klingt: gleiche Klangdateien (Kit `kit5a`), gleiche Tonhöhen, gleiche Kette (Pan, Hall, "
         "PS1-Kette; das Chor-Motiv wie im Stück ohne PS1-Kette). Erzeuger: `bauen_einzelproben.py`. `00-alle-nacheinander.ogg` spielt alle Proben in "
         "Nummernfolge mit 1 s Pause.", "",
         "Lautheit: jede Datei einzeln auf %.0f LUFS gebracht (Spitze höchstens %.0f dBFS), nur damit man jede gut erkennt, nicht die Mischung im Stück. "
         "Die Spalte „Verstärkung“ ist der Faktor gegenüber dem Stück-Pegel der Kette." % (ZIEL_LUFS, SPITZE_MAX_DB), "",
         "| Nr. | Datei | Name | Was man hört | Grundton / Schwerpunkt | Wo im Stück (Takte, 1-basiert, 48 Takte) | Dauer | Lautheit vor Verstärkung | Verstärkung | Lautheit danach | Spitze | Schwerpunkt Datei |",
         "|---|---|---|---|---|---|---|---|---|---|---|---|"]
    for (i, dat, name, satz, ton, wo, dauer, l0, g, begr, l1, pk, sp) in zeilen:
        z.append("| %02d | `%s.ogg` | %s | %s | %s | %s | %.1f s | %.1f LUFS | %+.1f dB%s | %.1f LUFS | %.1f dBFS | %.0f Hz |" %
                 (i, dat, name, satz, ton, wo, dauer, l0, g, " (Spitze begrenzt)" if begr else "", l1, pk, sp))
    (out / "liste.md").write_text("\n".join(z) + "\n", encoding="utf-8")
    json.dump([dict(nr=r[0], datei=r[1]) for r in zeilen], open(Path(a.tmp) / "liste.json", "w"))
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
