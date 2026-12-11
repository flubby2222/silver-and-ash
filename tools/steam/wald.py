"""Waldbaustein fuer Key-Art-Szenen: viele verschiedene Baumformen statt eines Kegelstapels (nur numpy, kein Blender).

Verwendung (in einer Blender-Szene):
    formen = wald.formen(rng)                                   # Bibliothek von Einheitsbaeumen (Hoehe 1)
    art = wald.arten_waehlen(rng, rauschen)                     # Tanne / breite Tanne / kahler Laubbaum / Totholz je Instanz
    tris, cols, ems = wald.instanzen(rng, formen, pos, hoehe, breite, art, rim_dir=(0, 1, 0.3), rim=0.25)
    -> mesh_from_tris(...)

Jede Form hat unregelmaessige Stufen (Hoehe, Radius, Drehung, Seitenzahl, Versatz, Luecken), kahle Laubbaeume
verzweigen rekursiv. Instanzen bekommen eigene Hoehe, Breite, Drehung und leichte Neigung. Die obersten Flaechen,
die vom Mond (Richtung rim_dir) beleuchtet sind, tragen eine schwache Emission: der Lichtsaum an den Kronen.
Farben als sRGB 0..255 je Dreieck.
"""
import numpy as np

TANNE, BREIT, LAUB, TOT = 0, 1, 2, 3


def _kegel(z0, z1, r, seiten, yaw, cx=0.0, cy=0.0):
    a = yaw + np.linspace(0, 2 * np.pi, seiten, endpoint=False)
    ring = np.stack([cx + r * np.cos(a), cy + r * np.sin(a), np.full(seiten, z0)], 1)
    top = np.array([cx, cy, z1])
    return np.array([[ring[j], ring[(j + 1) % seiten], top] for j in range(seiten)])


def _prisma(p0, p1, r0, r1, yaw=0.0):
    """Dreiseitiger, spitz zulaufender Ast von p0 nach p1."""
    d = np.asarray(p1, float) - np.asarray(p0, float)
    n = np.linalg.norm(d)
    if n < 1e-9:
        return np.zeros((0, 3, 3))
    d /= n
    h = np.array([1.0, 0, 0]) if abs(d[0]) < 0.9 else np.array([0, 1.0, 0])
    u = np.cross(d, h)
    u /= np.linalg.norm(u)
    v = np.cross(d, u)
    a = yaw + np.linspace(0, 2 * np.pi, 3, endpoint=False)
    ring0 = [np.asarray(p0) + r0 * (np.cos(t) * u + np.sin(t) * v) for t in a]
    ring1 = [np.asarray(p1) + r1 * (np.cos(t) * u + np.sin(t) * v) for t in a]
    tris = []
    for j in range(3):
        k = (j + 1) % 3
        tris.append([ring0[j], ring0[k], ring1[k]])
        tris.append([ring0[j], ring1[k], ring1[j]])
    return np.array(tris)


def _fichte(rng, breit=False):
    stufen = int(rng.integers(5, 8)) if not breit else int(rng.integers(4, 6))
    R = rng.uniform(0.11, 0.16) if not breit else rng.uniform(0.19, 0.26)
    gipfel = rng.uniform(0.82, 1.0)                                  # manche Spitzen sind abgebrochen
    teile = []
    cx0, cy0 = rng.normal(0, 0.012, 2)
    for i in range(stufen):
        t = i / max(stufen - 1, 1)
        z0 = 0.10 + 0.78 * t ** 0.9 * gipfel
        z1 = min(gipfel, z0 + rng.uniform(0.20, 0.34) * (1.15 - 0.5 * t))
        if i == stufen - 1:
            z1 = gipfel + (1.0 - gipfel) * 0.2
        if rng.uniform() < 0.12 and 0 < i < stufen - 1:               # Luecke in der Krone
            continue
        r = R * (1 - t) ** 0.85 * rng.uniform(0.75, 1.2) + 0.012
        teile.append(_kegel(z0, z1, r, int(rng.integers(5, 8)), rng.uniform(0, 6.28), cx0 + rng.normal(0, 0.012), cy0 + rng.normal(0, 0.012)))
    tris = np.concatenate(teile)
    return tris


def _laub(rng, tot=False):
    """Kahler Laubbaum: Stamm, dann 2-3 Aeste je Ebene, rekursiv."""
    teile = []

    def ast(p, d, laenge, r, tiefe):
        q = p + d * laenge
        teile.append(_prisma(p, q, r, r * 0.55, rng.uniform(0, 6)))
        if tiefe <= 0:
            return
        for _ in range(int(rng.integers(2, 4)) if not tot else 1 + int(rng.uniform() < 0.4)):
            w = rng.uniform(0.35, 0.8)
            az = rng.uniform(0, 2 * np.pi)
            s, c = np.sin(w), np.cos(w)
            e1 = np.cross(d, [1.0, 0, 0] if abs(d[0]) < 0.9 else [0, 1.0, 0])
            e1 /= np.linalg.norm(e1)
            e2 = np.cross(d, e1)
            nd = d * c + (e1 * np.cos(az) + e2 * np.sin(az)) * s
            nd = nd + np.array([0, 0, 0.18])                         # Aeste streben nach oben
            nd /= np.linalg.norm(nd)
            ast(q, nd, laenge * rng.uniform(0.62, 0.8), r * 0.62, tiefe - 1)

    stamm_h = rng.uniform(0.30, 0.42)
    teile.append(_prisma([0, 0, 0], [0, 0, stamm_h], 0.022, 0.016))
    kopf = np.array([0, 0, stamm_h])
    n = int(rng.integers(3, 5))
    for k in range(n):
        w = rng.uniform(0.25, 0.7)
        az = 2 * np.pi * k / n + rng.uniform(-0.5, 0.5)
        d = np.array([np.sin(w) * np.cos(az), np.sin(w) * np.sin(az), np.cos(w)])
        ast(kopf, d, rng.uniform(0.26, 0.4) * (0.5 if tot else 1.0), 0.013, 2 if not tot else 1)
    return np.concatenate([t for t in teile if len(t)])


def formen(rng, n_tanne=9, n_breit=5, n_laub=6, n_tot=3):
    """Bibliothek: Liste je Art von Dreiecks-Feldern (T, 3, 3) mit Hoehe 1 und Fuss bei z = 0."""
    return {
        TANNE: [_fichte(rng) for _ in range(n_tanne)],
        BREIT: [_fichte(rng, True) for _ in range(n_breit)],
        LAUB: [_laub(rng) for _ in range(n_laub)],
        TOT: [_laub(rng, True) for _ in range(n_tot)],
    }


def arten_waehlen(rng, r1, r2=None):
    """Art je Instanz. r1 in 0..1 (Rauschen der Lage): Bestaende gleicher Art; r2 optional fuer Totholz."""
    n = len(r1)
    u = np.clip(r1 + rng.normal(0, 0.16, n), 0, 1)
    art = np.full(n, TANNE)
    art[(u > 0.56) & (u <= 0.74)] = BREIT
    art[(u > 0.74)] = LAUB
    art[rng.uniform(0, 1, n) < 0.04] = TOT
    art[rng.uniform(0, 1, n) < 0.08] = TANNE                          # ueberall einzelne Tannen dazwischen
    return art


# sRGB-Grundfarben je Art (dunkel, kuehl; Laubbaeume braeunlicher)
FARBE = {TANNE: (16, 26, 25), BREIT: (15, 24, 24), LAUB: (24, 18, 22), TOT: (26, 20, 22)}


def instanzen(rng, formen_, pos, hoehe, breite, art, rim_dir=(0.0, 1.0, 0.3), rim=0.25, rim_farbe=(1.0, 0.26, 0.12), rim_maske=None, shade=None):
    """Setzt Instanzen. pos (N,3) Fusspunkte, hoehe/breite (N,) in Metern. Rueckgabe tris (M,3,3), cols (M,3), ems (M,3).
    rim_maske (N,) 0..1: wie stark der Lichtsaum je Baum (z. B. nur die vorderen Reihen)."""
    n = len(pos)
    rd = np.asarray(rim_dir, float)
    rd /= np.linalg.norm(rd)
    if shade is None:
        shade = rng.uniform(0.75, 1.25, n)
    if rim_maske is None:
        rim_maske = np.ones(n)
    T, C, E = [], [], []
    for a, bib in formen_.items():
        sel = np.nonzero(art == a)[0]
        if len(sel) == 0:
            continue
        pick = rng.integers(0, len(bib), len(sel))
        for fi, form in enumerate(bib):
            idx = sel[pick == fi]
            if len(idx) == 0:
                continue
            m = len(form)
            yaw = rng.uniform(0, 2 * np.pi, len(idx))
            cy_, sy_ = np.cos(yaw), np.sin(yaw)
            tilt = rng.normal(0, 0.035, (len(idx), 2))                # leichte Neigung
            v = form[None].copy() * np.ones((len(idx), 1, 1, 1))     # (k, m, 3, 3)
            x, y, z = v[..., 0], v[..., 1], v[..., 2]
            xr = x * cy_[:, None, None] - y * sy_[:, None, None]
            yr = x * sy_[:, None, None] + y * cy_[:, None, None]
            xr = xr * breite[idx][:, None, None] + tilt[:, 0, None, None] * z * hoehe[idx][:, None, None]
            yr = yr * breite[idx][:, None, None] + tilt[:, 1, None, None] * z * hoehe[idx][:, None, None]
            zr = z * hoehe[idx][:, None, None]
            w = np.stack([xr, yr, zr], -1) + pos[idx][:, None, None, :]
            T.append(w.reshape(-1, 3, 3))
            # Normalen der Einheitsform (vor Drehung) -> Lichtsaum fuer obere, dem Mond zugewandte Flaechen
            nrm = np.cross(form[:, 1] - form[:, 0], form[:, 2] - form[:, 0])
            nrm /= np.maximum(np.linalg.norm(nrm, axis=1, keepdims=True), 1e-9)
            zc = form[:, :, 2].mean(1)
            col0 = np.array(FARBE[a], float)
            hell = 0.9 + 0.35 * zc                                    # nach oben etwas heller
            cols = col0[None, None, :] * (shade[idx][:, None, None] * hell[None, :, None])
            C.append(cols.reshape(-1, 3))
            # Normale gedreht um yaw: nur x,y drehen
            nx = nrm[None, :, 0] * cy_[:, None] - nrm[None, :, 1] * sy_[:, None]
            ny = nrm[None, :, 0] * sy_[:, None] + nrm[None, :, 1] * cy_[:, None]
            nz = np.broadcast_to(nrm[None, :, 2], nx.shape)
            lit = np.clip(nx * rd[0] + ny * rd[1] + nz * rd[2], 0, 1)
            oben = np.clip((zc - 0.35) / 0.5, 0, 1)[None, :]
            em = (lit * oben) ** 0.8 * rim * rim_maske[idx][:, None]
            E.append((em[..., None] * np.asarray(rim_farbe)[None, None, :]).reshape(-1, 3))
    return np.concatenate(T), np.concatenate(C), np.concatenate(E)
