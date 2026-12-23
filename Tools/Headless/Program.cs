using System;
using GeneGearSim;

internal static class Program
{
    private static int Main()
    {
        // Determinism
        var a = new Simulation(42u); var b = new Simulation(42u);
        foreach (var s in new[] { a, b }) s.Apply(Command.Deploy(0, CardId.SymAmp, 0, 3));
        for (int i = 0; i < 600; i++) { a.Step(); b.Step(); }
        if (a.StateHash() != b.StateHash()) { Console.WriteLine("FAIL determinism"); return 1; }
        Console.WriteLine("PASS determinism hash=" + a.StateHash());

        // Closed loop auto-play: build a symbiosis colony, equip mods, finish game
        var sim = new Simulation(12345u);
        int guard = 0;
        while (sim.Phase == Phase.Playing && guard++ < 200000)
        {
            // simple policy: amp first, sprouts in every row, wall front, equip when parts available
            for (int r = 0; r < Simulation.Rows; r++) if (sim.UnitAt(0, r) == null) sim.Apply(Command.Deploy(sim.Tick, CardId.SymAmp, 0, r));
            for (int r = 0; r < Simulation.Rows; r++)
            {
                if (sim.UnitAt(2, r) == null) sim.Apply(Command.Deploy(sim.Tick, CardId.Sprout, 2, r));
                if (sim.UnitAt(1, r) == null) sim.Apply(Command.Deploy(sim.Tick, CardId.Sprout, 1, r));
                if (sim.UnitAt(3, r) == null && sim.Wave >= 3) sim.Apply(Command.Deploy(sim.Tick, CardId.WoodWall, 3, r));
            }
            if (sim.Parts > 0)
                for (int r = 0; r < Simulation.Rows && sim.Parts > 0; r++)
                {
                    var u = sim.UnitAt(2, r);
                    if (u != null && u.ModG == null) sim.Apply(Command.Equip(sim.Tick, 1, 2, r));
                    else if (u != null && u.ModM == null) sim.Apply(Command.Equip(sim.Tick, 3, 2, r));
                }
            sim.Step();
        }
        Console.WriteLine("loop phase=" + sim.Phase + " wave=" + sim.Wave + " core=" + sim.Core
            + " tick=" + sim.Tick + " parts=" + sim.Parts + " commands=" + sim.CommandLog.Count);
        if (sim.Phase == Phase.Playing) { Console.WriteLine("FAIL loop did not finish"); return 1; }
        Console.WriteLine("PASS closed loop finished");
        return 0;
    }
}
