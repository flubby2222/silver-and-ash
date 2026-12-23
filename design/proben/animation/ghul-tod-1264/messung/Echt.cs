using System.Numerics;
using SilverAndAsh.BotRun;
using SilverAndAsh.Core;
using SilverAndAsh.Core.Gameplay;
using SilverAndAsh.Core.Presentation;
using SilverAndAsh.Core.World;

/// <summary>Ein Ghul, der in einem echten Lauf gestorben ist: Haltung des letzten Bildes davor, Ort, Blick und das Level mit geschlossenen Tueren.</summary>
sealed record EchterTod(int Seed, WeaponKind Waffe, int Ghul, bool Stark, Vector3 Ort, Vector3 Blick, GhoulMotion Haltung, float Zucken, Vector3 Schritt, Level Level)
{
    public Matrix4x4 Platz => Matrix4x4.CreateScale(Stark ? 1.3f : 1f) * Matrix4x4.CreateRotationY(MathF.Atan2(Blick.X, Blick.Z)) * Matrix4x4.CreateTranslation(Ort);
}

/// <summary>Spielt Laeufe mit dem Kampf-Bot aus tools/SilverAndAsh.BotRun (GameWorld.Tick, erzeugte Level) und sammelt jeden toten Ghul.</summary>
static class Echt
{
    public static EchterTod[] Sammle(int von, int bis)
    {
        var balance = BalanceFile.Load("assets/balance.json").Balance;
        var vorlagen = RoomTemplateParser.LoadAll("assets/rooms");
        return [.. (from seed in Enumerable.Range(von, bis - von + 1) from waffe in FightWeapons.All select (seed, waffe))
            .AsParallel().AsOrdered().WithDegreeOfParallelism(5).SelectMany(x => Lauf(new LevelZero(vorlagen).NewRun(x.seed, balance), x.seed, x.waffe, balance))];
    }

    private static List<EchterTod> Lauf(GameWorld world, int seed, WeaponKind waffe, Balance balance)
    {
        var tote = new List<EchterTod>();
        if (world.Player.Melee != waffe && !world.Player.RangedSlots.Any(slot => slot?.Kind == waffe)) GiveOptions.GiveTo(world, [GiveOptions.Find(waffe.ToString())]);
        var play = new Play(world, new Report(), $"seed {seed}");
        var bot = new FightBot(play, waffe, balance);
        // Schritt: wie weit der Ghul in seinem letzten lebenden Tick gegangen ist.
        var orte = new Dictionary<int, (Vector3 Ort, Vector3 Schritt)>();
        var stand = new Dictionary<int, (GhoulMotion Haltung, HitReaction Zucken)>();
        var (letzte, zuletzt) = ((0, 0), 0L);
        const float Dt = SimulationClock.SecondsPerTick;
        while (!world.IsWon && !world.Player.IsDead && world.Ticks < 60 * 60 * 6 && world.Ticks - zuletzt < 1800)
        {
            play.Tick(bot.Next());
            play.Events.Clear();
            if (Play.Cell(world.Player.Position) is var hier && hier != letzte) (letzte, zuletzt) = (hier, world.Ticks);

            // Wie GhoulAnimations: erst die Ereignisse, dann die Zeit, dann der Kriechtakt aus der Geschwindigkeit.
            foreach (var e in world.Events)
            {
                if (e is GhoulDied tot && stand.TryGetValue(tot.GhoulId, out var s) && world.Ghouls.First(g => g.Id == tot.GhoulId) is var g)
                    tote.Add(new(seed, waffe, g.Id, g.IsVariant, g.Position, g.Facing, s.Haltung, s.Zucken.EasedFlinch, orte.TryGetValue(g.Id, out var o) ? o.Schritt : default, world.Level));
                else if (e is GhoulHit { Kind: DamageKind.Strike } hit && stand.TryGetValue(hit.GhoulId, out s)) stand[hit.GhoulId] = s with { Zucken = HitReaction.Struck(hit.Critical) };
                else if (e is GhoulStruck schlag && stand.TryGetValue(schlag.GhoulId, out s)) stand[schlag.GhoulId] = s with { Haltung = s.Haltung with { Lunge = 1 } };
            }
            foreach (var ghul in world.Ghouls.Where(g => !g.IsDead && g.Emergence.IsPresent))
            {
                var s = stand.GetValueOrDefault(ghul.Id);
                orte[ghul.Id] = (ghul.Position, orte.TryGetValue(ghul.Id, out var o) ? ghul.Position - o.Ort : default);
                var (phase, kriechen) = GhoulGait.Advance(s.Haltung.CrawlPhase, s.Haltung.Crawl, GhoulGait.SpeedOf(ghul.Velocity), Dt);
                stand[ghul.Id] = (new(ghul.WindUpProgress, MathF.Max(0, s.Haltung.Lunge - (Dt / .2f)), phase, kriechen), s.Zucken.After(Dt));
            }
        }
        return tote;
    }

    private sealed record Wert(EchterTod Tod, GhoulDeathStyle Frei, GhoulDeathStyle NachPlatz, float Lebend, float[] Ohne, float[] OhneEnde, float[] Mit, float[] MitEnde, float[] Schub, float[] Bruch, float[] BruchMit);

    /// <summary>Wie viel mm der Rumpf im ersten Tick des Falls anders vorankommt als im letzten Tick des Lebens.</summary>
    private static float Bruch(GhoulDeathTable tabelle, GhoulDeathStyle stil, EchterTod tod, Matrix4x4[] start, bool mitWeg)
    {
        var fall = new GhoulDeathPlay(tabelle, stil, tod.Stark, start);
        var f = new Matrix4x4[start.Length];
        fall.Step();
        fall.Frames(f);
        var schritt = Vector3.TransformNormal(f[0].Translation - start[0].Translation, tod.Platz);
        if (mitWeg) schritt += new GhoulDeathWay(tod.Level, fall, tod.Platz, tod.Schritt).At(1);
        return ((schritt - tod.Schritt) with { Y = 0 }).Length() * 1000f;
    }

    /// <summary>Jeder echte Tod in allen drei Fassungen, ohne und mit Schub; dazu, was die Wahl mit und ohne Blick auf den Platz gezogen haette.</summary>
    public static int Bericht(GhoulDeathTable tabelle, Modell[] modelle, Func<GhoulMotion, Modell, Matrix4x4[]> haltung, int von, int bis)
    {
        var tote = Sammle(von, bis);
        var stile = Enum.GetValues<GhoulDeathStyle>();
        var wahl = tote.GroupBy(t => (t.Seed, t.Waffe)).SelectMany(lauf =>
        {
            var (frei, platz) = (new GhoulDeathChoice(lauf.Key.Seed), new GhoulDeathChoice(lauf.Key.Seed));
            return lauf.Select(t => (Tod: t, Frei: frei.Next(), NachPlatz: platz.Next(tabelle, t.Stark, t.Level, t.Platz))).ToArray();
        }).ToArray();
        var werte = wahl.AsParallel().AsOrdered().WithDegreeOfParallelism(5).Select(w =>
        {
            var m = modelle[w.Tod.Stark ? 1 : 0];
            var ruck = new HitReaction(0, false, MathF.Sqrt(w.Tod.Zucken)).Jerk;
            Matrix4x4[] start = [.. haltung(w.Tod.Haltung, m).Select(f => f * ruck)];
            var e = stile.Select(s => Wand.Fall(tabelle, s, w.Tod.Stark, w.Tod.Level, w.Tod.Platz, start, m, w.Tod.Schritt)).ToArray();
            return new Wert(w.Tod, w.Frei, w.NachPlatz, e[0].Lebend, [.. e.Select(x => x.Vorher)], [.. e.Select(x => x.VorherEnde)], [.. e.Select(x => x.Nachher)], [.. e.Select(x => x.NachherEnde)], [.. e.Select(x => x.Schub)],
                [.. stile.Select(s => Bruch(tabelle, s, w.Tod, start, false))], [.. stile.Select(s => Bruch(tabelle, s, w.Tod, start, true))]);
        }).ToArray();
        Console.WriteLine($"{tote.Length} tote Ghule aus {tote.Select(t => (t.Seed, t.Waffe)).Distinct().Count()} Laeufen (Seeds {von} bis {bis}, 5 Waffen), davon stark {tote.Count(t => t.Stark)}");
        Console.WriteLine($"Boden in allen Leveln: {string.Join(", ", tote.Select(t => t.Level).Distinct().SelectMany(l => Enumerable.Range(0, l.Width).SelectMany(x => Enumerable.Range(0, l.Depth).Select(z => l[x, z]))).Where(c => !c.IsSolid).Select(c => c.FloorHeight).Distinct().Order())} m");
        Zeile("lebend im Augenblick des Todes", werte.Select(w => w.Lebend));
        foreach (var s in stile) Zeile($"{s} ohne Schub, im Fall", werte.Select(w => w.Ohne[(int)s]));
        Zeile("Wahl frei, ohne Schub, im Fall", werte.Select(w => w.Ohne[(int)w.Frei]));
        Zeile("Wahl frei, ohne Schub, am Ende", werte.Select(w => w.OhneEnde[(int)w.Frei]));
        Zeile("Wahl nach Platz, ohne Schub, am Ende", werte.Select(w => w.OhneEnde[(int)w.NachPlatz]));
        Zeile("Wahl frei, mit Schub, im Fall", werte.Select(w => w.Mit[(int)w.Frei]));
        Zeile("Wahl frei, mit Schub, am Ende", werte.Select(w => w.MitEnde[(int)w.Frei]));
        Zeile("Wahl nach Platz, mit Schub, im Fall", werte.Select(w => w.Mit[(int)w.NachPlatz]));
        Zeile("Wahl nach Platz, mit Schub, am Ende", werte.Select(w => w.MitEnde[(int)w.NachPlatz]));
        Zeile("Verschiebung bei freier Wahl", werte.Select(w => w.Schub[(int)w.Frei]));
        Zeile("Verschiebung bei Wahl nach Platz", werte.Select(w => w.Schub[(int)w.NachPlatz]));
        Console.WriteLine($"gezogen frei: {string.Join(", ", stile.Select(s => $"{s} {werte.Count(w => w.Frei == s)}"))}; nach Platz: {string.Join(", ", stile.Select(s => $"{s} {werte.Count(w => w.NachPlatz == s)}"))}");
        Console.WriteLine($"Letzter lebender Tick: steht {tote.Count(t => t.Schritt.Length() < .001f)}, geht {tote.Count(t => t.Schritt.Length() >= .001f)}; davon mit Kriechgewicht unter 0,95: {tote.Count(t => t.Schritt.Length() >= .001f && t.Haltung.Crawl < .95f)}");
        Zeile("Tempo-Sprung im ersten Tick, vorher", werte.Select(w => w.Bruch[(int)w.Frei]));
        Zeile("Tempo-Sprung im ersten Tick, nachher", werte.Select(w => w.BruchMit[(int)w.Frei]));
        foreach (var w in werte.OrderByDescending(w => w.Bruch[(int)w.Frei]).Take(3))
            Console.WriteLine($"  Sprung {w.Bruch[(int)w.Frei]:0} mm: Seed {w.Tod.Seed} {w.Tod.Waffe} Ghul {w.Tod.Ghul} {w.Frei}, Schritt {w.Tod.Schritt.Length() * 1000:0} mm, {w.Tod.Haltung}");
        foreach (var w in werte.OrderByDescending(w => w.MitEnde[(int)w.NachPlatz]).ThenByDescending(w => w.Mit[(int)w.NachPlatz]).Take(4))
            Console.WriteLine($"  Seed {w.Tod.Seed} {w.Tod.Waffe} Ghul {w.Tod.Ghul} {(w.Tod.Stark ? "stark" : "normal")} {w.NachPlatz} Ort {w.Tod.Ort.X:0.00}/{w.Tod.Ort.Z:0.00} Blick {w.Tod.Blick.X:0.00}/{w.Tod.Blick.Z:0.00}: lebend {w.Lebend:0}, Fall {w.Mit[(int)w.NachPlatz]:0}, Ende {w.MitEnde[(int)w.NachPlatz]:0}, Schub {w.Schub[(int)w.NachPlatz]:0}");
        return 0;

        static void Zeile(string titel, IEnumerable<float> mm)
        {
            var v = mm.Order().ToArray();
            Console.WriteLine($"{titel,-40} ueber 20 mm: {v.Count(x => x > 20),4} ({100f * v.Count(x => x > 20) / v.Length,4:0.0} %)  ueber 100: {v.Count(x => x > 100),4}  ueber 300: {v.Count(x => x > 300),4}  95 % bis {v[(int)(v.Length * .95f)],4:0}  max {v[^1],5:0} mm");
        }
    }
}
