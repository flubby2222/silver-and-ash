"""Hoerprobe #1567, Runde 6: "waechter noch Dumpfer" (auch M aus Runde 5 reicht nicht).

    python -B bauen.py     schreibt r6-n-ruf.wav, r6-p-ruf.wav, wav.sha256

  N  derselbe Gesang wie heute (D1, Datei im Spiel), wie durch Stein gehoert: Tiefpass zweiter Ordnung, darunter etwas
     mehr Bauch, dazu ein dumpfer Gruftraum.
  P  der Chor selbst singt dunkler (neu gerechnet mit Runde 3/4): "a" mit tieferen Formanten, weicher Stimmansatz mit
     weniger Obertoenen, weniger Luft, kein Saengerformant, die tiefen Stimmen vorn; dazu ein sanfter Tiefpass.
Zeiten, Huellkurve, Ende auf "a" und Laenge wie D1; beide auf die Lautheit von heute gebracht.
"""
import hashlib
import importlib.util
import math
from pathlib import Path

HIER = Path(__file__).resolve().parent


def lade(name, pfad):
    spec = importlib.util.spec_from_file_location(name, pfad)
    modul = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(modul)
    return modul


r5 = lade("ruf_runde5", HIER.parent / "runde-5" / "bauen.py")     # Datei im Spiel lesen, Regal
r4 = lade("ruf_runde4", HIER.parent / "runde-4" / "bauen.py")
r3 = r4.r3
r1, r2, s, SR = r3.r1, r3.r2, r3.s, r3.SR

N_FILTER = {"tiefpass": 700.0, "bauch_db": 2.5, "raum": 0.22}
P_CHOR = {
    "a": (630.0, 1040.0, 2400.0, 2950.0),       # heute (680, 1120, 2550, 3100)
    "weich_hz": 550.0, "atem": 0.25, "glanz": 0.0, "hauch": 0.2,
    "stimmen": [(5, r2.E2, 1.25), (4, r2.H2, 0.8), (3, r2.E3, 0.38)],
    "tiefpass": 1400.0,
}


def bauch(x, db, ecke=260.0):
    """Unter `ecke` um db lauter (Tiefenregal aus dem Regal der Runde 5: alles um db heben, die Hoehen zurueck)."""
    g = s.lin(db)
    return [v * g for v in r5.regal(x, ecke, -db)]


def ende_weich(x):
    """Die letzten 0,45 s wie in Runde 3 auf null (der Raum darf nicht abreissen)."""
    m = s.n_of(0.45)
    for k in range(m):
        x[len(x) - m + k] *= (0.5 + 0.5 * math.cos(math.pi * k / m)) ** 1.5
    return x


def n_ruf(f=N_FILTER):
    x = r5.lies(r5.BASIS)
    x = s.svf(x, f["tiefpass"], 0.707, "lp")
    x = bauch(x, f["bauch_db"])
    nass = s.reverb(x, 0.9, size=1.3, damp_hz=900.0, tail=0.0, seed=21)[:len(x)]
    s.add_into(x, nass, 0, f["raum"])
    return ende_weich(x)


def p_ruf(c=P_CHOR, grund=None):
    """Der dunklere Chor: D1 aus Runde 4 mit anderem Vokal und weicheren Stimmen."""
    vorfaktor, _ = grund or r3.alt_wie_runde2()
    alt_a = r2.VOKALE["a"]
    r2.VOKALE["a"] = c["a"]
    try:
        fassung = {**r4.FASSUNGEN["r4-d1-ruf"],
                   **{k: c[k] for k in ("weich_hz", "atem", "glanz", "hauch", "stimmen")}}
        y, _ = r3.ruf(fassung, vorfaktor)
    finally:
        r2.VOKALE["a"] = alt_a
    if c["tiefpass"]:
        y = s.svf(y, c["tiefpass"], 0.707, "lp")
    return y


def schreibe(pfad, y, ziel):
    """Auf die lauteste-400-ms-Lautheit `ziel` bringen."""
    y = s.fade_edges(s.scale(y, 0.3 / max(map(abs, y))), 0.1, 5.0)
    for _ in range(8):
        s.write_wav(pfad, [y])
        fehlt = ziel - r1.momentan_neu(pfad)
        if abs(fehlt) < 0.05:
            break
        y = s.scale(y, s.lin(fehlt))
    assert max(map(abs, y)) <= s.lin(-1.5)
    return y


def main():
    ziel = r1.momentan_neu(r5.BASIS)
    laenge = len(r5.lies(r5.BASIS))
    for name, bau in (("r6-n-ruf", n_ruf), ("r6-p-ruf", p_ruf)):
        y = bau()
        assert len(y) == laenge
        pfad = HIER / f"{name}.wav"
        y = schreibe(pfad, y, ziel)
        print(f"{name}: {len(y) / SR:.2f} s, {r1.momentan_neu(pfad):.1f} LUFS (heute {ziel:.1f}), "
              f"Spitze {s.db(max(map(abs, y))):.1f} dBFS", flush=True)
    summen = [f"{hashlib.sha256(p.read_bytes()).hexdigest()}  {p.name}" for p in sorted(HIER.glob("r6-*.wav"))]
    (HIER / "wav.sha256").write_text("\n".join(summen) + "\n", encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
