"""Runde 42: Nachweis fuer boss-r42-a / boss-r42-b (Phase 1 -> Chor-Riser -> Drop -> Phase 2). Quelle: stems42-<v>.pkl, info42-<v>.json, ref42.pkl (bauen_r42.py).
Pruefungen je Fassung:
  1 Drop auf der Taktgrenze: erstes Sample der Pumpe bei 32,0 s = Takt 17 (Vielfaches von 2,0 s), Abweichung hoechstens 5 ms
  2 Pumpe: vor dem Drop exakt stumm, nach dem Drop vorhanden (Pegel gegen die Pumpe in r40-a identisch)
  3 Chor: vor dem Riser-Beginn (16 s) stumm; Anschwellen 16 bis 32 s monoton (1-s-Takt-RMS faellt nie um mehr als 0,3 dB, Anstieg gesamt mindestens 40 dB);
    Hoehepunkt (lautester 0,5-s-Block) liegt im Fenster 28 bis 32 s; nach dem Drop nur abfallend (0,5-s-Bloecke steigen nie um mehr als 0,3 dB), ab 41 s stumm
  4 Chor-Hoehepunkt-Pegel: LUFS (roh, vor Gesamtnormierung) im Fenster 28 bis 32 s = -24,9 +- 0,3; gegenueber Runde 41 (-21,90 LUFS roh im letzten Drittel) 3 dB leiser +- 0,5
  5 Luecke: Kick im Takt 30 bis 32 s stumm, Hi-Hat ab 30,5 s unter -80 dBFS (nur Hallfahne des Schlags bei 29,5 s, bis 30,0 s ausklingend) (Stems); in b Kick vor dem Drop komplett stumm, Hi-Hat vorhanden; in a Kick vor 30 s vorhanden
  6 Phase 2 gleich r40-a: ab 32,5 s Kick-, Hi-Hat-, Arp-Stem sample-gleich, Pumpe ab 32,01 s sample-gleich, Mischung ohne Chor ab 36 s innerhalb -80 dB der Spitze
    (die ersten Sekunden unterscheiden sich nur um die Hallfahnen der entfernten Schlaege); r40-a ausserdem neu gerendert, normiert, kodiert und mit boss-r40-a.ogg verglichen (Effektivwert der Differenz hoechstens -60 dB)
Gegenproben (jede muss anschlagen): Pumpe laeuft schon in Phase 1; Chor laeuft nach dem Drop weiter; Kick laeuft in b in Phase 1 (Kick-Stem von a); Chor beginnt zu frueh;
Chor mit Pegeleinbruch; Hoehepunkt vor dem Drop (Chor 20-23 s lauter); Chor 4 dB zu laut; Drop um 0,13 s verschoben; Arp 3 dB lauter in Phase 2.
Aufruf: python pruefen_r42.py <tmp-ordner>
"""
import array
import json
import math
import pickle
import subprocess
import sys
from pathlib import Path

H = Path(__file__).resolve().parent
sys.path.insert(0, str(H))
sys.path.insert(0, str(H.parent / "runde39"))
sys.path.insert(0, str(H.parent / "runde32"))
sys.path.insert(0, str(H.parents[4] / "tools" / "audio"))
import messen_r32 as M  # noqa: E402
from synth import SR, lin, n_of, write_wav  # noqa: E402

tmp = Path(sys.argv[1])
p = lambda x: str(x).replace("\\", "/")
DROP, T_RISER, BAR = 32.0, 16.0, 2.0
R41_LUFS = -21.90
FENSTER = (28.0, 32.0)
ZIEL = -24.9


def lufs_fenster(stem, von, bis, name):
    i0, i1 = n_of(von), n_of(bis)
    w = tmp / (name + ".wav")
    write_wav(w, [list(c[i0:i1]) for c in stem])
    i, _pk = M.lufs(p(w))
    w.unlink()
    return i


def rms_db(stem, von, bis):
    i0, i1 = n_of(von), n_of(bis)
    s = 0.0
    for c in stem:
        s += sum(x * x for x in c[i0:i1])
    s /= max(1, (i1 - i0) * len(stem))
    return 10.0 * math.log10(max(s, 1e-30))


def spitze(stem, von, bis):
    i0, i1 = n_of(von), n_of(bis)
    return max(max(abs(x) for x in c[i0:i1]) if i1 > i0 else 0.0 for c in stem)


def erstes(stem, schwelle):
    """Zeit (s) des ersten Samples mit |x| > schwelle, sonst None."""
    best = None
    for c in stem:
        for i, x in enumerate(c):
            if abs(x) > schwelle:
                best = i if best is None else min(best, i)
                break
    return None if best is None else best / SR


def blocks(stem, von, bis, dauer):
    return [rms_db(stem, von + j * dauer, von + (j + 1) * dauer) for j in range(int(round((bis - von) / dauer)))]


def pr_drop(pumpe):
    t = erstes(pumpe, 1e-9)
    return t is not None and abs(t - DROP) <= 0.005 and (DROP / BAR) == int(DROP / BAR), t


def pr_pumpe(pumpe, pumpe_ref):
    vor = spitze(pumpe, 0.0, DROP - 0.001)
    nach = rms_db(pumpe, DROP, DROP + 4.0)
    nach_ref = rms_db(pumpe_ref, DROP, DROP + 4.0)
    return vor == 0.0 and nach > -60.0 and abs(nach - nach_ref) < 0.05, vor, nach, nach_ref


def pr_chor(chor):
    vor = spitze(chor, 0.0, T_RISER)
    ein = erstes(chor, 1e-5)
    b = blocks(chor, T_RISER, DROP, 1.0)
    faelle = [round(b[i] - b[i - 1], 2) for i in range(1, len(b))]
    anstieg = b[-1] - b[0]
    mono = all(d >= -0.3 for d in faelle) and anstieg >= 40.0
    gesamt = blocks(chor, 0.0, 44.0, 0.5)
    ihoch = max(range(len(gesamt)), key=lambda i: gesamt[i])
    hoch_t = ihoch * 0.5
    im_fenster = FENSTER[0] <= hoch_t < FENSTER[1]
    nach = blocks(chor, DROP, 41.0, 0.5)
    steigt = max([nach[i] - nach[i - 1] for i in range(1, len(nach))] + [nach[0] - gesamt[int(DROP / 0.5) - 1]])
    ende = spitze(chor, 41.0, 68.0)
    return dict(stumm=vor < 1e-6, vor=vor, ein=ein, mono=mono, faelle=faelle, anstieg=anstieg, hoch_t=hoch_t, im_fenster=im_fenster,
                nur_fallend=steigt <= 0.3, steigt=steigt, ende_stumm=ende < 1e-6, ende=ende, blocks=b, nach=nach)


def pr_pegel(chor, name):
    l = lufs_fenster(chor, FENSTER[0], FENSTER[1], "c42p-" + name)
    return abs(l - ZIEL) <= 0.3 and 2.5 <= l - R41_LUFS + 3.0 + 0.0 <= 3.5 or (abs(l - ZIEL) <= 0.3 and abs((R41_LUFS - l) - 3.0) <= 0.5), l


def pr_luecke(v, kick, hat):
    k_luecke = spitze(kick, DROP - 2.0, DROP) == 0.0
    h_luecke = spitze(hat, DROP - 1.5, DROP) < 1e-4
    if v == "b":
        k_vor = spitze(kick, 0.0, DROP) == 0.0
        k_erst = erstes(kick, 1e-9)
        k_ok = k_vor and k_erst is not None and abs(k_erst - DROP) < 0.01
    else:
        k_ok = spitze(kick, 4.0, DROP - 2.0) > 1e-3
        k_erst = erstes(kick, 1e-9)
    h_ok = spitze(hat, 4.0, DROP - 2.0) > 1e-3
    return k_luecke and h_luecke and k_ok and h_ok, k_luecke, h_luecke, k_ok, h_ok, k_erst


def maxabs(a, b, von, bis):
    i0, i1 = n_of(von), n_of(bis)
    return max(max(abs(x - y) for x, y in zip(ca[i0:i1], cb[i0:i1])) for ca, cb in zip(a, b))


def pr_gleich(sd, ref):
    d_kick = maxabs(sd["kick"], ref["kick"], DROP + 0.5, 64.5)
    d_hat = maxabs(sd["hat"], ref["hat"], DROP + 0.5, 64.5)
    d_arp = maxabs(sd["arp"], ref["arp"], 0.0, 68.0)
    d_pumpe = maxabs(sd["pumpe"], ref["heavy"], DROP + 0.01, 64.5)
    d_kick0 = maxabs(sd["kick"], ref["kick"], DROP, DROP + 0.5)
    d_hat0 = maxabs(sd["hat"], ref["hat"], DROP, DROP + 0.5)
    sp = max(max(abs(x) for x in c) for c in ref["mix"])
    d_mix = maxabs(sd["mix_ohne_chor"], ref["mix"], DROP + 4.0, 64.5)
    d_mix_db = 20.0 * math.log10(max(d_mix / sp, 1e-30))
    ok = d_kick == 0.0 and d_hat == 0.0 and d_arp == 0.0 and d_pumpe == 0.0 and d_mix_db <= -80.0
    return ok, d_kick, d_hat, d_arp, d_pumpe, d_mix, d_mix_db, d_kick0, d_hat0


def lade(v):
    sd = pickle.loads((tmp / ("stems42-%s.pkl" % v)).read_bytes())
    sd = {k: (tuple(x) if isinstance(x, (tuple, list)) else x) for k, x in sd.items()}
    return sd, json.load(open(tmp / ("info42-%s.json" % v)))


def decode(pfad):
    r = subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", p(pfad), "-f", "s16le", "-"], capture_output=True)
    a = array.array("h")
    a.frombytes(r.stdout[: len(r.stdout) // 2 * 2])
    return a


def pr_ref_ogg(ref):
    """boss-r40-a neu gerendert (vor Normierung) -> -23 LUFS -> ogg; Dekodierung gleich der des gespeicherten boss-r40-a.ogg?"""
    import bauen_r39 as R39
    B = R39.B
    (L, R), i, pk, g = B.normieren([list(ref["mix"][0]), list(ref["mix"][1])], -23.0, tmp, "ref42-nrm", spitze_max=-1.0)
    ziel = tmp / "ref42-r40a.ogg"
    B.ogg_schreiben([L, R], ziel, tmp, sha=False)
    a, b = decode(ziel), decode(H.parent / "runde40" / "boss-r40-a.ogg")
    n = min(len(a), len(b))
    d2 = sum((x - y) ** 2 for x, y in zip(a[:n], b[:n])) / max(n, 1)
    s2 = sum(y * y for y in b[:n]) / max(n, 1)
    diff = 10.0 * math.log10(max(d2 / s2, 1e-30))
    return len(a) == len(b) and diff <= -60.0, len(a), len(b), diff


ref = pickle.loads((tmp / "ref42.pkl").read_bytes())
ref = {k: tuple(x) for k, x in ref.items()}
ok_all = True
ok_ref, la, lb, dd = pr_ref_ogg(ref)
print("r40-a neu gerendert (Referenz): dekodierte PCM-Daten gegen boss-r40-a.ogg: Laenge %d / %d Samples, Abweichung (Effektivwert) %.1f dB gegen Signal (Ogg-Kodierung ist nicht bitgleich; Grenze -60 dB) -> %s" % (la, lb, dd, "GLEICH" if ok_ref else "UNGLEICH"))
ok_all &= ok_ref
NAMEN = ("kick", "hat", "arp", "pumpe", "chor")
ABSCHN = [(0.0, 16.0, "Phase 1 vor Riser 0-16 s"), (16.0, 32.0, "Riser 16-32 s"), (32.0, 41.0, "Phase 2 Anfang 32-41 s"), (41.0, 64.5, "Phase 2 41-64,5 s")]
ergebnis = {}
for v in ("a", "b"):
    sd, info = lade(v)
    chor, pumpe, kick, hat = sd["chor"], sd["pumpe"], sd["kick"], sd["hat"]
    print("=== boss-r42-%s ===" % v)
    r1 = pr_drop(pumpe)
    r2 = pr_pumpe(pumpe, ref["heavy"])
    r3 = pr_chor(chor)
    r4 = pr_pegel(chor, v)
    r5 = pr_luecke(v, kick, hat)
    r6 = pr_gleich(sd, ref)
    print("1 Drop auf der Taktgrenze: %s; erstes Pumpe-Sample bei %.4f s (Takt %.1f, ein Takt = 2,0 s)" % ("OK" if r1[0] else "FEHLER", r1[1], DROP / BAR + 1))
    print("2 Pumpe: %s; Spitze vor dem Drop %.1e (muss 0 sein); Pegel 32-36 s %.2f dB (r40-a %.2f dB)" % ("OK" if r2[0] else "FEHLER", r2[1], r2[2], r2[3]))
    c = r3
    print("3 Chor: %s; Spitze vor 16 s %.1e (erstes Sample ueber -100 dBFS bei %.2f s); Anschwellen monoton %s (Anstieg %.1f dB, kleinste Aenderung je Sekunde %.2f dB); Hoehepunkt bei %.1f s (im Fenster 28-32 s: %s); nach dem Drop nur abfallend %s (groesster Anstieg %+.2f dB); ab 41 s stumm %s (Spitze %.1e)" % (
        "OK" if (c["stumm"] and c["mono"] and c["im_fenster"] and c["nur_fallend"] and c["ende_stumm"]) else "FEHLER", c["vor"], c["ein"], "ja" if c["mono"] else "NEIN", c["anstieg"], min(c["faelle"]),
        c["hoch_t"], "ja" if c["im_fenster"] else "NEIN", "ja" if c["nur_fallend"] else "NEIN", c["steigt"], "ja" if c["ende_stumm"] else "NEIN", c["ende"]))
    print("  Takt-RMS je Sekunde 16-32 s (dB): %s" % [round(x, 1) for x in c["blocks"]])
    print("  Hallfahne je 0,5 s ab dem Drop (dB): %s" % [round(x, 1) for x in c["nach"]])
    print("4 Chor-Hoehepunkt-Pegel: %s; %.2f LUFS roh im Fenster 28-32 s (Soll -24,9 +- 0,3); Runde 41 %.2f LUFS -> %+.2f dB" % ("OK" if r4[0] else "FEHLER", r4[1], R41_LUFS, r4[1] - R41_LUFS))
    print("5 Luecke und Kick: %s; Kick im Takt 30-32 s stumm %s, Hi-Hat stumm %s; Kick-Bedingung (%s) %s; Hi-Hat vor der Luecke vorhanden %s; erster Kick-Schlag bei %.3f s" % (
        "OK" if r5[0] else "FEHLER", r5[1], r5[2], "b: vor Drop stumm und Einsatz am Drop" if v == "b" else "a: Kick vor der Luecke vorhanden", r5[3], r5[4], r5[5]))
    print("6 Phase 2 gleich r40-a: %s; Abweichung ab 32,5 s Kick %.1e, Hi-Hat %.1e; Arp (ganze Laenge) %.1e; Pumpe ab 32,01 s %.1e; Mischung ohne Chor ab 36 s %.1e (%.1f dB gegen Spitze); 32,0-32,5 s: Kick %.1e, Hi-Hat %.1e (Hallfahne/Abklang der entfernten Schlaege)" % (
        "OK" if r6[0] else "FEHLER", r6[1], r6[2], r6[3], r6[4], r6[5], r6[6], r6[7], r6[8]))
    allok = r1[0] and r2[0] and (c["stumm"] and c["mono"] and c["im_fenster"] and c["nur_fallend"] and c["ende_stumm"]) and r4[0] and r5[0] and r6[0]
    ok_all &= allok
    # Gegenproben
    n = len(chor[0])
    kopie = lambda st: tuple(array.array("f", x) for x in st)
    gp = []
    # 1 Pumpe laeuft schon in Phase 1
    gp.append(("Pumpe laeuft schon in Phase 1 (Pumpe von r40-a)", "2 Pumpe", not pr_pumpe(ref["heavy"], ref["heavy"])[0], "Spitze vor Drop %.2f" % pr_pumpe(ref["heavy"], ref["heavy"])[1]))
    # 2 Chor laeuft nach dem Drop weiter (Block 24-32 s wird nach 32-40 s kopiert)
    c2 = kopie(chor)
    a0, a1 = n_of(24.0), n_of(32.0)
    for ch in c2:
        ch[a1:a1 + (a1 - a0)] = array.array("f", ch[a0:a1])
    g2 = pr_chor(c2)
    gp.append(("Chor laeuft nach dem Drop weiter (24-32 s nach 32-40 s kopiert)", "3 Chor", not g2["nur_fallend"] or not g2["ende_stumm"], "groesster Anstieg nach dem Drop %+.2f dB, Spitze ab 41 s %.1e" % (g2["steigt"], g2["ende"])))
    # 3 Kick laeuft in b in Phase 1
    kb = pr_luecke("b", pickle.loads((tmp / "stems42-a.pkl").read_bytes())["kick"], hat)
    gp.append(("Kick laeuft in b in Phase 1 (Kick-Stem von a)", "5 Kick b", not kb[0], "Kick vor dem Drop stumm: %s (Pruefung b)" % kb[3]))
    # 4 Chor beginnt zu frueh
    c4 = kopie(chor)
    for ch in c4:
        sh = n_of(6.0)
        ch[:n - sh] = array.array("f", [a + b for a, b in zip(ch[:n - sh], ch[sh:])])
    g4 = pr_chor(c4)
    gp.append(("Chor beginnt 6 s zu frueh (verschobene Kopie addiert)", "3 Chor stumm", not g4["stumm"], "Spitze vor 16 s %.2e" % g4["vor"]))
    # 5 Pegeleinbruch
    c5 = kopie(chor)
    for ch in c5:
        for i in range(n_of(24.0), n_of(26.0)):
            ch[i] *= 0.2
    g5 = pr_chor(c5)
    gp.append(("Chor mit Pegeleinbruch 24-26 s", "3 Chor monoton", not g5["mono"], "kleinste Aenderung je Sekunde %.2f dB" % min(g5["faelle"])))
    # 6 Hoehepunkt vor dem Drop
    c6 = kopie(chor)
    for ch in c6:
        for i in range(n_of(20.0), n_of(23.0)):
            ch[i] *= 6.0
    g6 = pr_chor(c6)
    gp.append(("Chor 20-23 s sechsfach lauter (Hoehepunkt zu frueh)", "3 Chor Hoehepunkt", not g6["im_fenster"] or not g6["mono"], "Hoehepunkt bei %.1f s, Monotonie %s" % (g6["hoch_t"], g6["mono"])))
    # 7 Chor 4 dB zu laut
    c7 = tuple(array.array("f", [x * lin(4.0) for x in ch]) for ch in chor)
    g7 = pr_pegel(c7, v + "g7")
    gp.append(("Chor 4 dB zu laut", "4 Pegel", not g7[0], "%.2f LUFS" % g7[1]))
    # 8 Drop verschoben
    sh = n_of(0.13)
    p8 = tuple(array.array("f", [0.0] * sh) + ch[:-sh] for ch in pumpe)
    g8 = pr_drop(p8)
    gp.append(("Drop um 0,13 s verschoben (Pumpe)", "1 Drop", not g8[0], "erstes Sample bei %.3f s" % g8[1]))
    # 9 Arp 3 dB lauter
    s9 = dict(sd)
    s9["arp"] = tuple(array.array("f", [x * lin(3.0) for x in ch]) for ch in sd["arp"])
    g9 = pr_gleich(s9, ref)
    gp.append(("Arp 3 dB lauter in Phase 2", "6 Phase 2", not g9[0], "Abweichung Arp %.1e" % g9[3]))
    print("Gegenproben %s (jede Pruefung muss anschlagen):" % v)
    for text, pruef, schlaegt, extra in gp:
        print("  %s: Pruefung %s -> %s (%s)" % (text, pruef, "schlaegt an" if schlaegt else "SCHLAEGT NICHT AN", extra))
        ok_all &= schlaegt
    # Abschnitts-LUFS (nach Normierung)
    g = sd["g_db"]
    print("Stem-LUFS je Abschnitt (nach Normierung auf -23 LUFS; Abschnitte: %s):" % " | ".join(a[2] for a in ABSCHN))
    zeilen = {}
    for nm in NAMEN + ("gesamt",):
        st = sd[nm]
        if nm != "gesamt":
            st = tuple(array.array("f", [x * lin(g) for x in c_]) for c_ in st)
        z = []
        for a0_, a1_, _ in ABSCHN:
            z.append("%.1f" % lufs_fenster(st, a0_, a1_, "x%s%s%d" % (nm, v, int(a0_))) if rms_db(st, a0_, a1_) > -85 else "stumm")
        zeilen[nm] = z
        print("  %-7s %s" % (nm, " | ".join(z)))
    # Luecke in der Mischung
    ges = sd["gesamt"]
    print("Gesamtmischung Takt-RMS (dB): 26-28 s %.1f, 28-30 s %.1f, Luecke 30-32 s %.1f, 32-34 s %.1f, 34-36 s %.1f" % tuple(rms_db(ges, a_, a_ + 2.0) for a_ in (26.0, 28.0, 30.0, 32.0, 34.0)))
    f = H / ("boss-r42-%s.ogg" % v)
    i, pk = M.lufs(p(f))
    dur = float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p(f)], capture_output=True, text=True).stdout)
    print("Datei boss-r42-%s.ogg: %.1f s, %.1f LUFS, Spitze %.1f dBFS" % (v, dur, i, pk))
    ergebnis[v] = zeilen
fk = H / "klang-chor-riser.ogg"
i, pk = M.lufs(p(fk))
dur = float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", p(fk)], capture_output=True, text=True).stdout)
print("Datei klang-chor-riser.ogg: %.1f s, %.1f LUFS, Spitze %.1f dBFS" % (dur, i, pk))
print("GESAMT: %s" % ("alles bestanden" if ok_all else "FEHLER"))
sys.exit(0 if ok_all else 1)
