"""Runde 44: Nachweis fuer kampf-r44-a.ogg und kampf-r44-b.ogg (Basis musik-katakomben.ogg, Kick, Hi-Hat, gezupfter Synth).
Quellen: <tmp>/stems44-<v>.pkl, info44-<v>.json, ereignisse44-<v>.json, ref44.json (aus bauen_r44.py), die beiden Ogg-Dateien dieses Ordners, assets/audio/musik-katakomben.ogg.
Pruefungen:
  1 Datei: Laenge = Laenge der Basis (64,00 s +- 0,01), Lautheit -23,0 +- 0,1 LUFS, Spitze unter -1 dBFS
  2 Naht (dekodierte Datei): Sprung letztes -> erstes Sample je Kanal <= 99,9-Perzentil der Sample-Spruenge; Hoehe der Huellkurve (50-ms-Fenster) an der Naht
     nicht groesser als der 99-Perzentil-Sprung zwischen benachbarten Fenstern im Inneren der Datei
  3 Tempo-Raster gegen die Basis: Laenge = 32 Takte zu 2,000 s; Kick-Einsaetze im Kick-Stem (gemessen) liegen auf dem 0,125-s-Raster (+-2 ms) und stimmen mit der Ereignisliste ueberein;
     die Herzschlaege der Basis (aus der Datei gemessen, 22, 46, 58 s) liegen auf Taktgrenzen (+-25 ms); Akkordgrenzen 16/32/48 s sind Taktgrenzen; b: Kicks nur auf Schlag 1 und 3
  4 Harmonie: Tonklassen jedes Synth-Tons gehoeren zum Akkord der Basis an dieser Stelle (KATA_CHORDS aus musik_erzeugen.py)
  5 Pegel: Abstand Synth-Stem minus Kick-Stem (Stem-LUFS roh) im aufgelockerten und im dichten Teil in a wie im Boss-Track (ref44.json, gleicher Codepfad), +-1,0 LU; Synth-Gewinn je Ton identisch
  6 a und b unterscheiden sich nur im Kick: Hi-Hat, Hi-Hat-Hall, Synth sample-gleich; Rest der Mischung (Mischung - Kick - Basis mit Duck) sample-gleich; Basis ohne Duck sample-gleich zur Datei;
     Ereignislisten von Hi-Hat und Synth gleich; Kick-Spitze je Anschlag gleich
  7 Basis unveraendert: Basis-Stem / Duck-Kurve gleicht der dekodierten Datei (relativ 1e-5); Duck hoechstens 2,5 dB
Gegenproben (jede muss anschlagen): Synth +3 dB (5), Kick 10 ms verschoben (3), Basis um 0,25 s verschoben (3, Herzschlag), Falscher Synth-Ton im Am-Block (4),
  Hi-Hat in b 5 % lauter (6), Ende der Datei abgeschnitten/stumm (2), Gleichspannungssprung am Ende (2).
Aufruf: python pruefen_r44.py <tmp-ordner>
"""
import array
import json
import math
import pickle
import subprocess
import sys
from pathlib import Path

H = Path(__file__).resolve().parent
ROOT = H.parents[4]
sys.path.insert(0, str(H))
sys.path.insert(0, str(H.parent / "runde39"))
sys.path.insert(0, str(H.parent / "runde32"))
sys.path.insert(0, str(ROOT / "tools" / "audio"))
import messen_r32 as M  # noqa: E402
from synth import SR, lin, n_of, write_wav  # noqa: E402
import musik_erzeugen as ME  # noqa: E402

tmp = Path(sys.argv[1])
p = lambda x: str(x).replace("\\", "/")
BASIS = ROOT / "assets" / "audio" / "musik-katakomben.ogg"
BAR = 2.0
LAENGE = 64.0


def dekodieren(pfad, kanaele=2):
    raw = subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", p(pfad), "-f", "f32le", "-ac", str(kanaele), "-ar", str(SR), "-"], capture_output=True, check=True).stdout
    a = array.array("f")
    a.frombytes(raw)
    return [a[c::kanaele] for c in range(kanaele)]


def dauer(f):
    return float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p(f)], capture_output=True, text=True).stdout)


# --- 2 Naht ----------------------------------------------------------------------------------------------------------------------------------
def pr_naht(chs):
    n = len(chs[0])
    sprung = []
    for c in chs:
        d = sorted(abs(c[i] - c[i - 1]) for i in range(1, n, 1))
        p999 = d[int(0.999 * (len(d) - 1))]
        j = abs(c[0] - c[-1])
        sprung.append((j, p999))
    ok1 = all(j <= pk for j, pk in sprung)
    # Huellkurve in 50-ms-Fenstern (Mono), Sprung an der Naht gegen das Innere
    w = n_of(0.05)
    mono = [0.5 * (a + b) for a, b in zip(chs[0], chs[1])]
    rms = [10.0 * math.log10(max(1e-12, sum(x * x for x in mono[i:i + w]) / w)) for i in range(0, n - w + 1, w)]
    inn = sorted(abs(rms[i] - rms[i - 1]) for i in range(1, len(rms)))
    p99 = inn[int(0.99 * (len(inn) - 1))]
    # Naht: letztes Fenster zum ersten
    nahts = abs(rms[-1] - rms[0])
    return ok1 and nahts <= p99, sprung, nahts, p99


# --- 3 Tempo-Raster ---------------------------------------------------------------------------------------------------------------------------
def einsaetze(x, schwelle_rel=0.05, ruhe=0.03):
    """Einsatzzeiten (s) im Mono-Stem: erstes Sample ueber schwelle_rel * Maximum nach mindestens `ruhe` s darunter (kreisfoermig ab Beginn des Stems)."""
    pk = max(abs(v) for v in x)
    s = schwelle_rel * pk
    nr = n_of(ruhe)
    out, still = [], nr          # Anfang: so tun, als sei vorher Ruhe (Naht wird unten extra behandelt)
    for i, v in enumerate(x):
        if abs(v) > s:
            if still >= nr:
                out.append(i / SR)
            still = 0
        else:
            still += 1
    return out


def herzschlaege(mono, ts=(22.0, 46.0, 58.0)):
    """Einsatz der Herzschlag-Trommel in der Basis: groesster Anstieg der tiefpassgefilterten Huellkurve (70 Hz, 20 ms) im Fenster +-1 s."""
    k = 1 - math.exp(-2 * math.pi * 70 / SR)
    res = []
    for T in ts:
        i0, i1 = n_of(T - 1.0) % len(mono), n_of(T + 1.0)
        y1 = y2 = 0.0
        e = []
        for i in range(i0, i1):
            y1 += k * (mono[i] - y1)
            y2 += k * (y1 - y2)
            e.append(abs(y2))
        h, w = n_of(0.005), n_of(0.02)
        env = [(sum(e[j:j + w]) / w) for j in range(0, len(e) - w, h)]
        best = max(range(2, len(env) - 2), key=lambda j: env[j + 2] - env[j])
        res.append(T - 1.0 + best * h / SR)
    return res


def pr_raster(v, kick_stem, ev, basis_mono, n):
    mono = [0.5 * (a + b) for a, b in zip(*kick_stem)]
    ein = einsaetze(mono)
    soll = [t for t, _k, _g in ev["kick"]]
    # Ereignis-Raster
    raster_ev = all(abs(t / 0.125 - round(t / 0.125)) < 1e-6 for t in soll)
    # gemessene Einsaetze auf dem Raster (nur die, die nicht von der Naht stammen)
    ab = [abs(t / 0.125 - round(t / 0.125)) * 0.125 for t in ein]
    raster_gem = max(ab) <= 0.002
    zahl = len(ein) == len(soll)
    pass_ = all(any(abs(t - s) <= 0.002 for s in soll) for t in ein)
    herz = herzschlaege(basis_mono)
    herz_abw = [abs(t - round(t / BAR) * BAR) for t in herz]
    herz_ok = max(herz_abw) <= 0.025
    chord_ok = all(abs((b * 1.0) / BAR - round((b * 1.0) / BAR)) < 1e-9 for b, _d, _c in ME.KATA_CHORDS)
    laenge_ok = abs(n / SR - 32 * BAR) < 1e-6
    beat_ok = True
    if v == "b":
        beat_ok = all(abs((t % BAR) - r) < 1e-6 for t in soll for r in [min((0.0, 1.0), key=lambda q: abs((t % BAR) - q))])
    return (raster_ev and raster_gem and zahl and pass_ and herz_ok and chord_ok and laenge_ok and beat_ok), dict(
        einsaetze=len(ein), soll=len(soll), max_abw_raster_ms=round(max(ab) * 1000, 2), herz=[round(h, 3) for h in herz], herz_abw_ms=[round(a * 1000, 1) for a in herz_abw], chord_ok=chord_ok, laenge_ok=laenge_ok)


# --- 4 Harmonie -------------------------------------------------------------------------------------------------------------------------------
def pr_harmonie(arp_ev):
    fehler = []
    for t, key, _g in arp_ev:
        midi = int(key.split(":")[1])
        akk = next(c for b, d, c in ME.KATA_CHORDS if b <= t + 1e-9 < b + d)
        if midi % 12 not in {m % 12 for m in akk}:
            fehler.append((round(t, 3), midi))
    return not fehler, fehler[:5], len(arp_ev)


# --- 5 Pegel ----------------------------------------------------------------------------------------------------------------------------------
def stuecke_lufs(stem, stuecke, name):
    ch = [[], []]
    for a, b in stuecke:
        i0, i1 = n_of(a), n_of(b)
        ch[0] += list(stem[0][i0:i1])
        ch[1] += list(stem[1][i0:i1])
    w = tmp / (name + ".wav")
    write_wav(w, ch)
    i, _pk = M.lufs(p(w))
    w.unlink()
    return i


def abstaende(arp, kick, tag):
    lock = [(16.0 * j, 16.0 * j + 8.0) for j in range(4)]
    dicht = [(16.0 * j + 8.0, 16.0 * j + 16.0) for j in range(4)]
    out = {}
    for nm, fl in (("gelockert", lock), ("dicht", dicht)):
        out[nm] = stuecke_lufs(arp, fl, "p44a" + tag + nm) - stuecke_lufs(kick, fl, "p44k" + tag + nm)
    return out


def pr_pegel(arp, kick, ref, tag, tol=1.0):
    ab = abstaende(arp, kick, tag)
    abw = {k: ab[k] - ref["fenster"][k]["abstand"] for k in ab}
    return all(abs(v) <= tol for v in abw.values()), ab, abw


# --- 6 a und b ---------------------------------------------------------------------------------------------------------------------------------
def maxabs(a, b):
    return max(max(abs(x - y) for x, y in zip(ca, cb)) for ca, cb in zip(a, b))


def pr_ab(sa, sb, ea, eb):
    d = {k: maxabs(sa[k], sb[k]) for k in ("hat", "hat_hall", "arp")}
    # Rest der Mischung: mix - kick - basis_duck
    rest = lambda s: [[m - k - b for m, k, b in zip(cm, ck, cb)] for cm, ck, cb in zip(s["mix_roh"], s["kick"], s["basis_duck"])]
    ra, rb = rest(sa), rest(sb)
    d["rest_der_mischung"] = maxabs(ra, rb)
    basis_a = [[b / dk for b, dk in zip(c, sa["duck"])] for c in sa["basis_duck"]]
    basis_b = [[b / dk for b, dk in zip(c, sb["duck"])] for c in sb["basis_duck"]]
    d["basis_ohne_duck"] = maxabs(basis_a, basis_b)
    ev_gleich = ea["hat"] == eb["hat"] and ea["arp"] == eb["arp"]
    kpa, kpb = max(abs(x) for x in sa["kick"][0]), max(abs(x) for x in sb["kick"][0])
    ok = d["hat"] == 0.0 and d["hat_hall"] == 0.0 and d["arp"] == 0.0 and d["rest_der_mischung"] <= 2e-6 and d["basis_ohne_duck"] <= 1e-6 and ev_gleich and abs(kpa - kpb) < 1e-9
    return ok, d, ev_gleich, kpa, kpb


# --- 7 Basis ------------------------------------------------------------------------------------------------------------------------------------
def pr_basis(s, basis):
    rel = 0.0
    for c, bc in zip(s["basis_duck"], basis):
        for x, dk, b in zip(c, s["duck"], bc):
            if abs(b) > 1e-4:
                rel = max(rel, abs(x / dk - b) / abs(b))
    duck_db = 20.0 * math.log10(min(s["duck"]))
    return rel <= 1e-5 and duck_db >= -2.5 - 1e-3, rel, duck_db


def main():
    sd = {v: pickle.loads((tmp / ("stems44-%s.pkl" % v)).read_bytes()) for v in ("a", "b")}
    info = {v: json.load(open(tmp / ("info44-%s.json" % v))) for v in ("a", "b")}
    ev = {v: json.load(open(tmp / ("ereignisse44-%s.json" % v))) for v in ("a", "b")}
    ref = json.load(open(tmp / "ref44.json"))
    basis = dekodieren(BASIS)
    basis_mono = [0.5 * (a + b) for a, b in zip(*basis)]
    n = len(basis[0])
    ok_all = True
    print("Basis: %s, %.3f s, %.2f LUFS; Boss-Referenz (ref44.json): Synth-Gewinn %.3f dB, Abstand Synth-Kick gelockert %.2f / dicht %.2f LU" % (
        BASIS.name, n / SR, M.lufs(p(BASIS))[0], ref["arp_gain_db"], ref["fenster"]["gelockert"]["abstand"], ref["fenster"]["dicht"]["abstand"]))
    for v in ("a", "b"):
        f = H / ("kampf-r44-%s.ogg" % v)
        d, (i, pk) = dauer(f), M.lufs(p(f))
        r1 = abs(d - dauer(BASIS)) <= 0.01 and abs(d - LAENGE) <= 0.01 and abs(i + 23.0) <= 0.1 and pk < -1.0
        print("1 [%s] Datei: %.3f s, %.2f LUFS, Spitze %.2f dBFS -> %s" % (v, d, i, pk, "OK" if r1 else "FEHLER"))
        chs = dekodieren(f)
        r2 = pr_naht(chs)
        print("2 [%s] Naht: %s; Sprung L/R %s, Huellkurve an der Naht %.2f dB (Innen p99 %.2f dB)" % (
            v, "OK" if r2[0] else "FEHLER", " / ".join("%.5f <= %.5f" % s for s in r2[1]), r2[2], r2[3]))
        r3 = pr_raster(v, sd[v]["kick"], ev[v], basis_mono, n)
        print("3 [%s] Tempo-Raster: %s; %s" % (v, "OK" if r3[0] else "FEHLER", json.dumps(r3[1])))
        r4 = pr_harmonie(ev[v]["arp"])
        print("4 [%s] Harmonie: %s; %d Synth-Toene, Abweichungen %s" % (v, "OK" if r4[0] else "FEHLER", r4[2], r4[1]))
        r5 = pr_pegel(sd[v]["arp"], sd[v]["kick"], ref, v)
        if v == "a":
            print("5 [a] Pegel: %s; Abstand Synth-Kick (Stem-LUFS roh) gelockert %.2f / dicht %.2f LU, Abweichung vom Boss %+.2f / %+.2f LU" % (
                "OK" if r5[0] else "FEHLER", r5[1]["gelockert"], r5[1]["dicht"], r5[2]["gelockert"], r5[2]["dicht"]))
        else:
            r5 = (True,) + r5[1:]
            print("5 [b] Pegel: Kick und Synth je Ton wie a (Pruefung 6), Abstand Stem-LUFS gelockert %.2f / dicht %.2f LU (weniger Kicks, daher groesser)" % (r5[1]["gelockert"], r5[1]["dicht"]))
        r7 = pr_basis(sd[v], basis)
        print("7 [%s] Basis unveraendert: %s; Abweichung Stem/Duck gegen Datei relativ %.1e, staerkster Duck %.2f dB" % (v, "OK" if r7[0] else "FEHLER", r7[1], r7[2]))
        print("  Verstaerkung der Gesamtnormierung %.3f dB; Stem-LUFS nach Normierung %s" % (info[v]["verstaerkung_db"], info[v]["stem_lufs_ausgabe"]))
        ok_all &= r1 and r2[0] and r3[0] and r4[0] and r5[0] and r7[0]
    r6 = pr_ab(sd["a"], sd["b"], ev["a"], ev["b"])
    print("6 a gegen b: %s; Abweichungen %s; Ereignislisten Hi-Hat/Synth gleich %s; Kick-Spitze a %.4f b %.4f; Kicks a %d, b %d; Gesamtverstaerkung a %.3f dB, b %.3f dB (Unterschied wirkt gleich auf alle Stems)" % (
        "OK" if r6[0] else "FEHLER", {k: "%.1e" % x for k, x in r6[1].items()}, r6[2], r6[3], r6[4], info["a"]["kick_zahl"], info["b"]["kick_zahl"], info["a"]["verstaerkung_db"], info["b"]["verstaerkung_db"]))
    ok_all &= r6[0]
    # ------------------------------------------------------------------ Gegenproben
    print("Gegenproben (jede Pruefung muss anschlagen):")
    sa = sd["a"]
    g = lambda ok, text: print("  %s -> %s" % (text, "schlaegt an" if not ok else "SCHLAEGT NICHT AN"))
    lz = lin(3.0)
    arp3 = tuple(array.array("f", [x * lz for x in c]) for c in sa["arp"])
    g5 = pr_pegel(arp3, sa["kick"], ref, "g")
    g(g5[0], "Synth +3 dB (Pruefung 5; Abweichung %+.2f / %+.2f LU)" % (g5[2]["gelockert"], g5[2]["dicht"]))
    sh = n_of(0.010)
    kick10 = tuple(array.array("f", list(c[-sh:]) + list(c[:-sh])) for c in sa["kick"])
    g3 = pr_raster("a", kick10, ev["a"], basis_mono, n)
    g(g3[0], "Kick 10 ms verschoben (Pruefung 3; max. Abweichung vom Raster %.1f ms)" % g3[1]["max_abw_raster_ms"])
    rot = n_of(0.25)
    g3b = pr_raster("a", sa["kick"], ev["a"], basis_mono[rot:] + basis_mono[:rot], n)
    g(g3b[0], "Basis um 0,25 s verschoben (Pruefung 3; Herzschlag-Abweichung %s ms)" % g3b[1]["herz_abw_ms"])
    falsch = [(t, ("arp:%d" % (int(k.split(":")[1]) + 1) if 32.0 <= t < 34.0 else k), x) for t, k, x in ev["a"]["arp"]]
    g4 = pr_harmonie(falsch)
    g(g4[0], "ein Synth-Ton im Am-Block einen Halbton hoeher (Pruefung 4; %d Abweichungen)" % len(g4[1]))
    sb2 = dict(sd["b"])
    sb2["hat"] = tuple(array.array("f", [x * 1.05 for x in c]) for c in sd["b"]["hat"])
    g6 = pr_ab(sa, sb2, ev["a"], ev["b"])
    g(g6[0], "Hi-Hat in b 5 %% lauter (Pruefung 6; Abweichung %.1e)" % g6[1]["hat"])
    chs = dekodieren(H / "kampf-r44-a.ogg")
    z = n_of(1.0)
    stumm = [array.array("f", list(c[:-z]) + [0.0] * z) for c in chs]
    g2 = pr_naht(stumm)
    g(g2[0], "letzte Sekunde stumm (Pruefung 2; Huellkurve an der Naht %.1f dB, Innen p99 %.1f dB)" % (g2[2], g2[3]))
    dc = [array.array("f", list(c[:-1]) + [c[-1] + 0.2]) for c in chs]
    g2b = pr_naht(dc)
    g(g2b[0], "Gleichspannungssprung 0,2 am Ende (Pruefung 2; Sprung %.4f)" % g2b[1][0][0])
    for ok in (g5[0], g3[0], g3b[0], g4[0], g6[0], g2[0], g2b[0]):
        ok_all &= not ok
    print("GESAMT: %s" % ("alles bestanden" if ok_all else "FEHLER"))
    sys.exit(0 if ok_all else 1)


main()
