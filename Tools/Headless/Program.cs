using System;
using GeneGearSim;

internal static class Program
{
    private static bool Try(Simulation sim, CardId c, int col, int row)
    { return sim.UnitAt(col, row) == null && sim.Apply(Command.Deploy(sim.Tick, c, col, row)); }

    private static void Policy(Simulation sim)
    {
        // 通用布阵：col0 经济、col1/2 输出、col3 前排；按模式选卡
        CardId eco = sim.Mode == ProtocolMode.Ark || sim.Mode == ProtocolMode.Mixed ? CardId.OilWell
            : sim.Mode == ProtocolMode.Observer ? CardId.SpaceAcc : CardId.SymAmp;
        CardId dps = sim.Mode == ProtocolMode.Ark || sim.Mode == ProtocolMode.Mixed ? CardId.Infantry
            : sim.Mode == ProtocolMode.Observer ? CardId.Marker : CardId.Sprout;
        CardId front = sim.Mode == ProtocolMode.Ark || sim.Mode == ProtocolMode.Mixed ? CardId.ShieldTroop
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
        for (int r = 0; r < Simulation.Rows; r++) Try(sim, front, 3, r);
        for (int r = 0; r < Simulation.Rows; r++) Try(sim, dps, 4, r);
        if (sim.Mode == ProtocolMode.Mixed)
        {
            for (int r = 0; r < Simulation.Rows; r++) Try(sim, CardId.Sprout, 5, r);
            for (int r = 0; r < Simulation.Rows; r++) Try(sim, CardId.Marker, 6, r);
            for (int r = 0; r < Simulation.Rows; r++) Try(sim, CardId.SymAmp, 0, r);
        }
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

        // M1.5 传送门：编号配对改道 + 负载耗能 + 能量不足安全关闭
        {
            var sim = new Simulation(11u, ProtocolMode.Observer);
            sim.Energy = 500;
            if (!sim.Apply(Command.DeployGate(0, 5, 0, 1)) || !sim.Apply(Command.DeployGate(0, 1, 4, 1)))
            { Console.WriteLine("FAIL portal deploy"); return 1; }
            var e = new Enemy { Kind = EnemyKind.Prion, X = 5.4, Row = 0, Hp = 10000, MaxHp = 10000, Speed = 0.1, Dmg = 1, Interval = 1, Mass = 1 };
            sim.Enemies.Add(e);
            sim.Step();
            if (!(e.Row == 4 && e.X > 1 && e.X < 2)) { Console.WriteLine("FAIL portal reroute row=" + e.Row + " x=" + e.X); return 1; }
            double before = sim.Energy;
            for (int i = 0; i < 10; i++) sim.Step();
            if (!(sim.Energy < before)) { Console.WriteLine("FAIL gate load drain"); return 1; }
            sim.Energy = 0.01;
            // 断供：无经济建筑时基础收入不足以维持 2 门负载 -> 安全关闭
            for (int i = 0; i < 30; i++) sim.Step();
            if (sim.UnitAt(5, 0).GateOpen) { Console.WriteLine("FAIL gate safe close"); return 1; }
            Console.WriteLine("PASS portal reroute + gate load + safe close");
        }
        // M1.5 双面镜：投影伤害同步本体
        {
            var sim = new Simulation(12u, ProtocolMode.Observer);
            sim.Energy = 500;
            sim.Apply(Command.Deploy(0, CardId.PhaseAnchor, 2, 2));
            var e = new Enemy { Kind = EnemyKind.Prion, X = 4.5, Row = 2, Hp = 1000, MaxHp = 1000, Speed = 0, Dmg = 1, Interval = 1, Mass = 1 };
            sim.Enemies.Add(e);
            for (int i = 0; i < 15; i++) sim.Step();
            if (!(e.Hp <= 970)) { Console.WriteLine("FAIL mirror projection hp=" + e.Hp); return 1; }
            Console.WriteLine("PASS mirror projection syncs damage hp=" + e.Hp);
        }
        // M1.5 引力聚行 + 质量抗聚
        {
            var sim = new Simulation(13u, ProtocolMode.Observer);
            sim.Energy = 500;
            sim.Apply(Command.Deploy(0, CardId.SpaceObserver, 2, 2));
            var light = new Enemy { Kind = EnemyKind.Prion, X = 4.5, Row = 0, Hp = 10000, MaxHp = 10000, Speed = 0, Dmg = 1, Interval = 1, Mass = 1 };
            var heavy = new Enemy { Kind = EnemyKind.GearHost, X = 4.5, Row = 4, Hp = 10000, MaxHp = 10000, Speed = 0, Dmg = 1, Interval = 1, Mass = 3 };
            sim.Enemies.Add(light); sim.Enemies.Add(heavy);
            for (int i = 0; i < 15; i++) sim.Step();
            if (!(light.Row == 1 && heavy.Row == 4)) { Console.WriteLine("FAIL gravity light=" + light.Row + " heavy=" + heavy.Row); return 1; }
            for (int i = 0; i < 40; i++) sim.Step();
            if (!(heavy.Row < 4)) { Console.WriteLine("FAIL gravity heavy eventually"); return 1; }
            Console.WriteLine("PASS gravity gathers light, mass-3 resists then yields");
        }
        // 无尽扩张表
        {
            int r, c;
            Simulation.EndlessMapSize(1, out r, out c); if (r != 5 || c != 7) { Console.WriteLine("FAIL endless 5x7"); return 1; }
            Simulation.EndlessMapSize(7, out r, out c); if (r != 7 || c != 7) { Console.WriteLine("FAIL endless 7x7"); return 1; }
            Simulation.EndlessMapSize(87, out r, out c); if (r != 15 || c != 15) { Console.WriteLine("FAIL endless 15x15"); return 1; }
            Simulation.EndlessMapSize(200, out r, out c); if (r != 15 || c != 15) { Console.WriteLine("FAIL endless locked"); return 1; }
            if (Simulation.WaveEnemyCount(10) != 190 || Simulation.WaveEnemyCount(11) <= 190)
            { Console.WriteLine("FAIL endless wave count"); return 1; }
            Console.WriteLine("PASS endless expansion table 5x7->15x15 locked");
        }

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
        // 机器人批量平衡：四模式各 10 种子
        Console.WriteLine("== robot batch: 10 seeds/mode ==");
        foreach (ProtocolMode mode in Enum.GetValues(typeof(ProtocolMode)))
        {
            int wins = 0; double waveSum = 0, coreSum = 0, energySum = 0;
            var waveEnergy = new double[11]; var waveCore = new double[11];
            var waveKills = new double[11]; var waveLeaks = new double[11]; var waveN = new int[11];
            for (int seed = 1; seed <= 10; seed++)
            {
                var sim = new Simulation((uint)(seed * 7919), mode);
                int guard = 0;
                while (sim.Phase == Phase.Playing && guard++ < 400000) { Policy(sim); sim.Step(); }
                if (sim.Phase == Phase.Won) wins++;
                waveSum += sim.Wave; coreSum += Math.Max(0, sim.Core); energySum += sim.Energy;
                foreach (var wr in sim.Records)
                {
                    waveEnergy[wr.Wave] += wr.EnergyEnd; waveCore[wr.Wave] += Math.Max(0, wr.CoreEnd);
                    waveKills[wr.Wave] += wr.Kills; waveN[wr.Wave]++;
                    foreach (var l in wr.LeaksByRow) waveLeaks[wr.Wave] += l;
                }
            }
            Console.WriteLine(mode + " wins=" + wins + "/10 avgWave=" + (waveSum/10).ToString("0.0")
                + " avgCore=" + (coreSum/10).ToString("0") + " avgEnergyEnd=" + (energySum/10).ToString("0"));
            for (int w = 1; w <= 10; w++) if (waveN[w] > 0)
                Console.WriteLine("  W" + w + " n=" + waveN[w] + " avgEnergy=" + (waveEnergy[w]/waveN[w]).ToString("0")
                    + " avgCore=" + (waveCore[w]/waveN[w]).ToString("0")
                    + " avgKills=" + (waveKills[w]/waveN[w]).ToString("0.0")
                    + " avgLeaks=" + (waveLeaks[w]/waveN[w]).ToString("0.0"));
        }
        Console.WriteLine("PASS all modes finished");
        return 0;
    }
}
