"""Runde 47 (Issue #907): Klick-Messung (Knacken und Knistern). Nur Standardbibliothek.

Idee: Ein Klick ist eine kurze breitbandige Energiespitze, die gegen ihre lokale Umgebung herausragt. Gemessen wird das Signal nach einem Hochpass (zweimal einpolig, 4 kHz,
also das, was den Klick ausmacht und die tiefe Musik nicht): je Sample der Betrag |hp| geteilt durch den Effektivwert von |hp| in den 40 ms davor und den 40 ms danach
(ohne die 0,7 ms um das Sample selbst). Das Verhaeltnis heisst hier "Klickzahl". Rauschen allein erreicht Klickzahlen von 4 bis 5; ein Sprung (Stufe) im Signal gibt
eine Klickzahl von 15 und mehr. Mit gemeldet: der Pegel der Spitze im Hochpass in dBFS (eine Klickzahl bei -120 dBFS hoert niemand), nach unten mit Boden -100 dBFS im Nenner.

Zusaetzlich "Knistern": Anzahl der Stellen je Sekunde mit Klickzahl >= KNISTERN_ZAHL (kleinere Klicks, aber dicht).
Aufruf als Werkzeug: python klick_r47.py <datei.ogg|wav> [...]   (dekodiert mit ffmpeg, meldet je Kanal)
"""
import array
import math
import subprocess
import sys

SR = 44100
FC = 4000.0
FENSTER_S = 0.04
LUECKE_S = 0.0007
BODEN_DB = -100.0
KNISTERN_ZAHL = 7.0


def lade(pfad, kanaele=2):
    cmd = ["ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(pfad).replace("\\", "/"), "-f", "f32le", "-ac", str(kanaele), "-ar", str(SR), "-"]
    raw = subprocess.run(cmd, capture_output=True, check=True).stdout
    a = array.array("f")
    a.frombytes(raw)
    return [a[c::kanaele] for c in range(kanaele)]


def hochpass(x, fc=FC, stufen=2, kreis=True):
    """Hochpass; kreis: der Filter wird mit dem Ende der Datei vorgewaermt (Schleife), sonst taucht am Dateianfang ein falscher Klick auf (Einschwingen aus 0)."""
    a = math.exp(-2.0 * math.pi * fc / SR)
    vor = int(0.25 * SR) if kreis else 0
    y = x
    for _ in range(stufen):
        out = array.array("f", bytes(4 * len(y)))
        s = px = 0.0
        src = (list(y[-vor:]) if vor else []) + list(y)
        for i, v in enumerate(src):
            s = a * (s + v - px)
            px = v
            if i >= vor:
                out[i - vor] = s
        y = out
    return y


def klickzahlen(hp, kreis=True):
    """Liste der Klickzahlen je Sample (Betrag / lokaler Effektivwert). kreis: Schleife (Naht wird mitgemessen)."""
    n = len(hp)
    w = int(FENSTER_S * SR)
    g = int(LUECKE_S * SR)
    boden2 = (10 ** (BODEN_DB / 20.0)) ** 2
    if kreis:
        y = hp[-(w + g + 2):] + hp + hp[:w + g + 2]
        off = w + g + 2
    else:
        y = hp
        off = 0
    pre = [0.0] * (len(y) + 1)
    acc = 0.0
    for i, v in enumerate(y):
        acc += v * v
        pre[i + 1] = acc
    out = array.array("f", bytes(4 * n))
    for i in range(n):
        j = i + off
        lo0, lo1 = max(0, j - g - w), max(0, j - g)
        hi0, hi1 = min(len(y), j + g + 1), min(len(y), j + g + 1 + w)
        s = (pre[lo1] - pre[lo0]) + (pre[hi1] - pre[hi0])
        cnt = (lo1 - lo0) + (hi1 - hi0)
        loc = s / cnt if cnt else 0.0
        out[i] = abs(y[j]) / math.sqrt(loc + boden2)
    return out


def stellen(hp, zahl, schwelle_db=-110.0, merge_s=0.005, kreis=True):
    """Stellen (Zeit s, Klickzahl, Spitzenpegel dBFS im Hochpass) mit Klickzahl >= zahl und Spitze >= schwelle_db; nahe Treffer (merge_s) werden zusammengefasst."""
    kz = klickzahlen(hp, kreis)
    pmin = 10 ** (schwelle_db / 20.0)
    m = int(merge_s * SR)
    res = []
    last = -10 ** 9
    for i, z in enumerate(kz):
        if z >= zahl and abs(hp[i]) >= pmin:
            if i - last > m:
                res.append([i / SR, z, abs(hp[i])])
            else:
                if z > res[-1][1]:
                    res[-1][1] = z
                    res[-1][0] = i / SR
                res[-1][2] = max(res[-1][2], abs(hp[i]))
            last = i
    return [(t, z, 20 * math.log10(max(p, 1e-12))) for t, z, p in res]


def messen(st, zahl_klick=12.0, kreis=True):
    """st: Liste von Kanaelen. Gibt je Kanal: groesste Klickzahl (mit Zeit und Pegel), Zahl der Klicks (>= zahl_klick), Knistern je Sekunde (>= KNISTERN_ZAHL)."""
    res = []
    for c in st:
        hp = hochpass(c, kreis=kreis)
        kz = klickzahlen(hp, kreis)
        i = max(range(len(kz)), key=kz.__getitem__)
        n = len(c)
        kn = stellen(hp, KNISTERN_ZAHL, kreis=kreis)
        kl = [s for s in kn if s[1] >= zahl_klick]
        res.append(dict(max_zahl=round(kz[i], 2), max_t=round(i / SR, 4), max_pegel_db=round(20 * math.log10(max(abs(hp[i]), 1e-12)), 1),
                        klicks=len(kl), knistern_je_s=round(len(kn) / (n / SR), 3), stellen=kl, knisterstellen=kn))
    return res


if __name__ == "__main__":
    for d in sys.argv[1:]:
        for ci, r in enumerate(messen(lade(d))):
            print(d, "Kanal", ci, {k: v for k, v in r.items() if k not in ("stellen", "knisterstellen")})
            for t, z, p in r["stellen"][:40]:
                print("   %.4f s  Klickzahl %.1f  Spitze %.1f dBFS" % (t, z, p))
