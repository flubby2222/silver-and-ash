"""Messwerkzeuge fuer #907 Runde 3 (nur Python-Standardbibliothek): WAV lesen, FFT, Spektrum, Spitzen, Huellkurve.

Wird von messen_vorlagen.py (fremde WAV-Dateien, nur lesend, nur Zahlen) und messen_hoehen.py (eigene Toene) benutzt.
"""
import cmath
import math
import struct


def lese_wav(pfad):
    """Liest PCM 8/16/24/32 und float32 als Mono-Liste (Kanaele gemittelt). Rueckgabe (Samples, Rate). Nur lesend."""
    d = open(pfad, "rb").read()
    if d[:4] != b"RIFF" or d[8:12] != b"WAVE":
        raise ValueError("keine WAV-Datei")
    pos, fmt, data = 12, None, None
    while pos + 8 <= len(d):
        cid, size = d[pos:pos + 4], struct.unpack("<I", d[pos + 4:pos + 8])[0]
        body = d[pos + 8:pos + 8 + size]
        if cid == b"fmt ":
            fmt = struct.unpack("<HHIIHH", body[:16])
            if fmt[0] == 0xFFFE and len(body) >= 26:
                fmt = (struct.unpack("<H", body[24:26])[0],) + fmt[1:]
        elif cid == b"data":
            data = body
        pos += 8 + size + (size & 1)
    tag, ch, sr, _, _, bits = fmt
    n = len(data) // (bits // 8) // ch
    if tag == 3 and bits == 32:
        v = struct.unpack("<%df" % (n * ch), data[:n * ch * 4])
    elif tag == 1 and bits == 16:
        v = [s / 32768.0 for s in struct.unpack("<%dh" % (n * ch), data[:n * ch * 2])]
    elif tag == 1 and bits == 24:
        v = []
        for i in range(n * ch):
            b = data[3 * i:3 * i + 3]
            v.append(int.from_bytes(b, "little", signed=True) / 8388608.0)
    elif tag == 1 and bits == 32:
        v = [s / 2147483648.0 for s in struct.unpack("<%di" % (n * ch), data[:n * ch * 4])]
    elif tag == 1 and bits == 8:
        v = [(s - 128) / 128.0 for s in data[:n * ch]]
    else:
        raise ValueError("Format nicht unterstuetzt: %r" % (fmt,))
    if ch == 1:
        return list(v), sr
    return [sum(v[i * ch:(i + 1) * ch]) / ch for i in range(n)], sr


def fft(x):
    """Iterative Radix-2-FFT (Laenge Zweierpotenz)."""
    n = len(x)
    a = [complex(v) for v in x]
    j = 0
    for i in range(1, n):
        bit = n >> 1
        while j & bit:
            j ^= bit
            bit >>= 1
        j ^= bit
        if i < j:
            a[i], a[j] = a[j], a[i]
    ln = 2
    while ln <= n:
        w = cmath.exp(-2j * math.pi / ln)
        for s in range(0, n, ln):
            wk = 1.0 + 0j
            h = ln // 2
            for k in range(h):
                u, t = a[s + k], a[s + k + h] * wk
                a[s + k], a[s + k + h] = u + t, u - t
                wk *= w
        ln <<= 1
    return a


def spektrum(x, start, N=16384):
    """Betragsspektrum (Hann) eines Fensters ab 'start'; Rueckgabe Liste der Laenge N/2 (linear)."""
    seg = x[start:start + N]
    seg = seg + [0.0] * (N - len(seg))
    han = [0.5 - 0.5 * math.cos(2 * math.pi * i / N) for i in range(N)]
    f = fft([s * h for s, h in zip(seg, han)])
    return [abs(f[k]) * 2.0 / (N * 0.5) for k in range(N // 2)]


def db(v):
    return 20 * math.log10(max(v, 1e-12))


def spitzen(sp, sr, N, anzahl=10, bereich_db=50.0, fmin=20.0, fmax=None):
    """Lokale Maxima (Spitze groesser als die +-3 Nachbarn), parabolisch verfeinert. Liste (Hz, dB) nach Pegel absteigend."""
    fmax = fmax or sr / 2.0
    k0, k1 = max(3, int(fmin * N / sr)), min(len(sp) - 4, int(fmax * N / sr))
    top = max(sp[k0:k1 + 1]) if k1 > k0 else 1e-12
    out = []
    for k in range(k0, k1 + 1):
        v = sp[k]
        if v < top * 10 ** (-bereich_db / 20.0):
            continue
        if all(v >= sp[k + d] for d in (-3, -2, -1, 1, 2, 3)):
            a, b, c = math.log(max(sp[k - 1], 1e-12)), math.log(max(v, 1e-12)), math.log(max(sp[k + 1], 1e-12))
            den = a - 2 * b + c
            off = 0.5 * (a - c) / den if den != 0 else 0.0
            out.append(((k + off) * sr / N, db(v)))
    out.sort(key=lambda p: -p[1])
    return out[:anzahl]


def huellkurve(x, sr, ms=2.0, fenster_ms=10.0):
    """RMS ueber ein Fenster von fenster_ms im Raster ms, Liste in dB (das Fenster ist so lang, dass tiefe Sinuston-Nulldurchgaenge
    die Kurve nicht einbrechen lassen)."""
    hop = max(1, int(sr * ms / 1000.0))
    w = max(hop, int(sr * fenster_ms / 1000.0))
    return [10 * math.log10(max(1e-14, sum(v * v for v in x[i:i + w]) / w)) for i in range(0, max(1, len(x) - w + 1), hop)]


def huell_kennzahlen(x, sr, ms=2.0):
    """Anstieg (von -20 dB unter der Spitze bis zur Spitze, ms), Spitzenzeit, Abfall bis -20 und -40 dB (ms ab Spitze)."""
    h = huellkurve(x, sr, ms)
    ip = max(range(len(h)), key=lambda i: h[i])
    top = h[ip]
    i0 = ip
    while i0 > 0 and h[i0 - 1] > top - 20.0:
        i0 -= 1
    dec = {}
    for lim in (20.0, 40.0):
        j = ip
        while j < len(h) and h[j] > top - lim:
            j += 1
        dec[lim] = (j - ip) * ms if j < len(h) else None
    return (ip - i0) * ms, ip * ms, dec[20.0], dec[40.0]


def schwerpunkt_und_hoehen(sp, sr, N):
    """Spektralschwerpunkt (Hz) und Energieanteil ueber 3 kHz (Prozent) aus einem Betragsspektrum."""
    e = [v * v for v in sp]
    tot = sum(e) + 1e-30
    sc = sum((k * sr / N) * v for k, v in enumerate(e)) / tot
    hi = sum(v for k, v in enumerate(e) if k * sr / N >= 3000.0) / tot
    return sc, 100.0 * hi


def cent(f, ref):
    return 1200.0 * math.log2(f / ref)
