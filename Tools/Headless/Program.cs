using System;
using GeneGearSim;
using GeneGearSim.Canonical;

// Canonical 冒烟测试：四阵营建局、部署、推进、波次。
internal static class Program
{
    private static int Main()
    {
        string[] factions = { "plant", "human", "third", "chaos" };
        foreach (var f in factions)
        {
            var s = new CanonicalSimulation(f, 42u);
            Console.WriteLine(f + " cards=" + s.Cards.Count + " energy=" + s.Energy
                + " core=" + s.Core + " board=" + s.Rows + "x" + s.Cols + " phase=" + s.Phase);
            if (s.Cards.Count == 0) { Console.WriteLine("FAIL no cards " + f); return 1; }
        }
        var sim = new CanonicalSimulation("plant", 42u);
        if (!sim.TryDeploy("sym_amp", 2, 1)) { Console.WriteLine("FAIL deploy sym_amp"); return 1; }
        Console.WriteLine("PASS deploy sym_amp energy=" + sim.Energy);
        sim.StartWave();
        for (int i = 0; i < 2000; i++) sim.Step();
        Console.WriteLine("after 100s phase=" + sim.Phase + " wave=" + sim.ActiveWaveId
            + " cleared=" + sim.ClearedWave + " kills=" + sim.StatKills + " core=" + sim.Core);
        Console.WriteLine("PASS canonical smoke");
        return 0;
    }
}
