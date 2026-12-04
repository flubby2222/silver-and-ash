"""Hoerprobe Soundtrack mit Beat, Runde 8 (Issue #907): Hub-Stueck aus r7-b, Lautstaerke der Instrumente an die Chorflaeche angeglichen.

Aufruf:  python bauen_r8.py --aus <ordner> [--pegel] [--ablauf]
Umgebungsvariable SILVERASH_MUSIK_CACHE: Ordner fuer das zwischengespeicherte Chorbett.

Ausgangspunkt ist Fassung b aus Runde 7 (Tonwechsel 0,11 s / 0,34 s, 120 BPM, sechs Teile, Gewichtskurven und Blenden unveraendert, gleiche Samen).
Einzige Aenderung: die Spitzenpegel (R.MIX, dB) von Schlagwerk (Kick, Snare, Hi-Hat, Toms), Bass, Glocke und Chor-Motiv werden um je einen Betrag abgesenkt;
die Chorflaeche bleibt in R.MIX unveraendert. Danach bringt der Endpegel (Mittel -24 dBFS) alles wieder auf dieselbe Gesamtlautheit wie r7-b.
Zwei Stufen (a: kleine, b: deutlichere Annaeherung), die sich nur in diesen Betraegen unterscheiden. Jede Stufe wird als Datei mit zwei Durchlaeufen
hintereinander geschrieben (192 s), damit die Naht Takt 48 -> Takt 1 zu hoeren ist.
"""
import argparse
import math
import os
import sys
from multiprocessing import Pool
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r7 as B7  # noqa: E402,I001  (importiert bauen_r3 zuerst und setzt den Suchpfad)
import bauen_r3 as R  # noqa: E402
import bauen_r6 as B6  # noqa: E402
from synth import n_of  # noqa: E402

# Absenkung der Spitzenpegel in dB gegenueber r7-b (R.MIX: bell -10, choir -1, bass -5, drums -2.8, motiv -6)
# (positiv = leiser, negativ = lauter). Richtung je Instrument nach dem Messwert von r7-b gegenueber der Chorflaeche:
# Bass lag 5,3 dB darueber (leiser), Glocke und Motiv lagen 7 dB darunter (lauter, das Motiv bleibt hinter dem Bett), Schlagwerk lag etwa 1,6 dB darunter
# (nur in Stufe b um 1 dB lauter, nie vor die Flaeche).
STUFEN = {
    "a": dict(drums=0.0, bass=3.0, bell=-2.0, motiv=-2.0),
    "b": dict(drums=-1.0, bass=6.0, bell=-4.0, motiv=-3.0),
}
MIX0 = dict(R.MIX)
FENSTER = (13, 16)  # Takte (0-basiert) fuer den Pegelvergleich: Fläche, Kick, Snare, Hi-Hat, Bass, Glocke (Takt 15) und Motiv (Wendung, Takt 15) sind alle da


def rms_db(x, a, b):
    seg = x[n_of(a * R.BAR):n_of(b * R.BAR)]
    return 10.0 * math.log10(sum(v * v for v in seg) / max(1, len(seg)) + 1e-20)


def trocken_roh(rs, motiv_b, pk_a, smp):
    """Einmal rendern: je Instrument die Spur auf Spitze 1 (Schlagwerk: Rohspur mal 1/Spitze der Summe aus Schlagwerk und Hi-Hat, wie in
    `R.schichten`) mit Pan, Haas und Hall-Send der Gruppe. Gemessen wird danach nach Pan und Hall (= `R.schichten`, vor der PS1-Kette)."""
    ev = [(t, nm, g * {"kick": 1.0, "snare": 0.8, "ghost": 0.8, "tomE": 0.9, "tomB": 0.9, "hat": 0.22}[nm]) for t, nm, g in B7.drum_events7()]
    both = [a + b for a, b in zip(rs["drums"], rs["hats"])]
    gn = 1.0 / max(abs(v) for v in both)
    roh = {}
    for nm, namen, pn in (("Kick", ("kick",), "drums"), ("Snare", ("snare", "ghost"), "drums"), ("Toms", ("tomE", "tomB"), "drums")):
        roh[nm] = ("schlag", [v * gn for v in R.hits([e for e in ev if e[1] in namen], smp, 101, 1.5)], R.PANS["drums"], False, R.DRUM_SEND)
    roh["Hi-Hat"] = ("schlag", [v * gn for v in R.hits([e for e in ev if e[1] == "hat"], smp, 201, 1.5)], R.PANS["hat"], False, R.DRUM_SEND)
    for nm, key, x, pn, haas, send in (("Chorfläche", "choir", rs["choir"], 0.0, True, B7.K.SEND), ("Bass", "bass", rs["bass"], 0.0, False, 0.0),
                                       ("Glocke", "bell", rs["bell"], R.PANS["bell"], False, B7.K.SEND)):
        pk = max(abs(v) for v in x)
        roh[nm] = (key, [v / pk for v in x], pn, haas, send)
    roh["Chor-Motiv"] = ("motiv", [v / pk_a for v in motiv_b], R.PANS["motiv"], False, R.MOTIV_SEND)
    return roh


def _einheit(a):
    """Fensterpegel (dB, Stereo-Leistung) einer Spur bei 0 dB Spitze nach Pan und Hall wie in `R.schichten`."""
    nm, x, pn, haas, send = a
    B7.setup()  # die Pool-Prozesse starten frisch (spawn): R.N, R.BAR und die Hall-Werte muessen hier gesetzt werden
    if send == R.DRUM_SEND:
        # Schlagwerk: `R.schichten` gibt allen Trommeln einen gemeinsamen Faktor; `R.stereo` wuerde jede Spur einzeln auf Spitze 1 ziehen
        # (in Runde 8 und 9 war das ein Messfehler: Snare, Toms und Hi-Hat standen dadurch zu hoch, korrigiert in Runde 10)
        dry = R.pan(x, pn)
    else:
        dry = R.stereo(x, 0.0, pn, haas=haas)
    if send:
        wet = R.hall(dry, send)
        dry = [[p + B7.K.WET * w for p, w in zip(d, ww)] for d, ww in zip(dry, wet)]
    dry = R.kein_gleichanteil(dry)  # der Hall bringt einen grossen Gleichanteil mit, `R.schichten` entfernt ihn
    return nm, 10.0 * math.log10(sum(10 ** (rms_db(c, *FENSTER) / 10.0) for c in dry) / 2.0)


def einheiten(pool, roh):
    return dict(pool.map(_einheit, [(nm, v[1], v[2], v[3], v[4]) for nm, v in roh.items()], chunksize=1))


def trocken_pegel(roh, unit, mix):
    """Pegel je Instrument im Fenster (dBFS, vor der PS1-Kette und vor der Anhebung auf den Endpegel) bei den Spitzenpegeln `mix`."""
    return {nm: unit[nm] + (mix["drums"] if v[0] == "schlag" else mix[v[0]]) for nm, v in roh.items()}


def mit_stufe(st):
    for k, v in MIX0.items():
        R.MIX[k] = v + (-st.get(k, 0.0))
    return dict(R.MIX)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus", required=True)
    ap.add_argument("--pegel", action="store_true")
    ap.add_argument("--ablauf", action="store_true")
    a = ap.parse_args()
    out = Path(a.aus)
    B7.setup()
    MIX0.update(R.MIX)  # erst nach setup(): bauen_r5/r6 stellen R.MIX um
    print('MIX r7-b:', MIX0, flush=True)
    cache = os.environ.get("SILVERASH_MUSIK_CACHE")
    cpath = Path(cache) / ("b907-r7-bett-%d.pkl" % B7.BPM) if cache else None
    with Pool(8) as pool:
        import pickle
        rp = Path(cache) / "roh-r8.pkl" if cache else None
        if rp and rp.exists():
            rs, motiv_b = pickle.loads(rp.read_bytes())
        else:
            rs, motiv_b = B7.rohschichten7(pool, cpath)
            if rp:
                rp.write_bytes(pickle.dumps((rs, motiv_b)))
        pk_a = max(abs(v) for v in rs["motiv"])
        roh = trocken_roh(rs, motiv_b, pk_a, R.kit())
        namen = list(STUFEN)
        unit = einheiten(pool, roh)
        tab = {"r7-b": trocken_pegel(roh, unit, dict(MIX0))}
        for nm in namen:
            tab["r8-" + nm] = trocken_pegel(roh, unit, mit_stufe(STUFEN[nm]))
            mit_stufe({})
        for k, v in tab.items():
            print(k, " | ".join("%s %.1f (Abstand %+.1f)" % (i, d, d - v["Chorfläche"]) for i, d in v.items()), flush=True)
        if a.pegel:
            return
        rs["motiv"] = motiv_b  # Fassung b aus Runde 7
        sha = []
        for nm in namen:
            mit_stufe(STUFEN[nm])
            sch = R.schichten(rs)
            sch["motiv"] = B7.motiv_schicht(motiv_b, pk_a)
            res, stems, g, sc, kern = B7.bauen_par7(pool, sch)
            mean_db = 10 * math.log10(sum(v * v for c in res for v in c) / (2 * R.N))
            print("Stufe %s: Mittel %.2f dBFS, Spitze %.2f dBFS, Faktor g %.3f" % (nm, mean_db, 20 * math.log10(max(abs(v) for c in res for v in c)), g), flush=True)
            print(R.pegel_ausgabe(stems, "Stems im Endpegel (Stufe %s)" % nm), flush=True)
            print("Naht %s:" % nm, R.naht(res), flush=True)
            for k in stems:
                print("Naht %s %s:" % (nm, k), R.naht(stems[k]), flush=True)
                (out / "stems").mkdir(parents=True, exist_ok=True)
                R.schreiben(out / "stems", "hub-r8-%s-%s" % (nm, k), stems[k], sha)
            print(B6.pegel_je_teil(res, "Pegel je Teil (Mischung %s)" % nm), flush=True)
            R.schreiben(out, "hub-r8-%s-2x" % nm, [c + c for c in res], sha)
            del sch, res, stems, kern
        with open(out / "wav-r8.sha256", "w", encoding="utf-8", newline="\n") as h:
            h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
