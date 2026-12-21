# Runde 16: Rohtabelle des Stosses A3 (Manschettenpose je Zeile + Gewicht q), die Ruhehaltung wird im Spiel (BladeThrust.cs) aufgesetzt
HAND0 = (Pc0[IDX_MUND] @ Sl[0][:3, :3] + Sl[0][3, :3]).mean(0)
print('MESS HAND0', np.round(HAND0, 5), 'SCH', np.round(SCH, 3))
rows = [list(Sl[i].ravel()) + [float(q_l[i])] for i in range(len(Sl))]
np.savetxt(OUT / 'stoss_roh.csv', np.array(rows), fmt='%.6f', delimiter=',')
print('FERTIG', len(rows))
