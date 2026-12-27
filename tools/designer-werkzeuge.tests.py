"""Pruefung fuer die Designer-Werkzeuge aus Issue #500: zwei-lauf-vergleich.py, models/check_closed.py ueber einen
Ordner und blender-start.py. Jedes hat seine Gegenprobe: ein eingebauter Unterschied, ein geoeffnetes Modell, ein
fehlerhaftes Blender-Skript. Alles liegt unter tmp/t, in Ordnern mit Leerzeichen.

Aufruf: python tools/designer-werkzeuge.tests.py
Die Blender-Faelle brauchen ein installiertes Blender (ein paar Sekunden je Fall) und werden sonst uebersprungen.
ZL_SKRIPT, CC_SKRIPT, BS_SKRIPT=<Datei> pruefen eine andere Fassung (Gegenprobe: eine Pruefung in einer Kopie
ausbauen, ein Fall muss rot werden).
"""

import importlib.util
import json
import os
import struct
import subprocess
import sys
import unittest
from pathlib import Path

WERKZEUGE = Path(__file__).resolve().parent
sys.path.insert(0, str(WERKZEUGE))
import arbeitsordner  # noqa: E402  (temp files go to tmp/t of this worktree)

ZWEI_LAUF = os.environ.get("ZL_SKRIPT") or str(WERKZEUGE / "zwei-lauf-vergleich.py")
CHECK_CLOSED = os.environ.get("CC_SKRIPT") or str(WERKZEUGE / "models" / "check_closed.py")
BLENDER_START = os.environ.get("BS_SKRIPT") or str(WERKZEUGE / "blender-start.py")

_spec = importlib.util.spec_from_file_location("blender_start", BLENDER_START)
blender_start = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(blender_start)
BLENDER = blender_start.blender_finden(None)


def starten(skript, *teile, umgebung=None):
    # The tool starts with normal priority, whatever runs these tests: a low one would be inherited by Blender and hide
    # a launcher that no longer lowers it.
    lauf = subprocess.run([sys.executable, "-X", "utf8", skript, *map(str, teile)], capture_output=True,
                          encoding="utf-8", errors="replace", timeout=300, env=dict(os.environ, **(umgebung or {})),
                          creationflags=getattr(subprocess, "NORMAL_PRIORITY_CLASS", 0))
    return lauf.returncode, lauf.stdout + lauf.stderr


class Basis(unittest.TestCase):
    def setUp(self):
        self.ordner = Path(arbeitsordner.neu("designer werkzeuge "))

    def skript(self, name, text):
        pfad = self.ordner / name
        pfad.write_text(text, encoding="utf-8")
        return pfad


ERZEUGER = """import os, sys
aus = sys.argv[1]
os.makedirs(os.path.join(aus, "unter ordner"), exist_ok=True)
open(os.path.join(aus, "gleich.bin"), "wb").write(b"immer derselbe Inhalt")
open(os.path.join(aus, "unter ordner", "klang.wav"), "wb").write({klang})
"""


class ZweiLauf(Basis):
    def vergleich(self, klang, *optionen):
        erzeuger = self.skript("erzeuger.py", ERZEUGER.format(klang=klang))
        return starten(ZWEI_LAUF, "--arbeit", self.ordner / "arbeit", *optionen, "--", sys.executable, erzeuger, "{aus}")

    def test_bitgleich(self):
        code, text = self.vergleich('b"ton"')
        self.assertEqual(0, code, text)
        self.assertIn("BITGLEICH: 2 Datei(en)", text)

    def test_eingebauter_unterschied_wird_gemeldet(self):
        code, text = self.vergleich("os.urandom(16)")
        self.assertEqual(1, code, text)
        self.assertIn("NICHT BITGLEICH: 1 von 2", text)
        self.assertIn("verschieden: unter ordner/klang.wav", text)
        self.assertNotIn("verschieden: gleich.bin", text)

    def test_ausgenommenes_muster_zaehlt_nicht(self):
        code, text = self.vergleich("os.urandom(16)", "--ohne", "*.wav")
        self.assertEqual(0, code, text)
        self.assertIn("Ausgenommen durch --ohne: 1", text)

    def test_pfad_des_ausgabeordners_ist_in_beiden_laeufen_derselbe(self):
        code, text = self.vergleich('aus.encode("utf-8")')
        self.assertEqual(0, code, text)

    def test_zweiter_aufruf_nimmt_einen_neuen_ordner(self):
        self.vergleich('b"ton"')
        code, text = self.vergleich('b"ton"')
        self.assertEqual(0, code, text)
        self.assertEqual(2, len(list((self.ordner / "arbeit").iterdir())))

    def test_fehler_im_erzeuger_belegt_nichts(self):
        code, text = self.vergleich('bytes(1 / 0)')
        self.assertEqual(2, code, text)
        self.assertIn("Lauf 1 endet mit Fehler", text)
        self.assertNotIn("BITGLEICH", text)

    def test_keine_ausgabe_belegt_nichts(self):
        erzeuger = self.skript("stumm.py", "pass")
        code, text = starten(ZWEI_LAUF, "--arbeit", self.ordner / "arbeit", "--", sys.executable, erzeuger, "{aus}")
        self.assertEqual(2, code, text)
        self.assertIn("keine Datei geschrieben", text)

    def test_arbeit_ohne_platzhalter_bricht_ab(self):
        erzeuger = self.skript("stumm.py", "pass")
        code, text = starten(ZWEI_LAUF, "--arbeit", self.ordner / "arbeit", "--", sys.executable, erzeuger)
        self.assertEqual(2, code, text)
        self.assertIn("{aus}", text)

    def direkt(self, *teile):
        # No Blender needed: the named exe does not exist, so anything that gets past the refusal cannot start.
        return starten(ZWEI_LAUF, "--arbeit", self.ordner / "arbeit", "--", self.ordner / "Blender.EXE", *teile, "{aus}")

    def test_blender_direkt_ohne_fehlercode_wird_abgelehnt(self):
        for teile in (("--background", "--python", "teil.py", "--"),
                      ("-b", "-P", "teil.py", "--python-exit-code", "1", "--"),
                      ("-b", "--python", "teil.py", "--", "--python-exit-code", "1")):
            code, text = self.direkt(*teile)
            self.assertEqual(2, code, text)
            self.assertIn("blender-start.py", text)
            self.assertNotIn("Lauf 1", text)
            self.assertNotIn("BITGLEICH", text)

    def test_blender_hinter_einem_vorsatz_wird_abgelehnt(self):
        blender = self.ordner / "blender.exe"
        for skript in (("--background", "--python", "teil.py"), ("-b", "-P", "teil.py"), ("-P", "teil.py")):
            code, text = starten(ZWEI_LAUF, "--arbeit", self.ordner / "arbeit", "--", "nice", "-n", "10", blender,
                                 *skript, "--", "{aus}")
            self.assertEqual(2, code, text)
            self.assertIn("blender-start.py", text)
            self.assertNotIn("Lauf 1", text)

    def test_blender_pfad_als_angabe_fuer_ein_anderes_programm_ist_erlaubt(self):
        erzeuger = self.skript("erzeuger.py", ERZEUGER.format(klang='b"ton"'))
        code, text = starten(ZWEI_LAUF, "--arbeit", self.ordner / "arbeit", "--", sys.executable, erzeuger, "{aus}",
                             "--blender", self.ordner / "blender.exe", "--threads", "2")
        self.assertEqual(0, code, text)
        self.assertIn("BITGLEICH", text)

    def test_blender_direkt_mit_fehlercode_darf_starten(self):
        code, text = self.direkt("-b", "--python-exit-code", "1", "--python", "teil.py", "--")
        self.assertEqual(2, code, text)
        self.assertIn("Lauf 1 startet nicht", text)

    def test_gesetzter_musik_zwischenspeicher_warnt(self):
        erzeuger = self.skript("erzeuger.py", ERZEUGER.format(klang='b"ton"'))
        teile = ("--arbeit", self.ordner / "arbeit", "--", sys.executable, erzeuger, "{aus}")
        code, text = starten(ZWEI_LAUF, *teile, umgebung={"SILVERASH_MUSIK_CACHE": str(self.ordner)})
        self.assertEqual(0, code, text)
        self.assertIn("WARNUNG: SILVERASH_MUSIK_CACHE", text)
        code, text = starten(ZWEI_LAUF, *teile, umgebung={"SILVERASH_MUSIK_CACHE": ""})
        self.assertNotIn("WARNUNG", text)

    def fest(self, inhalt):
        ziel = self.ordner / "festes ziel"
        ziel.mkdir()
        (ziel / "liegt schon da.txt").write_text("alt", encoding="ascii")
        erzeuger = self.skript("fest.py", "import os\nziel = %r\n%s" % (str(ziel), inhalt))
        return starten(ZWEI_LAUF, "--ausgabe", ziel, "--", sys.executable, erzeuger)

    def test_festes_ziel_zaehlt_nur_geschriebene_dateien(self):
        code, text = self.fest('open(os.path.join(ziel, "modell.glb"), "wb").write(b"netz")\n')
        self.assertEqual(0, code, text)
        self.assertIn("BITGLEICH: 1 Datei(en)", text)
        self.assertIn("1 Datei(en) lagen schon da und wurden nicht geschrieben: nicht verglichen", text)
        self.assertIn("  liegt schon da.txt", text)

    def test_festes_ziel_mit_zurueckgesetzter_zeit_wird_als_nicht_verglichen_genannt(self):
        code, text = self.fest('open(os.path.join(ziel, "fest.txt"), "w").write("x")\n'
                               'alt = os.path.join(ziel, "liegt schon da.txt")\n'
                               'zeit = os.stat(alt).st_mtime_ns\n'
                               'open(alt, "wb").write(os.urandom(3))\n'
                               'os.utime(alt, ns=(zeit, zeit))\n')
        self.assertEqual(0, code, text)
        self.assertIn("1 Datei(en) lagen schon da", text)
        self.assertIn("  liegt schon da.txt", text)

    def test_festes_ziel_unterschied(self):
        code, text = self.fest('open(os.path.join(ziel, "modell.glb"), "wb").write(os.urandom(16))\n')
        self.assertEqual(1, code, text)
        self.assertIn("verschieden: modell.glb", text)

    def test_festes_ziel_nur_im_ersten_lauf_geschrieben(self):
        # What "cmp against an old folder" misses: the second run left the file of the first one standing.
        code, text = self.fest('open(os.path.join(ziel, "immer.txt"), "w").write("x")\n'
                               'if not os.path.exists(os.path.join(ziel, "einmal.txt")):\n'
                               '    open(os.path.join(ziel, "einmal.txt"), "w").write("y")\n')
        self.assertEqual(1, code, text)
        self.assertIn("nur in Lauf 1 geschrieben: einmal.txt", text)


def tetraeder(dreiecke):
    """Ein GLB mit den ersten <dreiecke> Flaechen eines Tetraeders: 4 ist geschlossen, 3 hat ein Loch."""
    punkte = [(0, 0, 0), (1, 0, 0), (0, 1, 0), (0, 0, 1)]
    flaechen = [(0, 2, 1), (0, 1, 3), (0, 3, 2), (1, 2, 3)][:dreiecke]
    ecken = b"".join(struct.pack("<fff", *p) for p in punkte)
    index = b"".join(struct.pack("<HHH", *f) for f in flaechen)
    daten = ecken + index + b"\0" * (-len(ecken + index) % 4)
    js = {"asset": {"version": "2.0"}, "nodes": [{"name": "koerper", "mesh": 0}],
          "meshes": [{"primitives": [{"attributes": {"POSITION": 0}, "indices": 1}]}],
          "accessors": [{"bufferView": 0, "componentType": 5126, "count": 4, "type": "VEC3"},
                        {"bufferView": 1, "componentType": 5123, "count": len(flaechen) * 3, "type": "SCALAR"}],
          "bufferViews": [{"buffer": 0, "byteOffset": 0, "byteLength": len(ecken)},
                          {"buffer": 0, "byteOffset": len(ecken), "byteLength": len(index)}],
          "buffers": [{"byteLength": len(daten)}]}
    kopf = json.dumps(js).encode("ascii")
    kopf += b" " * (-len(kopf) % 4)
    rest = struct.pack("<II", len(kopf), 0x4E4F534A) + kopf + struct.pack("<II", len(daten), 0x004E4942) + daten
    return struct.pack("<4sII", b"glTF", 2, 12 + len(rest)) + rest


class Ordnerpruefung(Basis):
    def lege(self, name, dreiecke):
        (self.ordner / name).write_bytes(tetraeder(dreiecke))

    def test_alle_geschlossen(self):
        self.lege("a.glb", 4)
        self.lege("B.GLB", 4)
        self.skript("notiz.txt", "kein Modell")
        code, text = starten(CHECK_CLOSED, self.ordner)
        self.assertEqual(0, code, text)
        self.assertIn("2 Modell(e) geprueft, 0 offen", text)

    def test_geoeffnetes_modell_wird_gemeldet(self):
        self.lege("a.glb", 4)
        self.lege("loch.glb", 3)
        self.lege("z.glb", 4)
        code, text = starten(CHECK_CLOSED, self.ordner)
        self.assertEqual(1, code, text)
        self.assertIn("loch.glb: OFFEN (3 Dreiecke, 3 offene Kanten)", text)
        self.assertIn("3 Modell(e) geprueft, 1 offen", text)

    def test_ordner_und_datei_zusammen(self):
        einzeln = Path(arbeitsordner.neu("designer einzeln "))
        (einzeln / "loch.glb").write_bytes(tetraeder(3))
        self.lege("a.glb", 4)
        code, text = starten(CHECK_CLOSED, self.ordner, einzeln / "loch.glb")
        self.assertEqual(1, code, text)
        self.assertIn("2 Modell(e) geprueft, 1 offen", text)

    def test_modell_ohne_netz_gilt_nicht_als_geschlossen(self):
        self.lege("a.glb", 4)
        self.lege("leer.glb", 0)
        code, text = starten(CHECK_CLOSED, self.ordner)
        self.assertEqual(2, code, text)
        self.assertIn("leer.glb: KEIN NETZ", text)
        self.assertNotIn("leer.glb: geschlossen", text)
        self.assertIn("1 Modell(e) geprueft, 0 offen, 1 ohne Netz", text)

    def test_export_ohne_knoten_haelt_die_uebrigen_nicht_auf(self):
        # What Blender writes for an empty scene or an empty selection: no 'nodes' key and no binary chunk.
        kopf = b'{"asset":{"version":"2.0"},"scene":0,"scenes":[{}]}'
        kopf += b" " * (-len(kopf) % 4)
        (self.ordner / "a leer.glb").write_bytes(struct.pack("<4sIIII", b"glTF", 2, 20 + len(kopf), len(kopf), 0x4E4F534A) + kopf)
        self.lege("z.glb", 4)
        code, text = starten(CHECK_CLOSED, self.ordner)
        self.assertEqual(2, code, text)
        self.assertIn("a leer.glb: KEIN NETZ", text)
        self.assertIn("z.glb: geschlossen", text)
        self.assertNotIn("Traceback", text)

    def test_offen_geht_vor_ohne_netz(self):
        self.lege("leer.glb", 0)
        self.lege("loch.glb", 3)
        code, text = starten(CHECK_CLOSED, self.ordner)
        self.assertEqual(1, code, text)

    def test_leerer_ordner_haelt_die_uebrigen_nicht_auf(self):
        leer = Path(arbeitsordner.neu("designer leer "))
        self.lege("a.glb", 4)
        code, text = starten(CHECK_CLOSED, leer, self.ordner)
        self.assertEqual(2, code, text)
        self.assertIn("a.glb: geschlossen", text)
        self.assertIn("1 Modell(e) geprueft, 0 offen, 1 Angabe(n) ohne Modell", text)

    def test_vertippter_ordner_meldet_sich_ohne_traceback(self):
        self.lege("a.glb", 4)
        code, text = starten(CHECK_CLOSED, self.ordner / "vertippt", self.ordner)
        self.assertEqual(2, code, text)
        self.assertIn("vertippt: gibt es nicht", text)
        self.assertNotIn("Traceback", text)
        self.assertIn("a.glb: geschlossen", text)

    def test_unterordner_werden_genannt(self):
        self.lege("a.glb", 4)
        (self.ordner / "modelle" / "alt").mkdir(parents=True)
        self.lege("modelle/b.glb", 4)
        self.lege("modelle/alt/c.glb", 3)
        code, text = starten(CHECK_CLOSED, self.ordner)
        self.assertEqual(0, code, text)
        self.assertIn("nicht geprueft: 2 .glb in Unterordnern (modelle, modelle/alt)", text)
        self.assertIn("1 Modell(e) geprueft, 0 offen", text)

    def test_ordner_ohne_modelle_gilt_nicht_als_bestanden(self):
        code, text = starten(CHECK_CLOSED, self.ordner)
        self.assertEqual(2, code, text)
        self.assertIn("keine .glb-Datei", text)


BERICHT = """import ctypes, json, os, sys, tempfile
import bpy
kernel = ctypes.WinDLL("kernel32")
kernel.GetCurrentProcess.restype = ctypes.c_void_p
kernel.GetPriorityClass.argtypes = [ctypes.c_void_p]
argumente = sys.argv[sys.argv.index("--") + 1:]
werte = {"temp": os.environ["TEMP"], "tmp": os.environ["TMP"], "tempfile": tempfile.gettempdir(),
         "blender_temp": bpy.app.tempdir, "ohne_fenster": bpy.app.background,
         "vorrang": kernel.GetPriorityClass(kernel.GetCurrentProcess()), "argumente": argumente}
open(argumente[0], "w", encoding="utf-8").write(json.dumps(werte))
print("BERICHT geschrieben")
"""


@unittest.skipUnless(BLENDER, "kein Blender gefunden")
class BlenderStart(Basis):
    def blender(self, skript, *argumente):
        teile = ["--temp", self.ordner / "temp ordner", "--threads", "2", skript]
        if argumente:
            teile += ["--", *argumente]
        return starten(BLENDER_START, *teile)

    def test_ohne_fenster_niedriger_vorrang_temp_und_argumente(self):
        bericht = self.ordner / "bericht datei.json"
        code, text = self.blender(self.skript("mein bericht.py", BERICHT), bericht, "wert mit leerzeichen", "--temp")
        self.assertEqual(0, code, text)
        self.assertIn("BERICHT geschrieben", text, "Blenders Ausgabe kommt an")
        werte = json.loads(bericht.read_text(encoding="utf-8"))
        temp = os.path.normcase(str(self.ordner / "temp ordner"))
        for name in ("temp", "tmp", "tempfile", "blender_temp"):
            self.assertTrue(os.path.normcase(werte[name]).startswith(temp), f"{name} = {werte[name]}")
        self.assertTrue(werte["ohne_fenster"])
        self.assertEqual(0x4000, werte["vorrang"], "BELOW_NORMAL_PRIORITY_CLASS")
        self.assertEqual([str(bericht), "wert mit leerzeichen", "--temp"], werte["argumente"])

    def test_python_fehler_im_skript_wird_nicht_verschluckt(self):
        code, text = self.blender(self.skript("kaputt.py", "raise RuntimeError('absichtlich kaputt')\n"))
        self.assertEqual(1, code, text)
        self.assertIn("absichtlich kaputt", text)

    def test_syntaxfehler_im_skript(self):
        code, text = self.blender(self.skript("syntax.py", "def (:\n"))
        self.assertEqual(1, code, text)

    def test_eigener_rueckgabewert_wird_durchgereicht(self):
        code, text = self.blender(self.skript("drei.py", "import sys\nsys.exit(3)\n"))
        self.assertEqual(3, code, text)

    def test_fehlendes_skript(self):
        code, text = self.blender(self.ordner / "gibt es nicht.py")
        self.assertEqual(2, code, text)
        self.assertIn("Datei fehlt", text)

    def test_genanntes_blender_fehlt(self):
        code, text = starten(BLENDER_START, "--temp", self.ordner / "t", "--blender", self.ordner / "kein blender.exe",
                             self.skript("leer.py", "pass\n"))
        self.assertEqual(2, code, text)
        self.assertIn("Blender nicht gefunden", text)


if __name__ == "__main__":
    unittest.main()
