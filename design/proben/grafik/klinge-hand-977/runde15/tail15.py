# ---------------------------------------------------------------- Runde 15: Stoss A3 als Tabelle fuer das Spiel, Ruhehaltung B2/B3
HAND0 = (Pc0[IDX_MUND] @ Sl[0][:3, :3] + Sl[0][3, :3]).mean(0)
KY = 1.0   # die Gier der Ruhe verschwindet im Stoss ganz: der Stoss selbst bleibt die angenommene Bahn zum Fadenkreuz
KV = 1.0


PIVF = float(os.environ.get('PIVF', 0.5))   # Drehpunkt der Gier: 0 Hand, 1 Schulter
PV = HAND0 + PIVF * (SCH - HAND0)


def stufe_matrix(g, v, dy=0.0):
    c, sn = math.cos(math.radians(g)), math.sin(math.radians(g))
    R = np.eye(4); R[0, 0] = c; R[0, 2] = sn; R[2, 0] = -sn; R[2, 2] = c
    Rot = T4(np.eye(3), -PV) @ R @ T4(np.eye(3), PV)
    d = nrm((HAND0 - SCH) @ R[:3, :3])
    return Rot @ T4(np.eye(3), d * v + np.array([0, dy, 0]))


def WMi(g, v, dy, i):
    return stufe_matrix(g * (1 - KY * q_l[i]), v * (1 - KV * q_l[i]), dy * (1 - KV * q_l[i]))


base = F[sword][F[sword][:, 2] < F[sword][:, 2].min() + 0.02].mean(0)


def azimut(g):
    M = X[0] @ WMi(g, 0.10, -0.03, 0)
    d = (tipp - base) @ M[:3, :3]
    return math.degrees(math.atan2(d[0], d[2])), math.degrees(math.asin(d[1] / np.linalg.norm(d)))


print('MESS Azimut/Hoehe der Klinge: R12', np.round(azimut(0), 1), 'B(6)', np.round(azimut(6), 1))
ZIEL = {'B2': float(os.environ.get('AZ2', 0.0)), 'B3': float(os.environ.get('AZ3', -12.0))}
GIER = {}
for k, z in ZIEL.items():
    lo, hi = 0.0, 80.0
    for _ in range(50):
        mid = (lo + hi) / 2
        if azimut(mid)[0] > z:
            lo = mid
        else:
            hi = mid
    GIER[k] = round((lo + hi) / 2, 2)
    print('MESS', k, 'Gier', GIER[k], 'Azimut/Hoehe', np.round(azimut(GIER[k]), 1))
for k, g in GIER.items():
    rows = [(Sl[i] @ WMi(g, 0.10, -0.03, i)).ravel() for i in range(len(Sl))]
    np.savetxt(OUT / f'stoss_{k}.csv', np.array(rows), fmt='%.6f', delimiter=',')
    print('MESS Tabelle', k, len(rows), 'Zeilen, Ende-Ruhe gleich Anfang:', bool(np.abs(rows[-1] - rows[0]).max() < 1e-4), 'q_l Ende', q_l[-1])
print('FERTIG')
