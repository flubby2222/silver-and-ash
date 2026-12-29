"""Test script for bestand.py (issue #1769): categories, guide values and exceptions, HERKUNFT entries, palettes.

The last class reads the real assets/models and assets/HERKUNFT.md.

Call (from the repository root):
    python tools/models/bestand_test.py
"""
import os
import sys
import unittest

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import bestand  # noqa: E402

SMALL = [(64, 64, 20, 0)]  # one 64 x 64 texture with 20 colours of the palette


def devs(name, tris, textures=SMALL):
    return bestand.judge(name, tris, textures)[0]


def note(name, tris, textures=SMALL):
    return bestand.judge(name, tris, textures)[1]


class Categories(unittest.TestCase):
    def test_room_pieces_are_props(self):
        for name in ("boden_grab", "einsturz_fuss", "erde_wand_1", "feuerschale", "gebein", "gewoelbe_16_6_l",
                     "graeber_zu", "kaempfer_wand", "kerzengruppe", "kugelkette", "prop_fass", "sarg", "schalen_konsole",
                     "schlussstein", "schlussstein_nass", "tonkrug", "truemmer_ecke", "wall_tile_gargoyle",
                     "wand_ketten_gorm_kurz", "weg_1"):
            self.assertEqual("Prop", bestand.category(name), name)

    def test_loot_that_is_neither_weapon_nor_chest(self):
        for name in ("item_leech", "munition_d", "phiole_a", "schluessel_a", "silber_a"):
            self.assertEqual("Drop (Gegenstand)", bestand.category(name), name)

    def test_flames_and_old_knife(self):
        self.assertEqual("keine Pruefliste (Effekt)", bestand.category("flammen_becken"))
        self.assertEqual("Waffe", bestand.category("throwing_knife_hand"))

    def test_a_new_family_stays_unknown(self):
        self.assertEqual("unbekannt", bestand.category("statue_a"))
        self.assertEqual(["Kategorie unbekannt"], devs("statue_a", 200))


class GuideValues(unittest.TestCase):
    def test_prop_triangles(self):
        self.assertEqual([], devs("sarg", 400))
        self.assertEqual(["Dreiecke 401 ueber 400"], devs("sarg", 401))
        self.assertEqual(["Dreiecke 12 unter 100"], devs("weg_1", 12))

    def test_exception_without_upper_number(self):
        for name in ("well_of_sirius_bereit", "teleporter_locked"):
            self.assertEqual([], devs(name, 5000), name)
            self.assertIn("Ausnahme", note(name, 5000))

    def test_limits_of_the_props_of_package_1(self):
        self.assertEqual([], devs("prop_eimer_broken", 600))
        self.assertEqual(["Dreiecke 601 ueber 600"], devs("prop_eimer_broken", 601))
        self.assertEqual([], devs("prop_kistenstapel", 1200))
        self.assertEqual(["Dreiecke 1201 ueber 1200"], devs("prop_kistenstapel", 1201))
        self.assertEqual(["Dreiecke 401 ueber 400"], devs("prop_fass", 401))

    def test_no_guide_value_is_a_note_not_a_deviation(self):
        for name in ("item_ashen_heart", "hunter", "flammen_gruppe", "shock_wave"):
            self.assertEqual([], devs(name, 20000), name)
            self.assertIn("kein Richtwert", note(name, 20000), name)

    def test_item_textures_have_a_largest_size(self):
        self.assertEqual([], devs("item_leech", 360, [(128, 128, 3, 0)]))
        self.assertEqual(["Textur 256x128 ueber 128x128"], devs("item_leech", 360, [(256, 128, 3, 0)]))


    def test_door_frames_have_no_exception_any_more(self):
        # Struck from the art bible with issue #1574.
        self.assertEqual(["Dreiecke 401 ueber 400"], devs("door_frame_normal_a", 401))
        self.assertEqual("", note("door_frame_locked_a", 356))


class Report(unittest.TestCase):
    def row(self, name, tris):
        dev, text = bestand.judge(name, tris, SMALL)
        return {"name": name, "cat": bestand.category(name), "tris": tris, "textures": SMALL, "open": 0, "multi": 0,
                "herkunft": True, "dev": dev, "note": text}

    def test_too_many_and_too_few_triangles_are_counted_apart(self):
        rows = [self.row("sarg", 500), self.row("weg_1", 12), self.row("weg_2", 14), self.row("tonkrug", 200)]
        report = bestand.build_report(rows, "2026-01-01", "assets/models")
        self.assertIn("1 wegen zu vieler Dreiecke", report)
        self.assertIn("2 wegen zu weniger Dreiecke", report)
        self.assertIn("| Dreiecke ueber dem Richtwert | 1 |", report)
        self.assertIn("| Dreiecke unter dem Richtwert | 2 |", report)


class Herkunft(unittest.TestCase):
    def has(self, line, filename):
        return bestand.herkunft_has(bestand.herkunft_patterns(line), filename)

    def test_enumeration_keeps_the_folder(self):
        line = "Ins Spiel: `models/prop_fass.glb`, `prop_kuerbis.glb` und `prop_urne.glb` sowie ihre Fassungen."
        for name in ("prop_fass.glb", "prop_kuerbis.glb", "prop_urne.glb"):
            self.assertTrue(self.has(line, name), name)

    def test_names_without_extension_need_the_glb_in_the_line(self):
        line = "`models/prop_wand_ketten`, `prop_kerkerkette` sowie `prop_strohbett` (je `.glb` und `.png`)"
        for name in ("prop_wand_ketten.glb", "prop_kerkerkette.glb", "prop_strohbett.glb"):
            self.assertTrue(self.has(line, name), name)
        self.assertFalse(self.has("`models/prop_wand_ketten`, `prop_kerkerkette` (nur Bilder)", "prop_kerkerkette.glb"))

    def test_other_names_in_the_line_are_no_entry(self):
        self.assertFalse(self.has("`models/a.glb` ersetzt `alt.glb`.", "alt.glb"))
        self.assertFalse(self.has("`models/a.glb` (Teil `ammo`), `alt.glb`", "alt.glb"))
        self.assertFalse(self.has("`alt.glb`, `neu.glb`", "neu.glb"))


class Palettes(unittest.TestCase):
    PALETTES = {"haupt": {(1, 1, 1): "h"}, "zusatz": {(2, 2, 2): "z"}, "waffen": {(3, 3, 3): "w"},
                "prop": {(4, 4, 4): "p"}, "erdraum": {(5, 5, 5): "e"}}

    def colours(self, name):
        palette, extra = bestand.palettes_for(name, self.PALETTES)
        return set(palette) | set(extra)

    def test_each_family_has_its_palette(self):
        self.assertEqual({(3, 3, 3)}, self.colours("club"))
        self.assertEqual({(4, 4, 4)}, self.colours("prop_fass_broken"))
        self.assertEqual({(1, 1, 1), (2, 2, 2), (5, 5, 5)}, self.colours("erde_wand_1"))
        self.assertEqual({(1, 1, 1), (2, 2, 2)}, self.colours("prop_gittertuer"))  # built in, not loose furniture
        self.assertEqual({(1, 1, 1), (2, 2, 2)}, self.colours("boden_nass"))


class Repository(unittest.TestCase):
    def setUp(self):
        folder = os.path.join(bestand.ROOT, "assets", "models")
        self.files = sorted(f for f in os.listdir(folder) if f.endswith(".glb"))

    def test_every_model_has_a_category(self):
        self.assertEqual([], [f for f in self.files if bestand.category(f[:-4]) == "unbekannt"])

    def test_every_model_has_an_origin_entry(self):
        with open(os.path.join(bestand.ROOT, "assets", "HERKUNFT.md"), encoding="utf-8") as f:
            patterns = bestand.herkunft_patterns(f.read())
        self.assertEqual([], [f for f in self.files if not bestand.herkunft_has(patterns, f)])


if __name__ == "__main__":
    unittest.main()
