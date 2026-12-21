
# ---------------------------------------------------------------- Diagnose-Bild: Achsen im Bild, Seite, Oben
FARB = {'aer': (1, .2, .2), 'man': (.2, 1, .2), 'hand': (.3, .6, 1), 'rueck': (1, 1, 0)}
def ortho(art):
    cam.type = 'ORTHO'; cam.ortho_scale = 1.6
def persp():
    cam.type = 'PERSP'; cam.angle_y = math.radians(70)

def tile(d, A, ansicht, pfad, c):
    """ansicht fp / seite / oben. c = Mittelpunkt (Kameraraum) fuer die Ortho-Ansichten."""
    if ansicht == 'fp':
        persp(); eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
    else:
        ortho(None)
        if ansicht == 'seite':
            eye.location = (10, c[2] * .5, c[1] * .5); eye.rotation_euler = (math.pi / 2, 0, math.pi / 2)
        else:
            eye.location = (c[0] * .5, c[2] * .5, 10); eye.rotation_euler = (0, 0, 0)
    render(pfad)
    im = bpy.data.images.load(str(pfad)); a = np.array(im.pixels[:], dtype='f').reshape(480, 854, 4)
    k = 480 / 1.6 * .5
    def pr(p):
        if ansicht == 'fp':
            if p[2] < 0.05: return None
            q = px(p); return float(q[0]), float(q[1])
        if ansicht == 'seite': return 427 + (p[2] - c[2]) * k, 240 - (p[1] - c[1]) * k
        return 427 + (p[0] - c[0]) * k, 240 - (p[2] - c[2]) * k
    def linie(p0, p1, col):
        q0, q1 = pr(p0), pr(p1)
        if q0 is None or q1 is None: return
        n = int(max(abs(q1[0] - q0[0]), abs(q1[1] - q0[1]))) + 1
        for s in np.linspace(0, 1, max(n, 2)):
            x, y = q0[0] + (q1[0] - q0[0]) * s, q0[1] + (q1[1] - q0[1]) * s
            xi, yi = int(round(x)), int(round(y))
            for dx in (0, 1):
                for dy in (0, 1):
                    if 0 <= xi + dx < 854 and 0 <= yi + dy < 480:
                        a[479 - (yi + dy), xi + dx, :3] = col; a[479 - (yi + dy), xi + dx, 3] = 1
    for key, L in (('aer', .35), ('man', .2), ('hand', .25), ('rueck', .2)):
        p, dr = A[key]
        linie(p - dr * L * (0 if key in ('hand',) else 1), p + dr * L, FARB[key])
    im.pixels.foreach_set(a.ravel()); im.save(); bpy.data.images.remove(im)

def rawbild(a_pfad):
    pass

DIAG = []
for var_, nm_, art, p in (('R8', 'Klinge Tick 8', 'k', 80), ('R8', 'Axt gestreckt', 'a', 1.0)):
    d = posiere(art, p, var_); A = achsen(d)
    c = (A['man'][0] + d['mund']) / 2
    for ans in ('fp', 'seite', 'oben'):
        pf = W / f'dg_{art}_{ans}.png'
        tile(d, A, ans, pf, c); DIAG.append(pf)
persp()
run(['-i', 'dg_k_fp.png', '-i', 'dg_k_seite.png', '-i', 'dg_k_oben.png', '-i', 'dg_a_fp.png', '-i', 'dg_a_seite.png', '-i', 'dg_a_oben.png', '-filter_complex',
     '[0]scale=640:360[a];[1]scale=640:360[b];[2]scale=640:360[c];[3]scale=640:360[d];[4]scale=640:360[e];[5]scale=640:360[f];'
     '[a]' + txt('Klinge Tick 8 - Ich-Sicht', 8, 8, 20) + '[a1];[b]' + txt('Seite', 8, 8, 20) + '[b1];[c]' + txt('Oben', 8, 8, 20) + '[c1];'
     '[d]' + txt('Axt gestreckt - Ich-Sicht', 8, 8, 20) + '[d1];[e]' + txt('Seite', 8, 8, 20) + '[e1];[f]' + txt('Oben', 8, 8, 20) + '[f1];'
     '[a1][b1][c1][d1][e1][f1]xstack=inputs=6:layout=0_0|640_0|1280_0|0_360|640_360|1280_360', str(OUT / 'diagnose.png')])
# Vorschlag-Kacheln (Ich-Sicht): Aermel am Manschetten-Rueckring ausgerichtet (Variante C)
for var_, tag in (('R8', 'r8'), ('C', 'c')):
    for nm_, art, p in (('k', 'k', 80), ('a', 'a', 1.0)):
        d = posiere(art, p, var_); persp(); eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
        render(W / f'vs_{tag}_{nm_}.png'); kreuz(W / f'vs_{tag}_{nm_}.png')
tag_ = 'gerade' if CUFF_GERADE else 'orig'
shutil.copy(W / 'vs_c_k.png', OUT / f'vs_{tag_}_c_klinge.png') if False else None
run(['-i', 'vs_r8_k.png', '-i', 'vs_c_k.png', '-i', 'vs_r8_a.png', '-i', 'vs_c_a.png', '-filter_complex',
     '[0]scale=640:360[a];[1]scale=640:360[b];[2]scale=640:360[c];[3]scale=640:360[d];'
     '[a]' + txt('Klinge Runde 8', 8, 8, 20) + '[a1];[b]' + txt('Klinge Variante C', 8, 8, 20) + '[b1];[c]' + txt('Axt Runde 8', 8, 8, 20) + '[c1];[d]' + txt('Axt Variante C', 8, 8, 20) + '[d1];'
     '[a1][b1][c1][d1]xstack=inputs=4:layout=0_0|640_0|0_360|640_360', str(OUT / f'vorschlag_{tag_}.png')])
# Pixelvergleich ohne Schwelle
for t_ in (0, 4, 8):
    a7, a8 = pix(BASE / f'runde7/tick{t_}.png'), pix(BASE / f'runde8/tick{t_}.png')
    print('DIAG Pixel R7 gegen R8 Tick %d, Schwelle 0: %d, Schwelle 0.1: %d' % (t_, int((np.abs(a7 - a8).max(2) > 0).sum()), int((np.abs(a7 - a8).max(2) > 0.1).sum())))
