"""Die flache Ausdauer-Fassung (Issue #435, Layout B) und die PNG-Helfer der HUD-Skripte.

Aufruf (Blender dient nur als Python mit numpy; nichts wird heruntergeladen):
  "D:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python tools/hud/hud_lebensbalken.py [-- <Ausgabeordner>]

Reihenfolge: erst tools/hud/hud_teile.py, dann tools/hud/hud_atlas_doppelt.py, dann dieses Skript. Es liest die fertigen Atlanten
assets/hud/hud_parts_x2.(png|json) und assets/hud/hud_parts.(png|json), nimmt seine eigenen Teile (Feld "source") heraus und haengt
sie neu unten an beide Atlanten an. Zwei Laeufe hintereinander liefern bitgleiche Dateien. Ohne Ausgabeordner schreibt es nach
assets/hud/, sonst nach <Ordner>/hud/.

  frame_stamina                   frame_vitals ohne die Zeile des Lebens (30 Zeilen kuerzer), fuer die Ausdauer allein.
Der einfache Atlas bekommt dasselbe Teil mit jedem zweiten Pixel (genau halbe Lage und Groesse).

Den Lebensbalken selbst zeichnet seit Issue #1630 tools/hud/hud_lanze.py. read_png, write_png und pack werden von den anderen
HUD-Skripten mitbenutzt.
"""
import sys, os, re, json, zlib, struct
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", ".."))
SRC = os.path.join(REPO, "assets", "hud")
OUT = os.path.join(sys.argv[sys.argv.index("--") + 1], "hud") if "--" in sys.argv and len(sys.argv) > sys.argv.index("--") + 1 else SRC
MARK = "tools/hud/hud_lebensbalken.py"


# ---------------------------------------------------------------- PNG lesen und schreiben (RGBA, 8 Bit)
def read_png(path):
    d = open(path, "rb").read()
    p, idat = 8, b""
    while p < len(d):
        n, t = struct.unpack(">I4s", d[p:p + 8])
        body = d[p + 8:p + 8 + n]
        if t == b"IHDR":
            w, h, _, ct = struct.unpack(">IIBB", body[:10])
        elif t == b"IDAT":
            idat += body
        p += 12 + n
    assert ct == 6, "nur RGBA"
    raw = zlib.decompress(idat)
    st, ch = w * 4, 4
    out = np.zeros((h, st), np.uint8)
    prev = np.zeros(st, np.int32)
    for r in range(h):
        f = raw[r * (st + 1)]
        line = np.frombuffer(raw[r * (st + 1) + 1:(r + 1) * (st + 1)], np.uint8).astype(np.int32)
        if f == 0:
            cur = line
        elif f == 2:
            cur = (line + prev) & 255
        else:
            cur = np.zeros(st, np.int32)
            for i in range(st):
                a = cur[i - ch] if i >= ch else 0
                b = prev[i]
                c = prev[i - ch] if i >= ch else 0
                if f == 1:
                    v = line[i] + a
                elif f == 3:
                    v = line[i] + ((a + b) >> 1)
                else:
                    pa, pb, pc = abs(b - c), abs(a - c), abs(a + b - 2 * c)
                    v = line[i] + (a if (pa <= pb and pa <= pc) else (b if pb <= pc else c))
                cur[i] = v & 255
        out[r] = cur
        prev = cur
    return out.reshape(h, w, 4)


def write_png(path, rgba):
    h, w, _ = rgba.shape
    raw = b"".join(b"\x00" + rgba[r].tobytes() for r in range(h))

    def chunk(t, d):
        c = struct.pack(">I", len(d)) + t + d
        return c + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)
    data = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0)) \
        + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(data)


# ---------------------------------------------------------------- Teile im doppelten Raster: (Name, Bild, layoutX, layoutY, body)
def make_parts(atlas, table):
    fv = table["frame_vitals"]
    b = fv["body"]
    vitals = atlas[fv["y"]:fv["y"] + fv["h"], fv["x"]:fv["x"] + fv["w"]]
    # Zeilen 20 bis 50 von frame_vitals sind die Zeile des Lebens (30 Zeilen); ohne sie bleibt die Ausdauer allein (siehe Kopf)
    stamina = np.concatenate([vitals[:20], vitals[50:]], 0)
    out = [("frame_stamina", stamina, fv["layoutX"], fv["layoutY"] + 30, [b[0], b[1], b[2], b[3] - 30])]
    for name, im, lx, ly, bd in out:
        assert im.shape[0] % 2 == 0 and im.shape[1] % 2 == 0 and lx % 2 == 0 and ly % 2 == 0, name
        assert bd is None or all(v % 2 == 0 for v in bd), name
    return out


# ---------------------------------------------------------------- Anhaengen
def pack(parts, atlas_w):
    order = sorted(range(len(parts)), key=lambda k: (-parts[k][1].shape[0], parts[k][0]))
    x = y = rowh = 0
    pos = {}
    for k in order:
        h, w = parts[k][1].shape[:2]
        if x + w > atlas_w:
            x, y, rowh = 0, y + rowh + 1, 0
        pos[k] = (x, y)
        x += w + 1
        rowh = max(rowh, h)
    return pos, y + rowh


def append(name, parts):
    """Nimmt die eigenen Teile aus dem Atlas <name> heraus und haengt <parts> unten an."""
    table = json.load(open(os.path.join(SRC, name + ".json"), encoding="utf-8"))
    atlas = read_png(os.path.join(SRC, name + ".png"))
    keep = [p for p in table["parts"] if p.get("source") != MARK]
    base_h = max(p["y"] + p["h"] for p in keep)
    atlas = atlas[:base_h]
    pos, h = pack(parts, table["width"])
    top = base_h + 1
    grown = np.zeros((top + h, table["width"], 4), np.uint8)
    grown[:base_h] = atlas
    for k, (pname, im, lx, ly, body) in enumerate(parts):
        x, y = pos[k]
        grown[top + y:top + y + im.shape[0], x:x + im.shape[1]] = im
        e = {"name": pname, "x": x, "y": top + y, "w": im.shape[1], "h": im.shape[0], "layoutX": lx, "layoutY": ly}
        if body is not None:
            e["body"] = body
        e["source"] = MARK
        keep.append(e)
    table["parts"] = keep
    table["height"] = int(grown.shape[0])
    os.makedirs(OUT, exist_ok=True)
    write_png(os.path.join(OUT, name + ".png"), grown)
    with open(os.path.join(OUT, name + ".json"), "w", newline="\n", encoding="utf-8") as f:
        f.write(json.dumps(table, indent=1, ensure_ascii=False) + "\n")
    print(name, "Teile", len(keep), "Atlas", table["width"], "x", table["height"], flush=True)


def main():
    x2 = json.load(open(os.path.join(SRC, "hud_parts_x2.json"), encoding="utf-8"))
    fine = make_parts(read_png(os.path.join(SRC, "hud_parts_x2.png")), {p["name"]: p for p in x2["parts"]})
    plain = [(n, im[::2, ::2].copy(), lx // 2, ly // 2, None if bd is None else [v // 2 for v in bd]) for n, im, lx, ly, bd in fine]
    append("hud_parts_x2", fine)
    append("hud_parts", plain)


if __name__ == "__main__":
    main()
