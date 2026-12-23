# PROBE-EINGRIFF #1377: nicht fuer main und nie committen (danach: git checkout -- src/).
# Macht aus einem Spielstart (--photo crossbow-skeleton-rest-4m oder -announce-4m) viele Bilder des Skeletts.
# Zeile der Liste: name abstand,drehung,kameraGier,neigung (Meter, Grad). Nur einmal ausfuehren, dann Debug bauen, dann serie.sh.
p="src/SilverAndAsh.Game/Rendering/CrossbowSkeletonViews.cs"; b=open(p,encoding="utf-8",newline="").read(); nl="\r\n" if "\r\n" in b else "\n"
a="        var model = stance == CrossbowSkeletonStance.Announce ? announce : rest;"
x='''        if (Environment.GetEnvironmentVariable("SKELETT_PROBE") is { } text)
        {
            if (Environment.GetEnvironmentVariable("SKELETT_STANCE") != stance.ToString()) return;
            var probe = text.Split(',').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var away = Vector3.Transform(-facing, Matrix4x4.CreateRotationY(probe[2] * MathF.PI / 180f));
            position += (facing * 4f) + (away * probe[0]);
            facing = Vector3.Transform(-away, Matrix4x4.CreateRotationY(probe[1] * MathF.PI / 180f));
        }
'''.replace("\n",nl)
assert b.count(a)==1 and b.count("if (view.MaySee(")==1
b=b.replace(a,x+a).replace("if (view.MaySee(",'if (Environment.GetEnvironmentVariable("SKELETT_PROBE") is not null || view.MaySee(')
open(p,"w",encoding="utf-8",newline="").write(b)
p="src/SilverAndAsh.Game/WorldPainter.cs"; b=open(p,encoding="utf-8",newline="").read(); nl="\r\n" if "\r\n" in b else "\n"
a="        // Every shake of the camera - a hit (issue #1021)"; assert b.count(a)==1
x='''        if (Environment.GetEnvironmentVariable("SKELETT_PROBE") is { } text)
        {
            var probe = text.Split(',').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture) * MathF.PI / 180f).ToArray();
            var flat = Vector3.Normalize(new Vector3(forward.X, 0f, forward.Z));
            forward = (Vector3.Transform(flat, Matrix4x4.CreateRotationY(probe[2])) * MathF.Cos(probe[3])) + (Vector3.UnitY * MathF.Sin(probe[3]));
        }
'''.replace("\n",nl)
open(p,"w",encoding="utf-8",newline="").write(b.replace(a,x+a))
p="src/SilverAndAsh.Game/PhotoRunner.cs"; b=open(p,encoding="utf-8",newline="").read(); nl="\r\n" if "\r\n" in b else "\n"
a="            worldPainter.Draw(alpha: 1f, SimulationClock.SecondsPerTick, look);"+nl+"            Raylib.BeginDrawing();"+nl+"            DrawPhotoScreen(setup);"
assert b.count(a)>=1
x='''            // PROBE-EINGRIFF #1377 (nicht fuer main): viele Kameras aus einem Spielstart.
            if (Environment.GetEnvironmentVariable("SKELETT_LISTE") is { } liste)
            {
                foreach (var zeile in File.ReadAllLines(liste).Where(z => z.Length > 0))
                {
                    var teile = zeile.Split(' ');
                    Environment.SetEnvironmentVariable("SKELETT_PROBE", teile[1]);
                    worldPainter.Draw(alpha: 1f, SimulationClock.SecondsPerTick, look);
                    Raylib.BeginDrawing();
                    DrawPhotoScreen(setup);
                    Raylib.EndDrawing();
                    picture.SaveAs(Path.Combine(photos.Folder, $"{teile[0]}.png"));
                }

                continue;
            }

'''.replace("\n",nl)
open(p,"w",encoding="utf-8",newline="").write(b.replace(a,x+a,1))
