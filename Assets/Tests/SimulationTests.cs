using NUnit.Framework;
using GeneGearSim;

public sealed class SimulationTests
{
    [Test] public void DeterministicReplay()
    {
        var a = new Simulation(42u); var b = new Simulation(42u);
        a.Apply(Command.Deploy(0, CardId.SymAmp, 0, 3));
        b.Apply(Command.Deploy(0, CardId.SymAmp, 0, 3));
        for (int i = 0; i < 600; i++) { a.Step(); b.Step(); }
        Assert.AreEqual(a.StateHash(), b.StateHash());
    }
    [Test] public void ArkModeRejectsSymbiosisCard()
    {
        var s = new Simulation(1u, ProtocolMode.Ark);
        Assert.IsFalse(s.Apply(Command.Deploy(0, CardId.Sprout, 1, 1)));
        Assert.IsTrue(s.Apply(Command.Deploy(0, CardId.Infantry, 1, 1)));
        Assert.AreEqual(6, s.TotalWaves);
        Assert.AreEqual(10, new Simulation(1u, ProtocolMode.Mixed).TotalWaves);
    }
    [Test] public void PortalReroutesAndSafeCloses()
    {
        var s = new Simulation(11u, ProtocolMode.Observer); s.Energy = 500;
        Assert.IsTrue(s.Apply(Command.DeployGate(0, 5, 0, 1)));
        Assert.IsTrue(s.Apply(Command.DeployGate(0, 1, 4, 1)));
        var e = new Enemy { Kind = EnemyKind.Prion, X = 5.4, Row = 0, Hp = 10000, MaxHp = 10000, Speed = 0.1, Dmg = 1, Interval = 1, Mass = 1 };
        s.Enemies.Add(e); s.Step();
        Assert.AreEqual(4, e.Row);
        s.Energy = 0.01;
        for (int i = 0; i < 30; i++) s.Step();
        Assert.IsFalse(s.UnitAt(5, 0).GateOpen);
    }
    [Test] public void MirrorProjectionDamagesBody()
    {
        var s = new Simulation(12u, ProtocolMode.Observer); s.Energy = 500;
        s.Apply(Command.Deploy(0, CardId.PhaseAnchor, 2, 2));
        var e = new Enemy { Kind = EnemyKind.Prion, X = 4.5, Row = 2, Hp = 1000, MaxHp = 1000, Speed = 0, Dmg = 1, Interval = 1, Mass = 1 };
        s.Enemies.Add(e);
        for (int i = 0; i < 15; i++) s.Step();
        Assert.LessOrEqual(e.Hp, 970);
    }
    [Test] public void GravityGathersLightHeavyResists()
    {
        var s = new Simulation(13u, ProtocolMode.Observer); s.Energy = 500;
        s.Apply(Command.Deploy(0, CardId.SpaceObserver, 2, 2));
        var light = new Enemy { Kind = EnemyKind.Prion, X = 4.5, Row = 0, Hp = 10000, MaxHp = 10000, Speed = 0, Dmg = 1, Interval = 1, Mass = 1 };
        var heavy = new Enemy { Kind = EnemyKind.GearHost, X = 4.5, Row = 4, Hp = 10000, MaxHp = 10000, Speed = 0, Dmg = 1, Interval = 1, Mass = 3 };
        s.Enemies.Add(light); s.Enemies.Add(heavy);
        for (int i = 0; i < 15; i++) s.Step();
        Assert.AreEqual(1, light.Row); Assert.AreEqual(4, heavy.Row);
    }
    [Test] public void EndlessExpansionTable()
    {
        int r, c;
        Simulation.EndlessMapSize(1, out r, out c); Assert.AreEqual(5, r); Assert.AreEqual(7, c);
        Simulation.EndlessMapSize(87, out r, out c); Assert.AreEqual(15, r); Assert.AreEqual(15, c);
        Simulation.EndlessMapSize(200, out r, out c); Assert.AreEqual(15, r);
        Assert.Greater(Simulation.WaveEnemyCount(11), Simulation.WaveEnemyCount(10));
    }
    [Test] public void DeployCostsEnergy()
    {
        var s = new Simulation(1u); double before = s.Energy;
        Assert.IsTrue(s.Apply(Command.Deploy(0, CardId.Sprout, 1, 1)));
        Assert.AreEqual(before - 20, s.Energy);
    }
}
