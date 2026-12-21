
# ---------------------------------------------------------------- welches Netz ist der sichtbare Aermel?
d = posiere('k', 80, 'R8'); cam.type = 'PERSP'; eye.location = (0, 0, 0); eye.rotation_euler = (math.pi / 2, 0, 0)
render(W / 'q_alle.png')
arm.hide_render = True; render(W / 'q_nurcuff.png'); arm.hide_render = False
cuff.hide_render = True; render(W / 'q_nurarm.png'); cuff.hide_render = False
d2 = posiere('k', 80, 'R8')
PAz = d2['Pa']; PCz = d2['Pc']
def bb(P):
    z = P[:, 2] > 0.05; q = np.array([px(p) for p in P[z]]); return z.sum(), q.min(0).round(), q.max(0).round()
print('DIAG Bildbereich Unterarm-Eckpunkte vor der Kamera (Anzahl, min, max):', bb(PAz))
print('DIAG Bildbereich Manschetten-Eckpunkte vor der Kamera (Anzahl, min, max):', bb(PCz))
print('DIAG kleinster z Unterarm', PAz[:, 2].min().round(3), 'Manschette', PCz[:, 2].min().round(3))
run(['-i', 'q_alle.png', '-i', 'q_nurcuff.png', '-i', 'q_nurarm.png', '-filter_complex', '[0]scale=640:360[a];[1]scale=640:360[b];[2]scale=640:360[c];[a]' + txt('alles', 8, 8, 20) + '[a1];[b]' + txt('nur arm_cuff', 8, 8, 20) + '[b1];[c]' + txt('nur arm_forearm', 8, 8, 20) + '[c1];[a1][b1][c1]hstack=inputs=3', str(OUT / 'quellen.png')])
