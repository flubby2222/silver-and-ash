"""Rechnerische Probe der Stacheln von Schild B (#1355): liegt der Fussring jedes Stachels im Eisen der Platte?
Aufruf:  blender --background --python tools/models/schild_stachel_pruefen.py -- [fuss halb]
Ohne Zahlen gilt der Bau-Stand; mit Zahlen (z. B. .15 .016, der alte Stand) die Gegenprobe. Ausgabe: Ueberstand je Stachel in m."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import gegenstaende4 as g4  # noqa: E402

a = [float(x) for x in sys.argv[sys.argv.index("--") + 1:]] if "--" in sys.argv else []
ue = g4.stachel_fuesse(*a) if a else g4.stachel_fuesse()
print("STACHEL", " ".join(f"{u:+.4f}" for u in ue), "-> INNEN" if max(ue) <= 1e-9 else "-> FREI/AUSSEN")
sys.exit(0 if max(ue) <= 1e-9 else 1)
