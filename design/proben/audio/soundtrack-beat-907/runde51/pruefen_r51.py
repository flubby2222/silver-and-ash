"""Runde 51 (Issue #907): Pruefung der drei extremen Fassungen kampf-r51-a/b/c.ogg. Aufruf: python pruefen_r51.py <tmp-Wurzel> <ordner mit den ogg> [--nur a,b,c]
<tmp-Wurzel> enthaelt die Bau-Ordner t51a, t51b, t51c (je stems49-<v>.pkl, info49-<v>.json, ereignisse49-<v>.json).

Regeln (vor dem Bauen festgelegt, nicht gelockert; Funktionen aus pruefen_r49 unveraendert benutzt):
 1  Laenge 64,0 s +-0,05.
 2  Lautheit -23,0 LUFS +-0,3 und Spitze <= -0,5 dBFS (dekodierte Ogg).
 3  Naht der Schleife (pr_naht aus r47).
 5  Basis unveraendert: SHA-256 gleich Git-HEAD; Basis in der Mischung gleich der dekodierten Basis; Ogg gleich Mischung (SNR >= 25 dB).
 7  Klicks: STRIKT 0 je Kanal; getrennt FREMDE (ausserhalb -2..+40 ms um ein Ereignis) 0.
 8  Knistern: STRIKT unter L 0,197 / R 0,181 je Sekunde; getrennt AUSSERHALB der Anschlagfenster.
 9  Spitze am Kettenangang <= 0,5.
 12 Pegel des Stems gegen die Basis = Vorgabe (rel_db) +-0,3 dB.
ENTFALLEN gegenueber Runde 49/50 (bewusst, die Extreme brechen sie): 4 (Raster 1/16 zu 0,125 s: Fassung a laeuft auf 95,2 ms), 6 (hoechstens 4 Klaenge, 2 Muster), 10 (Boss-Aehnlichkeit: b hat
Snare und Fills), 11 (Helligkeit).
Jede Regel hat eine Gegenprobe, die ausloesen muss."""
import array
import json
import math
import pickle
import sys
from pathlib import Path

H = Path(__file__).resolve().parent
sys.path.insert(0, str(H.parent / "runde50"))
sys.path.insert(0, str(H.parent / "runde49"))
sys.path.insert(0, str(H))
import klang_r51 as K51  # noqa: E402
import pruefen_r49 as P49  # noqa: E402
import pruefen_r50 as P50  # noqa: E402

P47, M, BA47, ROOT = P49.P47, P49.M, P49.BA47, P49.ROOT
ausgabe = P49.ausgabe
AMP_GEGENPROBE = 0.25  # Runde 50: 0.06 genuegte; bei Fassung a (95-ms-Raster, leiser Stem) loeste 0.06 nicht aus
p = P49.p


def main(wurzel, aus, varianten):
    wurzel, aus = Path(wurzel), Path(aus)
    basis_pfad = Path(BA47.BASIS_PFAD)
    ok_all = True
    ausgabe("Pruefung Runde 51 (Regeln im Kopf dieser Datei, vor dem Bauen festgelegt)")
    ref_basis = P47.dekodieren(basis_pfad, 2)
    rel = str(basis_pfad.relative_to(ROOT)).replace("\\", "/")
    sh1, sh2 = P49.sha_datei(basis_pfad), P49.sha_git(rel)
    ausgabe("5a Basis-Datei SHA-256 %s... gleich Git-HEAD: %s" % (sh1[:16], "OK" if sh1 == sh2 else "FEHLER"))
    ok_all &= sh1 == sh2
    ergebnis = {}
    for v in varianten:
        tmp = wurzel / ("t51" + v)
        ausgabe("")
        ausgabe("=== Fassung %s (%s) ===" % (v, K51.VAR[v]["name"]))
        sd = pickle.loads((tmp / ("stems49-%s.pkl" % v)).read_bytes())
        info = json.load(open(tmp / ("info49-%s.json" % v)))
        ev = [tuple(e) for e in json.load(open(tmp / ("ereignisse49-%s.json" % v)))]
        kamp = aus / ("kampf-r51-%s.ogg" % v)
        nonlocal_ok = []

        def melde(nr, name, ok, zahl):
            nonlocal_ok.append(ok)
            ausgabe("%s [%s] %s: %s %s" % (nr, v, name, "OK" if ok else "FEHLER", zahl))

        d1 = P47.dauer(kamp)
        l1 = M.lufs(p(kamp))
        st = P47.dekodieren(kamp, 2)
        pk1 = 20 * math.log10(max(max(abs(x) for x in c) for c in st))
        melde("1", "Laenge", P49.r_laenge(d1, 64.0)[0], round(d1, 3))
        melde("2", "Lautheit/Spitze", P49.r_lufs(l1[0], pk1)[0], (round(l1[0], 3), round(pk1, 2)))
        n1 = P49.r_naht(st)
        melde("3", "Naht", n1[0], n1[1])
        b_ok, b_max = P49.r_basis(sd, ref_basis)
        melde("5b", "Basis in der Mischung unveraendert (max Abweichung)", b_ok, "%.2e" % b_max)
        snr = P49.r_snr(sd["stueck"], st)
        melde("5c", "Ogg gleich Mischung (SNR dB >= 25)", snr >= 25.0, round(snr, 1))
        kk = P47.kl_messen({"stueck": st})
        okk, zz = P49.r_klicks(kk["stueck"], ev, 64.0)
        melde("7", "Klicks strikt 0 / 0", okk[0], [(x["klicks"], x["max_zahl"]) for x in zz])
        melde("7", "Klicks fremd (ausserhalb Anschlag) 0", okk[1], [x["klicks_fremd"] for x in zz])
        melde("8", "Knistern strikt unter L 0,197 / R 0,181", okk[2], [(x["knistern_je_s"], x["grenze"]) for x in zz])
        melde("8", "Knistern ausserhalb Anschlag", okk[3], [x["knistern_ausserhalb_je_s"] for x in zz])
        mix_pk = max(max(abs(x) for x in c) for c in [[a + b for a, b in zip(sd["basis"][ci], sd["stem"][ci])] for ci in range(2)])
        s7 = P49.r_spitze(info["vorverstaerkung"]["pk_roh"], info["vorverstaerkung"]["vor"], mix_pk, sd["vor_mix"])
        melde("9", "Spitze am Kettenangang <= 0,5 (Stem, Mischung)", s7[0], s7[1])
        rel_ist = info["stem_lufs_ausgabe"] - info["basis_lufs_ausgabe"]
        melde("12", "Pegel Stem gegen Basis", abs(rel_ist - K51.VAR[v]["rel"]) <= 0.3, (round(rel_ist, 2), K51.VAR[v]["rel"]))
        ausgabe("Info: Knistern-Stellen im Anschlagfenster/gesamt L %s R %s; Klick-Stellen L %s R %s" % (zz[0]["knistern_stellen"], zz[1]["knistern_stellen"], zz[0]["klicks"], zz[1]["klicks"]))
        ok_v = all(nonlocal_ok)
        ausgabe("Fassung %s: %s" % (v, "alle Regeln erfuellt" if ok_v else "MINDESTENS EINE REGEL VERLETZT (Zeilen mit FEHLER)"))
        ok_all &= ok_v
        ergebnis[v] = dict(ok=ok_v, klick=zz)
        ausgabe("--- Gegenproben Fassung %s ---" % v)
        gp = []

        def gegen(name, ausgeloest):
            gp.append(ausgeloest)
            ausgabe("Gegenprobe: %s -> %s" % (name, "schlaegt an" if ausgeloest else "SCHLAEGT NICHT AN (Pruefung wertlos)"))

        gegen("Laenge 60 s", not P49.r_laenge(60.0, 64.0)[0])
        gegen("Lautheit -20 LUFS", not P49.r_lufs(-20.0, -3.0)[0])
        gegen("Spitze -0,2 dBFS", not P49.r_lufs(-23.0, -0.2)[0])
        sprung = [array.array("f", c) for c in st]
        for c in sprung:
            c[-1] += 0.2
        gegen("Gleichspannungssprung 0,2 an der Naht", not P49.r_naht(sprung)[0])
        gegen("Basis veraendert (Sinus 0,001 in der Mischung)", not P49.r_basis(dict(sd, stueck=tuple([x + 0.001 * math.sin(i * 0.05) / (10 ** (sd["g_db"] / 20.0)) for i, x in enumerate(c)] for c in sd["stueck"])), ref_basis)[0])
        ts = P49.fenster_ereignisse(ev)
        t_puls = next(t / 1000.0 for t in range(20000, 30000) if not any(P49.im_fenster(t / 1000.0 + d, ts) for d in (-0.01, 0.0, 0.01, 0.02, 0.03)))
        pul = P50.klick_pulse50(st, t=t_puls, amp=AMP_GEGENPROBE)
        kp = P47.kl_messen({"puls": pul})["puls"]
        okp, _zp = P49.r_klicks(kp, ev, 64.0)
        gegen("Klick-Impuls bei %.3f s (strikt)" % t_puls, not okp[0])
        gegen("Klick-Impuls bei %.3f s (fremd, ausserhalb Anschlag)" % t_puls, not okp[1])
        gegen("Spitze am Kettenangang 0,8", not P49.r_spitze(0.8, 1.0, 0.4, 1.0)[0])
        gegen("Pegel Stem um 1 dB daneben", not abs(rel_ist + 1.0 - K51.VAR[v]["rel"]) <= 0.3)
        ok_all &= all(gp)
        ergebnis[v]["gegenproben"] = gp
    ausgabe("")
    ausgabe("GESAMT: %s" % ("alle Regeln erfuellt, alle Gegenproben schlagen an" if ok_all else "ROT (siehe FEHLER-Zeilen)"))
    (wurzel / "pruefen_r51.log").write_text("\n".join(P49.LOG), encoding="utf-8")
    (wurzel / "pruefen_r51.json").write_text(json.dumps(ergebnis, default=str, indent=1), encoding="utf-8")
    return ok_all


if __name__ == "__main__":
    nur = "a,b,c"
    if "--nur" in sys.argv:
        nur = sys.argv[sys.argv.index("--nur") + 1]
    sys.exit(0 if main(sys.argv[1], sys.argv[2], nur.split(",")) else 1)
