# ---------------------------------------------------------------- Bilder und Messung Runde 12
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
    for o, P0 in ((cuff, PcA if neu else Pc0_r10), (arm, Pa0 if neu else Pa0_r10)):
        setze(o, P0 @ Gt[:3, :3] + Gt[3, :3]); o.hide_render = False
    M = AXT_IM_AERMEL @ Gt
    for o, P0 in (AX if neu else AX_R10).items():
        setze(o, P0 @ M[:3, :3] + M[3, :3]); o.hide_render = False
    eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
    render(path); kreuz(path)
    return Gt, M


def klinge_bild(i, path, neu=True):
    for o, v in F.items():
        setze(o, v @ X[i][:3, :3] + X[i][3, :3]); o.hide_render = False
    S = Sl[i]
    setze(cuff, (Pc0 if neu else Pc0_r10) @ S[:3, :3] + S[3, :3]); cuff.hide_render = False
    setze(arm, (Pa0 if neu else Pa0_r10) @ S[:3, :3] + S[3, :3]); arm.hide_render = False
    for o in AX: o.hide_render = True
    eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
    render(path); kreuz(path)


# ---------------------------------------------------------------- Messung: schneidende Dreiecke gesamt und sichtbar
def hits(a_objs, b_obj):
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    bb = BVHTree.FromObject(b_obj, dg)
    return [(a.name, ia, ib) for a in a_objs for (ia, ib) in BVHTree.FromObject(a, dg).overlap(bb)]


def vfile(o):
    return np.array([(v.co.x, v.co.z, v.co.y) for v in o.data.vertices]) * 2


def sichtbar(h):
    V = vfile(cuff); n = 0
    for (nm, ia, ib) in h:
        c = V[list(cuff.data.polygons[ib].vertices)].mean(0)
        q = px(c)
        if c[2] > 0.03 and 0 <= q[0] < 854 and 0 <= q[1] < 480: n += 1
    return n


Hteile = [o for o in sc.objects if o.name.startswith(('Ruecken', 'Finger', 'Daumen'))]
AXL = list(AX.keys())
mess = {}
for neu in (False, True):
    for nm_, art, w in (('Axt Ruhe', 'a', 0.0), ('Axt gestreckt', 'a', 1.0), ('Klinge Tick 0', 'k', 0), ('Klinge Tick 8', 'k', 80), ('Klinge Zeile 169', 'k', len(tab4) - 1)):
        if art == 'a': axt_bild(w, W / 'x.png', neu); hand = AXL + [arm]
        else: klinge_bild(w, W / 'x.png', neu); hand = [arm, sword, hilt] + Hteile
        h = hits(hand, cuff)
        mess[(neu, nm_)] = (len(h), sichtbar(h), sorted({x[0] for x in h if x[0] != 'arm_forearm'}))
        print('MESS Treffer %s %s: gesamt %d, sichtbar %d, ausser Faust-Schlauch: %s' % ('neu' if neu else 'alt (Runde 10)', nm_, *mess[(neu, nm_)]))

n_swing = []
for k in range(35):
    axt_bild(swing_curve(k / 34), W / 'x.png', True); h = hits(AXL, cuff); n_swing.append((len(h), sichtbar(h)))
print('MESS Axt ganzer Schlag 35 Posen: Treffer Handschuh gegen Kragen max', max(a for a, b in n_swing), 'sichtbar max', max(b for a, b in n_swing))

# -------- Bilder
for pfad, t, neu in (('axt_ruhe_alt', 0.0, False), ('axt_ruhe_neu', 0.0, True), ('axt_gestreckt_alt', 1.0, False), ('axt_gestreckt_neu', 1.0, True)):
    axt_bild(t, W / (pfad + '.png'), neu)
for i, nme in ((0, 'ruhe'), (80, 'tick8')):
    for neu in (False, True):
        klinge_bild(i, W / f'kl_{nme}_{"neu" if neu else "alt"}.png', neu)
for nme in ('axt_ruhe', 'axt_gestreckt', 'kl_ruhe', 'kl_tick8'):
    a, b = pix(W / f'{nme}_alt.png'), pix(W / f'{nme}_neu.png')
    d = np.abs(a - b).max(2) > 0.02
    ys, xs = np.nonzero(d)
    print('MESS Pixelvergleich %s Runde 10 gegen Runde 12: %d von %d verschieden, Rahmen x %s y %s' % (nme, int(d.sum()), 854 * 480, (int(xs.min()), int(xs.max())) if len(xs) else '-', (int(ys.min()), int(ys.max())) if len(xs) else '-'))
for nme, ra in (('kl_ruhe', 'tick0'), ('kl_tick8', 'tick8')):
    a, b = pix(BASE / f'runde10/{ra}.png'), pix(W / f'{nme}_alt.png')
    print('MESS Kontrolle %s: Runde-10-Datei gegen Neuberechnung alt: %d Pixel' % (nme, int((np.abs(a - b).max(2) > 0.02).sum())))

lab = lambda n, a, b: '[%d]scale=854:-1,' % n + txt(a, 10) + ',' + txt(b, 42) + '[%s]' % 'abcd'[n]
run(['-i', 'axt_ruhe_alt.png', '-i', 'axt_ruhe_neu.png', '-i', 'axt_gestreckt_alt.png', '-i', 'axt_gestreckt_neu.png', '-filter_complex',
     ';'.join([lab(0, 'Runde 10 Ruhe', 'Faust im Kragen'), lab(1, 'Runde 12 Ruhe', 'Stulp gekuerzt'), lab(2, 'Runde 10 gestreckt', 'Faust im Kragen'), lab(3, 'Runde 12 gestreckt', 'Stulp gekuerzt')])
     + ';[a][b][c][d]xstack=inputs=4:layout=0_0|w0_0|0_h0|w0_h0', '-frames:v', '1', str(OUT / 'vergleich_axt.png')])
run(['-i', 'kl_ruhe_alt.png', '-i', 'kl_ruhe_neu.png', '-i', 'kl_tick8_alt.png', '-i', 'kl_tick8_neu.png', '-filter_complex',
     ';'.join([lab(0, 'Runde 10 Ruhe', 'Hand im Kragen'), lab(1, 'Runde 12 Ruhe', 'Stulp gekuerzt'), lab(2, 'Runde 10 Tick 8', 'Hand im Kragen'), lab(3, 'Runde 12 Tick 8', 'Kragen zurueck')])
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
