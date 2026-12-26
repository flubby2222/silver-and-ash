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
for name in ("LayerProbe.cs", "WalkProbe.cs"):
    with open(os.path.join(SPIEL, "Probe", name), "w", encoding="utf-8", newline="\n") as f:
        f.write(lesen(name))

# Begehbar (WalkProbe.cs): Start in der Halle, und der Datenordner des Spielers bleibt in dieser Kopie unerreichbar.
ORT = "Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)"
aendern(os.path.join(SPIEL, "Program.cs"),
        ("        log?.Info(start.Description);\n",
         "        log?.Info(start.Description);\n        if (SilverAndAsh.Game.Probe.WalkProbe.On)\n        {\n"
         "            newWorld = (_, balance) => SilverAndAsh.Game.Probe.WalkProbe.NewWorld(balance);\n"
         "            nextWorld = world => SilverAndAsh.Game.Probe.WalkProbe.NewWorld(world.Balance);\n"
         "            startOnTitle = false;\n        }\n"))
for datei in ("Program.cs", "GameStart.cs", os.path.join("Recording", "ClipRecording.cs")):
    pfad = os.path.join(SPIEL, datei)
    with open(pfad, encoding="utf-8-sig") as f:
        text = f.read()
    assert ORT in text, pfad
    with open(pfad, "w", encoding="utf-8", newline="\n") as f:
        f.write(text.replace(ORT, "SilverAndAsh.Game.Probe.WalkProbe.Data"))
aendern(os.path.join(SPIEL, "GameStart.cs"),
        ("        Raylib.SetConfigFlags(photos switch\n        {\n",
         "        Raylib.SetConfigFlags(photos switch\n        {\n"
         "            null when Probe.WalkProbe.Hidden => ConfigFlags.HiddenWindow | ConfigFlags.ResizableWindow,\n"),
        ("if (photos is null && window is null && FullScreenToggle", "if (photos is null && window is null && !Probe.WalkProbe.Hidden && FullScreenToggle"))
aendern(os.path.join(SPIEL, "Audio", "SoundPlayer.cs"),
        ("        Raylib.InitAudioDevice();\n",
         "        if (Probe.WalkProbe.Hidden)\n        {\n            return new SoundPlayer(false, [], [], null, log);\n        }\n\n        Raylib.InitAudioDevice();\n"))
aendern(os.path.join(SPIEL, "GameLoop.cs"),
        ("frame.Frozen, debugInfo: true)", "frame.Frozen, debugInfo: false)"),
        ("        screenPainter.DrawClipNotice(Screen(), clips.Saving);\n        Raylib.EndDrawing();\n",
         "        screenPainter.DrawClipNotice(Screen(), clips.Saving);\n        Raylib.EndDrawing();\n        Probe.WalkProbe.AfterFrame(session.Player);\n"))
# Die Schilder des Musterraums gehoeren nicht in die Halle.
aendern(os.path.join(KOPIE, "src", "SilverAndAsh.Core", "Course", "WorldSigns.cs"),
        ("return ShowroomLayout.Build().Labels;", "return null;"))
