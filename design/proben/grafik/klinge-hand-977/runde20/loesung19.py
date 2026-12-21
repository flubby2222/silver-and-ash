# ---------------------------------------------------------------- Runde 18: keine Ueberdeckung mehr. Manschette und Unterarm bleiben wie in Runde 10 (angenommener Arm).
# Runde 11 hatte den Kragen samt Mundring um 0,064 nach hinten gezogen (kragen_zurueck, die Manschetten-Dreiecke wurden dabei gedehnt, ihre Textur mit)
# und den Unterarm-Schlauch radial unter die Huelle gequetscht (faust_in_aermel). Beides entfaellt. Stattdessen wird der Handschuh im Tail geschnitten.
_cb, _ = _ring_nn(Pc0, IDX_HINT); _cm, _ = _ring_nn(Pc0, IDX_MUND); CH = nrm(_cb - _cm)
SLEEVE_S = 0.157
Hteile = [o for o in sc.objects if o.name.startswith(('Ruecken', 'Finger', 'Daumen'))]
_s = (Pc0 - _cm) @ CH
_lat = (Pc0 - _cm) - np.outer(_s, CH); _r = np.linalg.norm(_lat, axis=1)
print('MESS Huelle (Manschette) r nach s:')
for a in np.arange(-0.02, 0.17, 0.01):
    m = (_s >= a) & (_s < a + 0.01)
    if m.any():
        print('MESS  s %.3f..%.3f  n %3d  rmin %.3f rmax %.3f' % (a, a + .01, m.sum(), _r[m].min(), _r[m].max()))
for o, P in F.items():
    Q = P @ np.linalg.inv(Fm)[:3, :3] + np.linalg.inv(Fm)[3, :3]
    s = (Q - _cm) @ CH
    la = (Q - _cm) - np.outer(s, CH); r = np.linalg.norm(la, axis=1)
    h = s > 0
    print('MESS Teil %-8s Ecken %4d  s min %.3f max %.3f  hinter Mund (s>0): %3d  davon r max %.3f' % (o.name, len(Q), s.min(), s.max(), h.sum(), r[h].max() if h.any() else 0))
FmI_ = np.linalg.inv(Fm)
for o in (n for n in F if n.name in ('hilt', 'Ruecken')):
    Q = F[o] @ FmI_[:3, :3] + FmI_[3, :3]
    s = (Q - _cm) @ CH; r = np.linalg.norm((Q - _cm) - np.outer(s, CH), axis=1)
    for a in (-0.04, -0.03, -0.02, -0.01, 0, 0.01, 0.02, 0.03):
        m = (s >= a) & (s < a + 0.01)
        if m.any(): print('MESS prof %s s %.2f n %2d rmax %.3f' % (o.name, a, m.sum(), r[m].max()))
