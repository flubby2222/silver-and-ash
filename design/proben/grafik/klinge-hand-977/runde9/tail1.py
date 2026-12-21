
# ---------------------------------------------------------------- Diagnose Runde 9, Teil 1: Form der Dateien (Dateiraum, unveraendert)
def pca(P):
    c = P.mean(0)
    u, s_, vt = np.linalg.svd(P - c, full_matrices=False)
    a = vt[0]
    return c, a, s_ / np.sqrt(len(P))


def scheiben(P, a, c, n=8):
    t = (P - c) @ a
    ed = np.linspace(t.min(), t.max(), n + 1)
    out = []
    for k in range(n):
        m = (t >= ed[k]) & (t <= ed[k + 1] + 1e-9)
        if m.sum() > 2:
            q = P[m]
            ctr = q.mean(0)
            r = np.linalg.norm((q - ctr) - np.outer((q - ctr) @ a, a), axis=1).mean()
            out.append((float(ed[k] + ed[k + 1]) / 2, ctr, r))
    return out


A0 = Pa0_alt
cc, ca_, cs_ = pca(Pc0)
ac, aa_, as_ = pca(A0)
mund0 = MUND0
if aa_ @ (A0.mean(0) - PIV0) < 0: aa_ = -aa_
if ca_ @ (mund0 - Pc0.mean(0)) < 0: ca_ = -ca_
print('DIAG Datei: Objekte in club_hand.glb', [o.name for o in bpy.data.objects if o.name in ('arm_cuff', 'arm_forearm')], 'Eckpunkte Manschette', len(Pc0), 'Unterarm', len(A0))
print('DIAG PCA-Achse Manschette', np.round(ca_, 3), 'Streuung', np.round(cs_, 3), ' PCA-Achse Unterarm', np.round(aa_, 3), 'Streuung', np.round(as_, 3))
print('DIAG Winkel Unterarm(PCA, vom Drehpunkt weg) zu Verlaengerung Manschette (-Achse):', round(math.degrees(math.acos(float(np.clip(aa_ @ -ca_, -1, 1)))), 2), ' zu ACHSE0:', round(math.degrees(math.acos(float(np.clip(aa_ @ -ACHSE0, -1, 1)))), 2), ' Manschette PCA zu ACHSE0', round(math.degrees(math.acos(float(np.clip(ca_ @ ACHSE0, -1, 1)))), 2))
print('DIAG Manschette Scheiben (Lage entlang Achse, Mittelpunkt, mittlerer Radius):')
for t_, c_, r_ in scheiben(Pc0, ca_, cc): print('   ', round(t_, 3), np.round(c_, 3), round(r_, 3))
sl = scheiben(A0, aa_, ac, 10)
print('DIAG Unterarm Scheiben:')
for t_, c_, r_ in sl: print('   ', round(t_, 3), np.round(c_, 3), round(r_, 3))
seg = [nrm(sl[k + 1][1] - sl[k][1]) for k in range(len(sl) - 1)]
print('DIAG Unterarm Mittellinie: Winkel zwischen aufeinanderfolgenden Segmenten', [round(gr(seg[k], seg[k + 1]), 1) for k in range(len(seg) - 1)], ' erstes zu letztem Segment', round(gr(seg[0], seg[-1]), 1))
print('DIAG Unterarm Mittellinie Segment-Winkel zur Manschettenachse (-ca)', [round(gr(sg, -ca_), 1) for sg in seg])
# Mittellinie des Aermels in der Manschettenoeffnung? Mittelpunkt der Oeffnung = Mund; Abstand der Armachse (PCA-Gerade) zum Mund
d = mund0 - ac
print('DIAG Abstand Mund zur Armachse (m)', round(float(np.linalg.norm(d - (d @ aa_) * aa_)), 4), ' Abstand Mund zur Manschettenachse', round(float(np.linalg.norm((mund0 - cc) - ((mund0 - cc) @ ca_) * ca_)), 4))
# Manschettenrand senkrecht? Eckpunkte nahe dem Mund (vorderer Ring) und hinteren Ring: Ebenennormale gegen Achse
for nm, lo in (('vorn (Mund)', True), ('hinten', False)):
    t = (Pc0 - cc) @ ca_
    m = t > t.max() - 0.015 if lo else t < t.min() + 0.015
    Q = Pc0[m]; cq = Q.mean(0)
    u_, s2, vt2 = np.linalg.svd(Q - cq)
    nn = vt2[-1]
    print('DIAG Manschettenring', nm, ': Eckpunkte', int(m.sum()), 'Ebenennormale gegen Achse Grad', round(math.degrees(math.acos(abs(float(nn @ ca_)))), 2), 'Radius', round(float(np.linalg.norm(Q - cq, axis=1).mean()), 3))
# Farben: Eckpunkt-Zahl je Objekt und Materialnamen
for o in (cuff, arm):
    print('DIAG Objekt', o.name, 'Materialien', [m.name for m in o.data.materials], 'Dreiecke', len(o.data.polygons))
