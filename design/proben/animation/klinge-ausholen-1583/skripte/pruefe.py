"""Prueft jede Phase beider Fassungen je 1/4 Tick (Python mit numpy, ohne Spiel): python pruefe.py <Modellordner> <haltungen.json> [fassung]
Reichweite, Nahebene, Armende, Klinge im Bild, Fadenkreuz frei beim Aufladen, groesster Sprung je Tick, Weg des Ausholens in Pixeln."""
import json, os, struct, sys
import numpy as np
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import haltung as HT, tabelle as TB
MOD, V = os.path.abspath(sys.argv[1]), HT.lies(sys.argv[2])
NAH = 0.005


def glb(p):
    d = open(p, "rb").read(); n = struct.unpack("<I", d[12:16])[0]; j = json.loads(d[20:20 + n]); b = d[20 + n + 8:]; aus = {}
    def acc(i):
        a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]; k = {"SCALAR": 1, "VEC2": 2, "VEC3": 3}[a["type"]]
        return np.frombuffer(b, {5126: "<f4", 5123: "<u2", 5125: "<u4"}[a["componentType"]], a["count"] * k, v.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, k)
    for nd in j["nodes"]:
        if "mesh" in nd:
            q = j["meshes"][nd["mesh"]]["primitives"][0]
            aus[nd["name"]] = (acc(q["attributes"]["POSITION"]) + np.array(nd.get("translation", [0, 0, 0])), acc(q["indices"]).reshape(-1, 3).astype(int))
    return aus


T = {**glb(os.path.join(MOD, "klinge_faust.glb")), **glb(os.path.join(MOD, "klinge_aermel.glb"))}
TEIL = {k: v[0][v[1]] for k, v in T.items()}
arm = TEIL["arm_forearm"].reshape(-1, 3); ARM = np.array((np.sin(np.radians(44)), -0.1, np.cos(np.radians(44)))); ARM /= np.linalg.norm(ARM)
s = arm @ ARM; ende = np.unique(arm[s < s.min() + 1e-4].round(5), axis=0)


def welt(P, M): return (P @ M[:3, :3] + M[3, :3]) * HT.SCHRUMPF


def deckt(tri, p):
    """Trifft der Sehstrahl durch p (Pixel) ein Dreieck vor dem Auge? Dazu der kleinste Abstand der Kanten."""
    vor = (tri[..., 2] > NAH).all(1); q = HT.px(tri[vor]); a, b, c = q[:, 0], q[:, 1], q[:, 2]
    kr = lambda u, v: u[:, 0] * v[:, 1] - u[:, 1] * v[:, 0]
    s = np.stack([kr(b - a, p - a), kr(c - b, p - b), kr(a - c, p - c)], 1)
    if ((s > 0).all(1) | (s < 0).all(1)).any(): return 0.0
    d = 1e9
    for u, v in ((a, b), (b, c), (c, a)):
        w = v - u; t = np.clip(((p - u) * w).sum(1) / np.maximum((w * w).sum(1), 1e-9), 0, 1); d = min(d, np.linalg.norm(u + w * t[:, None] - p, axis=1).min())
    return d


def werte(M):
    S = welt(TEIL["sword"], M); alle = np.concatenate([welt(TEIL[k], M) for k in TEIL])
    e = welt(np.array([[0, 0, 0.0], [0, 0, .3042]]), M); q = HT.px(e)
    # Nahebene: Dreieck reicht vor die Nahebene und liegt mit seinem sichtbaren Teil im Bild
    nah = 0
    for t in alle[(alle[..., 2].min(1) < NAH) & (alle[..., 2].max(1) > NAH)]:
        for a, b in ((0, 1), (1, 2), (2, 0)):
            if (t[a, 2] - NAH) * (t[b, 2] - NAH) < 0:
                x = t[a] + (t[b] - t[a]) * (NAH - t[a, 2]) / (t[b, 2] - t[a, 2]); p = HT.px(x)
                nah += bool(-1 < p[0] < 855 and -1 < p[1] < 481)
    E = welt(ende, M); pe = HT.px(E); en = bool(((E[:, 2] > NAH) & (np.abs(pe - (427, 240)) < (427, 240)).all(1)).any())
    return dict(par=q[0], sp=q[1], reich=np.linalg.norm(S.reshape(-1, 3), axis=1).max(), nah=nah, ende=en, kreuz=deckt(np.concatenate([S, welt(TEIL["arm_cuff"], M), welt(TEIL["arm_forearm"], M)]), np.array([427., 240])))


for name in (sys.argv[3:] or V):
    v = V[name]; fehler = []
    phasen = [("laden", [(w, HT.lade(v, w)) for w in np.linspace(0, 1, 25)])]
    for art, g, starts in (("schnell", 0.0, (0.0, 0.25)), ("halb", 0.5, (0.6,)), ("geladen", 1.0, (1.0,))):
        for w0 in starts: phasen.append(("%s ab %.2f" % (art, w0), [(t, HT.schwung(v, t, HT.lade(v, w0), g)) for t in np.arange(0, HT.TICKS + .3, .25)]))
    for p, folge in phasen:
        W = [(t, werte(h.m())) for t, h in folge]
        sp = np.array([w["sp"] for _, w in W]); pa = np.array([w["par"] for _, w in W]); r = max(W, key=lambda x: x[1]["reich"]); k = min(W, key=lambda x: x[1]["kreuz"])
        im = all(0 < w["sp"][0] < 854 and 0 < w["sp"][1] < 440 and 0 < w["par"][0] < 854 and 0 < w["par"][1] < 440 for _, w in W)
        print("%-9s %-16s Reichweite max %.4f m bei %5.2f, Nahebene im Bild %d, Armende %s, Klinge ganz im Bild %s, Fadenkreuz min %.0f px bei %.2f, Weg Parierstange %.0f px, Spitze %.0f px, Sprung max %.0f px" % (
            name, p, r[1]["reich"], r[0], sum(w["nah"] for _, w in W), any(w["ende"] for _, w in W), im, k[1]["kreuz"], k[0], np.linalg.norm(pa - pa[0], axis=1).max(), np.linalg.norm(sp - sp[0], axis=1).max(), np.linalg.norm(np.diff(pa, axis=0), axis=1).max()))
q0, q1 = [HT.px((np.array([[0, 0, 0, 1], [0, 0, .3042, 1]]) @ TB.klinge(p))[:, :3]) for p in (0, .25)]
print("heute     laden            Weg Parierstange %.0f px, Spitze %.0f px" % tuple(np.linalg.norm(q1 - q0, axis=1)))
