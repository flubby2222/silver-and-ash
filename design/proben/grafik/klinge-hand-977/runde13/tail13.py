# ---------------------------------------------------------------- Runde 13: Haltung der Klinge im Bild (Stufen A und B)
import os
W = OUT / 'tmp'
txt = lambda t, y, x=10, sz=22: f"drawtext=fontfile=arial.ttf:text='{t}':x={x}:y={y}:fontsize={sz}:fontcolor=white:box=1:boxcolor=black@0.6"


def run(cmd):
    subprocess.run(['ffmpeg', '-loglevel', 'error', '-y'] + cmd, check=True, cwd=str(W))


def pix(path):
    im = bpy.data.images.load(str(path)); a = np.array(im.pixels[:]).reshape(480, 854, 4)[:, :, :3]; bpy.data.images.remove(im); return a


def hits(a_objs, b_obj):
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    bb = BVHTree.FromObject(b_obj, dg)
    return [(a.name, ia, ib) for a in a_objs for (ia, ib) in BVHTree.FromObject(a, dg).overlap(bb)]


def vfile(o):
    return np.array([(v.co.x, v.co.z, v.co.y) for v in o.data.vertices]) * 2


def im_bild(p):
    q = px(p)
    return p[2] > 0.03 and 0 <= q[0] < 854 and 0 <= q[1] < 480


def sichtbar(h):
    V = vfile(cuff)
    return sum(1 for (nm, ia, ib) in h if im_bild(V[list(cuff.data.polygons[ib].vertices)].mean(0)))


# Stufen: Gier nach links aussen um die Schulter (Grad), Vorschub (m) in Blickrichtung, Seite (m, minus = links)
STUFEN = {'R12': (0.0, 0.0, 0.0, 0.0), 'A': (float(os.environ.get('A_G', 3)), float(os.environ.get('A_V', 0.06)), 0.0, float(os.environ.get('A_D', -0.01))),
          'B': (float(os.environ.get('B_G', 6)), float(os.environ.get('B_V', 0.10)), 0.0, float(os.environ.get('B_D', -0.03)))}


HAND0 = (Pc0[IDX_MUND] @ Sl[0][:3, :3] + Sl[0][3, :3]).mean(0)          # Hand in Ruhe (Kameraraum)


def stufe_matrix(g, v, s, dy=0.0):
    c, sn = math.cos(math.radians(g)), math.sin(math.radians(g))
    R = np.eye(4); R[0, 0] = c; R[0, 2] = sn; R[2, 0] = -sn; R[2, 2] = c
    Rot = T4(np.eye(3), -SCH) @ R @ T4(np.eye(3), SCH)
    d = nrm((HAND0 - SCH) @ R[:3, :3])                    # Richtung Schulter -> Hand nach der Gier: Vorschub entlang des Arms
    return Rot @ T4(np.eye(3), d * v + np.array([s, dy, 0]))


KY = float(os.environ.get('KY', 0.6))     # Anteil der Gier, der im Stoss-Ende verschwindet
KV = float(os.environ.get('KV', 1.0))     # Anteil des Vorschubs, der im Stoss-Ende verschwindet
print('MESS q_l Zeile 0/40/80/end', q_l[0], q_l[40], q_l[80], q_l[-1])


def WMi(st, i):
    g, v, sd, dy = STUFEN[st]
    return stufe_matrix(g * (1 - KY * q_l[i]), v * (1 - KV * q_l[i]), sd, dy * (1 - KV * q_l[i]))


WM = None


def klinge_bild(i, path, st):
    M = WMi(st, i)
    for o, v in F.items():
        Xi = X[i] @ M; setze(o, v @ Xi[:3, :3] + Xi[3, :3]); o.hide_render = False
    S = Sl[i] @ M
    setze(cuff, Pc0 @ S[:3, :3] + S[3, :3]); cuff.hide_render = False
    setze(arm, Pa0 @ S[:3, :3] + S[3, :3]); arm.hide_render = False
    for o in AX: o.hide_render = True
    eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
    render(path); kreuz(path)


if os.environ.get('SCAN'):
    Ht = [o for o in sc.objects if o.name.startswith(('Ruecken', 'Finger', 'Daumen'))]
    for g in (3, 6):
        for v in (0.04, 0.06, 0.08, 0.10):
            STUFEN['S'] = (g, v, 0.0, 0.0)
            ende = []; rest = 0; hv = 0
            for i in list(range(0, len(tab4), 3)) + [len(tab4) - 1]:
                klinge_bild(i, W / 'x.png', 'S')
                V = vfile(cuff)
                ende.append(sum(1 for p in V[IDX_HINT] if im_bild(p)))
                if i == 0: rest = sum(1 for p in V if im_bild(p)); hv0 = sichtbar(hits([sword, hilt] + Ht, cuff))
                hv = max(hv, sichtbar(hits([sword, hilt] + Ht, cuff)))
            print('MESS SCAN gier %s vor %s: Ruhe-Eckpunkte %d, Armende max %d (erste Zeile %s), Treffer Ruhe %d max %d' % (g, v, rest, max(ende), [k for k, e in enumerate(ende) if e][:1], hv0, hv))
    sys.exit()
Hteile = [o for o in sc.objects if o.name.startswith(('Ruecken', 'Finger', 'Daumen'))]
ZEILEN = list(range(0, len(tab4), 2)) + [len(tab4) - 1]
for st in STUFEN:
    mx_hit = 0; mx_end = 0; mx_unter = 0; tipp0 = tipp8 = None; xmin = 1e9
    for i in ZEILEN:
        klinge_bild(i, W / 'x.png', st)
        h = hits([sword, hilt] + Hteile, cuff)
        mx_hit = max(mx_hit, sichtbar(h))
        V = vfile(cuff)
        mx_end = max(mx_end, sum(1 for p in V[IDX_HINT] if im_bild(p)))
        Xi = X[i] @ WMi(st, i)
        tp = px((np.append(tipp, 1) @ Xi)[:3])
        if i == 0: tipp0 = tp
        if i == 80: tipp8 = tp
    print('MESS Stufe %s (Gier %.1f Grad, Vor %.3f m): sichtbare Treffer max %d, Armende-Eckpunkte im Bild max %d, Klingenspitze Ruhe %s Tick 8 %s' % (st, *STUFEN[st][:2], mx_hit, mx_end, np.round(tipp0, 0), np.round(tipp8, 0)))
    # Manschetten-/Kragen-Sichtbarkeit in Ruhe: Pixel der Aermelfarbe grob ueber Eckpunkte im Bild
    klinge_bild(0, W / 'x.png', st)
    V = vfile(cuff)
    print('MESS Stufe %s Ruhe: Manschetten-Eckpunkte im Bild %d von %d' % (st, sum(1 for p in V if im_bild(p)), len(V)))
    for i, nme in ((0, 'ruhe'), (40, 'tick4'), (80, 'tick8'), (len(tab4) - 1, 'ende')):
        klinge_bild(i, W / f'{st}_{nme}.png', st)

blatt_in = []
for nme in ('ruhe', 'tick8'):
    for st in ('R12', 'A', 'B'):
        blatt_in += ['-i', f'{st}_{nme}.png']
lab = lambda n, a, b: '[%d]scale=640:-1,' % n + txt(a, 8, 8, 20) + ',' + txt(b, 36, 8, 20) + '[%s]' % 'abcdef'[n]
bez = {'R12': ('Runde 12', 'bisher'), 'A': ('Stufe A', 'dezent'), 'B': ('Stufe B', 'deutlicher')}
fl = []
for n, (nme, st) in enumerate([(a, b) for a in ('Ruhe', 'Stoss-Ende') for b in ('R12', 'A', 'B')]):
    fl.append(lab(n, '%s %s' % (bez[st][0], nme), bez[st][1]))
run(blatt_in + ['-filter_complex', ';'.join(fl) + ';[a][b][c][d][e][f]xstack=inputs=6:layout=0_0|w0_0|w0+w1_0|0_h0|w0_h0|w0+w1_h0', '-frames:v', '1', str(OUT / 'vergleich_klinge.png')])

if 'film' in sys.argv:
    START, NK = 6, 92
    for sub in ('a', 'b'):
        (W / sub).mkdir(exist_ok=True)
    for k in range(NK):
        tick = k / 2
        row = int(min(max(round(10 * (tick - START)), 0), len(tab4) - 1))
        klinge_bild(row, W / 'a' / f'{k:03}.png', 'A')
        klinge_bild(row, W / 'b' / f'{k:03}.png', 'B')
    run(['-framerate', '60', '-i', 'a/%03d.png', '-framerate', '60', '-i', 'b/%03d.png', '-filter_complex',
         "[0:v][1:v]hstack=2,split=2[a][b];[a]select='not(mod(n\\,2))',setpts=N/60/TB,tpad=stop_mode=clone:stop=30[r];[b]tpad=stop_mode=clone:stop=30[s];"
         "[r][s]concat=n=2:v=1:a=0,fps=60,format=yuv420p," + txt('links Stufe A dezent', 10) + ',' + txt('rechts Stufe B deutlicher', 10, 864)
         + ',' + txt('Echtzeit dann halbe Geschwindigkeit', 445),
         '-c:v', 'libx264', '-crf', '15', str(OUT / 'film/beide.mp4')])
    for sub in ('a', 'b'):
        for p in (W / sub).glob('*.png'):
            p.unlink()
