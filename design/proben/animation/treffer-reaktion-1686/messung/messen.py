"""Misst die Treffer-Reaktionen (#1686) an den Netzpunkten. Aufruf (Blender-Python wegen numpy):
python messen.py <warden.csv> <warden.glb> <skeleton.csv> <skeleton.glb> [nur dieser Schwung-Tick des Waechters]
Die CSV-Dateien schreibt mess.csproj (Program.cs <Zielordner>); SILVERANDASH_RECOIL=voll rechnet die Fassung A."""
import json, struct, sys
import numpy as np

W = ["torso", "head", "eyes", "tabard", "thigh_l", "shin_l", "foot_l", "thigh_r", "shin_r", "foot_r",
     "upper_arm_l", "forearm_l", "hand_l", "upper_arm_r", "forearm_r", "hand_r", "pole", "lantern"]
S = ["becken", "brust", "hals", "schaedel", "kiefer", "oberarm_r", "unterarm_r", "hand_r", "oberarm_l", "unterarm_l", "hand_l",
     "armbrust", "sehne_r", "sehne_l", "bolzen", "bolzenspitze", "koecher", "schulterstueck", "schurz", "lappen_r", "lappen_l",
     "oberschenkel_r", "schienbein_r", "fuss_r", "oberschenkel_l", "schienbein_l", "fuss_l"]


def netze(pfad):
    d = open(pfad, "rb").read()
    n = struct.unpack_from("<I", d, 12)[0]
    k = json.loads(d[20:20 + n])
    roh = d[28 + n:]
    out, piv = {}, {}
    for node in k["nodes"]:
        if "mesh" not in node:
            continue
        a = k["accessors"][k["meshes"][node["mesh"]]["primitives"][0]["attributes"]["POSITION"]]
        v = k["bufferViews"][a["bufferView"]]
        start, step = v.get("byteOffset", 0) + a.get("byteOffset", 0), v.get("byteStride", 12)
        p = np.array([struct.unpack_from("<3f", roh, start + i * step) for i in range(a["count"])])
        out[node["name"]] = np.c_[p, np.ones(len(p))]
        piv[node["name"]] = np.array(node.get("translation", [0, 0, 0]), float)
    return out, piv


def lies(pfad, n):
    posen = {}
    for zeile in open(pfad):
        key, *w = zeile.rstrip().split(";")
        d, st, ser, swing, tick, art, miss = key.split("|")
        posen[(d, st, ser, swing, int(tick), art)] = (np.array(w, float).reshape(n, 4, 4), float(miss))
    return posen


def naechster(a, b):
    return np.sqrt(((a[:, None, :] - b[None, :, :]) ** 2).sum(-1)).min()


def messe(name, namen, csv, glb):
    netz, piv = netze(glb)
    posen = lies(csv, len(namen))
    punkte = lambda m, i: (netz[namen[i]] @ m[i])[:, :3]
    idx = {x: i for i, x in enumerate(namen)}
    feet = [idx[x] for x in namen if x.startswith(("foot_", "fuss_"))]
    ergebnis = {}
    for (d, st, ser, swing, tick, art), (m, miss) in posen.items():
        if art != "hit" or (len(sys.argv) > 5 and name == "warden" and swing != sys.argv[5]):
            continue
        base = posen[(d, st, ser, swing, tick, "base")][0]
        e = ergebnis.setdefault((st, swing if name == "warden" else "0"), dict(boden=0.0, fuss=0.0, sprung=0.0, stab=0.0, luecke=0.0, stabnah=9.0, armnah=9.0, fehlt=0.0, kopf=0.0))
        alle = [punkte(m, i) for i in range(len(namen))]
        basis = [punkte(base, i) for i in range(len(namen))]
        tief, tiefb = min(p[:, 1].min() for p in alle), min(p[:, 1].min() for p in basis)
        e["boden"] = max(e["boden"], min(tiefb, -0.005) - tief)
        e["fuss"] = max(e["fuss"], max(np.linalg.norm(alle[i] - basis[i], axis=1).max() for i in feet))
        e["fehlt"] = max(e["fehlt"], miss)
        kopf = idx["head" if name == "warden" else "schaedel"]
        e["kopf"] = max(e["kopf"], np.linalg.norm(alle[kopf] - basis[kopf], axis=1).max())
        if tick > 0 and not (ser == "1" and tick in (12, 36)):
            vor = posen[(d, st, ser, swing, tick - 1, "hit")][0]
            sp, wo = max((np.linalg.norm(a - punkte(vor, i), axis=1).max(), namen[i]) for i, a in enumerate(alle))
            if sp > e["sprung"]:
                e["sprung"], e["wo"] = sp, "%s Tick %d %s" % (wo, tick, d)
        if name == "warden":
            ende = lambda mm, a, b: (np.r_[piv[b] - piv[a], 1] @ mm[idx[a]])[:3]
            for a, b in (("forearm_r", "hand_r"), ("upper_arm_r", "forearm_r"), ("shin_l", "foot_l"), ("shin_r", "foot_r"), ("thigh_l", "shin_l"), ("thigh_r", "shin_r")):
                luecke = np.linalg.norm(ende(m, a, b) - m[idx[b]][3, :3]) - np.linalg.norm(ende(base, a, b) - base[idx[b]][3, :3])
                e["luecke"] = max(e["luecke"], luecke)
            stab = alle[idx["pole"]]
            stabb = basis[idx["pole"]]
            u = stabb[:, 1].argmin()
            if stabb[u, 1] < 0.08:
                e["stab"] = max(e["stab"], np.linalg.norm(stab[u] - stabb[u]))
            if tick % 3: continue
            oben = np.vstack([alle[idx["lantern"]], alle[idx["pole"]]]); obenb = np.vstack([basis[idx["lantern"]], basis[idx["pole"]]])
            rumpf = np.vstack([alle[idx["torso"]], alle[idx["head"]]]); rumpfb = np.vstack([basis[idx["torso"]], basis[idx["head"]]])
            e["stabnah"] = min(e["stabnah"], naechster(oben, rumpf) - min(naechster(obenb, rumpfb), 0.1))
            arm = np.vstack([alle[idx["forearm_l"]], alle[idx["hand_l"]]]); armb = np.vstack([basis[idx["forearm_l"]], basis[idx["hand_l"]]])
            leib = np.vstack([alle[idx["torso"]], alle[idx["tabard"]]]); leibb = np.vstack([basis[idx["torso"]], basis[idx["tabard"]]])
            e["armnah"] = min(e["armnah"], naechster(arm, leib) - min(naechster(armb, leibb), 0.1))
        elif tick % 3 == 0:
            for hand in ("hand_r", "hand_l"):
                e.setdefault(hand, 0.0)
                e[hand] = max(e[hand], naechster(alle[idx[hand]], alle[idx["armbrust"]]) - naechster(basis[idx[hand]], basis[idx["armbrust"]]))
    print(name)
    for k, e in sorted(ergebnis.items()):
        print("  (Sprung: %s)" % e.get("wo"))
        print("  Stärke %-4s Schwung %-4s unter Boden +%.1f cm, Füße bewegt %.1f cm, größter Sprung/Tick %2.0f cm, Kopfweg %2.0f cm" % (
            k[0], k[1], e["boden"] * 100, e["fuss"] * 100, e["sprung"] * 100, e["kopf"] * 100), end="")
        if name == "warden":
            print(", Stabfuß %.1f cm, Gelenklücke %.1f cm, Stab-Rumpf %+.1f cm, Arm-Leib %+.1f cm" % (
                e["stab"] * 100, e["luecke"] * 100, e["stabnah"] * 100, e["armnah"] * 100))
        else:
            print(", Arm/Bein zu kurz %.1f cm, Hand löst sich rechts %.1f cm, links %.1f cm" % (e["fehlt"] * 100, e["hand_r"] * 100, e["hand_l"] * 100))


messe("warden", W, sys.argv[1], sys.argv[2])
messe("skeleton", S, sys.argv[3], sys.argv[4])
