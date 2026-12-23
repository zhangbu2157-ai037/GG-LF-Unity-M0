using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using GeneGearSim;
using GeneGearSim.Canonical;

public sealed class CanonicalSimulationTests
{
    [Test]
    public void PlantStartMatchesWebRulesShell()
    {
        var s = new CanonicalSimulation("plant", 42u);
        Assert.AreEqual(300.0, s.Energy, 1e-9);
        Assert.AreEqual(220.0, s.Core, 1e-9);
        Assert.AreEqual(220.0, s.CoreMax, 1e-9);
        Assert.AreEqual(7, s.Rows);
        Assert.AreEqual(7, s.Cols);
        Assert.AreEqual(SimPhase.Prep, s.Phase);
        Assert.AreEqual(22.0, s.PrepRemaining, 1e-9);
        Assert.AreEqual(0, s.Warehouse.Count);
        Assert.AreEqual(30, s.WarehouseCap);
        Assert.AreEqual(12, s.Cards.Count);
        Assert.AreEqual(WebTerrain.Root, s.Cells[0, 0].Terrain);
        Assert.AreEqual(WebTerrain.Root, s.Cells[4, 1].Terrain);
        Assert.AreEqual(WebTerrain.Undefined, s.Cells[2, 2].Terrain);
        Assert.AreEqual(0.1, s.EnergyPerSecond(), 1e-9);
    }

    [Test]
    public void RootGrowthAndPlantPlacementLegality()
    {
        var s = new CanonicalSimulation("plant", 42u);
        Assert.IsTrue(s.TryDeploy("sym_amp", 2, 1));
        Assert.AreEqual(250.0, s.Energy, 1e-9);
        Assert.AreEqual(WebTerrain.Root, s.Cells[2, 2].Terrain);
        Assert.AreEqual(WebTerrain.Root, s.Cells[2, 3].Terrain);
        double before = s.Energy;
        var bad = s.CanPlay("sprout", 2, 4);
        Assert.IsFalse(bad.Ok);
        Assert.IsTrue(bad.Reason.Contains("根系"));
        Assert.IsFalse(s.TryDeploy("sprout", 2, 4));
        Assert.AreEqual(before, s.Energy, 1e-9);
    }

    [Test]
    public void AmplifierEnergyFormulaAndConverterDiscounts()
    {
        var s = new CanonicalSimulation("plant", 1u);
        s.Energy = 1000;
        Assert.IsTrue(s.TryDeploy("sym_amp", 2, 1));
        Assert.AreEqual(2.31, s.EnergyPerSecond(), 1e-9);
        s.Slot("sym_amp").Cooldown = 0;
        Assert.IsTrue(s.TryDeploy("sym_amp", 4, 1));
        Assert.AreEqual(4.961, s.EnergyPerSecond(), 1e-9);
        Assert.IsTrue(s.TryDeploy("sym_converter", 0, 1));
        Assert.AreEqual(18.0, s.EffectiveCost(GameData.Card("sprout")), 1e-9);
        Assert.AreEqual(5.4, s.EffectiveCooldown(GameData.Card("sprout")), 1e-9);
        Assert.AreEqual(25.0, s.EffectiveCost(GameData.Card("sym_converter")), 1e-9);
        s.Slot("sym_converter").Cooldown = 0;
        Assert.IsTrue(s.TryDeploy("sym_converter", 4, 0));
        Assert.AreEqual(16.0, s.EffectiveCost(GameData.Card("sprout")), 1e-9);
        Assert.AreEqual(4.86, s.EffectiveCooldown(GameData.Card("sprout")), 1e-9);
        Assert.AreEqual(3.0, s.EffectiveCooldown(GameData.Card("solar_strike")), 1e-9);
        s.Slot("sym_converter").Cooldown = 0;
        Assert.IsTrue(s.TryDeploy("sym_converter", 0, 0));
        Assert.AreEqual(1.331, s.EnergyPerSecond(), 1e-9);

        // One amp and three converters: (0.1 + 2 - 3) * 0.9^1 = -0.81/s.
        var n = new CanonicalSimulation("plant", 1u);
        n.Energy = 1000;
        Assert.IsTrue(n.TryDeploy("sym_amp", 2, 1));
        int[] nr = { 0, 4, 0 };
        int[] nc = { 1, 1, 0 };
        for (int i = 0; i < 3; i++)
        {
            n.Slot("sym_converter").Cooldown = 0;
            Assert.IsTrue(n.TryDeploy("sym_converter", nr[i], nc[i]));
        }
        Assert.AreEqual(-0.81, n.EnergyPerSecond(), 1e-9);
    }

    [Test]
    public void BrownoutTurnsAllConsumersOffAndRestores()
    {
        var s = new CanonicalSimulation("plant", 1u);
        s.Energy = 1000;
        Assert.IsTrue(s.TryDeploy("sym_amp", 2, 1));
        int[] rows = { 0, 4, 0 };
        int[] cols = { 1, 1, 0 };
        for (int i = 0; i < 3; i++)
        {
            s.Slot("sym_converter").Cooldown = 0;
            Assert.IsTrue(s.TryDeploy("sym_converter", rows[i], cols[i]));
        }
        s.Energy = 0.01;
        s.Update(0.05);
        Assert.IsTrue(s.EnergyBrownout);
        Assert.AreEqual(0, s.ActiveUnitCountWith("sym_converter"));
        Assert.AreEqual(20.0, s.EffectiveCost(GameData.Card("sprout")), 1e-9);
        Assert.AreEqual(2.31, s.EnergyPerSecond(), 1e-9);
    }

    private static CanonicalSimulation SolarSetup(out CanonicalEnemy target)
    {
        var s = new CanonicalSimulation("plant", 7u);
        s.Energy = 100000;
        s.GrowRoots(3, 3, 20);
        Assert.IsTrue(s.TryDeploy("sym_amp", 2, 1));
        s.Slot("sym_amp").Cooldown = 0;
        Assert.IsTrue(s.TryDeploy("sym_converter", 0, 1));
        Assert.IsTrue(s.TryDeploy("sym_core", 3, 1));
        target = s.SpawnEnemyAt("crawler", 3, 3, 10000);
        return s;
    }

    [Test]
    public void SolarStrikeChainCostAndDamage()
    {
        CanonicalEnemy target;
        var s = SolarSetup(out target);
        var def = GameData.Card("solar_strike");
        // Converter discount applies on top of the 10 * 2^N combo price.
        Assert.AreEqual(9.0, s.EffectiveCost(def), 1e-9);
        double before = s.Energy;
        Assert.IsTrue(s.TryDeploy("solar_strike", 3, 3));
        Assert.AreEqual(before - 9.0, s.Energy, 1e-9);
        Assert.AreEqual(9900.0, target.Hp, 1e-9);
        Assert.AreEqual(1, s.SolarChain);

        s.Slot("solar_strike").Cooldown = 0;
        Assert.AreEqual(18.0, s.EffectiveCost(def), 1e-9);
        Assert.IsTrue(s.TryDeploy("solar_strike", 3, 3));
        Assert.AreEqual(9700.0, target.Hp, 1e-9);

        s.Slot("solar_strike").Cooldown = 0;
        Assert.AreEqual(36.0, s.EffectiveCost(def), 1e-9);
        Assert.IsTrue(s.TryDeploy("solar_strike", 3, 3));
        Assert.AreEqual(9400.0, target.Hp, 1e-9);

        s.Slot("solar_strike").Cooldown = 0;
        for (int i = 0; i < 311; i++) s.Update(0.05);
        Assert.AreEqual(0, s.SolarChain);
        Assert.AreEqual(9.0, s.EffectiveCost(def), 1e-9);
    }

    [Test]
    public void CoreIsUniqueAndRequiresCompleteTwoByTwoFootprint()
    {
        var s = new CanonicalSimulation("plant", 2u);
        s.Energy = 100000;
        s.GrowRoots(3, 3, 20);
        Assert.IsTrue(s.TryDeploy("sym_amp", 2, 1));
        Assert.IsTrue(s.TryDeploy("sym_converter", 0, 1));
        // A complete 2x2 footprint is required: one unrooted cell rejects it.
        s.Cells[3, 2].Terrain = WebTerrain.Undefined;
        var partial = s.CanPlay("sym_core", 3, 1);
        Assert.IsFalse(partial.Ok);
        Assert.IsTrue(partial.Reason.Contains("根系"));
        s.Cells[3, 2].Terrain = WebTerrain.Root;
        Assert.IsTrue(s.TryDeploy("sym_core", 3, 1));
        s.Slot("sym_core").Cooldown = 0;
        var second = s.CanPlay("sym_core", 5, 1);
        Assert.IsFalse(second.Ok);
        Assert.IsTrue(second.Reason.Contains("只能存在"));
        Assert.IsFalse(s.TryDeploy("sprout", 3, 2)); // inside the 2x2 core footprint
    }

    [Test]
    public void WaveOneAndTwoGoldenQueueAndPulses()
    {
        var s = new CanonicalSimulation("plant", 123u);
        int bonus = s.EarlyStartWave();
        Assert.AreEqual(36, bonus);
        Assert.AreEqual(SimPhase.Wave, s.Phase);
        Assert.AreEqual(2, s.SpawnQueue.Count);
        Assert.AreEqual("crawler", s.SpawnQueue[0].Type);
        Assert.AreEqual(3, s.SpawnQueue[0].Row);
        Assert.AreEqual("biter", s.SpawnQueue[1].Type);
        Assert.AreEqual(5, s.SpawnQueue[1].Row);
        CollectionAssert.AreEqual(new[] { 1, 1, 0, 0, 0, 0, 0 }, s.SpawnBatches);

        while (s.Enemies.Count == 0 && s.Time < 3) s.Update(0.05);
        Assert.AreEqual(1, s.Enemies.Count);
        Assert.AreEqual("crawler", s.Enemies[0].TypeId);
        Assert.AreEqual(3, s.Enemies[0].Row);
        Assert.AreEqual(152.0, s.Enemies[0].MaxHp, 1e-9);

        s.Enemies[0].Hp = 0;
        s.Update(0.05);
        Assert.AreEqual(1, s.Enemies.Count);
        Assert.AreEqual("biter", s.Enemies[0].TypeId);
        Assert.AreEqual(5, s.Enemies[0].Row);
        Assert.AreEqual(320.0, s.Enemies[0].MaxHp, 1e-9);

        s.Enemies[0].Hp = 0;
        s.Update(0.05);
        Assert.AreEqual(SimPhase.Prep, s.Phase);
        Assert.AreEqual(1, s.WaveIndex);
        Assert.AreEqual(1, s.ClearedWave);
        Assert.AreEqual(13.0, s.PrepRemaining, 1e-9);
        Assert.AreEqual(3, s.Warehouse.Count);
        int genes = 0, machines = 0;
        foreach (var id in s.Warehouse)
        {
            if (GameData.Mod(id).Slot == "G") genes++;
            if (GameData.Mod(id).Slot == "M") machines++;
        }
        Assert.GreaterOrEqual(genes, 1);
        Assert.GreaterOrEqual(machines, 1);

        s.EarlyStartWave();
        Assert.AreEqual(4, s.SpawnQueue.Count);
        Assert.AreEqual("crawler", s.SpawnQueue[0].Type);
        Assert.AreEqual(6, s.SpawnQueue[0].Row);
        Assert.AreEqual("biter", s.SpawnQueue[1].Type);
        Assert.AreEqual(1, s.SpawnQueue[1].Row);
        Assert.AreEqual("crawler", s.SpawnQueue[2].Type);
        Assert.AreEqual(3, s.SpawnQueue[2].Row);
        Assert.AreEqual("biter", s.SpawnQueue[3].Type);
        Assert.AreEqual(5, s.SpawnQueue[3].Row);
        CollectionAssert.AreEqual(new[] { 1, 1, 1, 1, 0, 0, 0 }, s.SpawnBatches);
        while (s.Enemies.Count == 0 && s.Time < 5) s.Update(0.05);
        Assert.AreEqual(158.0, s.Enemies[0].MaxHp, 1e-9);
    }

    [Test]
    public void BoardGrowsAfterClearingWaveThreeAndSix()
    {
        var s = new CanonicalSimulation("plant", 9u);
        s.Energy = 1000;
        s.GrowRoots(3, 3, 20);
        Assert.IsTrue(s.TryDeploy("sym_amp", 2, 1));
        var u = s.UnitAtCell(2, 1);

        s.WaveIndex = 2;
        s.ClearedWave = 2;
        s.Phase = SimPhase.Wave;
        s.Update(0.05);
        Assert.AreEqual(9, s.Rows);
        Assert.AreEqual(3, u.Row);
        Assert.AreEqual(2, u.Col);
        Assert.AreEqual(3, s.WaveIndex);

        s.Phase = SimPhase.Wave;
        s.WaveIndex = 5;
        s.ClearedWave = 5;
        s.Update(0.05);
        Assert.AreEqual(11, s.Rows);
        Assert.AreEqual(4, u.Row);
        Assert.AreEqual(3, u.Col);
        Assert.AreEqual(SimPhase.Prep, s.Phase);
    }

    private static CanonicalSimulation RootedPlantBoard()
    {
        var s = new CanonicalSimulation("plant", 17u);
        s.Energy = 100000;
        s.GrowRoots(3, 3, 20);
        return s;
    }

    [Test]
    public void MultiShooterFiresAVolleyAtOneEnemy()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 2, 1));
        Assert.IsTrue(s.TryDeploy("sym_converter", 0, 1));
        Assert.IsTrue(s.TryDeploy("sym_core", 3, 1));
        Assert.IsTrue(s.TryDeploy("multi_shooter", 3, 4));
        var u = s.UnitAtCell(3, 4);
        Assert.AreEqual(0, u.SynergyLevel);
        Assert.AreEqual(30.0, u.Damage, 1e-9);
        var target = s.SpawnEnemyAt("crawler", 3, 5.5, 1000);
        target.Speed = 0;
        for (int i = 0; i < 20; i++) s.Update(0.05);
        // Two heads at N=0; clean-root plant damage is x1.2 => 2 * 36.
        Assert.AreEqual(928.0, target.Hp, 1e-9);
    }

    [Test]
    public void ReclaimerCleansUpToTwoRotCellsEveryFourSeconds()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 2, 1));
        Assert.IsTrue(s.TryDeploy("sym_converter", 0, 1));
        Assert.IsTrue(s.TryDeploy("spore_reclaimer", 3, 3));
        int[] rs = { 3, 2, 4 };
        int[] cs = { 4, 3, 2 };
        for (int i = 0; i < 3; i++)
        {
            s.Cells[rs[i], cs[i]].Prion = true;
            s.PrionTotal++;
        }
        for (int i = 0; i < 81; i++) s.Update(0.05);
        Assert.AreEqual(1, s.PrionTotal);
    }

    [Test]
    public void LatentDevourerSwallowsItsCellAndDoesNotBlock()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 2, 1));
        Assert.IsTrue(s.TryDeploy("sym_converter", 0, 1));
        Assert.IsTrue(s.TryDeploy("devourer", 3, 4));
        var u = s.UnitAtCell(3, 4);
        Assert.AreEqual("sym_trap", u.Ability);
        Assert.AreEqual(0, u.SynergyLevel);
        var target = s.SpawnEnemyAt("crawler", 3, 4.2, 1000);
        target.Speed = 0;
        s.Update(0.05);
        // Latent devourer is not a blocker: the enemy does not attack it.
        Assert.AreEqual(1000.0, target.Hp, 1e-9);
        for (int i = 0; i < 8; i++) s.Update(0.05);
        Assert.AreEqual(640.0, target.Hp, 1e-9);
    }

    [Test]
    public void SilencerPsychicPulseHitsSameRowEveryFiveSeconds()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 3, 3));
        var amp = s.UnitAtCell(3, 3);
        var silencer = s.SpawnEnemyAt("silencer", 3, 5.5, 10000);
        silencer.Speed = 0;
        for (int i = 0; i < 101; i++) s.Update(0.05);
        Assert.GreaterOrEqual(amp.Hp, 276.0);
        Assert.LessOrEqual(amp.Hp, 276.2);
        Assert.Greater(amp.SuppressTimer, 0);
    }

    [Test]
    public void AcidSpitterStopsAtRangeAndLeavesAcid()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 3, 0));
        var amp = s.UnitAtCell(3, 0);
        var spitter = s.SpawnEnemyAt("acid_spitter", 3, 3.0, 10000);
        spitter.Speed = 0;
        s.Update(0.05);
        Assert.AreEqual(1, s.AcidCells.Count);
        Assert.AreEqual(281.7, amp.Hp, 1e-9);
    }

    [Test]
    public void WallbreakerSiegeMultiplierAppliesToLargeTargets()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 3, 0));
        Assert.IsTrue(s.TryDeploy("sym_rooter", 3, 1));
        var rooter = s.UnitAtCell(3, 1);
        var breaker = s.SpawnEnemyAt("wallbreaker", 3, 1.5, 10000);
        breaker.Speed = 0;
        s.Update(0.05);
        Assert.AreEqual(4920.8, rooter.Hp, 1e-9);
    }

    [Test]
    public void ModInstallChangesStatsStabilityAndSlots()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 3, 3));
        Assert.IsTrue(s.TryDeploy("sprout", 3, 4));
        var u = s.UnitAtCell(3, 4);
        double baseInterval = 3.0303030303030303 / 1.1;
        Assert.AreEqual(200.0, u.MaxHp, 1e-9);

        Assert.IsTrue(s.AddModPart("nerve"));
        Assert.IsTrue(s.TryEquip("nerve", 3, 4));
        Assert.AreEqual("nerve", u.ModG);
        Assert.AreEqual(65.0, u.Stability, 1e-9);
        Assert.AreEqual(150.0, u.MaxHp, 1e-9);
        Assert.AreEqual(150.0, u.Hp, 1e-9);
        Assert.AreEqual(baseInterval / 1.8, u.Interval, 1e-9);

        Assert.IsTrue(s.AddModPart("quarantine"));
        Assert.IsTrue(s.TryEquip("quarantine", 3, 4));
        Assert.AreEqual("quarantine", u.ModM);
        Assert.AreEqual(30.0, u.Stability, 1e-9);
        Assert.AreEqual(240.0, u.MaxHp, 1e-9);
        Assert.AreEqual(240.0, u.Hp, 1e-9);
        Assert.AreEqual(2.0, u.Shield, 1e-9);
        Assert.AreEqual(baseInterval / 1.8 * 1.2 * 1.18, u.Interval, 1e-9);

        Assert.IsTrue(s.AddModPart("photoskin"));
        Assert.IsFalse(s.TryEquip("photoskin", 3, 4));
        Assert.AreEqual(1, s.Warehouse.Count);
    }

    [Test]
    public void ModdedDeathLeavesCorpseAndExciseDestroysIt()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 3, 3));
        Assert.IsTrue(s.TryDeploy("sprout", 3, 4));
        var u = s.UnitAtCell(3, 4);
        Assert.IsTrue(s.AddModPart("selfgear"));
        Assert.IsTrue(s.TryEquip("selfgear", 3, 4));
        u.Hp = 0;
        s.Update(0.05);
        Assert.AreEqual(1, s.Corpses.Count);
        Assert.AreEqual(1, s.Corpses[0].Mods.Count);
        Assert.AreEqual("selfgear", s.Corpses[0].Mods[0]);
        Assert.IsTrue(s.Cells[3, 4].Prion);
        double before = s.Energy;
        Assert.IsTrue(s.TryExciseCorpseAt(3, 4));
        Assert.AreEqual(0, s.Corpses.Count);
        Assert.AreEqual(before - 18.0, s.Energy, 1e-9);
    }

    [Test]
    public void ReclaimerSalvagesNearbyCorpseIntoWarehouse()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 3, 3));
        Assert.IsTrue(s.TryDeploy("sym_converter", 0, 1));
        Assert.IsTrue(s.TryDeploy("spore_reclaimer", 3, 4));
        var corpse = new Corpse { Id = 999, Row = 3, Col = 5, Name = "test", Life = 12, MaxLife = 12 };
        corpse.Mods.Add("photoskin");
        s.Corpses.Add(corpse);
        for (int i = 0; i < 81; i++) s.Update(0.05);
        Assert.AreEqual(0, s.Corpses.Count);
        Assert.IsTrue(s.Warehouse.Contains("photoskin"));
    }

    [Test]
    public void VirusEatsHpThresholdAndInheritsOneMod()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 3, 0));
        var u = s.UnitAtCell(3, 0);
        Assert.IsTrue(s.AddModPart("photoskin"));
        Assert.IsTrue(s.TryEquip("photoskin", 3, 0));
        u.Hp = 1;
        var virus = s.SpawnEnemyAt("biter", 3, 0.5, 320);
        virus.Speed = 0;
        for (int i = 0; i < 60; i++) s.Update(0.05);
        Assert.IsFalse(u.Alive);
        Assert.AreEqual(1, virus.Inherited.Count);
        Assert.AreEqual("photoskin", virus.Inherited[0]);
        Assert.AreEqual(3.0, virus.Regen, 1e-9);
        Assert.AreEqual(378.0, virus.MaxHp, 1e-9);
    }

    [Test]
    public void WeaverPaintsVinesStrikesAndBanksLifeSpring()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 3, 0));
        Assert.IsTrue(s.TryDeploy("sym_converter", 0, 1));
        Assert.IsTrue(s.TryDeploy("sym_core", 3, 1));
        Assert.IsTrue(s.TryDeploy("sym_rooter", 1, 1));
        Assert.IsTrue(s.TryDeploy("weaver", 1, 2));
        var weaver = s.UnitAtCell(1, 2);
        Assert.AreEqual(2, weaver.SynergyLevel);
        Assert.AreEqual(40.0, weaver.Damage, 1e-9);
        Assert.IsNotNull(s.Cells[0, 2].VineOwner);
        var target = s.SpawnEnemyAt("crawler", 0, 2.0, 1000);
        target.Speed = 0;
        s.Update(0.05);
        Assert.AreEqual(960.0, target.Hp, 1e-9);
        Assert.AreEqual(24.0, weaver.VineSpring, 1e-9);
        var rooter = s.UnitAtCell(1, 1);
        rooter.Hp -= 100;
        s.Update(0.05);
        Assert.Greater(rooter.Hp, 4920.0);
    }

    private static CanonicalSimulation HumanBoard()
    {
        var s = new CanonicalSimulation("human", 31u);
        s.Energy = 1000000;
        return s;
    }

    [Test]
    public void HumanEconomyAmpAndELevelScaling()
    {
        var s = HumanBoard();
        Assert.AreEqual(0.1, s.EnergyPerSecond(), 1e-9);
        Assert.AreEqual(0, s.ELevel);
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.AreEqual(5.1, s.EnergyPerSecond(), 1e-9);
        Assert.IsTrue(s.TryDeploy("ark_accel", 4, 3));
        Assert.AreEqual(4.0, s.EffectiveCooldown(GameData.Card("ark_infantry")), 1e-9);
        Assert.IsTrue(s.TryDeploy("ark_amp", 5, 1));
        Assert.AreEqual(1, s.ELevel);
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 0));
        var u = s.UnitAtCell(3, 0);
        Assert.AreEqual(1, u.Level);
        Assert.AreEqual(450.0, u.MaxHp, 1e-9);
        Assert.AreEqual(40.0, u.Damage, 1e-9);
        Assert.AreEqual(1.6, u.Interval, 1e-9);
        Assert.AreEqual(2.5, u.Range, 1e-9);
        Assert.IsTrue(s.TryDeploy("ark_sniper", 3, 3));
        var sniper = s.UnitAtCell(3, 3);
        Assert.AreEqual(400.0, sniper.Damage, 1e-9);
        Assert.AreEqual(6.666666666666667, sniper.Interval, 1e-9);
        Assert.AreEqual(7.0, sniper.Range, 1e-9);
    }

    [Test]
    public void GuardAuraShieldAbsorbsAndRegeneratesAfterFourSeconds()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_accel", 4, 3));
        Assert.IsTrue(s.TryDeploy("ark_guard", 3, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 1, 1));
        var u = s.UnitAtCell(1, 1);
        Assert.AreEqual(1000.0, u.ShieldMax, 1e-9);
        Assert.AreEqual(1000.0, u.ShieldHp, 1e-9);
        var e = s.SpawnEnemyAt("crawler", 1, 1.5, 1000);
        e.Speed = 0;
        s.Update(0.05);
        Assert.AreEqual(300.0, u.Hp, 1e-9);
        Assert.AreEqual(993.0, u.ShieldHp, 1e-9);
        e.Hp = 0;
        for (int i = 0; i < 90; i++) s.Update(0.05);
        Assert.AreEqual(1000.0, u.ShieldHp, 1e-9);
    }

    [Test]
    public void BarrageDamagesAndBlocksRotAndEmergencyHealRestoresRatio()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_accel", 4, 3));
        Assert.IsTrue(s.TryDeploy("ark_guard", 3, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 1, 1));
        var u = s.UnitAtCell(1, 1);
        u.Hp = 1;
        Assert.IsTrue(s.TryDeploy("ark_heal", 1, 1));
        Assert.AreEqual(181.0, u.Hp, 1e-9);
        var target = s.SpawnEnemyAt("crawler", 2, 3.0, 10000);
        s.Cells[2, 3].Prion = true;
        s.PrionTotal++;
        Assert.IsTrue(s.TryDeploy("ark_barrage", 2, 3));
        Assert.AreEqual(9000.0, target.Hp, 1e-9);
        Assert.IsFalse(s.Cells[2, 3].Prion);
        Assert.Greater(s.Cells[2, 3].PrionBlockUntil, s.Time);
    }

    [Test]
    public void HumanEliteStatsShieldGrantAndArcChain()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_accel", 4, 3));
        Assert.IsTrue(s.TryDeploy("ark_amp", 5, 1));
        Assert.IsTrue(s.TryDeploy("ark_guard", 3, 2));
        Assert.IsTrue(s.TryDeploy("ark_rad", 3, 0));
        var rad = s.UnitAtCell(3, 0);
        Assert.AreEqual(1, rad.Level);
        Assert.AreEqual(800.0, rad.MaxHp, 1e-9);
        Assert.AreEqual(70.0, rad.Damage, 1e-9);
        Assert.AreEqual(2.0, rad.Range, 1e-9);
        Assert.AreEqual(2.0 / 1.05, rad.Interval, 1e-9);
        Assert.IsTrue(s.TryDeploy("arc_scatterer", 1, 0));
        Assert.IsTrue(s.TryDeploy("ark_shieldman", 1, 1));
        var shield = s.UnitAtCell(1, 1);
        Assert.AreEqual(7000.0, shield.MaxHp, 1e-9);
        Assert.AreEqual(450.0, shield.Damage, 1e-9);
        var a = s.SpawnEnemyAt("crawler", 1, 2.0, 1000); a.Speed = 0;
        var b = s.SpawnEnemyAt("crawler", 1, 3.0, 1000); b.Speed = 0;
        for (int i = 0; i < 10; i++) s.Update(0.05);
        Assert.AreEqual(970.0, a.Hp, 1e-9);
        Assert.AreEqual(982.0, b.Hp, 1e-9);
        Assert.Greater(rad.ShieldHp, 1000.0);
    }

    private static CanonicalSimulation ThirdBoard()
    {
        var s = new CanonicalSimulation("third", 51u);
        s.Energy = 1000000;
        return s;
    }

    [Test]
    public void ObserverEnergyNodeAndHighEnergyRanger()
    {
        var s = ThirdBoard();
        Assert.AreEqual(0.1, s.EnergyPerSecond(), 1e-9);
        Assert.IsTrue(s.TryDeploy("space_accumulator", 2, 2));
        Assert.AreEqual(3.1, s.EnergyPerSecond(), 1e-9);
        Assert.IsTrue(s.TryDeploy("protocol_tower", 2, 3));
        Assert.AreEqual(2.1, s.EnergyPerSecond(), 1e-9);
        Assert.IsTrue(s.TryDeploy("observer", 2, 4));
        var ranger = s.UnitAtCell(2, 4);
        Assert.IsTrue(ranger.ObsHigh);
        Assert.IsFalse(ranger.ObsSpace);
        var target = s.SpawnEnemyAt("crawler", 2, 6.0, 100);
        target.Speed = 0;
        for (int i = 0; i < 8; i++) s.Update(0.05);
        Assert.AreEqual(70.0, target.Hp, 1e-9);
        Assert.Greater(target.MarkTimer, 0.0);

        var victim = s.SpawnEnemyAt("crawler", 3, 0.5, 1000);
        Assert.IsTrue(s.TryDeploy("emp_beacon", 3, 0));
        Assert.AreEqual(900.0, victim.Hp, 1e-9);
        Assert.AreEqual(5.0, victim.StunTimer, 1e-9);
    }

    [Test]
    public void GravityControllerPullsDamagesAndGivesObserverSpaceState()
    {
        var s = ThirdBoard();
        Assert.IsTrue(s.TryDeploy("space_accumulator", 2, 2));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 2, 3));
        Assert.IsTrue(s.TryDeploy("gravity_controller", 3, 3));
        Assert.IsTrue(s.TryDeploy("observer", 2, 1));
        var observer = s.UnitAtCell(2, 1);
        Assert.IsTrue(observer.ObsSpace);
        var e = s.SpawnEnemyAt("crawler", 3, 5.0, 2000);
        e.Speed = 0;
        for (int i = 0; i < 40; i++) s.Update(0.05);
        Assert.Less(e.ColF, 4.0);
        Assert.Less(e.Hp, 2000.0);
        Assert.IsTrue(s.TryDeploy("gravity_lens", 3, 5));
        Assert.AreEqual(1, s.GravityLensFields.Count);
    }

    [Test]
    public void PhaseAnchorBlocksDamageWhilePhasing()
    {
        var s = ThirdBoard();
        Assert.IsTrue(s.TryDeploy("space_accumulator", 2, 2));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 2, 3));
        Assert.IsTrue(s.TryDeploy("phase_anchor", 2, 4));
        var anchor = s.UnitAtCell(2, 4);
        var e = s.SpawnEnemyAt("crawler", 2, 4.5, 4200);
        e.Speed = 0;
        for (int i = 0; i < 121; i++) s.Update(0.05);
        Assert.Greater(anchor.PhaseTimer, 0.0);
        double before = anchor.Hp;
        e.AttackCooldown = 0;
        s.Update(0.05);
        Assert.AreEqual(before, anchor.Hp, 1e-9);
    }

    [Test]
    public void ChaosInfiniteEnergyLocksEnergyAndZeroesUnfixedCosts()
    {
        var s = new CanonicalSimulation("chaos", 61u, 7);
        s.Energy = 20000;
        Assert.IsTrue(s.TryDeploy("sym_amp", 0, 0));
        Assert.IsTrue(s.TryDeploy("sym_converter", 0, 1));
        Assert.IsTrue(s.TryDeploy("sym_core", 2, 0));
        Assert.IsTrue(s.TryDeploy("ark_oil", 0, 2));
        Assert.IsTrue(s.TryDeploy("ark_accel", 1, 2));
        Assert.IsTrue(s.TryDeploy("ark_amp", 3, 3));
        Assert.IsTrue(s.TryDeploy("chaos_infinite_energy", 4, 0));
        Assert.AreEqual(1000000.0, s.Energy, 1e-9);
        Assert.AreEqual(20.0, s.EnergyPerSecond(), 1e-9);
        Assert.AreEqual(0.0, s.EffectiveCost(GameData.Card("sprout")), 1e-9);
        Assert.AreEqual(10000.0, s.EffectiveCost(GameData.Card("chaos_infinite_energy")), 1e-9);
        Assert.IsTrue(s.TryDeploy("sprout", 1, 0));
        Assert.AreEqual(1000000.0, s.Energy, 1e-9);
        s.Update(0.05);
        Assert.AreEqual(1000000.0, s.Energy, 1e-9);
    }

    [Test]
    public void ChaosSingularityDeviceSlowsAndAmplifiesEnemyDamage()
    {
        var s = new CanonicalSimulation("chaos", 62u, 7);
        s.Energy = 1000000;
        Assert.IsTrue(s.TryDeploy("sym_amp", 0, 0));
        Assert.IsTrue(s.TryDeploy("sym_converter", 0, 1));
        Assert.IsTrue(s.TryDeploy("sym_core", 2, 0));
        Assert.IsTrue(s.TryDeploy("space_accumulator", 0, 3));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 0, 4));
        Assert.IsTrue(s.TryDeploy("gravity_controller", 0, 5));
        Assert.IsTrue(s.TryDeploy("curvature_amp", 0, 6));
        Assert.IsTrue(s.TryDeploy("chaos_singularity_device", 4, 3));
        var e = s.SpawnEnemyAt("crawler", 6, 6.0, 1000);
        double speed = e.Speed;
        s.Update(0.05);
        Assert.AreEqual(6.0 - speed * 0.5 * 0.05, e.ColF, 1e-9);
        var method = typeof(CanonicalSimulation).GetMethod("DamageEnemy",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        var e2 = s.SpawnEnemyAt("crawler", 6, 6.0, 1000);
        method.Invoke(s, new object[] { e2, 10.0 });
        Assert.AreEqual(985.0, e2.Hp, 1e-9);
    }

    [Test]
    public void EndlessWaveGenerationMatchesWebCountsAndAcidSubstitution()
    {
        var one = CanonicalSimulation.EndlessWaveCounts(1);
        Assert.AreEqual(2, one[0]);
        Assert.AreEqual(0, one[1]);
        var twelve = CanonicalSimulation.EndlessWaveCounts(12);
        Assert.AreEqual(6, twelve[0]);
        Assert.AreEqual(2, twelve[1]);
        var eighty = CanonicalSimulation.EndlessWaveCounts(80);
        Assert.AreEqual(708, eighty[0]);
        Assert.AreEqual(292, eighty[1]);
        Assert.AreEqual(1.05, CanonicalSimulation.EndlessHpMul(2), 1e-9);
        var wave12 = CanonicalSimulation.BuildEndlessWave(12);
        Assert.AreEqual(6, wave12.Entries.Length);
        Assert.AreEqual("acid_spitter", wave12.Entries[3].Type);
        Assert.AreEqual(60.0, wave12.Reward, 1e-9);
        var wave3 = CanonicalSimulation.BuildEndlessWave(3);
        var queue = CanonicalSimulation.BuildSpawnQueue(wave3, 5, "chaos");
        Assert.AreEqual(3, queue.Count);
        Assert.AreEqual("blightlord", queue[1].Type);
        Assert.IsTrue(queue[1].Elite);
    }

    [Test]
    public void EndlessClearGrowsBoardAtPowerOfTwoWaves()
    {
        var s = new CanonicalSimulation("chaos", 63u);
        s.Energy = 1000000;
        Assert.AreEqual(5, s.Rows);
        for (int i = 0; i < 12; i++)
        {
            Assert.IsTrue(s.StartWave());
            s.SpawnQueue.Clear();
            s.Enemies.Clear();
            s.Update(0.05);
            if (i == 3) Assert.AreEqual(7, s.Rows);
            if (i == 7) Assert.AreEqual(9, s.Rows);
        }
        Assert.AreEqual(9, s.Rows);
        Assert.AreEqual(12, s.ClearedWave);
        Assert.AreEqual(System.Math.Pow(1.05, 11), s.WaveHpMul, 1e-9);
    }

    [Test]
    public void BenchRecallAndRedeployKeepHealthModsAndStability()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 3, 3));
        Assert.IsTrue(s.TryDeploy("sprout", 3, 4));
        var u = s.UnitAtCell(3, 4);
        Assert.IsTrue(s.AddModPart("nerve"));
        Assert.IsTrue(s.TryEquip("nerve", 3, 4));
        u.Hp = 100;
        Assert.IsTrue(s.BenchUnit(u.Id));
        Assert.AreEqual(0, s.Units.Count(x => x.Id == u.Id));
        Assert.AreEqual(1, s.Bench.Count);
        Assert.AreEqual(100.0, s.Bench[0].Hp, 1e-9);
        Assert.AreEqual("nerve", s.Bench[0].ModG);
        Assert.AreEqual(65.0, s.Bench[0].Stability, 1e-9);
        Assert.IsTrue(s.TryDeployBench(u.Id, 3, 4));
        var placed = s.UnitAtCell(3, 4);
        Assert.AreEqual(u.Id, placed.Id);
        Assert.AreEqual(100.0, placed.Hp, 1e-9);
        Assert.AreEqual("nerve", placed.ModG);
        Assert.AreEqual(65.0, placed.Stability, 1e-9);
        Assert.AreEqual(0, s.Bench.Count);
    }

    [Test]
    public void BenchCapsAtFiveAndDiscardsOldest()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 5, 5));
        var ids = new List<int>();
        for (int i = 0; i < 6; i++)
        {
            s.Slot("sprout").Cooldown = 0;
            Assert.IsTrue(s.TryDeploy("sprout", 2 + i / 3, 2 + i % 3));
            ids.Add(s.UnitAtCell(2 + i / 3, 2 + i % 3).Id);
        }
        foreach (var id in ids) Assert.IsTrue(s.BenchUnit(id));
        Assert.AreEqual(5, s.Bench.Count);
        Assert.IsFalse(s.Bench.Exists(b => b.Id == ids[0]));
    }

    [Test]
    public void SpawnModChancesMatchCampaignAndEndlessCurves()
    {
        Assert.AreEqual(0.0, CanonicalSimulation.SpawnModChance(3, false, false), 1e-12);
        Assert.AreEqual(0.1, CanonicalSimulation.SpawnModChance(4, false, false), 1e-12);
        Assert.AreEqual(1.0, CanonicalSimulation.SpawnModChance(10, false, false), 1e-12);
        Assert.AreEqual(0.0, CanonicalSimulation.SpawnModChance(7, true, false), 1e-12);
        Assert.AreEqual(0.1, CanonicalSimulation.SpawnModChance(8, true, false), 1e-12);
        Assert.AreEqual(0.225, CanonicalSimulation.SpawnModChance(10, true, false), 1e-12);
        Assert.AreEqual(0.1, CanonicalSimulation.SpawnModChance(4, false, true), 1e-12);
        Assert.AreEqual(0.1771561, CanonicalSimulation.SpawnModChance(10, false, true), 1e-9);
        Assert.AreEqual(0.3138428376721002, CanonicalSimulation.SpawnModChance(20, true, true), 1e-9);
    }

    [Test]
    public void WaveSpawnAppliesBirthModWithInheritedStats()
    {
        var s = RootedPlantBoard();
        s.WaveIndex = 3;
        var spawn = typeof(CanonicalSimulation).GetMethod("SpawnEnemy",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        int inherited = 0;
        for (int i = 0; i < 120; i++)
        {
            var e = (CanonicalEnemy)spawn.Invoke(s, new object[] { new SpawnEntry { Type = "crawler", Row = i % 7 } });
            if (e.Inherited.Count > 0) inherited++;
        }
        Assert.Greater(inherited, 0);
        Assert.Less(inherited, 120);
        var first = s.Enemies.Find(e => e.Inherited.Count > 0);
        Assert.Greater(first.MaxHp, 152.0);
    }

    [Test]
    public void ModForgerConsumesCorpseAndItsForgedModDoesNotDropLoot()
    {
        var s = RootedPlantBoard();
        s.WaveIndex = 6;
        var forger = s.SpawnEnemyAt("mod_forger", 3, 3.0);
        forger.Speed = 0;
        s.Corpses.Add(new Corpse { Id = 900, Row = 3, Col = 4, Name = "残骸", Life = 12, MaxLife = 12 });
        s.Corpses[0].Mods.Add("photoskin");
        for (int i = 0; i < 122; i++) s.Update(0.05);
        Assert.AreEqual(1, forger.Inherited.Count);
        Assert.AreEqual("photoskin", forger.Inherited[0]);
        Assert.AreEqual(1, forger.ForgedMods.Count);
        Assert.AreEqual(3.0, forger.Regen, 1e-9);
        Assert.AreEqual(0, s.Corpses.Count);
        forger.Hp = 0;
        s.Update(0.05);
        Assert.AreEqual(0, s.Warehouse.Count);
    }

    [Test]
    public void EmpBeaconCreatesScatterFieldAndHastesFriendlyUnits()
    {
        var s = ThirdBoard();
        Assert.IsTrue(s.TryDeploy("space_accumulator", 2, 2));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 2, 3));
        Assert.IsTrue(s.TryDeploy("observer", 2, 4));
        var observer = s.UnitAtCell(2, 4);
        Assert.IsFalse(observer.ObsScatter);
        Assert.IsTrue(s.TryDeploy("emp_beacon", 2, 5));
        Assert.AreEqual(1, s.ShockFields.Count);
        s.Update(0.05);
        Assert.IsTrue(observer.ObsScatter);
        Assert.Greater(observer.HasteTimer, 9.5);
        Assert.AreEqual(1.0, observer.HasteBonus, 1e-9);
    }

    [Test]
    public void TemporalObserverRevivesFallenAllyAtHalfHp()
    {
        var s = ThirdBoard();
        Assert.IsTrue(s.TryDeploy("space_accumulator", 0, 0));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 0, 1));
        Assert.IsTrue(s.TryDeploy("gravity_controller", 0, 2));
        Assert.IsTrue(s.TryDeploy("curvature_amp", 0, 3));
        Assert.IsTrue(s.TryDeploy("chrono_anchor", 3, 0));
        s.Graveyard.Add(new GraveyardRecord { CardId = "observer", Row = 3, Col = 3 });
        for (int i = 0; i < 8; i++) s.Update(0.05);
        var revived = s.UnitAtCell(3, 3);
        Assert.IsNotNull(revived);
        Assert.AreEqual("observer", revived.CardId);
        Assert.AreEqual(150.0, revived.Hp, 1e-9);
        Assert.AreEqual(0, s.Graveyard.Count);
    }

    [Test]
    public void TemporalObserverRewindsEnemyAlongItsHistory()
    {
        var s = ThirdBoard();
        Assert.IsTrue(s.TryDeploy("space_accumulator", 0, 0));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 0, 1));
        Assert.IsTrue(s.TryDeploy("gravity_controller", 0, 2));
        Assert.IsTrue(s.TryDeploy("curvature_amp", 0, 3));
        Assert.IsTrue(s.TryDeploy("chrono_anchor", 3, 0));
        var chrono = s.UnitAtCell(3, 0);
        chrono.Cooldown = 10;
        var e = s.SpawnEnemyAt("crawler", 3, 5.0, 1000);
        for (int i = 0; i < 40; i++) s.Update(0.05);
        Assert.Less(e.ColF, 4.0);
        chrono.Cooldown = 0;
        s.Update(0.05);
        Assert.Greater(e.ColF, 4.9);
        Assert.AreEqual(999.0, e.Hp, 1e-9);
    }

    [Test]
    public void CanonicalSaveRoundTripRestoresBoardUnitsEnemiesAndCards()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 3, 3));
        Assert.IsTrue(s.TryDeploy("sprout", 3, 4));
        Assert.IsTrue(s.AddModPart("photoskin"));
        Assert.IsTrue(s.TryEquip("photoskin", 3, 4));
        Assert.IsTrue(s.AddModPart("selfgear"));
        var enemy = s.SpawnEnemyAt("crawler", 2, 5.0, 1000);
        enemy.Speed = 0;
        s.Update(0.05);
        double time = s.Time;
        double prep = s.PrepRemaining;
        double energy = s.Energy;
        double cooldown = s.Slot("sprout").Cooldown;
        var before = s.UnitAtCell(3, 4);
        string slot = "canonical-test-roundtrip";
        CanonicalSaveSystem.Save(s, slot);
        Assert.IsTrue(CanonicalSaveSystem.HasSave(slot));
        var loaded = CanonicalSaveSystem.Load(slot);
        Assert.IsNotNull(loaded);
        Assert.AreEqual("plant", loaded.FactionId);
        Assert.AreEqual(s.Rows, loaded.Rows);
        Assert.AreEqual(s.Cols, loaded.Cols);
        Assert.AreEqual(time, loaded.Time, 1e-9);
        Assert.AreEqual(prep, loaded.PrepRemaining, 1e-9);
        Assert.AreEqual(energy, loaded.Energy, 1e-9);
        Assert.AreEqual(cooldown, loaded.Slot("sprout").Cooldown, 1e-9);
        Assert.AreEqual(2, loaded.Units.Count);
        Assert.AreEqual(1, loaded.Enemies.Count);
        Assert.AreEqual(enemy.Hp, loaded.Enemies[0].Hp, 1e-9);
        Assert.AreEqual(s.Warehouse.Count, loaded.Warehouse.Count);
        Assert.IsTrue(loaded.Warehouse.Contains("selfgear"));
        var after = loaded.UnitAtCell(3, 4);
        Assert.IsNotNull(after);
        Assert.AreEqual(before.CardId, after.CardId);
        Assert.AreEqual(before.Hp, after.Hp, 1e-9);
        Assert.AreEqual("photoskin", after.ModG);
        Assert.AreEqual(before.Stability, after.Stability, 1e-9);
        Assert.AreEqual(WebTerrain.Root, loaded.Cells[3, 4].Terrain);
        loaded.Update(0.05);
        Assert.AreEqual(time + 0.05, loaded.Time, 1e-9);
        CanonicalSaveSystem.Clear(slot);
        Assert.IsFalse(CanonicalSaveSystem.HasSave(slot));
    }

    [Test]
    public void CanonicalSaveRoundTripRestoresMotesTimerRngAndCollectedStat()
    {
        var s = new CanonicalSimulation("plant", 99u);
        s.Energy = 0; s.PrepRemaining = 100;
        for (int i = 0; i < 70; i++) s.Update(0.05);
        Assert.GreaterOrEqual(s.Motes.Count, 1);
        s.CollectMote(s.Motes[s.Motes.Count - 1].Id);
        s.Motes.Add(new CanonicalMote { Id = s.NextEntityId++, Row = 3, ColF = 3.5,
            Life = 8, MaxLife = 10, Phase = 1, Value = 32 });
        double timer = s.MoteTimer; uint rng = s.MoteRngState; int collected = s.StatEnergyCollected;
        string slot = "canonical-test-motes";
        try
        {
            CanonicalSaveSystem.Save(s, slot);
            var loaded = CanonicalSaveSystem.Load(slot);
            Assert.IsNotNull(loaded);
            Assert.AreEqual(1, loaded.Motes.Count);
            Assert.AreEqual(3, loaded.Motes[0].Row);
            Assert.AreEqual(3.5, loaded.Motes[0].ColF, 1e-9);
            Assert.AreEqual(32, loaded.Motes[0].Value, 1e-9);
            Assert.AreEqual(timer, loaded.MoteTimer, 1e-9);
            Assert.AreEqual(rng, loaded.MoteRngState);
            Assert.AreEqual(collected, loaded.StatEnergyCollected);
        }
        finally { CanonicalSaveSystem.Clear(slot); }
    }

    [Test]
    public void ExpandingBoardShiftsMotesAndQueuedSpawnRows()
    {
        var s = new CanonicalSimulation("plant", 99u);
        s.Energy = 0; s.PrepRemaining = 100;
        for (int i = 0; i < 70; i++) s.Update(0.05);
        Assert.GreaterOrEqual(s.Motes.Count, 1);
        var mote = s.Motes[0];
        int moteRow = mote.Row; double moteCol = mote.ColF;
        Assert.IsTrue(s.StartWave());
        int spawnRow = s.SpawnQueue[0].Row;
        Assert.IsTrue(s.ExpandBoardTo(9));
        Assert.AreEqual(moteRow + 1, mote.Row);
        Assert.AreEqual(moteCol + 1, mote.ColF, 1e-9);
        Assert.AreEqual(spawnRow + 1, s.SpawnQueue[0].Row);
    }

    [Test]
    public void ExpandingBoardShiftsInFlightMoveOriginAndEnemyHistoryRows()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 0));
        var u = s.UnitAtCell(3, 0);
        Assert.IsTrue(s.OrderUnitMove(u.Id, 3, 2));
        var e = s.SpawnEnemyAt("crawler", 4, 4.0, 1000);
        e.Speed = 0;
        e.History.Add(new EnemyHistory { T = s.Time, Row = 4, ColF = 4.0 });
        Assert.IsTrue(s.ExpandBoardTo(9));
        Assert.AreEqual(4, u.Row); Assert.AreEqual(1, u.Col);
        Assert.AreEqual(4, u.MoveFromRow); Assert.AreEqual(1, u.MoveFromCol);
        Assert.AreEqual(4, u.MovePath[u.MovePath.Count - 1].Row, 1e-9);
        Assert.AreEqual(3, u.MovePath[u.MovePath.Count - 1].Col, 1e-9);
        Assert.AreEqual(5, e.Row); Assert.AreEqual(5.0, e.PosRow, 1e-9);
        Assert.AreEqual(5.0, e.ColF, 1e-9);
        Assert.AreEqual(5, e.History[0].Row);
    }

    [Test]
    public void HumanKillsGrantSixEnergyAndPinnedTargetsTakeBonus()
    {
        var s = HumanBoard();
        s.Energy = 1000;
        s.SpawnEnemyAt("crawler", 0, 5.0, 0);
        s.Update(0.05);
        Assert.AreEqual(1006.005, s.Energy, 1e-9);

        var p = HumanBoard();
        Assert.IsTrue(p.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(p.TryDeploy("ark_infantry", 3, 0));
        var e = p.SpawnEnemyAt("crawler", 3, 0.5, 1000);
        e.Speed = 0;
        for (int i = 0; i < 8; i++) p.Update(0.05);
        Assert.AreEqual(959.5, e.Hp, 1e-9);
    }

    [Test]
    public void ShieldTrooperTransfersShareOfDamageAtE1()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_accel", 4, 3));
        Assert.IsTrue(s.TryDeploy("ark_amp", 5, 1));
        Assert.IsTrue(s.TryDeploy("ark_guard", 3, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 1, 0));
        Assert.IsTrue(s.TryDeploy("ark_shieldman", 1, 1));
        var infantry = s.UnitAtCell(1, 0);
        var shield = s.UnitAtCell(1, 1);
        Assert.AreEqual(1, shield.Level);
        var e = s.SpawnEnemyAt("crawler", 1, 0.5, 1000);
        e.Speed = 0;
        s.Update(0.05);
        Assert.AreEqual(997.9, shield.ShieldHp, 1e-9);
        Assert.AreEqual(995.1, infantry.ShieldHp, 1e-9);
    }

    [Test]
    public void SpatialObserverProjectsPhaseImmunityToNearbyAlly()
    {
        var s = ThirdBoard();
        Assert.IsTrue(s.TryDeploy("space_accumulator", 0, 0));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 0, 1));
        Assert.IsTrue(s.TryDeploy("gravity_controller", 0, 2));
        Assert.IsTrue(s.TryDeploy("observer", 0, 3));
        Assert.IsTrue(s.TryDeploy("overclock", 0, 4));
        var ally = s.UnitAtCell(0, 3);
        var spatial = s.UnitAtCell(0, 4);
        Assert.IsTrue(spatial.ObsSpace);
        s.Update(0.05);
        Assert.Greater(ally.PhaseTimer, 0.0);
        var damage = typeof(CanonicalSimulation).GetMethod("DamageUnit",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        double allyHp = ally.Hp, spatialHp = spatial.Hp;
        damage.Invoke(s, new object[] { ally, 50.0, false });
        damage.Invoke(s, new object[] { spatial, 50.0, false });
        Assert.AreEqual(allyHp, ally.Hp, 1e-9);
        Assert.AreEqual(spatialHp, spatial.Hp, 1e-9);
    }

    [Test]
    public void CurvatureDrainHalvesNearbyConsumersAndScalesCooldownAndEmp()
    {
        var s = ThirdBoard();
        Assert.IsTrue(s.TryDeploy("space_accumulator", 2, 2));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 2, 3));
        Assert.IsTrue(s.TryDeploy("gravity_controller", 2, 4));
        Assert.IsTrue(s.TryDeploy("curvature_amp", 2, 5));
        var curve = s.UnitAtCell(2, 5);
        Assert.AreEqual(0.1, s.EnergyPerSecond(), 1e-9);
        Assert.AreEqual(5, s.CanPlay("emp_beacon", 3, 3).Cells.Count);
        Assert.IsTrue(s.SetCurvatureDrain(curve.Id, 8));
        Assert.AreEqual(-7.9, s.EnergyPerSecond(), 1e-9);
        Assert.AreEqual(3.0, s.EffectiveCooldown(GameData.Card("observer")), 1e-9);
        Assert.IsTrue(s.SetCurvatureDrain(curve.Id, 9));
        Assert.AreEqual(2.75, s.EffectiveCooldown(GameData.Card("observer")), 1e-9);
        Assert.AreEqual(25, s.CanPlay("emp_beacon", 3, 3).Cells.Count);
    }

    [Test]
    public void RadianceTrooperReleasesExpandingWaveWithDelayedTicks()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_accel", 4, 3));
        Assert.IsTrue(s.TryDeploy("ark_amp", 5, 1));
        Assert.IsTrue(s.TryDeploy("ark_rad", 3, 0));
        var rad = s.UnitAtCell(3, 0);
        var e = s.SpawnEnemyAt("crawler", 3, 1.5, 1000);
        e.Speed = 0;
        for (int i = 0; i < 11; i++) s.Update(0.05);
        Assert.AreEqual(1000.0, e.Hp, 1e-9);
        for (int i = 0; i < 4; i++) s.Update(0.05);
        Assert.AreEqual(1000.0, e.Hp, 1e-9);
        s.Update(0.05);
        s.Update(0.05);
        s.Update(0.05);
        s.Update(0.05);
        Assert.AreEqual(930.0, e.Hp, 1e-9);
        for (int i = 0; i < 10; i++) s.Update(0.05);
        Assert.AreEqual(930.0, e.Hp, 1e-9);
    }

    [Test]
    public void RadiantTrooperAtE2CleansOneRotPerPulseAndBlocksIt()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_accel", 4, 3));
        Assert.IsTrue(s.TryDeploy("ark_amp", 5, 1));
        s.Slot("ark_amp").Cooldown = 0;
        Assert.IsTrue(s.TryDeploy("ark_amp", 0, 1));
        Assert.IsTrue(s.TryDeploy("ark_rad", 3, 0));
        Assert.AreEqual(2, s.ELevel);
        Assert.AreEqual(2, s.UnitAtCell(3, 0).Level);
        s.Cells[3, 1].Prion = true; s.PrionTotal++;
        s.Cells[3, 2].Prion = true; s.PrionTotal++;
        s.Update(0.05);
        Assert.IsFalse(s.Cells[3, 1].Prion);
        Assert.IsTrue(s.Cells[3, 2].Prion);
        Assert.Greater(s.Cells[3, 1].PrionBlockUntil, s.Time);
        Assert.AreEqual(1, s.PrionTotal);
    }

    [Test]
    public void MobileHumanUnitOrdersMoveAndCannotStackOnFriendlyUnit()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 0));
        var unit = s.UnitAtCell(3, 0);
        Assert.IsTrue(s.OrderUnitMove(unit.Id, 3, 2));
        Assert.AreEqual(3, unit.Row);
        Assert.AreEqual(0, unit.Col);
        Assert.AreEqual(3, unit.MoveFromRow);
        Assert.AreEqual(0, unit.MoveFromCol);
        Assert.AreEqual(4.0, unit.MoveDuration, 1e-9);
        Assert.IsFalse(s.OrderUnitMove(unit.Id, 3, 1));
        for (int i = 0; i < 20; i++) s.Update(0.05);
        Assert.Less(unit.Col, 2);
        for (int i = 0; i < 61; i++) s.Update(0.05);
        Assert.AreEqual(3, unit.Row);
        Assert.AreEqual(2, unit.Col);
        Assert.AreEqual(0.0, unit.MoveDuration, 1e-9);
        var blocked = HumanBoard();
        Assert.IsTrue(blocked.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(blocked.TryDeploy("ark_infantry", 3, 0));
        Assert.IsFalse(blocked.OrderUnitMove(blocked.UnitAtCell(3, 0).Id, 2, 2));
        Assert.AreEqual("该格已有友方单位", blocked.LastError);

        var plant = RootedPlantBoard();
        Assert.IsTrue(plant.TryDeploy("sym_amp", 3, 3));
        Assert.IsFalse(plant.OrderUnitMove(plant.UnitAtCell(3, 3).Id, 1, 1));
    }

    [Test]
    public void TitleProgressCountsWinsAndUnlocksChaosOnlyAfterThreeProtocols()
    {
        string[] factions = { "plant", "human", "third", "chaos" };
        int[] savedWins = new int[4];
        for (int i = 0; i < 4; i++) savedWins[i] = TitleProgress.Wins(factions[i]);
        try
        {
            for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("gg_progress_wins_" + factions[i], 0);
            Assert.IsFalse(TitleProgress.ChaosUnlocked);
            TitleProgress.RecordWin("plant");
            TitleProgress.RecordWin("human");
            Assert.IsFalse(TitleProgress.ChaosUnlocked);
            TitleProgress.RecordWin("third");
            Assert.IsTrue(TitleProgress.ChaosUnlocked);
            Assert.AreEqual(1, TitleProgress.Wins("third"));
        }
        finally
        {
            for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("gg_progress_wins_" + factions[i], savedWins[i]);
            PlayerPrefs.Save();
        }
    }

    [Test]
    public void ProfileSlotsKeepSeparateWinsAndCurrentSelection()
    {
        string oldSlot = TitleProgress.CurrentSlot;
        string[] factions = { "plant", "human", "third", "chaos" };
        int[] savedSlot2 = new int[4];
        for (int i = 0; i < 4; i++)
            savedSlot2[i] = PlayerPrefs.GetInt("gg_progress_slot2_wins_" + factions[i], 0);
        try
        {
            int slot1PlantWins = TitleProgress.WinsFor("slot1", "plant");
            for (int i = 0; i < 4; i++) PlayerPrefs.SetInt("gg_progress_slot2_wins_" + factions[i], 0);
            TitleProgress.SetCurrentSlot("slot2");
            Assert.AreEqual("slot2", TitleProgress.CurrentSlot);
            TitleProgress.RecordWin("plant");
            Assert.AreEqual(1, TitleProgress.WinsFor("slot2", "plant"));
            Assert.AreEqual(1, TitleProgress.Wins("plant"));
            Assert.AreEqual(slot1PlantWins, TitleProgress.WinsFor("slot1", "plant"));
            Assert.IsFalse(TitleProgress.ChaosUnlockedFor("slot2"));
            Assert.IsFalse(TitleProgress.ChaosUnlocked);
        }
        finally
        {
            TitleProgress.SetCurrentSlot(oldSlot);
            for (int i = 0; i < 4; i++)
                PlayerPrefs.SetInt("gg_progress_slot2_wins_" + factions[i], savedSlot2[i]);
            PlayerPrefs.Save();
        }
    }

    [Test]
    public void ProfileNamesAreTrimmedAndScopedPerSlot()
    {
        string oldSlot = TitleProgress.CurrentSlot;
        string oldName = PlayerPrefs.GetString("gg_profile_name_slot2", "");
        string oldName1 = PlayerPrefs.GetString("gg_profile_name_slot1", "");
        try
        {
            TitleProgress.SetNameFor("slot2", "  守夜人二号  ");
            TitleProgress.SetNameFor("slot1", "");
            Assert.AreEqual("守夜人二号", TitleProgress.NameFor("slot2"));
            Assert.AreEqual("守备者 01", TitleProgress.NameFor("slot1"));
            Assert.AreEqual("02", TitleProgress.SlotNumber("slot2"));
            Assert.AreEqual("03", TitleProgress.LawnNumberFor("slot1"));
            Assert.AreEqual("04", TitleProgress.LawnNumberFor("slot2"));
            Assert.AreEqual("05", TitleProgress.LawnNumberFor("slot3"));
        }
        finally
        {
            if (oldName.Length == 0) PlayerPrefs.DeleteKey("gg_profile_name_slot2");
            else PlayerPrefs.SetString("gg_profile_name_slot2", oldName);
            if (oldName1.Length == 0) PlayerPrefs.DeleteKey("gg_profile_name_slot1");
            else PlayerPrefs.SetString("gg_profile_name_slot1", oldName1);
            TitleProgress.SetCurrentSlot(oldSlot);
            PlayerPrefs.Save();
        }
    }

    [Test]
    public void ProfileWaveRecordKeepsDeepestReachedWave()
    {
        string oldSlot = TitleProgress.CurrentSlot;
        int oldWaves = PlayerPrefs.GetInt("gg_progress_slot3_waves_plant", 0);
        try
        {
            PlayerPrefs.SetInt("gg_progress_slot3_waves_plant", 0);
            TitleProgress.RecordWaveFor("slot3", "plant", 3);
            Assert.AreEqual(3, TitleProgress.WavesFor("slot3", "plant"));
            TitleProgress.RecordWaveFor("slot3", "plant", 5);
            TitleProgress.RecordWaveFor("slot3", "plant", 2);
            Assert.AreEqual(5, TitleProgress.WavesFor("slot3", "plant"));
            TitleProgress.SetCurrentSlot("slot3");
            TitleProgress.RecordWave("plant", 7);
            Assert.AreEqual(7, TitleProgress.Waves("plant"));
        }
        finally
        {
            PlayerPrefs.SetInt("gg_progress_slot3_waves_plant", oldWaves);
            TitleProgress.SetCurrentSlot(oldSlot);
            PlayerPrefs.Save();
        }
    }

    [Test]
    public void ProfileNamesRejectCollisionsWithOtherSlots()
    {
        string[] raw = new string[3];
        for (int i = 0; i < 3; i++) raw[i] = PlayerPrefs.GetString("gg_profile_name_" + TitleProgress.Slots[i], "");
        try
        {
            Assert.IsTrue(TitleProgress.SetNameFor("slot1", "阿尔法"));
            Assert.IsTrue(TitleProgress.SetNameFor("slot2", "贝塔"));
            Assert.IsFalse(TitleProgress.SetNameFor("slot2", "阿尔法"));
            Assert.AreEqual("贝塔", TitleProgress.NameFor("slot2"));
            Assert.IsFalse(TitleProgress.SetNameFor("slot2", "  阿尔法  "));
            Assert.IsTrue(TitleProgress.SetNameFor("slot2", "  伽马  "));
            Assert.AreEqual("伽马", TitleProgress.NameFor("slot2"));
        }
        finally
        {
            for (int i = 0; i < 3; i++)
            {
                if (raw[i].Length == 0) PlayerPrefs.DeleteKey("gg_profile_name_" + TitleProgress.Slots[i]);
                else PlayerPrefs.SetString("gg_profile_name_" + TitleProgress.Slots[i], raw[i]);
            }
            PlayerPrefs.Save();
        }
    }

    [Test]
    public void EnergyMotesSpawnInPrepAndCollectWithPlantBonusAndScore()
    {
        var s = new CanonicalSimulation("plant", 99u);
        s.Energy = 0;
        s.PrepRemaining = 100;
        for (int i = 0; i < 70; i++) s.Update(0.05);
        Assert.GreaterOrEqual(s.Motes.Count, 1);
        var mote = s.Motes[s.Motes.Count - 1];
        double expected = Math.Round(mote.Value * 1.35);
        int beforeScore = s.Score;
        double beforeEnergy = s.Energy;
        Assert.IsTrue(s.CollectMote(mote.Id));
        Assert.AreEqual(expected, s.Energy - beforeEnergy, 1e-9);
        Assert.AreEqual((int)expected, s.StatEnergyCollected);
        Assert.Greater(s.Score, beforeScore);
    }

    [Test]
    public void ScoreMatchesWebFormulaForTrackedCounters()
    {
        var s = new CanonicalSimulation("plant", 99u);
        s.StatKills = 1; s.StatElites = 2; s.StatInherited = 3; s.StatModsInstalled = 4;
        s.StatPartsCollected = 5; s.StatLeaks = 8; s.StatPrionsCleared = 6;
        s.StatVinesPurged = 7; s.Core = 10;
        Assert.AreEqual(413, s.Score);
    }

    [Test]
    public void SpatialObserverPullsEnemiesTowardItsRowContinuously()
    {
        var s = ThirdBoard();
        Assert.IsTrue(s.TryDeploy("space_accumulator", 2, 2));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 2, 3));
        Assert.IsTrue(s.TryDeploy("gravity_controller", 2, 4));
        Assert.IsTrue(s.TryDeploy("overclock", 2, 5));
        var spatial = s.UnitAtCell(2, 5);
        Assert.IsTrue(spatial.ObsSpace);
        var e = s.SpawnEnemyAt("crawler", 4, 4.0, 5000);
        e.Speed = 0;
        Assert.AreEqual(4.0, e.PosRow, 1e-9);
        s.Update(0.05);
        Assert.Less(e.PosRow, 4.0);
        Assert.AreEqual(4, e.Row);
        for (int i = 0; i < 60; i++) s.Update(0.05);
        Assert.Less(e.PosRow, 2.5);
    }

    [Test]
    public void MarkedObserverRangerAppliesMarkAmountAndThirdFactionBonus()
    {
        var s = ThirdBoard();
        Assert.IsTrue(s.TryDeploy("space_accumulator", 2, 2));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 2, 3));
        Assert.IsTrue(s.TryDeploy("observer", 2, 4));
        var target = s.SpawnEnemyAt("crawler", 2, 6.0, 100);
        target.Speed = 0;
        for (int i = 0; i < 8; i++) s.Update(0.05);
        Assert.AreEqual(70.0, target.Hp, 1e-9);
        for (int i = 0; i < 12; i++) s.Update(0.05);
        Assert.AreEqual(26.8, target.Hp, 1e-9);
    }

    [Test]
    public void ArkWallAtE2PurgesOneRotInItsFiveByFiveArea()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_accel", 4, 3));
        Assert.IsTrue(s.TryDeploy("ark_amp", 5, 1));
        s.Slot("ark_amp").Cooldown = 0;
        Assert.IsTrue(s.TryDeploy("ark_amp", 0, 1));
        Assert.IsTrue(s.TryDeploy("ark_guard", 3, 2));
        Assert.IsTrue(s.TryDeploy("ark_wall", 3, 0));
        Assert.AreEqual(2, s.ELevel);
        s.Cells[3, 1].Prion = true; s.PrionTotal++;
        s.Cells[3, 2].Prion = true; s.PrionTotal++;
        s.Update(0.05);
        Assert.IsFalse(s.Cells[3, 1].Prion);
        Assert.IsTrue(s.Cells[3, 2].Prion);
        Assert.Greater(s.Cells[3, 1].PrionBlockUntil, s.Time);
    }

    [Test]
    public void CampaignSpawningCleansThroughAllTenWavesAndWins()
    {
        var s = new CanonicalSimulation("plant", 77u);
        s.Energy = 1000000;
        // Web startWave().spawnTotal for seed 77 / plant campaign (includes elite additions).
        int[] expectedWaveSizes = { 2, 4, 10, 14, 22, 33, 51, 78, 121, 190 };
        for (int w = 0; w < 10; w++)
        {
            Assert.IsTrue(s.StartWave());
            Assert.AreEqual(expectedWaveSizes[w], s.SpawnTotal, "wave " + (w + 1) + " spawn total");
            int safety = 0;
            while (s.Phase == SimPhase.Wave && safety < 20000)
            {
                foreach (var e in s.Enemies) if (e.Alive) e.Hp = 0;
                s.Update(0.05);
                safety++;
            }
            Assert.AreNotEqual(SimPhase.Wave, s.Phase, "wave " + (w + 1) + " did not finish");
        }
        Assert.AreEqual(SimPhase.Won, s.Phase);
        Assert.AreEqual(10, s.ClearedWave);
        Assert.AreEqual(11, s.Rows);
        Assert.AreEqual(525, s.StatKills);
        Assert.AreEqual(0, s.StatLeaks);
    }

    [Test]
    public void DeadMultiHeadRetargetsToNextAvailableEnemy()
    {
        var s = RootedPlantBoard();
        Assert.IsTrue(s.TryDeploy("sym_amp", 2, 1));
        Assert.IsTrue(s.TryDeploy("sym_converter", 0, 1));
        Assert.IsTrue(s.TryDeploy("sym_core", 3, 1));
        Assert.IsTrue(s.TryDeploy("multi_shooter", 3, 4));
        var u = s.UnitAtCell(3, 4);
        u.Cooldown = 999;
        var dead = s.SpawnEnemyAt("crawler", 3, 5.5, 1000);
        var alive = s.SpawnEnemyAt("crawler", 3, 6.0, 1000);
        dead.Speed = 0; alive.Speed = 0; dead.Hp = 0;
        s.PendingShots.Add(new PendingShot { Unit = u, Target = dead, Delay = 0, Damage = 36 });
        for (int i = 0; i < 20; i++) s.Update(0.05);
        Assert.AreEqual(964.0, alive.Hp, 1e-9);
    }

    [Test]
    public void ArkSniperAtE1PiercesOneEnemyBehindPrimaryTarget()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_accel", 4, 3));
        Assert.IsTrue(s.TryDeploy("ark_amp", 5, 1));
        Assert.IsTrue(s.TryDeploy("ark_sniper", 3, 3));
        var u = s.UnitAtCell(3, 3);
        Assert.AreEqual(1, u.Level);
        Assert.AreEqual(400.0, u.Damage, 1e-9);
        u.Cooldown = 0;
        var primary = s.SpawnEnemyAt("crawler", 3, 5.0, 1000);
        var behind1 = s.SpawnEnemyAt("crawler", 3, 5.5, 1000);
        var behind2 = s.SpawnEnemyAt("crawler", 3, 6.0, 1000);
        primary.Speed = 0; behind1.Speed = 0; behind2.Speed = 0;
        s.Update(0.05);
        Assert.AreEqual(1000.0, primary.Hp, 1e-9);
        Assert.AreEqual(600.0, behind1.Hp, 1e-9);
        Assert.AreEqual(1000.0, behind2.Hp, 1e-9);
    }

    [Test]
    public void StunnedOrControlImmuneEnemyShedsSpatialDrift()
    {
        var s = ThirdBoard();
        var stunned = s.SpawnEnemyAt("crawler", 3, 4.0, 1000);
        stunned.Speed = 0; stunned.DriftRow = 2; stunned.StunTimer = .5;
        s.Update(0.05);
        Assert.AreEqual(0.0, stunned.DriftRow, 1e-12);
        var immune = s.SpawnEnemyAt("silencer", 2, 4.0, 1000);
        immune.Speed = 0; immune.DriftRow = 2;
        s.Update(0.05);
        Assert.AreEqual(0.0, immune.DriftRow, 1e-12);
    }

    [Test]
    public void TemporalObserverRewindCharmPreventsLethalHitThenHealsWhilePhased()
    {
        var s = ThirdBoard();
        Assert.IsTrue(s.TryDeploy("space_accumulator", 0, 0));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 0, 1));
        Assert.IsTrue(s.TryDeploy("gravity_controller", 0, 2));
        Assert.IsTrue(s.TryDeploy("curvature_amp", 0, 3));
        Assert.IsTrue(s.TryDeploy("chrono_anchor", 3, 0));
        var chrono = s.UnitAtCell(3, 0);
        Assert.IsTrue(chrono.RewindCharm);
        var attacker = s.SpawnEnemyAt("crawler", 3, 0.4, 10000);
        attacker.Speed = 0; attacker.Damage = 1000; attacker.Interval = .05; attacker.AttackCooldown = 0;
        s.Update(0.05);
        Assert.IsTrue(chrono.Alive, "hp=" + chrono.Hp + " spent=" + chrono.RewindCharmSpent
            + " charm=" + chrono.CharmPhase + " phase=" + chrono.PhaseTimer + " charmField=" + chrono.RewindCharm);
        Assert.IsTrue(chrono.RewindCharmSpent);
        Assert.AreEqual(1.0, chrono.Hp, 1e-9);
        Assert.AreEqual(10.0, chrono.CharmPhase, 1e-9);
        Assert.AreEqual(10.0, chrono.PhaseTimer, 1e-9);
        Assert.IsTrue(chrono.ImmuneReality);
        for (int i = 0; i < 100; i++) s.Update(0.05);
        Assert.AreEqual(chrono.MaxHp, chrono.Hp, 1e-6);
        Assert.Greater(chrono.CharmPhase, 0.0);
    }

    [Test]
    public void WallbreakerSuppressionAuraTemporarilyDowngradesNearbyHumanLevels()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_accel", 4, 3));
        Assert.IsTrue(s.TryDeploy("ark_amp", 5, 1));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 0));
        var u = s.UnitAtCell(3, 0);
        Assert.AreEqual(1, u.Level);
        var breaker = s.SpawnEnemyAt("wallbreaker", 3, 1.0, 10000);
        breaker.Speed = 0;
        s.Update(0.05);
        Assert.Greater(u.UpgradeSuppressTimer, 0.0);
        Assert.AreEqual(0, u.Level);
        breaker.Hp = 0;
        for (int i = 0; i < 52; i++) s.Update(0.05);
        Assert.AreEqual(1, u.Level);
    }

    [Test]
    public void MarkImmuneSilencerCannotBeMarkedByRanger()
    {
        var s = ThirdBoard();
        Assert.IsTrue(s.TryDeploy("space_accumulator", 2, 2));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 2, 3));
        Assert.IsTrue(s.TryDeploy("observer", 2, 4));
        var silencer = s.SpawnEnemyAt("silencer", 2, 6.0, 1000);
        silencer.Speed = 0;
        for (int i = 0; i < 8; i++) s.Update(0.05);
        Assert.AreEqual(0.0, silencer.MarkTimer, 1e-9);
        Assert.AreEqual(0.0, silencer.MarkAmount, 1e-9);
    }

    [Test]
    public void BenchingAMovingUnitClearsStaleMoveOrder()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 0));
        var u = s.UnitAtCell(3, 0);
        Assert.IsTrue(s.OrderUnitMove(u.Id, 3, 2));
        Assert.Greater(u.MoveDuration, 0.0);
        Assert.IsTrue(s.BenchUnit(u.Id));
        Assert.AreEqual(0.0, u.MoveDuration, 1e-9);
        Assert.IsTrue(s.TryDeployBench(u.Id, 3, 2));
        Assert.AreEqual(0.0, u.MoveDuration, 1e-9);
    }

    [Test]
    public void ImmuneRealityUnitDoesNotBlockEnemyMovement()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 0));
        var u = s.UnitAtCell(3, 0);
        u.ImmuneReality = true;
        u.BaseImmuneReality = true;
        var e = s.SpawnEnemyAt("crawler", 3, 1.0, 1000);
        e.Speed = 1.0; e.Damage = 1;
        for (int i = 0; i < 30; i++) s.Update(0.05);
        Assert.Less(e.ColF, 0.2);
    }

    [Test]
    public void WeakenEnemyTrimsHpOnceAndRefreshesTimerWithScore()
    {
        var s = HumanBoard();
        var e = s.SpawnEnemyAt("crawler", 3, 4.0, 1000);
        e.Speed = 0;
        int beforeScore = s.Score;
        Assert.IsTrue(s.WeakenEnemy(e));
        Assert.AreEqual(850.0, e.Hp, 1e-9);
        Assert.AreEqual(850.0, e.MaxHp, 1e-9);
        Assert.AreEqual(6.0, e.WeakenTimer, 1e-9);
        Assert.AreEqual("freq", e.WeakenedBy);
        Assert.AreEqual(8, s.Score - beforeScore);
        Assert.IsTrue(s.WeakenEnemy(e));
        Assert.AreEqual(850.0, e.Hp, 1e-9);
        Assert.AreEqual(16, s.Score - beforeScore);
        var immune = s.SpawnEnemyAt("silencer", 3, 5.0, 1000);
        Assert.IsFalse(s.WeakenEnemy(immune));
    }

    [Test]
    public void SaveRoundTripPreservesRewindCharmPhaseAndImmuneReality()
    {
        var s = ThirdBoard();
        Assert.IsTrue(s.TryDeploy("space_accumulator", 0, 0));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 0, 1));
        Assert.IsTrue(s.TryDeploy("gravity_controller", 0, 2));
        Assert.IsTrue(s.TryDeploy("curvature_amp", 0, 3));
        Assert.IsTrue(s.TryDeploy("chrono_anchor", 3, 0));
        var chrono = s.UnitAtCell(3, 0);
        chrono.RewindCharmSpent = true; chrono.CharmPhase = 4.5; chrono.CharmHealTime = 2.25;
        chrono.PhaseTimer = 4.5; chrono.ImmuneReality = true;
        string slot = "canonical-test-charm";
        try
        {
            CanonicalSaveSystem.Save(s, slot);
            var loaded = CanonicalSaveSystem.Load(slot);
            Assert.IsNotNull(loaded);
            var c = loaded.UnitAtCell(3, 0);
            Assert.IsNotNull(c);
            Assert.IsTrue(c.RewindCharm);
            Assert.IsTrue(c.RewindCharmSpent);
            Assert.AreEqual(4.5, c.CharmPhase, 1e-9);
            Assert.AreEqual(2.25, c.CharmHealTime, 1e-9);
            Assert.AreEqual(4.5, c.PhaseTimer, 1e-9);
            Assert.IsTrue(c.ImmuneReality);
        }
        finally { CanonicalSaveSystem.Clear(slot); }
    }

    [Test]
    public void ImmuneRealityUnitStillCountsForHumanPinnedBonus()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 0));
        var u = s.UnitAtCell(3, 0);
        u.ImmuneReality = true;
        u.BaseImmuneReality = true;
        u.Cooldown = 0;
        var e = s.SpawnEnemyAt("crawler", 3, 0.55, 1000);
        e.Speed = 0;
        for (int i = 0; i < 20; i++) s.Update(0.05);
        Assert.AreEqual(959.5, e.Hp, 1e-9);
    }

    [Test]
    public void LongBlockedEnemyGainsHungerDamageRamp()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 0));
        var u = s.UnitAtCell(3, 0);
        var e = s.SpawnEnemyAt("crawler", 3, 0.4, 1000);
        e.Speed = 0; e.Damage = 100; e.Interval = 1; e.AttackCooldown = 0;
        s.Update(0.05);
        Assert.AreEqual(u.MaxHp - 100, u.Hp, 1e-9);
        Assert.Greater(e.BlockedTime, 0.0);
        e.BlockedTime = 13;
        e.AttackCooldown = 0;
        double before = u.Hp;
        s.Update(0.05);
        Assert.AreEqual(before - 109.45, u.Hp, 1e-9);
    }

    [Test]
    public void ConflictingMixedTechMegastructuresBleedDurability()
    {
        var s = new CanonicalSimulation("chaos", 77u);
        s.Energy = 2000000;
        string[] ids = { "chaos_infinite_energy", "chaos_singularity_device", "chaos_curvature_collector" };
        for (int i = 0; i < ids.Length; i++)
        {
            var def = GameData.Card(ids[i]);
            s.Units.Add(new CanonicalUnit
            {
                Id = 1000 + i, CardId = ids[i], Def = def, Ability = def.Ability,
                Row = 1 + i, Col = 1, Size = 1, Hp = def.Hp, MaxHp = def.Hp, Cooldown = 999
            });
        }
        s.Update(0.05);
        foreach (var u in s.Units) Assert.Less(u.Hp, u.MaxHp - 4.5);
        s.Units[1].Hp = 0; s.Units[2].Hp = 0;
        s.Update(0.05);
        double hp = s.Units[0].Hp;
        s.Update(0.05);
        Assert.GreaterOrEqual(s.Units[0].Hp, hp);
    }

    [Test]
    public void ShieldmanGrantsShieldToAllyButNotSelf()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_accel", 4, 3));
        Assert.IsTrue(s.TryDeploy("ark_amp", 5, 1));
        Assert.IsTrue(s.TryDeploy("ark_guard", 3, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 1, 0));
        Assert.IsTrue(s.TryDeploy("ark_shieldman", 1, 1));
        var ally = s.UnitAtCell(1, 0);
        var shieldman = s.UnitAtCell(1, 1);
        shieldman.ShieldHp = 500;
        shieldman.LastShieldDamageAt = s.Time;
        shieldman.Cooldown = 0;
        double allyBefore = ally.ShieldHp;
        s.Update(0.05);
        Assert.AreEqual(500.0, shieldman.ShieldHp, 1e-9);
        Assert.Greater(ally.ShieldHp, allyBefore);
    }

    [Test]
    public void ShieldmanPerSourceGrantCapsAtTenTimesDamage()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_accel", 4, 3));
        Assert.IsTrue(s.TryDeploy("ark_amp", 5, 1));
        Assert.IsTrue(s.TryDeploy("ark_guard", 3, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 1, 0));
        Assert.IsTrue(s.TryDeploy("ark_shieldman", 1, 1));
        var ally = s.UnitAtCell(1, 0);
        var shieldman = s.UnitAtCell(1, 1);
        for (int i = 0; i < 10; i++) { shieldman.Cooldown = 0; s.Update(0.05); }
        Assert.AreEqual(4500.0, ally.ShieldSources[shieldman.Id], 1e-9);
        ally.ShieldHp = 1000;
        shieldman.Cooldown = 0;
        s.Update(0.05);
        Assert.AreEqual(1000.0, ally.ShieldHp, 1e-9);
    }

    [Test]
    public void SaveRoundTripPreservesShieldSourceLedger()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_accel", 4, 3));
        Assert.IsTrue(s.TryDeploy("ark_amp", 5, 1));
        Assert.IsTrue(s.TryDeploy("ark_guard", 3, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 1, 0));
        Assert.IsTrue(s.TryDeploy("ark_shieldman", 1, 1));
        var ally = s.UnitAtCell(1, 0);
        var shieldman = s.UnitAtCell(1, 1);
        shieldman.Cooldown = 0;
        s.Update(0.05);
        double given = ally.ShieldSources[shieldman.Id];
        Assert.Greater(given, 0.0);
        string slot = "canonical-test-shield-ledger";
        try
        {
            CanonicalSaveSystem.Save(s, slot);
            var loaded = CanonicalSaveSystem.Load(slot);
            Assert.IsNotNull(loaded);
            var loadedAlly = loaded.UnitAtCell(1, 0);
            Assert.IsNotNull(loadedAlly);
            Assert.AreEqual(given, loadedAlly.ShieldSources[shieldman.Id], 1e-9);
        }
        finally { CanonicalSaveSystem.Clear(slot); }
    }

    [Test]
    public void GravityControllerAcceleratesEnemyColumnAndRowTowardItsCenter()
    {
        var s = ThirdBoard();
        Assert.IsTrue(s.TryDeploy("space_accumulator", 0, 0));
        Assert.IsTrue(s.TryDeploy("protocol_tower", 0, 1));
        Assert.IsTrue(s.TryDeploy("gravity_controller", 0, 2));
        var e = s.SpawnEnemyAt("crawler", 2, 4.0, 1000);
        e.Speed = 0;
        s.Update(0.05);
        Assert.Less(e.PosRow, 2.0);
        Assert.Less(e.ColF, 4.0);
        Assert.Less(e.DriftRow, 0.0);
        Assert.Less(e.DriftCol, 0.0);
    }

    [Test]
    public void UnitTargetingUsesCellColumnNotHalfCellAnchor()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 0));
        var u = s.UnitAtCell(3, 0);
        var e = s.SpawnEnemyAt("crawler", 3, 0.1, 1000);
        e.Speed = 0;
        u.Cooldown = 0;
        for (int i = 0; i < 4; i++) s.Update(0.05);
        Assert.Less(e.Hp, 1000.0);
    }

    [Test]
    public void UnitMoveVisualPathFollowsCellCorners()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 0));
        var u = s.UnitAtCell(3, 0);
        Assert.IsTrue(s.OrderUnitMove(u.Id, 5, 2));
        Assert.AreEqual(3, u.MovePath[0].Row, 1e-9);
        Assert.AreEqual(0, u.MovePath[0].Col, 1e-9);
        var end = u.MovePath[u.MovePath.Count - 1];
        Assert.AreEqual(5, end.Row, 1e-9);
        Assert.AreEqual(2, end.Col, 1e-9);
        Assert.GreaterOrEqual(u.MovePath.Count, 4);
        Assert.IsTrue(u.MovePath.Any(p => Math.Abs(p.Row - (Math.Floor(p.Row) + .5)) < 1e-9
            || Math.Abs(p.Col - (Math.Floor(p.Col) + .5)) < 1e-9));
        var mid = CanonicalSimulation.MoveVisualPoint(u, .5);
        Assert.IsTrue(Math.Abs(mid.Row - 4) > 1e-6 || Math.Abs(mid.Col - 1) > 1e-6);
    }

    [Test]
    public void MidWalkDestinationClaimReroutesToNearestFreeCell()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 0));
        var unit = s.UnitAtCell(3, 0);
        Assert.IsTrue(s.OrderUnitMove(unit.Id, 3, 2));
        var slot = s.Cards.First(c => c.DefId == "ark_infantry");
        slot.Cooldown = 0;
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 2));
        s.Update(0.05);
        var end = unit.MovePath[unit.MovePath.Count - 1];
        Assert.AreEqual(1, end.Col, 1e-9);
        Assert.AreEqual(3, end.Row, 1e-9);
        Assert.Greater(Math.Abs(unit.MovePath[0].Row - 3.0) + Math.Abs(unit.MovePath[0].Col), 1e-6);
        for (int i = 0; i < 50; i++) s.Update(0.05);
        Assert.AreEqual(3, unit.Row);
        Assert.AreEqual(1, unit.Col);
    }

    [Test]
    public void SandboxCreatesNeutralFiveByFiveArenaWithTheObservedUnit()
    {
        var sb = CanonicalSimulation.CreateSandbox("multi_shooter");
        Assert.IsTrue(sb.IsSandbox);
        Assert.AreEqual(5, sb.Rows);
        Assert.AreEqual(5, sb.Cols);
        Assert.IsNotNull(sb.SandboxUnit);
        Assert.AreSame(sb.SandboxUnit, sb.UnitAtCell(2, 2));
        Assert.AreEqual(0, sb.PrionTotal);
        foreach (var cell in sb.Cells) Assert.AreEqual(WebTerrain.Undefined, cell.Terrain);
        Assert.Throws<ArgumentException>(() => CanonicalSimulation.CreateSandbox("ark_barrage"));
    }

    [Test]
    public void SandboxStepsRealCombatWithoutCampaignSystems()
    {
        var sb = CanonicalSimulation.CreateSandbox("ark_infantry");
        var e = sb.SpawnEnemyAt("crawler", 2, 4.0, 1000);
        e.Speed = 0;
        for (int i = 0; i < 60; i++) sb.StepSandbox(0.05);
        Assert.AreEqual(60, sb.SandboxTicks);
        Assert.Less(e.Hp, 1000.0);
        Assert.Greater(sb.SandboxDamageDealt, 0.0);
        Assert.AreEqual(0, sb.WaveIndex);
        Assert.AreEqual(1e6, sb.Core, 1e-9);
    }

    [Test]
    public void SandboxArenaSpawnsWebFiveEnemyLayout()
    {
        var sb = CanonicalSimulation.CreateSandbox("sprout");
        var enemies = sb.SpawnSandboxArenaEnemies();
        Assert.AreEqual(5, enemies.Count);
        string[] expected = { "biter", "blightlord", "crawler", "wallbreaker", "silencer" };
        for (int i = 0; i < expected.Length; i++)
        {
            Assert.AreEqual(expected[i], enemies[i].TypeId);
            Assert.AreEqual(i, enemies[i].Row);
            Assert.AreEqual(4.0, enemies[i].ColF, 1e-9);
        }
        Assert.AreEqual(5, sb.Enemies.Count);
    }

    [Test]
    public void InfiniteEnergyFillPolicyWinsAllTenWavesByRealCombat()
    {
        var s = new CanonicalSimulation("plant", 123u);
        s.Energy = 1e9;
        s.GrowRoots(3, 3, 40);
        bool Place(string id, int r, int c)
        {
            var slot = s.Cards.First(x => x.DefId == id);
            slot.Cooldown = 0;
            return s.TryDeploy(id, r, c);
        }
        Place("sym_amp", 0, 0); Place("sym_converter", 0, 1); Place("sym_rooter", 0, 2); Place("sym_core", 2, 0);
        for (int r = 0; r < s.Rows; r++) if (s.UnitAtCell(r, 6) == null) Place("wood_wall", r, 6);
        for (int r = 0; r < s.Rows; r++) for (int c = 0; c < 7; c++)
            if (s.UnitAtCell(r, c) == null) Place("multi_shooter", r, c);
        int guard = 0, filledRows = s.Rows;
        while (s.Phase != SimPhase.Won && s.Phase != SimPhase.Lost && guard < 120000)
        {
            s.Update(0.05); guard++;
            if (s.Phase == SimPhase.Prep && s.Rows > filledRows)
            {
                for (int r = 0; r < s.Rows; r++) for (int c = 0; c < 7; c++)
                    if (s.UnitAtCell(r, c) == null) Place("multi_shooter", r, c);
                filledRows = s.Rows;
            }
        }
        Assert.AreEqual(SimPhase.Won, s.Phase);
        Assert.AreEqual(10, s.ClearedWave);
        Assert.AreEqual(525, s.StatKills);
        Assert.AreEqual(0, s.StatLeaks);
        Assert.AreEqual(220.0, s.Core, 1e-9);
        Assert.AreEqual(11, s.Rows);
        Assert.AreEqual(78, s.Units.Count);
        Assert.Less(guard, 7000);
    }

    [Test]
    public void SaveRoundTripContinuesAnInFlightCornerPathMove()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 0));
        var u = s.UnitAtCell(3, 0);
        int id = u.Id;
        Assert.IsTrue(s.OrderUnitMove(id, 3, 2));
        for (int i = 0; i < 10; i++) s.Update(0.05);
        string slot = "canonical-test-inflight-move";
        try
        {
            CanonicalSaveSystem.Save(s, slot);
            var loaded = CanonicalSaveSystem.Load(slot);
            Assert.IsNotNull(loaded);
            var lu = loaded.Units.First(x => x.Id == id);
            Assert.AreEqual(u.MovePath.Count, lu.MovePath.Count);
            Assert.AreEqual(u.MoveDuration, lu.MoveDuration, 1e-9);
            Assert.AreEqual(u.MovePath[0].Row, lu.MovePath[0].Row, 1e-9);
            Assert.AreEqual(u.MovePath[0].Col, lu.MovePath[0].Col, 1e-9);
            for (int i = 0; i < 80; i++) loaded.Update(0.05);
            Assert.AreEqual(3, lu.Row);
            Assert.AreEqual(2, lu.Col);
            Assert.AreEqual(0.0, lu.MoveDuration, 1e-9);
        }
        finally { CanonicalSaveSystem.Clear(slot); }
    }

    [Test]
    public void IdleUnitAttackCooldownClampsAtZero()
    {
        var s = HumanBoard();
        Assert.IsTrue(s.TryDeploy("ark_oil", 2, 2));
        Assert.IsTrue(s.TryDeploy("ark_infantry", 3, 0));
        var u = s.UnitAtCell(3, 0);
        for (int i = 0; i < 20; i++) s.Update(0.05);
        Assert.AreEqual(0.0, u.Cooldown, 1e-9);
    }
}
