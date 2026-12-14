"""Erzeugt ausschnitte-l2.json: 9e-Tabelle plus Varianten l2a/l2b/l2c mit je eigener Breite und Lage des Schilds.
Schilde sind hoeher als die flachen Logos (A, C mit Giebel), das Band B ist flach und darf breiter stehen."""
import json
import os

hier = os.path.dirname(os.path.abspath(__file__))
t = json.load(open(os.path.join(hier, "..", "key-art-9", "ausschnitte.json"), encoding="utf-8"))
st, v = t["standard"], t["varianten"]["n9e"]
# logo = [Mitte x, Mitte y, Breite], Anteile des Ausschnitts
WERTE = {"a": dict(header=[0.69, 0.78, 0.40], kapsel_klein=[0.72, 0.76, 0.42], main=[0.83, 0.86, 0.30]),
         "b": dict(header=[0.67, 0.82, 0.46], kapsel_klein=[0.71, 0.80, 0.50], main=[0.81, 0.90, 0.34]),
         "c": dict(header=[0.69, 0.78, 0.38], kapsel_klein=[0.72, 0.76, 0.40], main=[0.83, 0.86, 0.29])}
for k, w in WERTE.items():
    var = {}
    for name, logo in w.items():
        e = dict(st[name])
        e.update(v.get(name, {}))
        e["logo"] = logo
        var[name] = e
    t["varianten"]["l2" + k] = var
json.dump(t, open(os.path.join(hier, "ausschnitte-l2.json"), "w", encoding="utf-8"), indent=1, ensure_ascii=False)
