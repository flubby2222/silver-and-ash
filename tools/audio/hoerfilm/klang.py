#!/usr/bin/env python3
"""Bausteine fuer Hoerprobe-Klaenge (auf tools/audio/synth.py): Metallmoden, sauberes Ende, Lautheit, WAV schreiben.

    import klang as k
    x = k.moden(n, [(1318.5, 0.16, 1.0)], rng)
    x = k.fertig(x, 0.45, ausklang=0.1, ziel_l100=-19.0, spitze=-4.0)
    k.schreibe_alle(ordner, {"silber-a": bau_a})      # WAVs und wav.sha256
"""
import hashlib
import math
import sys
import wave
from array import array
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import synth as s  # noqa: E402

SR = s.SR


def rausch(sek, rng):
    return s.white(s.n_of(sek), rng)


def schicht(ziel, x, pegel_db, ab=0.0):
    """x auf Spitze 1 bringen und mit pegel_db ab Sekunde `ab` in ziel mischen."""
    s.add_into(ziel, s.normalize(x, 1.0), s.n_of(ab), s.lin(pegel_db))


def moden(n, liste, rng, anstieg=0.0005):
    """Teiltoene [(Hz, Abfall tau s, Pegel)] mit zufaelliger Phase: Metall, Glocke."""
    out = s.zeros(n)
    an = max(1, s.n_of(anstieg))
    for f, tau, g in liste:
        ph = rng.uniform(0, 6.28)
        w = 2 * math.pi * f / SR
        for i in range(n):
            e = math.exp(-i / (tau * SR)) * min(1.0, i / an)
            if e < 1e-5 and i > an:
                break
            out[i] += g * e * math.sin(w * i + ph)
    return out


def l100(x):
    w = min(len(x), s.n_of(0.1))
    q = [v * v for v in x]
    lauf = sum(q[:w])
    top = lauf
    for i in range(w, len(q)):
        lauf += q[i] - q[i - w]
        top = max(top, lauf)
    return 10 * math.log10(top / w + 1e-12)


def pegeln(x, ziel_l100, spitze):
    """Lautheit im lautesten 100-ms-Fenster auf ziel_l100, Spitze hoechstens spitze (notfalls weich saettigen)."""
    antrieb = 0.0
    for _ in range(60):
        y = s.normalize(x, s.lin(spitze))
        if antrieb:
            y = s.normalize([math.tanh(antrieb * v) for v in s.normalize(x, 1.0)], s.lin(spitze))
        ist = l100(y)
        if ist >= ziel_l100 - 0.15:
            return s.scale(y, s.lin(min(0.0, ziel_l100 - ist)))
        antrieb = antrieb * 1.12 if antrieb else 1.1
    raise SystemExit("Lautheit nicht erreichbar")


def fertig(x, laenge, ausklang, ziel_l100, spitze):
    """Gleichanteil weg, auf Laenge bringen, weich (Kosinus) auf null, letzte 55 ms still, Pegel setzen."""
    x = s.hp1(s.pad(x, s.n_of(laenge))[:s.n_of(laenge)], 28.0)
    n = len(x)
    a = s.n_of(ausklang)
    stille = s.n_of(0.012)
    for i in range(a):
        x[n - stille - a + i] *= 0.5 * (1 + math.cos(math.pi * i / a))
    for i in range(n - stille, n):
        x[i] = 0.0
    return pegeln(x, ziel_l100, spitze)


def schreibe(pfad, x):
    with wave.open(str(pfad), "wb") as w:
        w.setparams((1, 2, SR, 0, "NONE", "NONE"))
        w.writeframes(array("h", (round(max(-1.0, min(1.0, v)) * 32767) for v in x)).tobytes())


def schreibe_alle(ordner, klaenge):
    """klaenge: {name: Erzeuger}. Schreibt <name>.wav und wav.sha256 (zwei Laeufe: dieselben Summen)."""
    summen = []
    for name, bau in klaenge.items():
        pfad = Path(ordner) / f"{name}.wav"
        schreibe(pfad, bau())
        summen.append(f"{hashlib.sha256(pfad.read_bytes()).hexdigest()}  {pfad.name}")
        print(summen[-1])
    (Path(ordner) / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")
