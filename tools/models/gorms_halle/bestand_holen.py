"""Holt die abgenommenen, noch nicht eingebauten Props fuer Gorms Halle unveraendert aus ihren Commits nach tmp/gorms_halle/.

Einzige Aenderung: leere Ankerknoten (Kerzengruppe) fallen weg, das Spiel liest keine verschachtelten Knoten.
Aufruf aus der Wurzel des Repositorys: python tools/models/gorms_halle/bestand_holen.py
"""
import json
import os
import struct
import subprocess

QUELLEN = [
    ("73995565", "design/proben/grafik/props-paket5-1521/modell/kerzengruppe.glb"),       # Props 5, #1521
    ("73995565", "design/proben/grafik/props-paket5-1521/modell/tonkrug.glb"),
    ("07bcdd59", "design/proben/grafik/zerbrochen-1533/modell/sarg.glb"),                 # #1533
    ("47275b24", "assets/models/prop_fass.glb"),                                          # Props 1, #1443, gekuerzt
    ("47275b24", "assets/models/prop_eimer.glb"),
    ("47275b24", "assets/models/prop_stuhl_broken.glb"),
    ("47275b24", "assets/models/prop_kerzenstaender.glb"),
    ("47275b24", "assets/models/prop_urne.glb"),
]
# Im Spiel anders benannt: Tonkrug (#1867) und Kerzengruppe (#1544) sind Props und heissen wie alle prop_*.
UMBENANNT = {"kerzengruppe.glb": "prop_kerzengruppe.glb", "tonkrug.glb": "prop_tonkrug.glb"}
ZIEL = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "tmp", "gorms_halle"))


def ohne_anker(roh):
    n = struct.unpack("<I", roh[12:16])[0]
    j = json.loads(roh[20:20 + n])
    if not any("children" in k for k in j["nodes"]):
        return roh
    j["nodes"] = [{a: b for a, b in k.items() if a != "children"} for k in j["nodes"] if "mesh" in k]
    j["scenes"] = [{**j["scenes"][0], "nodes": list(range(len(j["nodes"])))}]
    text = json.dumps(j, separators=(",", ":")).encode()
    text += b" " * (-len(text) % 4)
    rest = roh[20 + n:]
    return struct.pack("<4sII", b"glTF", 2, 20 + len(text) + len(rest)) + struct.pack("<I4s", len(text), b"JSON") + text + rest


os.makedirs(ZIEL, exist_ok=True)
for commit, pfad in QUELLEN:
    roh = subprocess.run(["git", "show", "%s:%s" % (commit, pfad)], check=True, stdout=subprocess.PIPE).stdout
    name = os.path.basename(pfad)
    with open(os.path.join(ZIEL, UMBENANNT.get(name, name)), "wb") as f:
        f.write(ohne_anker(roh))
    print(commit, pfad)
