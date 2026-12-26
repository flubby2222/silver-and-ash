"""Setzt die Schichten der Probe #1585 in eine Kopie des Spiels ein (nie in den Quellbaum).  einsetzen.py <Kopie>"""
import os
import sys

HIER, KOPIE = os.path.dirname(os.path.abspath(__file__)), sys.argv[1]
SPIEL = os.path.join(KOPIE, "src", "SilverAndAsh.Game")


def aendern(pfad, *ersatz):
    with open(pfad, encoding="utf-8-sig", newline="") as f:
        text = f.read().replace("\r\n", "\n")
    for alt, neu in ersatz:
        assert text.count(alt) == 1, "%s: %d-mal gefunden: %s" % (pfad, text.count(alt), alt[:80])
        text = text.replace(alt, neu)
    with open(pfad, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def lesen(name):
    with open(os.path.join(HIER, name), encoding="utf-8") as f:
        return f.read()


aendern(os.path.join(KOPIE, "assets", "shaders", "level.fs"),
        ("void main()\n", lesen("schichten.glsl") + "\nvoid main()\n"),
        ("    vec3 surface = mix(texture(texture0, fragTexCoord).rgb, flash.rgb",
         "    vec3 albedo = texture(texture0, fragTexCoord).rgb;\n    if (layerOn == 1)\n    {\n        albedo = layered(albedo);\n    }\n"
         "    vec3 surface = mix(albedo, flash.rgb"))
P = "        Probe.LayerProbe."
aendern(os.path.join(SPIEL, "WorldPainter.cs"),
        ("        renderedSurfaces = session.GameWorld.Surfaces;\n    }\n",
         "        renderedSurfaces = session.GameWorld.Surfaces;\n%sSetLevel(levelShader.Shader, renderedLevel);\n    }\n" % P),
        ("            renderedSurfaces = session.GameWorld.Surfaces;\n        }\n",
         "            renderedSurfaces = session.GameWorld.Surfaces;\n    %sSetLevel(levelShader.Shader, renderedLevel);\n        }\n" % P),
        ("        levelRenderer.Draw();\n", P + "Blocks(true);\n        levelRenderer.Draw();\n" + P + "Blocks(false);\n"),
        ("        wallPillarView.Draw(", P + "Blocks(true);\n        wallPillarView.Draw("),
        ("        foreach (var dummy in session.GameWorld.Dummies)", P + "Blocks(false);\n        foreach (var dummy in session.GameWorld.Dummies)"))
os.makedirs(os.path.join(SPIEL, "Probe"), exist_ok=True)
with open(os.path.join(SPIEL, "Probe", "LayerProbe.cs"), "w", encoding="utf-8", newline="\n") as f:
    f.write(lesen("LayerProbe.cs"))
