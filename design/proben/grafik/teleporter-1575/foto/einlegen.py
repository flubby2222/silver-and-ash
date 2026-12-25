"""Legt zwei .glb als Teleporter in eine KOPIE des gebauten Spiels (nie ins Repository) und schreibt deren Pruefsummen neu (#1575).

Aufruf: python einlegen.py <Spiel-Debug-Ordner> <gesperrt.glb> <frei.glb>
"""
import os
import shutil
import sys

HIER = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HIER, "..", "..", "..", "..", "..", "tools", "models"))
sys.dont_write_bytecode = True
import checksums  # noqa: E402

spiel, zu, auf = sys.argv[1:4]
for quelle, name in ((zu, "teleporter_locked.glb"), (auf, "teleporter_unlocked.glb")):
    shutil.copyfile(quelle, os.path.join(spiel, "assets", "models", name))
checksums.write_lists(assets=os.path.join(spiel, "assets"))
