
# ---------------------------------------------------------------- Diagnose Teil 2: gesetzte Ketten, unabhaengige Achsen (PCA), 3D- und Bildwinkel
W = OUT / 'tmp'
ff = 'arial.ttf'
txt = lambda t, y, x=10, sz=22, col='white': f"drawtext=fontfile={ff}:text='{t}':x={x}:y={y}:fontsize={sz}:fontcolor={col}:box=1:boxcolor=black@0.6"


def run(cmd):
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y'] + cmd, check=True, cwd=str(W))


def swing_curve(s):
    s = min(max(s, 0.0), 1.0)
    if s < 0.25:
        return 1 - (1 - s / 0.25) ** 3
    if s < 0.40:
        return 1 + 0.06 * math.sin(math.pi * (s - 0.25) / 0.15)
    b = (s - 0.40) / 0.60
    return 1 - b * b * (3 - 2 * b) - (0.04 * math.sin(math.pi * (b - 0.55) / 0.45) if b > 0.55 else 0.0)


# Rueckring und Mundring der Manschette (Dateiraum): Mittelpunkt und Normale
t_c = (Pc0 - cc) @ ca_
Qb = Pc0[np.argsort(t_c)[:12]]; cb = Qb.mean(0); nb = np.linalg.svd(Qb - cb)[2][-1]
if nb @ ca_ < 0: nb = -nb
Qm = Pc0[np.argsort(-t_c)[:7]]; cm = Qm.mean(0); nm = np.linalg.svd(Qm - cm)[2][-1]
if nm @ ca_ < 0: nm = -nm
print('DIAG Manschette: Rueckring-Normale zu Mundring-Normale %.1f Grad; Rueckring-Normale zu ACHSE0 (Sehne hinten-Mund, bisher benutzt) %.1f Grad; zu PCA-Achse %.1f' % (gr(nb, nm), gr(nb, ACHSE0), gr(nb, ca_)))
print('DIAG Rueckring Mittelpunkt', np.round(cb, 3), 'Mundring Mittelpunkt', np.round(cm, 3), 'Sehne Rueckring->Mundring zu Rueckring-Normale %.1f Grad' % gr(nrm(cm - cb), nb))


def varianten():
    """Unterarm-Netze (Dateiraum): 'R8' wie Runde 8; 'C' ausgerichtet an Normale und Mittelpunkt des Manschetten-Rueckrings."""
    v = {'R8': Pa0.copy()}
    RSc = zeile(DFA0, -nb)
    P = (Pa0_alt - PIV0) @ RSc + PIV0
    near = P[_nah].mean(0)
    P = P + (cb + nb * 0.038 - near)
    v['C'] = P
    return v


VAR = varianten()


def posiere(art, p, var='R8'):
    """Setzt alle Netze; art 'k' Klinge (p = Bahnzeile), 'a' Axt (p = t). Liefert Pose, Handachse und Handpunkte (Kameraraum)."""
    if art == 'k':
        M = Sl[p]
        for o, v in F.items():
            setze(o, v @ X[p][:3, :3] + X[p][3, :3]); o.hide_render = False
        for o in AX: o.hide_render = True
        hand_ax = nrm(handachse @ X[p][:3, :3])
    else:
        M = ah.griff(p, 0.0) @ ah._t(SHIFT)
        for o in F: o.hide_render = True
        Mx = AXT_IM_AERMEL @ M
        for o, P0 in AX.items():
            setze(o, P0 @ Mx[:3, :3] + Mx[3, :3]); o.hide_render = False
        mundp = MUND0 @ M[:3, :3] + M[3, :3]
        V = np.vstack([P0 @ Mx[:3, :3] + Mx[3, :3] for P0 in AX.values()])
        nah = V[np.linalg.norm(V - mundp, axis=1) < 0.10]
        hand_ax = nrm(nah.mean(0) - mundp)
    setze(cuff, Pc0 @ M[:3, :3] + M[3, :3]); cuff.hide_render = False
    setze(arm, VAR[var] @ M[:3, :3] + M[3, :3]); arm.hide_render = False
    Pa = VAR[var] @ M[:3, :3] + M[3, :3]
    Pc = Pc0 @ M[:3, :3] + M[3, :3]
    return dict(M=M, hand=hand_ax, Pa=Pa, Pc=Pc, mund=MUND0 @ M[:3, :3] + M[3, :3], nb=nb @ M[:3, :3], nm=nm @ M[:3, :3], cb=cb @ M[:3, :3] + M[3, :3])


def achsen(d):
    ca2, ax2, _ = pca(d['Pa']);  # Aermel
    if ax2 @ (ca2 - d['cb']) < 0: ax2 = -ax2
    cc2, cx2, _ = pca(d['Pc'])
    if cx2 @ (d['mund'] - cc2) < 0: cx2 = -cx2
    # Aermelmitte nahe der Manschette: Anfangsstueck (die ersten 15 cm) fuer den Mittelpunkt, ganze Roehre fuer die Richtung
    return dict(aer=(ca2, ax2), man=(cc2, cx2), hand=(d['mund'], d['hand']), rueck=(d['cb'], d['nb']), mundn=(d['mund'], d['nm']))


def ang2d(a, b):
    """Winkel der auf das Bild projizierten Richtungen (Grad), Achsen als (Punkt, Richtung) im Kameraraum."""
    def richt(pa):
        p0, d = pa
        q0 = px(p0); q1 = px(p0 + 0.05 * d)
        return nrm(q1 - q0)
    return gr(richt(a), richt(b))


def messe(name, d):
    A = achsen(d)
    a, m, h = A['aer'][1], A['man'][1], A['hand'][1]
    s3 = (gr(a, -m), gr(m, h), gr(a, -A['rueck'][1]), gr(-A['mundn'][1], h) if False else gr(A['mundn'][1], h))
    # Bildwinkel (Aermel zeigt vom Mund weg, Manschette-Achse zum Mund): Aermel-Verlaengerung (-a) gegen Manschette
    b1 = ang2d((A['aer'][0], -a), (A['man'][0], m))
    b2 = ang2d((A['man'][0], m), (d['mund'], h))
    b3 = ang2d((A['aer'][0], -a), (d['cb'], A['rueck'][1]))
    print('DIAG %-22s 3D: Aermel-Manschette(PCA) %.1f | Manschette-Hand %.1f | Aermel zu Rueckring-Normale %.1f | Mundring-Normale zu Hand %.1f   Bild: Aermel-Manschette %.1f | Manschette-Hand %.1f | Aermel zu Rueckring %.1f' % ((name,) + tuple(round(x, 1) for x in s3) + (round(b1, 1), round(b2, 1), round(b3, 1))))
    return A, s3, (b1, b2, b3)


POSEN = [('Klinge Ruhe', 'k', 0), ('Klinge Tick 8', 'k', 80), ('Axt Ruhe', 'a', 0.0), ('Axt gestreckt', 'a', 1.0)]
ERG = {}
for var in ('R8', 'C'):
    for nm_, art, p in POSEN:
        d = posiere(art, p, var)
        ERG[(var, nm_)] = (d,) + messe(var + ' ' + nm_, d)
# blauer Aermel: welches Teil?
sc.render.resolution_x, sc.render.resolution_y = 854, 480
bl = lambda a: int(((a[:, :, 2] > a[:, :, 0] + 0.12) & (a[:, :, 2] > a[:, :, 1] + 0.05)).sum())
def blau(path):
    im = bpy.data.images.load(str(path)); a = np.array(im.pixels[:]).reshape(480, 854, 4); bpy.data.images.remove(im); return bl(a)
d = posiere('k', 80); eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
render(W / 'v_alle.png'); arm.hide_render = True; render(W / 'v_ohnearm.png'); arm.hide_render = False; cuff.hide_render = True; render(W / 'v_ohnecuff.png'); cuff.hide_render = False
print('DIAG blaue Pixel Klinge Tick 8: alles %d, ohne arm_forearm %d, ohne arm_cuff %d' % (blau(W / 'v_alle.png'), blau(W / 'v_ohnearm.png'), blau(W / 'v_ohnecuff.png')))
# Pixelvergleich Runde 7 gegen Runde 8
def pix(path):
    im = bpy.data.images.load(str(path)); a = np.array(im.pixels[:]).reshape(480, 854, 4)[:, :, :3]; bpy.data.images.remove(im); return a
for t_ in (0, 4, 8):
    a7, a8 = pix(BASE / f'runde7/tick{t_}.png'), pix(BASE / f'runde8/tick{t_}.png')
    dd = np.abs(a7 - a8).max(2) > 0.02
    print('DIAG Pixelvergleich Runde 7 gegen 8, Tick %d: %d von %d Pixeln unterscheiden sich (%.2f %%); Arm-Fenster (unten) %d' % (t_, dd.sum(), dd.size, 100 * dd.mean(), int(dd[240:].sum())))
