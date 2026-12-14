"""Bausteine fuer Ausruestung an Figuren: Riemen auf dem Koerper, Ueberwuerfe (Umhang, Revers, Taschenklappe), Dolch mit
Scheide, kleine Beutel. Entstanden am Jaeger (Runde 18, Issue #938), gedacht fuer jede weitere Figur.

Alle Punkte in Spielachsen (x rechts, y oben, z vorn; Meter). Netze sind `figur_bausteine.Netz` (oder gleich gebaut: `add`,
`grid`, `v`, `f`). Nur `auf_flaeche` und `objekt_aus_netz` brauchen Blender; der Rest ist reines numpy.

Ablauf (Beispiel: design/proben/grafik/jaeger-key-art/runde-18/jaeger18.py):
    baum, _ = TB.bvh_aus(koerper_objekte)                       # Strahltest gegen die fertige Figur (Blender-Welt)
    P, N = AB.auf_flaeche(baum, aussen, ziel)                   # Punkte von aussen auf die Oberflaeche legen
    P, N = AB.ueberbruecken(P, N, ...)                          # Mulden nicht nachzeichnen (Riemen liegt straff)
    P, N, luecke = AB.band_anlegen(baeume, P, N, breite)         # oder: Band auf ganzer Laenge auflegen (Shrinkwrap)
    AB.riemen(netz, P, N, breite=0.035, dicke=0.005)            # flaches Band mit Kanten, geschlossen
    teile = AB.dolch_mit_scheide(basis, achse, quer)            # dict Name -> Netz: scheide, beschlag, griff, parier
    ob = AB.objekt_aus_netz("sheath", netz, farbe)              # Blender-Objekt (Material mit Grundfarbe fuer die Zuordnung)
    P, N, n = AB.ausreisser_glaetten(P, N)                      # einzelne Fehltreffer zurueck in die Linie
    P, schub, wer, r = AB.band_frei_dreiecke(baeume, P, N, breite, dicke)   # Nachkontrolle mit den Riemendreiecken
"""
import math

import numpy as np

import figur_bausteine as FB


def _n(v):
    v = np.asarray(v, float)
    return v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-12)


# ---------------------------------------------------------------------------------------------------------------------------
# Auf die Oberflaeche legen
# ---------------------------------------------------------------------------------------------------------------------------


def auf_flaeche(baum, aussen, ziel, abstand=0.0):
    """Strahl je Punkt von `aussen` (n x 3) Richtung `ziel` (n x 3 oder 3); liefert (P, N): Treffer + N * abstand und die
    Flaechennormale (zum Strahl hin gedreht). Ohne Treffer: der Zielpunkt, Normale zurueck zum Startpunkt."""
    from mathutils import Vector
    A = np.asarray(aussen, float)
    Z = np.broadcast_to(np.asarray(ziel, float), A.shape)
    Ab, Zb = FB.spiel_zu_blender(A), FB.spiel_zu_blender(Z)
    P, N = np.zeros_like(A), np.zeros_like(A)
    for i in range(len(A)):
        d = Zb[i] - Ab[i]
        lang = float(np.linalg.norm(d))
        hit, nor, _, _ = baum.ray_cast(Vector(Ab[i]), Vector(d / max(lang, 1e-9)), lang * 1.5)
        if hit is None:
            P[i], N[i] = Z[i], _n(A[i] - Z[i])
            continue
        p = FB.blender_zu_spiel(np.array(tuple(hit)))
        n = FB.blender_zu_spiel(np.array(tuple(nor)))
        if np.dot(n, A[i] - Z[i]) < 0:
            n = -n
        P[i], N[i] = p, _n(n)
    return P + N * abstand, N


def abstand_halten(baum, P, N, mind, runden=3):
    """Schiebt Punkte (beliebige Form ... x 3), die naeher als `mind` an einer Flaeche von `baum` liegen oder darin stecken,
    entlang der naechsten Flaechennormale auf `mind` hinaus. N (gleiche Form) gibt die Aussenrichtung an, damit eine
    falsch gewickelte Flaeche nicht nach innen schiebt. Gegen Durchdringung zwischen den Strahlen (Ueberbruecken,
    Glaetten, duenne Teile wie Jabot oder Arm, die beim Auflegen nicht getroffen wurden).
    baum darf eine Liste sein: jedes Teil fuer sich, denn wo Teile ineinander stecken (Arm in der Schulter), liefert ein
    gemeinsamer Baum nur die aeussere Flaeche, und die innere sticht trotzdem durch."""
    from mathutils import Vector
    baeume = baum if isinstance(baum, (list, tuple)) else [baum]
    P = np.array(P, float)
    form = P.shape
    P, N = P.reshape(-1, 3), np.broadcast_to(np.asarray(N, float), form).reshape(-1, 3)
    for _ in range(runden):
        bewegt = False
        for b in baeume:
            Pb = FB.spiel_zu_blender(P)
            for i in range(len(P)):
                loc, nor, _, dist = b.find_nearest(Vector(Pb[i]), 0.25)
                if loc is None:
                    continue
                q = FB.blender_zu_spiel(np.array(tuple(loc)))
                n = _n(FB.blender_zu_spiel(np.array(tuple(nor))))
                if n @ N[i] < 0:
                    n = -n
                d = (P[i] - q) @ n
                if d < mind:
                    P[i] = P[i] + n * (mind - d)
                    bewegt = True
        if not bewegt:
            break
    return P.reshape(form)


def band_frei(baum, P, N, breite, mind, geschlossen=False):
    """Wie abstand_halten, aber fuer ein Band entlang P: geprueft werden Mitte und beide Kanten; die Mitte wandert um
    den groessten noetigen Schub entlang N. Liefert die neuen Mittelpunkte."""
    P, N = np.asarray(P, float), _n(N)
    T = np.roll(P, -1, 0) - np.roll(P, 1, 0) if geschlossen else np.gradient(P, axis=0)
    S = _n(np.cross(N, _n(T)))
    schub = np.zeros(len(P))
    for k in (-0.5, 0.0, 0.5):
        Q = P + S * (k * breite)
        Q2 = abstand_halten(baum, Q, N, mind)
        schub = np.maximum(schub, np.einsum("ij,ij->i", Q2 - Q, N))
    return P + N * schub[:, None]


def ausreisser_glaetten(P, N, grenze=0.010, runden=4, geschlossen=True):
    """Einzelne Bandpunkte, die beim Auflegen seitlich etwas Fremdes trafen (Jabot, eine Kante) und um Zentimeter aus der
    Linie springen (Jaeger Runde 20: ein Punkt 8 cm zur Brustmitte): Punkte weiter als `grenze` von der Mitte ihrer
    Nachbarn kommen auf diese Mitte, ihre Normale auf das Mittel der Nachbarn. Liefert (P, N, Zahl geglaetteter Punkte).
    Bei offenem Band (geschlossen=False) bleiben die Endpunkte stehen."""
    P, N = np.array(P, float), _n(np.array(N, float))
    zahl = 0
    for _ in range(runden):
        M = 0.5 * (np.roll(P, 1, 0) + np.roll(P, -1, 0))
        weg = np.linalg.norm(P - M, axis=1) > grenze
        if not geschlossen:
            weg[0] = weg[-1] = False
        if not weg.any():
            break
        zahl += int(weg.sum())
        P[weg] = M[weg]
        N[weg] = _n(np.roll(N, 1, 0) + np.roll(N, -1, 0))[weg]
    return P, N, zahl


def band_frei_dreiecke(baeume, P, N, breite, dicke, geschlossen=True, schritt=0.0015, runden=20):
    """Nachkontrolle eines Riemens mit den Dreiecken selbst (braucht Blender): Zwischen zwei Punkten kann die Bandkante
    eine Woelbung schneiden (Brust unter einer Pelerinenkante), obwohl jede Ecke Luft hat. Der Riemen wird je Runde mit
    `riemen` gebaut; Punkte, deren Bandstueck einen der `baeume` (Liste (Name, BVHTree in Blender-Achsen)) schneidet,
    wandern samt Nachbarn um `schritt` entlang N. Liefert (P, Schub je Punkt, {Punkt: Name des letzten Treffers},
    Zahl der Runden). Entstanden am Bandelier des Jaegers (Runde 20, Issue #938)."""
    from mathutils.bvhtree import BVHTree
    P, N = np.array(P, float), _n(np.array(N, float))
    schub = np.zeros(len(P))
    wer = {}
    r = 0
    for r in range(runden):
        n = FB.Netz()
        riemen(n, P, N, breite=breite, dicke=dicke, geschlossen=geschlossen)
        bt = BVHTree.FromPolygons([tuple(q) for q in FB.spiel_zu_blender(np.array(n.v))], n.f)
        treffer = set()
        for name, b in baeume:
            for fi, _ in bt.overlap(b):
                for vi in n.f[fi]:
                    treffer.add(vi // 4)
                    wer[vi // 4] = name
        if not treffer:
            break
        k = np.array(sorted(treffer))
        k = np.unique(np.concatenate([k, (k + 1) % len(P), (k - 1) % len(P)]))
        P[k] += N[k] * schritt
        schub[k] += schritt
    return P, schub, wer, r


def flaeche_frei(baum, P, N, mind):
    """Wie abstand_halten fuer ein Gitter (Zeilen x Spalten x 3), aber auch zwischen den Ecken geprueft: das Gitter wird
    doppelt so fein abgetastet, und jede Ecke wandert um den groessten Schub ihrer Umgebung. Sonst schneiden die Kanten
    eines groben Tuchs durch eine gewoelbte Schulter, obwohl alle Ecken frei liegen."""
    P, N = np.asarray(P, float), _n(N)
    nr, nc = P.shape[:2]

    def fein(A):
        F = np.zeros((2 * nr - 1, 2 * nc - 1, 3))
        F[::2, ::2] = A
        F[1::2, ::2] = 0.5 * (A[:-1] + A[1:])
        F[:, 1::2] = 0.5 * (F[:, :-1:2] + F[:, 2::2])
        return F
    Pf, Nf = fein(P), _n(fein(N))
    s = np.einsum("ijk,ijk->ij", abstand_halten(baum, Pf, Nf, mind) - Pf, Nf)
    sm = np.zeros((nr, nc))
    for i in range(nr):
        for j in range(nc):
            sm[i, j] = s[max(0, 2 * i - 1):2 * i + 2, max(0, 2 * j - 1):2 * j + 2].max()
    return P + N * sm[..., None]


def band_anlegen(baum, P, N, breite, luft=0.003, geschlossen=False, runden=3, rampe=2, hoch=0.08, quer=5):
    """Legt ein Band (Riemen) wie ein Shrinkwrap mit festem Versatz auf die Oberflaeche darunter: je Punkt und je
    Querposition (quer Proben ueber die Breite) ein Strahl von aussen (P + N * hoch) entlang -N; die Unterseite kommt auf
    den hoechsten Treffer + luft. So liegt das Band auf ganzer Laenge auf und keine Kante steckt in einer Woelbung.
    Danach wird N zur gemittelten Flaechennormale gekippt (das Band legt sich quer an) und die Hoehe nur nach oben
    geglaettet (rampe Durchgaenge): an einer Stufe (Pelerinenkante) entsteht eine kurze Rampe statt eines Knicks.
    baum: BVH oder Liste davon (Blender-Welt); nur Teile, auf denen das Band liegen darf (nicht Haar, nicht ein Arm,
    der davor haengt). Braucht Blender. Liefert (P, N, luecke): luecke je Punkt = Abstand der Unterseite zur Flaeche in
    der Bandmitte (m), nan ohne Treffer.
    Warum Strahlen statt find_nearest: an duennen, offenen Flaechen (Pelerine, Revers) dreht die naechste Normale um,
    abstand_halten meldet dann "innen" und schiebt Zentimeter weit (Runde 19, Issue #938)."""
    from mathutils import Vector
    baeume = baum if isinstance(baum, (list, tuple)) else [baum]
    P, N = np.array(P, float), _n(np.array(N, float))
    ks = np.linspace(-0.5, 0.5, quer)

    def tangente(P):
        return _n(np.roll(P, -1, 0) - np.roll(P, 1, 0) if geschlossen else np.gradient(P, axis=0))

    def glatt(A):
        B = A.copy()
        if geschlossen:
            B = 0.25 * np.roll(A, 1, 0) + 0.5 * A + 0.25 * np.roll(A, -1, 0)
        else:
            B[1:-1] = 0.25 * A[:-2] + 0.5 * A[1:-1] + 0.25 * A[2:]
        return B

    def proben(P, N, S):
        H = np.full((len(P), len(ks)), np.nan)
        NN = np.zeros((len(P), 3))
        for i in range(len(P)):
            for j, k in enumerate(ks):
                o = P[i] + S[i] * (k * breite) + N[i] * hoch
                ob, db = Vector(FB.spiel_zu_blender(o)), Vector(FB.spiel_zu_blender(-N[i]))
                best = None
                for b in baeume:
                    hit, nor, _, dist = b.ray_cast(ob, db, 2.0 * hoch + 0.05)
                    if hit is not None and (best is None or dist < best[1]):
                        best = (nor, dist)
                if best is None:
                    continue
                H[i, j] = hoch - best[1]
                n = FB.blender_zu_spiel(np.array(tuple(best[0])))
                NN[i] += n if n @ N[i] > 0 else -n
        return H, NN

    for r in range(runden + 1):
        T = tangente(P)
        N = _n(N - T * np.einsum("ij,ij->i", N, T)[:, None])
        S = _n(np.cross(N, T))
        H, NN = proben(P, N, S)
        t = np.nanmax(np.where(np.isnan(H), -np.inf, H), axis=1)
        t = np.where(np.isfinite(t), t + luft, 0.0)
        for _ in range(rampe):
            t = np.maximum(t, glatt(t))
        P = P + N * t[:, None]
        if r == runden:
            break
        ok = np.linalg.norm(NN, axis=1) > 0
        Nn = N.copy()
        Nn[ok] = _n(0.5 * N[ok] + 0.5 * _n(NN[ok]))
        N = _n(glatt(glatt(Nn)))
    T = tangente(P)
    S = _n(np.cross(N, T))
    H, _ = proben(P, N, S)
    mitte = H[:, len(ks) // 2]
    return P, N, np.where(np.isnan(mitte), np.nan, -mitte)


def ueberbruecken(P, N, mitte, achse=None, fenster=2):
    """Ein Riemen oder Tuch liegt straff: Mulden (Achsel, Brustbein) werden nicht nachgezeichnet. Je Punkt wird der
    Abstand zu `mitte` (Punkt) bzw. zur Linie durch `mitte` entlang `achse` auf das Maximum seiner Nachbarn
    (+- fenster) angehoben. P, N: (n x 3) entlang eines Pfades oder (Zeilen x Spalten x 3) eines Gitters (dann je Zeile)."""
    P = np.array(P, float)
    form = P.shape
    P2 = P.reshape(-1, form[-2], 3) if P.ndim == 3 else P[None]
    mitte = np.asarray(mitte, float)
    for row in P2:
        d = row - mitte
        if achse is not None:
            a = _n(achse)
            d = d - np.outer(d @ a, a)
        r = np.linalg.norm(d, axis=1)
        rm = np.array([r[max(0, i - fenster):i + fenster + 1].max() for i in range(len(r))])
        row += _n(d) * (rm - r)[:, None]
    return P2.reshape(form), N


def glaetten(P, schritte=2):
    """Pfad (n x 3) oder Gitter (r x c x 3) entlang der letzten Achse glaetten, Enden bleiben."""
    P = np.array(P, float)
    for _ in range(schritte):
        Q = P.copy()
        Q[..., 1:-1, :] = 0.25 * P[..., :-2, :] + 0.5 * P[..., 1:-1, :] + 0.25 * P[..., 2:, :]
        P = Q
    return P


# ---------------------------------------------------------------------------------------------------------------------------
# Riemen, Ueberwurf, Beutel
# ---------------------------------------------------------------------------------------------------------------------------


def riemen(netz, P, N, breite=0.035, dicke=0.005, geschlossen=False):
    """Flaches Band (Rechteckquerschnitt) entlang P, das mit der Unterseite auf der Flaeche (Normale N) liegt.
    geschlossen=True: Ring (z. B. Schlaufe um den Guertel). Kappen an offenen Enden."""
    P, N = np.asarray(P, float), _n(N)
    T = np.gradient(P, axis=0)
    if geschlossen:
        T = np.roll(P, -1, 0) - np.roll(P, 1, 0)
    S = _n(np.cross(N, _n(T)))
    h = 0.5 * breite
    rows = [[p - s * h, p + s * h, p + s * h + n * dicke, p - s * h + n * dicke] for p, n, s in zip(P, N, S)]
    netz.grid(rows, wrap=True, wrapr=geschlossen, cap0=not geschlossen, cap1=not geschlossen)


def ueberwurf(netz, P, N, dicke=0.006, saum_dicke=None):
    """Tuch als geschlossener flacher Koerper aus einem Gitter von Flaechenpunkten P (Zeilen x Spalten x 3, schon mit
    Abstand zum Koerper) und Normalen N: Unterseite P, Oberseite P + N * dicke, Raender verbunden.
    saum_dicke: Dicke der letzten Zeile (dicker Saum liest sich im Nebel als Kante)."""
    P, N = np.asarray(P, float), _n(N)
    nr, nc = P.shape[:2]
    d = np.full(nr, dicke)
    if saum_dicke:
        d[-1] = saum_dicke
    O = P + N * d[:, None, None]
    unten = [[netz.add(p) for p in row] for row in P]
    oben = [[netz.add(p) for p in row] for row in O]
    for r in range(nr - 1):
        for c in range(nc - 1):
            netz.f.append((oben[r][c], oben[r][c + 1], oben[r + 1][c + 1], oben[r + 1][c]))
            netz.f.append((unten[r][c], unten[r + 1][c], unten[r + 1][c + 1], unten[r][c + 1]))
    rand = [(r, 0) for r in range(nr)] + [(nr - 1, c) for c in range(1, nc)] + \
           [(r, nc - 1) for r in range(nr - 2, -1, -1)] + [(0, c) for c in range(nc - 2, 0, -1)]
    for k in range(len(rand)):
        a, b = rand[k], rand[(k + 1) % len(rand)]
        netz.f.append((unten[a[0]][a[1]], unten[b[0]][b[1]], oben[b[0]][b[1]], oben[a[0]][a[1]]))


def beutel(netz, c, aussen, oben, breite=0.08, hoehe=0.07, tiefe=0.035, klappe=0.035):
    """Kleiner Beutel (Pulver, Kugeln) als Quader mit vorstehender Klappe. aussen = vom Koerper weg, oben = nach oben."""
    a, o = _n(aussen), _n(oben)
    q = _n(np.cross(o, a))
    c = np.asarray(c, float)
    FB.quader(netz, c, q * 0.5 * breite, o * 0.5 * hoehe, a * 0.5 * tiefe)
    k = c + o * (0.5 * hoehe - 0.5 * klappe + 0.002) + a * (0.5 * tiefe + 0.002)
    FB.quader(netz, k, q * (0.5 * breite + 0.003), o * 0.5 * klappe, a * 0.003)


# ---------------------------------------------------------------------------------------------------------------------------
# Klinge, Griff, Scheide
# ---------------------------------------------------------------------------------------------------------------------------


def _profil(netz, mitte, achse, quer, halbe, n_seiten=8, phase=None):
    """Ring um `mitte` senkrecht zu `achse`; halbe = (halbe Breite entlang quer, halbe Dicke) -> Liste von Punkten."""
    a, q = _n(achse), _n(quer)
    d = _n(np.cross(a, q))
    ph = math.pi / n_seiten if phase is None else phase
    return [np.asarray(mitte, float) + q * halbe[0] * math.cos(ph + 2 * math.pi * k / n_seiten)
            + d * halbe[1] * math.sin(ph + 2 * math.pi * k / n_seiten) for k in range(n_seiten)]


def strang(netz, punkte, achse, quer, halbe, n_seiten=8, kappen=True):
    """Prisma mit veraenderlichem Querschnitt: punkte (Mittelpunkte) und halbe [(breit, dick), ...] je Ring."""
    rows = [_profil(netz, p, achse, quer, h, n_seiten) for p, h in zip(punkte, halbe)]
    netz.grid(rows, wrap=True, cap0=kappen, cap1=kappen)


def dolch_mit_scheide(basis, achse, quer, klinge=0.23, griff=0.085, parier=0.085, scheide_breite=0.040,
                      scheide_dicke=0.017, knauf=0.020, blank=0.0, schlaufen=(), schlaufe_breite=0.016,
                      schlaufe_dicke=0.0035):
    """Dolch in seiner Scheide. basis = Mitte der Parierstange, achse = Richtung zur Spitze, quer = Breite der Klinge
    (flach auf dem Ruecken: quer liegt in der Flaeche, die Dicke zeigt vom Koerper weg). blank = wie weit die Klinge
    aus der Scheide gezogen ist (0 = ganz drin).
    Liefert dict: scheide (Leder, verjuengt, mit Spitze), beschlag (Mundblech und Ortband, Eisen), griff (Holz/Leder,
    achtkantig, in der Mitte dicker), parier (Parierstange mit Endknoepfen und Knauf, Eisen), schlaufen (Lederringe um
    die Scheide an den relativen Stellen `schlaufen`, 0 = Mundblech, 1 = Spitze; leer, wenn keine verlangt)."""
    a, q = _n(achse), _n(quer)
    b = np.asarray(basis, float)
    t = {k: FB.Netz() for k in ("scheide", "beschlag", "griff", "parier")}
    # Scheide: flacher Linsenquerschnitt, zur Spitze schmaler, Spitze rund zulaufend
    L = klinge + 0.012
    s0 = 0.004 + blank
    ss = np.array([0.0, 0.06, 0.25, 0.55, 0.80, 0.92, 1.0])
    breit = scheide_breite * np.array([1.0, 0.97, 0.88, 0.72, 0.56, 0.42, 0.12])
    dick = scheide_dicke * np.array([1.0, 1.0, 0.92, 0.82, 0.72, 0.62, 0.25])
    pts = [b + a * (s0 + s * (L - blank)) for s in ss]
    strang(t["scheide"], pts, a, q, [(0.5 * w, 0.5 * d) for w, d in zip(breit, dick)], n_seiten=8)
    # Mundblech (Oeffnung) und Ortband (Spitze): kurze Eisenringe etwas groesser als die Scheide
    def ring(s_von, s_bis, k_von, k_bis, zu=False):
        p = [b + a * (s0 + s * (L - blank)) for s in (s_von, s_bis)]
        w = [np.interp(s, ss, breit) for s in (s_von, s_bis)]
        d = [np.interp(s, ss, dick) for s in (s_von, s_bis)]
        strang(t["beschlag"], p, a, q, [(0.5 * w[0] * k_von, 0.5 * d[0] * k_von), (0.5 * w[1] * k_bis, 0.5 * d[1] * k_bis)],
               n_seiten=8)
    ring(-0.01, 0.10, 1.12, 1.12)
    ring(0.80, 1.005, 1.10, 1.25)
    # Griff: achtkantig, Mitte dicker; dahinter der Knauf
    gp = [b - a * s for s in (0.006, 0.03, 0.055, griff)]
    strang(t["griff"], gp, a, q, [(0.010, 0.009), (0.0125, 0.0115), (0.0125, 0.0115), (0.0105, 0.0095)])
    kn = b - a * (griff + 0.5 * knauf)
    strang(t["parier"], [kn - a * 0.5 * knauf, kn - a * 0.15 * knauf, kn + a * 0.25 * knauf, kn + a * 0.5 * knauf], a, q,
           [(0.006, 0.006), (0.5 * knauf, 0.45 * knauf), (0.5 * knauf, 0.45 * knauf), (0.008, 0.008)])
    # Parierstange quer zur Klinge (entlang quer), mit leicht verdickten Enden
    h = 0.5 * parier
    pq = [b - q * h, b - q * (h - 0.010), b + q * (h - 0.010), b + q * h]
    strang(t["parier"], pq, q, a, [(0.0075, 0.0075), (0.0055, 0.006), (0.0055, 0.006), (0.0075, 0.0075)], n_seiten=6)
    t["schlaufen"] = FB.Netz()
    for sr in schlaufen:
        m = b + a * (s0 + sr * (L - blank))
        schlaufe_um(t["schlaufen"], m, a, q, 0.5 * np.interp(sr, ss, breit) + 0.0015,
                    0.5 * np.interp(sr, ss, dick) + 0.0015, schlaufe_breite, schlaufe_dicke)
    return t


def schlaufe_um(netz, mitte, achse, quer, halb_b, halb_d, breite=0.016, dicke=0.0035, n=10):
    """Geschlossener Lederring um einen Stab, eine Scheide oder einen Griff: elliptischer Querschnitt mit den Halbachsen
    halb_b (entlang quer) und halb_d (senkrecht dazu), Bandbreite entlang der Achse."""
    a, q = _n(achse), _n(quer)
    d = np.cross(a, q)
    th = np.linspace(0, 2 * math.pi, n, endpoint=False)
    P = np.asarray(mitte, float) + np.cos(th)[:, None] * q * halb_b + np.sin(th)[:, None] * d * halb_d
    N = _n(np.cos(th)[:, None] * q / max(halb_b, 1e-6) + np.sin(th)[:, None] * d / max(halb_d, 1e-6))
    riemen(netz, P, N, breite=breite, dicke=dicke, geschlossen=True)


def objekt_aus_netz(name, netz, farbe=(0.2, 0.2, 0.2), sammlung=None, glatt=False):
    """Blender-Objekt aus einem Netz in Spielachsen; ein Material mit Grundfarbe `farbe` (linear), damit Skripte, die
    Teile ueber Materialfarben zuordnen, damit arbeiten koennen."""
    import bpy
    V = FB.spiel_zu_blender(np.array(netz.v))
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(p) for p in V], [], [tuple(f) for f in netz.f])
    me.validate()
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)       # Wicklung nach aussen, egal wie das Netz gebaut wurde
    bm.to_mesh(me)
    bm.free()
    me.update()
    for p in me.polygons:
        p.use_smooth = glatt
    mat = bpy.data.materials.new(name + "_mat")
    mat.use_nodes = True
    mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*farbe, 1.0)
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    (sammlung or bpy.context.scene.collection).objects.link(ob)
    return ob
