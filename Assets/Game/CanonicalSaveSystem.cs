using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using GeneGearSim;
using GeneGearSim.Canonical;

[Serializable]
public sealed class SaveCardSlot
{
    public string id;
    public double cooldown;
}

[Serializable]
public sealed class SaveWebCell
{
    public int terrain;
    public bool prion;
    public double phase;
    public double blockUntil;
    public string vineOwner;
    public double vineSlow;
    public double vineRegen;
}

[Serializable]
public sealed class SaveUnit
{
    public int id, row, col, size;
    public string cardId, modG, modM;
    public double hp, maxHp, damage, interval, range, stability, shield;
    public double lastDamagedAt, cooldown, vineCooldown, abilityTimer, bonusCooldown;
    public double suppressTimer, upgradeSuppressTimer, regen, vineSpring;
    public int level, synergyLevel;
    public double shieldHp, shieldMax, shieldAuraMax, lastShieldDamageAt;
    public bool obsHigh, obsSpace, obsScatter, energyActive;
    public bool immuneReality, baseImmuneReality;
    public double phaseTimer, highDecayTimer, empActivationTimer, hasteTimer, hasteBonus;
    public bool rewindCharm, rewindCharmSpent;
    public double charmPhase, charmHealTime;
    public double curveDrain;
    public double moveStartTime, moveDuration;
    public int moveFromRow, moveFromCol;
    public List<SaveShieldSource> shieldSources = new List<SaveShieldSource>();
    public List<MovePoint> movePath = new List<MovePoint>();
}

[Serializable]
public sealed class SaveShieldSource
{
    public int sourceId;
    public double given;
}

[Serializable]
public sealed class SaveEnemyHistory
{
    public double t, colF;
    public int row;
}

[Serializable]
public sealed class SaveEnemy
{
    public int id, row;
    public bool hasPosRow;
    public double posRow, driftRow, driftCol;
    public string typeId;
    public double colF, hp, maxHp, speed, damage, interval, attackCooldown, coreDmg;
    public bool elite, leaked, deathProcessed, forgedBirth;
    public double eatLeft;
    public int eatTargetId, executeTargetId;
    public List<string> inherited = new List<string>();
    public List<string> forgedMods = new List<string>();
    public double rotTimer, psychicTimer, executeTimer, executeLock;
    public double jamTimer, forgeTimer, regen, rotOnDeath, vineAttackTimer;
    public double slowTimer, slowFactor, damageDebuffTimer, damageDebuff, stunTimer;
    public double blockedTime;
    public double weakenTimer;
    public bool weakenHpApplied;
    public string weakenedBy;
    public double markTimer, markAmount, historyTimer;
    public List<SaveEnemyHistory> history = new List<SaveEnemyHistory>();
}

[Serializable]
public sealed class SaveProjectile
{
    public int id, row, sourceUnitId;
    public double rowF, col, dirRow, dirCol, traveled, maxTravel, damage;
    public string sourceCard;
}

[Serializable]
public sealed class SaveMote
{
    public int id, row;
    public double colF, life, maxLife, phase, value;
}

[Serializable]
public sealed class SavePendingShot
{
    public int unitId, targetId;
    public double delay, damage;
}

[Serializable]
public sealed class SaveAcidCell
{
    public int row, col;
    public double expiresAt, dps;
}

[Serializable]
public sealed class SaveCorpse
{
    public int id, row, col;
    public string name;
    public double life, maxLife;
    public List<string> mods = new List<string>();
}

[Serializable]
public sealed class SaveGravityLens
{
    public int row, col;
    public double expiresAt, nextTick;
}

[Serializable]
public sealed class SaveObservationField
{
    public int row, col, radius;
    public double expiresAt;
    public List<int> cells = new List<int>();
}

[Serializable]
public sealed class SaveGraveyard
{
    public string cardId;
    public int row, col;
}

[Serializable]
public sealed class SaveSpawnEntry
{
    public string type;
    public int row;
    public bool elite;
}

[Serializable]
public sealed class CanonicalSaveData
{
    public int version = 1;
    public string factionId;
    public long rngState;
    public int rows, cols;
    public int phase;
    public double time, prepRemaining, prepDuration, energy, core, coreMax, waveHpMul, waveDmgMul;
    public int waveIndex, clearedWave, prionTotal, solarChain, nextEntityId;
    public double prionTimer, solarLastAt;
    public double moteTimer;
    public long moteRngState;
    public bool energyBrownout;
    public int warehouseCap, benchesCap;
    public int statKills, statElites, statInherited, statModsInstalled, statPartsCollected;
    public int statLeaks, statPrionsCleared, statVinesPurged, statWavesCleared;
    public int statEnergyCollected;
    public int statWeakened;
    public List<string> warehouse = new List<string>();
    public List<SaveCardSlot> cards = new List<SaveCardSlot>();
    public List<SaveWebCell> cells = new List<SaveWebCell>();
    public List<SaveUnit> units = new List<SaveUnit>();
    public List<SaveUnit> bench = new List<SaveUnit>();
    public List<SaveEnemy> enemies = new List<SaveEnemy>();
    public List<SaveProjectile> projectiles = new List<SaveProjectile>();
    public List<SaveMote> motes = new List<SaveMote>();
    public List<SavePendingShot> pendingShots = new List<SavePendingShot>();
    public List<SaveAcidCell> acidCells = new List<SaveAcidCell>();
    public List<SaveCorpse> corpses = new List<SaveCorpse>();
    public List<SaveGravityLens> gravityLenses = new List<SaveGravityLens>();
    public List<SaveObservationField> activationFields = new List<SaveObservationField>();
    public List<SaveObservationField> shockFields = new List<SaveObservationField>();
    public List<SaveGraveyard> graveyard = new List<SaveGraveyard>();
    public List<SaveSpawnEntry> spawnQueue = new List<SaveSpawnEntry>();
    public List<int> spawnBatches = new List<int>();
    public List<int> spawnPulseIds = new List<int>();
    public int spawnPulseSize, spawnDone, spawnTotal;
    public double spawnTimer, spawnPulseWait;
}

public static class CanonicalSaveSystem
{
    public const string DefaultSlot = "slot1";
    private const int Version = 1;

    private static string SavePath(string slot)
    {
        string safe = string.IsNullOrEmpty(slot) ? DefaultSlot : slot.Replace('/', '_').Replace('\\', '_');
        return Path.Combine(Application.persistentDataPath, "gglf_canonical_" + safe + ".json");
    }

    public static bool HasSave(string slot = DefaultSlot)
    {
        try { return File.Exists(SavePath(slot)); } catch { return false; }
    }

    public static void Clear(string slot = DefaultSlot)
    {
        try { if (File.Exists(SavePath(slot))) File.Delete(SavePath(slot)); } catch { }
    }

    public static void Save(CanonicalSimulation s, string slot = DefaultSlot)
    {
        if (s == null) return;
        var d = Capture(s);
        string path = SavePath(slot);
        string directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory)) Directory.CreateDirectory(directory);
        string temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonUtility.ToJson(d));
        if (File.Exists(path)) File.Delete(path);
        File.Move(temporary, path);
    }

    public static CanonicalSimulation Load(string slot = DefaultSlot)
    {
        try
        {
            string path = SavePath(slot);
            if (!File.Exists(path)) return null;
            var d = JsonUtility.FromJson<CanonicalSaveData>(File.ReadAllText(path));
            if (d == null || d.version != Version || string.IsNullOrEmpty(d.factionId)) return null;
            return Restore(d);
        }
        catch { return null; }
    }

    private static CanonicalSaveData Capture(CanonicalSimulation s)
    {
        var d = new CanonicalSaveData
        {
            factionId = s.FactionId, rngState = s.RngState, rows = s.Rows, cols = s.Cols,
            phase = (int)s.Phase, time = s.Time, prepRemaining = s.PrepRemaining,
            prepDuration = s.PrepDuration, energy = s.Energy, core = s.Core, coreMax = s.CoreMax,
            waveHpMul = s.WaveHpMul, waveDmgMul = s.WaveDmgMul, waveIndex = s.WaveIndex,
            clearedWave = s.ClearedWave, prionTotal = s.PrionTotal, solarChain = s.SolarChain,
            nextEntityId = s.NextEntityId, prionTimer = s.PrionTimer, solarLastAt = s.SolarLastAt,
            energyBrownout = s.EnergyBrownout, warehouseCap = s.WarehouseCap, benchesCap = s.BenchCap,
            moteTimer = s.MoteTimer, moteRngState = s.MoteRngState,
            spawnPulseSize = s.SpawnPulseSize, spawnDone = s.SpawnDone, spawnTotal = s.SpawnTotal,
            spawnTimer = s.SpawnTimer, spawnPulseWait = s.SpawnPulseWait
            , statKills = s.StatKills, statElites = s.StatElites, statInherited = s.StatInherited,
            statModsInstalled = s.StatModsInstalled, statPartsCollected = s.StatPartsCollected,
            statLeaks = s.StatLeaks, statPrionsCleared = s.StatPrionsCleared,
            statVinesPurged = s.StatVinesPurged, statWavesCleared = s.StatWavesCleared
            , statEnergyCollected = s.StatEnergyCollected
            , statWeakened = s.StatWeakened
        };
        d.warehouse.AddRange(s.Warehouse);
        d.spawnBatches.AddRange(s.SpawnBatches);
        d.spawnPulseIds.AddRange(s.SpawnPulseIds);
        foreach (var c in s.Cards) d.cards.Add(new SaveCardSlot { id = c.DefId, cooldown = c.Cooldown });
        foreach (var m in s.Motes)
            d.motes.Add(new SaveMote { id = m.Id, row = m.Row, colF = m.ColF, life = m.Life,
                maxLife = m.MaxLife, phase = m.Phase, value = m.Value });
        for (int r = 0; r < s.Rows; r++)
            for (int c = 0; c < s.Cols; c++)
            {
                var cell = s.Cells[r, c];
                d.cells.Add(new SaveWebCell
                {
                    terrain = (int)cell.Terrain, prion = cell.Prion, phase = cell.Phase,
                    blockUntil = cell.PrionBlockUntil, vineOwner = cell.VineOwner,
                    vineSlow = cell.VineSlow, vineRegen = cell.VineRegen
                });
            }
        foreach (var u in s.Units) d.units.Add(CaptureUnit(u));
        foreach (var u in s.Bench) d.bench.Add(CaptureUnit(u));
        foreach (var e in s.Enemies)
        {
            var se = new SaveEnemy
            {
                id = e.Id, row = e.Row, hasPosRow = true, posRow = e.PosRow, driftRow = e.DriftRow, driftCol = e.DriftCol,
                typeId = e.TypeId, colF = e.ColF, hp = e.Hp, maxHp = e.MaxHp,
                speed = e.Speed, damage = e.Damage, interval = e.Interval, attackCooldown = e.AttackCooldown,
                coreDmg = e.CoreDmg, elite = e.Elite, leaked = e.Leaked, deathProcessed = e.DeathProcessed,
                forgedBirth = e.ForgedBirth, eatLeft = e.EatLeft,
                eatTargetId = e.EatTarget != null ? e.EatTarget.Id : 0,
                executeTargetId = e.ExecuteTarget != null ? e.ExecuteTarget.Id : 0,
                rotTimer = e.RotTimer, psychicTimer = e.PsychicTimer, executeTimer = e.ExecuteTimer,
                executeLock = e.ExecuteLock, jamTimer = e.JamTimer, forgeTimer = e.ForgeTimer,
                regen = e.Regen, rotOnDeath = e.RotOnDeath, vineAttackTimer = e.VineAttackTimer,
                slowTimer = e.SlowTimer, slowFactor = e.SlowFactor, damageDebuffTimer = e.DamageDebuffTimer,
                damageDebuff = e.DamageDebuff, stunTimer = e.StunTimer, markTimer = e.MarkTimer,
                blockedTime = e.BlockedTime, markAmount = e.MarkAmount, historyTimer = e.HistoryTimer
                , weakenTimer = e.WeakenTimer, weakenHpApplied = e.WeakenHpApplied, weakenedBy = e.WeakenedBy
            };
            se.inherited.AddRange(e.Inherited);
            se.forgedMods.AddRange(e.ForgedMods);
            foreach (var h in e.History) se.history.Add(new SaveEnemyHistory { t = h.T, row = h.Row, colF = h.ColF });
            d.enemies.Add(se);
        }
        foreach (var p in s.Projectiles)
            d.projectiles.Add(new SaveProjectile
            {
                id = p.Id, row = p.Row, rowF = p.RowF, col = p.Col, dirRow = p.DirRow, dirCol = p.DirCol,
                traveled = p.Traveled, maxTravel = p.MaxTravel, damage = p.Damage,
                sourceCard = p.SourceCard, sourceUnitId = p.SourceUnitId
            });
        foreach (var p in s.PendingShots)
            d.pendingShots.Add(new SavePendingShot
            {
                unitId = p.Unit != null ? p.Unit.Id : 0, targetId = p.Target != null ? p.Target.Id : 0,
                delay = p.Delay, damage = p.Damage
            });
        foreach (var a in s.AcidCells)
            d.acidCells.Add(new SaveAcidCell { row = a.Row, col = a.Col, expiresAt = a.ExpiresAt, dps = a.Dps });
        foreach (var c in s.Corpses)
        {
            var sc = new SaveCorpse { id = c.Id, row = c.Row, col = c.Col, name = c.Name, life = c.Life, maxLife = c.MaxLife };
            sc.mods.AddRange(c.Mods);
            d.corpses.Add(sc);
        }
        foreach (var g in s.GravityLensFields)
            d.gravityLenses.Add(new SaveGravityLens { row = g.Row, col = g.Col, expiresAt = g.ExpiresAt, nextTick = g.NextTick });
        foreach (var a in s.ObserverActivationFields)
            d.activationFields.Add(new SaveObservationField { row = a.Row, col = a.Col, expiresAt = a.ExpiresAt });
        foreach (var f in s.ShockFields)
        {
            var savedField = new SaveObservationField { row = f.Row, col = f.Col, radius = f.Radius, expiresAt = f.ExpiresAt };
            savedField.cells.AddRange(f.CellKeys);
            d.shockFields.Add(savedField);
        }
        foreach (var g in s.Graveyard) d.graveyard.Add(new SaveGraveyard { cardId = g.CardId, row = g.Row, col = g.Col });
        foreach (var q in s.SpawnQueue)
            d.spawnQueue.Add(new SaveSpawnEntry { type = q.Type, row = q.Row, elite = q.Elite });
        return d;
    }

    private static SaveUnit CaptureUnit(CanonicalUnit u)
    {
        return new SaveUnit
        {
            id = u.Id, row = u.Row, col = u.Col, size = u.Size, cardId = u.CardId,
            modG = u.ModG, modM = u.ModM, hp = u.Hp, maxHp = u.MaxHp, damage = u.Damage,
            interval = u.Interval, range = u.Range, stability = u.Stability, shield = u.Shield,
            lastDamagedAt = u.LastDamagedAt, cooldown = u.Cooldown, vineCooldown = u.VineCooldown,
            abilityTimer = u.AbilityTimer, bonusCooldown = u.BonusCooldown, suppressTimer = u.SuppressTimer,
            upgradeSuppressTimer = u.UpgradeSuppressTimer,
            regen = u.Regen, vineSpring = u.VineSpring, level = u.Level, synergyLevel = u.SynergyLevel,
            shieldHp = u.ShieldHp, shieldMax = u.ShieldMax, shieldAuraMax = u.ShieldAuraMax,
            lastShieldDamageAt = u.LastShieldDamageAt, obsHigh = u.ObsHigh, obsSpace = u.ObsSpace,
            obsScatter = u.ObsScatter, phaseTimer = u.PhaseTimer, highDecayTimer = u.HighDecayTimer,
            empActivationTimer = u.EmpActivationTimer, hasteTimer = u.HasteTimer, hasteBonus = u.HasteBonus,
            energyActive = u.EnergyActive, curveDrain = u.CurveDrain
            , immuneReality = u.ImmuneReality, baseImmuneReality = u.BaseImmuneReality
            , rewindCharm = u.RewindCharm, rewindCharmSpent = u.RewindCharmSpent,
            charmPhase = u.CharmPhase, charmHealTime = u.CharmHealTime
            , moveStartTime = u.MoveStartTime, moveDuration = u.MoveDuration,
            moveFromRow = u.MoveFromRow, moveFromCol = u.MoveFromCol
            , shieldSources = CaptureShieldSources(u)
            , movePath = new List<MovePoint>(u.MovePath)
        };
    }

    private static List<SaveShieldSource> CaptureShieldSources(CanonicalUnit u)
    {
        var list = new List<SaveShieldSource>();
        foreach (var pair in u.ShieldSources)
            list.Add(new SaveShieldSource { sourceId = pair.Key, given = pair.Value });
        return list;
    }

    private static CanonicalUnit RestoreUnit(SaveUnit d)
    {
        var def = GameData.Card(d.cardId);
        if (def == null) return null;
        var unit = new CanonicalUnit
        {
            Id = d.id, CardId = d.cardId, Def = def, Ability = def.Ability, Row = d.row, Col = d.col,
            Size = d.size, Hp = d.hp, MaxHp = d.maxHp, Damage = d.damage, Interval = d.interval,
            Range = d.range, Stability = d.stability, ModG = string.IsNullOrEmpty(d.modG) ? null : d.modG,
            ModM = string.IsNullOrEmpty(d.modM) ? null : d.modM, Shield = d.shield,
            LastDamagedAt = d.lastDamagedAt, Cooldown = d.cooldown, VineCooldown = d.vineCooldown,
            AbilityTimer = d.abilityTimer, BonusCooldown = d.bonusCooldown, SuppressTimer = d.suppressTimer,
            UpgradeSuppressTimer = d.upgradeSuppressTimer,
            Regen = d.regen, VineSpring = d.vineSpring, Level = d.level, SynergyLevel = d.synergyLevel,
            ShieldHp = d.shieldHp, ShieldMax = d.shieldMax, ShieldAuraMax = d.shieldAuraMax,
            LastShieldDamageAt = d.lastShieldDamageAt, ObsHigh = d.obsHigh, ObsSpace = d.obsSpace,
            ObsScatter = d.obsScatter, PhaseTimer = d.phaseTimer, HighDecayTimer = d.highDecayTimer,
            EmpActivationTimer = d.empActivationTimer, HasteTimer = d.hasteTimer, HasteBonus = d.hasteBonus,
            EnergyActive = d.energyActive, CurveDrain = d.curveDrain
            , ImmuneReality = d.immuneReality || def.ImmuneReality, BaseImmuneReality = def.ImmuneReality
            , RewindCharm = d.rewindCharm || (def.RewindCharm && !d.rewindCharmSpent), RewindCharmSpent = d.rewindCharmSpent,
            CharmPhase = d.charmPhase, CharmHealTime = d.charmHealTime
            , MoveStartTime = d.moveStartTime, MoveDuration = d.moveDuration,
            MoveFromRow = d.moveFromRow, MoveFromCol = d.moveFromCol
        };
        if (d.shieldSources != null)
            foreach (var source in d.shieldSources)
                unit.ShieldSources[source.sourceId] = source.given;
        if (d.movePath != null) unit.MovePath = new List<MovePoint>(d.movePath);
        return unit;
    }

    private static CanonicalSimulation Restore(CanonicalSaveData d)
    {
        if (d.rows <= 0 || d.cols <= 0 || d.cells.Count < d.rows * d.cols) return null;
        var s = new CanonicalSimulation(d.factionId, unchecked((uint)d.rngState), d.rows);
        s.Rows = d.rows; s.Cols = d.cols; s.Phase = (SimPhase)d.phase; s.Time = d.time;
        s.PrepRemaining = d.prepRemaining; s.PrepDuration = d.prepDuration; s.Energy = d.energy;
        s.Core = d.core; s.CoreMax = d.coreMax; s.WaveHpMul = d.waveHpMul; s.WaveDmgMul = d.waveDmgMul;
        s.WaveIndex = d.waveIndex; s.ClearedWave = d.clearedWave; s.PrionTotal = d.prionTotal;
        s.SolarChain = d.solarChain; s.SolarLastAt = d.solarLastAt; s.EnergyBrownout = d.energyBrownout;
        s.PrionTimer = d.prionTimer; s.WarehouseCap = d.warehouseCap; s.BenchCap = d.benchesCap;
        s.MoteTimer = d.moteTimer; s.MoteRngState = unchecked((uint)d.moteRngState);
        s.RngState = unchecked((uint)d.rngState); s.NextEntityId = d.nextEntityId;
        s.StatKills = d.statKills; s.StatElites = d.statElites; s.StatInherited = d.statInherited;
        s.StatModsInstalled = d.statModsInstalled; s.StatPartsCollected = d.statPartsCollected;
        s.StatLeaks = d.statLeaks; s.StatPrionsCleared = d.statPrionsCleared;
        s.StatVinesPurged = d.statVinesPurged; s.StatWavesCleared = d.statWavesCleared;
        s.StatEnergyCollected = d.statEnergyCollected;
        s.StatWeakened = d.statWeakened;
        s.Motes.Clear();
        if (d.motes != null)
            foreach (var m in d.motes)
                s.Motes.Add(new CanonicalMote { Id = m.id, Row = m.row, ColF = m.colF, Life = m.life,
                    MaxLife = m.maxLife, Phase = m.phase, Value = m.value });
        s.Warehouse.Clear();
        if (d.warehouse != null) s.Warehouse.AddRange(d.warehouse);
        s.SoundEvents.Clear();
        s.Cards.Clear();
        if (d.cards != null)
            foreach (var c in d.cards)
            {
                var def = GameData.Card(c.id);
                if (def != null) s.Cards.Add(new CardSlot { DefId = c.id, Def = def, Cooldown = c.cooldown });
            }
        s.Cells = new WebCell[d.rows, d.cols];
        for (int r = 0; r < d.rows; r++)
            for (int c = 0; c < d.cols; c++)
            {
                var x = d.cells[r * d.cols + c];
                s.Cells[r, c] = new WebCell
                {
                    Terrain = (WebTerrain)x.terrain, Prion = x.prion, Phase = x.phase,
                    PrionBlockUntil = x.blockUntil,
                    VineOwner = string.IsNullOrEmpty(x.vineOwner) ? null : x.vineOwner,
                    VineSlow = x.vineSlow, VineRegen = x.vineRegen
                };
            }
        s.Units.Clear();
        var unitsById = new Dictionary<int, CanonicalUnit>();
        if (d.units != null)
            foreach (var u in d.units)
            {
                var restored = RestoreUnit(u);
                if (restored != null) { s.Units.Add(restored); unitsById[restored.Id] = restored; }
            }
        s.Bench.Clear();
        if (d.bench != null)
            foreach (var u in d.bench) { var restored = RestoreUnit(u); if (restored != null) s.Bench.Add(restored); }
        s.Enemies.Clear();
        var enemiesById = new Dictionary<int, CanonicalEnemy>();
        if (d.enemies != null)
            foreach (var x in d.enemies)
            {
                var def = GameData.Enemy(x.typeId);
                if (def == null) continue;
                var e = new CanonicalEnemy
                {
                    Id = x.id, TypeId = x.typeId, Def = def, Row = x.row,
                    PosRow = x.hasPosRow ? x.posRow : x.row, DriftRow = x.driftRow, DriftCol = x.driftCol, ColF = x.colF,
                    Hp = x.hp, MaxHp = x.maxHp, Speed = x.speed, Damage = x.damage,
                    Interval = x.interval, AttackCooldown = x.attackCooldown, CoreDmg = x.coreDmg,
                    Elite = x.elite, Leaked = x.leaked, DeathProcessed = x.deathProcessed,
                    ForgedBirth = x.forgedBirth, EatLeft = x.eatLeft, RotTimer = x.rotTimer,
                    PsychicTimer = x.psychicTimer, ExecuteTimer = x.executeTimer, ExecuteLock = x.executeLock,
                    JamTimer = x.jamTimer, ForgeTimer = x.forgeTimer, Regen = x.regen,
                    RotOnDeath = x.rotOnDeath, VineAttackTimer = x.vineAttackTimer,
                    SlowTimer = x.slowTimer, SlowFactor = x.slowFactor,
                    DamageDebuffTimer = x.damageDebuffTimer, DamageDebuff = x.damageDebuff,
                    StunTimer = x.stunTimer, BlockedTime = x.blockedTime,
                    MarkTimer = x.markTimer, MarkAmount = x.markAmount,
                    HistoryTimer = x.historyTimer, WeakenTimer = x.weakenTimer,
                    WeakenHpApplied = x.weakenHpApplied, WeakenedBy = x.weakenedBy
                };
                if (x.inherited != null) e.Inherited.AddRange(x.inherited);
                if (x.forgedMods != null) e.ForgedMods.AddRange(x.forgedMods);
                if (x.history != null)
                    foreach (var h in x.history)
                        e.History.Add(new EnemyHistory { T = h.t, Row = h.row, ColF = h.colF });
                s.Enemies.Add(e); enemiesById[e.Id] = e;
            }
        foreach (var e in s.Enemies)
        {
            var x = d.enemies.Find(q => q.id == e.Id);
            if (x == null) continue;
            if (x.eatTargetId != 0) { CanonicalUnit u; if (unitsById.TryGetValue(x.eatTargetId, out u)) e.EatTarget = u; }
            if (x.executeTargetId != 0) { CanonicalUnit u; if (unitsById.TryGetValue(x.executeTargetId, out u)) e.ExecuteTarget = u; }
        }
        s.Projectiles.Clear();
        if (d.projectiles != null)
            foreach (var p in d.projectiles)
                s.Projectiles.Add(new CanonicalProjectile
                {
                    Id = p.id, Row = p.row, RowF = p.rowF, Col = p.col, DirRow = p.dirRow, DirCol = p.dirCol,
                    Traveled = p.traveled, MaxTravel = p.maxTravel, Damage = p.damage,
                    SourceCard = p.sourceCard ?? "", SourceUnitId = p.sourceUnitId
                });
        s.PendingShots.Clear();
        if (d.pendingShots != null)
            foreach (var p in d.pendingShots)
            {
                CanonicalUnit u; CanonicalEnemy e;
                if (unitsById.TryGetValue(p.unitId, out u) && enemiesById.TryGetValue(p.targetId, out e))
                    s.PendingShots.Add(new PendingShot { Unit = u, Target = e, Delay = p.delay, Damage = p.damage });
            }
        s.AcidCells.Clear();
        if (d.acidCells != null)
            foreach (var a in d.acidCells)
                s.AcidCells.Add(new AcidCell { Row = a.row, Col = a.col, ExpiresAt = a.expiresAt, Dps = a.dps });
        s.Corpses.Clear();
        if (d.corpses != null)
            foreach (var c in d.corpses)
            {
                var corpse = new Corpse { Id = c.id, Row = c.row, Col = c.col, Name = c.name, Life = c.life, MaxLife = c.maxLife };
                if (c.mods != null) corpse.Mods.AddRange(c.mods);
                s.Corpses.Add(corpse);
            }
        s.GravityLensFields.Clear();
        if (d.gravityLenses != null)
            foreach (var g in d.gravityLenses)
                s.GravityLensFields.Add(new GravityLensField { Row = g.row, Col = g.col, ExpiresAt = g.expiresAt, NextTick = g.nextTick });
        s.ObserverActivationFields.Clear();
        if (d.activationFields != null)
            foreach (var a in d.activationFields)
                s.ObserverActivationFields.Add(new ObserverActivationField { Row = a.row, Col = a.col, ExpiresAt = a.expiresAt });
        s.ShockFields.Clear();
        if (d.shockFields != null)
            foreach (var f in d.shockFields)
            {
                var shock = new ShockField { Row = f.row, Col = f.col, Radius = f.radius, ExpiresAt = f.expiresAt };
                if (f.cells != null && f.cells.Count > 0) shock.CellKeys.AddRange(f.cells);
                else
                    for (int dr = -f.radius; dr <= f.radius; dr++)
                        for (int dc = -f.radius; dc <= f.radius; dc++)
                            shock.CellKeys.Add((f.row + dr) * 100 + f.col + dc);
                s.ShockFields.Add(shock);
            }
        s.Graveyard.Clear();
        if (d.graveyard != null)
            foreach (var g in d.graveyard) s.Graveyard.Add(new GraveyardRecord { CardId = g.cardId, Row = g.row, Col = g.col });
        s.SpawnQueue.Clear();
        if (d.spawnQueue != null)
            foreach (var q in d.spawnQueue) s.SpawnQueue.Add(new SpawnEntry { Type = q.type, Row = q.row, Elite = q.elite });
        s.SpawnBatches.Clear();
        if (d.spawnBatches != null) s.SpawnBatches.AddRange(d.spawnBatches);
        s.SpawnPulseIds.Clear();
        if (d.spawnPulseIds != null) s.SpawnPulseIds.AddRange(d.spawnPulseIds);
        s.SpawnPulseSize = d.spawnPulseSize; s.SpawnDone = d.spawnDone; s.SpawnTotal = d.spawnTotal;
        s.SpawnTimer = d.spawnTimer; s.SpawnPulseWait = d.spawnPulseWait;
        s.LastError = "";
        s.RecalculateAfterLoad();
        return s;
    }
}
