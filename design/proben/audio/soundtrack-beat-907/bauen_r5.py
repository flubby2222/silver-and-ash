"""Hoerprobe Soundtrack mit Beat, Runde 5 (Issue #907): der Chor traegt das Motiv, die Snare wird zurueckgenommen.

Aufruf:  python bauen_r5.py --aus <ordner> [--pegel] [--probe <ordner>] [--motiv-db <dB>] [--wav <ordner>]
  --pegel     nur die Pegel je Schicht vor dem Bauen ausgeben
  --probe     nur Einzelklaenge (Chorton des Motivs, Chorton des Bettes, Snaren) als Messreihe ausgeben, kein Bauen des Loops
  --wav       zusaetzlich Bett- und Motiv-Stem von r5-a als 16-Bit-WAV (fuer messen_maskierung.py), nur in einen Temp-Ordner
Umgebungsvariable SILVERASH_MUSIK_CACHE: Ordner fuer das zwischengespeicherte Chorbett.

Gegenueber Runde 4 (bauen_r4.py, wird importiert; Bett, Bass, Takt, Form, Tonfolge, Lage des Motivs und der Aufbau des Schlagwerks bleiben):
  Motiv: das gestrichene Instrument entfaellt. Die Tonfolge singt der Chor mit demselben Klangerzeuger wie das Bett (`musik_klang.choir_raw`:
         drei leicht verstimmte Impulszug-Stimmen mit langsamem Vibrato) und derselben Vokalformung (`choir_post`, u -> o -> u ueber die
         Schleife, gleiche Formantpegel), aber mit kurzem Einsatz (0,16 s statt 1,6 s) und kurzem Ausklang (0,5 s statt 1,8 s), damit Toene
         einzeln erkennbar sind. Gleicher Hall wie das Bett (Send 0,5). Alle Teiltoene sind ganzzahlige Vielfache (Regel 17 (1)).
  r5-a:  Snare aus r4-b, aber zurueckgenommen: Pegel -3 dB, Abfall kuerzer (Koerper tau 0,030 s statt 0,040 s, Teppich 0,022 s statt 0,035 s).
  r5-b:  wie r5-a, aber die Snare unveraendert aus r4-b (zum Vergleich).
"""
import argparse
import os
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r3 as R  # noqa: E402
import bauen_r4 as R4  # noqa: E402
import messen_vorlagen2 as V  # noqa: E402
import musik_klang as K  # noqa: E402
from musik_erzeugen import choir_post  # noqa: E402
from synth import SR, hp1, n_of, write_wav  # noqa: E402

MOTIV_DB = -6.0           # Mischpegel der Motiv-Rohspur (nach Peak-Normalisierung); wird nach der Messung des Stems gesetzt
MOTIV_SEND_R5 = K.SEND    # gleicher Hallanteil wie das Bett (0,5): die Stimme steht im selben Raum
LOW_MOTIV = 0.0           # Bett: R.LOW = 0,5 (Tiefanteil unter 160 Hz); bei E4 (330 Hz) waere das nur Gleichanteil
SNARE_GAIN = 0.596       # -4,5 dB gegenueber r4-b
STICK_AMP = 0.28         # Stockanschlag (r4: 0,55): weniger Spitze im ersten Millisekundenbereich
ANSCHLAG = 0.004         # Einschwingen des Fells 4 ms (r4: 1,2 ms): weicherer Anschlag
SNARE_TAU_BODY = 0.030    # r4: 0,040
SNARE_TAU_CARPET = 0.022  # r4: 0,035
GHOST_TAU_BODY = 0.022    # r4: 0,030
GHOST_TAU_CARPET = 0.020  # r4: 0,030
KIT3 = R4.KIT3


def chor_stimme(m, dur, vel=1.0, seed=0):
    """Eine Chorstimme fuer das Motiv: derselbe Erzeuger wie das Bett, nur kurzer Einsatz und Ausklang."""
    return K.choir_raw(m, dur, vel, attack=0.16, release=0.5, seed=seed + 40)


def skaliert(x, g):
    return [v * g for v in x]


def kit5a():
    d = KIT3()
    d["snare"] = skaliert(R4.snare4(235.0, SNARE_TAU_BODY, SNARE_TAU_CARPET, 1.5, 31, dur=0.4,
                                  stick_amp=STICK_AMP, anschlag=ANSCHLAG), SNARE_GAIN)
    d["ghost"] = skaliert(R4.snare4(235.0, GHOST_TAU_BODY, GHOST_TAU_CARPET, 1.4, 32, dur=0.2, level=0.9,
                                    stick_amp=STICK_AMP, anschlag=ANSCHLAG), SNARE_GAIN)
    return d


def einrichten(motiv_db):
    R.MOTIV = R4.motiv_tief()
    R.hohe_stimme = chor_stimme
    R.MIX["motiv"] = motiv_db
    R.MOTIV_SEND = MOTIV_SEND_R5


def rohschichten5(cache):
    """Rohspuren wie Runde 3/4; die Motivspur geht danach durch dieselbe Vokalformung wie das Chorbett."""
    rs = R.rohschichten(cache)
    pad = 4.0
    rs["motiv"] = choir_post(rs["motiv"][-n_of(pad):] + rs["motiv"], R.FORMANT, LOW_MOTIV, pad)
    return rs


def geformt(x, low):
    """Eine einzelne Note durch die Vokalformung und die Gleichanteil-Entfernung wie im Mix (nur fuer die Messreihe)."""
    return hp1(choir_post(x, R.FORMANT, low, 0.0), 20.0)


def probe(ordner):
    ordner = Path(ordner)
    ordner.mkdir(parents=True, exist_ok=True)
    zeilen = []
    for nm, x in (("Runde 4 gestrichen E4 (0,75 s)", R4.gestrichen(64, 0.75, 1.0, 1)),
                  ("Runde 5 Chorstimme E4 (0,75 s, geformt)", geformt(chor_stimme(64, 0.75, 1.0, 1), LOW_MOTIV)),
                  ("Runde 5 Chorstimme E4 (1,4 s, geformt)", geformt(chor_stimme(64, 1.4, 1.0, 1), LOW_MOTIV)),
                  ("Bett Chor E3 (3 s, geformt)", geformt(K.choir_raw(52, 3.0, 1.0, attack=1.6, release=1.8, seed=3), R.LOW))):
        zeilen.append(V.zeile_ton(V.messen_ton_signal(x, SR, nm)))
    print("\n".join(V.KOPF_TON + zeilen))
    z2 = []
    for nm, x in (("Runde 3 Snare", R.snare3(190.0, 0.035, 0.045, 1.2, 22)), ("Runde 4 Feldtrommel-Snare", R4.snare4()),
                  ("Runde 5 Snare (a, zurueckgenommen)", kit5a()["snare"])):
        z2.append(V.zeile_trommel(V.messen_trommel_signal(x, SR, nm)))
    print("\n".join(V.KOPF_TROMMEL + z2))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus")
    ap.add_argument("--pegel", action="store_true")
    ap.add_argument("--probe")
    ap.add_argument("--motiv-db", type=float, default=MOTIV_DB)
    ap.add_argument("--wav")
    a = ap.parse_args()
    if a.probe:
        probe(a.probe)
        return
    einrichten(a.motiv_db)
    cache = os.environ.get("SILVERASH_MUSIK_CACHE")
    cpath = Path(cache) / "b907-r5-bett.pkl" if cache else None
    out = Path(a.aus)
    (out / "stems").mkdir(parents=True, exist_ok=True)
    sha = []
    for var, kitfn in (("a", kit5a), ("b", R4.kit4)):
        R.kit = kitfn
        rs = rohschichten5(cpath)
        sch = R.schichten(rs)
        print(R.pegel_ausgabe(sch, "Variante %s: Schichten vor der Kette" % var), flush=True)
        if a.pegel:
            continue
        res, stems, g, sc = R.bauen(sch)
        print(R.pegel_ausgabe(stems, "Variante %s: Stems im Endpegel" % var))
        print("Faktor sc %.3f g %.3f" % (sc, g))
        print("Naht Mischung:", R.naht(res))
        R.schreiben(out, "kampf-r5-" + var, res, sha)
        if var == "a":
            for k, nm in (("bett", "bett"), ("schlag", "schlagwerk"), ("bass", "bass"), ("motiv", "motiv")):
                print("Naht %s:" % nm, R.naht(stems[k]))
                R.schreiben(out / "stems", "kampf-r5-a-" + nm, stems[k], sha)
            if a.wav:
                w = Path(a.wav)
                w.mkdir(parents=True, exist_ok=True)
                write_wav(w / "bett.wav", stems["bett"])
                write_wav(w / "motiv.wav", stems["motiv"])
    if not a.pegel:
        with open(out / "wav.sha256", "w", encoding="utf-8", newline="\n") as h:
            h.write("\n".join(sha) + "\n")


if __name__ == "__main__":
    main()
