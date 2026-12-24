"""Zerlegt den Knoten `lock` der Gittertür (Probe #1473, b9180ef6) in die Teile, die sich einzeln bewegen:
lockcase (Kasten und Riegelführungen, fest am Flügel), bolt (Riegel), bail (Bügel), padlock (Schlosskörper).
Keine Ecke wird verschoben, keine Textur geändert; `leaf` bleibt unverändert. Das Ergebnis ist eine Probekopie
für den Film und die Messung - das Modell selbst ändert der Grafikdesigner.

Aufruf: python teilen.py <gittertuer.glb> <Ausgabeordner>   (schreibt gittertuer_teile.glb und models.sha256)
Die Vorlage holt man ohne Arbeitskopie-Wechsel mit
  git show b9180ef6:design/proben/grafik/props-paket3-1473/modell/gittertuer.glb > <Datei>
"""
import hashlib, json, os, struct, sys


def read(path):
    b = open(path, 'rb').read()
    n = struct.unpack_from('<I', b, 12)[0]
    j = json.loads(b[20:20 + n])
    off = 20 + n
    m = struct.unpack_from('<I', b, off)[0]
    return j, b[off + 8:off + 8 + m]


def acc(j, data, i):
    a = j['accessors'][i]
    v = j['bufferViews'][a['bufferView']]
    ncomp = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}[a['type']]
    fmt = {5126: 'f', 5123: 'H', 5125: 'I'}[a['componentType']]
    size = struct.calcsize(fmt) * ncomp
    stride = v.get('byteStride', size)
    start = v.get('byteOffset', 0) + a.get('byteOffset', 0)
    return [struct.unpack_from('<' + fmt * ncomp, data, start + k * stride) for k in range(a['count'])]


def components(pos, idx):
    """Zusammenhängende Körper: Dreiecke, die eine Ecke gleicher Lage teilen."""
    key = {}
    ids = [key.setdefault(tuple(round(c, 4) for c in v), len(key)) for v in pos]
    par = list(range(len(key)))

    def find(a):
        while par[a] != a:
            par[a] = par[par[a]]
            a = par[a]
        return a

    tris = [idx[k:k + 3] for k in range(0, len(idx), 3)]
    for t in tris:
        for other in t[1:]:
            par[find(ids[other])] = find(ids[t[0]])
    out = {}
    for t in tris:
        out.setdefault(find(ids[t[0]]), []).append(t)
    return list(out.values())


def name_of(lo, hi):
    """Teil nach dem Umriss (Modellmaße aus props_r1.gittertuer)."""
    if hi[0] - lo[0] > 0.4 and hi[1] - lo[1] < 0.1:
        return 'bolt'
    if lo[2] > 0.105 and hi[1] > 1.25:
        return 'bail'
    if lo[2] > 0.085 and hi[1] < 1.13:
        return 'padlock'
    return 'lockcase'


def main(source, folder):
    j, data = read(source)
    parts = {}  # name -> (pivot, [(position, normal, uv)], [indices])
    order = ['leaf', 'lockcase', 'bolt', 'bail', 'padlock']
    for node in j['nodes']:
        prim = j['meshes'][node['mesh']]['primitives'][0]
        t = node.get('translation', [0, 0, 0])
        pos = acc(j, data, prim['attributes']['POSITION'])
        nrm = acc(j, data, prim['attributes']['NORMAL'])
        uv = acc(j, data, prim['attributes']['TEXCOORD_0'])
        idx = [x[0] for x in acc(j, data, prim['indices'])]
        groups = [(node['name'], [idx[k:k + 3] for k in range(0, len(idx), 3)])]
        if node['name'] == 'lock':
            groups = []
            for tris in components(pos, idx):
                model = [[pos[i][k] + t[k] for k in range(3)] for tri in tris for i in tri]
                lo = [min(v[k] for v in model) for k in range(3)]
                hi = [max(v[k] for v in model) for k in range(3)]
                groups.append((name_of(lo, hi), tris))
        for name, tris in groups:
            if name not in parts:
                if name == 'leaf':
                    pivot = t
                else:
                    pivot = None
                parts[name] = [pivot, [], []]
            seen = {}
            for tri in tris:
                for i in tri:
                    if i not in seen:
                        seen[i] = len(parts[name][1])
                        model = [pos[i][k] + t[k] for k in range(3)]
                        parts[name][1].append((model, nrm[i], uv[i]))
                    parts[name][2].append(seen[i])

    assert sorted(parts) == sorted(order), sorted(parts)
    total = sum(len(p[2]) // 3 for p in parts.values())
    before = sum(j['accessors'][m['primitives'][0]['indices']]['count'] // 3 for m in j['meshes'])
    assert total == before, (total, before)

    blob = bytearray()
    views, accessors, meshes, nodes = [], [], [], []

    def add(payload, target=None):
        while len(blob) % 4:
            blob.append(0)
        view = {'buffer': 0, 'byteOffset': len(blob), 'byteLength': len(payload)}
        if target:
            view['target'] = target
        views.append(view)
        blob.extend(payload)
        return len(views) - 1

    def accessor(view, ctype, count, kind, extra=None):
        a = {'bufferView': view, 'componentType': ctype, 'count': count, 'type': kind}
        a.update(extra or {})
        accessors.append(a)
        return len(accessors) - 1

    for name in order:
        pivot, verts, idx = parts[name]
        if pivot is None:
            pivot = [round((min(v[0][k] for v in verts) + max(v[0][k] for v in verts)) / 2, 4) for k in range(3)]
        rel = [[v[0][k] - pivot[k] for k in range(3)] for v in verts]
        p = accessor(add(b''.join(struct.pack('<3f', *v) for v in rel), 34962), 5126, len(rel), 'VEC3',
                     {'min': [min(v[k] for v in rel) for k in range(3)], 'max': [max(v[k] for v in rel) for k in range(3)]})
        n = accessor(add(b''.join(struct.pack('<3f', *v[1]) for v in verts), 34962), 5126, len(verts), 'VEC3')
        u = accessor(add(b''.join(struct.pack('<2f', *v[2]) for v in verts), 34962), 5126, len(verts), 'VEC2')
        i = accessor(add(struct.pack('<%dH' % len(idx), *idx), 34963), 5123, len(idx), 'SCALAR')
        meshes.append({'name': name, 'primitives': [{'attributes': {'POSITION': p, 'NORMAL': n, 'TEXCOORD_0': u},
                                                     'indices': i, 'material': 0}]})
        nodes.append({'mesh': len(meshes) - 1, 'name': name, 'translation': list(pivot)})
        print(f'{name:9s} {len(idx) // 3:4d} Dreiecke, Drehpunkt {[round(c, 3) for c in pivot]}')

    image = j['bufferViews'][j['images'][0]['bufferView']]
    png = data[image.get('byteOffset', 0):image.get('byteOffset', 0) + image['byteLength']]
    images = [{'bufferView': add(png), 'mimeType': 'image/png', 'name': 'gittertuer'}]
    while len(blob) % 4:
        blob.append(0)
    out = {'asset': j['asset'], 'scene': 0, 'scenes': [{'name': 'Scene', 'nodes': list(range(len(nodes)))}],
           'nodes': nodes, 'materials': j['materials'], 'meshes': meshes, 'textures': j['textures'], 'images': images,
           'samplers': j['samplers'], 'accessors': accessors, 'bufferViews': views, 'buffers': [{'byteLength': len(blob)}]}
    text = json.dumps(out, separators=(',', ':')).encode()
    text += b' ' * (-len(text) % 4)
    glb = (struct.pack('<4sII', b'glTF', 2, 12 + 8 + len(text) + 8 + len(blob))
           + struct.pack('<I4s', len(text), b'JSON') + text + struct.pack('<I4s', len(blob), b'BIN\0') + bytes(blob))
    os.makedirs(folder, exist_ok=True)
    open(os.path.join(folder, 'gittertuer_teile.glb'), 'wb').write(glb)
    with open(os.path.join(folder, 'models.sha256'), 'w', newline='\n') as f:
        f.write(f'{hashlib.sha256(glb).hexdigest()} {len(glb)} gittertuer_teile.glb\n')


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
