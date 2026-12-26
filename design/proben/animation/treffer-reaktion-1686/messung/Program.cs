var (warden, skeleton) = SilverAndAsh.Core.Presentation.Probe.ProbeMeasure.Dump();
File.WriteAllText(Path.Combine(args[0], "warden.csv"), warden);
File.WriteAllText(Path.Combine(args[0], "skeleton.csv"), skeleton);
