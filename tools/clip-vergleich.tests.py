"""Prüfung für clip-vergleich.py (Issue #1860) mit kleinen erzeugten Bildern; braucht ffmpeg im PATH.

Aufruf: python -X utf8 tools/clip-vergleich.tests.py
"""

import shutil
import struct
import subprocess
import sys
import tempfile
import unittest
import zlib
from pathlib import Path

WERKZEUG = Path(__file__).resolve().parent / "clip-vergleich.py"
# Arbeitsordner für Probe-Dateien: tmp/ dieses Worktrees statt C:.
ARBEITSORDNER = Path(__file__).resolve().parent.parent / "tmp"
ARBEITSORDNER.mkdir(exist_ok=True)
BREITE, HOEHE = 64, 48


def png(pfad, pixel, breite=BREITE, hoehe=HOEHE):
    """RGBA wie Raylib; pixel: {(x, y): (r, g, b[, a])} auf dunklem Grund."""
    zeilen = bytearray()
    for y in range(hoehe):
        zeilen.append(0)
        for x in range(breite):
            farbe = pixel.get((x, y), (10, 20, 30))
            zeilen += bytes(farbe if len(farbe) == 4 else (*farbe, 255))

    def block(art, inhalt):
        return struct.pack(">I", len(inhalt)) + art + inhalt + struct.pack(">I", zlib.crc32(art + inhalt))

    kopf = struct.pack(">IIBBBBB", breite, hoehe, 8, 6, 0, 0, 0)
    pfad.write_bytes(b"\x89PNG\r\n\x1a\n" + block(b"IHDR", kopf) + block(b"IDAT", zlib.compress(bytes(zeilen)))
                     + block(b"IEND", b""))


def kasten(x):
    """Ein Bild einer Bewegung: ein 4 x 4 großer Kasten bei x."""
    return {(x + dx, 10 + dy): (200, 0, 0) for dx in range(4) for dy in range(4)}


class ClipVergleich(unittest.TestCase):
    def setUp(self):
        self.ordner = Path(tempfile.mkdtemp(prefix="clip-vergleich-", dir=ARBEITSORDNER))
        self.addCleanup(shutil.rmtree, self.ordner, ignore_errors=True)

    def aufnahme(self, name, bilder):
        ziel = self.ordner / name
        ziel.mkdir()
        for nummer, pixel in enumerate(bilder):
            if isinstance(pixel, tuple):
                png(ziel / f"frame-{nummer:04d}.png", pixel[0], *pixel[1])
            else:
                png(ziel / f"frame-{nummer:04d}.png", pixel)
        return ziel

    def lauf(self, vorher, nachher, *mehr):
        ergebnis = subprocess.run([sys.executable, "-X", "utf8", str(WERKZEUG), str(vorher), str(nachher), *mehr],
                                  capture_output=True, text=True, encoding="utf-8")
        return ergebnis.returncode, ergebnis.stdout + ergebnis.stderr

    def zeilen(self, nachher):
        return (Path(f"{nachher}-vergleich") / "vergleich.csv").read_text(encoding="utf-8").splitlines()

    def bewegung(self, anzahl=12):
        # Erst ruhig, dann Bewegung, dann ruhig - wie die Clips des Spiels.
        return [kasten(min(max(n - 2, 0), anzahl - 5) * 4) for n in range(anzahl)]

    def test_gleiche_aufnahmen_sind_gleich(self):
        code, text = self.lauf(self.aufnahme("a", self.bewegung()), self.aufnahme("b", self.bewegung()))

        self.assertEqual(0, code, text)
        self.assertIn("GLEICH - alle 12 Bilder", text)
        self.assertFalse((self.ordner / "b-vergleich").exists())

    def test_ein_bild_spaeter_ist_verschoben(self):
        alle = self.bewegung()
        code, text = self.lauf(self.aufnahme("a", alle), self.aufnahme("b", [alle[0]] + alle[:-1]))

        self.assertEqual(1, code, text)
        self.assertIn("VERSCHOBEN um 1 Bild", text)
        self.assertIn("Bild i+1 von nachher", text)
        self.assertIn("später", text)

    def test_ein_bild_frueher_ist_in_der_anderen_richtung_verschoben(self):
        alle = self.bewegung()
        code, text = self.lauf(self.aufnahme("a", alle), self.aufnahme("b", alle[1:] + [alle[-1]]))

        self.assertEqual(1, code, text)
        self.assertIn("VERSCHOBEN um 1 Bild", text)
        self.assertIn("Bild i-1 von nachher", text)
        self.assertIn("früher", text)

    def test_ein_einzelnes_pixel_wird_gezaehlt_und_verortet(self):
        nachher = self.bewegung()
        nachher[7] = {**nachher[7], (63, 47): (10, 20, 31)}
        b = self.aufnahme("b", nachher)

        code, text = self.lauf(self.aufnahme("a", self.bewegung()), b)

        self.assertEqual(1, code, text)
        self.assertIn("VERSCHIEDEN", text)
        self.assertIn("1 von 12 Bildern; erstes Bild 7 (1 Pixel)", text)
        self.assertEqual("7,1,0.033,63,47,63,47", self.zeilen(b)[8])
        self.assertEqual("6,0,0.000,,,,", self.zeilen(b)[7])
        self.assertTrue((self.ordner / "b-vergleich" / "blatt.png").is_file())

    def test_der_alphawert_zaehlt_nicht(self):
        nachher = self.bewegung()
        nachher[3] = {**nachher[3], (0, 0): (10, 20, 30, 0)}

        code, text = self.lauf(self.aufnahme("a", self.bewegung()), self.aufnahme("b", nachher))

        self.assertEqual(0, code, text)

    def test_ein_groessenwechsel_mitten_in_der_aufnahme_wird_genannt(self):
        nachher = self.bewegung()
        nachher[9] = (nachher[9], (48, 32))

        code, text = self.lauf(self.aufnahme("a", self.bewegung()), self.aufnahme("b", nachher))

        self.assertEqual(1, code, text)
        self.assertIn("die Größe wechselt in der Aufnahme, ab Bild 9", text)
        self.assertIn("1 von 12 Bildern; erstes Bild 9", text)

    def test_ein_fehlendes_bild_am_ende_ist_kein_gleich(self):
        code, text = self.lauf(self.aufnahme("a", self.bewegung()), self.aufnahme("b", self.bewegung()[:-1]))

        self.assertEqual(1, code, text)
        self.assertIn("Bildzahl: vorher 12, nachher 11.", text)

    def test_ein_ordner_ohne_bilder_ist_nicht_vergleichbar(self):
        leer = self.ordner / "leer"
        leer.mkdir()

        code, text = self.lauf(self.aufnahme("a", self.bewegung()), leer)

        self.assertEqual(2, code, text)
        self.assertIn("Keine Bilder", text)

    def test_ein_altes_blatt_bleibt_bei_gleichem_ergebnis_nicht_liegen(self):
        a = self.aufnahme("a", self.bewegung())
        aus = self.ordner / "aus"
        anders = self.bewegung()
        anders[5] = {(1, 1): (255, 255, 255)}
        self.lauf(a, self.aufnahme("b", anders), "--out", str(aus))
        self.assertTrue((aus / "blatt.png").is_file())

        code, text = self.lauf(a, self.aufnahme("c", self.bewegung()), "--out", str(aus))

        self.assertEqual(0, code, text)
        self.assertFalse((aus / "blatt.png").exists())
        self.assertFalse((aus / "vergleich.csv").exists())


if __name__ == "__main__":
    unittest.main()
