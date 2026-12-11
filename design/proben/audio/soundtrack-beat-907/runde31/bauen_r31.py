"""Runde 31 (Issue #907): Neustart. Basis = musik-boss ("Basspuls", 120 BPM), dazu genau sechs Klaenge (klang_r31.py).

Aufruf (Pfade im Format D:/...):
  python bauen_r31.py --tmp <ordner> --aus <ordner> --basis <basis120.pkl> [--was kampf|klaenge|basis|alles] [--fassung 1,2,3] [--stems]

Alle drei Kampf-Fassungen benutzen DIESELBEN sechs Klang-Funktionen mit denselben Parametern und dieselbe Basis; sie unterscheiden sich nur in
Rhythmus (Muster je Stimme) und Aufbau (wann welche Stimme ueber der Basis steht). 120 BPM: Takt 2,0 s, Schritt (Sechzehntel) 0,125 s.

Fassung 1  Vierviertel-Puls: Kick auf jedem Viertel, Snare auf 2 und 4, Hi-Hat auf den Zwischenschlaegen, Bass ein Ton je Takt, Gitarre gedaempfte Achtel.
Fassung 2  Halftime mit schwerem Backbeat: Kick auf 1 und dem Und von 3, Snare nur auf 3 (gemeinsam mit einem offenen Gitarrenakkord), Bass zwei Halbtakt-Toene.
Fassung 3  Gebrochen und synkopiert: Kick/Gitarre auf 1, 4, 7, 11, 14 (Sechzehntel-Schritte), Snare verschoben mit Geisterschlaegen, Hi-Hat in Sechzehnteln,
           Lead laeuft in Achteln und steht vorn.
"""
import argparse
import hashlib
import json
import math
import pickle
import subprocess
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
sys.path.insert(0, str(HERE.parents[4] / "tools" / "audio"))

import basis31 as B  # noqa: E402
import klang_r31 as KL  # noqa: E402
from musik_erzeugen import pan  # noqa: E402
from synth import SR, lin, n_of, reverb, write_wav  # noqa: E402

BPM = 120
BAR = 240.0 / BPM          # 2,0 s
STEP = BAR / 16.0          # 0,125 s
BARS = 34                  # 32 Takte Stueck, 1 Takt Schlussakkord, 1 Takt Ausklang der Basis
SCHLUSS = 32               # Takt (0-basiert) des Schlussakkords

# --- Muster -----------------------------------------------------------------------------------------------------------------------------------
# Schlagwerk als 16 Zeichen (ein Zeichen je Sechzehntel, 0-9 = Anschlag, '.' = nichts)
DRUMS = {
    1: dict(kick="9...9...9...9...", snare="....9.......9...", hat="..7...7...7...7."),
    2: dict(kick="9.........7.....", snare="........9.......", hat="5.3.5.3.5.3.5.3."),
    3: dict(kick="9..7..9...7..8..", snare="....9......8..4.", hat="9353735393537353"),
}
FILL = {     # Fuell-Takte (Snare-Wirbel), ersetzen das Snare-Muster dieses Takts
    1: "..........345789", 2: "........9..9.99.9", 3: "....9...5.6.7.89",
}
# Bass: (Schritt, Laenge in Schritten, Halbtonschritte ueber dem Bass-Grundton); Bass-Grundton = Grundton der Basis minus eine Oktave
BASS = {
    1: [(0, 16, 0)],
    2: [(0, 8, 0), (8, 8, 7)],
    3: [(0, 6, 0), (6, 4, 0), (10, 6, 7)],
}
# Gitarre: (Schritt, Art, Anschlag); Art gp = gedaempft, go = offen; Tonhoehe = Grundton der Basis (wie in Runde 28)
def gitarre_muster(f, k):
    if f == 1:
        if k % 4 == 0:
            return [(0, "go", 9)] + [(s, "gp", 7) for s in range(4, 16, 2)]
        return [(s, "gp", 9 if s == 0 else 7) for s in range(0, 16, 2)]
    if f == 2:
        return [(0, "go", 9), (8, "go", 9), (14, "gp", 6)]
    return [(0, "gp", 9), (3, "gp", 7), (6, "go", 8), (10, "gp", 7), (13, "gp", 8)]


# Lead: (Schritt, Laenge, Akkordton r/t/f/o); Tonhoehe = Grundton + 24 + (0 | Terz 3 oder 4 | 7 | 12)
LEAD = {
    1: ([(0, 8, "f"), (8, 8, "t")], [(0, 12, "o"), (12, 4, "f")]),
    2: ([(0, 16, "f")], [(0, 8, "t"), (8, 8, "r")]),
    3: ([(0, 2, "r"), (2, 1, "t"), (3, 3, "f"), (6, 2, "t"), (8, 2, "r"), (10, 1, "t"), (11, 2, "f"), (13, 3, "o")],
        [(0, 3, "o"), (3, 1, "f"), (4, 2, "t"), (6, 2, "f"), (8, 4, "o"), (12, 2, "f"), (14, 2, "t")]),
}

# Aufbau: Takte (0-basiert, einschliesslich) in denen eine Stimme ueber der Basis spielt
AKTIV = {
    1: dict(hat=[(2, 15), (20, 31)], kick=[(4, 15), (20, 23), (26, 31)], snare=[(6, 15), (20, 23), (26, 31)], bass=[(8, 15), (18, 31)],
            gitarre=[(12, 15), (18, 23), (26, 31)], lead=[(16, 17), (20, 23), (26, 31)]),
    2: dict(gitarre=[(2, 15), (20, 31)], bass=[(4, 15), (18, 27), (30, 31)], kick=[(8, 15), (20, 31)], snare=[(8, 15), (20, 31)],
            hat=[(10, 15), (20, 31)], lead=[(16, 19), (20, 27), (30, 31)]),
    3: dict(kick=[(0, 15), (20, 27), (30, 31)], hat=[(0, 15), (20, 27), (30, 31)], snare=[(2, 15), (20, 27), (30, 31)],
            lead=[(4, 15), (18, 31)], gitarre=[(6, 15), (16, 17), (20, 31)], bass=[(10, 15), (20, 27), (30, 31)]),
}
FUELL = {1: (15, 29, 31), 2: (15, 27, 31), 3: (15, 27, 31)}        # Takte mit Snare-Wirbel
STIMMEN = ("kick", "snare", "hat", "bass", "gitarre", "lead")

# Pegel: Ziel je Klang vor der Mischung, in dBFS auf der Skala der Basis (Basis: Mittel -24 dBFS, Spitze -1,5 dBFS). Anschlagklaenge nach Spitze,
# gehaltene nach Effektivwert ueber die Tondauer. Ein Wert je Klang, in allen Fassungen gleich.
ZIEL = {"kick": ("spitze", -7.5), "snare": ("spitze", -9.5), "hat": ("spitze", -8.5), "gp": ("spitze", -13.5), "go": ("spitze", -13.5),
        "bass": ("rms", -19.0), "lead": ("rms", -25.0)}
PAN = dict(kick=0.0, snare=0.0, hat=0.4, bass=0.0, gitarre=-0.3, lead=0.3)
SEND = dict(kick=0.0, snare=0.5, hat=0.1, bass=0.0, gitarre=0.25, lead=0.4)
DUCK_DB, DUCK_TAU = 2.5, 0.11


def grundton(taktindex):
    return B.WURZELN[taktindex % 16]


def terz(r):
    return 3 if r in (40, 45) else 4


# --- Klaenge ----------------------------------------------------------------------------------------------------------------------------------
class Klaenge:
    """Rendert jeden Klang einmal und merkt ihn sich; Pegel nach ZIEL (ein Faktor je Klang-Art, nicht je Ton)."""

    def __init__(self):
        self.roh, self.g = {}, {}

    def _art(self, key):
        return key.split(":")[0]

    def hole(self, key):
        if key not in self.roh:
            a = key.split(":")
            if a[0] == "kick":
                x = KL.kick()
            elif a[0] == "snare":
                x = KL.snare()
            elif a[0] == "hat":
                x = KL.hihat()
            elif a[0] == "gp":
                x = KL.gitarre_gedaempft(int(a[1]))
            elif a[0] == "go":
                x = KL.gitarre_offen(int(a[1]))
            elif a[0] == "bass":
                x = KL.bass(int(a[1]), int(a[2]) * STEP + 0.05)
            else:
                x = KL.lead(int(a[1]), int(a[2]) * STEP + 0.05)
            self.roh[key] = x
        return self.roh[key]

    def faktor(self, key):
        art = self._art(key)
        if art not in self.g:
            x = self.hole(key)
            wie, db = ZIEL[art]
            if wie == "spitze":
                ist = 20 * math.log10(max(abs(v) for v in x))
            else:
                ist = 10 * math.log10(sum(v * v for v in x) / len(x))
            self.g[art] = lin(db - ist)
        return self.g[art]


# --- Ereignisse ---------------------------------------------------------------------------------------------------------------------------------
def bass_ereignisse(f, k, rb):
    r = grundton(rb) - 12
    return [(s * STEP, "bass:%d:%d" % (r + iv, ln), 0.9) for s, ln, iv in BASS[f]]


def lead_ereignisse(f, k, rb):
    r = grundton(rb) + 24
    iv = {"r": 0, "t": terz(grundton(rb)), "f": 7, "o": 12}
    return [(s * STEP, "lead:%d:%d" % (r + iv[c], ln), 0.9) for s, ln, c in LEAD[f][k % 2]]


def gitarre_ereignisse(f, k, rb):
    return [(s * STEP, "%s:%d" % (art, grundton(rb)), v / 9.0) for s, art, v in gitarre_muster(f, k)]


def drum_ereignisse(f, voice, snare_fuell=False, vorlage=None):
    m = vorlage or DRUMS[f][voice]
    if voice == "snare" and snare_fuell:
        m = FILL[f]
    return [(i * STEP, voice, int(c) / 9.0) for i, c in enumerate(m) if c != "."]


def takt_ereignisse(f, voice, k, rb, fuell=False):
    if voice in ("kick", "snare", "hat"):
        return drum_ereignisse(f, voice, fuell and voice == "snare")
    return {"bass": bass_ereignisse, "gitarre": gitarre_ereignisse, "lead": lead_ereignisse}[voice](f, k, rb)


def stueck_ereignisse(f):
    """Alle Ereignisse eines Stuecks: dict Stimme -> Liste (Zeit in s, Klang-Schluessel, Anschlag)."""
    ev = {v: [] for v in STIMMEN}
    for v in STIMMEN:
        for a, e in AKTIV[f][v]:
            for k in range(a, e + 1):
                for t, key, g in takt_ereignisse(f, v, k, k, fuell=k in FUELL[f]):
                    ev[v].append((k * BAR + t, key, g))
    # Schlussakkord: alle sechs Klaenge auf der Eins von Takt 33 (Index 32)
    t0, rb = SCHLUSS * BAR, 0
    ev["kick"].append((t0, "kick", 1.0))
    ev["snare"].append((t0, "snare", 1.0))
    ev["hat"].append((t0, "hat", 1.0))
    ev["gitarre"].append((t0, "go:%d" % grundton(rb), 1.0))
    ev["bass"].append((t0, "bass:%d:16" % (grundton(rb) - 12), 0.9))
    ev["lead"].append((t0, "lead:%d:16" % (grundton(rb) + 24 + 7), 0.9))
    for v in STIMMEN:
        ev[v].sort()
    return ev


# --- Mischung ---------------------------------------------------------------------------------------------------------------------------------
def legen(dst, src, t, g):
    i0 = int(round(t * SR))
    if i0 >= len(dst):
        return
    e = min(len(dst), i0 + len(src))
    dst[i0:e] = [d + s * g for d, s in zip(dst[i0:e], src)]


def stem_rendern(ev, kl, n):
    out = [0.0] * n
    for t, key, g in ev:
        legen(out, kl.hole(key), t, g * kl.faktor(key))
    return out


def basis_laden(pfad):
    d = pickle.loads(Path(pfad).read_bytes())
    return d["l"], d["r"]


def kampf_mischen(f, basis, stems=None):
    """Rueckgabe: (links, rechts, stems dict Stimme -> (l, r), ereignisse)."""
    n = n_of(BARS * BAR)
    kl = Klaenge()
    ev = stueck_ereignisse(f)
    mono = {v: stem_rendern(ev[v], kl, n) for v in STIMMEN}
    bl, br = basis
    nb = len(bl)
    reps = n // nb + 2
    # Duck der Basis unter jedem Kick
    duck = [1.0] * n
    d0 = DUCK_DB
    for t, _k, g in ev["kick"]:
        i0 = int(t * SR)
        for j in range(min(n - i0, int(0.5 * SR))):
            w = 1.0 - (1.0 - lin(-d0 * g)) * math.exp(-(j / SR) / DUCK_TAU)
            if w < duck[i0 + j]:
                duck[i0 + j] = w
    L = [a * d for a, d in zip((bl * reps)[:n], duck)]
    R = [a * d for a, d in zip((br * reps)[:n], duck)]
    send = [0.0] * n
    st = {}
    for v in STIMMEN:
        l, r = pan(mono[v], PAN[v])
        st[v] = (l, r)
        for i in range(n):
            L[i] += l[i]
            R[i] += r[i]
        s = SEND[v]
        if s:
            send = [a + b * s for a, b in zip(send, mono[v])]
    wl = reverb(send, rt60=1.3, size=1.0, damp_hz=4000.0, tail=0.5, seed=8)[:n]
    wr = reverb(send, rt60=1.3, size=1.0, damp_hz=4000.0, tail=0.5, seed=9)[:n]
    g = lin(-10.0)
    L = [a + g * b for a, b in zip(L, wl)]
    R = [a + g * b for a, b in zip(R, wr)]
    # Ausblenden der Basis im letzten Takt-Block: ab Takt 33 Anfang, Kosinus ueber 3,5 s
    a0, a1 = n_of((SCHLUSS + 0.25) * BAR), n
    for i in range(a0, a1):
        w = 0.5 + 0.5 * math.cos(math.pi * (i - a0) / (a1 - a0))
        L[i] *= w
        R[i] *= w
    f0 = n_of(0.01)
    for i in range(f0):
        L[i] *= i / f0
        R[i] *= i / f0
    return L, R, st, ev


# --- Messen und Schreiben -----------------------------------------------------------------------------------------------------------------------
def lufs(pfad):
    p = subprocess.run(["ffmpeg", "-nostdin", "-hide_banner", "-i", pfad, "-af", "ebur128=peak=true", "-f", "null", "-"], capture_output=True, text=True)
    t = p.stderr.split("Summary:")[-1]
    import re
    i = re.search(r"I:\s*(-?[\d.]+) LUFS", t)
    lra = re.search(r"LRA:\s*(-?[\d.]+) LU", t)
    pk = re.search(r"Peak:\s*(-?[\d.]+) dBFS", t)
    return (float(i.group(1)) if i else None, float(lra.group(1)) if lra else None, float(pk.group(1)) if pk else None)


def normieren(chans, ziel_lufs, tmp, name, spitze_max=-1.5):
    """Verstaerkung so, dass die integrierte Lautheit ziel_lufs erreicht; wird die Spitze zu hoch, gilt die Spitzengrenze."""
    w = Path(tmp) / (name + "-roh.wav")
    write_wav(w, chans)
    i, _lra, pk = lufs(str(w).replace("\\", "/"))
    g = ziel_lufs - i
    if pk + g > spitze_max:
        g = spitze_max - pk
    w.unlink()
    return [[v * lin(g) for v in c] for c in chans], i, pk, g


def ogg_schreiben(chans, ziel_ogg, tmp, sha=True):
    w = Path(tmp) / (Path(ziel_ogg).stem + ".wav")
    write_wav(w, chans)
    h = hashlib.sha256(w.read_bytes()).hexdigest()
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", str(w), "-c:a", "libvorbis", "-q:a", "5", "-map_metadata", "-1", str(ziel_ogg)], check=True)
    if sha:
        Path(ziel_ogg).with_name("wav-" + Path(ziel_ogg).stem + ".sha256").write_text("%s  %s.wav\n" % (h, Path(ziel_ogg).stem))
    return w


def kampf_bauen(f, basis, aus, tmp, stems=False):
    L, R, st, ev = kampf_mischen(f, basis)
    (L, R), i, pk, g = normieren([L, R], -23.0, tmp, "kampf%d" % f)
    print("Fassung %d: roh %.1f LUFS, Spitze %.1f dBFS, Verstaerkung %.1f dB" % (f, i, pk, g), flush=True)
    ziel = Path(aus) / ("kampf-r31-%d.ogg" % f)
    w = ogg_schreiben([L, R], ziel, tmp)
    if stems:
        gl = lin(g)
        sd = Path(tmp) / ("stems%d" % f)
        sd.mkdir(exist_ok=True)
        n_ = len(L)
        write_wav(sd / "basis.wav", [[x * gl for x in (basis[0] * 3)[:n_]], [x * gl for x in (basis[1] * 3)[:n_]]])
        for v in STIMMEN:
            write_wav(sd / (v + ".wav"), [[x * gl for x in st[v][0]], [x * gl for x in st[v][1]]])
    json.dump({v: [(round(t, 4), k, round(gg, 3)) for t, k, gg in ev[v]] for v in STIMMEN}, open(Path(tmp) / ("ereignisse%d.json" % f), "w"))
    return w


# --- Einzelproben -------------------------------------------------------------------------------------------------------------------------------
PROBEN = {     # Stimme -> Takte (Fassung, Takt-Index fuer die Muster-Paritaet, Takt der Basis fuer die Akkorde)
    "kick": [(1, 0, 0), (1, 1, 1), (2, 2, 2), (3, 3, 3)],
    "snare": [(1, 0, 0), (1, 1, 1), (2, 2, 2), (3, 3, 3)],
    "hihat": [(1, 0, 0), (1, 1, 1), (2, 2, 2), (3, 3, 3)],
    "bass": [(1, 0, 0), (2, 1, 4), (3, 2, 6), (1, 3, 8)],
    "gitarre": [(1, 0, 0), (1, 1, 4), (2, 2, 6), (3, 3, 8)],
    "lead": [(1, 0, 0), (1, 1, 1), (3, 2, 4), (3, 3, 6)],
}


def probe_bauen(name, aus, tmp, ziel_lufs=-20.0):
    voice = "hat" if name == "hihat" else name
    kl = Klaenge()
    n = n_of(4 * BAR + 1.8)
    ev = []
    for j, (f, k, rb) in enumerate(PROBEN[name]):
        for t, key, g in takt_ereignisse(f, voice, k, rb, fuell=False):
            ev.append((j * BAR + t, key, g))
    x = stem_rendern(ev, kl, n)
    (x,), i, pk, g = normieren([x], ziel_lufs, tmp, "probe-" + name, spitze_max=-1.5)
    f0, f1 = n_of(0.005), n_of(0.4)
    for j in range(f0):
        x[j] *= j / f0
    for j in range(f1):
        x[n - 1 - j] *= 0.5 - 0.5 * math.cos(math.pi * j / f1)
    ogg_schreiben([x], Path(aus) / ("klang-%s.ogg" % name), tmp, sha=False)
    print("klang-%s: roh %.1f LUFS, Verstaerkung %.1f dB, Laenge %.1f s" % (name, i, g, n / SR), flush=True)


def basis_probe(basis, aus, tmp, sek=15.0):
    bl, br = basis
    n = n_of(sek)
    L, R = list(bl[:n]), list(br[:n])
    f0, f1 = n_of(0.01), n_of(0.5)
    for j in range(f0):
        L[j] *= j / f0
        R[j] *= j / f0
    for j in range(f1):
        w = 0.5 - 0.5 * math.cos(math.pi * j / f1)
        L[n - 1 - j] *= w
        R[n - 1 - j] *= w
    (L, R), i, pk, g = normieren([L, R], -23.0, tmp, "probe-basis")
    ogg_schreiben([L, R], Path(aus) / "klang-basis.ogg", tmp, sha=False)
    print("klang-basis: roh %.1f LUFS, Verstaerkung %.1f dB" % (i, g), flush=True)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--tmp", required=True)
    ap.add_argument("--aus", required=True)
    ap.add_argument("--basis", required=True)
    ap.add_argument("--was", default="alles", choices=["alles", "kampf", "klaenge", "basis"])
    ap.add_argument("--fassung", default="1,2,3")
    ap.add_argument("--stems", action="store_true")
    a = ap.parse_args()
    Path(a.aus).mkdir(parents=True, exist_ok=True)
    Path(a.tmp).mkdir(parents=True, exist_ok=True)
    basis = basis_laden(a.basis)
    if a.was in ("alles", "basis"):
        basis_probe(basis, a.aus, a.tmp)
    if a.was in ("alles", "klaenge"):
        for name in PROBEN:
            probe_bauen(name, a.aus, a.tmp)
    if a.was in ("alles", "kampf"):
        for f in [int(x) for x in a.fassung.split(",")]:
            kampf_bauen(f, basis, a.aus, a.tmp, a.stems)


if __name__ == "__main__":
    main()
