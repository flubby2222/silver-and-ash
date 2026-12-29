"""Renders the frames written by bilder.cs: every tick from the front (the player's eye, 1.6 m, 5 m away), from the side and
from behind, flat shaded, one row per tick. Pure Python (no PIL, no numpy).

  python -X utf8 bild.py <frames.json> <out.png>
"""
import json, math, struct, sys, zlib

W, H = 300, 340


def glb(path):
    d = open(path, 'rb').read()
    n = struct.unpack('<I', d[12:16])[0]
    j = json.loads(d[20:20 + n])
    b = d[20 + n + 8:]

    def acc(i):
        a = j['accessors'][i]
        v = j['bufferViews'][a['bufferView']]
        off = v.get('byteOffset', 0) + a.get('byteOffset', 0)
        k = {'SCALAR': 1, 'VEC3': 3, 'VEC2': 2}[a['type']]
        f = {5126: 'f', 5123: 'H', 5125: 'I'}[a['componentType']]
        st = v.get('byteStride') or k * struct.calcsize(f)
        return [struct.unpack_from('<%d%s' % (k, f), b, off + i * st) for i in range(a['count'])]

    parts = {}
    for node in j['nodes']:
        if 'mesh' not in node:
            continue
        pr = j['meshes'][node['mesh']]['primitives'][0]
        idx = [i[0] for i in acc(pr['indices'])]
        parts[node['name']] = (acc(pr['attributes']['POSITION']), idx)
    return parts


COLOURS = {'head': (190, 190, 150), 'eyes': (230, 40, 40), 'torso': (150, 160, 130), 'tabard': (70, 80, 130),
           'upper_arm_l': (90, 110, 160), 'forearm_l': (120, 140, 100), 'hand_l': (200, 190, 140),
           'upper_arm_r': (160, 110, 90), 'forearm_r': (140, 120, 90), 'hand_r': (210, 180, 130),
           'pole': (150, 90, 60), 'lantern': (240, 200, 70)}


def render(tris, view):
    """view(p) -> (x px, y px, depth: larger is nearer)."""
    img = [[(28, 24, 34)] * W for _ in range(H)]
    z = [[-1e9] * W for _ in range(H)]
    light = (0.35, 0.6, 0.72)
    for a, b, c, col, world in tris:
        (x0, y0, d0), (x1, y1, d1), (x2, y2, d2) = view(a), view(b), view(c)
        area = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
        if abs(area) < 1e-6:
            continue
        u = [world[1][i] - world[0][i] for i in range(3)]
        v = [world[2][i] - world[0][i] for i in range(3)]
        n = (u[1] * v[2] - u[2] * v[1], u[2] * v[0] - u[0] * v[2], u[0] * v[1] - u[1] * v[0])
        ln = math.sqrt(sum(q * q for q in n)) or 1
        s = 0.45 + 0.55 * abs(sum(n[i] * light[i] for i in range(3)) / ln)
        colour = tuple(int(q * s) for q in col)
        for py in range(max(0, int(min(y0, y1, y2))), min(H, int(max(y0, y1, y2)) + 1)):
            for px in range(max(0, int(min(x0, x1, x2))), min(W, int(max(x0, x1, x2)) + 1)):
                w0 = ((x1 - px) * (y2 - py) - (x2 - px) * (y1 - py)) / area
                w1 = ((x2 - px) * (y0 - py) - (x0 - px) * (y2 - py)) / area
                w2 = 1 - w0 - w1
                if w0 < -1e-4 or w1 < -1e-4 or w2 < -1e-4:
                    continue
                dep = w0 * d0 + w1 * d1 + w2 * d2
                if dep > z[py][px]:
                    z[py][px] = dep
                    img[py][px] = colour
    # The lowest normal ceiling (3.5 m) and the floor.
    for y_world, colour in ((3.5, (120, 40, 40)), (0.0, (80, 80, 90))):
        _, py, _ = view((0, y_world, 0))
        if 0 <= py < H:
            for px in range(0, W, 3):
                img[int(py)][px] = colour
    return img


def front(p):
    return (W / 2 + p[0] * 80, H - 20 - p[1] * 80, p[2])


def side(p):
    # From his right: his front points to the right of the picture.
    return (W / 2 + p[2] * 80, H - 20 - p[1] * 80, p[0])


def back(p):
    return (W / 2 - p[0] * 80, H - 20 - p[1] * 80, -p[2])


def png(path, rows):
    h, w = len(rows), len(rows[0])
    raw = b''.join(b'\0' + bytes(c for px in r for c in px) for r in rows)

    def chunk(t, d):
        return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d))

    open(path, 'wb').write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 2, 0, 0, 0))
                           + chunk(b'IDAT', zlib.compress(raw, 6)) + chunk(b'IEND', b''))


def main():
    parts = glb('assets/models/warden_r6.glb')
    frames = json.load(open(sys.argv[1]))
    columns = []
    for f in frames:
        tris = []
        for name, m in f['parts'].items():
            pos, idx = parts[name]

            def move(p):
                return (p[0] * m[0] + p[1] * m[3] + p[2] * m[6] + m[9],
                        p[0] * m[1] + p[1] * m[4] + p[2] * m[7] + m[10],
                        p[0] * m[2] + p[1] * m[5] + p[2] * m[8] + m[11])
            moved = [move(p) for p in pos]
            col = COLOURS.get(name, (110, 100, 90))
            for i in range(0, len(idx), 3):
                world = [moved[idx[i]], moved[idx[i + 1]], moved[idx[i + 2]]]
                tris.append((*world, col, world))
        cells = [render(tris, v) for v in (front, side, back)]
        columns.append([sum((c[y] for c in cells), []) + [(255, 255, 255)] * 2 for y in range(H)])
        print('tick', f['tick'])
    half = (len(columns) + 1) // 2 if len(columns) > 4 else len(columns)
    groups = [columns[i:i + half] for i in range(0, len(columns), half)]
    width = len(columns[0][0])
    rows = []
    blank = [(0, 0, 0)] * width
    for r in range(half):
        for y in range(H):
            line = []
            for g in groups:
                line += g[r][y] if r < len(g) else blank
            rows.append(line)
        rows.append([(255, 255, 255)] * (width * len(groups)))
    png(sys.argv[2], rows)


main()
