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
    [Test] public void DeployCostsEnergy()
    {
        var s = new Simulation(1u); double before = s.Energy;
        Assert.IsTrue(s.Apply(Command.Deploy(0, CardId.Sprout, 1, 1)));
        Assert.AreEqual(before - 20, s.Energy);
    }
}
