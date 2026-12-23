# Schreibt Astras Fassung (Runde 2, Commit 3b0518f9) als Teil-Haltungen je Tick fuer den Vergleich im Spiel.
#   git show 3b0518f9:design/proben/animation/todesanimation-astra-1264/astra.py > <tmp>/astra.py
#   blender -b --factory-startup --python-exit-code 1 -P astra_export.py -- <tmp>/astra.py ghul
# Gerechnet wird mit Astras Code und dem heutigen Modell; hier steht nur das Umschreiben in Zeilenvektoren und C#.
import os, sys
HIER = os.path.dirname(os.path.abspath(__file__))
quelle = open(sys.argv[-2], encoding="utf8").read().split("from mathutils.bvhtree import BVHTree")[0]
raum = {"__file__": os.path.join(HIER, "astra.py"), "__name__": "astra"}
exec(compile(quelle, "astra.py", "exec"), raum)
TEILE = ["torso", "head", "jaw", "upper_arm_nx", "forearm_nx", "upper_arm_px", "forearm_px", "thigh_nx", "shin_nx", "thigh_px", "shin_px"]
z = ["using System.Numerics;", "", "namespace SilverAndAsh.Core.Presentation;", "",
     "/// <summary>Astra's version of round 2 of issue #1264, tick by tick, only to compare it in the game (written by astra_export.py).</summary>",
     "public static class GhoulDeathAstra", "{", "    // Per tick and part: turn (x, y, z, w) and pivot.", "    private static readonly float[] Data =", "    ["]
from mathutils import Matrix
n = raum["end"] + 1
for t in range(n):
    r = []
    for teil in TEILE:
        q = Matrix(raum["frames"][t][teil].tolist()).to_quaternion()
        r += [q.x, q.y, q.z, q.w, *raum["frames"][t][teil][:3, 3]]
    z.append("        " + ", ".join("%.4ff" % v for v in r) + ",")
z += ["    ];", "", "    /// <summary>The last tick that moves.</summary>", "    public const int RestTicks = %d;" % (n - 1), "",
      "    /// <summary>The frames of the parts in the figure's space at a tick.</summary>",
      "    public static void Frames(int tick, Span<Matrix4x4> frames)", "    {",
      "        for (var i = 0; i < %d; i++)" % len(TEILE), "        {",
      "            var d = Data.AsSpan(((Math.Min(tick, RestTicks) * %d) + i) * 7, 7);" % len(TEILE),
      "            frames[i] = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(new(d[0], d[1], d[2], d[3])));",
      "            frames[i].Translation = new(d[4], d[5], d[6]);", "        }", "    }", "}", ""]
open(os.path.join(HIER, "GhoulDeathAstra.cs"), "w", encoding="utf8", newline="\n").write("\n".join(z))
