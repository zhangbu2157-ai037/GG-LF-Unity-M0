using System.Reflection;
using NUnit.Framework;
using GeneGearSim;

public sealed class SimulationTests
{
    // The real game spawns waves through a private timer. Rules tests use a
    // quiet board (no pending spawns plus one harmless sentinel enemy) so they
    // can inspect one mechanic without random spawns interfering.
    private static void StopSpawning(Simulation s)
    {
        var field = typeof(Simulation).GetField("spawnLeft", BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.IsNotNull(field);
        field.SetValue(s, 0);
        s.Enemies.Clear();
    }

    private static Enemy AddEnemy(Simulation s, EnemyKind kind, double x, int row, double hp, double speed, double dmg)
    {
        var e = new Enemy
        {
            Kind = kind, X = x, Row = row, Hp = hp, MaxHp = hp, Speed = speed, Dmg = dmg,
            Interval = 1.0, AttackLeft = 1.0, Mass = 1, CoreDmg = 10
        };
        s.Enemies.Add(e);
        return e;
    }

    private static Enemy AddSentinel(Simulation s)
    {
        return AddEnemy(s, EnemyKind.Prion, Simulation.Cols + .5, Simulation.Rows - 1, 1e12, 0, 0);
    }

    [Test]
    public void DeterministicReplay()
    {
        var a = new Simulation(42u);
        var b = new Simulation(42u);
        a.Apply(Command.Deploy(0, CardId.SymAmp, 0, 3));
        b.Apply(Command.Deploy(0, CardId.SymAmp, 0, 3));
        for (int i = 0; i < 600; i++)
        {
            if (i == 60)
            {
                Assert.IsTrue(a.Apply(Command.Deploy(60, CardId.Sprout, 2, 3)));
                Assert.IsTrue(b.Apply(Command.Deploy(60, CardId.Sprout, 2, 3)));
            }
            a.Step();
            b.Step();
        }
        Assert.AreEqual(a.StateHash(), b.StateHash());
        Assert.AreEqual(a.Tick, b.Tick);
        Assert.AreEqual(a.Phase, b.Phase);

        var replay = Simulation.Replay(42u, a.CommandLog, 600);
        Assert.AreEqual(a.Tick, replay.Tick);
        Assert.AreEqual(a.Phase, replay.Phase);
        Assert.AreEqual(a.StateHash(), replay.StateHash());
        Assert.AreEqual(a.CommandLog.Count, replay.CommandLog.Count);
    }

    [Test]
    public void CommandsMustTargetCurrentTick()
    {
        var s = new Simulation(1u);
        Assert.IsFalse(s.Apply(Command.Deploy(5, CardId.Sprout, 1, 1)));
        Assert.AreEqual(150.0, s.Energy, 1e-9);
        Assert.AreEqual(0, s.CommandLog.Count);

        s.Step();
        Assert.IsTrue(s.Apply(Command.Deploy(1, CardId.Sprout, 1, 1)));
        Assert.IsFalse(s.Apply(Command.Deploy(0, CardId.Sprout, 2, 1)));
        Assert.AreEqual(1, s.CommandLog.Count);
    }

    [Test]
    public void DeployCostsEnergy()
    {
        var s = new Simulation(1u);
        double before = s.Energy;
        Assert.IsTrue(s.Apply(Command.Deploy(0, CardId.Sprout, 1, 1)));
        Assert.AreEqual(before - 20, s.Energy);
        Assert.IsNotNull(s.UnitAt(1, 1));
        Assert.Greater(s.CardCooldown[CardId.Sprout], 0);
    }

    [Test]
    public void DeployRejectsCooldownAndOccupiedCell()
    {
        var s = new Simulation(1u);
        Assert.IsTrue(s.Apply(Command.Deploy(0, CardId.Sprout, 1, 1)));
        Assert.IsFalse(s.Apply(Command.Deploy(0, CardId.Sprout, 1, 2)));
        Assert.IsFalse(s.Apply(Command.Deploy(0, CardId.SymAmp, 1, 1)));
        Assert.IsFalse(s.Apply(Command.Deploy(0, CardId.Sprout, -1, 0)));
        Assert.AreEqual(130.0, s.Energy, 1e-9);
        Assert.AreEqual(100.0, s.UnitAt(1, 1).Hp, 1e-9);
        Assert.AreEqual(1, s.CommandLog.Count);
    }

    [Test]
    public void SymAmpIncreasesEnergyIncome()
    {
        var s = new Simulation(1u);
        Assert.IsTrue(s.Apply(Command.Deploy(0, CardId.SymAmp, 0, 3)));
        double afterDeploy = s.Energy;
        s.Step();
        Assert.AreEqual(afterDeploy + .1 * 3.0, s.Energy, 1e-9);
    }

    [Test]
    public void PurgeClearsGreyAndHealsNeighbours()
    {
        var s = new Simulation(1u);
        StopSpawning(s);
        AddSentinel(s);
        Assert.IsTrue(s.Apply(Command.Deploy(0, CardId.Sprout, 1, 1)));
        var unit = s.UnitAt(1, 1);
        unit.Hp = 10;
        s.Grey[0, 0] = s.Grey[1, 1] = s.Grey[2, 2] = s.Grey[3, 3] = true;

        Assert.IsTrue(s.Apply(Command.Deploy(0, CardId.PurgeSpore, 1, 1)));
        Assert.IsFalse(s.Grey[0, 0]);
        Assert.IsFalse(s.Grey[1, 1]);
        Assert.IsFalse(s.Grey[2, 2]);
        Assert.IsTrue(s.Grey[3, 3]);
        Assert.AreEqual(60.0, unit.Hp, 1e-9);
        Assert.AreEqual(80.0, s.Energy, 1e-9);
        Assert.AreEqual(1, s.Units.Count);
    }

    [Test]
    public void SproutDamageScalesWithSymbiosis()
    {
        var s = new Simulation(1u);
        StopSpawning(s);
        AddSentinel(s);
        var target = AddEnemy(s, EnemyKind.Prion, 2.0, 0, 1000, 0, 0);
        Assert.IsTrue(s.Apply(Command.Deploy(0, CardId.Sprout, 1, 0)));
        s.Step();
        Assert.AreEqual(970.0, target.Hp, 1e-9);
        Assert.AreEqual(3.0, s.UnitAt(1, 0).CooldownLeft, 1e-9);

        s.Step();
        Assert.AreEqual(970.0, target.Hp, 1e-9);

        var t = new Simulation(1u);
        StopSpawning(t);
        AddSentinel(t);
        var target2 = AddEnemy(t, EnemyKind.Prion, 2.0, 0, 1000, 0, 0);
        Assert.IsTrue(t.Apply(Command.Deploy(0, CardId.Sprout, 1, 0)));
        Assert.IsTrue(t.Apply(Command.Deploy(0, CardId.SymAmp, 0, 0)));
        t.Step();
        Assert.AreEqual(965.0, target2.Hp, 1e-9);
        Assert.AreEqual(3.0 / 1.1, t.UnitAt(1, 0).CooldownLeft, 1e-9);
    }

    [Test]
    public void PrionDeathLeavesGrey()
    {
        var s = new Simulation(1u);
        StopSpawning(s);
        AddSentinel(s);
        var prion = AddEnemy(s, EnemyKind.Prion, 2.5, 3, 0, 0, 0);
        s.Step();
        Assert.IsTrue(s.Grey[2, 3]);
        Assert.IsFalse(s.Enemies.Contains(prion));
    }

    [Test]
    public void LeakingEnemyDamagesCore()
    {
        var s = new Simulation(1u);
        StopSpawning(s);
        AddSentinel(s);
        var leak = AddEnemy(s, EnemyKind.Prion, .01, 0, 100, 1, 0);
        s.Step();
        Assert.AreEqual(90, s.Core);
        Assert.IsFalse(s.Enemies.Contains(leak));
        Assert.IsFalse(s.Grey[0, 0]);
    }

    private static Simulation Meal(EnemyKind kind, string modG, string modM, out Unit victim, out Enemy eater)
    {
        var s = new Simulation(1u);
        StopSpawning(s);
        s.Units.Clear();
        victim = new Unit { Card = CardId.SymAmp, Col = 0, Row = 0, Hp = 10, MaxHp = 100, ModG = modG, ModM = modM };
        s.Units.Add(victim);
        eater = AddEnemy(s, kind, .5, 0, 100, .2, 10);
        return s;
    }

    private static void Eat(Simulation s, Unit victim)
    {
        for (int i = 0; i < 40 && victim.Alive; i++) s.Step();
        Assert.IsFalse(victim.Alive, "the modified low-HP unit should have been eaten");
    }

    [Test]
    public void VirusInheritsOnlyGeneAndNerveEffect()
    {
        Unit victim; Enemy eater;
        var s = Meal(EnemyKind.Virus, "神经加速", "隔离装甲", out victim, out eater);
        Eat(s, victim);
        Assert.AreEqual(1, eater.Inherited.Count);
        Assert.AreEqual("神经加速", eater.Inherited[0]);
        Assert.AreEqual(118.0, eater.MaxHp, 1e-9);
        Assert.AreEqual(118.0, eater.Hp, 1e-9);
        Assert.AreEqual(11.2, eater.Dmg, 1e-9);
        Assert.AreEqual(.209, eater.Speed, 1e-9);
        Assert.AreEqual(.65, eater.Interval, 1e-9);
    }

    [Test]
    public void GearHostInheritsBothModsAndArmourEffect()
    {
        Unit victim; Enemy eater;
        var s = Meal(EnemyKind.GearHost, "神经加速", "隔离装甲", out victim, out eater);
        Eat(s, victim);
        Assert.AreEqual(2, eater.Inherited.Count);
        Assert.AreEqual("神经加速", eater.Inherited[0]);
        Assert.AreEqual("隔离装甲", eater.Inherited[1]);
        Assert.AreEqual(100 * 1.18 * 1.18 * 1.4, eater.MaxHp, 1e-9);
        Assert.AreEqual(eater.MaxHp, eater.Hp, 1e-9);
        Assert.AreEqual(10 * 1.12 * 1.12, eater.Dmg, 1e-9);
        Assert.AreEqual(.2 * 1.045 * 1.045, eater.Speed, 1e-9);
        Assert.AreEqual(.65, eater.Interval, 1e-9);
    }

    [Test]
    public void InheritedPhotoskinRegenerates()
    {
        Unit victim; Enemy eater;
        var s = Meal(EnemyKind.Virus, "光合皮肤", null, out victim, out eater);
        Eat(s, victim);
        Assert.AreEqual(3.0, eater.Regen, 1e-9);
        eater.Hp = 50;
        s.Step();
        Assert.AreEqual(50.3, eater.Hp, 1e-9);
    }

    [Test]
    public void InheritedSelfGearSpreadsGreyOnDeath()
    {
        Unit victim; Enemy eater;
        var s = Meal(EnemyKind.GearHost, "神经加速", "自复制齿轮", out victim, out eater);
        Eat(s, victim);
        Assert.IsTrue(eater.Inherited.Contains("自复制齿轮"));
        eater.Hp = 0;
        s.Step();
        int grey = 0;
        for (int c = 0; c < Simulation.Cols; c++)
            for (int r = 0; r < Simulation.Rows; r++)
                if (s.Grey[c, r]) grey++;
        Assert.AreEqual(3, grey);
        Assert.IsTrue(s.Grey[0, 0]);
    }

    private static Simulation RunAutoPlay(uint seed)
    {
        var sim = new Simulation(seed);
        int guard = 0;
        while (sim.Phase == Phase.Playing && guard++ < 200000)
        {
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

    [Test]
    public void AutoPlayFinishesCampaignAndReplaysToSameHash()
    {
        var sim = RunAutoPlay(12345u);
        Assert.AreEqual(Phase.Won, sim.Phase);
        Assert.AreEqual(Simulation.TotalWaves, sim.Wave);
        Assert.Greater(sim.Core, 0);
        Assert.Greater(sim.Tick, 0);

        var replay = Simulation.Replay(12345u, sim.CommandLog, sim.Tick + 1);
        Assert.AreEqual(Phase.Won, replay.Phase);
        Assert.AreEqual(sim.Tick, replay.Tick);
        Assert.AreEqual(sim.CommandLog.Count, replay.CommandLog.Count);
        Assert.AreEqual(sim.StateHash(), replay.StateHash());
    }
}
