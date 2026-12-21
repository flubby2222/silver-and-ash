# ---------------------------------------------------------------- Runde 11: Durchstossen beheben (Arm, Handlage, Stoss bleiben; nur Kragen/Faust-Hinterteil)
Pc0_r10, Pa0_r10 = Pc0.copy(), Pa0.copy()
Hteile = [o for o in sc.objects if o.name.startswith(('Ruecken', 'Finger', 'Daumen'))]
_cb, _ = _ring_nn(Pc0, IDX_HINT); _cm, _ = _ring_nn(Pc0, IDX_MUND); CH = nrm(_cb - _cm)
S_C = (Pc0 - _cm) @ CH
KRAGEN_VOR, SLEEVE_S = float(os.environ.get('KV', '0.066')), 0.157


def smoothfall(s, a, b):
    u = np.clip((s - a) / (b - a), 0, 1)
    return 1 - u * u * (3 - 2 * u)


def kragen_zurueck(P, delta):
    """Pelzkragen samt Mundring entlang der Manschettenachse nach hinten (zum Aermel) setzen, zum Aermel hin ausgleichend; Aermel (s >= 0.157) bleibt."""
    s = (P - _cm) @ CH
    return P + np.outer(delta * smoothfall(s, 0.02, SLEEVE_S), CH)


def faust_in_aermel(Pa):
    """Der Arm-Schlauch (Faust-Netz) liegt hinter dem Kragen im Aermel; er wird radial unter die Aermelhuelle gezogen (nur dunkler Fueller)."""
    s = (Pa - _cm) @ CH
    lat = (Pa - _cm) - np.outer(s, CH); r = np.linalg.norm(lat, axis=1)
    rmax = np.interp(s, [0.10, 0.125, 0.19, 0.30], [0.030, 0.040, 0.012, 0.012])
    k = np.minimum(1.0, rmax / np.maximum(r, 1e-9))
    return _cm + np.outer(s, CH) + lat * k[:, None]


# Zwei Manschetten-Staende: Der Handschuh der Axt reicht bis s 0.047, der Handruecken der Klinge bis s 0.063.
DELTA_AXT, DELTA_KL = float(os.environ.get('DA', '0.045')), float(os.environ.get('DK', '0.064'))
PcA = Pc0_r10.copy()   # Runde 13: Axt-Manschette bleibt wie in Runde 10
Pc0 = kragen_zurueck(Pc0_r10, DELTA_KL)
Pa0 = faust_in_aermel(Pa0_r10)




# ---- Runde 13: Handschuh-Stulp der Axt hinter dem Kragenmund verjuengen (nur Axt)
INV_A = np.linalg.inv(AXT_IM_AERMEL)
SCUT = float(os.environ.get('SC', '-0.006'))
STUTZ = [float(x) for x in os.environ.get('ST', '-0.10,0.11,-0.02,0.10,-0.006,0.10').split(',')]
def stulp_verjuengen(P0, st=None):
    st = st or STUTZ
    Q = P0 @ AXT_IM_AERMEL[:3, :3] + AXT_IM_AERMEL[3, :3]
    s = (Q - _cm) @ CH; lat = (Q - _cm) - np.outer(s, CH); r = np.linalg.norm(lat, axis=1)
    rmax = np.interp(s, [st[0], st[2], st[4], 1.0], [st[1] + 9, st[3] if False else st[3], st[5], st[5]]) if False else np.interp(s, [st[0], st[2], st[4], 1.0], [st[1], st[3], st[5], st[5]])
    rmax = np.where(s < st[0], 9.0, rmax)
    nah = r < 0.13    # nur der Handschuh-Stulp, nicht der Axtkopf
    rmax = np.where(nah, rmax, 9.0)
    k = np.minimum(1.0, rmax / np.maximum(r, 1e-9))
    s = np.where(nah, np.minimum(s, SCUT), s)    # Stulp endet vor der Mundkappe der Manschette
    Q2 = _cm + np.outer(s, CH) + lat * k[:, None]
    return (Q2 - AXT_IM_AERMEL[3, :3]) @ np.linalg.inv(AXT_IM_AERMEL[:3, :3]), int((k < 1).sum())
AX_R10 = {o: P.copy() for o, P in AX.items()}
def setze_stulp(st=None):
    for o in AX: AX[o], _ = stulp_verjuengen(AX_R10[o], st)
setze_stulp()
