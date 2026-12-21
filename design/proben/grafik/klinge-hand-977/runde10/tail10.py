# ---------------------------------------------------------------- Bilder und Messung Runde 10
def swing_curve(s):
    s = min(max(s, 0.0), 1.0)
    if s < 0.25:
        return 1 - (1 - s / 0.25) ** 3
    if s < 0.40:
        return 1 + 0.06 * math.sin(math.pi * (s - 0.25) / 0.15)
    b = (s - 0.40) / 0.60
    return 1 - b * b * (3 - 2 * b) - (0.04 * math.sin(math.pi * (b - 0.55) / 0.45) if b > 0.55 else 0.0)


W = OUT / 'tmp'
txt = lambda t, y, x=10, sz=22: f"drawtext=fontfile=arial.ttf:text='{t}':x={x}:y={y}:fontsize={sz}:fontcolor=white:box=1:boxcolor=black@0.6"


def run(cmd):
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y'] + cmd, check=True, cwd=str(W))


def paare(a_objs, b_objs):
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    n = 0
    for a in a_objs:
        ba = BVHTree.FromObject(a, dg)
        for b in b_objs:
            n += len(ba.overlap(BVHTree.FromObject(b, dg)))
    return n


def pix(path):
    im = bpy.data.images.load(str(path)); a = np.array(im.pixels[:]).reshape(480, 854, 4)[:, :, :3]; bpy.data.images.remove(im); return a


def axt_bild(t, path, neu=True):
    Gt = ah.griff(t, 0.0) @ ah._t(SHIFT)
    for o in F:
        o.hide_render = True
    for o, P0 in ((cuff, Pc0 if neu else Pc0_alt), (arm, Pa0)):
        setze(o, P0 @ Gt[:3, :3] + Gt[3, :3]); o.hide_render = False
    M = AXT_IM_AERMEL @ Gt
    for o, P0 in AX.items():
        setze(o, P0 @ M[:3, :3] + M[3, :3]); o.hide_render = False
    eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
    render(path); kreuz(path)
    return Gt, M


def klinge_bild(i, path, neu=True):
    for o, v in F.items():
        setze(o, v @ X[i][:3, :3] + X[i][3, :3]); o.hide_render = False
    S = Sl[i]
    setze(cuff, (Pc0 if neu else Pc0_alt) @ S[:3, :3] + S[3, :3]); cuff.hide_render = False
    setze(arm, Pa0 @ S[:3, :3] + S[3, :3]); arm.hide_render = False
    for o in AX: o.hide_render = True
    eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
    render(path); kreuz(path)


def ang2d(p0, d0, p1, d1):
    def r(p, d):
        return nrm(px(p + 0.05 * d) - px(p))
    return gr(r(p0, d0), r(p1, d1))


def messung(Pc, M, ha, mund_p):
    """Winkel am SICHTBAREN Netz: Aermel = Normale des Rueckrings, Kragen = Normale des Mundrings (beide zur Hand hin), dazu die Handachse."""
    cb, nb = _ring_nn(Pc, IDX_HINT)
    cm, nm = _ring_nn(Pc, IDX_MUND)
    if nb @ (cm - cb) < 0: nb = -nb
    if nm @ (cm - cb) < 0: nm = -nm
    ok = min(cb[2], cm[2]) > 0.03
    b3 = (gr(nb, nm), gr(nm, ha), gr(nb, ha))
    b2 = (ang2d(cb, nb, cm, nm), ang2d(cm, nm, cm, ha), ang2d(cb, nb, cm, ha)) if ok else (float('nan'),) * 3
    return b3, b2


def hand_axt(M, Gt):
    mp = MUND0 @ Gt[:3, :3] + Gt[3, :3]
    V = np.vstack([P0 @ M[:3, :3] + M[3, :3] for P0 in AX.values()])
    nah = V[np.linalg.norm(V - mp, axis=1) < 0.10]
    return nrm(nah.mean(0) - mp), mp


# -------- Messung ueber den ganzen Schlag (Axt, 35 Schritte) und Stoss (Klinge, alle 10 Zeilen)
erg = {}
for neu in (False, True):
    nm_ = 'neu' if neu else 'alt'
    P_ = Pc0 if neu else Pc0_alt
    ax_ = []
    for k in range(35):
        Gt = ah.griff(swing_curve(k / 34), 0.0) @ ah._t(SHIFT); M = AXT_IM_AERMEL @ Gt
        ha, mp = hand_axt(M, Gt)
        ax_.append(messung(P_ @ Gt[:3, :3] + Gt[3, :3], Gt, ha, mp))
    kl_ = []
    for i in range(0, len(tab4), 10):
        S = Sl[i]
        kl_.append(messung(P_ @ S[:3, :3] + S[3, :3], S, nrm(handachse @ X[i][:3, :3]), None))
    erg[nm_] = (ax_, kl_)
    for nme, lst in (('Axt', ax_), ('Klinge', kl_)):
        a3 = np.array([l[0] for l in lst]); a2 = np.array([l[1] for l in lst])
        print('MESS %s %s: 3D Aermel-Kragen Ruhe %.1f max %.1f | Kragen-Hand Ruhe %.1f max %.1f | Aermel-Hand max %.1f || Bild (Pose mit Ring vor der Kamera) Aermel-Kragen max %.1f | Kragen-Hand max %.1f | Aermel-Hand max %.1f' % (
            nme, nm_, a3[0, 0], a3[:, 0].max(), a3[0, 1], a3[:, 1].max(), a3[:, 2].max(), np.nanmax(a2[:, 0]), np.nanmax(a2[:, 1]), np.nanmax(a2[:, 2])))

# Armende (Rueckring der Manschette) im Bild
def im_bild(P):
    z = P[:, 2] > .01
    q = np.stack([427 + f * P[:, 0] / np.maximum(P[:, 2], 1e-6), 240 - f * P[:, 1] / np.maximum(P[:, 2], 1e-6)], 1)
    return int((z & (q[:, 0] > 0) & (q[:, 0] < 854) & (q[:, 1] > 0) & (q[:, 1] < 480)).sum())
ende = []
for k in range(35):
    Gt = ah.griff(swing_curve(k / 34), 0.0) @ ah._t(SHIFT); ende.append(im_bild((Pc0 @ Gt[:3, :3] + Gt[3, :3])[IDX_HINT]))
for i in range(0, len(tab4), 10):
    S = Sl[i]; ende.append(im_bild((Pc0 @ S[:3, :3] + S[3, :3])[IDX_HINT]))
ende_f = [im_bild(((Pa0 - PIV0) + PIV0) @ Sl[i][:3, :3] + Sl[i][3, :3]) if False else 0 for i in (0,)]
print('MESS Armende (Rueckring-Eckpunkte der Manschette) im Bild, max ueber alle Posen:', max(ende))

# -------- Bilder
pz = {}
for pfad, t, neu in (('axt_ruhe_alt', 0.0, False), ('axt_ruhe_neu', 0.0, True), ('axt_gestreckt_alt', 1.0, False), ('axt_gestreckt_neu', 1.0, True)):
    axt_bild(t, W / (pfad + '.png'), neu)
    pz[pfad] = paare([arm], [cuff]), paare([o for o in AX], [cuff]), paare([o for o in AX], [arm])
print('MESS Dreieckspaare (Faust gegen Manschette, Axt gegen Manschette, Axt gegen Faust):', pz)
for i, nme in ((0, 'ruhe'), (80, 'tick8')):
    for neu in (False, True):
        klinge_bild(i, W / f'kl_{nme}_{"neu" if neu else "alt"}.png', neu)
Hteile = [o for o in sc.objects if o.name.startswith(('Ruecken', 'Finger', 'Daumen'))] + [sword, hilt]
klinge_bild(80, W / 'x.png', False)
print('MESS Klinge Tick 8 ALT Dreieckspaare Faust-Manschette', paare([arm], [cuff]), 'Hand+Klinge-Manschette', paare(Hteile, [cuff]))
klinge_bild(80, W / 'x.png', True)
print('MESS Klinge Tick 8 Dreieckspaare Faust gegen Manschette neu', paare([arm], [cuff]), 'Hand+Klinge gegen Manschette', paare(Hteile, [cuff]), 'Hand+Klinge gegen Faust', paare(Hteile, [arm]))
for nme in ('axt_ruhe', 'axt_gestreckt'):
    a, b = pix(W / f'{nme}_alt.png'), pix(W / f'{nme}_neu.png')
    print('MESS Pixelvergleich %s alt gegen neu: %d von %d Pixeln verschieden' % (nme, int((np.abs(a - b).max(2) > 0.02).sum()), 854 * 480))
for nme, ra in (('ruhe', 'tick0'), ('tick8', 'tick8')):
    a, b = pix(BASE / f'runde8/{ra}.png'), pix(OUT / f'{ra}.png')
    print('MESS Pixelvergleich Klinge %s Runde 8 gegen Runde 10: %d von %d Pixeln verschieden' % (nme, int((np.abs(a - b).max(2) > 0.02).sum()), 854 * 480))
    shutil.copy(BASE / f'runde8/{ra}.png', W / f'kl_{nme}_r8.png') if False else None

lab = lambda n, a, b: '[%d]scale=854:-1,' % n + txt(a, 10) + ',' + txt(b, 42) + '[%s]' % 'abcd'[n]
run(['-i', 'axt_ruhe_alt.png', '-i', 'axt_ruhe_neu.png', '-i', 'axt_gestreckt_alt.png', '-i', 'axt_gestreckt_neu.png', '-filter_complex',
     ';'.join([lab(0, 'alt (Runde 8) Ruhe', 'Manschette geknickt'), lab(1, 'neu Ruhe', 'Manschette begradigt'), lab(2, 'alt (Runde 8) gestreckt', 'Manschette geknickt'), lab(3, 'neu gestreckt', 'Manschette begradigt')])
     + ';[a][b][c][d]xstack=inputs=4:layout=0_0|w0_0|0_h0|w0_h0', '-frames:v', '1', str(OUT / 'vergleich_axt.png')])
run(['-i', 'kl_ruhe_alt.png', '-i', 'kl_ruhe_neu.png', '-i', 'kl_tick8_alt.png', '-i', 'kl_tick8_neu.png', '-filter_complex',
     ';'.join([lab(0, 'alt (Runde 8) Ruhe', 'Manschette geknickt'), lab(1, 'neu Ruhe', 'Manschette begradigt'), lab(2, 'alt (Runde 8) Tick 8', 'Manschette geknickt'), lab(3, 'neu Tick 8', 'Manschette begradigt')])
     + ';[a][b][c][d]xstack=inputs=4:layout=0_0|w0_0|0_h0|w0_h0', '-frames:v', '1', str(OUT / 'vergleich_klinge.png')])

if 'film' in sys.argv:
    START, NK = 6, 92
    for sub in ('ax', 'kl'):
        (W / sub).mkdir(exist_ok=True)
    for k in range(NK):
        tick = k / 2
        axt_bild(swing_curve((tick - START) / 33.6), W / 'ax' / f'{k:03}.png', True)
        klinge_bild(int(min(max(round(10 * (tick - START)), 0), len(tab4) - 1)), W / 'kl' / f'{k:03}.png', True)
    run(['-framerate', '60', '-i', 'ax/%03d.png', '-framerate', '60', '-i', 'kl/%03d.png', '-filter_complex',
         "[0:v][1:v]hstack=2,split=2[a][b];[a]select='not(mod(n\\,2))',setpts=N/60/TB,tpad=stop_mode=clone:stop=30[r];[b]tpad=stop_mode=clone:stop=30[s];"
         "[r][s]concat=n=2:v=1:a=0,fps=60,format=yuv420p," + txt('links Axt mit Faust', 10) + ',' + txt('rechts Klinge', 10, 864)
         + ',' + txt('Echtzeit dann halbe Geschwindigkeit', 445),
         '-c:v', 'libx264', '-crf', '15', str(OUT / 'film/beide.mp4')])
    for sub in ('ax', 'kl'):
        for p in (W / sub).glob('*.png'):
            p.unlink()
