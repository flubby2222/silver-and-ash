"""Nachweis Runde 12 (#907): (1) nur die Toms sind anders, alle anderen Stimmen und Spuren sind r9-b; (2) Tonhoehe der Toms in der ganzen Spur (Spektralspitze
der trockenen Tom-Spur ueber alle Einsaetze, wie Befund 2 der Runde 11); (3) Stems und Dateien (Lautheit, Naht) gegen r9-b.
Aufruf: python messen_r12_stems.py <ordner mit roh-r8.pkl>   (nur Messung)"""
import math
import pickle
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r11 as B11  # noqa: E402
import bauen_r12 as B12  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r3 as R  # noqa: E402
import messen_r11 as M  # noqa: E402
import messen_r11_stems as S  # noqa: E402

SR = 44100


def db(v):
    return 20 * math.log10(max(v, 1e-12))


def nachweis_stimmen(cache):
    B7.setup()
    rs0, _ = pickle.loads((Path(cache) / "roh-r8.pkl").read_bytes())
    kit0 = R.kit()
    ev = [(t, nm, g * B11.GAINS[nm]) for t, nm, g in B7.drum_events7()]
    tom_t = [t for t, nm, g in ev if nm in ("tomE", "tomB")]
    print("Einsaetze: %d Toms von %d Schlagwerk-Ereignissen" % (len(tom_t), len(ev)))
    for st in "ab":
        kit = dict(kit0)
        for nm in B12.STIMMEN:
            kit[nm] = [v * 0.5 for v in B12.ersatz(nm, st)]
        gleich = [nm for nm in kit0 if kit[nm] is kit0[nm]]
        anders = [nm for nm in kit0 if kit[nm] is not kit0[nm]]
        rs, k, pk0, pk1 = B11.drums_neu(rs0, kit, ev)
        d0, d1 = rs0["drums"], rs["drums"]
        diff = [a - b for a, b in zip(d0, d1)]
        # Fenster nach jedem Tom-Einsatz (Klanglaenge 0,8 s + 10 ms Jitter-Reserve)
        mask = bytearray(len(diff))
        for t in tom_t:
            for i in range(int(t * SR) - 441, int((t + 0.82) * SR)):
                mask[i % len(diff)] = 1   # die Spur ist eine Schleife: Klaenge am Ende laufen an den Anfang durch (R.add_wrapped)
        aussen = max((abs(v) for v, m in zip(diff, mask) if not m), default=0.0)
        innen = max(abs(v) for v, m in zip(diff, mask) if m)
        hats = max(abs(a - b) for a, b in zip(rs0["hats"], rs["hats"]))
        andere = {k_: (rs[k_] is rs0[k_]) for k_ in rs0 if k_ not in ("drums", "hats")}
        print("Fassung %s: Kit-Stimmen unveraendert %s, ersetzt %s | Schlagwerk-Spur: groesste Abweichung ausserhalb der Tom-Fenster %.3g, innerhalb %.3f | Hi-Hat-Spur groesste Abweichung %.3g | uebrige Spuren (bett, bass, ...) identisch: %s"
              % (st, gleich, anders, aussen, innen, hats, andere), flush=True)
    return rs0, kit0, ev


def tonhoehe_toms(kit0, ev):
    """Spektralspitze der trockenen Tom-Spur (alle Tom-Einsaetze der Folge, 8192er Fenster gemittelt)."""
    toms = [e for e in ev if e[1] in ("tomE", "tomB")]
    for nm, kit in (("r9-b", kit0), ("r12-a", dict(kit0, **{n: B12.ersatz(n, "a") for n in B12.STIMMEN})),
                    ("r12-b", dict(kit0, **{n: B12.ersatz(n, "b") for n in B12.STIMMEN}))):
        x = R.hits(toms, kit, 5, 0.0)
        N = 8192
        P = M.leistung_mittel(x, N=N, hop=4096)
        pk = M.spitzen3(P, N, fmin=40.0, fmax=200.0)
        print("Tom-Spur %-6s Spitzen (40-200 Hz) %s | Rauschanteil %.1f %% | Flachheit %.1f dB" % (
            nm, [(round(f, 1), round(d, 1)) for f, d in pk], M.rauschanteil(P, N), M.flachheit(P, N)), flush=True)


def stems_gegen_r9b():
    for st in "ab":
        for teil in ("bett", "bass", "motiv", "schlag"):
            x0 = S.laden(HERE / "runde9" / "stems" / ("hub-r9-b-%s.ogg" % teil))
            x1 = S.laden(HERE / "stems" / ("hub-r12-%s-%s.ogg" % (st, teil)))
            n = min(len(x0), len(x1))
            g = sum(a * b for a, b in zip(x0[:n], x1[:n])) / max(1e-30, sum(b * b for b in x1[:n]))  # beste Verstaerkung x1 -> x0
            res = [a - g * b for a, b in zip(x0[:n], x1[:n])]
            r = math.sqrt(sum(v * v for v in res) / n)
            r0 = math.sqrt(sum(v * v for v in x0[:n]) / n)
            print("Stem %-6s %s: Laenge %d/%d Samples | Verstaerkung %+.3f dB | Rest nach Abzug %.1f dB gegen Stem (%.1f dBFS)" % (
                teil, st, len(x0), len(x1), db(g), db(r) - db(r0), db(r)), flush=True)


if __name__ == "__main__":
    cache = sys.argv[1]
    rs0, kit0, ev = nachweis_stimmen(cache)
    print("## Tonhoehe der Tom-Spur", flush=True)
    tonhoehe_toms(kit0, ev)
    print("## Stems gegen r9-b", flush=True)
    stems_gegen_r9b()
    print("## Schlag-Stems (Spektrum)", flush=True)
    S.stem(HERE / "runde9" / "stems" / "hub-r9-b-schlag.ogg", "r9-b")
    for st in "ab":
        S.stem(HERE / "stems" / ("hub-r12-%s-schlag.ogg" % st), "r12-" + st)
    print("## Doppeldateien", flush=True)
    S.datei(HERE / "runde9" / "hub-r9-b-2x.ogg", "r9-b")
    for st in "ab":
        S.datei(HERE / ("hub-r12-%s-2x.ogg" % st), "r12-" + st)
    print("FERTIG", flush=True)
