"""Helligkeit und Buntheit (CIELAB L*, C*) des Metalls eines Waffenmodells, gewichtet nach der Flaeche der Dreiecke im Modell.

Reines Python. Aufruf (Repository-Wurzel):  python metall_messen.py name=modell.glb [name=modell.glb ...] [--gleiche-form a.glb b.glb]
Metall = jeder Texel, der nicht warm ist (b* < 3); Holz und Leder liegen darueber. Teile namens flash, hand, arm und sleeve zaehlen nicht.
--waffenpalette <json> <modell.glb ...> zaehlt wie WeaponPaletteTests (#1476): nur von Dreiecken belegte Texel, ohne die Handzeile von blade_fist.
--gleiche-form vergleicht zwei Dateien ohne das Bild (Ecken, Normalen, UVs, Indizes, Knoten).
"""
import json, os, struct, sys
W = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), *[".."] * 5))
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.join(W, "tools", "models"))
import textur_pruefen as TP

CT = {5121: "B", 5123: "H", 5125: "I", 5126: "f"}; NC = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4}


def lies(pfad):
    d = open(pfad, "rb").read(); n = struct.unpack_from("<I", d, 12)[0]
    return json.loads(d[20:20 + n]), d[28 + n:]


def feld(j, b, i):
    a = j["accessors"][i]; v = j["bufferViews"][a["bufferView"]]; k = NC[a["type"]]; f = "<%d%s" % (k, CT[a["componentType"]])
    s = v.get("byteStride", struct.calcsize(f)); o = v.get("byteOffset", 0) + a.get("byteOffset", 0)
    return [struct.unpack_from(f, b, o + s * n) for n in range(a["count"])]


def lab(c):
    r, g, b = [(x / 255 / 12.92 if x / 255 <= .04045 else ((x / 255 + .055) / 1.055) ** 2.4) for x in c[:3]]
    f = lambda t: t ** (1 / 3) if t > .008856 else 7.787 * t + 16 / 116
    X, Y, Z = f((.4124 * r + .3576 * g + .1805 * b) / .95047), f(.2126 * r + .7152 * g + .0722 * b), f((.0193 * r + .1192 * g + .9505 * b) / 1.08883)
    return 116 * Y - 16, 500 * (X - Y), 200 * (Y - Z)


def bild(j, b):
    v = j["bufferViews"][j["images"][0]["bufferView"]]; o = v.get("byteOffset", 0)
    t = os.path.join(W, "tmp", "t", "messen.png"); os.makedirs(os.path.dirname(t), exist_ok=True); open(t, "wb").write(b[o:o + v["byteLength"]])
    return TP.png_lesen(t)


def messen(pfad):
    j, b = lies(pfad); w, h, px = bild(j, b)
    px = [tuple(p[:3]) for p in px]; L = {c: lab(c) for c in set(px)}; A = Lm = Cm = am = bm = dunkel = 0.0
    for n in j["nodes"]:
        if "mesh" not in n or any(s in n.get("name", "").lower() for s in ("flash", "hand", "arm", "sleeve")): continue
        for p in j["meshes"][n["mesh"]]["primitives"]:
            P, U = feld(j, b, p["attributes"]["POSITION"]), feld(j, b, p["attributes"]["TEXCOORD_0"]); I = [i[0] for i in feld(j, b, p["indices"])]
            for q in range(0, len(I), 3):
                a0, a1, a2 = I[q:q + 3]; e = [P[a1][k] - P[a0][k] for k in range(3)]; f = [P[a2][k] - P[a0][k] for k in range(3)]
                F = .5 * sum((e[(k + 1) % 3] * f[(k + 2) % 3] - e[(k + 2) % 3] * f[(k + 1) % 3]) ** 2 for k in range(3)) ** .5; N = 12
                for s in range(N):
                    for r in range(N - s):
                        x, y = (s + 1 / 3) / N, (r + 1 / 3) / N; z = 1 - x - y
                        u, vv = [z * U[a0][k] + x * U[a1][k] + y * U[a2][k] for k in (0, 1)]
                        l, aa, bb = L[px[min(h - 1, int((vv % 1) * h)) * w + min(w - 1, int((u % 1) * w))]]
                        if bb >= 3: continue
                        A += F; Lm += F * l; Cm += F * (aa * aa + bb * bb) ** .5; am += F * aa; bm += F * bb; dunkel += F * (l < 40)
    return Lm / A, Cm / A, am / A, bm / A, 100 * dunkel / A


def form(pfad):
    j, b = lies(pfad); return [[(k, feld(j, b, i)) for k, i in sorted(p["attributes"].items())] + [feld(j, b, p["indices"])] for m in j["meshes"] for p in m["primitives"]], [{k: n[k] for k in n} for n in j["nodes"]]


def fremde(pfad, palette):
    j, b = lies(pfad); w, h, px = bild(j, b); P = {tuple(c) for r in json.load(open(palette, encoding="utf8"))["reihen"] for c in r["farben"]}
    belegt, hand = set(), 0; seite = lambda p, q, r: (q[0] - p[0]) * (r[1] - p[1]) - (q[1] - p[1]) * (r[0] - p[0])
    for p in (p for m in j["meshes"] for p in m["primitives"]):
        U = feld(j, b, p["attributes"]["TEXCOORD_0"]); I = [i[0] for i in feld(j, b, p["indices"])]
        for q in range(0, len(I), 3):
            t = [U[i] for i in I[q:q + 3]]
            if t[0] == t[1] == t[2] and abs(t[0][1] - (1 - 124 / 128)) < 1e-4: hand += 1; continue
            t = [(u * w, v * h) for u, v in t]; F = seite(*t); da = False; xs, ys = [c[0] for c in t], [c[1] for c in t]
            if abs(F) > 1e-6:
                for y in range(int(min(ys)), int(max(ys)) + 1):
                    for x in range(int(min(xs)), int(max(xs)) + 1):
                        m = (x + .5, y + .5)
                        if all(seite(t[k], t[(k + 1) % 3], m) / F >= 0 for k in range(3)): belegt.add((min(x, w - 1), min(y, h - 1))); da = True
            if not da: belegt.add((min(w - 1, int(sum(xs) / 3)), min(h - 1, int(sum(ys) / 3))))
    return sum(tuple(px[y * w + x][:3]) not in P for x, y in belegt), len(belegt), hand


if __name__ == "__main__":
    a = sys.argv[1:]
    if a[0] == "--waffenpalette":
        e = [(m, fremde(m, a[1])) for m in a[2:]]
        for m, (f, n, k) in e: print("%s: %d von %d belegten Texeln fremd, %d Dreiecke in der Handzeile" % (m, f, n, k))
        sys.exit(1 if any(x[1][0] for x in e) else 0)
    if a[0] == "--gleiche-form": g = form(a[1]) == form(a[2]); print("Form und UVs", "gleich" if g else "VERSCHIEDEN"); sys.exit(0 if g else 1)
    for s in a:
        n, p = s.split("=", 1); print("%-14s L* %5.1f  C* %4.1f  a* %5.1f  b* %5.1f  dunkler Anteil (L* < 40) %4.1f %%" % ((n,) + messen(p)))
