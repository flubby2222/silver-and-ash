"""Hoerprobe Soundtrack mit Beat, Runde 14 (Issue #907): r9-b und r13-a neu abgemischt. Klangquellen, Noten, Tempo, Aufbau und Schleife bleiben gleich.

Aufruf:  python bauen_r14.py --aus <ordner> --tmp <ordner> [--stufen 9b,13a] [--pruefen]
Umgebungsvariable SILVERASH_MUSIK_CACHE: Ordner mit roh-r8.pkl (entsteht bei `bauen_r10.py --pegel`).
--pruefen: nur die Mischgriffe auf Spurebene rechnen und messen (kein Hall, keine PS1-Kette, keine Dateien).

Was sich aendert (alles Mischung, nichts am Klang der Quellen; jede Zeile steht mit Zahlen in ablauf-r14.md):
  1. Schlagwerk wird als vier Spuren gefuehrt (Kick, Snare mit Geisterschlag, Toms, Hi-Hat), gleiche Einsaetze, Samen und Jitter wie in r9-b
     (`hits_gruppe` verbraucht die Zufallszahlen wie `R.hits`; die Summe der vier Spuren ist die Schlagwerk-Spur von r9-b bis auf Rundungsfehler).
  2. Hochpass je Spur (alles, was keinen Bass braucht), Senken dort, wo sich Spuren verdecken (aus `analyse_r14.py`: Kick 42 bis 49 Hz, Bass 61 und 93 Hz,
     Snare 241 Hz, Chor 123 bis 219 Hz, Glocke 123 Hz, Motiv 332 Hz).
  3. Kick steuert den Bass (Sidechain), Snare, Geisterschlag und Toms steuern das Bett (Sidechain); leise Kompression je Gruppe (Schlagwerk, Bass, Motiv).
  4. Ein Hallraum (dieselben Hallwerte wie bisher) mit Hochpass und Tiefpass im Rueckweg; Kick und Bass gehen nicht in den Hall.
  5. Bett: unter 160 Hz mono (Seitensignal hochpassgefiltert), Seite insgesamt leicht zurueck; Bass und Kick in der Mitte.
  6. Je Spur wird nach den Griffen der Fensterpegel (Takt 14 bis 16) auf den von r9-b zurueckgestellt: die Pegelabstaende aus Regel 18 (2), 19 (2) und 22 (3)
     bleiben unveraendert. Danach dieselbe PS1-Kette wie bisher und dieselbe Lautheit (LUFS) wie das unveraenderte Stueck.
"""
import argparse
import array
import math
import os
import pickle
import random
import subprocess
import sys
from multiprocessing import Pool
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r13 as B13  # noqa: E402,I001
import bauen_r11 as B11  # noqa: E402
import bauen_r9 as B9  # noqa: E402
import bauen_r8 as B8  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r3 as R  # noqa: E402
import bauen_r6 as B6  # noqa: E402
from synth import SR, add_wrapped, n_of, zeros  # noqa: E402

B_R9B = B11.B_R9B
FENSTER = B8.FENSTER
SCHLEIFEN = 3  # Kopien fuer die Filter: Mitte ausschneiden, damit Filter und Kompressoren an der Naht nicht bei Null beginnen

# --- Parameter der Griffe (jede Zahl steht in ablauf-r14.md) -----------------------------------------------------------
HP = dict(kick=28, snare=130, toms=45, hat=800, bass=30, choir=80, bell=80, motiv=150)
SENKEN = dict(  # (Hz, Q, dB)
    kick=[(61, 1.5, -3.0)],                    # Grundton des Basses (61 Hz) frei machen
    bass=[(48, 1.5, -3.0)],                    # Grundton der Kick (42 bis 49 Hz) frei machen
    choir=[(241, 1.2, -1.5), (340, 0.9, -2.0)],  # Snare-Koerper 241 Hz; Motiv 332 Hz
    bell=[(330, 2.5, -4.0)],                   # Motiv 332 Hz
)
DUCK_BASS = dict(schwelle=0.35, ratio=1.6, attack=3, release=110)     # Schluessel: Kick (auf Spitze 1 normiert)
DUCK_BETT = dict(schwelle=0.25, ratio=1.6, attack=2, release=140)      # Schluessel: Snare, Geisterschlag, Toms
KOMP = dict(  # Schwelle in dB unter der Spitze der Spur, Ratio, Attack ms, Release ms
    schlag=(-10.0, 2.0, 15, 120),
    bass=(-9.0, 3.0, 12, 180),
    motiv=(-10.0, 2.0, 30, 250),
)
BETT_SEITE_HP = 160.0   # Hz: darunter ist das Bett mono
BETT_SEITE_DB = -2.0    # Seitensignal des Betts insgesamt
RAUM_HP, RAUM_TP = 200.0, 5000.0   # Rueckweg des Halls


# --- ffmpeg-Helfer -----------------------------------------------------------------------------------------------------

def _roh(chans, kopien):
    n = len(chans[0])
    a = [array.array("f", c) * kopien for c in chans]
    inter = array.array("f", bytes(4 * 2 * n * kopien))
    inter[0::2] = a[0]
    inter[1::2] = a[1]
    return inter.tobytes()


def ff(chans, tmp, af=None, komplex=None, key=None, kopien=SCHLEIFEN):
    """Spur (zwei Kanaele) durch ein ffmpeg-Filterbild; in Mehrfachkopie, damit die Schleife keine Naht bekommt. key: zweite Eingabe (Sidechain)."""
    n = len(chans[0])
    tmp = Path(tmp)
    ein, kei, aus = tmp / "ff-in.raw", tmp / "ff-key.raw", tmp / "ff-out.raw"
    ein.write_bytes(_roh(chans, kopien))
    cmd = ["ffmpeg", "-y", "-hide_banner", "-loglevel", "error", "-f", "f32le", "-ar", "44100", "-ac", "2", "-i", str(ein)]
    if key is not None:
        kei.write_bytes(_roh(key, kopien))
        cmd += ["-f", "f32le", "-ar", "44100", "-ac", "2", "-i", str(kei)]
    if komplex:
        cmd += ["-filter_complex", komplex, "-map", "[o]"]
    else:
        cmd += ["-af", af]
    cmd += ["-f", "f32le", "-ac", "2", "-ar", "44100", str(aus)]
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode:
        raise RuntimeError(r.stderr)
    a = array.array("f")
    a.frombytes(aus.read_bytes())
    m = n * kopien
    mitte = (kopien // 2) * n
    return [list(a[0::2][mitte:mitte + n]), list(a[1::2][mitte:mitte + n])]


def eq_kette(hp, senken):
    z = ["highpass=f=%g:poles=2" % hp]
    for f, q, db in senken:
        z.append("equalizer=f=%g:width_type=q:width=%g:gain=%g" % (f, q, db))
    return ",".join(z)


def spitze(chans):
    return max(max(abs(v) for v in c) for c in chans)


def auf_spitze_eins(chans):
    p = spitze(chans)
    return [[v / p for v in c] for c in chans]


def skal(chans, f):
    return [[v * f for v in c] for c in chans]


def summe(*spuren):
    out = spuren[0]
    for s in spuren[1:]:
        out = R.add2(out, s)
    return out


def fensterpegel(chans):
    """Stereo-Leistung im Fenster (Takt 14 bis 16, dB), wie `bauen_r8._einheit`."""
    return 10.0 * math.log10(sum(10 ** (B8.rms_db(c, *FENSTER) / 10.0) for c in chans) / 2.0)


def gesamtpegel(chans):
    return 10.0 * math.log10(sum(v * v for c in chans for v in c) / (2 * len(chans[0])) + 1e-20)


def reduktion(ein, aus, block=882):
    """Gain-Reduktion (dB) je 20-ms-Block, nur Bloecke mit Signal: (hoechste, 95-%-Wert, Mittel ueber die Bloecke mit mehr als 0,5 dB)."""
    e, a = ein[0], aus[0]
    pk = max(abs(v) for v in e)
    werte = []
    for i in range(0, len(e) - block, block):
        pe = sum(v * v for v in e[i:i + block]) / block
        if pe < (pk * 0.03) ** 2:
            continue
        pa = sum(v * v for v in a[i:i + block]) / block
        werte.append(10 * math.log10(pe / (pa + 1e-20)))
    werte.sort()
    akt = [w for w in werte if w > 0.5]
    return werte[-1], werte[int(0.95 * (len(werte) - 1))], (sum(akt) / len(akt) if akt else 0.0), len(akt) / max(1, len(werte))


def sidechain(x, key, tmp, p):
    komplex = ("[0:a][1:a]sidechaincompress=threshold=%g:ratio=%g:attack=%g:release=%g:makeup=1:knee=2.8:link=average:detection=peak[o]"
               % (p["schwelle"], p["ratio"], p["attack"], p["release"]))
    return ff(x, tmp, komplex=komplex, key=key)


def kompressor(x, tmp, p):
    db, ratio, att, rel = p
    thr = max(0.000976563, min(1.0, spitze(x) * 10 ** (db / 20.0)))
    return ff(x, tmp, af="acompressor=threshold=%g:ratio=%g:attack=%g:release=%g:makeup=1:knee=2.8:link=average:detection=peak" % (thr, ratio, att, rel))


def seite_schmal(x, tmp, hp, db):
    """Mitte/Seite: Seitensignal hochpassgefiltert (darunter mono) und um db abgesenkt."""
    komplex = ("[0:a]asplit[a][b];[a]pan=mono|c0=0.5*c0+0.5*c1[m];[b]pan=mono|c0=0.5*c0-0.5*c1,highpass=f=%g:poles=2,volume=%gdB[s];"
               "[m][s]join=inputs=2:channel_layout=stereo:map=0.0-FL|1.0-FR[ms];[ms]pan=stereo|c0=c0+c1|c1=c0-c1[o]" % (hp, db))
    return ff(x, tmp, komplex=komplex)


def korr(l, r):
    sl = sum(v * v for v in l)
    sr = sum(v * v for v in r)
    return sum(a * b for a, b in zip(l, r)) / math.sqrt(sl * sr + 1e-30)


# --- Spuren ------------------------------------------------------------------------------------------------------------

def hits_gruppe(events, smp, seed, jitter_ms, namen):
    """Wie `R.hits`, nimmt aber nur die Klaenge `namen` in die Spur; der Zufall wird fuer jedes Ereignis gezogen wie dort, die Spuren summieren sich also zur Gesamtspur."""
    rng = random.Random(seed)
    buf = zeros(R.N)
    for t, name, g in events:
        if jitter_ms:
            t += rng.uniform(-jitter_ms, jitter_ms) / 1000.0
        if name in namen:
            add_wrapped(buf, smp[name], n_of(max(0.0, t)) % R.N, g)
    return buf


def trockene_spuren(rs, motiv_b, pk_a, kit, ev):
    """Alle Spuren trocken (Stereo, nach Pan und Haas, auf den Pegeln aus R.MIX), ohne Hall."""
    both = [a + b for a, b in zip(rs["drums"], rs["hats"])]
    g = R.lin(R.MIX["drums"]) / max(abs(v) for v in both)
    rest = [e for e in ev if e[1] != "hat"]
    hat_ev = [e for e in ev if e[1] == "hat"]
    sp = {}
    for nm, namen in (("kick", ("kick",)), ("snare", ("snare", "ghost")), ("toms", ("tomE", "tomB"))):
        x = hits_gruppe(rest, kit, 101, 1.5, namen)
        sp[nm] = list(R.pan([v * g for v in x], R.PANS["drums"]))
    x = hits_gruppe(hat_ev, kit, 201, 1.5, ("hat",))
    sp["hat"] = list(R.pan([v * g for v in x], R.PANS["hat"]))
    summe_alt = [a + b for a, b in zip(rs["drums"], rs["hats"])]
    summe_neu = [a + b + c + d for a, b, c, d in zip(*[(sp[k][0]) for k in ("kick", "snare", "toms", "hat")])]
    # Probe: Summe der vier Spuren (linker Kanal) gegen die Schlagwerk-Spur, wie `R.schichten` sie bildet (pan links = cos(a), Pan 0 und 0,3 verschieden: nur Mitte pruefen)
    sp["_probe"] = max(abs(a - b) for a, b in zip(
        [x1 + x2 + x3 for x1, x2, x3 in zip(sp["kick"][0], sp["snare"][0], sp["toms"][0])],
        [v * g * math.cos((R.PANS["drums"] + 1.0) * 0.25 * math.pi) for v in rs["drums"]]))
    del summe_alt, summe_neu
    sp["choir"] = R.stereo(rs["choir"], R.MIX["choir"], 0.0, haas=True)
    sp["bell"] = R.stereo(rs["bell"], R.MIX["bell"], R.PANS["bell"])
    sp["bass"] = R.stereo(rs["bass"], R.MIX["bass"], 0.0)
    sp["motiv"] = list(R.pan([v / pk_a * R.lin(R.MIX["motiv"]) for v in motiv_b], R.PANS["motiv"]))
    return sp


def kit_r13a(kit0, ev):
    """Das Kit von r13-a: Snare und Geisterschlag durch den tonalen Synth-Schlag ersetzt, auf den Effektivwert der alten Stimme gebracht (wie `bauen_r13.main`)."""
    kit = dict(kit0)
    for nm in B13.STIMMEN:
        e = [x for x in ev if x[1] == nm]
        neu = B13.ersatz(nm, "a")
        r0 = B11.rms(R.hits(e, kit0, 5, 0.0))
        r1 = B11.rms(R.hits(e, dict(kit0, **{nm: neu}), 5, 0.0))
        f = r0 / r1
        kit[nm] = [v * f for v in neu]
    return kit


def mischen(sp, tmp, protokoll):
    """Die Mischgriffe auf Spurebene. Gibt die bearbeiteten trockenen Spuren (auf den Fensterpegeln der unbearbeiteten) zurueck."""
    p = protokoll.append
    # Bezugspegel ohne Gleichanteil (die Rohspuren tragen einen, den `R.kein_gleichanteil` spaeter ohnehin entfernt)
    orig = {k: fensterpegel(R.kein_gleichanteil(v)) for k, v in sp.items() if not k.startswith("_")}
    neu = {}

    def trimmen(nm, x, vorher=None):
        """Fensterpegel auf den der unbearbeiteten Spur zuruecksetzen; gibt (Spur, Aenderung vor dem Trimmen dB, Trimm dB) zurueck."""
        if spitze(x) == 0.0:   # leere Spur (Runde 15: Snare weggelassen)
            return x, 0.0, 0.0
        d = fensterpegel(x) - orig[nm]
        return skal(x, 10 ** (-d / 20.0)), d, -d

    # Kick, Snare, Toms, Hi-Hat
    key_kick = auf_spitze_eins(sp["kick"])
    key_snare = auf_spitze_eins(summe(sp["snare"], sp["toms"]))
    for nm in ("kick", "snare", "toms", "hat"):
        x = ff(sp[nm], tmp, af=eq_kette(HP[nm], SENKEN.get(nm, [])))
        neu[nm], d, t = trimmen(nm, x)
        p("%-6s Hochpass %d Hz%s: Fensterpegel %+.2f dB, Trimm %+.2f dB" % (nm, HP[nm], "".join(", Senke %g Hz Q %g %+g dB" % s for s in SENKEN.get(nm, [])), d, t))
    # Bass: Hochpass, Senke, Duck durch die Kick, Kompressor
    x = ff(sp["bass"], tmp, af=eq_kette(HP["bass"], SENKEN["bass"]))
    y = sidechain(x, key_kick, tmp, DUCK_BASS)
    g1 = reduktion(x, y)
    z = kompressor(y, tmp, KOMP["bass"])
    g2 = reduktion(y, z)
    neu["bass"], d, t = trimmen("bass", z)
    p("bass   Hochpass %d Hz, Senke %g Hz Q %g %+g dB; Duck durch Kick (Schwelle %.2f, Ratio %.1f, Attack %d ms, Release %d ms): Reduktion hoechstens %.1f dB, 95-%%-Wert %.1f dB, im Mittel %.1f dB in %.0f %% der Zeit; "
      "Kompressor (Schwelle %.0f dB unter Spitze, Ratio %.1f, Attack %d ms, Release %d ms): hoechstens %.1f dB, im Mittel %.1f dB; Fensterpegel %+.2f dB, Trimm %+.2f dB"
      % (HP["bass"], SENKEN["bass"][0][0], SENKEN["bass"][0][1], SENKEN["bass"][0][2], DUCK_BASS["schwelle"], DUCK_BASS["ratio"], DUCK_BASS["attack"], DUCK_BASS["release"],
         g1[0], g1[1], g1[2], 100 * g1[3], KOMP["bass"][0], KOMP["bass"][1], KOMP["bass"][2], KOMP["bass"][3], g2[0], g2[2], d, t))
    # Bett: Chor und Glocke
    x = ff(sp["choir"], tmp, af=eq_kette(HP["choir"], SENKEN["choir"]))
    c0 = korr(*sp["choir"])
    x = seite_schmal(x, tmp, BETT_SEITE_HP, BETT_SEITE_DB)
    c1 = korr(*x)
    y = sidechain(x, key_snare, tmp, DUCK_BETT)
    g3 = reduktion(x, y)
    neu["choir"], d, t = trimmen("choir", y)
    p("choir  Hochpass %d Hz, Senken %s; Seite unter %g Hz weg und %+g dB (Korrelation %.3f -> %.3f); Duck durch Snare, Geisterschlag und Toms (Schwelle %.2f, Ratio %.1f, Attack %d ms, Release %d ms): "
      "hoechstens %.1f dB, 95-%%-Wert %.1f dB, im Mittel %.1f dB in %.0f %% der Zeit; Fensterpegel %+.2f dB, Trimm %+.2f dB"
      % (HP["choir"], ", ".join("%g Hz Q %g %+g dB" % s for s in SENKEN["choir"]), BETT_SEITE_HP, BETT_SEITE_DB, c0, c1, DUCK_BETT["schwelle"], DUCK_BETT["ratio"],
         DUCK_BETT["attack"], DUCK_BETT["release"], g3[0], g3[1], g3[2], 100 * g3[3], d, t))
    x = ff(sp["bell"], tmp, af=eq_kette(HP["bell"], SENKEN["bell"]))
    y = sidechain(x, key_snare, tmp, DUCK_BETT)
    neu["bell"], d, t = trimmen("bell", y)
    p("bell   Hochpass %d Hz, Senke %g Hz Q %g %+g dB; derselbe Duck wie das Bett; Fensterpegel %+.2f dB, Trimm %+.2f dB" % (HP["bell"], SENKEN["bell"][0][0], SENKEN["bell"][0][1], SENKEN["bell"][0][2], d, t))
    # Motiv: Hochpass, Kompressor
    x = ff(sp["motiv"], tmp, af=eq_kette(HP["motiv"], []))
    z = kompressor(x, tmp, KOMP["motiv"])
    g4 = reduktion(x, z)
    neu["motiv"], d, t = trimmen("motiv", z)
    p("motiv  Hochpass %d Hz; Kompressor (Schwelle %.0f dB unter Spitze, Ratio %.1f, Attack %d ms, Release %d ms): hoechstens %.1f dB, im Mittel %.1f dB; Fensterpegel %+.2f dB, Trimm %+.2f dB"
      % (HP["motiv"], KOMP["motiv"][0], KOMP["motiv"][1], KOMP["motiv"][2], KOMP["motiv"][3], g4[0], g4[2], d, t))
    return neu, orig


def schlagwerk_bus(neu, tmp, protokoll, orig_bus_pegel):
    bus = summe(neu["kick"], neu["snare"], neu["toms"], neu["hat"])
    z = kompressor(bus, tmp, KOMP["schlag"])
    g = reduktion(bus, z)
    d = fensterpegel(z) - fensterpegel(bus)
    z = skal(z, 10 ** (-d / 20.0))
    protokoll.append("schlag Kompressor auf der Summe (Schwelle %.0f dB unter Spitze, Ratio %.1f, Attack %d ms, Release %d ms): hoechstens %.1f dB, 95-%%-Wert %.1f dB, im Mittel %.1f dB; Fensterpegel %+.2f dB, Trimm %+.2f dB"
                     % (KOMP["schlag"][0], KOMP["schlag"][1], KOMP["schlag"][2], KOMP["schlag"][3], g[0], g[1], g[2], d, -d))
    return z


def raum(x, send, tmp):
    """Der eine Hallraum: dieselben Hallwerte (K.REVERB) wie bisher, Rueckweg hoch- und tiefpassgefiltert, mit K.WET in die Gruppe."""
    wet = R.hall(x, send)
    wet = ff(wet, tmp, af="highpass=f=%g:poles=2,lowpass=f=%g:poles=2" % (RAUM_HP, RAUM_TP))
    return [[K_WET * v for v in c] for c in wet]


K_WET = B7.K.WET


def schichten14(sp, neu, bus, tmp):
    """Die vier Gruppen wie `R.schichten`: bett, schlag, bass, motiv (vor der Kette), mit dem Hallraum."""
    bett_d = summe(neu["choir"], neu["bell"])
    r_bett = raum(bett_d, B7.K.SEND, tmp)
    r_schlag = raum(summe(neu["snare"], neu["toms"], neu["hat"]), R.DRUM_SEND, tmp)   # Kick und Bass gehen nicht in den Hall
    r_motiv = raum(neu["motiv"], R.MOTIV_SEND, tmp)
    return dict(bett=R.kein_gleichanteil(summe(bett_d, r_bett)), schlag=R.kein_gleichanteil(summe(bus, r_schlag)),
                bass=R.kein_gleichanteil(neu["bass"]), motiv=R.kein_gleichanteil(summe(neu["motiv"], r_motiv)))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--stufen", default="9b,13a")
    ap.add_argument("--pruefen", action="store_true")
    a = ap.parse_args()
    out = Path(a.aus)
    tmp = Path(a.tmp)
    B7.setup()
    B8.MIX0.update(R.MIX)
    cache = os.environ["SILVERASH_MUSIK_CACHE"]
    rs0, motiv_b = pickle.loads((Path(cache) / "roh-r8.pkl").read_bytes())
    pk_a = max(abs(v) for v in rs0["motiv"])
    kit0 = R.kit()
    ev = [(t, nm, g * B11.GAINS[nm]) for t, nm, g in B7.drum_events7()]
    ziele = {"9b": (HERE / "runde9" / "hub-r9-b-2x.ogg", "hub-r14-9b-mix-2x"), "13a": (HERE / "runde13" / "hub-r13-a-2x.ogg", "hub-r14-13a-mix-2x")}
    sha = []
    for st in a.stufen.split(","):
        ref, name = ziele[st]
        ziel = B9._lufs_datei(["-i", str(ref)])
        print("=== %s: Ziel-Lautheit (%s) %.2f LUFS" % (st, ref.name, ziel), flush=True)
        B8.mit_stufe(B_R9B)
        rs, kit, korrektur = rs0, kit0, 0.0
        if st == "13a":
            kit = kit_r13a(kit0, ev)
            rs, k, pk0, pk1 = B11.drums_neu(rs0, kit, ev)
            korrektur = 20 * math.log10(k)
            R.MIX["drums"] += korrektur
        sp = trockene_spuren(rs, motiv_b, pk_a, kit, ev)
        print("Probe Schlagwerk-Spuren: groesste Abweichung der Summe (links) von der Schlagwerk-Spur %.2e" % sp.pop("_probe"), flush=True)
        protokoll = []
        neu, orig = mischen(sp, tmp, protokoll)
        bus = schlagwerk_bus(neu, tmp, protokoll, None)
        for z in protokoll:
            print(z, flush=True)
        if a.pruefen:
            continue
        del sp
        sch = schichten14(None, neu, bus, tmp)
        del neu, bus
        with Pool(8) as pool:
            res, stems, g, sc, kern = B7.bauen_par7(pool, sch)
        l0 = B9.lufs([c + c for c in res], a.tmp, "m-" + st)
        dg = ziel - l0
        f = 10 ** (dg / 20.0)
        print("Lautheit vor Nachregelung %.2f LUFS, Ziel %.2f, Nachregelung %+.2f dB" % (l0, ziel, dg), flush=True)
        res = [[v * f for v in c] for c in res]
        stems = {k: [[v * f for v in c] for c in s] for k, s in stems.items()}
        doppelt = [c + c for c in res]
        print("Lautheit danach %.2f LUFS" % B9.lufs(doppelt, a.tmp, "n-" + st), flush=True)
        mean_db = 10 * math.log10(sum(v * v for c in res for v in c) / (2 * R.N))
        print("Mittel %.2f dBFS, Spitze %.2f dBFS, Faktor g %.3f, sc %.4f" % (mean_db, 20 * math.log10(max(abs(v) for c in res for v in c)), g, sc), flush=True)
        print(R.pegel_ausgabe(stems, "Stems im Endpegel"), flush=True)
        print("Naht:", R.naht(res), flush=True)
        (tmp / "stems").mkdir(parents=True, exist_ok=True)
        for k in stems:
            print("Naht %s:" % k, R.naht(stems[k]), flush=True)
            R.schreiben(tmp / "stems", "%s-%s" % (name, k), stems[k], [])
        print(B6.pegel_je_teil(res, "Pegel je Teil"), flush=True)
        R.schreiben(out, name, doppelt, sha)
        del sch, res, stems, kern
    if not a.pruefen:
        with open(out / ("wav-r14-%s.sha256" % a.stufen.replace(",", "-")), "w", encoding="utf-8", newline="\n") as h:
            h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
