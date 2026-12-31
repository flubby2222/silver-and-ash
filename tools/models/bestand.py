"""Checks every .glb under assets/models against the measurable points of the art-bible checklists and prints a Markdown table.

Checklist points covered (docs/design/art-bible.md, "Pruefliste vor dem Einbau"):
  A1  closed meshes (check_closed.py)           A5  only palette colours (textur_pruefen.py)
  A11 entry in assets/HERKUNFT.md               G1/G2/W1/D1/P1  triangle guide values per category
  G4/W2/D2/P2 texture size and colour count     G4  one texture per figure
Guide values are guide values, not limits (verdict 2026-12-10): deviations are marked, the exit code stays 0.
Where the art bible names no guide value (player figure, effects, triangles and colours of items) the row says
"kein Richtwert"; that is a note, not a deviation. Only values and exceptions written in the art bible are used.

Triangles are counted straight from the .glb (index count / 3 per primitive), no Blender needed. The count was checked
against tools/models/dreiecke_zaehlen.py (Blender, GESAMT) on four models; the comparison is in the text of PR #1125.
Textures are read from the PNG embedded in the .glb. Closed-mesh check and PNG reader are imported from the neighbour scripts.

Usage (from the repository root, plain Python 3):
    python tools/models/bestand.py [--models assets/models] [--herkunft assets/HERKUNFT.md]
           [--palette assets/palette/hauptpalette.json] [--out docs/qualitaet/modelle-<datum>.md] [--date YYYY-MM-DD]
Without --out the table goes to stdout.

Not measured: what the lists mark "von Hand" (A2-A4, A6-A10, A12-A14, G3, G5-G16, W4-W13, D3-D10, P3-P10) and the
colour-share of a single texture (see textur_pruefen.py --alle). The texel density of props (rule 36) is not measured
here either (texeldichte.py): the size of a prop texture is still compared with the reference size 64 x 64.

Test script: tools/models/bestand_test.py
"""
import os as _os, sys as _sys; _sys.path.append(_os.path.join(_os.path.dirname(_os.path.abspath(__file__)), ".."))
import arbeitsordner  # noqa: E402,F401  temporary files go to tmp/t of this worktree (#1563)
import argparse
import datetime
import fnmatch
import hashlib
import json
import os
import re
import sys
import tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)

import check_closed  # noqa: E402
import textur_pruefen  # noqa: E402

# Category by file name, first match wins. Names that match nothing are reported as "unbekannt".
CATEGORIES = [
    (r"^(ghoul|ghoul_strong|bat|crossbow_skeleton_.*)$", "Gegner"),
    (r"^(gorm|crypt_warden_.*|warden_r7)$", "Boss"),
    (r"^warden_wound$", "Boss (Zusatzstueck)"),
    (r"^hunter$", "ausgenommen (Jaeger)"),
    (r"^(shock_wave|flammen_.*)$", "keine Pruefliste (Effekt)"),
    (r"^(blade_whole|throwing_knife|club_drop|axe_drop|whip_drop|pistol_drop|crossbow_drop)$", "Drop"),
    (r"^chest(_.*)?$", "Drop (Kiste)"),
    # Loot on the ground that is neither weapon nor chest (art bible, list "Drop", "Wert offen"; rule 36 c).
    (r"^(item|munition|phiole|schluessel|silber)_.*$", "Drop (Gegenstand)"),
    (r"^(blade|blade_hand|blade_fist|blade_fist_hand|club|club_hand|hunters_axe|melee_fist|fist_sleeve|pistol|pistol_hand|old_pistol_hand|rifle|blunderbuss|throwing_hand|"
     r"whip_.*|stake_crossbow_.*|throwing_knife_hand)$", "Waffe"),
    (r"^(ceiling_arch_.*|column_.*|cracked_wall_.*|door_.*|portcullis.*|stairs_spiral_.*|teleporter_.*|wall_niche_.*|"
     r"wall_pillar_.*|well_of_sirius_.*)$", "Prop"),
    # Requisites, wall, floor and room pieces (art bible, list "Prop").
    (r"^(boden_.*|einsturz_.*|erde_.*|feuerschale|gebein|gewoelbe_.*|graeber_.*|kaempfer_.*|kerzengruppe|kugelkette|"
     r"prop_.*|sarg|schalen_konsole|schlussstein(_.*)?|tonkrug|truemmer_.*|wall_tile_.*|wand_ketten_.*|weg_.*)$", "Prop"),
]

# Triangle guide values per category: (low, high). Source: art bible, "Regeln fuer Modelle" and the checklists.
TRIS = {
    "Gegner": (800, 1200),
    "Boss": (2000, 4000),
    "Waffe": (0, 1500),
    "Drop": (0, 1500),
    "Drop (Kiste)": (100, 400),
    "Prop": (100, 400),
}
# (size, min colours, max colours) per category. None = size not checked.
TEXTURE = {
    "Gegner": ((128, 128), 0, 32),
    "Boss": ((128, 128), 0, 32),
    "Waffe": ((128, 128), 0, 32),
    "Drop": ((128, 128), 0, 32),
    "Drop (Kiste)": ((64, 64), 16, 32),
    "Prop": ((64, 64), 16, 32),
}
# Largest texture side of small pieces (rule 36 c: items and loot, reference size 64 x 64, at most 128 x 128).
TEXTURE_MAX = {"Drop (Gegenstand)": 128}
# Why a category has no (complete) guide value in the art bible; shown in the last column.
NO_GUIDE = {
    "ausgenommen (Jaeger)": "kein Richtwert (Jaeger)",
    "keine Pruefliste (Effekt)": "kein Richtwert (Effekt)",
    "Drop (Gegenstand)": "kein Richtwert (Dreiecke, Farben)",
}
# Documented exceptions and limits in the art bible ("Regeln fuer Modelle"):
# file-name pattern -> (high or None = the art bible names no upper number, texture size or None, note)
EXCEPTIONS = [
    (r"^column_(hit1|hit2)$", 500, None, "Ausnahme zerbrechende Saeule"),
    (r"^column_falling$", 600, None, "Ausnahme zerbrechende Saeule"),
    (r"^stairs_spiral_.*$", 1300, (256, 512), "Ausnahme Wendeltreppe"),
    (r"^well_of_sirius_(bereit|verbraucht)$", None, None, "Ausnahme Brunnen"),
    (r"^teleporter_(locked|unlocked|in_use)$", None, None, "Ausnahme Teleporter Spiegelkreis"),
    (r"^prop_(eimer|fass|kistenstapel|kuerbis|stuhl|tisch|urne)_broken$", 600, None, "Props Paket 1: zerbrochen bis 600"),
    (r"^prop_kistenstapel$", 1200, None, "Props Paket 1: 400 je Kiste, drei Kisten"),
]
# A5 (foreign colours) exceptions named in the art bible, row A5: pattern -> note. Foreign colours of these models
# are noted, not marked. Palette rule 4: player figure, weapons, sleeves, enemies, chests; palette rule 7: door leaves;
# rule 27: portcullis, chests.
PALETTE_EXCEPTIONS = [
    (r"^(ghoul|ghoul_strong|bat|crossbow_skeleton_.*|gorm|crypt_warden_.*|warden_r7|warden_wound)$", "Ausnahme Palettenregel 4 (Gegner)"),
    (r"^(blade|blade_hand|blade_fist_hand|club_hand|pistol_hand|old_pistol_hand|melee_fist|fist_sleeve)$",
     "Ausnahme Palettenregel 4 (Haende und Aermel)"),
    (r"^chest(_.*)?$", "Ausnahme Palettenregel 4 und Regel 27 (Kisten)"),
    (r"^door_(normal|locked|boss|cracked)$", "Ausnahme Palettenregel 7 (Tuerfluegel)"),
    (r"^portcullis$", "Ausnahme Regel 27 (Fallgitter)"),
    (r"^hunter$", "Ausnahme Palettenregel 4 (Spielfigur)"),
]
# Weapons and their loot are measured against the weapon palette (rule 10), not against the main palette; no exception.
WEAPONS = (r"^(blade_fist|blade_whole|club|club_drop|hunters_axe|axe_drop|pistol|pistol_drop|rifle|blunderbuss|"
           r"throwing_knife|throwing_knife_hand|whip_.*|stake_crossbow_.*|crossbow_drop)$")
# Loose furniture with its own palette (rule 9): the pieces of issue #1399, the only ones the art bible names.
PROP_MODELS = r"^prop_(eimer|fass|kerzenstaender|kistenstapel|kuerbis|stuhl|tisch|urne)(_broken)?$"
PROP_PALETTE = os.path.join(ROOT, "design", "proben", "grafik", "props-paket1-1399", "palette.json")
# The dug secret room may use its own series "Erdraum" on top of the main palette (rule 12).
EARTH_MODELS = r"^erde_.*$"
# Models that are expected to have more than one texture (checklist G4 notes them as findings, not as rule).
SHORT = {"Gegner": "Gegner", "Boss": "Boss"}


def category(name):
    for pattern, cat in CATEGORIES:
        if re.match(pattern, name):
            return cat
    return "unbekannt"


def room_colours(path, room):
    """Colours of one series under "raeume" in the palette file -> 'series step'."""
    data = json.load(open(path, encoding="utf-8"))
    return {tuple(f): "%s %d" % (r["name"], i)
            for r in data.get("raeume", []) if r["name"] == room for i, f in enumerate(r["farben"])}


def palettes_for(name, palettes):
    """(palette, additional colours) a model is measured against; palettes: dict with the loaded palettes."""
    if re.match(WEAPONS, name):
        return palettes["waffen"], {}
    if re.match(PROP_MODELS, name):
        return palettes["prop"], {}
    if re.match(EARTH_MODELS, name):
        return {**palettes["haupt"], **palettes["erdraum"]}, palettes["zusatz"]
    return palettes["haupt"], palettes["zusatz"]


def read_glb(path):
    """Returns (json, binary chunk)."""
    js, blob = check_closed.read_glb(path)
    return js, blob


def count_triangles(js, blob):
    """Triangles of all primitives, from the index accessors (non-indexed primitives: vertex count / 3)."""
    total = 0
    for mesh in js.get("meshes", []):
        for prim in mesh["primitives"]:
            if prim.get("mode", 4) != 4:
                continue
            acc = prim["indices"] if "indices" in prim else prim["attributes"]["POSITION"]
            total += js["accessors"][acc]["count"] // 3
    return total


def embedded_pngs(js, blob):
    """List of (image name, PNG bytes) for every image of the .glb."""
    result = []
    for im in js.get("images", []):
        bv = js["bufferViews"][im["bufferView"]]
        off = bv.get("byteOffset", 0)
        result.append((im.get("name", "?"), blob[off:off + bv["byteLength"]]))
    return result


_texture_cache = {}


def measure_texture(png, palette, zusatz):
    """(width, height, colours, foreign colours) of a PNG; cached by content and palette."""
    key = (hashlib.sha1(png).hexdigest(), frozenset(palette))
    if key not in _texture_cache:
        with tempfile.NamedTemporaryFile(suffix=".png", delete=False) as f:
            f.write(png)
            tmp = f.name
        try:
            w, h, pixel = textur_pruefen.png_lesen(tmp)
        finally:
            os.unlink(tmp)
        colours = set(pixel)
        foreign = [c for c in colours if c not in palette and c not in zusatz]
        _texture_cache[key] = (w, h, len(colours), len(foreign))
    return _texture_cache[key]


def expand_braces(pattern):
    """'a_{x,y}_d.*' -> ['a_x_d.*', 'a_y_d.*'] (several brace groups allowed, no nesting)."""
    m = re.search(r"\{([^{}]*)\}", pattern)
    if not m:
        return [pattern]
    return [r for alt in m.group(1).split(",") for r in expand_braces(pattern[:m.start()] + alt + pattern[m.end():])]


def herkunft_patterns(text):
    """File patterns named as `models/...` in backticks of assets/HERKUNFT.md; {a,b} and * are expanded/kept.

    An enumeration continues the folder of its first entry: `models/prop_fass.glb`, `prop_kuerbis.glb` und `prop_urne`.
    Only names separated from the entry by ",", "und" or "sowie" count. A name without extension means the .glb, but
    only if the line names `.glb` (as in "(je `.glb` und `.png`)")."""
    result = []
    for line in text.splitlines():  # per line: code fences would otherwise shift the backtick pairing
        with_glb = ".glb`" in line
        listing = False  # inside an enumeration that started with models/
        end = 0
        for match in re.finditer(r"`([^`]+)`", line):
            token = match.group(1)
            between = line[end:match.start()]
            end = match.end()
            if token.startswith("models/"):
                listing = True
            elif listing and re.match(r"^\s*(,|und|sowie|,\s*(und|sowie))\s*$", between) and re.match(r"^[\w{},*.]+$", token):
                token = "models/" + token
            else:
                listing = False
                continue
            for name in expand_braces(token):
                if "." in name:
                    result.append(name)
                elif with_glb:
                    result.append(name + ".glb")
    return result


def herkunft_has(patterns, filename):
    """True if assets/HERKUNFT.md names the file (literally, or via a * or {a,b} pattern)."""
    return any(fnmatch.fnmatchcase("models/" + filename, p) for p in patterns)


def palette_exception(name):
    for pattern, note in PALETTE_EXCEPTIONS:
        if re.match(pattern, name):
            return note
    return ""


def exception_for(name):
    for pattern, high, size, note in EXCEPTIONS:
        if re.match(pattern, name):
            return high, size, note
    return None


def judge(name, tris, textures):
    """(deviations, note) of the guide values for triangles and textures; textures: list of (w, h, colours, foreign)."""
    cat = category(name)
    dev = []
    exc = exception_for(name)
    note = ""
    if cat in TRIS:
        lo, hi = TRIS[cat]
        size_rule, cmin, cmax = TEXTURE[cat]
        if exc:
            hi = None if exc[0] is None else max(hi, exc[0])
            size_rule = exc[1] or size_rule
            note = exc[2]
        if hi is not None and tris > hi:
            dev.append("Dreiecke %d ueber %d" % (tris, hi))
        elif tris < lo:
            dev.append("Dreiecke %d unter %d" % (tris, lo))
        if not textures:
            dev.append("keine Textur")
        for w, h, n, fremd in textures:
            if (w, h) != size_rule:
                dev.append("Textur %dx%d statt %dx%d" % (w, h, size_rule[0], size_rule[1]))
            if n > cmax:
                dev.append("%d Farben ueber %d" % (n, cmax))
            elif n < cmin:
                dev.append("%d Farben unter %d" % (n, cmin))
        if cat in SHORT and len(textures) > 1:
            dev.append("%d Texturen statt einer" % len(textures))
    elif cat == "unbekannt":
        dev.append("Kategorie unbekannt")
    if cat in TEXTURE_MAX:
        limit = TEXTURE_MAX[cat]
        dev += ["Textur %dx%d ueber %dx%d" % (w, h, limit, limit) for w, h, _, _ in textures if max(w, h) > limit]
    if cat in NO_GUIDE:
        note = NO_GUIDE[cat]
    pal_note = palette_exception(name)
    if any(t[3] for t in textures):
        if pal_note:
            note = (note + "; " if note else "") + pal_note
        else:
            dev.append("fremde Farben")
    return dev, note


def check_model(path, palettes, herkunft):
    """One row: dict with the measured values and a list of deviations."""
    name = os.path.splitext(os.path.basename(path))[0]
    cat = category(name)
    js, blob = read_glb(path)
    tris = count_triangles(js, blob)
    palette, zusatz = palettes_for(name, palettes)
    textures = [measure_texture(png, palette, zusatz) for _, png in embedded_pngs(js, blob)]
    parts = check_closed.check(path)
    open_edges = sum(p[2] for p in parts)
    multi_edges = sum(p[3] for p in parts)
    dev, note = judge(name, tris, textures)
    if open_edges:
        dev.append("%d offene Kanten" % open_edges)
    if not herkunft_has(herkunft, os.path.basename(path)):
        dev.append("kein HERKUNFT-Eintrag")
    return {"name": name, "cat": cat, "tris": tris, "textures": textures, "open": open_edges, "multi": multi_edges,
            "herkunft": herkunft_has(herkunft, os.path.basename(path)), "dev": dev, "note": note}


def unreadable_row(path, error):
    """Row for a file that cannot be read: reported, the run goes on."""
    name = os.path.splitext(os.path.basename(path))[0]
    return {"name": name, "cat": category(name), "tris": 0, "textures": [], "open": 0, "multi": 0, "herkunft": False,
            "dev": ["unlesbar: %s" % error], "note": "", "unreadable": True}


def fmt_row(r):
    tex = r["textures"]
    size = ", ".join("%dx%d" % (w, h) for w, h, _, _ in tex) or "-"
    colours = ", ".join(str(n) for _, _, n, _ in tex) or "-"
    foreign = ", ".join(str(f) for _, _, _, f in tex) or "-"
    if r["open"]:
        closed = "nein (%d offen)" % r["open"]
    else:
        closed = "ja" + (" (%d Kanten mit >2 Flaechen)" % r["multi"] if r["multi"] else "")
    name = "**%s**" % r["name"] if r["dev"] else r["name"]
    devtext = "; ".join(r["dev"]) + ("; " if r["dev"] and r["note"] else "") + (r["note"] if r["note"] else "")
    return "| %s | %s | %d | %s | %d | %s | %s | %s | %s | %s |" % (
        name, r["cat"], r["tris"], size, len(tex), colours, foreign, closed, "ja" if r["herkunft"] else "nein",
        devtext or "-")


def triangles_off(row, side):
    """Does the row deviate in triangles to this side ("ueber" or "unter" the guide value)?"""
    return any(d.startswith("Dreiecke ") and " %s " % side in d for d in row["dev"])


def build_report(rows, date, models_dir):
    n_dev = sum(1 for r in rows if r["dev"])
    props = [r for r in rows if r["cat"] == "Prop"]
    unknown = [r["name"] for r in rows if r["cat"] == "unbekannt"]
    out = ["# Modellbestand gegen die Pruefliste (%s)" % date, "",
           "Erzeugt mit `python tools/models/bestand.py` (Issue #1118) ueber `%s`: %d Modelle, davon %d mit mindestens einer "
           "Abweichung (fett)." % (models_dir.replace("\\", "/"), len(rows), n_dev),
           "Die Dreiecks- und Texturgrenzen sind **Richtwerte, keine Schranke** (Urteil vom 2026-12-10); die Liste zeigt den "
           "Stand, sie bricht nichts ab. Fremde Farben (A5) gelten laut Art Bible nur fuer neue und ueberarbeitete Modelle; "
           "die Ausnahmen der Art Bible (Palettenregel 4 und 7, Regel 27) stehen als Vermerk, nicht als Abweichung.", "",
           "Spalten: Dreiecke (G1, G2, W1, D1, P1), Textur (G4, W2, D2, P2: Groesse, Zahl der Texturen, Farben je Textur), "
           "fremd = Farben ausserhalb der Hauptpalette (A5, mit der Zusatzreihe Haarbraun), bei Waffen und ihrer Beute "
           "ausserhalb der Waffenpalette (`assets/palette/waffenpalette.json`, Regel 10), bei den Props aus Paket 1 "
           "ausserhalb der Prop-Palette (Regel 9), bei `erde_*` ausserhalb von Hauptpalette und Reihe Erdraum (Regel 12), "
           "geschlossen (A1, "
           "`check_closed.py`), HERKUNFT (A11: die Datei steht als `models/<datei>` in `assets/HERKUNFT.md`).", "",
           "| Modell | Kategorie | Dreiecke | Textur | Texturen | Farben | fremd | geschlossen | HERKUNFT | Abweichung |",
           "|---|---|---:|---|---:|---|---|---|---|---|"]
    out += [fmt_row(r) for r in rows]
    out += ["", "## Zusammenfassung je Kategorie", "", "| Kategorie | Modelle | mit Abweichung |", "|---|---:|---:|"]
    for cat in sorted({r["cat"] for r in rows}):
        sub = [r for r in rows if r["cat"] == cat]
        out.append("| %s | %d | %d |" % (cat, len(sub), sum(1 for r in sub if r["dev"])))
    out += ["", "Unbekannte Kategorie: %s." % (", ".join(unknown) if unknown else "keine"), "",
            "## Was gemessen wird und was nicht", "",
            "Gemessen: A1, A5, A11, G1, G2, G4 (Groesse, Farben, Zahl der Texturen), W1 bis W3, D1, D2, P1, P2. "
            "Dokumentierte Ausnahmen (zerbrechende Saeule, Wendeltreppe, Brunnen, Teleporter, Props aus Paket 1 "
            "fuer die Dreiecke; Palettenregel 4 und 7 und Regel 27 fuer fremde Farben) stehen als Vermerk in der letzten "
            "Spalte, nicht als Abweichung. \"kein Richtwert\" heisst: Die Art Bible nennt dafuer keine Zahl (Jaeger, Effekte, "
            "Dreiecke und Farben von Gegenstaenden). Nicht gemessen sind alle Punkte mit \"von Hand\" in den Listen, die "
            "Gesamtmasse und die Texeldichte (Regel 36, `texeldichte.py`).", "",
            "## Wie die Abweichungen der Props zustande kommen", "",
            "Von %d Props weichen %d ab. %d davon liegen unter der Untergrenze von 16 Farben (Requisiten und Wandstuecke "
            "16 bis 32 Farben, \"Regeln fuer Modelle\"), %d wegen der Texturgroesse (Richtwert 64 x 64), %d wegen "
            "zu vieler Dreiecke (ueber dem Richtwert 400 oder der Ausnahme), %d wegen zu weniger Dreiecke (unter 100). Von den %d Props mit Groessenabweichung liegen %d auch unter 16 Farben. "
            "Die Texturgroesse ist nur ein Anhaltspunkt: Verbindlich richtet sie sich nach der Texeldichte (Regel 36), "
            "die das Skript nicht misst." % (
                len(props), sum(1 for r in props if r["dev"]),
                sum(1 for r in props if any("Farben unter" in d for d in r["dev"])),
                sum(1 for r in props if any(d.startswith("Textur ") for d in r["dev"])),
                sum(1 for r in props if triangles_off(r, "ueber")),
                sum(1 for r in props if triangles_off(r, "unter")),
                sum(1 for r in props if any(d.startswith("Textur ") for d in r["dev"])),
                sum(1 for r in props if any(d.startswith("Textur ") for d in r["dev"])
                    and any("Farben unter" in d for d in r["dev"]))), "",
            "## Zaehlung der Abweichungen nach Grund", "",
            "Ein Modell kann mehrere Gruende haben.", "",
            "| Grund | Modelle |", "|---|---:|"]
    for side, label in (("ueber", "Dreiecke ueber dem Richtwert"), ("unter", "Dreiecke unter dem Richtwert")):
        out.append("| %s | %d |" % (label, sum(1 for r in rows if triangles_off(r, side))))
    for label, keys in (("Textur-Groesse", ("Textur ",)),
                        ("Farbzahl ausserhalb 16/32", ("Farben ueber", "Farben unter")),
                        ("fremde Farben ohne Ausnahme", ("fremde Farben",)), ("mehrere Texturen", ("Texturen statt",)),
                        ("offene Kanten", ("offene Kanten",)), ("kein HERKUNFT-Eintrag", ("kein HERKUNFT",)),
                        ("Kategorie unbekannt", ("Kategorie unbekannt",)), ("unlesbar", ("unlesbar",))):
        out.append("| %s | %d |" % (label, sum(1 for r in rows if any(
            d.startswith(k) or k in d for d in r["dev"] for k in keys))))
    out.append("| Vermerk Palettenausnahme (keine Abweichung) | %d |" % sum(1 for r in rows if "Palettenregel" in r["note"] or "Regel 27" in r["note"]))
    out.append("| Vermerk kein Richtwert (keine Abweichung) | %d |" % sum(1 for r in rows if "kein Richtwert" in r["note"]))
    return "\n".join(out) + "\n"


def main(argv=None):
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--models", default=os.path.join(ROOT, "assets", "models"))
    ap.add_argument("--herkunft", default=os.path.join(ROOT, "assets", "HERKUNFT.md"))
    ap.add_argument("--palette", default=os.path.join(ROOT, "assets", "palette", "hauptpalette.json"))
    ap.add_argument("--out", default="")
    ap.add_argument("--date", default=datetime.date.today().isoformat())
    a = ap.parse_args(argv)
    haupt = textur_pruefen.palette_farben(a.palette)
    palettes = {"haupt": haupt, "zusatz": textur_pruefen.zusatz_farben(haupt), "waffen": textur_pruefen.waffen_farben(),
                "prop": textur_pruefen.palette_farben(PROP_PALETTE), "erdraum": room_colours(a.palette, "Erdraum")}
    herkunft = herkunft_patterns(open(a.herkunft, encoding="utf-8").read())
    if not os.path.isdir(a.models):
        print("Ordner nicht gefunden: %s (Parameter --models)" % a.models, file=sys.stderr)
        return 0
    paths = sorted(os.path.join(a.models, f) for f in os.listdir(a.models) if f.endswith(".glb"))
    rows = []
    for p in paths:
        try:
            rows.append(check_model(p, palettes, herkunft))
        except Exception as e:  # unreadable .glb: one line in the table instead of a traceback
            rows.append(unreadable_row(p, "%s: %s" % (type(e).__name__, e)))
    report = build_report(rows, a.date, os.path.relpath(a.models, ROOT) if a.models.startswith(ROOT) else a.models)
    if a.out:
        with open(a.out, "w", encoding="utf-8", newline="\n") as f:
            f.write(report)
        print("%d Modelle, %d mit Abweichung -> %s" % (len(rows), sum(1 for r in rows if r["dev"]), a.out))
    else:
        sys.stdout.write(report)
    return 0


if __name__ == "__main__":
    sys.exit(main())
