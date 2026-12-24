using System.Globalization;
using System.Numerics;
using System.Text;
using SilverAndAsh.Core.Presentation;

Vector3[] pivots =
[
    new(0f, 0.46f, -0.23f), new(0f, 0.68f, 0.24f), new(0f, 0.76f, 0.33f), new(-0.19f, 0.67f, 0.16f), new(-0.31f, 0.38f, 0.22f),
    new(0.19f, 0.67f, 0.16f), new(0.31f, 0.38f, 0.22f), new(-0.10f, 0.44f, -0.22f), new(-0.22f, 0.07f, -0.04f), new(0.10f, 0.44f, -0.22f), new(0.22f, 0.07f, -0.04f),
];
var rig = new Rig(GhoulPose.Parts, pivots);
var frames = new Matrix4x4[11];
var turns = new Matrix4x4[11];
var sb = new StringBuilder();
var dirs = new (string, Vector3)[] { ("vorn", new(0, 0, -1)), ("seiteP", new(1, 0, 0)), ("seiteN", new(-1, 0, 0)), ("hinten", new(0, 0, 1)) };
foreach (var variant in new[] { RecoilVariant.A, RecoilVariant.B })
foreach (var (dname, push) in dirs)
foreach (var (pname, crawl, phase) in new[] { ("ruhe", 0f, 0f), ("k0", 1f, 0f), ("k1", 1f, 1.571f), ("k2", 1f, 3.14f), ("k3", 1f, 4.71f) })
foreach (var series in new[] { false, true })
{
    var recoil = new HitRecoil();

    for (var tick = 0; tick <= 40; tick++)
    {
        recoil.Step(tick == 0 ? 0 : 1);
        if (tick == 0 || (series && (tick == 10 || tick == 34)))
        {
            recoil.Hit(push, 0f, variant);
        }

        var posture = GhoulPosture.Of(new GhoulMotion(0f, 0f, phase, crawl));
        posture.Turns(turns);
        var baseFigure = posture.Figure(0f, 0f);
        rig.Pose(turns, baseFigure, frames);
        Dump($"{variant}|{dname}|{pname}|{(series ? 1 : 0)}|{tick}|base|0", frames);
        var figure = GhoulRecoilPose.Pose(posture, recoil, variant, push, 0f, turns, out var slip);
        rig.Pose(turns, figure, frames);
        Dump($"{variant}|{dname}|{pname}|{(series ? 1 : 0)}|{tick}|hit|{slip.ToString("F4", CultureInfo.InvariantCulture)}", frames);
    }

    // hop of the turn
    for (var u = 0; u <= 8; u++)
    {
        var posture = GhoulPosture.Of(new GhoulMotion(0f, 0f, phase, crawl));
        var recoil2 = new HitRecoil();
        recoil2.Hit(push, 0f, variant);
        recoil2.Step(3 + u);
        var figure = GhoulRecoilPose.Pose(posture, recoil2, variant, push, MathF.Sin(MathF.PI * u / 8f), turns, out var slip);
        rig.Pose(turns, figure, frames);
        Dump($"{variant}|{dname}|{pname}|{(series ? 1 : 0)}|{100 + u}|hit|{slip.ToString("F4", CultureInfo.InvariantCulture)}", frames);
    }
}
File.WriteAllText(args[0], sb.ToString());

void Dump(string key, Matrix4x4[] f)
{
    sb.Append(key);
    foreach (var m in f)
    {
        foreach (var v in new[] { m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24, m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44 })
        {
            sb.Append(';').Append(v.ToString("R", CultureInfo.InvariantCulture));
        }
    }
    sb.AppendLine();
}
