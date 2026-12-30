#!/usr/bin/env python3
"""Probe #438: setzt die Probe zum Filmen in die eigene Arbeitskopie ein. Nie committen, was dabei in src/ entsteht.

    python -X utf8 design/proben/animation/brunnen-438/spiel/einsetzen.py            einsetzen (sauberes src/ noetig)
    python -X utf8 design/proben/animation/brunnen-438/spiel/einsetzen.py --zurueck  alles wieder herausnehmen
"""
import shutil
import subprocess
import sys
from pathlib import Path

HIER = Path(__file__).resolve().parent
REPO = HIER.parents[4]
CORE = REPO / "src" / "SilverAndAsh.Core"
GAME = REPO / "src" / "SilverAndAsh.Game"

NEU = {
    "WellRise.cs": CORE / "Presentation" / "WellRise.cs",
    "WellProbe.cs": CORE / "Presentation" / "WellProbe.cs",
    "WellProbeScenes.cs": CORE / "Photos" / "WellProbeScenes.cs",
    "WellRiseView.cs": GAME / "Rendering" / "WellRiseView.cs",
}

# Datei -> Liste (alt, neu); jedes alt muss genau einmal vorkommen.
AENDERN = {
    GAME / "WorldPainter.cs": [
        ("wellView.Draw(session.GameWorld.Well, session.Seconds, viewCone);",
         "if (SilverAndAsh.Core.Presentation.WellProbe.Prompt is not null && session.GameWorld.Well is { } probeWell && wellView.Ready is { } readyWell)\n"
         "        {\n"
         "            WellRiseView.DrawWell(readyWell, probeWell.Position, (float)session.Seconds, levelShader, session.GameWorld.Ticks);\n"
         "        }\n"
         "        else\n"
         "        {\n"
         "            wellView.Draw(session.GameWorld.Well, session.Seconds, viewCone);\n"
         "        }\n"),
        ("session.ShardView.Draw(session.GameWorld.Ticks, alpha, levelShader, lootModels);",
         "session.ShardView.Draw(session.GameWorld.Ticks, alpha, levelShader, lootModels);\n"
         "        if (session.GameWorld.Well is { } shownWell)\n"
         "        {\n"
         "            WellRiseView.DrawPiece(levelShader, lootModels, shownWell.Position, session.GameWorld.Ticks / 60.0, session.GameWorld.Ticks);\n"
         "        }\n"),
    ],
    GAME / "Rendering" / "WellOfSiriusView.cs": [
        ("    /// <summary>Draws the well if there is one",
         "    public TexturedModel? Ready => _ready;\n\n    /// <summary>Draws the well if there is one"),
    ],
    GAME / "Rendering" / "TexturedModel.cs": [
        ("public void DrawBent(int index, Matrix4x4 frame, ReadOnlySpan<Vector3> positions)",
         "public void DrawBent(int index, Matrix4x4 frame, ReadOnlySpan<Vector3> positions, Vector2 uvOffset = default)"),
        ("DrawPart(index, frame, positions, 1f, TextureFor(index, null), default, 0f);",
         "DrawPart(index, frame, positions, 1f, TextureFor(index, null), uvOffset, 0f);"),
    ],
    CORE / "Gameplay" / "WellOfSirius.cs": [
        ("public bool CanInteract => !IsSpent;",
         "public bool CanInteract => !IsSpent && SilverAndAsh.Core.Presentation.WellProbe.Prompt != \"\";"),
        ('return new($"Use {Name}", !IsSpent);',
         'return new(SilverAndAsh.Core.Presentation.WellProbe.Prompt ?? $"Use {Name}", CanInteract);'),
    ],
    CORE / "Photos" / "MotionScenes.cs": [
        ('        new("blade-charge",', '        .. WellProbeScenes.All,\n        new("blade-charge",'),
    ],
}


def main():
    if "--zurueck" in sys.argv:
        subprocess.run(["git", "checkout", "--", *[str(p) for p in AENDERN]], cwd=REPO, check=True)
        for ziel in NEU.values():
            ziel.unlink(missing_ok=True)
        print("zurueckgenommen")
        return
    for datei, paare in AENDERN.items():
        text = datei.read_text(encoding="utf-8-sig")
        roh = datei.read_bytes()
        bom = roh.startswith(b"\xef\xbb\xbf")
        crlf = b"\r\n" in roh
        text = text.replace("\r\n", "\n")
        for alt, neu in paare:
            if text.count(alt) != 1:
                sys.exit(f"{datei.name}: {alt[:50]!r} kommt {text.count(alt)}-mal vor")
            text = text.replace(alt, neu)
        if crlf:
            text = text.replace("\n", "\r\n")
        datei.write_bytes((b"\xef\xbb\xbf" if bom else b"") + text.encode("utf-8"))
    for name, ziel in NEU.items():
        shutil.copyfile(HIER / name, ziel)
    print("eingesetzt")


if __name__ == "__main__":
    main()
