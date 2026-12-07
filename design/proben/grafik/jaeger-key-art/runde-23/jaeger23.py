"""Jaeger Runde 23 (Issue #938): Feinschliff vor der Key-Art. Stiefel A ist gewaehlt (Urteil des Menschen 2026-12-07).

Nachtrag des Menschen: "Der uebergang Arm- Schulter - Oberkoerper koennte noch feinschliff vertragen."

Laedt jaeger22.py ohne dessen Hauptaufruf und aendert:
1. Schulter (tools/models/schulter_bausteine.py): der Rumpf verliert die eckige Schulterkiste; jeder Aermel beginnt an
   einem Armloch auf dem Rumpf (Naht als echte Kante) und rundet sich ueber eine Armkugel mit Deltamuskel in den Oberarm.
   Rechts (Pistolenarm erhoben) Stoff straff ueber der Schulter und Rippen in der Achsel, links ruhig haengend. Bemalung:
   Verdeckung in der Achsel, Lichtkante oben auf der Schulter, dunkle Naht mit heller Kante, Zugfalten von der Achsel zu
   Brust und Ruecken (rechts drei vorn, zwei hinten; links je eine kurze). Der haengende linke Arm traegt die Kugel
   flacher (wolbung 0.08), damit die Pelerine dort frei aufliegt.
2. Stiefel dunkler: ganzer Schaft eine Stein-Stufe tiefer, hoechstens Stufe 2 (Lichtkanten eingeschlossen); Hose eine
   gute halbe Stufe heller.
3. Stulpe ohne Orange: eine Holz-Stufe tiefer, Flaeche Stufe 1 (gedecktes Dunkelbraun), nur die Lichtkante Stufe 2.
4. Keine Delle mehr in der linken Stulpe: der Mantel wird dort innen nach aussen abgelegt (Verschiebung je Winkel und Hoehe
   um die Stiefelachse, gemessen an Punkten auf allen Dreiecken statt nur an Ecken, geglaettet, wiederholt bis die
   Flaeche Luft hat), die Stulpe bleibt rund.
Alles andere wie Runde 22.

Aufruf:  blender --background --python jaeger23.py
Umgebung: JAEGER_HUT=an|aus, JAEGER_SCHULTER=22 (Schulter wie Runde 22, zur Gegenprobe), JAEGER_AUS / JAEGER_ATLAS /
JAEGER_UV wie Runde 22 (Vorgabe in diesem Ordner).
"""
import math
import os
import sys
import types

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", "..", ".."))
sys.path.insert(0, os.path.join(ROOT, "tools", "models"))
import schulter_bausteine as SCH  # noqa: E402

ALT_SCHULTER = os.environ.get("JAEGER_SCHULTER") == "22"
SUFFIX = "_gurt_unter" + ("_ohne_hut" if os.environ.get("JAEGER_HUT", "an") == "aus" else "_mit_hut")
os.environ.setdefault("JAEGER_AUS", os.path.join(HERE, "jaeger_final%s.glb" % SUFFIX))
os.environ.setdefault("JAEGER_ATLAS", os.path.join(HERE, "texturatlas%s" % SUFFIX))
os.environ.setdefault("JAEGER_UV", os.path.join(HERE, "uv_layout%s.png" % SUFFIX))


def load_r22():
    path = os.path.abspath(os.path.join(HERE, "..", "runde-22", "jaeger22.py"))
    src = open(path, encoding="utf-8").read()
    src = src[:src.rfind("\nJ20.HAENDE20_ALT")]
    mod = types.ModuleType("jaeger22")
    mod.__file__ = path
    exec(compile(src, path, "exec"), mod.__dict__)
    return mod


J22 = load_r22()
J21, J20 = J22.J21, J22.J20
J9, J11, J12, J14, J16, J18, TB, SB = J22.J9, J22.J11, J22.J12, J22.J14, J22.J16, J22.J18, J22.TB, J22.SB
R = J16.R
gross = J16.gross
G22 = J22.G22
G23 = {}

# ---------------------------------------------------------------------------------------------------------------------------
# 1) Schulter
# ---------------------------------------------------------------------------------------------------------------------------
SCHULTER_ENDE = (0.160, 1.460, -0.010)      # Ende der Schulterlinie (vorher 0.186 / 1.466 mit Kiste bis 0.206)
SCHULTER_R = 0.040
ARMLOCH_X = 0.158
SPANNUNG = {"arm_r": 1.0, "arm_l": 0.0}
WOELBUNG = {"arm_r": 0.12, "arm_l": 0.08}                 # der haengende Arm traegt die Kugel flacher (Pelerine liegt dort auf)


def torso_sdf23(P):
    """Wie Runde 11, aber ohne die eckige Schulterkiste; die Schulterlinie endet am Armloch, die Rundung macht der Aermel."""
    e, sm, rc = J11.ellipsoid, J11.smin, J11.round_cone
    d = e(P, (0, 1.300, -0.008), (0.146, 0.180, 0.110))
    d = sm(d, e(P, (0, 1.362, 0.026), (0.152, 0.084, 0.092)), 0.04)
    d = sm(d, e(P, (0, 1.350, -0.050), (0.150, 0.112, 0.070)), 0.04)
    for s in (-1, 1):
        d = sm(d, e(P, (s * 0.078, 1.372, -0.070), (0.064, 0.074, 0.048)), 0.05)
        d = sm(d, rc(P, (s * 0.040, 1.490, -0.016), (s * SCHULTER_ENDE[0], SCHULTER_ENDE[1], SCHULTER_ENDE[2]), 0.044,
                     SCHULTER_R), 0.045)
        d = sm(d, e(P, (s * 0.066, 1.350, 0.050), (0.070, 0.070, 0.060)), 0.04)
    d = sm(d, e(P, (0, 1.125, -0.002), (0.128, 0.110, 0.092)), 0.05)
    d = sm(d, rc(P, (-0.004, 1.46, -0.006), (-0.004, 1.565, 0.000), 0.050, 0.044), 0.03)
    d = sm(d, e(P, (0, 0.990, 0.0), (0.158, 0.100, 0.110)), 0.05)
    yoke = 0.0030 * J11.sst(1.418, 1.424, P[:, 1]) * J11.sst(-0.04, -0.07, P[:, 2])
    return d - J11.ridges(P, J11.TORSO_FOLDS) - J11.coat_front(P) - yoke


def build_arms23():
    G23["arme"] = []
    for name, seite, sh, el, wr in (("arm_r", 1, J11.SH_R, J11.POSE["el_r"], J11.POSE["wr_r"]),
                                    ("arm_l", -1, J11.SH_L, J11.EL_L, J11.WR_L)):
        a = SCH.aermel(sh, el, wr, seite, J11.torso_sdf, J11.radial_hit, spannung=SPANNUNG[name], wolbung=WOELBUNG[name],
                        armloch_mitte=(ARMLOCH_X, 1.392, -0.004))
        J12.finish_multi(name, a["v"], a["f"], [0] * len(a["f"]), [J12.COAT], [J12.BRIGHT])
        G23["arme"].append((a, seite, SPANNUNG[name], name))
        print("SCHULTER23 %s: Ringe %d, Dreiecke %d, Achsel %s" % (
            name, a["ringe"], sum(len(f) - 2 for f in a["f"]), np.round(a["achsel"], 3)))


if not ALT_SCHULTER:
    J11.torso_sdf = torso_sdf23
    J12.build_arms = build_arms23

# ---------------------------------------------------------------------------------------------------------------------------
# 4) Mantel ueber der Stulpe nach aussen ablegen (statt die Stulpe einzudellen)
# ---------------------------------------------------------------------------------------------------------------------------
MANTEL_LUFT23 = 0.012
FAECHER, H_LO, H_HI, H_SCHRITT = 32, -0.18, 0.06, 0.01
BARY = np.array([(u, v, 1 - u - v) for u in np.linspace(0, 1, 6) for v in np.linspace(0, 1, 6) if u + v <= 1 + 1e-9])


def flaechen_punkte(ob, G):
    """Punkte auf allen Dreiecken (nicht nur Ecken): Ecken liegen zu weit auseinander, die Flaeche dazwischen schneidet."""
    tri = []
    for p in ob.data.polygons:
        ix = list(p.vertices)
        tri += [(ix[0], ix[i], ix[i + 1]) for i in range(1, len(ix) - 1)]
    T = G[np.array(tri)]                                            # (n, 3, 3)
    return np.einsum("bk,nkd->nbd", BARY, T).reshape(-1, 3)


def _zylinder(P, c, d, f, a):
    h = (P - c) @ d
    q = P - (c + h[:, None] * d)
    r = np.linalg.norm(q, axis=1)
    k = (((np.arctan2(q @ a, q @ f) + math.pi) / (2 * math.pi) * FAECHER).astype(int)) % FAECHER
    return h, q, r, k


def _schub(om, Rb, c, d, f, a, jx, nb):
    G = J18.spiel_ecken(om)
    hs, _, rs, ks = _zylinder(flaechen_punkte(om, G), c, d, f, a)
    js = jx(hs)
    drin = (hs > H_LO) & (hs < H_HI) & (Rb[js, ks] > 0)
    if not drin.any():
        return None
    # Verschiebung je Zelle: so weit, dass die innerste Mantelflaeche der Zelle Luft zum Stiefel hat
    S = np.zeros((nb, FAECHER))
    np.maximum.at(S, (js[drin], ks[drin]), np.maximum(0.0, Rb[js[drin], ks[drin]] + MANTEL_LUFT23 - rs[drin]))
    if S.max() <= 0.0005:
        return None
    for _ in range(6):                                            # weich auslaufen: Nachbarzellen in Winkel und Hoehe
        n_ = np.maximum(np.maximum(np.roll(S, 1, 1), np.roll(S, -1, 1)),
                        np.maximum(np.vstack([S[1:], S[-1:]]), np.vstack([S[:1], S[:-1]])))
        S = np.maximum(S, 0.8 * n_)
    h, q, r, k = _zylinder(G, c, d, f, a)
    m = (h > H_LO - 0.05) & (h < H_HI + 0.05)
    fade = TB.verlauf(h, H_LO - 0.05, H_LO + 0.01) * TB.verlauf(h, H_HI + 0.05, H_HI - 0.01)
    sv = S[jx(h), k] * fade * m
    J18.ecken_setzen(om, G + q / np.maximum(r, 1e-9)[:, None] * sv[:, None])
    print("STIEFEL23 %s: Schub %.4f, vorher kleinste Luft %.4f" % (om.name, sv.max(), (rs[drin] - Rb[js[drin], ks[drin]]).min()))
    return float(sv.max())


def mantel_ueber_stulpe(fig):
    G22["delle"] = {}
    mantel = [o for o in fig if o.name.startswith("coat_")]
    nb = len(np.arange(H_LO, H_HI + 1e-9, H_SCHRITT))
    jx = lambda h: np.clip(((h - H_LO) / H_SCHRITT).round().astype(int), 0, nb - 1)
    for ob in fig:
        if not ob.name.startswith("boot_"):
            continue
        rd = G22["stiefel"][ob.name]["rand"]
        c, d = np.asarray(rd["mitte"], float), SB._n(rd["achse"])
        f, a = SB.ring_rahmen(d, 1)
        hb, _, rb, kb = _zylinder(flaechen_punkte(ob, J18.spiel_ecken(ob)), c, d, f, a)
        Rb = np.zeros((nb, FAECHER))                                # aeusserer Stiefelradius je Hoehe und Faecher
        ok = (hb > H_LO - 0.01) & (hb < H_HI + 0.01)
        np.maximum.at(Rb, (jx(hb[ok]), kb[ok]), rb[ok])
        gesamt = 0.0
        for om in mantel:
            for _runde in range(5):                               # Ecken schieben, Flaeche nachmessen, bis sie Luft hat
                sv = _schub(om, Rb, c, d, f, a, jx, nb)
                if sv is None:
                    break
                gesamt = max(gesamt, sv)
        print("STIEFEL23 %s: Mantel ueber der Stulpe nach aussen gelegt, bis %.4f m" % (ob.name, gesamt))


def saum_verformen23(fig):
    J22._SAUM18(fig)
    mantel_ueber_stulpe(fig)
    J22.hose_im_mantel(fig)


J18.saum_verformen = saum_verformen23

# ---------------------------------------------------------------------------------------------------------------------------
# 2) und 3) Farben: Hose heller, Stiefel dunkler, Stulpe ohne Orange; 1) Bemalung der Schulter
# ---------------------------------------------------------------------------------------------------------------------------
HOSE_HELLER = 0.6
STIEFEL_TIEFER, STIEFEL_MAX = 1.0, 2.4   # Stein: ganzer Schaft eine Stufe tiefer, Stufe 2 bleibt die hellste (auch Glanz)
STULPE_TIEFER, STULPE_MAX = 1.0, 2.4     # Holz: Stufe 1 (gedecktes Dunkelbraun), nur die Lichtkante erreicht Stufe 2;
                                         # Stufe 3 waere das Orange
_HOSE22 = J22.MAL22["hose22"]


def hose23(c):
    reihe, v = _HOSE22(c)
    return reihe, v + HOSE_HELLER


J22.MAL22["hose22"] = hose23
_SCH18 = J18.schattierung


def schattierung23(c, reihe, v, w):
    name = c["name"]
    extra = None
    if not ALT_SCHULTER and "arme" in G23 and (name == "body" or name in ("arm_r", "arm_l")):
        teil = "rumpf" if name == "body" else "arm"
        daten = [(a, s, sp) for a, s, sp, nm in G23["arme"] if teil == "rumpf" or nm == name]
        dv, dk, li = SCH.schulter_malen(c["G"], c["N"], teil, daten, TB.abstand_zu_kanten, gross(c), c["px"])
        stoff = reihe == R["Stoff"]
        v = v + dv * stoff
        w = w.copy()
        w[:, 0] = w[:, 0] + dk * stoff
        extra = li * stoff
    out = _SCH18(c, reihe, v, w)
    if extra is not None:
        out = out + 0.6 * extra
    if name.startswith("boot_"):
        arten = c["arten"]
        out = np.where((arten == "stiefel22") & (reihe == R["Stein"]), np.clip(out - STIEFEL_TIEFER, 0.0, STIEFEL_MAX), out)
        out = np.where((arten == "stulpe22") & (reihe == R["Holz"]), np.clip(out - STULPE_TIEFER, 0.0, STULPE_MAX), out)
    return out


J18.schattierung = schattierung23

J20.HAENDE20_ALT = J20.haende20
J20.haende20 = J21.haende21
J9.export = J20.export20
J14.main14()
