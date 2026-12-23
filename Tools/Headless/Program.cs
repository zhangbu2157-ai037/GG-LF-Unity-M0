using System;
using GeneGearSim;

internal static class Program
{
    private static bool Try(Simulation sim, CardId c, int col, int row)
    { return sim.UnitAt(col, row) == null && sim.Apply(Command.Deploy(sim.Tick, c, col, row)); }

    private static void Policy(Simulation sim)
    {
        // 通用布阵：col0 经济、col1/2 输出、col3 前排；按模式选卡
        CardId eco = sim.Mode == ProtocolMode.Ark ? CardId.OilWell
            : sim.Mode == ProtocolMode.Observer ? CardId.SpaceAcc : CardId.SymAmp;
        CardId dps = sim.Mode == ProtocolMode.Ark ? CardId.Infantry
            : sim.Mode == ProtocolMode.Observer ? CardId.Marker : CardId.Sprout;
        CardId front = sim.Mode == ProtocolMode.Ark ? CardId.ShieldTroop
            : sim.Mode == ProtocolMode.Observer ? CardId.PhaseAnchor : CardId.WoodWall;
        for (int r = 0; r < Simulation.Rows; r++) Try(sim, dps, 2, r);
        for (int r = 0; r < Simulation.Rows; r++) Try(sim, eco, 0, r);
        for (int r = 0; r < Simulation.Rows; r++) Try(sim, dps, 1, r);
        if ((sim.Mode == ProtocolMode.Ark || sim.Mode == ProtocolMode.Mixed) && sim.Wave >= 3 && sim.Energy > 250)
            for (int r = 0; r < Simulation.Rows; r++) Try(sim, CardId.Sniper, 1, r);
        if ((sim.Mode == ProtocolMode.Observer || sim.Mode == ProtocolMode.Mixed) && sim.Energy > 150)
            for (int r = 0; r < Simulation.Rows; r++) Try(sim, CardId.Frequency, 1, r);
        if ((sim.Mode == ProtocolMode.Symbiosis || sim.Mode == ProtocolMode.Mixed) && sim.Wave >= 3 && sim.Energy > 200)
            for (int r = 0; r < Simulation.Rows; r++) Try(sim, CardId.VineWeaver, 4, r);
        if (sim.Wave >= 3) for (int r = 0; r < Simulation.Rows; r++) Try(sim, front, 3, r);
        if ((sim.Mode == ProtocolMode.Ark || sim.Mode == ProtocolMode.Mixed) && sim.Energy > 600)
            Try(sim, CardId.ElecAmp, 0, 2);
        if (sim.Parts > 0)
            for (int r = 0; r < Simulation.Rows && sim.Parts > 0; r++)
            {
                var u = sim.UnitAt(2, r);
                if (u != null && u.ModG == null) sim.Apply(Command.Equip(sim.Tick, 1, 2, r));
                else if (u != null && u.ModM == null) sim.Apply(Command.Equip(sim.Tick, 3, 2, r));
            }
    }

    private static int Main()
    {
        var a = new Simulation(42u); var b = new Simulation(42u);
        foreach (var s in new[] { a, b }) s.Apply(Command.Deploy(0, CardId.SymAmp, 0, 3));
        for (int i = 0; i < 600; i++) { a.Step(); b.Step(); }
        if (a.StateHash() != b.StateHash()) { Console.WriteLine("FAIL determinism"); return 1; }
        Console.WriteLine("PASS determinism hash=" + a.StateHash());

        // 回收再部署保留生命
        var rec = new Simulation(7u, ProtocolMode.Ark);
        rec.Apply(Command.Deploy(0, CardId.Infantry, 2, 2));
        var inf = rec.UnitAt(2, 2); inf.Hp = 123;
        if (!rec.Apply(Command.Recall(0, 2, 2)) || rec.Bench.Count != 1) { Console.WriteLine("FAIL recall"); return 1; }
        for (int i = 0; i < 60; i++) rec.Step();
        if (!rec.Apply(Command.Deploy(rec.Tick, CardId.Infantry, 3, 1)) || rec.UnitAt(3, 1).Hp != 123)
        { Console.WriteLine("FAIL redeploy keeps hp"); return 1; }
        Console.WriteLine("PASS recall/redeploy keeps hp");

        foreach (ProtocolMode mode in Enum.GetValues(typeof(ProtocolMode)))
        {
            var sim = new Simulation(12345u, mode);
            int guard = 0;
            while (sim.Phase == Phase.Playing && guard++ < 400000) { Policy(sim); sim.Step(); }
            Console.WriteLine(mode + " phase=" + sim.Phase + " wave=" + sim.Wave + "/" + sim.TotalWaves
                + " core=" + sim.Core + " tick=" + sim.Tick + " parts=" + sim.Parts
                + " commands=" + sim.CommandLog.Count + " records=" + sim.Records.Count);
            if (sim.Phase == Phase.Playing) { Console.WriteLine("FAIL " + mode + " did not finish"); return 1; }
            if (mode == ProtocolMode.Mixed) Console.WriteLine(Review.Generate(sim));
        }
        Console.WriteLine("PASS all modes finished");
        return 0;
    }
}
