using System.Collections.Generic;
using NUnit.Framework;
using GeneGearSim;

public sealed class GameDataTests
{
    [Test]
    public void GeneratedTablesMirrorTheWebData()
    {
        Assert.AreEqual(40, GameData.Cards.Count);
        Assert.AreEqual(8, GameData.Enemies.Count);
        Assert.AreEqual(6, GameData.Mods.Count);
        Assert.AreEqual(10, GameData.Waves.Length);
        Assert.AreEqual(4, GameData.Factions.Count);
        Assert.AreEqual(3, GameData.Mods.CountBySlot("G"));
        Assert.AreEqual(3, GameData.Mods.CountBySlot("M"));
    }

    [Test]
    public void FactionsContainEveryBaseCard()
    {
        Assert.AreEqual(12, GameData.Factions["plant"].Cards.Length);
        Assert.AreEqual(12, GameData.Factions["human"].Cards.Length);
        Assert.AreEqual(11, GameData.Factions["third"].Cards.Length);
        Assert.AreEqual(40, GameData.Factions["chaos"].Cards.Length);
        foreach (var pair in GameData.Cards)
        {
            Assert.IsTrue(GameData.Factions.ContainsKey(pair.Value.Faction), pair.Key);
            Assert.IsNotEmpty(pair.Value.Name, pair.Key);
            Assert.IsNotEmpty(pair.Value.Desc, pair.Key);
            Assert.IsNotEmpty(pair.Value.Detail, pair.Key);
            Assert.IsNotEmpty(pair.Value.Ability, pair.Key);
            foreach (var requirement in pair.Value.Requires)
                Assert.IsTrue(GameData.Cards.ContainsKey(requirement), pair.Key + " requires " + requirement);
        }
    }

    [Test]
    public void WaveAndEnemyConstantsMatchReference()
    {
        Assert.AreEqual(2, GameData.Waves[0].Entries.Length);
        Assert.AreEqual(4, GameData.Waves[1].Entries.Length);
        Assert.AreEqual(126, GameData.Waves[9].Entries.Length);
        Assert.AreEqual(1, GameData.EliteSchedule[3]);
        Assert.AreEqual(64, GameData.EliteSchedule[10]);
        Assert.AreEqual("blightlord", GameData.FactionElites["plant"]);
        Assert.AreEqual("wallbreaker", GameData.FactionElites["human"]);
        Assert.AreEqual("silencer", GameData.FactionElites["third"]);
        Assert.AreEqual(1000, GameData.Endless.MaxEnemies);
        Assert.AreEqual(15, GameData.Endless.MaxRows);
        Assert.IsTrue(GameData.Enemy("blightlord").Elite);
        Assert.AreEqual("plant", GameData.Enemy("blightlord").EliteFaction);
        Assert.IsTrue(GameData.Enemy("mod_forger").Elite);
        Assert.IsFalse(GameData.Enemy("crawler").Elite);
        Assert.AreEqual(0.1, GameData.OverloadHpRatio, 1e-12);
        Assert.AreEqual(30, GameData.WarehouseCapacity);
    }

    [Test]
    public void CardNumbersComeFromWebDefinitions()
    {
        var sprout = GameData.Card("sprout");
        Assert.AreEqual(20, sprout.Cost);
        Assert.AreEqual(6, sprout.Cooldown);
        Assert.AreEqual(100, sprout.Hp);
        Assert.AreEqual(30, sprout.Dmg, 1e-9);
        Assert.AreEqual(3.0303030303030303, sprout.Interval, 1e-9);
        var multi = GameData.Card("multi_shooter");
        Assert.AreEqual(150, multi.Cost);
        Assert.AreEqual("sym_multi", multi.Ability);
        var gun = GameData.Card("chaos_singularity_device");
        Assert.IsTrue(gun.FixedCost);
        Assert.IsTrue(gun.FixedCooldown);
        Assert.AreEqual(10000, gun.Cost);
        Assert.AreEqual(300, gun.Cooldown);
    }
}

internal static class GameDataTestExtensions
{
    // Kept in the test assembly so the generated GameData stays data-only.
    public static int CountBySlot(this Dictionary<string, ModDef> mods, string slot)
    {
        int n = 0;
        foreach (var mod in mods.Values) if (mod.Slot == slot) n++;
        return n;
    }
}
