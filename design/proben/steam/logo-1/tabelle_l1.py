"""Erzeugt ausschnitte-l1.json: 9e-Tabelle plus Variante "l1" mit breiterem Logo (das neue Logo ist flacher als der Platzhalter)."""
import json
import os

hier = os.path.dirname(os.path.abspath(__file__))
t = json.load(open(os.path.join(hier, "..", "key-art-9", "ausschnitte.json"), encoding="utf-8"))
st = t["standard"]
v = t["varianten"]["n9e"]


def eintrag(name, logo):
    e = dict(st[name])
    e.update(v.get(name, {}))
    e["logo"] = logo
    return e


t["varianten"]["l1"] = {"header": eintrag("header", [0.665, 0.80, 0.41]),
                        "kapsel_klein": eintrag("kapsel_klein", [0.715, 0.78, 0.45]),
                        "main": eintrag("main", [0.82, 0.90, 0.33])}
json.dump(t, open(os.path.join(hier, "ausschnitte-l1.json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False)
