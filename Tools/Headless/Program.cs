using System;
using GeneGearSim;

internal static class Program
{
    private static Simulation AutoPlay(uint seed)
    {
        var sim = new Simulation(seed);
        int guard = 0;
        while (sim.Phase == Phase.Playing && guard++ < 200000)
        {
            // Simple policy: amps first, sprouts in every row, walls in front,
            // equip nerve/self-gear on the second-column sprouts when possible.
            for (int r = 0; r < Simulation.Rows; r++)
                if (sim.UnitAt(0, r) == null) sim.Apply(Command.Deploy(sim.Tick, CardId.SymAmp, 0, r));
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
        return sim;
    }

    private static int Main()
    {
        // Same seed + same tick-tagged commands must produce the same state.
        var a = new Simulation(42u);
        var b = new Simulation(42u);
        foreach (var s in new[] { a, b }) s.Apply(Command.Deploy(0, CardId.SymAmp, 0, 3));
        for (int i = 0; i < 600; i++)
        {
            if (i == 60)
                foreach (var s in new[] { a, b }) s.Apply(Command.Deploy(60, CardId.Sprout, 2, 3));
            a.Step();
            b.Step();
        }
        if (a.StateHash() != b.StateHash() || a.Tick != b.Tick || a.Phase != b.Phase)
        {
            Console.WriteLine("FAIL lockstep determinism");
            return 1;
        }

        // Replaying the recorded CommandLog from the seed must reproduce the
        // exact state, not merely an equal-looking summary.
        var replay = Simulation.Replay(42u, a.CommandLog, 600);
        if (a.StateHash() != replay.StateHash() || a.Tick != replay.Tick || a.Phase != replay.Phase
            || a.CommandLog.Count != replay.CommandLog.Count)
        {
            Console.WriteLine("FAIL command-log replay");
            return 1;
        }
        Console.WriteLine("PASS deterministic replay hash=" + a.StateHash() + " tick=" + a.Tick + " phase=" + a.Phase);

        // Closed loop auto-play must actually win the six-wave campaign.
        var sim = AutoPlay(12345u);
        Console.WriteLine("loop phase=" + sim.Phase + " wave=" + sim.Wave + " core=" + sim.Core
            + " tick=" + sim.Tick + " parts=" + sim.Parts + " commands=" + sim.CommandLog.Count);
        if (sim.Phase != Phase.Won)
        {
            Console.WriteLine("FAIL closed loop did not win (a finished loss is not a campaign completion)");
            return 1;
        }
        if (sim.Wave != Simulation.TotalWaves || sim.Core <= 0 || sim.CommandLog.Count == 0)
        {
            Console.WriteLine("FAIL closed loop ended in an inconsistent victory state");
            return 1;
        }
        Console.WriteLine("PASS closed loop won (next-wave unlock is now eligible)");

        // A winning command log has to replay to the same final state.
        var winReplay = Simulation.Replay(12345u, sim.CommandLog, sim.Tick + 1);
        if (winReplay.Phase != Phase.Won || winReplay.Tick != sim.Tick || winReplay.StateHash() != sim.StateHash())
        {
            Console.WriteLine("FAIL winning log did not replay to the same final state");
            return 1;
        }
        Console.WriteLine("PASS winning replay hash=" + winReplay.StateHash());

        // With no commands the same seed must end in defeat, with Core fully spent.
        var idle = new Simulation(12345u);
        int guard = 0;
        while (idle.Phase == Phase.Playing && guard++ < 200000) idle.Step();
        if (idle.Phase != Phase.Lost || idle.Core > 0)
        {
            Console.WriteLine("FAIL idle run did not reach a zero-core defeat: phase=" + idle.Phase + " core=" + idle.Core);
            return 1;
        }
        Console.WriteLine("PASS defeat reached phase=" + idle.Phase + " core=" + idle.Core + " tick=" + idle.Tick);
        return 0;
    }
}
