"""Distanzfeld -> geschlossenes Netz (Surface Nets), ohne Blender lauffaehig (nur numpy).

Gedacht fuer organische Formen (Koerper, Kopf, Haende, Stiefel), die aus vielen weich verschmolzenen Grundformen
entstehen: Die Formen werden als vorzeichenbehaftete Abstandsfunktionen (SDF) beschrieben, mit `smin` weich
vereinigt und hier zu einem einzigen, zusammenhaengenden Netz aus Vierecken gemacht.

    verts, quads = mesh_sdf(fn, lo, hi, h)

fn(P) bekommt ein (N, 3)-Array von Punkten und gibt (N,) Abstaende zurueck (negativ = innen).
Ausgewertet wird nur in einem Band um die Oberflaeche (grobe Bloecke zuerst), danach werden die Ecken
auf die Flaeche zurueckgezogen (Gradient per Differenzen).

Bausteine: ellipsoid, round_cone, round_box, limb (Roehre mit Radius r(t, theta)), smin, smax, Frames.
Erstellt fuer den Jaeger der Key-Art (Issue #938, Runde 10).
"""
import math

import numpy as np


# --------------------------------------------------------------------------------------------------------------------
# Grundformen
# --------------------------------------------------------------------------------------------------------------------
def nrm(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def frame(u, ref):
    """Orthonormales Dreibein: u (Achse), n (moeglichst ref), b = u x n."""
    u = nrm(u)
    ref = np.asarray(ref, float)
    n = ref - u * np.dot(ref, u)
    if np.linalg.norm(n) < 1e-6:
        n = np.array([1.0, 0, 0]) - u * u[0]
    n = nrm(n)
    b = np.cross(u, n)
    return u, n, b


def rot_cols(x, y, z):
    """Matrix mit den Spalten x, y, z (lokal -> welt)."""
    return np.stack([nrm(x), nrm(y), nrm(z)], axis=1)


def smin(a, b, k):
    if k <= 0:
        return np.minimum(a, b)
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0.0, 1.0)
    return b * (1 - h) + a * h - k * h * (1 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def ellipsoid(P, c, r, R=None):
    q = P - np.asarray(c, float)
    if R is not None:
        q = q @ R                      # welt -> lokal (R hat lokale Achsen als Spalten)
    r = np.asarray(r, float)
    k0 = np.linalg.norm(q / r, axis=1)
    k1 = np.linalg.norm(q / (r * r), axis=1)
    return k0 * (k0 - 1.0) / np.maximum(k1, 1e-9)


def sphere(P, c, r):
    return np.linalg.norm(P - np.asarray(c, float), axis=1) - r


def round_cone(P, a, b, r1, r2):
    """Kegelstumpf mit Kugelkappen (Inigo Quilez)."""
    a = np.asarray(a, float)
    b = np.asarray(b, float)
    ba = b - a
    l2 = float(ba @ ba)
    rr = r1 - r2
    a2 = l2 - rr * rr
    il2 = 1.0 / l2
    pa = P - a
    y = pa @ ba
    z = y - l2
    xv = pa * l2 - np.outer(y, ba)
    x2 = np.einsum("ij,ij->i", xv, xv)
    y2 = y * y * l2
    z2 = z * z * l2
    k = math.copysign(1.0, rr) * rr * rr * x2
    d3 = (np.sqrt(np.maximum(x2 * a2 * il2, 0)) + y * rr) * il2 - r1
    d1 = np.sqrt(x2 + z2) * il2 - r2
    d2 = np.sqrt(x2 + y2) * il2 - r1
    out = np.where(np.sign(z) * a2 * z2 > k, d1, np.where(np.sign(y) * a2 * y2 < k, d2, d3))
    return out


def round_box(P, c, half, R=None, rad=0.0):
    q = P - np.asarray(c, float)
    if R is not None:
        q = q @ R
    d = np.abs(q) - (np.asarray(half, float) - rad)
    out = np.linalg.norm(np.maximum(d, 0.0), axis=1) + np.minimum(np.max(d, axis=1), 0.0)
    return out - rad


def seg_local(P, A, B, nref):
    """Lage von P zu einer Strecke A->B: t (0..1 ungeklemmt), s (Meter), Radialvektor-Laenge, Winkel theta
    (0 = Richtung n, 90 Grad = Richtung b) und Radialvektor."""
    A = np.asarray(A, float)
    B = np.asarray(B, float)
    L = float(np.linalg.norm(B - A))
    u, n, b = frame(B - A, nref)
    q = P - A
    s = q @ u
    t = s / L
    tc = np.clip(t, 0.0, 1.0)
    rv = q - np.outer(tc * L, u)
    x = rv @ n
    y = rv @ b
    return dict(t=t, tc=tc, s=s, L=L, x=x, y=y, theta=np.arctan2(y, x), dist=np.linalg.norm(rv, axis=1), u=u, n=n, b=b)


def limb(P, A, B, nref, R):
    """Roehre A->B mit Radius R(t, theta) (theta = 0 in Richtung nref). Liefert (d, lokale Daten)."""
    g = seg_local(P, A, B, nref)
    r = R(g["tc"], g["theta"])
    return g["dist"] - r, g


def gauss(x, c, w):
    return np.exp(-((x - c) / w) ** 2)


def ang_gauss(th, c, w):
    d = (th - c + np.pi) % (2 * np.pi) - np.pi
    return np.exp(-(d / w) ** 2)


# --------------------------------------------------------------------------------------------------------------------
# Netz
# --------------------------------------------------------------------------------------------------------------------
def _grad(fn, V, eps):
    e = np.eye(3) * eps
    g = np.empty_like(V)
    for i in range(3):
        g[:, i] = fn(V + e[i]) - fn(V - e[i])
    return g / (2 * eps)


def mesh_sdf(fn, lo, hi, h, block=8, chunk=250000, project=2, verbose=False):
    lo = np.asarray(lo, float)
    hi = np.asarray(hi, float)
    nb = np.maximum(1, np.ceil((hi - lo) / (h * block)).astype(int))
    n = nb * block + 1
    # 1) grobe Werte in den Blockmitten
    bi = np.stack(np.meshgrid(*[np.arange(k) for k in nb], indexing="ij"), axis=-1).reshape(-1, 3)
    centers = lo + (bi + 0.5) * block * h
    dc = np.concatenate([fn(centers[i:i + chunk]) for i in range(0, len(centers), chunk)])
    half = 0.5 * block * h * math.sqrt(3)
    near = np.abs(dc) < 2.2 * half + h
    F = np.empty(tuple(n), np.float32)
    dcg = dc.reshape(tuple(nb)).astype(np.float32)
    F[:-1, :-1, :-1] = np.repeat(np.repeat(np.repeat(dcg, block, 0), block, 1), block, 2)
    F[-1, :, :] = F[-2, :, :]
    F[:, -1, :] = F[:, -2, :]
    F[:, :, -1] = F[:, :, -2]
    # 2) genaue Werte im Band
    off = np.stack(np.meshgrid(*[np.arange(block + 1)] * 3, indexing="ij"), axis=-1).reshape(-1, 3)
    nbi = bi[near]
    per = len(off)
    step = max(1, chunk // per)
    for i in range(0, len(nbi), step):
        blk = nbi[i:i + step]
        idx = (blk[:, None, :] * block + off[None, :, :]).reshape(-1, 3)
        d = fn(lo + idx * h)
        F[idx[:, 0], idx[:, 1], idx[:, 2]] = d
    if verbose:
        print("SDF Gitter", tuple(n), "Bloecke nah", int(near.sum()), "von", len(bi))
    # 3) Surface Nets (duenn besetzt)
    neg = F < 0
    nx, ny, nz = F.shape
    cell_ids = []
    cell_pos = []
    quads = []
    quad_flip = []
    for ax in range(3):
        sl_lo = [slice(None)] * 3
        sl_hi = [slice(None)] * 3
        sl_lo[ax] = slice(0, -1)
        sl_hi[ax] = slice(1, None)
        cr = neg[tuple(sl_lo)] != neg[tuple(sl_hi)]
        ii = np.nonzero(cr)
        I = np.stack(ii, axis=1)
        f0 = F[tuple(sl_lo)][ii]
        f1 = F[tuple(sl_hi)][ii]
        t = f0 / (f0 - f1)
        pos = I.astype(np.float64)
        pos[:, ax] += t
        o1, o2 = [a for a in range(3) if a != ax]
        # angrenzende Zellen
        for d1 in (0, 1):
            for d2 in (0, 1):
                c = I.copy()
                c[:, o1] -= 1 - d1
                c[:, o2] -= 1 - d2
                ok = (c[:, o1] >= 0) & (c[:, o2] >= 0) & (c[:, o1] < F.shape[o1] - 1) & (c[:, o2] < F.shape[o2] - 1) & (c[:, ax] < F.shape[ax] - 1)
                cid = (c[:, 0] * (ny - 1) + c[:, 1]) * (nz - 1) + c[:, 2]
                cell_ids.append(cid[ok])
                cell_pos.append(pos[ok])
        # Vierecke um innere Kanten
        ok = (I[:, o1] >= 1) & (I[:, o2] >= 1) & (I[:, o1] <= F.shape[o1] - 2) & (I[:, o2] <= F.shape[o2] - 2)
        J = I[ok]
        q = []
        for d1, d2 in ((0, 0), (1, 0), (1, 1), (0, 1)):
            c = J.copy()
            c[:, o1] -= 1 - d1
            c[:, o2] -= 1 - d2
            q.append((c[:, 0] * (ny - 1) + c[:, 1]) * (nz - 1) + c[:, 2])
        q = np.stack(q, axis=1)
        low_in = neg[tuple(sl_lo)][ii][ok]
        # Reihenfolge (o1, o2) ergibt Normale +ax nur, wenn (o1, o2, ax) zyklisch ist; aussen liegt +ax, wenn der
        # untere Punkt innen ist
        cyc = (o1, o2, ax) in ((0, 1, 2), (1, 2, 0), (2, 0, 1))
        flip = ~low_in if cyc else low_in
        quads.append(q)
        quad_flip.append(flip)
    cid = np.concatenate(cell_ids)
    cpos = np.concatenate(cell_pos)
    uniq, inv = np.unique(cid, return_inverse=True)
    cnt = np.bincount(inv)
    V = np.stack([np.bincount(inv, cpos[:, k]) / cnt for k in range(3)], axis=1)
    V = lo + V * h
    Q = np.concatenate(quads)
    fl = np.concatenate(quad_flip)
    Q = np.searchsorted(uniq, Q)
    Q[fl] = Q[fl][:, ::-1]
    # 4) Ecken auf die Flaeche ziehen
    for _ in range(project):
        d = np.concatenate([fn(V[i:i + chunk]) for i in range(0, len(V), chunk)])
        g = np.concatenate([_grad(fn, V[i:i + chunk], h * 0.5) for i in range(0, len(V), chunk)])
        gl2 = np.maximum(np.einsum("ij,ij->i", g, g), 1e-9)
        stp = -(d / gl2)[:, None] * g
        sl = np.linalg.norm(stp, axis=1)
        stp *= (np.minimum(sl, h * 0.75) / np.maximum(sl, 1e-12))[:, None]
        V = V + stp
    if verbose:
        print("SDF Netz", len(V), "Ecken", len(Q), "Vierecke")
    return V, Q
