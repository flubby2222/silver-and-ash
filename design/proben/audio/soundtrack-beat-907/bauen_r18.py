"""Hoerprobe Soundtrack mit Beat, Runde 18 (Issue #907): das Chor-Motiv soll mehr nach Chor klingen (Grundlage r17-a).

Aufrufe (alle brauchen SILVERASH_MUSIK_CACHE mit roh-r8.pkl):
  python bauen_r18.py --tmp <ordner> --motive          Motiv-Spuren a, b, c rendern, auf den Fensterpegel der alten Spur stellen, messen, als pkl in <tmp> ablegen
  python bauen_r18.py --aus <ordner> --tmp <ordner> --stufen a,b,c      Stuecke bauen (liest die pkl aus <tmp>/../motive-r18.pkl, siehe --motive-pkl)
  python bauen_r18.py --aus <ordner> --tmp <ordner> --einzel            Einzelproben: Motiv allein (alt, a, b, c)
  python bauen_r18.py --pegel                                           Abstand Motiv zur Chorflaeche je Fassung
Urteil des Menschen zu Runde 17: "6db ist es. Eine moeglichkeit den Motiv Chor mehr wie einen Chor klingen zu lassen? Klingt eher wie eine Orgel oder so."
Tick bleibt bei +6 dB (r17-a). Noten, Tonhoehe, Hallweg, Einsatz 66 ms und Abfall 201 ms, Abmischung Runde 14 und Lautheit bleiben; nur der Klang der Motivstimme aendert sich.
Alte Stimme (r17-a): drei Impulszug-Stimmen (erhoehtes Kosinus-Fenster, offene Phase 0,55) bei -7/0/+7 Cent, je ein Sinus-Vibrato 4,4 bis 5,0 Hz mit +-0,4 % (+-6,9 Cent),
 danach u-o-Formantfilter (Bandpass 310 -> 450 Hz, 870 -> 800 Hz, 2250 -> 2830 Hz), die unterhalb der Grundtoene (494 bis 784 Hz) liegen oder daneben.
Neue Wege:
  a  Formanten: eine obertonreiche Glottis-Quelle (Ableitung des Stroms, scharfer Schluss), Vokal "ah" (F1 800, F2 1150, F3 2900 Hz) in der Tonlage nachgefuehrt; sonst wie alt (3 Stimmen, gleiches Vibrato).
  b  Ensemble: acht Stimmen (Cent-Streuung), jede mit unregelmaessigem Vibrato (Rate und Tiefe driften, Zittern) und eigenem Einsatz (bis 25 ms Streuung); Quelle und u-o-Filter wie alt.
  c  Alles zusammen: sechs Stimmen, Glottis-Quelle, "ah"-Formanten je Stimme leicht verschoben, unregelmaessiges Vibrato, Einsatzstreuung bis 20 ms, Hauch (Rauschen durch dieselben Formanten) und kurzer Einsatz-Hauch.
"""
import argparse
import math
import os
import pickle
import random
import sys
from multiprocessing import Pool
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))

import bauen_r17 as B17  # noqa: E402,I001  (setzt auch den Suchpfad auf tools/audio)
import bauen_r15 as B15  # noqa: E402
import bauen_r14 as B14  # noqa: E402
import bauen_r11 as B11  # noqa: E402
import bauen_r9 as B9  # noqa: E402
import bauen_r8 as B8  # noqa: E402
import bauen_r7 as B7  # noqa: E402
import bauen_r6 as B6  # noqa: E402
import bauen_r5 as B5  # noqa: E402
import bauen_r3 as R  # noqa: E402
import musik_klang as K  # noqa: E402
from synth import SR, n_of, svf, white  # noqa: E402

REF = HERE / "runde15" / "hub-r15-c-2x.ogg"
ATT, REL = B7.ATT_B, B7.REL_B           # 0,11 s / 0,34 s: 66 ms Anstieg, 201 ms Abfall (10 bis 90 %) der Stimme b aus Runde 7
B15.NAME = "hub-r18-%s-2x%%.0s"
FORMANT_AH = ((800.0, 7.0, 1.0), (1150.0, 9.0, 0.5), (2900.0, 14.0, 0.2))   # Mitte Hz, Guete, Gewicht

PAR = {
    "a": dict(nv=3, det=(-7.0, 0.0, 7.0), reg=True, quelle="glottis", formant=True, fstreu=0.0, hauch=None, puff=None, spread=0.0, post=False),
    "b": dict(nv=8, det_sd=9.0, reg=False, quelle="alt", formant=False, fstreu=0.0, hauch=None, puff=None, spread=0.025, post=True),
    "c": dict(nv=6, det_sd=8.0, reg=False, quelle="glottis", formant=True, fstreu=0.05, hauch=-17.0, puff=-10.0, spread=0.020, post=False),
}


def _quelle(typ, p):
    """Ein Quellwert aus der Phase p (0..1)."""
    if typ == "alt":
        return math.sin(math.pi * p / 0.55) ** 2 if p < 0.55 else 0.0
    if p < 0.45:                                    # Ableitung des Glottisstroms: sanfter Anstieg, scharfer Schluss
        return 0.5 * math.pi / 0.45 * math.sin(math.pi * p / 0.45)
    if p < 0.60:
        return -math.pi / 0.30 * math.sin(0.5 * math.pi * (p - 0.45) / 0.15)
    return 0.0


def _formanten(x, f0, skala):
    y = [0.25 * v for v in svf(x, 1000.0, 0.7, "lp")]
    for fm, q, g in FORMANT_AH:
        fm = max(fm, 1.05 * f0) if fm < 900.0 else fm   # F1 folgt dem Grundton, wenn der ihn ueberholt (Sopran)
        b = svf(x, fm * skala, q, "bp")
        for i, v in enumerate(b):
            y[i] += g * v
    return y


def _rms(x):
    return math.sqrt(sum(v * v for v in x) / max(1, len(x)))


def stimme(m, d, v, k, typ):
    P = PAR[typ]
    rng = random.Random(k * 7919 + m * 31 + ord(typ))
    f0 = K.hz(m)
    n = n_of(d + REL)
    env = K.adsr(n, d, ATT, REL)
    nmax = n + n_of(P["spread"]) + 1
    out = [0.0] * nmax
    for j in range(P["nv"]):
        det = P["det"][j] if "det" in P else max(-16.0, min(16.0, rng.gauss(0.0, P["det_sd"])))
        off = n_of(rng.uniform(0.0, P["spread"])) if P["spread"] else 0
        skala = 1.0 + rng.uniform(-P["fstreu"], P["fstreu"])
        ph = rng.random()
        sig = [0.0] * n
        if P["reg"]:
            vf, vp = rng.uniform(4.4, 5.0), rng.uniform(0.0, 6.28)
            w = 2.0 * math.pi * vf / SR
            for i in range(n):
                c = det + 6.9 * math.sin(w * i + vp)
                ph += f0 * math.pow(2.0, c / 1200.0) / SR
                sig[i] = _quelle(P["quelle"], ph % 1.0)
        else:
            r0, d0 = rng.uniform(4.6, 6.0), rng.uniform(5.0, 11.0)
            s1, s2, s3, s4 = (rng.uniform(0.0, 6.28) for _ in range(4))
            vph = rng.uniform(0.0, 6.28)
            jit = 0.0
            for i in range(n):
                t = i / SR
                slow = 0.5 * math.sin(2.0 * math.pi * 0.37 * t + s1) + 0.5 * math.sin(2.0 * math.pi * 0.91 * t + s2)
                slow2 = 0.5 * math.sin(2.0 * math.pi * 0.53 * t + s3) + 0.5 * math.sin(2.0 * math.pi * 1.27 * t + s4)
                vph += 2.0 * math.pi * r0 * (1.0 + 0.08 * slow2) / SR
                jit = 0.995 * jit + 0.005 * rng.gauss(0.0, 50.0)
                tief = d0 * (1.0 + 0.3 * slow) * min(1.0, max(0.0, (t - 0.12) / 0.25))
                c = det + tief * math.sin(vph) + jit
                ph += f0 * math.pow(2.0, c / 1200.0) / SR
                sig[i] = _quelle(P["quelle"], ph % 1.0)
        if P["formant"]:
            sig = _formanten(sig, f0, skala)
        ton_rms = _rms(sig)
        sig = [a * e for a, e in zip(sig, env)]
        if P["hauch"] is not None:
            nz = _formanten(white(n, rng), f0, skala)
            nz_rms = _rms(nz) or 1.0
            g_h = ton_rms / nz_rms * 10 ** (P["hauch"] / 20.0)
            g_p = ton_rms / nz_rms * 10 ** (P["puff"] / 20.0)
            for i in range(n):
                t = i / SR
                sig[i] += nz[i] * (g_h * env[i] + g_p * math.exp(-t / 0.035) * min(1.0, i / (0.003 * SR)))
        for i in range(n):
            out[off + i] += sig[i]
    return [x * 0.1 * v for x in out]


def _va(a):
    return stimme(*a, "a")


def _vb(a):
    return stimme(*a, "b")


def _vc(a):
    return stimme(*a, "c")


FN = {"a": _va, "b": _vb, "c": _vc}


def motive_rendern(pool, motiv_b_alt):
    """Gibt {fassung: (Spur, Faktor)} zurueck: Spur auf den Fensterpegel der alten Motivspur gestellt."""
    notes = B6.motiv_notes6()
    ziel = B8.rms_db(motiv_b_alt, *B8.FENSTER)
    out = {}
    pad = 4.0
    for st in ("a", "b", "c"):
        m_raw = B6.render_par(pool, notes, FN[st])
        x = B6.choir_post6(m_raw[-n_of(pad):] + m_raw, R.FORMANT, B5.LOW_MOTIV, pad) if PAR[st]["post"] else m_raw
        d = B8.rms_db(x, *B8.FENSTER)
        f = 10 ** ((ziel - d) / 20.0)
        out[st] = [v * f for v in x]
        print("Motiv %s: Fensterpegel vorher %.2f dBFS, Ziel (alt) %.2f dBFS, Faktor %+.2f dB" % (st, d, ziel, ziel - d), flush=True)
    return out


# --- Messung -------------------------------------------------------------------------------------------------------

def _fft(re, im):
    n = len(re)
    j = 0
    for i in range(1, n):
        bit = n >> 1
        while j & bit:
            j ^= bit
            bit >>= 1
        j ^= bit
        if i < j:
            re[i], re[j] = re[j], re[i]
            im[i], im[j] = im[j], im[i]
    ln = 2
    while ln <= n:
        ang = -2.0 * math.pi / ln
        wr, wi = math.cos(ang), math.sin(ang)
        for s in range(0, n, ln):
            cr, ci = 1.0, 0.0
            for q in range(ln // 2):
                a, b = s + q, s + q + ln // 2
                tr, ti = re[b] * cr - im[b] * ci, re[b] * ci + im[b] * cr
                re[b], im[b] = re[a] - tr, im[a] - ti
                re[a], im[a] = re[a] + tr, im[a] + ti
                cr, ci = cr * wr - ci * wi, cr * wi + ci * wr
        ln <<= 1


def spektrum_messung(x, t0, dauer, f0):
    """Oberton-Pegel (dB, auf den staerksten bezogen) k=1..12 im Fenster, Bandanteile und Schwerpunkt."""
    n = 1 << 16
    a = n_of(t0)
    seg = x[a:a + n_of(dauer)]
    re = [seg[i] * (0.5 - 0.5 * math.cos(2 * math.pi * i / len(seg))) if i < len(seg) else 0.0 for i in range(n)]
    im = [0.0] * n
    _fft(re, im)
    p = [re[i] ** 2 + im[i] ** 2 for i in range(n // 2)]
    df = SR / n
    harm = []
    for k in range(1, 13):
        lo, hi = int(k * f0 * 0.97 / df), int(k * f0 * 1.03 / df) + 1
        harm.append(sum(p[lo:hi]))
    mx = max(harm)
    harm_db = [10 * math.log10(h / mx + 1e-12) for h in harm]
    tot = sum(p) + 1e-30
    bands = []
    for lo_hz, hi_hz in ((0, 500), (500, 1000), (1000, 2000), (2000, 4000), (4000, 22050)):
        bands.append(10 * math.log10(sum(p[int(lo_hz / df):int(hi_hz / df)]) / tot + 1e-12))
    zen = sum(i * df * p[i] for i in range(len(p))) / tot
    stark = sorted(range(12), key=lambda i: -harm[i])[:2]
    return harm_db, bands, zen, [(s + 1) * f0 for s in stark]


def anstieg_abfall(x, t_on, t_off, ms=4.0):
    """Anstieg (10 bis 90 % der Huellkurve) des Einsatzes bei t_on und Abfall (90 bis 10 %) nach dem Ende bei t_off, in ms."""
    w = n_of(ms / 1000.0)

    def huell(t_a, t_b):
        a, b = n_of(t_a), n_of(t_b)
        return [math.sqrt(sum(v * v for v in x[i:i + w]) / w) for i in range(a, b, w)]

    e = huell(t_on - 0.05, t_on + 0.45)
    pk = max(e)
    i10 = next(i for i, v in enumerate(e) if v >= 0.1 * pk)
    i90 = next(i for i, v in enumerate(e) if v >= 0.9 * pk)
    rise = (i90 - i10) * ms
    e = huell(t_off - 0.20, t_off + 0.90)
    pk = max(e[:int(0.25 / (ms / 1000.0))])
    j0 = next(i for i, v in enumerate(e) if v <= 0.9 * pk and i > 0)
    j1 = next(i for i, v in enumerate(e) if v <= 0.1 * pk and i > 0)
    return rise, (j1 - j0) * ms


def messen(spuren, motiv_alt):
    notes = B6.motiv_notes6()
    ersten = notes[0]
    letzte = max(notes, key=lambda n: n[0])
    lang = max(notes, key=lambda n: n[1])
    f_l = K.hz(lang[2])
    print("Messung: laengste Note bei %.2f s (%.2f s lang, MIDI %d, %.1f Hz); Anstieg an der ersten Note bei %.2f s, Abfall nach der letzten (Ende %.2f s)" % (lang[0], lang[1], lang[2], f_l, ersten[0], letzte[0] + letzte[1]), flush=True)
    for nm, x in (("alt (r17-a)", motiv_alt), ("a", spuren["a"]), ("b", spuren["b"]), ("c", spuren["c"])):
        harm, bands, zen, stark = spektrum_messung(x, lang[0] + 0.6, 1.4, f_l)
        ri, ab = anstieg_abfall(x, ersten[0], letzte[0] + letzte[1])
        spitze = max(abs(v) for v in x)
        eff = _rms(x[n_of(lang[0] + 0.6):n_of(lang[0] + 2.0)])
        print("%-12s Oberton-Pegel 1..12 (dB): %s" % (nm, " ".join("%.0f" % h for h in harm)), flush=True)
        print("%-12s Bandanteile 0-0,5 / 0,5-1 / 1-2 / 2-4 / >4 kHz (dB zur Summe): %s; Schwerpunkt %.0f Hz; staerkste Obertoene bei %s Hz; Anstieg %.0f ms, Abfall %.0f ms; Spitze/Effektiv (Scheitelfaktor) %.1f dB"
              % (nm, " / ".join("%.1f" % b for b in bands), zen, ", ".join("%.0f" % s for s in stark), ri, ab, 20 * math.log10(spitze / eff)), flush=True)


# --- Pegel, Bauen, Einzelproben -------------------------------------------------------------------------------------

def laden(cache):
    rs0, motiv_b = pickle.loads((Path(cache) / "roh-r8.pkl").read_bytes())
    pk_a = max(abs(v) for v in rs0["motiv"])
    return rs0, motiv_b, pk_a


def pegel(pool, rs0, motive, pk_a, kit0, ev):
    mix = B8.mit_stufe(B14.B_R9B)
    kit, _ = B15.kit_fassung(kit0, ev, "a")
    rs, k, _, _ = B11.drums_neu(rs0, kit, ev)
    mix = dict(mix, drums=mix["drums"] + 20 * math.log10(k))
    for nm, mb in motive.items():
        roh = B8.trocken_roh(rs, mb, pk_a, kit)
        v = B8.trocken_pegel(roh, B8.einheiten(pool, roh), mix)
        print("r18-" + nm, " | ".join("%s %.1f (Abstand zur Chorflaeche %+.1f)" % (i, d, d - v["Chorfläche"]) for i, d in v.items()), flush=True)


def einzel(motive, pk_a, out):
    """Motiv allein (Takte 3 bis 11 der Schleife, Hall des Stuecks), alt und a, b, c, alle mit demselben Gewinn."""
    B8.mit_stufe(B14.B_R9B)
    notes = B6.motiv_notes6()
    t0 = notes[0][0] - 0.3
    a, b = n_of(t0), n_of(t0 + 9 * R.BAR)
    stuecke = {}
    for nm, x in motive.items():
        s = B7.motiv_schicht(x, pk_a)
        stuecke[nm] = [c[a:b] for c in s]
    gew = 10 ** (-3.0 / 20.0) / max(abs(v) for s in stuecke.values() for c in s for v in c)
    sha = []
    for nm, s in stuecke.items():
        y = [[v * gew for v in c] for c in s]
        n = len(y[0])
        fade = n_of(0.05)
        for c in y:
            for i in range(fade):
                c[i] *= i / fade
                c[n - 1 - i] *= i / fade
        R.schreiben(Path(out), "motiv-allein-r18-%s" % nm, y, sha)
    with open(Path(out) / "wav-r18-einzel.sha256", "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("Einzelproben: Gewinn %.2f dB, Spitze -3 dBFS" % (20 * math.log10(gew)), flush=True)


def huellkurve_test():
    """Einzelne Noten (MIDI 64 und 76, 1,0 s, Anschlag 1) ohne Nachfilter-Mischung: Anstieg 10 bis 90 % und Abfall 90 bis 10 % der geglaetteten Huellkurve (10-ms-Fenster, Bezug: Median im Haltebereich)."""
    w = n_of(0.010)
    for typ in ("a", "b", "c"):
        for midi in (64, 76):
            d = 1.0
            x = stimme(midi, d, 1.0, 1, typ)
            e = [math.sqrt(sum(v * v for v in x[i:i + w]) / w) for i in range(0, len(x) - w, w // 2)]
            dt = 0.005
            hold = sorted(e[int(0.30 / dt):int(0.75 / dt)])
            ref = hold[len(hold) // 2]
            up10 = next(i for i, v in enumerate(e) if v >= 0.1 * ref)
            up90 = next(i for i, v in enumerate(e) if v >= 0.9 * ref)
            i_end = int(d / dt)
            dn90 = next(i for i in range(int(0.75 / dt), len(e)) if e[i] <= 0.9 * ref)
            dn10 = next(i for i in range(dn90, len(e)) if e[i] <= 0.1 * ref)
            print("Huellkurve %s MIDI %d: Anstieg %.0f ms, Abfall %.0f ms" % (typ, midi, (up90 - up10) * dt * 1000, (dn10 - dn90) * dt * 1000), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--aus")
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--stufen", default="a,b,c")
    ap.add_argument("--motive", action="store_true")
    ap.add_argument("--einzel", action="store_true")
    ap.add_argument("--pegel", action="store_true")
    ap.add_argument("--huell", action="store_true")
    a = ap.parse_args()
    if a.huell:
        huellkurve_test()
        return
    tmp = Path(a.tmp)
    B7.setup()
    cache = os.environ["SILVERASH_MUSIK_CACHE"]
    rs0, motiv_b, pk_a = laden(cache)
    pkl = Path(cache) / "motive-r18.pkl"
    kit0 = R.kit()
    ev = [(t, nm, g * B11.GAINS[nm]) for t, nm, g in B7.drum_events7()]
    with Pool(8) as pool:
        B8.MIX0.update(R.MIX)
        if a.motive:
            sp = motive_rendern(pool, motiv_b)
            messen(sp, motiv_b)
            pkl.write_bytes(pickle.dumps(sp))
            return
        sp = pickle.loads(pkl.read_bytes())
        if a.pegel:
            pegel(pool, rs0, dict(alt=motiv_b, **sp), pk_a, kit0, ev)
            return
        if a.einzel:
            einzel(dict(alt=motiv_b, **sp), pk_a, a.aus)
            return
        out = Path(a.aus)
        ziel = B9._lufs_datei(["-i", str(B17.REF)])
        print("Ziel-Lautheit (%s) %.2f LUFS" % (B17.REF.name, ziel), flush=True)
        sha = []
        B17._ev.extend(ev)
        for st in a.stufen.split(","):
            B15.NAME = "hub-r18-" + st + "-2x%.0s"
            B15.stueck("a", rs0, sp[st], pk_a, kit0, ev, tmp, out, ziel, sha, pool)   # Fassung "a" der Runde 17 = Tick +6 dB
            print("=== %s fertig" % st, flush=True)
    with open(out / ("wav-r18-%s.sha256" % a.stufen.replace(",", "-")), "w", encoding="utf-8", newline="\n") as h:
        h.write("\n".join(sha) + "\n")
    print("FERTIG", flush=True)


if __name__ == "__main__":
    main()
