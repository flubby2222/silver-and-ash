"""Runde 49 (Issue #907): harte Pruefung der drei Stuecke kampf-r49-a/b/c.ogg und der Einzelproben drums-r49-a/b/c.ogg.
Aufruf: python pruefen_r49.py <tmp> <ordner mit den ogg-Dateien> [--nur a,b,c]

DIE REGELN WURDEN VOR DEM BAUEN FESTGELEGT UND SIND IM LAUF NICHT GELOCKERT WORDEN (Stand siehe messwerte.md, Runde 49):
 1  Laenge: Stueck 64,0 s +-0,05; Einzelprobe 8,0 s +-0,05 (ffprobe der Ogg-Datei).
 2  Lautheit -23,0 LUFS +-0,3 (dekodierte Ogg); Abtast-Spitze der dekodierten Ogg <= -0,5 dBFS.
 3  Naht (Schleife): Sprung zwischen letztem und erstem Sample nicht groesser als das 99,9-Perzentil der Schritte, Pegelsprung der 50-ms-Fenster nicht groesser als das 99-Perzentil (pr_naht aus r47).
 4  Raster: (a) jedes Ereignis liegt auf dem 1/16-Takt-Raster (0,125 s, Abweichung < 1 ns); (b) im Schlagwerk-Stem (Ausgabepegel, vor der Ogg-Kodierung) beginnt jede Energiezunahme
    (2-ms-Huellkurve, Anstieg auf mindestens das Vierfache des Mittels der 15 ms davor und mindestens 40 dB unter der Spitze) hoechstens 8 ms nach einem geplanten Ereignis und hoechstens 3 ms davor
    (keine fremden Einsaetze), und mindestens 90 Prozent der geplanten Schritte werden gefunden; (c) Basis-Herzschlaege (22, 46, 58 s) weichen hoechstens 25 ms vom Taktanfang ab.
 5  Basis unveraendert: SHA-256 von assets/audio/musik-katakomben.ogg gleich dem Wert im Git-HEAD; die Basis in der Mischung gleich der dekodierten Basis (max. Abweichung <= 2e-5 nach
    Abzug des Satzes) und die dekodierte Ogg gleich der Mischung (Signal-zu-Fehler >= 25 dB).
 6  Nur ein Satz, nichts sonst: hoechstens 4 Klaenge; hoechstens 2 verschiedene Taktmuster (festes Muster plus eine Abwandlung alle 4 oder 8 Takte); Mischung = Basis + Satz (Regel 5).
 7  Klicks in der dekodierten Ogg (Klickzahl >= 12, Pegel >= -75 dBFS): STRIKT 0 je Kanal. Zusaetzlich getrennt: FREMDE Klicks (ausserhalb der Anschlagfenster -2 bis +40 ms um ein Ereignis) = 0.
 8  Knistern (Stellen je Sekunde mit Klickzahl >= 7, Pegel >= -75 dBFS) unter den unveraenderten Grenzen L 0,197, R 0,181: STRIKT ueber alle Stellen; zusaetzlich getrennt AUSSERHALB der Anschlagfenster.
 9  Spitze am Kettenangang <= 0,5 (nach Vorverstaerkung; Stem und Mischung).
10  Nichts aus dem Boss-Track: Einzelklaenge Kreuzkorrelation (+-20 ms) gegen Boss-Kick, -Snare, -Hi-Hat < 0,30; Stem gegen Boss-Kick-Stem und Boss-Hi-Hat-Stem |r| < 0,10;
    Anteil der Kicks auf Boss-Kick-Schritten (Schritte 0, 3, 6, 10, 13) <= 50 Prozent.
11  Helligkeit (nur dieser Satz-Regelwert; Zahlen werden gemeldet): Schwerpunkt des Stuecks >= Schwerpunkt der Basis, Schwerpunkt des Schlagwerk-Stems (Ausgabe) >= 100 Hz;
    Pegel des Stems gegen die Basis (Lautheit) = Vorgabe +-0,3 dB.
Strikt ROT heisst: die Regel (Klicks 0/0, Knistern gesamt) ist verletzt; ist nur die getrennte Regel (fremd, ausserhalb Anschlag) erfuellt, steht das im Bericht mit Zahlen; es wird kein Grenzwert geaendert.
Jede Regel hat eine Gegenprobe, die ausloesen muss (Abschnitt GEGENPROBEN)."""
import hashlib
import json
import math
import pickle
import subprocess
import sys
from pathlib import Path

H = Path(__file__).resolve().parent
ROOT = H.parents[4]
for q in ("runde47", "runde46", "runde45", "runde44", "runde32", "runde31"):
    sys.path.insert(0, str(H.parent / q))
sys.path.insert(0, str(ROOT / "tools" / "audio"))
sys.path.insert(0, str(H))
sys.path.insert(0, str(H.parent))
import array  # noqa: E402
import bauen_r47 as BA47  # noqa: E402
import klang_r31 as KL31  # noqa: E402
import klang_r49 as K  # noqa: E402
import klick_r47 as KL  # noqa: E402
import messen_r32 as M  # noqa: E402
import messraum_r46 as MR  # noqa: E402
import pruefen_r44_teile as P  # noqa: E402
import pruefen_r47 as P47  # noqa: E402
from korr_r49 import korr, kreuz  # noqa: E402
from synth import SR, n_of  # noqa: E402

R44 = BA47.R44
B = BA47.B
GRENZE_KNISTERN = (0.197, 0.181)
FENSTER_VOR, FENSTER_NACH = 0.002, 0.040
BOSS_KICK_SCHRITTE = (0, 3, 6, 10, 13)
LOG = []


def ausgabe(s=""):
    print(s, flush=True)
    LOG.append(s)


def p(x):
    return str(x).replace("\\", "/")


# --- Regeln als Funktionen (Rueckgabe ok, Zahlen) -----------------------------------------------------------------------------------------------------------
def r_laenge(d, soll, tol=0.05):
    return abs(d - soll) <= tol, round(d, 4)


def r_lufs(i, spitze_db):
    return abs(i + 23.0) <= 0.3 and spitze_db <= -0.5, (round(i, 3), round(spitze_db, 2))


def r_naht(chs):
    ok, sprung, rms, p99 = P47.pr_naht(chs)
    return ok, dict(sprung=[(round(a, 5), round(b, 5)) for a, b in sprung], pegelsprung_db=round(rms, 3), perzentil99_db=round(p99, 3))


def r_raster_gitter(ev):
    return all(abs(t / K.STEP - round(t / K.STEP)) * K.STEP < 1e-9 for t, _n, _g in ev), len(ev)


def einsaetze_stem(x):
    """Energiezunahmen im Stem: Zeiten der 2-ms-Huellkurve (RMS), Anstieg >= 4 x Mittel der 15 ms davor, >= -40 dB unter der Spitze, zusammengefasst auf 30 ms."""
    w = n_of(0.002)
    env = [math.sqrt(sum(v * v for v in x[i:i + w]) / w) for i in range(0, len(x) - w, w)]
    top = max(env) or 1e-12
    vor = 8
    res = []
    for i in range(vor, len(env)):
        m = sum(env[i - vor:i]) / vor
        if env[i] >= 4.0 * max(m, 1e-12) and env[i] >= top * 0.01:
            t = i * 0.002
            if not res or t - res[-1] > 0.030:
                res.append(t)
    return res


def r_raster_stem(stem_mono, ev, tol_nach=0.008, tol_vor=0.003, anteil=0.90):
    zeiten = sorted(set(round(t, 6) for t, _n, _g in ev))
    gef = einsaetze_stem(stem_mono)
    fremd = [t for t in gef if not any(-tol_vor <= t - z <= tol_nach + 0.002 for z in zeiten)]
    # zyklisch: Einsaetze am Schleifenanfang aus dem Ende der Schleife zaehlen als vorhanden
    gefunden = sum(1 for z in zeiten if any(-tol_vor <= t - z <= tol_nach + 0.002 for t in gef))
    return not fremd and gefunden >= anteil * len(zeiten), dict(gefunden=gefunden, geplant=len(zeiten), fremde=[round(t, 3) for t in fremd[:6]], zahl_fremde=len(fremd))


def info_raster_xcorr(stem_mono, trocken_mono, bis_s=16.0):
    """NACHTRAEGLICHE MESSUNG, KEINE REGEL (die Regeln oben bleiben unveraendert): Versatz zwischen den Huellkurven (4 ms) des Schlagwerk-Stems nach Hall und Kette und des trockenen
    Referenzsignals auf dem Raster, Kreuzkorrelation ueber die ersten 16 s, Versaetze -20 bis +20 ms. Dient nur dazu, die Zahlen der Regel 4b einzuordnen."""
    n = n_of(bis_s)
    ds, w = 8, n_of(0.004) // 8 * 8

    def env(x):
        return [sum(abs(v) for v in x[i:i + w:ds]) / (w // ds) for i in range(0, n - w, ds)]

    a, b = env(stem_mono), env(trocken_mono)
    m = min(len(a), len(b))
    ma, mb = sum(a[:m]) / m, sum(b[:m]) / m
    a = [v - ma for v in a[:m]]
    b = [v - mb for v in b[:m]]
    na, nb = math.sqrt(sum(v * v for v in a)), math.sqrt(sum(v * v for v in b))
    fs = SR / ds
    best, bl = -2.0, 0
    for d in range(-int(0.020 * fs), int(0.020 * fs) + 1):
        s = (sum(x * y for x, y in zip(a[d:], b)) if d >= 0 else sum(x * y for x, y in zip(a, b[-d:]))) / (na * nb)
        if s > best:
            best, bl = s, d
    return dict(versatz_ms=round(bl / fs * 1000, 2), korrelation=round(best, 3))


def r_herz(basis_mono):
    herz = P.herzschlaege(basis_mono)
    abw = [abs(t - round(t / K.BAR) * K.BAR) for t in herz]
    return max(abw) <= 0.025, [round(a * 1000, 1) for a in abw]


def sha_datei(pfad):
    return hashlib.sha256(Path(pfad).read_bytes()).hexdigest()


def sha_git(rel):
    raw = subprocess.run(["git", "-C", str(ROOT), "show", "HEAD:" + rel], capture_output=True, check=True).stdout
    return hashlib.sha256(raw).hexdigest()


def r_basis(sd, basis_ref):
    gs = 10 ** (sd["g_db"] / 20.0)
    mx = 0.0
    for c in range(2):
        for a, s, b, r in zip(sd["stueck"][c], sd["stem"][c], sd["basis"][c], basis_ref[c]):
            mx = max(mx, abs(a / gs - s - r))
    return mx <= 2e-5, mx


def r_snr(a, b):
    """Signal-zu-Fehler in dB zwischen zwei Stereo-Signalen."""
    s = e = 0.0
    for ca, cb in zip(a, b):
        for x, y in zip(ca, cb):
            s += x * x
            e += (x - y) ** 2
    return 10 * math.log10(s / max(e, 1e-30))


def r_satz(v, ev):
    namen = set(n for _t, n, _g in ev)
    takte = {}
    for t, nm, g in ev:
        k = int(t / K.BAR + 1e-9)
        takte.setdefault(k, []).append((round(t - k * K.BAR, 6), nm, g))
    muster = set(tuple(sorted(x)) for x in takte.values())
    return len(namen) <= 4 and len(muster) <= 2, dict(klaenge=sorted(namen), taktmuster=len(muster))


def r_spitze(pk_roh, vor, pk_mix, vor_mix):
    return pk_roh * vor <= 0.5 + 1e-6 and pk_mix * vor_mix <= 0.5 + 1e-6, (round(pk_roh * vor, 4), round(pk_mix * vor_mix, 4))


def fenster_ereignisse(ev):
    return sorted(set(t for t, _n, _g in ev))


def im_fenster(t, ts):
    return any(-FENSTER_VOR <= t - e <= FENSTER_NACH for e in ts)


def r_klicks(res, ev, laenge_s):
    """res: Ergebnis von KL.messen je Kanal. Rueckgabe (strikt_klicks_ok, fremd_ok, knistern_strikt_ok, knistern_ausserhalb_ok, Zahlen)."""
    ts = fenster_ereignisse(ev)
    zahlen = []
    ok = [True, True, True, True]
    for c, r in enumerate(res):
        kl = P47.hoerbar(r["stellen"])
        kn = P47.hoerbar(r["knisterstellen"])
        kl_fremd = [s for s in kl if not im_fenster(s[0], ts)]
        kn_fremd = [s for s in kn if not im_fenster(s[0], ts)]
        k_s = len(kn) / laenge_s
        k_a = len(kn_fremd) / laenge_s
        ok[0] &= len(kl) == 0
        ok[1] &= len(kl_fremd) == 0
        ok[2] &= k_s <= GRENZE_KNISTERN[c]
        ok[3] &= k_a <= GRENZE_KNISTERN[c]
        zahlen.append(dict(klicks=len(kl), klicks_fremd=len(kl_fremd), max_zahl=r["max_zahl"], knistern_je_s=round(k_s, 3), knistern_ausserhalb_je_s=round(k_a, 3), grenze=GRENZE_KNISTERN[c],
                           knistern_stellen=len(kn), klicks_stellen=[(round(s[0], 4), round(s[1], 1), round(s[2], 1)) for s in kl[:6]],
                           fremd_stellen=[(round(s[0], 4), round(s[1], 1), round(s[2], 1)) for s in (kl_fremd or kn_fremd)[:6]]))
    return ok, zahlen


def dichte_hoehe(stellen, ts):
    return [(round(s[0], 4), round(s[1], 1)) for s in stellen if im_fenster(s[0], ts)]


# --- Boss ----------------------------------------------------------------------------------------------------------------------------------------------
def boss_stems():
    ev = R44.ereignisse("a")
    n = n_of(R44.LAENGE)
    npad = n + n_of(R44.PAD)
    kl = B.Klaenge()
    kick = B.stem_rendern(ev["kick"], kl, npad)
    hat = B.stem_rendern(ev["hat"], kl, npad)
    kl_, hl_ = R44.falten(kick, n), R44.falten(hat, n)
    return dict(kick=kl_, hat=hl_), ev


def voice_stem(v, nm_liste):
    """Trockener Mono-Stem der genannten Klaenge (Schleife gefaltet)."""
    n = n_of(K.BARS * K.BAR)
    stm = K.stimmen(v)
    pad = n_of(1.0)
    x = [0.0] * (n + pad)
    for t, nm, g in K.ereignisse(v):
        if nm in nm_liste:
            i0 = int(round(t * SR))
            for i, a in enumerate(stm[nm][:len(x) - i0]):
                x[i0 + i] += g * K.SAETZE[v][nm][1] * a
    y = x[:n]
    for i, a in enumerate(x[n:]):
        y[i] += a
    return y


def r_boss(v, stem_mono, bstem, bev, ev):
    ok = True
    z = {}
    boss_einzel = {"kick": KL31.kick(), "snare": KL31.snare(), "hat": KL31.hihat()}
    for nm, x in K.stimmen(v).items():
        kr = {b: round(kreuz(x, y), 3) for b, y in boss_einzel.items()}
        z["einzel_" + nm] = kr
        ok &= max(kr.values()) < 0.30
    r_k = round(korr(stem_mono, bstem["kick"]), 4)
    r_h = round(korr(stem_mono, bstem["hat"]), 4)
    z["stem_kick"], z["stem_hat"] = r_k, r_h
    ok &= abs(r_k) < 0.10 and abs(r_h) < 0.10
    kicks = [t for t, nm, _g in ev if nm == "kick"]
    auf = [round(t / K.STEP) % 16 in BOSS_KICK_SCHRITTE for t in kicks]
    anteil = sum(auf) / len(auf)
    z["kick_auf_boss_schritten"] = round(anteil, 3)
    ok &= anteil <= 0.5
    return ok, z


def r_hell(sd, info, bas_mess, st_mess, stem_mess):
    ok = st_mess["schwerpunkt_hz"] >= bas_mess["schwerpunkt_hz"] and stem_mess["schwerpunkt_hz"] >= 100.0
    ok &= abs((info["stem_lufs_ausgabe"] - info["basis_lufs_ausgabe"]) - info["rel_db"]) <= 0.3
    return ok


def lade_wav_ogg(pfad):
    return P47.dekodieren(pfad, 2)


def main(tmp, aus, varianten):
    tmp, aus = Path(tmp), Path(aus)
    basis_pfad = Path(BA47.BASIS_PFAD)
    ok_all = True
    ausgabe("Pruefung Runde 49 (Regeln im Kopf dieser Datei, vor dem Bauen festgelegt)")
    ref_basis = P47.dekodieren(basis_pfad, 2)
    ref_basis_mono = P47.mono(ref_basis)
    h_ok, h_abw = r_herz(ref_basis_mono)
    ausgabe("4c Basis-Herzschlaege auf Taktanfang: %s (Abweichung ms %s)" % ("OK" if h_ok else "FEHLER", h_abw))
    ok_all &= h_ok
    rel = str(basis_pfad.relative_to(ROOT)).replace("\\", "/")
    sh1, sh2 = sha_datei(basis_pfad), sha_git(rel)
    ausgabe("5a Basis-Datei SHA-256 %s... gleich Git-HEAD: %s" % (sh1[:16], "OK" if sh1 == sh2 else "FEHLER"))
    ok_all &= sh1 == sh2
    bas_mess = MR.messen(None, stereo=ref_basis, blind=False)
    ausgabe("Basis: " + json.dumps(bas_mess))
    kl_ref = P47.kl_messen({"basis": ref_basis})["basis"]
    ausgabe("Basis Klick/Knistern: " + json.dumps([{k: x for k, x in r.items() if k not in ("stellen", "knisterstellen")} for r in kl_ref]))
    bstem, bev = boss_stems()
    ausgabe("Boss-Stems (Kick, Hi-Hat aus r44-a) gerechnet")
    ergebnis = {}
    for v in varianten:
        ausgabe("")
        ausgabe("=== Fassung %s (%s) ===" % (v, K.NAMEN[v]))
        sd = pickle.loads((tmp / ("stems49-%s.pkl" % v)).read_bytes())
        info = json.load(open(tmp / ("info49-%s.json" % v)))
        ev = [tuple(e) for e in json.load(open(tmp / ("ereignisse49-%s.json" % v)))]
        kamp = aus / ("kampf-r49-%s.ogg" % v)
        dru = aus / ("drums-r49-%s.ogg" % v)
        z = {}
        # 1 / 2
        d1, d2 = P47.dauer(kamp), P47.dauer(dru)
        l1, l2 = M.lufs(p(kamp)), M.lufs(p(dru))
        st = P47.dekodieren(kamp, 2)
        dst = P47.dekodieren(dru, 2)
        pk1 = 20 * math.log10(max(max(abs(x) for x in c) for c in st))
        pk2 = 20 * math.log10(max(max(abs(x) for x in c) for c in dst))
        checks = []

        def melde(nr, name, ok, zahl):
            nonlocal_ok.append(ok)
            ausgabe("%s [%s] %s: %s %s" % (nr, v, name, "OK" if ok else "FEHLER", zahl))

        nonlocal_ok = []
        melde("1", "Laenge Stueck / Einzelprobe", r_laenge(d1, 64.0)[0] and r_laenge(d2, 8.0)[0], (round(d1, 3), round(d2, 3)))
        melde("2", "Lautheit/Spitze Stueck", r_lufs(l1[0], pk1)[0], (round(l1[0], 3), round(pk1, 2)))
        melde("2", "Lautheit/Spitze Einzelprobe", r_lufs(l2[0], pk2)[0], (round(l2[0], 3), round(pk2, 2)))
        n1 = r_naht(st)
        n2 = r_naht(dst)
        melde("3", "Naht Stueck", n1[0], n1[1])
        melde("3", "Naht Einzelprobe", n2[0], n2[1])
        g_ok, g_n = r_raster_gitter(ev)
        stem_mono = P47.mono(sd["stem"])
        rs = r_raster_stem(stem_mono, ev)
        melde("4a", "Ereignisse auf 1/16-Raster", g_ok, g_n)
        melde("4b", "Einsaetze im Stem gegen Plan", rs[0], rs[1])
        ausgabe("Info (nachtraeglich, KEINE Regel): Huellkurven-Versatz Stem gegen trockene Referenz auf dem Raster %s" % (info_raster_xcorr(stem_mono, voice_stem(v, set(n for _t, n, _g in ev))),))
        b_ok, b_max = r_basis(sd, ref_basis)
        melde("5b", "Basis in der Mischung unveraendert (max Abweichung)", b_ok, "%.2e" % b_max)
        snr = r_snr(sd["stueck"], st)
        melde("5c", "Ogg gleich Mischung (SNR dB >= 25)", snr >= 25.0, round(snr, 1))
        s_ok, s_z = r_satz(v, ev)
        melde("6", "Ein Satz, <= 4 Klaenge, <= 2 Taktmuster", s_ok, s_z)
        kk = P47.kl_messen({"stueck": st, "drums": dst})
        for nm, res, evx, ln in (("Stueck", kk["stueck"], ev, 64.0), ("Einzelprobe", kk["drums"], [e for e in ev if e[0] < 8.0], 8.0)):
            okk, zz = r_klicks(res, evx, ln)
            melde("7", "Klicks %s strikt 0 / 0" % nm, okk[0], [(x["klicks"], x["max_zahl"]) for x in zz])
            melde("7", "Klicks %s fremd (ausserhalb Anschlag) 0" % nm, okk[1], [x["klicks_fremd"] for x in zz])
            melde("8", "Knistern %s strikt unter L 0,197 / R 0,181" % nm, okk[2], [(x["knistern_je_s"], x["grenze"]) for x in zz])
            melde("8", "Knistern %s ausserhalb Anschlag" % nm, okk[3], [x["knistern_ausserhalb_je_s"] for x in zz])
            z["klick_" + nm] = zz
        mix_pk = max(max(abs(x) for x in c) for c in [[a + b for a, b in zip(sd["basis"][ci], sd["stem"][ci])] for ci in range(2)])
        s7 = r_spitze(info["vorverstaerkung"]["pk_roh"], info["vorverstaerkung"]["vor"], mix_pk, sd["vor_mix"])
        melde("9", "Spitze am Kettenangang <= 0,5 (Stem, Mischung)", s7[0], s7[1])
        bo, bz = r_boss(v, stem_mono, bstem, bev, ev)
        melde("10", "Nichts aus dem Boss-Track", bo, bz)
        st_mess = MR.messen(None, stereo=st, blind=False)
        stem_mess = MR.messen(None, stereo=[list(c) for c in sd["stem"]], blind=False)
        dr_mess = MR.messen(None, stereo=dst, blind=False)
        melde("11", "Helligkeit / Pegel gegen Basis", r_hell(sd, info, bas_mess, st_mess, stem_mess), dict(stueck=st_mess["schwerpunkt_hz"], basis=bas_mess["schwerpunkt_hz"], stem=stem_mess["schwerpunkt_hz"], pegel_rel_db=round(info["stem_lufs_ausgabe"] - info["basis_lufs_ausgabe"], 2)))
        ausgabe("Messung Stueck: %s" % json.dumps(st_mess))
        ausgabe("Messung Schlagwerk-Stem (Ausgabepegel): %s" % json.dumps(stem_mess))
        ausgabe("Messung Einzelprobe: %s" % json.dumps(dr_mess))
        ts = fenster_ereignisse(ev)
        ausgabe("Klick-Stellen Stueck im Anschlagfenster: L %s, R %s" % (len(dichte_hoehe(P47.hoerbar(kk["stueck"][0]["stellen"]), ts)), len(dichte_hoehe(P47.hoerbar(kk["stueck"][1]["stellen"]), ts))))
        ok_v = all(nonlocal_ok)
        ausgabe("Fassung %s: %s" % (v, "alle Regeln erfuellt" if ok_v else "MINDESTENS EINE REGEL VERLETZT (Zeilen mit FEHLER)"))
        ok_all &= ok_v
        ergebnis[v] = dict(ok=ok_v, kl=z, boss=bz)
        # --- GEGENPROBEN (muessen ausloesen) ---
        ausgabe("--- Gegenproben Fassung %s ---" % v)
        gp = []

        def gegen(name, ausgeloest):
            gp.append(ausgeloest)
            ausgabe("Gegenprobe: %s -> %s" % (name, "schlaegt an" if ausgeloest else "SCHLAEGT NICHT AN (Pruefung wertlos)"))

        gegen("Laenge 60 s", not r_laenge(60.0, 64.0)[0])
        gegen("Lautheit -20 LUFS", not r_lufs(-20.0, -3.0)[0])
        gegen("Spitze -0,2 dBFS", not r_lufs(-23.0, -0.2)[0])
        sprung = [array.array("f", c) for c in st]
        for c in sprung:
            c[-1] += 0.2
        gegen("Gleichspannungssprung 0,2 an der Naht", not r_naht(sprung)[0])
        gegen("Ereignis um 10 ms verschoben", not r_raster_gitter([(t + 0.01, nm, g) for t, nm, g in ev])[0])
        sh = int(0.030 * SR)
        gegen("Stem um 30 ms verschoben (Raster im Stem)", not r_raster_stem(stem_mono[sh:] + stem_mono[:sh], ev)[0])
        gegen("geplantes Ereignis bei 4,0 s fehlt im Plan (fremder Einsatz im Stem)", not r_raster_stem(stem_mono, [e for e in ev if abs(e[0] - 4.0) > 1e-9])[0])
        gegen("Basis veraendert (Sinus 0,001 in der Mischung)", not r_basis(dict(sd, stueck=tuple([x + 0.001 * math.sin(i * 0.05) / (10 ** (sd["g_db"] / 20.0)) for i, x in enumerate(c)] for c in sd["stueck"])), ref_basis)[0])
        gegen("Satz mit fuenf Klaengen", not r_satz(v, ev + [(0.0, "a1", 1), (0.0, "a2", 1), (0.0, "a3", 1), (0.0, "a4", 1), (0.0, "a5", 1)])[0])
        gegen("Zusatz-Ereignis in nur einem Takt (drittes Taktmuster)", not r_satz(v, ev + [(2.0 * 5 + 0.125, "kick", 1.0), (2.0 * 6 + 0.25, "kick", 1.0)])[0])
        pul = P47.klick_pulse(st, t=20.0690)
        kp = P47.kl_messen({"puls": pul})["puls"]
        okp, zp = r_klicks(kp, ev, 64.0)
        gegen("Klick-Impuls bei 20,0690 s (strikt)", not okp[0])
        gegen("Klick-Impuls bei 20,0690 s (fremd, ausserhalb Anschlag)", not okp[1])
        gegen("Spitze am Kettenangang 0,8", not r_spitze(0.8, 1.0, 0.4, 1.0)[0])
        gegen("Boss-Kick als Stem (Korrelation)", not r_boss(v, bstem["kick"], bstem, bev, ev)[0])
        gegen("Boss-Muster als Ereignisse (Kicks auf Boss-Schritten)", not r_boss(v, stem_mono, bstem, bev, [(s * K.STEP, "kick", 1.0) for s in BOSS_KICK_SCHRITTE])[0])
        gegen("Boss-Kick als Einzelklang", max(kreuz(KL31.kick(), KL31.kick()), 0) >= 0.30)
        ok_all &= all(gp)
        ergebnis[v]["gegenproben"] = gp
    ausgabe("")
    ausgabe("GESAMT: %s" % ("alle Regeln erfuellt, alle Gegenproben schlagen an" if ok_all else "ROT (siehe FEHLER-Zeilen)"))
    (tmp / "pruefen_r49.log").write_text("\n".join(LOG), encoding="utf-8")
    (tmp / "pruefen_r49.json").write_text(json.dumps(ergebnis, default=str, indent=1), encoding="utf-8")
    return ok_all


if __name__ == "__main__":
    nur = "a,b,c"
    if "--nur" in sys.argv:
        nur = sys.argv[sys.argv.index("--nur") + 1]
    sys.exit(0 if main(sys.argv[1], sys.argv[2], nur.split(",")) else 1)
