# Aus den bereitgestellten Syntheseskripten, ohne Build-Abhängigkeiten
import math,random
import musik_klang as K
from synth import SR,n_of,svf,white
ATT,REL=.11,.34
TW=2*math.pi

# bauen_musik
def _tail_fade(x, ms=8.0):
    n = len(x)
    k = max(1, int(SR * ms / 1000.0))
    for j in range(min(k, n)):
        x[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / k)
    return x

def hat(tau, lo, hi, seed, dur=0.2):
    """Hi-Hat: Rauschband (lo..hi), sehr schneller Abfall."""
    rng = random.Random(seed)
    n = n_of(dur)
    nz = svf(svf(white(n, rng), lo, 0.707, "hp"), hi, 0.707, "lp")
    out = [nz[i] * min(1.0, i / (0.0008 * SR)) * math.exp(-i / (tau * SR)) for i in range(n)]
    return _tail_fade(out)

def sub(m, tau, drive=1.6, dur=None):
    """Subton: Sinus mit leiser zweiter Stufe, saettigt (damit der Ton auch ueber kleine Lautsprecher Obertoene hat)."""
    f = K.hz(m)
    dur = dur or tau * 5.0
    n = n_of(dur)
    out = [0.0] * n
    w = 2.0 * math.pi * f / SR
    for i in range(n):
        t = i / SR
        a = min(1.0, t / 0.012) * math.exp(-t / tau)
        out[i] = math.tanh(drive * (math.sin(w * i) + 0.25 * math.sin(2 * w * i)) * a)
    return _tail_fade(out, 12.0)


# bauen_r3
def _fade(x, ms=8.0):
    return _tail_fade(x, ms)

def kick3(seed=21):
    """Bassdrum: Klick (Anschlag, tief gefiltert), Koerper (Sinus 120 -> 41,2 Hz, kurzer Abfall), Nachklang (Sinus auf E1, langsam)."""
    n = n_of(0.9)
    out = [0.0] * n
    ph = 0.0
    nd = math.tanh(1.5)
    for i in range(n):
        t = i / SR
        f = 41.2 + (120.0 - 41.2) * math.exp(-t / 0.022)
        ph += f / SR
        body = math.tanh(1.5 * math.sin(2 * math.pi * ph) * min(1.0, t / 0.002) * math.exp(-t / 0.06)) / nd
        tail = 0.30 * math.sin(2 * math.pi * 41.2 * t) * min(1.0, t / 0.006) * math.exp(-t / 0.11)
        out[i] = body + tail
    rng = random.Random(seed)
    cn = n_of(0.012)
    tick = svf(white(cn, rng), 900.0, 0.7, "lp")
    for i in range(cn):
        out[i] += 0.30 * tick[i] * math.exp(-i / (0.003 * SR))
    return _fade(out)

MEMBRAN = ((1.00, 1.00, 1.0), (1.82, 0.50, 0.8), (2.75, 0.63, 0.7), (3.66, 0.25, 0.55), (5.67, 0.07, 0.4))

def tom3(m, seed):
    """Pauke/Rahmentrommel: Teiltoene eines Fells (1 : 1,82 : 2,75 : 3,66 : 5,67), zwei Stufen im Abfall (Anschlag ~9 ms, Koerper ~60 ms)."""
    f0 = K.hz(m)
    n = n_of(0.8)
    out = [0.0] * n
    rng = random.Random(seed)
    for ratio, amp, dec in MEMBRAN:
        ph0 = 0.0
        w = 2 * math.pi * f0 * ratio / SR
        ph = 0.0
        for i in range(n):
            t = i / SR
            ph += w * (1.0 + 0.08 * math.exp(-t / 0.03))
            env = (0.15 + 0.85 * math.exp(-t / 0.009)) * math.exp(-t / (0.09 * dec)) * min(1.0, t / 0.003)
            if env < 1e-4 and t > 0.1:
                break
            out[i] += amp * env * math.sin(ph + ph0)
    cn = n_of(0.01)
    tick = svf(white(cn, rng), 1200.0, 0.7, "lp")
    for i in range(cn):
        out[i] += 0.25 * tick[i] * math.exp(-i / (0.002 * SR))
    return _fade([math.tanh(1.2 * v) for v in out])


# runde31/klang_r31
def _norm(x, peak=0.9):
    p = max(abs(v) for v in x)
    return [v * peak / p for v in x] if p > 0 else x

def kick():
    n = n_of(0.36)
    out = [0.0] * n
    ph = 0.0
    for i in range(n):
        t = i / SR
        f = 50.0 + 115.0 * math.exp(-t / 0.022)
        ph += TW * f / SR
        out[i] = math.tanh(1.7 * math.sin(ph) * min(1.0, t / 0.002) * math.exp(-t / 0.068))
    rng = random.Random(311)
    cn = n_of(0.02)
    ck = svf(white(cn, rng), 3000.0, 1.0, "bp")
    for i in range(cn):
        out[i] += 0.30 * ck[i] * math.exp(-i / (0.004 * SR))
    out = svf(out, 30.0, 0.707, "hp")
    return _tail_fade(_norm(out), 10.0)

def hihat():
    n = n_of(0.16)
    rng = random.Random(511)
    nz = white(n, rng)
    sq = [0.0] * n
    for f in (205.3, 304.4, 369.6, 522.7, 540.0, 800.0):
        w = TW * f * 3.0 / SR                       # 808-Verhaeltnisse, dreifach nach oben geschoben (0,6 bis 2,4 kHz, Obertoene bis 8 kHz)
        for i in range(n):
            sq[i] += 1.0 if math.sin(w * i) > 0 else -1.0
    x = [0.5 * a / 6.0 + 0.9 * b for a, b in zip(sq, nz)]
    x = svf(svf(x, 4800.0, 0.8, "hp"), 4800.0, 0.8, "hp")
    x = svf(svf(x, 9500.0, 0.707, "lp"), 9500.0, 0.707, "lp")
    out = [v * min(1.0, (i / SR) / 0.0005) * math.exp(-(i / SR) / 0.0115) for i, v in enumerate(x)]
    return _tail_fade(_norm(out), 6.0)


# runde38/klang_r38
def arp38(m, k=1.0, nach_hz=None):
    f = K.hz(m)
    n = n_of(0.34)
    x = [0.0] * n
    p1 = p2 = p3 = 0.0
    for i in range(n):
        p1 = (p1 + f * 2 ** (-6 / 1200.0) / SR) % 1.0
        p2 = (p2 + f * 2 ** (6 / 1200.0) / SR) % 1.0
        p3 = (p3 + f / SR) % 1.0
        x[i] = 0.5 * (2 * p1 - 1) + 0.5 * (2 * p2 - 1) + 0.3 * (1.0 if p3 < 0.3 else -1.0)
    fc = [k * (700.0 + 3300.0 * math.exp(-(i / SR) / 0.030)) for i in range(n)]
    y = svf(x, fc, 1.3, "lp")
    if nach_hz:
        y = svf(y, nach_hz, 0.707, "lp")
    y = [v * min(1.0, (i / SR) / 0.002) * math.exp(-(i / SR) / 0.11) for i, v in enumerate(y)]
    y = svf(y, 150.0, 0.707, "hp")
    return _tail_fade(_norm(y), 10.0)


# bauen_r18
FORMANT_AH = ((800.0, 7.0, 1.0), (1150.0, 9.0, 0.5), (2900.0, 14.0, 0.2))

PAR = {
    "a": dict(nv=3, det=(-7.0, 0.0, 7.0), reg=True, quelle="glottis", formant=True, fstreu=0.0, hauch=None, puff=None, spread=0.0, post=False),
    "b": dict(nv=8, det_sd=9.0, reg=False, quelle="alt", formant=False, fstreu=0.0, hauch=None, puff=None, spread=0.025, post=True),
    "c": dict(nv=6, det_sd=8.0, reg=False, quelle="glottis", formant=True, fstreu=0.05, hauch=-17.0, puff=-10.0, spread=0.020, post=False),
}

def _quelle(typ, p):
    """Ein Quellwert aus der Phase p (0..1)."""
    if typ == "alt":
        return math.sin(math.pi * p / 0.55) ** 2 if p < 0.55 else 0.0
    if p < 0.45:                                    # Ableitung des Glottisstroms: sanfter Anstieg, scharfer Schluss
        return 0.5 * math.pi / 0.45 * math.sin(math.pi * p / 0.45)
    if p < 0.60:
        return -math.pi / 0.30 * math.sin(0.5 * math.pi * (p - 0.45) / 0.15)
    return 0.0

def _formanten(x, f0, skala):
    y = [0.25 * v for v in svf(x, 1000.0, 0.7, "lp")]
    for fm, q, g in FORMANT_AH:
        fm = max(fm, 1.05 * f0) if fm < 900.0 else fm   # F1 folgt dem Grundton, wenn der ihn ueberholt (Sopran)
        b = svf(x, fm * skala, q, "bp")
        for i, v in enumerate(b):
            y[i] += g * v
    return y

def _rms(x):
    return math.sqrt(sum(v * v for v in x) / max(1, len(x)))

def stimme(m, d, v, k, typ):
    P = PAR[typ]
    rng = random.Random(k * 7919 + m * 31 + ord(typ))
    f0 = K.hz(m)
    n = n_of(d + REL)
    env = K.adsr(n, d, ATT, REL)
    nmax = n + n_of(P["spread"]) + 1
    out = [0.0] * nmax
    for j in range(P["nv"]):
        det = P["det"][j] if "det" in P else max(-16.0, min(16.0, rng.gauss(0.0, P["det_sd"])))
        off = n_of(rng.uniform(0.0, P["spread"])) if P["spread"] else 0
        skala = 1.0 + rng.uniform(-P["fstreu"], P["fstreu"])
        ph = rng.random()
        sig = [0.0] * n
        if P["reg"]:
            vf, vp = rng.uniform(4.4, 5.0), rng.uniform(0.0, 6.28)
            w = 2.0 * math.pi * vf / SR
            for i in range(n):
                c = det + 6.9 * math.sin(w * i + vp)
                ph += f0 * math.pow(2.0, c / 1200.0) / SR
                sig[i] = _quelle(P["quelle"], ph % 1.0)
        else:
            r0, d0 = rng.uniform(4.6, 6.0), rng.uniform(5.0, 11.0)
            s1, s2, s3, s4 = (rng.uniform(0.0, 6.28) for _ in range(4))
            vph = rng.uniform(0.0, 6.28)
            jit = 0.0
            for i in range(n):
                t = i / SR
                slow = 0.5 * math.sin(2.0 * math.pi * 0.37 * t + s1) + 0.5 * math.sin(2.0 * math.pi * 0.91 * t + s2)
                slow2 = 0.5 * math.sin(2.0 * math.pi * 0.53 * t + s3) + 0.5 * math.sin(2.0 * math.pi * 1.27 * t + s4)
                vph += 2.0 * math.pi * r0 * (1.0 + 0.08 * slow2) / SR
                jit = 0.995 * jit + 0.005 * rng.gauss(0.0, 50.0)
                tief = d0 * (1.0 + 0.3 * slow) * min(1.0, max(0.0, (t - 0.12) / 0.25))
                c = det + tief * math.sin(vph) + jit
                ph += f0 * math.pow(2.0, c / 1200.0) / SR
                sig[i] = _quelle(P["quelle"], ph % 1.0)
        if P["formant"]:
            sig = _formanten(sig, f0, skala)
        ton_rms = _rms(sig)
        sig = [a * e for a, e in zip(sig, env)]
        if P["hauch"] is not None:
            nz = _formanten(white(n, rng), f0, skala)
            nz_rms = _rms(nz) or 1.0
            g_h = ton_rms / nz_rms * 10 ** (P["hauch"] / 20.0)
            g_p = ton_rms / nz_rms * 10 ** (P["puff"] / 20.0)
            for i in range(n):
                t = i / SR
                sig[i] += nz[i] * (g_h * env[i] + g_p * math.exp(-t / 0.035) * min(1.0, i / (0.003 * SR)))
        for i in range(n):
            out[off + i] += sig[i]
    return [x * 0.1 * v for x in out]

