using System;
using System.Collections.Generic;

namespace GeneGearSim.Canonical
{
    // S1 native-rule shell. These names intentionally live beside the legacy
    // M1 Simulation so the UI can be migrated without discarding working code.
    public enum SimPhase { Prep, Wave, Won, Lost }
    public enum WebTerrain { Undefined, Root, Space }

    public sealed class WebCell
    {
        public WebTerrain Terrain;
        public bool Prion;
        public double Phase;
        public double PrionBlockUntil;
        public string VineOwner;
        public double VineSlow;
        public double VineRegen;
    }

    public sealed class CardSlot
    {
        public string DefId = "";
        public CardDef Def;
        public double Cooldown;
    }

    [Serializable]
    public struct MovePoint
    {
        public double Row, Col;
        public MovePoint(double row, double col) { Row = row; Col = col; }
    }

    public sealed class CanonicalUnit
    {
        public int Id;
        public string CardId = "";
        public CardDef Def;
        public string Ability = "";
        public int Row, Col, Size = 1;
        public double Hp, MaxHp;
        public double Damage, Interval, Range;
        public double Stability = 100;
        public string ModG, ModM;
        public double Shield;
        public double LastDamagedAt;
        public double Cooldown = 0.35;
        public double VineCooldown;
        public double AbilityTimer;
        public double BonusCooldown;
        public double SuppressTimer;
        public double UpgradeSuppressTimer;
        public double Regen;
        public double VineSpring;
        public int Level;
        public double ShieldHp, ShieldMax, ShieldAuraMax;
        public readonly Dictionary<int, double> ShieldSources = new Dictionary<int, double>();
        public double LastShieldDamageAt;
        public bool ObsHigh, ObsSpace, ObsScatter;
        public double PhaseTimer, HighDecayTimer;
        public bool ImmuneReality, BaseImmuneReality;
        public bool RewindCharm, RewindCharmSpent;
        public double CharmPhase, CharmHealTime;
        public bool CharmBypassed;
        public double EmpActivationTimer;
        public double HasteTimer, HasteBonus;
        public readonly List<RadianceWave> RadWaves = new List<RadianceWave>();
        public double MoveStartTime = -1, MoveDuration;
        public int MoveFromRow, MoveFromCol;
        public List<MovePoint> MovePath = new List<MovePoint>();
        public bool EnergyActive = true;
        public double CurveDrain;
        public int SynergyLevel;
        public bool Alive { get { return Hp > 0; } }
    }

    public sealed class CanonicalEnemy
    {
        public int Id;
        public string TypeId = "";
        public EnemyDef Def;
        public double ColF;
        public int Row;
        public double PosRow, DriftRow, DriftCol;
        public double Hp, MaxHp;
        public double Speed, Damage, Interval, AttackCooldown;
        public double CoreDmg;
        public bool Elite;
        public bool Leaked;
        public bool DeathProcessed;
        public double EatLeft = -1;
        public CanonicalUnit EatTarget;
        public readonly List<string> Inherited = new List<string>();
        public double RotTimer, PsychicTimer, ExecuteTimer, ExecuteLock;
        public double JamTimer, ForgeTimer;
        public CanonicalUnit ExecuteTarget;
        public bool ForgedBirth;
        public double Regen, RotOnDeath;
        public double VineAttackTimer;
        public double SlowTimer, SlowFactor;
        public double DamageDebuffTimer, DamageDebuff;
        public double WeakenTimer;
        public bool WeakenHpApplied;
        public string WeakenedBy;
        public double StunTimer;
        public double BlockedTime;
        public double MarkTimer, MarkAmount;
        public double HistoryTimer;
        public readonly List<EnemyHistory> History = new List<EnemyHistory>();
        public readonly List<string> ForgedMods = new List<string>();
        public bool Alive { get { return Hp > 0 && !Leaked; } }
    }

    public sealed class CanonicalProjectile
    {
        public int Id;
        public int Row;
        public double RowF;
        public double Col;
        public double DirRow, DirCol;
        public double Traveled, MaxTravel;
        public double Damage;
        public string SourceCard = "";
        public int SourceUnitId;
    }

    public sealed class PendingShot
    {
        public CanonicalUnit Unit;
        public CanonicalEnemy Target;
        public double Delay;
        public double Damage;
    }

    public sealed class AcidCell
    {
        public int Row, Col;
        public double ExpiresAt;
        public double Dps;
    }

    public sealed class Corpse
    {
        public int Id;
        public int Row, Col;
        public string Name = "";
        public double Life, MaxLife;
        public readonly List<string> Mods = new List<string>();
    }

    public sealed class GravityLensField
    {
        public int Row, Col;
        public double ExpiresAt, NextTick;
    }

    public sealed class ShockField
    {
        public int Row, Col, Radius;
        public double ExpiresAt;
        public readonly List<int> CellKeys = new List<int>();
    }

    public sealed class GraveyardRecord
    {
        public string CardId = "";
        public int Row, Col;
    }

    public sealed class EnemyHistory
    {
        public double T, ColF;
        public int Row;
    }

    public sealed class RadianceWave
    {
        public double Row, Col, Age, MaxRadius, Duration, TickTimer, Damage;
        public int PrimaryId;
        public bool Done;
        public readonly HashSet<int> Hit = new HashSet<int>();
    }

    public sealed class CanonicalMote
    {
        public int Id, Row;
        public double ColF, Life, MaxLife, Phase, Value;
    }

    public sealed class ObserverActivationField
    {
        public int Row, Col;
        public double ExpiresAt;
    }

    public sealed class SpawnEntry
    {
        public string Type = "";
        public int Row;
        public bool Elite;
    }

    public sealed class DeployVerdict
    {
        public bool Ok;
        public string Reason = "";
        public CardDef Def;
        public double Cost;
        public double Cooldown;
        public List<int[]> Cells = new List<int[]>();
    }

    /// <summary>
    /// First canonical Web-rule slice: the economy/placement/wave shell and
    /// eight plant cards (amp, converter, core, rooter, solar strike, purge,
    /// sprout, wood wall). Other cards are rejected explicitly until ported.
    /// </summary>
    public sealed class CanonicalSimulation
    {
        public const double DefaultStep = 0.05;
        public const double ExciseCost = 18;
        public const double OverloadThreshold = 40;
        private const double SideLeakCol = -0.48;
        private static readonly HashSet<string> Supported = new HashSet<string>
        {
            "sym_amp", "sym_converter", "sym_core", "sym_rooter",
            "solar_strike", "purge_spore", "sprout", "wood_wall",
            "devourer", "multi_shooter", "spore_reclaimer", "weaver",
            "ark_oil", "ark_accel", "ark_amp", "ark_guard", "ark_barrage",
            "ark_heal", "ark_infantry", "ark_wall", "ark_sniper",
            "ark_rad", "ark_shieldman", "arc_scatterer",
            "space_accumulator", "protocol_tower", "curvature_amp", "gravity_controller",
            "emp_beacon", "gravity_lens", "observer", "gravity_well", "chrono_anchor",
            "overclock", "phase_anchor",
            "chaos_infinite_energy", "chaos_singularity_device", "chaos_curvature_collector",
            "chaos_singularity_activation", "chaos_emp_activation"
        };
        private static readonly string[][] EmpShapes =
        {
            new[] { "xox", "ooo", "xox" }, new[] { "xoo", "ooo", "oox" }, new[] { "ooo", "ooo", "ooo" },
            new[] { "xxoxx", "xooox", "xooox", "xooox", "xxoxx" }, new[] { "xxoxx", "xooox", "ooooo", "xooox", "xxoxx" },
            new[] { "xxoox", "xoooo", "ooooo", "oooox", "xooxx" }, new[] { "xooox", "xoooo", "ooooo", "oooox", "xooox" },
            new[] { "xooox", "ooooo", "ooooo", "ooooo", "xooox" }, new[] { "xoooo", "ooooo", "ooooo", "ooooo", "oooox" }
        };

        public readonly string FactionId;
        public readonly FactionDef Faction;
        public readonly bool Endless;
        public int Rows, Cols;
        public WebCell[,] Cells;
        public SimPhase Phase = SimPhase.Prep;
        public double Time;
        public bool IsSandbox;
        public int SandboxTicks;
        public CanonicalUnit SandboxUnit;
        public double SandboxDamageDealt;
        public int WaveIndex;
        public int ClearedWave;
        public double PrepRemaining = 22;
        public double PrepDuration = 22;
        public double Energy;
        public double Core;
        public double CoreMax;
        public double WaveHpMul = 1, WaveDmgMul = 1;
        public readonly List<CardSlot> Cards = new List<CardSlot>();
        public readonly List<CanonicalUnit> Units = new List<CanonicalUnit>();
        public readonly List<CanonicalEnemy> Enemies = new List<CanonicalEnemy>();
        public readonly List<CanonicalProjectile> Projectiles = new List<CanonicalProjectile>();
        public readonly List<PendingShot> PendingShots = new List<PendingShot>();
        public readonly List<AcidCell> AcidCells = new List<AcidCell>();
        public readonly List<Corpse> Corpses = new List<Corpse>();
        public readonly List<CanonicalUnit> Bench = new List<CanonicalUnit>();
        public int BenchCap = 5;
        public readonly List<GravityLensField> GravityLensFields = new List<GravityLensField>();
        public readonly List<ObserverActivationField> ObserverActivationFields = new List<ObserverActivationField>();
        public readonly List<ShockField> ShockFields = new List<ShockField>();
        public readonly List<GraveyardRecord> Graveyard = new List<GraveyardRecord>();
        private double obsBeamClock = 0.25;
        public readonly List<string> Warehouse = new List<string>();
        public readonly List<string> SoundEvents = new List<string>();
        public int WarehouseCap = 30;
        public int SolarChain;
        public double SolarLastAt;
        public bool EnergyBrownout;
        public int PrionTotal;
        public double PrionTimer = 5;
        public readonly List<CanonicalMote> Motes = new List<CanonicalMote>();
        public double MoteTimer = 3.4;
        public uint MoteRngState = 0xA341316Cu;
        public double SpawnTimer;
        public double SpawnPulseWait;
        public int SpawnPulseSize;
        public readonly List<SpawnEntry> SpawnQueue = new List<SpawnEntry>();
        public readonly List<int> SpawnBatches = new List<int>();
        public readonly List<int> SpawnPulseIds = new List<int>();
        private readonly HashSet<int> spawnPulseSet = new HashSet<int>();
        public int SpawnDone;
        public int SpawnTotal;
        public uint RngState;
        public int NextEntityId = 1;
        public string LastError = "";
        public int StatKills, StatElites, StatInherited, StatModsInstalled, StatPartsCollected;
        public int StatLeaks, StatPrionsCleared, StatVinesPurged, StatWavesCleared;
        public int StatEnergyCollected;
        public int StatWeakened;

        public int Score
        {
            get
            {
                double score = StatKills * 12 + StatElites * 60 + StatInherited * 35
                    + StatModsInstalled * 40 + StatPartsCollected * 8 + Core * 3
                    + StatPrionsCleared * 6 + StatVinesPurged * 10 - StatLeaks * 20
                    + StatEnergyCollected * 0.35 + StatWeakened * 8
                    + (Endless ? StatWavesCleared * 90 : 0);
                return Math.Max(0, (int)Math.Round(score));
            }
        }

        public CanonicalSimulation(string factionId, uint seed = 0x1A2B3C4D, int? initialRows = null)
        {
            Faction = GameData.Faction(factionId);
            if (Faction == null) throw new ArgumentException("unknown faction: " + factionId);
            FactionId = factionId;
            Endless = Faction.Endless;
            int size = initialRows ?? (Faction.StartRows > 0 ? (int)Faction.StartRows : 7);
            Rows = Cols = size;
            RngState = seed;
            Cells = CreateBoard(size, FactionId == "plant" || Faction.Endless ? 2 : 0);
            Energy = Faction.StartEnergy;
            Core = Faction.Core;
            CoreMax = Faction.CoreMax;
            foreach (var id in Faction.Cards)
                Cards.Add(new CardSlot { DefId = id, Def = GameData.Card(id) });
        }

        public static bool IsSupported(string cardId)
        {
            return Supported.Contains(cardId);
        }

        private double NextRand()
        {
            unchecked
            {
                RngState += 0x6D2B79F5u;
                uint t = RngState;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                t ^= t >> 14;
                return t / 4294967296.0;
            }
        }

        private double NextMoteRand()
        {
            unchecked
            {
                MoteRngState += 0x6D2B79F5u;
                uint t = MoteRngState;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                t ^= t >> 14;
                return t / 4294967296.0;
            }
        }

        private WebCell[,] CreateBoard(int size, int rootCols)
        {
            var cells = new WebCell[size, size];
            for (int row = 0; row < size; row++)
                for (int col = 0; col < size; col++)
                    cells[row, col] = new WebCell
                    {
                        Terrain = col < rootCols ? WebTerrain.Root : WebTerrain.Undefined,
                        Phase = NextRand() * Math.PI * 2.0
                    };
            return cells;
        }

        public int ActiveWaveId { get { return WaveIndex + 1; } }
        public int TotalWaves { get { return GameData.Waves.Length; } }

        public int ELevel
        {
            get
            {
                if (!FactionHas("human")) return 0;
                int n = 0;
                foreach (var u in Units)
                    if (u.Alive && u.Ability == "ark_amp" && u.EnergyActive) n++;
                return n;
            }
        }

        public bool InfiniteEnergyActive
        {
            get { return ActiveUnitCountWith("chaos_infinite_energy") > 0; }
        }

        private void EmitSound(string name)
        {
            if (SoundEvents.Count < 256) SoundEvents.Add(name);
        }

        public CardSlot Slot(string cardId)
        {
            for (int i = 0; i < Cards.Count; i++)
                if (Cards[i].DefId == cardId) return Cards[i];
            return null;
        }

        public CardDef DefOf(string cardId) { return GameData.Card(cardId); }

        private bool FactionHas(string factionId)
        {
            return FactionId == factionId || FactionId == "chaos";
        }

        public int UnitCount(string cardId)
        {
            int n = 0;
            foreach (var u in Units) if (u.Alive && u.CardId == cardId) n++;
            return n;
        }

        public int ActiveUnitCountWith(string ability)
        {
            int n = 0;
            foreach (var u in Units) if (u.Alive && u.Ability == ability && u.EnergyActive) n++;
            return n;
        }

        public string AvailabilityReason(CardDef def)
        {
            if (def == null) return "卡牌数据损坏";
            if (def.Condition == "sym_core" && UnitCount("sym_core") == 0)
                return "需要先建造【光合聚能器】";
            if (def.Condition == "obs_gravity" && ActiveUnitCountWith("obs_gravity") == 0)
                return "需要先建造【引力控制器】";
            var missing = new List<string>();
            foreach (var req in def.Requires)
                if (UnitCount(req) == 0)
                {
                    var reqDef = GameData.Card(req);
                    missing.Add("【" + (reqDef != null ? reqDef.Name : req) + "】");
                }
            return missing.Count == 0 ? "" : "需要先建造 " + string.Join(" + ", missing);
        }

        public bool IsCardAvailable(string cardId)
        {
            var def = GameData.Card(cardId);
            return def != null && AvailabilityReason(def) == "";
        }

        // JS Math.round is floor(x + 0.5) for non-negative prices.
        private static double JsRound(double value)
        {
            return Math.Floor(value + 0.5);
        }

        public double EffectiveCost(CardDef def)
        {
            if (def == null) return 0;
            if (InfiniteEnergyActive && !def.FixedCost) return 0;
            if (def.FixedCost) return Math.Max(0, def.Cost);
            double mult = 1;
            if (def.Ability != "sym_converter")
            {
                int converters = ActiveUnitCountWith("sym_converter");
                if (converters > 0)
                {
                    double cut = Math.Max(0, Math.Min(1, GameData.Card("sym_converter").CostReduction));
                    mult *= Math.Pow(1 - cut, converters);
                }
            }
            if (def.Ability == "sym_strike" && SolarChain > 0)
                mult *= Math.Pow(def.ComboCostMul > 0 ? def.ComboCostMul : 2, SolarChain);
            return Math.Max(0, JsRound(def.Cost * mult));
        }

        public double EffectiveCooldown(CardDef def)
        {
            if (def == null) return 0;
            if (def.FixedCooldown) return Math.Max(0, def.Cooldown);
            double mult = 1;
            if (def.Ability != "sym_converter")
            {
                int converters = ActiveUnitCountWith("sym_converter");
                if (converters > 0)
                {
                    double cut = Math.Max(0, Math.Min(1, GameData.Card("sym_converter").CooldownReduction));
                    mult *= Math.Pow(1 - cut, converters);
                }
            }
            if (FactionHas("human"))
            {
                int accelerators = ActiveUnitCountWith("ark_accel");
                if (accelerators > 0)
                {
                    double cut = Math.Max(0, Math.Min(1, GameData.Card("ark_accel").CooldownReduction));
                    mult *= Math.Pow(1 - cut, accelerators);
                }
            }
            if (FactionHas("third") && !InfiniteEnergyActive)
            {
                double drain = 0;
                foreach (var u in Units)
                    if (u.Alive && u.Ability == "obs_curvature" && u.EnergyActive)
                        drain += Math.Max(0, Math.Min(u.Def.MaxDrain > 0 ? u.Def.MaxDrain : 16, u.CurveDrain));
                if (drain > 0)
                    mult *= 1 - Math.Min(0.8, drain * (GameData.Card("curvature_amp").CooldownFactor > 0
                        ? GameData.Card("curvature_amp").CooldownFactor : 0.05));
            }
            return Math.Max(0, def.Cooldown * mult);
        }

        public double EnergyPerSecond(bool allConsumers = false)
        {
            if (InfiniteEnergyActive) return 20;
            double rate = 0;
            foreach (var u in Units)
            {
                if (!u.Alive || u.Def == null) continue;
                double unitRate = u.Def.EnergyPerSecond;
                if (u.Ability == "obs_curvature") unitRate = -Math.Max(0, Math.Min(u.Def.MaxDrain > 0 ? u.Def.MaxDrain : 16, u.CurveDrain));
                if (unitRate < 0 && u.Ability != "obs_curvature" && FactionHas("third") && CurvatureCovers(u))
                    unitRate *= GameData.Card("curvature_amp").CostFactor > 0
                        ? GameData.Card("curvature_amp").CostFactor : 0.5;
                if (unitRate == 0) continue;
                if (unitRate < 0 && !allConsumers && !u.EnergyActive) continue;
                rate += unitRate;
            }
            rate += Faction.Regen - PrionTotal * 0.065;
            int amps = 0;
            foreach (var u in Units) if (u.Alive && u.Ability == "sym_amp") amps++;
            if (amps > 0 && Math.Abs(rate) >= 1e-9)
                rate = rate > 0 ? rate * Math.Pow(1.1, amps) : rate * Math.Pow(0.9, amps);
            return rate;
        }

        private bool CurvatureCovers(CanonicalUnit unit)
        {
            foreach (var c in Units)
            {
                if (!c.Alive || c == unit || c.Ability != "obs_curvature" || !c.EnergyActive) continue;
                double radius = c.Def.AuraRadius > 0 ? c.Def.AuraRadius : 2;
                if (Math.Abs(c.Row - unit.Row) <= radius && Math.Abs(c.Col - unit.Col) <= radius) return true;
            }
            return false;
        }

        private double ActiveCurvatureDrain()
        {
            double drain = 0;
            foreach (var u in Units)
                if (u.Alive && u.Ability == "obs_curvature" && u.EnergyActive)
                    drain += Math.Max(0, Math.Min(u.Def.MaxDrain > 0 ? u.Def.MaxDrain : 16, u.CurveDrain));
            return drain;
        }

        public bool SetCurvatureDrain(int unitId, double value)
        {
            foreach (var u in Units)
            {
                if (!u.Alive || u.Id != unitId || u.Ability != "obs_curvature") continue;
                double max = u.Def.MaxDrain > 0 ? u.Def.MaxDrain : 16;
                double next = Math.Round(Math.Max(0, Math.Min(max, value)));
                if (Math.Abs(next - u.CurveDrain) < 1e-9) return false;
                u.CurveDrain = next;
                return true;
            }
            return false;
        }

        private void UpdateEnergySupply(double step)
        {
            var consumers = new List<CanonicalUnit>();
            foreach (var u in Units)
            {
                if (!u.Alive || u.Def == null) continue;
                if (u.Def.EnergyPerSecond < 0 || u.Ability == "obs_curvature") consumers.Add(u);
            }
            if (consumers.Count == 0)
            {
                EnergyBrownout = false;
                return;
            }
            double consumerDrain = 0;
            foreach (var u in consumers)
            {
                double unitRate = u.Ability == "obs_curvature"
                    ? -Math.Max(0, Math.Min(u.Def.MaxDrain > 0 ? u.Def.MaxDrain : 16, u.CurveDrain))
                    : u.Def.EnergyPerSecond;
                consumerDrain += Math.Max(0, -unitRate);
            }
            if (EnergyBrownout)
            {
                foreach (var u in consumers) u.EnergyActive = false;
                if (Energy >= Math.Max(1, consumerDrain))
                {
                    foreach (var u in consumers) u.EnergyActive = true;
                    EnergyBrownout = false;
                }
                return;
            }
            double gross = EnergyPerSecond(true);
            if (gross < 0 && Energy + gross * step < 0)
            {
                foreach (var u in consumers) u.EnergyActive = false;
                EnergyBrownout = true;
            }
        }

        private void UpdateEconomy(double step)
        {
            double comboWindow = GameData.Card("solar_strike").ComboWindow > 0 ? GameData.Card("solar_strike").ComboWindow : 15;
            if (SolarChain > 0 && Time - SolarLastAt > comboWindow) SolarChain = 0;
            if (InfiniteEnergyActive) Energy = 1000000;
            else Energy = Math.Max(0, Energy + EnergyPerSecond() * step);
        }

        private static bool InBounds(int row, int col, int rows, int cols)
        {
            return row >= 0 && row < rows && col >= 0 && col < cols;
        }

        private IEnumerable<int[]> Footprint(int row, int col, int size)
        {
            for (int dr = 0; dr < size; dr++)
                for (int dc = 0; dc < size; dc++)
                    yield return new[] { row + dr, col + dc };
        }

        public CanonicalUnit UnitAtCell(int row, int col)
        {
            foreach (var u in Units)
            {
                if (!u.Alive) continue;
                if (u.Row <= row && row < u.Row + u.Size && u.Col <= col && col < u.Col + u.Size) return u;
            }
            return null;
        }

        public DeployVerdict CanPlay(string cardId, int row, int col)
        {
            var def = GameData.Card(cardId);
            if (def == null) return Fail("没有这张卡");
            if (!Supported.Contains(cardId)) return Fail("这张卡的原生规则尚未接入：" + def.Name);
            if (Phase != SimPhase.Prep && Phase != SimPhase.Wave) return Fail("当前阶段无法部署");
            var slot = Slot(cardId);
            if (slot == null) return Fail("没有这张卡");
            string availability = AvailabilityReason(def);
            if (availability != "") return Fail(availability);
            if (slot.Cooldown > 0) return Fail("冷却 " + slot.Cooldown.ToString("0.0") + "s");
            double cost = EffectiveCost(def);
            if (Energy < cost) return Fail("能量不足（需要 " + cost.ToString("0") + "）");
            if (def.Kind == "unit")
            {
                int size = Math.Max(1, (int)Math.Round(def.Footprint));
                if (!InBounds(row, col, Rows, Cols)) return Fail("目标不在草坪上");
                if (def.Unique && UnitCount(cardId) > 0) return Fail("全场只能存在 1 座【" + def.Name + "】");
                var cells = new List<int[]>();
                foreach (var cell in Footprint(row, col, size))
                {
                    if (!InBounds(cell[0], cell[1], Rows, Cols))
                        return Fail(size > 1 ? "完整菱形占地超出草坪边界" : "该格占地超出草坪边界");
                    cells.Add(cell);
                }
                if (FactionHas("plant") && def.Faction == "plant")
                    foreach (var cell in cells)
                        if (Cells[cell[0], cell[1]].Terrain != WebTerrain.Root)
                            return Fail("共生单位只能种在根系格上，先让根系延伸过来");
                bool allowPrion = FactionHas("human") && def.CorruptDeployE > 0
                    && ELevel >= (int)def.CorruptDeployE;
                foreach (var cell in cells)
                {
                    if (Cells[cell[0], cell[1]].Prion && !allowPrion)
                        return Fail("腐化格无法部署，先净化");
                    if (UnitAtCell(cell[0], cell[1]) != null)
                        return Fail(size > 1 ? "完整菱形占地内有单位" : "该格已有单位");
                    if (def.Category == "build")
                        foreach (var e in Enemies)
                            if (e.Alive && e.Row == cell[0] && Math.Abs(e.ColF - cell[1]) < 0.8)
                                return Fail("敌人正在该格上，建筑无法放置");
                }
                return new DeployVerdict { Ok = true, Def = def, Cost = cost, Cooldown = EffectiveCooldown(def), Cells = cells };
            }
            if (!InBounds(row, col, Rows, Cols)) return Fail("目标不在草坪上");
            int radius = Math.Max(0, (int)Math.Floor(def.SpellRadius));
            if (def.Ability == "chaos_singularity_activation" || def.Ability == "chaos_emp_activation")
                radius = Math.Max(2, radius);
            var spellCells = new List<int[]>();
            if (def.Ability == "obs_emp")
            {
                int level = Math.Min(9, (int)Math.Floor(ActiveCurvatureDrain()));
                if (level >= 9)
                {
                    for (int dr = -2; dr <= 2; dr++)
                        for (int dc = -2; dc <= 2; dc++)
                            if (InBounds(row + dr, col + dc, Rows, Cols)) spellCells.Add(new[] { row + dr, col + dc });
                }
                else
                {
                    string[] shape = EmpShapes[level];
                    int half = shape.Length / 2;
                    for (int dr = -half; dr <= half; dr++)
                        for (int dc = -half; dc <= half; dc++)
                            if (shape[dr + half][dc + half] == 'o'
                                && InBounds(row + dr, col + dc, Rows, Cols))
                                spellCells.Add(new[] { row + dr, col + dc });
                }
            }
            else
            {
                for (int dr = -radius; dr <= radius; dr++)
                    for (int dc = -radius; dc <= radius; dc++)
                        if (InBounds(row + dr, col + dc, Rows, Cols)) spellCells.Add(new[] { row + dr, col + dc });
            }
            return new DeployVerdict { Ok = true, Def = def, Cost = cost, Cooldown = EffectiveCooldown(def), Cells = spellCells };
        }

        private DeployVerdict Fail(string reason)
        {
            LastError = reason;
            return new DeployVerdict { Ok = false, Reason = reason };
        }

        public bool TryDeploy(string cardId, int row, int col)
        {
            var verdict = PlayCard(cardId, row, col);
            return verdict.Ok;
        }

        public DeployVerdict PlayCard(string cardId, int row, int col)
        {
            var verdict = CanPlay(cardId, row, col);
            if (!verdict.Ok) return verdict;
            var def = verdict.Def;
            var slot = Slot(cardId);
            Energy -= verdict.Cost;
            slot.Cooldown = verdict.Cooldown;
            if (def.Kind == "unit")
            {
                PlaceUnit(def, row, col, verdict.Cells);
                EmitSound("place");
            }
            else
            {
                CastSpell(def, row, col, verdict.Cells);
                if (def.Ability == "sym_strike")
                {
                    SolarChain += 1;
                    SolarLastAt = Time;
                }
            }
            LastError = "";
            return verdict;
        }

        public bool AddModPart(string modId)
        {
            if (GameData.Mod(modId) == null || Warehouse.Count >= WarehouseCap) return false;
            Warehouse.Add(modId);
            return true;
        }

        public bool TryEquip(string modId, int row, int col)
        {
            var mod = GameData.Mod(modId);
            if (mod == null) { LastError = "没有这个改造"; return false; }
            if (Phase != SimPhase.Prep && Phase != SimPhase.Wave) { LastError = "当前阶段不能安装改造"; return false; }
            var unit = UnitAtCell(row, col);
            if (unit == null) { LastError = "目标单位已经不存在"; return false; }
            if (mod.Slot == "G" && !string.IsNullOrEmpty(unit.ModG)) { LastError = "该单位的 G 槽已经占用"; return false; }
            if (mod.Slot == "M" && !string.IsNullOrEmpty(unit.ModM)) { LastError = "该单位的 M 槽已经占用"; return false; }
            int index = Warehouse.IndexOf(modId);
            if (index < 0) { LastError = "零件已经不在库存里"; return false; }
            Warehouse.RemoveAt(index);
            if (mod.Slot == "G") unit.ModG = modId; else unit.ModM = modId;
            double stability = 100;
            if (!string.IsNullOrEmpty(unit.ModG)) stability -= GameData.Mod(unit.ModG).Cost;
            if (!string.IsNullOrEmpty(unit.ModM)) stability -= GameData.Mod(unit.ModM).Cost;
            unit.Stability = stability;
            if (mod.Shields > 0) unit.Shield += mod.Shields;
            RefreshPlantSynergy();
            LastError = "";
            EmitSound("mod");
            StatModsInstalled++;
            return true;
        }

        private void PlaceUnit(CardDef def, int row, int col, List<int[]> cells)
        {
            var u = new CanonicalUnit
            {
                Id = NextEntityId++, CardId = def.Id, Def = def, Ability = def.Ability,
                Row = row, Col = col, Size = Math.Max(1, (int)Math.Round(def.Footprint)),
                Hp = def.Hp, MaxHp = def.Hp, Damage = def.Dmg, Interval = def.Interval, Range = def.Range,
                LastDamagedAt = Time, Cooldown = 0.35,
                RewindCharm = def.RewindCharm,
                BaseImmuneReality = def.ImmuneReality, ImmuneReality = def.ImmuneReality,
                EnergyActive = !(EnergyBrownout && def.EnergyPerSecond < 0)
            };
            Units.Add(u);
            RefreshPlantSynergy();
            if (def.Ability == "chaos_infinite_energy") Energy = 1000000;
            if (def.Ability == "ark_wall")
            {
                ClearPrion(row, col);
                Cells[row, col].PrionBlockUntil = Time + 1000000;
            }
            if (def.Ability == "sym_reclaim")
                u.AbilityTimer = def.ReclaimInterval > 0 ? def.ReclaimInterval : 4.0;
            if (def.Ability == "obs_phase")
                u.AbilityTimer = def.PhaseInterval > 0 ? def.PhaseInterval : 6;
            if (def.Ability == "obs_space")
                u.HighDecayTimer = def.HighDecayInterval > 0 ? def.HighDecayInterval : 1;
            double rootRadius = def.RootRadius;
            if (rootRadius > 0) GrowRoots(row, col, rootRadius);
            if (def.Ability == "sym_rooter" || def.Ability == "sym_weaver")
            {
                PaintPlantVines(u);
                u.VineCooldown = 1.0;
            }
        }

        private void CastSpell(CardDef def, int row, int col, List<int[]> cells)
        {
            if (def.Ability == "sym_strike")
            {
                EmitSound("strike");
                double damage = (def.Damage > 0 ? def.Damage : 100) * (1 + SolarChain);
                foreach (var e in Enemies)
                {
                    if (!e.Alive) continue;
                    bool inArea = false;
                    foreach (var cell in cells)
                        if (cell[0] == e.Row && Math.Abs(e.ColF - cell[1]) <= 0.9) { inArea = true; break; }
                    if (inArea) DamageEnemy(e, damage);
                }
            }
            else if (def.Ability == "sym_powder")
            {
                EmitSound("purge");
                double heal = def.Heal > 0 ? def.Heal : 50;
                foreach (var cell in cells) ClearPrion(cell[0], cell[1]);
                foreach (var u in Units)
                {
                    if (!u.Alive) continue;
                    bool inArea = false;
                    foreach (var cell in cells)
                        if (u.Row <= cell[0] && cell[0] < u.Row + u.Size && u.Col <= cell[1] && cell[1] < u.Col + u.Size) { inArea = true; break; }
                    if (inArea) u.Hp = Math.Min(u.MaxHp, u.Hp + heal);
                }
            }
            else if (def.Ability == "ark_barrage")
            {
                EmitSound("strike");
                double damage = def.Damage > 0 ? def.Damage : 1000;
                foreach (var e in Enemies)
                {
                    if (!e.Alive) continue;
                    bool inArea = false;
                    foreach (var cell in cells)
                        if (cell[0] == e.Row && Math.Abs(e.ColF - cell[1]) <= 0.9) { inArea = true; break; }
                    if (inArea) DamageEnemy(e, damage);
                }
                foreach (var cell in cells)
                {
                    ClearPrion(cell[0], cell[1]);
                    Cells[cell[0], cell[1]].PrionBlockUntil = Time + (def.CorruptionBlock > 0 ? def.CorruptionBlock : 15);
                }
            }
            else if (def.Ability == "ark_heal")
            {
                EmitSound("collect");
                double ratio = def.HealRatio > 0 ? def.HealRatio : 0.6;
                foreach (var u in Units)
                {
                    if (!u.Alive) continue;
                    bool inArea = false;
                    foreach (var cell in cells)
                        if (u.Row <= cell[0] && cell[0] < u.Row + u.Size && u.Col <= cell[1] && cell[1] < u.Col + u.Size) { inArea = true; break; }
                    if (inArea)
                    {
                        double amount = Math.Min(Math.Round(u.MaxHp * ratio), u.MaxHp - u.Hp);
                        if (amount > 0) u.Hp += amount;
                    }
                }
            }
            else if (def.Ability == "obs_emp")
            {
                EmitSound("emp");
                foreach (var cell in cells) ClearPrion(cell[0], cell[1]);
                foreach (var e in Enemies)
                {
                    if (!e.Alive) continue;
                    bool inArea = false;
                    foreach (var cell in cells)
                        if (cell[0] == e.Row && Math.Abs(e.ColF - cell[1]) <= 0.9) { inArea = true; break; }
                    if (!inArea) continue;
                    DamageEnemy(e, def.Damage > 0 ? def.Damage : 100);
                    e.StunTimer = Math.Max(e.StunTimer, def.Stun > 0 ? def.Stun : 5);
                }
                int shockRadius = 0;
                foreach (var cell in cells)
                    shockRadius = Math.Max(shockRadius, Math.Max(Math.Abs(cell[0] - row), Math.Abs(cell[1] - col)));
                var shock = new ShockField
                {
                    Row = row, Col = col, Radius = shockRadius,
                    ExpiresAt = Time + (def.FieldTime > 0 ? def.FieldTime : 10)
                };
                foreach (var cell in cells) shock.CellKeys.Add(cell[0] * 100 + cell[1]);
                ShockFields.Add(shock);
                foreach (var unit in Units)
                {
                    if (!unit.Alive) continue;
                    bool inArea = false;
                    foreach (var cell in cells)
                        if (unit.Row <= cell[0] && cell[0] < unit.Row + unit.Size
                            && unit.Col <= cell[1] && cell[1] < unit.Col + unit.Size) { inArea = true; break; }
                    if (!inArea) continue;
                    unit.HasteTimer = Math.Max(unit.HasteTimer, 10);
                    unit.HasteBonus = Math.Max(unit.HasteBonus, 1);
                }
            }
            else if (def.Ability == "obs_lens")
            {
                EmitSound("chrono");
                GravityLensFields.Add(new GravityLensField
                {
                    Row = row, Col = col, ExpiresAt = Time + (def.Duration > 0 ? def.Duration : 10),
                    NextTick = Time + 0.5
                });
            }
            else if (def.Ability == "chaos_singularity_activation")
            {
                EmitSound("chrono");
                ObserverActivationFields.Add(new ObserverActivationField
                {
                    Row = row, Col = col, ExpiresAt = Time + (def.Duration > 0 ? def.Duration : 30)
                });
            }
            else if (def.Ability == "chaos_emp_activation")
            {
                EmitSound("overclock");
                double shield = def.Shield > 0 ? def.Shield : 3000;
                double duration = def.Duration > 0 ? def.Duration : 30;
                foreach (var unit in Units)
                {
                    if (!unit.Alive) continue;
                    bool inArea = false;
                    foreach (var cell in cells)
                        if (unit.Row <= cell[0] && cell[0] < unit.Row + unit.Size
                            && unit.Col <= cell[1] && cell[1] < unit.Col + unit.Size) { inArea = true; break; }
                    if (!inArea) continue;
                    unit.ShieldHp += shield;
                    unit.ShieldMax = Math.Max(unit.ShieldMax, unit.ShieldHp);
                    unit.EmpActivationTimer = duration;
                }
            }
        }

        public int GrowRoots(int row, int col, double radius)
        {
            int steps = Math.Max(0, (int)Math.Round(radius));
            if (!InBounds(row, col, Rows, Cols)) return 0;
            var seen = new bool[Rows, Cols];
            var frontier = new List<int[]> { new[] { row, col } };
            seen[row, col] = true;
            for (int s = 0; s < steps; s++)
            {
                var next = new List<int[]>();
                foreach (var c in frontier)
                    for (int dr = -1; dr <= 1; dr++)
                        for (int dc = -1; dc <= 1; dc++)
                        {
                            if (dr == 0 && dc == 0) continue;
                            int r = c[0] + dr, cc = c[1] + dc;
                            if (!InBounds(r, cc, Rows, Cols) || seen[r, cc]) continue;
                            seen[r, cc] = true; next.Add(new[] { r, cc });
                        }
                frontier = next;
            }
            int changed = 0;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    if (!seen[r, c]) continue;
                    var cell = Cells[r, c];
                    if (cell.Prion)
                    {
                        ClearPrion(r, c);
                        cell.VineOwner = null;
                        if (cell.Terrain != WebTerrain.Undefined) { cell.Terrain = WebTerrain.Undefined; changed++; }
                        continue;
                    }
                    if (cell.Terrain == WebTerrain.Root) continue;
                    cell.Terrain = WebTerrain.Root;
                    changed++;
                }
            return changed;
        }

        private HashSet<string> NeighborCells(int row, int col)
        {
            var set = new HashSet<string>();
            for (int dr = -1; dr <= 1; dr++)
                for (int dc = -1; dc <= 1; dc++)
                {
                    int r = row + dr, c = col + dc;
                    if (InBounds(r, c, Rows, Cols)) set.Add(r + ":" + c);
                }
            return set;
        }

        private void PaintPlantVines(CanonicalUnit u)
        {
            var def = u.Def;
            int radius = Math.Max(0, (int)Math.Round(def.VineRadius > 0 ? def.VineRadius : 2));
            if (def.VineRadiusMax > radius && def.SynergyMax > 0 && u.SynergyLevel >= (int)def.SynergyMax)
                radius = (int)Math.Round(def.VineRadiusMax);
            var allowed = new HashSet<string>();
            var seen = new HashSet<string> { u.Row + ":" + u.Col };
            var frontier = new List<int[]> { new[] { u.Row, u.Col } };
            allowed.Add(u.Row + ":" + u.Col);
            for (int s = 0; s < radius; s++)
            {
                var next = new List<int[]>();
                foreach (var c in frontier)
                    foreach (var key in NeighborCells(c[0], c[1]))
                    {
                        if (seen.Contains(key)) continue;
                        seen.Add(key);
                        var pieces = key.Split(':');
                        int r = int.Parse(pieces[0]), cc = int.Parse(pieces[1]);
                        next.Add(new[] { r, cc });
                        allowed.Add(key);
                    }
                frontier = next;
            }
            int link = (int)Math.Round(def.LinkRadius);
            if (link > 0)
            {
                int[] lr = { 0, 0, 1, 1, 1, -1, -1, -1 };
                int[] lc = { 1, -1, 0, 1, -1, 0, 1, -1 };
                for (int d = 0; d < 8; d++)
                    for (int k = 1; k <= link; k++)
                    {
                        int rr = u.Row + lr[d] * k, cc = u.Col + lc[d] * k;
                        if (!InBounds(rr, cc, Rows, Cols)) break;
                        var other = UnitAtCell(rr, cc);
                        if (other == null || other == u) continue;
                        if (other.Ability != "sym_weaver" && other.Ability != "sym_rooter") continue;
                        for (int j = 1; j <= k; j++) allowed.Add((u.Row + lr[d] * j) + ":" + (u.Col + lc[d] * j));
                        break;
                    }
            }
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    var cell = Cells[r, c];
                    if (cell.VineOwner == u.Id.ToString() && !allowed.Contains(r + ":" + c)) cell.VineOwner = null;
                }
            foreach (var key in allowed)
            {
                var pieces = key.Split(':');
                int r = int.Parse(pieces[0]), c = int.Parse(pieces[1]);
                var cell = Cells[r, c];
                if (cell.VineOwner != null && cell.VineOwner != u.Id.ToString()) continue;
                cell.VineOwner = u.Id.ToString();
                cell.VineSlow = def.VineSlow > 0 ? def.VineSlow : 0.5;
                cell.VineRegen = def.VineRegen > 0 ? def.VineRegen : 5;
                if (cell.Prion) { ClearPrion(r, c); StatVinesPurged++; }
                if (cell.Terrain == WebTerrain.Undefined) cell.Terrain = WebTerrain.Root;
            }
        }

        private void UpdateSuppressionAura()
        {
            if (!FactionHas("human")) return;
            foreach (var e in Enemies)
            {
                if (!e.Alive || e.Def.SuppressRadius <= 0 || e.WeakenTimer > 0) continue;
                double radius = e.Def.SuppressRadius;
                foreach (var u in Units)
                {
                    if (!u.Alive || u.Def == null) continue;
                    if (u.Def.Category != "regular" && u.Def.Category != "elite") continue;
                    if (FactionId == "chaos" && u.Def.Faction != "human") continue;
                    if (Math.Abs(u.Row - e.Row) > radius || Math.Abs(u.Col - e.ColF) > radius) continue;
                    u.UpgradeSuppressTimer = Math.Max(u.UpgradeSuppressTimer, 2.5);
                }
            }
        }

        private void RefreshPlantSynergy()
        {
            foreach (var u in Units)
            {
                if (!u.Alive) continue;
                bool synergy = u.Ability == "sym_shooter" || u.Ability == "sym_multi"
                    || u.Ability == "sym_trap" || u.Ability == "sym_weaver";
                if (synergy)
                {
                    int count = 0;
                    foreach (var o in Units)
                    {
                        if (o == u || !o.Alive || o.Def == null || o.Def.Faction != "plant") continue;
                        if (Math.Abs(o.Row - u.Row) <= 1 && Math.Abs(o.Col - u.Col) <= 1) count++;
                    }
                    int max = u.Def.SynergyMax > 0 ? (int)u.Def.SynergyMax : 5;
                    u.SynergyLevel = Math.Min(max, count);
                }
                int n = u.SynergyLevel;
                double baseHp = u.Def.Hp;
                double baseDamage = u.Def.Dmg;
                double baseInterval = u.Def.Interval;
                double baseRange = u.Def.Range;
                if (u.Ability == "sym_shooter")
                {
                    baseHp = u.Def.Hp + u.Def.SynergyHp * n;
                    baseDamage = u.Def.Dmg + u.Def.SynergyDmg * n;
                    baseInterval = u.Def.Interval / (1.0 + u.Def.SynergyAspd * n);
                }
                else if (u.Ability == "sym_multi")
                {
                    int pairs = (int)Math.Floor(n / 2.0);
                    baseDamage = u.Def.Dmg + u.Def.SynergyDmg * pairs;
                    baseInterval = Math.Max(0.3, u.Def.Interval + u.Def.SynergyInterval * pairs);
                }
                else if (u.Ability == "sym_trap")
                {
                    baseRange = n == 0 ? 0 : (n >= 8 ? (u.Def.BloomRange > 0 ? u.Def.BloomRange : 2.5) : u.Def.Range);
                    baseInterval = n >= 8 ? (u.Def.BloomInterval > 0 ? (int)u.Def.BloomInterval : 1)
                        : Math.Max(1, (int)Math.Round(u.Def.Interval) - (int)u.Def.SynergyCooldownStep * n);
                }
                else if (u.Ability == "sym_weaver")
                {
                    baseDamage = u.Def.Dmg + u.Def.SynergyDmg * n;
                }
                bool humanScaled = FactionHas("human")
                    && (u.Def.Category == "regular" || u.Def.Category == "elite")
                    && (FactionId != "chaos" || u.Def.Faction == "human");
                if (humanScaled)
                {
                    int E = ELevel;
                    if (u.EmpActivationTimer > 0)
                    {
                        double lm = GameData.Card("chaos_emp_activation").LevelMultiplier;
                        if (lm > 1) E = (int)(E * lm);
                    }
                    if (u.UpgradeSuppressTimer > 0) E = Math.Max(0, E - 1);
                    baseHp += u.Def.LevelHp * E;
                    baseDamage += u.Def.LevelDmg * E;
                    baseRange += u.Def.LevelRange * E;
                    if (u.Def.LevelIntervalDivisor > 1) baseInterval /= Math.Pow(u.Def.LevelIntervalDivisor, E);
                    else if (u.Def.LevelRate > 0) baseInterval /= 1 + u.Def.LevelRate * E;
                    u.Level = E;
                }
                else u.Level = 0;
                double hpMul = 1, damageMul = 1, attackSpeed = 1, intervalMul = 1, regen = 0;
                AccumulateMod(u.ModG, ref hpMul, ref damageMul, ref attackSpeed, ref intervalMul, ref regen);
                AccumulateMod(u.ModM, ref hpMul, ref damageMul, ref attackSpeed, ref intervalMul, ref regen);
                double newMax = JsRound(baseHp * hpMul);
                double oldMax = u.MaxHp;
                u.MaxHp = newMax;
                if (newMax > oldMax && u.Hp > 0) u.Hp += newMax - oldMax;
                u.Hp = Math.Min(u.MaxHp, Math.Max(1, u.Hp));
                u.Damage = JsRound(baseDamage * damageMul);
                u.Interval = baseInterval > 0 ? (baseInterval / attackSpeed) * intervalMul : 0;
                if (u.Stability < OverloadThreshold && u.Interval > 0) u.Interval *= 1.18;
                u.Range = baseRange;
                u.Regen = regen;
            }
            RefreshGuardAura();
            RefreshObserverStates();
        }

        private bool InGravityZoneRaw(CanonicalUnit unit)
        {
            if (!FactionHas("third")) return false;
            foreach (var ctrl in Units)
            {
                if (!ctrl.Alive || ctrl.Ability != "obs_gravity") continue;
                double r = ctrl.Def.GravityRadius > 0 ? ctrl.Def.GravityRadius : 2;
                if (Math.Abs(ctrl.Row - unit.Row) <= r && Math.Abs(ctrl.Col - unit.Col) <= r) return true;
            }
            foreach (var field in GravityLensFields)
            {
                if (field.ExpiresAt <= Time) continue;
                if (Math.Abs(field.Row - unit.Row) <= 2 && Math.Abs(field.Col - unit.Col) <= 2) return true;
            }
            return false;
        }

        private bool ObsHighAt(int row, int col)
        {
            var nodes = new List<CanonicalUnit>();
            foreach (var u in Units)
            {
                if (!u.Alive || u.Ability != "obs_node") continue;
                nodes.Add(u);
                if (Math.Abs(u.Row - row) <= 1 && Math.Abs(u.Col - col) <= 1) return true;
            }
            for (int a = 0; a < nodes.Count; a++)
                for (int b = a + 1; b < nodes.Count; b++)
                {
                    var na = nodes[a]; var nb = nodes[b];
                    double dr = na.Row - nb.Row, dc = na.Col - nb.Col;
                    double range = Math.Max(na.Def.BeamRadius, nb.Def.BeamRadius);
                    if (range > 0 && dr * dr + dc * dc > range * range) continue;
                    double t;
                    double d = PointSegmentDistance(row, col, na.Row, na.Col,
                        nb.Row, nb.Col, out t);
                    if (d <= 0.38) return true;
                }
            return false;
        }

        private void RefreshObserverStates()
        {
            if (!FactionHas("third"))
            {
                foreach (var unit in Units) { unit.ObsHigh = unit.ObsSpace = unit.ObsScatter = false; }
                return;
            }
            for (int i = ObserverActivationFields.Count - 1; i >= 0; i--)
                if (ObserverActivationFields[i].ExpiresAt <= Time) ObserverActivationFields.RemoveAt(i);
            for (int i = ShockFields.Count - 1; i >= 0; i--)
                if (ShockFields[i].ExpiresAt <= Time) ShockFields.RemoveAt(i);
            foreach (var unit in Units)
            {
                if (!unit.Alive) continue;
                bool high = ObsHighAt(unit.Row, unit.Col);
                bool space = InGravityZoneRaw(unit);
                if (!space)
                    foreach (var owner in Units)
                    {
                        if (owner == unit || !owner.Alive || owner.Ability != "obs_space") continue;
                        double r = InGravityZoneRaw(owner)
                            ? (owner.Def.SpaceGrantRadius > 0 ? owner.Def.SpaceGrantRadius : 2)
                            : (owner.Def.PassiveRadius > 0 ? owner.Def.PassiveRadius : 1);
                        if (Math.Abs(owner.Row - unit.Row) <= r && Math.Abs(owner.Col - unit.Col) <= r)
                        { space = true; break; }
                    }
                bool scatter = false;
                foreach (var field in ObserverActivationFields)
                {
                    if (Math.Abs(field.Row - unit.Row) > 2 || Math.Abs(field.Col - unit.Col) > 2) continue;
                    high = true; space = true; scatter = true; break;
                }
                if (!scatter)
                    foreach (var field in ShockFields)
                    {
                        bool inField = field.CellKeys.Count > 0
                            ? field.CellKeys.Contains(unit.Row * 100 + unit.Col)
                            : Math.Abs(field.Row - unit.Row) <= field.Radius
                                && Math.Abs(field.Col - unit.Col) <= field.Radius;
                        if (inField) { scatter = true; break; }
                    }
                unit.ObsHigh = high;
                unit.ObsSpace = space;
                unit.ObsScatter = scatter;
            }
        }

        private void RefreshGuardAura()
        {
            if (!FactionHas("human")) return;
            CanonicalUnit guard = null;
            foreach (var unit in Units)
                if (unit.Alive && unit.Ability == "ark_guard") { guard = unit; break; }
            double aura = guard != null ? guard.Def.ShieldAura : 0;
            foreach (var unit in Units)
            {
                if (!unit.Alive) continue;
                unit.ShieldAuraMax = aura;
                if (aura > unit.ShieldMax) unit.ShieldMax = aura;
                if (aura > 0 && unit.ShieldHp <= 0) unit.ShieldHp = aura;
            }
        }

        private void DamageUnit(CanonicalUnit unit, double damage, bool bypassPhase = false)
        {
            if (unit == null || !unit.Alive || damage <= 0) return;
            if (!bypassPhase && (unit.PhaseTimer > 0 || unit.Ability == "obs_space" || unit.ImmuneReality)) return;
            if (!bypassPhase && FactionHas("human") && unit.Ability != "ark_shieldman")
            {
                var helpers = new List<CanonicalUnit>();
                double ratio = 0;
                foreach (var h in Units)
                {
                    if (!h.Alive || h == unit || h.Ability != "ark_shieldman") continue;
                    if (Math.Abs(h.Row - unit.Row) > h.Range || Math.Abs(h.Col - unit.Col) > h.Range) continue;
                    helpers.Add(h);
                    double r = h.Level >= 4 ? 1 : h.Level >= 3 ? .8 : h.Level >= 2 ? .5 : h.Level >= 1 ? .3 : 0;
                    if (r > ratio) ratio = r;
                }
                if (ratio > 0 && helpers.Count > 0)
                {
                    double moved = damage * ratio;
                    double each = moved / helpers.Count;
                    foreach (var h in helpers)
                    {
                        double left = AbsorbUnitShield(h, each);
                        if (ActiveUnitCountWith("chaos_curvature_collector") > 0)
                            left = Math.Min(left, Math.Max(1, h.Hp * .5));
                        if (left > 0) h.Hp -= left;
                        h.LastDamagedAt = Time;
                    }
                    damage -= moved;
                }
            }
            damage = AbsorbUnitShield(unit, damage);
            if (ActiveUnitCountWith("chaos_curvature_collector") > 0)
                damage = Math.Min(damage, Math.Max(1, unit.Hp * 0.5));
            if (damage > 0 && unit.Hp - damage <= 0
                && unit.RewindCharm && !unit.RewindCharmSpent)
            {
                if (!bypassPhase)
                {
                    unit.Hp = 1;
                    ActivateRewindCharm(unit);
                    return;
                }
                unit.CharmBypassed = true;
            }
            if (damage > 0) unit.Hp -= damage;
            unit.LastDamagedAt = Time;
        }

        private bool ActivateRewindCharm(CanonicalUnit unit)
        {
            if (unit == null || !unit.Alive || !unit.RewindCharm || unit.RewindCharmSpent) return false;
            unit.RewindCharmSpent = true;
            unit.CharmPhase = 10;
            unit.CharmHealTime = 5;
            unit.Hp = Math.Max(1, Math.Min(unit.MaxHp, unit.Hp));
            unit.PhaseTimer = Math.Max(unit.PhaseTimer, 10);
            unit.ImmuneReality = true;
            EmitSound("chrono");
            return true;
        }

        private double AbsorbUnitShield(CanonicalUnit unit, double damage)
        {
            if (unit.ShieldHp <= 0 || damage <= 0) return damage;
            double shieldMul = ActiveUnitCountWith("chaos_curvature_collector") > 0 ? 2 : 1;
            double soak = Math.Min(unit.ShieldHp * shieldMul, damage);
            unit.ShieldHp = Math.Max(0, unit.ShieldHp - soak / shieldMul);
            unit.LastShieldDamageAt = Time;
            return damage - soak;
        }

        private void DamageEnemy(CanonicalEnemy enemy, double amount)
        {
            if (enemy == null || !enemy.Alive || amount <= 0) return;
            if (ActiveUnitCountWith("chaos_singularity_device") > 0) amount *= 1.5;
            if (IsSandbox) SandboxDamageDealt += amount;
            enemy.Hp -= amount;
        }

        private bool IsPinned(CanonicalEnemy enemy)
        {
            foreach (var u in Units)
            {
                if (!u.Alive) continue;
                if (u.Ability == "sym_trap" && u.SynergyLevel == 0) continue;
                if (u.Size <= 1)
                {
                    if (u.Row != enemy.Row) continue;
                    double gap = enemy.ColF - u.Col;
                    if (gap >= -0.05 && gap <= 0.72) return true;
                    continue;
                }
                for (int r = u.Row; r < u.Row + u.Size; r++)
                {
                    if (r != enemy.Row) continue;
                    for (int c = u.Col; c < u.Col + u.Size; c++)
                    {
                        double gap = enemy.ColF - c;
                        if (gap >= -0.05 && gap <= 0.72) return true;
                    }
                }
            }
            return false;
        }

        private static void AccumulateMod(string modId, ref double hpMul, ref double damageMul,
            ref double attackSpeed, ref double intervalMul, ref double regen)
        {
            if (string.IsNullOrEmpty(modId)) return;
            var mod = GameData.Mod(modId);
            if (mod == null) return;
            if (mod.HpMul > 0) hpMul *= mod.HpMul;
            if (mod.DamageMul > 0) damageMul *= mod.DamageMul;
            if (mod.AttackSpeed > 0) attackSpeed *= mod.AttackSpeed;
            if (mod.IntervalMul > 0) intervalMul *= mod.IntervalMul;
            if (mod.Regen > 0) regen += mod.Regen;
        }

        private bool AddPrion(int row, int col)
        {
            if (!InBounds(row, col, Rows, Cols)) return false;
            var cell = Cells[row, col];
            if (cell.Prion || Time < cell.PrionBlockUntil) return false;
            if (PrionTotal >= PrionCapacity) return false;
            cell.Prion = true;
            PrionTotal++;
            return true;
        }

        private bool ClearPrion(int row, int col)
        {
            if (!InBounds(row, col, Rows, Cols)) return false;
            var cell = Cells[row, col];
            if (!cell.Prion) return false;
            cell.Prion = false;
            PrionTotal = Math.Max(0, PrionTotal - 1);
            StatPrionsCleared++;
            return true;
        }

        public int PrionCapacity { get { return 28 + 6 * Math.Max(0, Rows - 7); } }

        private void UpdateMotes(double step)
        {
            MoteTimer -= step;
            if (MoteTimer <= 0 && Motes.Count < 3
                && (Phase == SimPhase.Prep || Phase == SimPhase.Wave))
            {
                MoteTimer = 4.6 + NextMoteRand() * 2.2;
                int row = Math.Min(Rows - 1, (int)Math.Floor(NextMoteRand() * Rows));
                double colF = 1.2 + NextMoteRand() * Math.Max(.6, Cols - 2.4);
                double phase = NextMoteRand() * Math.PI * 2;
                double value = NextMoteRand() < .18 ? 32 : 22;
                Motes.Add(new CanonicalMote
                {
                    Id = NextEntityId++, Row = row, ColF = colF,
                    Life = 10, MaxLife = 10, Phase = phase, Value = value
                });
            }
            for (int i = Motes.Count - 1; i >= 0; i--)
            {
                Motes[i].Life -= step;
                if (Motes[i].Life <= 0) Motes.RemoveAt(i);
            }
        }

        public bool CollectMote(int id)
        {
            for (int i = 0; i < Motes.Count; i++)
            {
                if (Motes[i].Id != id) continue;
                double value = FactionHas("plant") ? Math.Round(Motes[i].Value * 1.35) : Motes[i].Value;
                Energy += value;
                StatEnergyCollected += (int)Math.Round(value);
                Motes.RemoveAt(i);
                EmitSound("collect");
                LastError = "";
                return true;
            }
            LastError = "能量孢已经消散";
            return false;
        }

        public bool WeakenEnemy(CanonicalEnemy enemy, string source = "freq")
        {
            if (enemy == null || !enemy.Alive || enemy.Def.ControlImmune) return false;
            if (!enemy.WeakenHpApplied)
            {
                enemy.WeakenHpApplied = true;
                enemy.Hp = Math.Max(1, Math.Round(enemy.Hp * 0.85));
                enemy.MaxHp = Math.Max(1, Math.Round(enemy.MaxHp * 0.85));
            }
            enemy.WeakenTimer = Math.Max(enemy.WeakenTimer, 6);
            enemy.WeakenedBy = source;
            StatWeakened++;
            return true;
        }

        private void UpdatePrions(double step)
        {
            PrionTimer -= step;
            if (PrionTimer > 0) return;
            PrionTimer = 4.6;
            if (PrionTotal == 0 || PrionTotal >= PrionCapacity) return;
            var sources = new List<int[]>();
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    if (!Cells[r, c].Prion) continue;
                    int[] dr = { -1, 1, 0, 0 };
                    int[] dc = { 0, 0, -1, 1 };
                    for (int k = 0; k < 4; k++)
                    {
                        int rr = r + dr[k], cc = c + dc[k];
                        if (InBounds(rr, cc, Rows, Cols) && !Cells[rr, cc].Prion) sources.Add(new[] { rr, cc });
                    }
                }
            if (sources.Count == 0) return;
            int pick = Math.Min(sources.Count - 1, (int)(NextRand() * sources.Count));
            AddPrion(sources[pick][0], sources[pick][1]);
        }

        public int EarlyStartWave()
        {
            if (Phase != SimPhase.Prep) return -1;
            int bonus = Math.Max(0, Math.Min(36, (int)Math.Floor(PrepRemaining * 1.7)));
            Energy += bonus;
            StartWave();
            return bonus;
        }

        public bool StartWave()
        {
            if (Phase != SimPhase.Prep) return false;
            var wave = CurrentWave();
            Phase = SimPhase.Wave;
            PrepRemaining = 0;
            SpawnQueue.Clear();
            SpawnQueue.AddRange(BuildSpawnQueue(wave, Rows, FactionId));
            SpawnTotal = SpawnQueue.Count;
            SpawnBatches.Clear();
            SpawnBatches.AddRange(SpawnBatchSizes(SpawnTotal));
            SpawnPulseIds.Clear();
            spawnPulseSet.Clear();
            SpawnPulseSize = 0;
            SpawnPulseWait = 0;
            SpawnDone = 0;
            SpawnTimer = 1.15;
            WaveHpMul = wave.HpMul > 0 ? wave.HpMul : 1;
            WaveDmgMul = wave.DmgMul > 0 ? wave.DmgMul : 1;
            EmitSound("wave");
            return true;
        }

        public static int[] SpawnBatchSizes(int total)
        {
            double[] percents = { .1, .1, .1, .1, .1, .2, .3 };
            int[] sizes = new int[7];
            if (total <= 0) return sizes;
            if (total < 7)
            {
                for (int i = 0; i < total; i++) sizes[i] = 1;
                return sizes;
            }
            double[] exact = new double[7];
            int assigned = 0;
            for (int i = 0; i < 7; i++) { exact[i] = percents[i] * total; sizes[i] = (int)Math.Floor(exact[i]); assigned += sizes[i]; }
            int remaining = total - assigned;
            var order = new List<int> { 0, 1, 2, 3, 4, 5, 6 };
            order.Sort((a, b) =>
            {
                double fa = exact[a] - Math.Floor(exact[a]), fb = exact[b] - Math.Floor(exact[b]);
                int cmp = fb.CompareTo(fa);
                return cmp != 0 ? cmp : a.CompareTo(b);
            });
            for (int i = 0; remaining > 0; i = (i + 1) % order.Count)
            {
                sizes[order[i]]++; remaining--;
            }
            for (int i = 0; i < sizes.Length; i++)
            {
                if (sizes[i] > 0) continue;
                int donor = -1;
                for (int j = 0; j < sizes.Length; j++)
                {
                    if (j == i || sizes[j] <= 1) continue;
                    if (donor < 0 || sizes[j] > sizes[donor]) donor = j;
                }
                if (donor >= 0) { sizes[donor]--; sizes[i]++; }
            }
            return sizes;
        }

        public static List<SpawnEntry> BuildSpawnQueue(WaveDef wave, int rows, string factionId)
        {
            int waveId = (int)wave.Id;
            int rowStep = rows % 2 == 1 ? 2 : 1;
            var queue = new List<SpawnEntry>();
            for (int i = 0; i < wave.Entries.Length; i++)
                queue.Add(new SpawnEntry { Type = wave.Entries[i].Type, Row = (i * rowStep + waveId * 3) % rows });
            int eliteCount;
            if (factionId == "chaos") eliteCount = EndlessWaveCounts(waveId)[1];
            else if (!GameData.EliteSchedule.TryGetValue(waveId, out eliteCount)) eliteCount = 0;
            var pool = new List<string>();
            if (factionId == "chaos") pool.AddRange(GameData.ChaosEliteTypes);
            else
            {
                string eliteId;
                pool.Add(GameData.FactionElites.TryGetValue(factionId, out eliteId) ? eliteId : GameData.FactionElites["plant"]);
            }
            if (waveId >= GameData.LateEliteStartWave) pool.Add(GameData.LateElite);
            for (int i = 0; i < eliteCount; i++)
            {
                int at = Math.Min(queue.Count, (int)Math.Floor(queue.Count * 0.66) + i * 2);
                queue.Insert(at, new SpawnEntry { Type = pool[i % pool.Count], Row = (waveId * 3 + i * rowStep) % rows, Elite = true });
            }
            return queue;
        }

        private void UpdateSpawns(double step)
        {
            if (SpawnQueue.Count == 0) return;
            if (SpawnPulseSize == 0)
            {
                SpawnTimer -= step;
                if (SpawnTimer > 0) return;
            }
            else
            {
                SpawnPulseWait += step;
                int alive = 0;
                foreach (var e in Enemies) if (e.Alive && spawnPulseSet.Contains(e.Id)) alive++;
                if (alive > SpawnPulseSize * 0.05 && SpawnPulseWait < 60) return;
            }
            int batch = SpawnBatches.Count > 0 ? SpawnBatches[0] : 1;
            if (SpawnBatches.Count > 0) SpawnBatches.RemoveAt(0);
            var ids = new List<int>();
            for (int i = 0; i < batch && SpawnQueue.Count > 0; i++)
            {
                var entry = SpawnQueue[0]; SpawnQueue.RemoveAt(0);
                var enemy = SpawnEnemy(entry);
                if (enemy != null) ids.Add(enemy.Id);
                SpawnDone++;
            }
            SpawnPulseIds.Clear(); SpawnPulseIds.AddRange(ids);
            spawnPulseSet.Clear(); foreach (var id in ids) spawnPulseSet.Add(id);
            SpawnPulseSize = ids.Count;
            SpawnPulseWait = 0;
            SpawnTimer = 0;
        }

        public CanonicalEnemy SpawnEnemyAt(string typeId, int row, double colF, double hp = -1)
        {
            var def = GameData.Enemy(typeId);
            if (def == null) return null;
            var e = new CanonicalEnemy
            {
                Id = NextEntityId++, TypeId = typeId, Def = def, Row = row, PosRow = row, ColF = colF,
                Hp = hp >= 0 ? hp : JsRound(def.Hp * WaveHpMul),
                MaxHp = hp >= 0 ? hp : JsRound(def.Hp * WaveHpMul),
                Speed = def.Speed, Damage = def.Dmg * WaveDmgMul, Interval = def.Interval,
                AttackCooldown = 0, CoreDmg = def.CoreDmg,
                RotTimer = def.RotInterval, PsychicTimer = def.PsychicInterval,
                ExecuteTimer = def.ExecuteInterval, JamTimer = def.JamInterval,
                ForgeTimer = def.ForgeInterval
            };
            Enemies.Add(e);
            return e;
        }

        private CanonicalEnemy SpawnEnemy(SpawnEntry entry)
        {
            var e = SpawnEnemyAt(entry.Type, entry.Row, Cols + 0.45);
            if (e != null)
            {
                e.Elite = entry.Elite;
                ApplyBirthMod(e);
            }
            return e;
        }

        public void Update(double dt)
        {
            if (Phase == SimPhase.Won || Phase == SimPhase.Lost) return;
            double step = Math.Max(0, Math.Min(0.08, dt));
            if (step <= 0) return;
            Time += step;
            if (Phase == SimPhase.Prep)
            {
                PrepRemaining -= step;
                if (PrepRemaining <= 0) { PrepRemaining = 0; StartWave(); }
            }
            UpdateEnergySupply(step);
            UpdateEconomy(step);
            UpdateMotes(step);
            UpdatePrions(step);
            foreach (var slot in Cards) if (slot.Cooldown > 0) slot.Cooldown = Math.Max(0, slot.Cooldown - step);
            if (Phase == SimPhase.Wave) UpdateSpawns(step);
            UpdateSuppressionAura();
            RefreshPlantSynergy();
            UpdateUnits(step);
            UpdatePendingShots(step);
            UpdateEnemies(step);
            UpdateObserverWorld(step);
            UpdateAcidCells(step);
            UpdateVineNetwork(step);
            UpdateProjectiles(step);
            UpdateCorpses(step);
            ProcessDeaths();
            if (Core <= 0) { Core = 0; Phase = SimPhase.Lost; EmitSound("lose"); return; }
            if (Phase == SimPhase.Wave && SpawnQueue.Count == 0 && !AnyAlive(Enemies)) CompleteWave();
        }

        public void Step() { Update(DefaultStep); }

        public static CanonicalSimulation CreateSandbox(string cardId, uint seed = 0x5EED, int rows = 5)
        {
            var def = GameData.Card(cardId);
            if (def == null) throw new ArgumentException("未知单位：" + cardId);
            if (def.Kind != "unit") throw new ArgumentException("图鉴沙盒只支持单位卡：" + cardId);
            var s = new CanonicalSimulation(def.Faction, seed, rows);
            s.IsSandbox = true;
            s.Phase = SimPhase.Prep;
            s.PrepRemaining = 1e9; s.PrepDuration = 1e9;
            s.Energy = 1e6;
            s.Core = 1e6; s.CoreMax = 1e6;
            s.WaveHpMul = 1; s.WaveDmgMul = 1;
            s.ClearSandboxLawn();
            int size = Math.Max(1, (int)Math.Round(def.Footprint));
            int row = Math.Max(0, (rows - size) / 2), col = Math.Max(0, (rows - size) / 2);
            var cells = new List<int[]>();
            foreach (var cell in s.Footprint(row, col, size)) cells.Add(cell);
            s.PlaceUnit(def, row, col, cells);
            s.SandboxUnit = s.Units[s.Units.Count - 1];
            s.ClearSandboxLawn();
            s.RefreshPlantSynergy();
            return s;
        }

        private void ClearSandboxLawn()
        {
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    var cell = Cells[r, c];
                    cell.Terrain = WebTerrain.Undefined;
                    cell.Prion = false; cell.PrionBlockUntil = 0; cell.Phase = 0;
                    cell.VineOwner = null; cell.VineSlow = 0; cell.VineRegen = 0;
                }
            PrionTotal = 0;
        }

        public void StepSandbox(double dt)
        {
            if (!IsSandbox) return;
            double step = Math.Max(0, Math.Min(.08, dt));
            if (step <= 0) return;
            Time += step;
            UpdateSuppressionAura();
            RefreshPlantSynergy();
            UpdateUnits(step);
            UpdatePendingShots(step);
            UpdateEnemies(step);
            UpdateObserverWorld(step);
            UpdateAcidCells(step);
            UpdateVineNetwork(step);
            UpdateProjectiles(step);
            UpdateCorpses(step);
            ProcessDeaths();
            SandboxTicks += 1;
        }

        public List<CanonicalEnemy> SpawnSandboxArenaEnemies()
        {
            var list = new List<CanonicalEnemy>();
            if (!IsSandbox) return list;
            string[] types = { "biter", "blightlord", "crawler", "wallbreaker", "silencer" };
            for (int row = 0; row < types.Length && row < Rows; row++)
            {
                var e = SpawnEnemyAt(types[row], row, Cols - 1);
                if (e != null) list.Add(e);
            }
            return list;
        }

        public void RecalculateAfterLoad()
        {
            spawnPulseSet.Clear();
            foreach (var id in SpawnPulseIds) spawnPulseSet.Add(id);
            RefreshPlantSynergy();
        }

        private static bool AnyAlive(List<CanonicalEnemy> enemies)
        {
            foreach (var e in enemies) if (e.Alive) return true;
            return false;
        }

        private void UpdateUnits(double step)
        {
            UpdateMixedTechInstability(step);
            foreach (var owner in Units)
            {
                if (!owner.Alive || owner.Ability != "obs_space" || !owner.ObsSpace) continue;
                double radius = owner.Def.PhaseRadius > 0 ? owner.Def.PhaseRadius : 1;
                foreach (var ally in Units)
                {
                    if (!ally.Alive || ally == owner) continue;
                    if (Math.Abs(ally.Row - owner.Row) > radius || Math.Abs(ally.Col - owner.Col) > radius) continue;
                    ally.PhaseTimer = Math.Max(ally.PhaseTimer, 0.3);
                    ally.ImmuneReality = true;
                }
            }
            for (int i = 0; i < Units.Count; i++)
            {
                var u = Units[i];
                if (!u.Alive) continue;
                UpdateUnitMovement(u);
                if (!u.Alive) continue;
                if (u.CharmPhase > 0)
                {
                    u.PhaseTimer = Math.Max(u.PhaseTimer, u.CharmPhase);
                    u.CharmPhase = Math.Max(0, u.CharmPhase - step);
                    if (u.CharmHealTime > 0)
                    {
                        double slice = Math.Min(step, u.CharmHealTime);
                        u.Hp = Math.Min(u.MaxHp, u.Hp + (u.MaxHp / 5) * slice);
                        u.CharmHealTime = Math.Max(0, u.CharmHealTime - slice);
                    }
                    if (u.CharmPhase <= 0)
                    {
                        u.CharmHealTime = 0;
                        u.RewindCharm = false;
                        u.RewindCharmSpent = true;
                    }
                }
                if (u.Ability != "obs_phase" && u.PhaseTimer > 0)
                    u.PhaseTimer = Math.Max(0, u.PhaseTimer - step);
                if (u.PhaseTimer <= 0 && u.ImmuneReality && !u.BaseImmuneReality)
                    u.ImmuneReality = false;
                u.BonusCooldown = Math.Max(0, u.BonusCooldown - step);
                u.SuppressTimer = Math.Max(0, u.SuppressTimer - step);
                u.UpgradeSuppressTimer = Math.Max(0, u.UpgradeSuppressTimer - step);
                u.EmpActivationTimer = Math.Max(0, u.EmpActivationTimer - step);
                u.HasteTimer = Math.Max(0, u.HasteTimer - step);
                if (u.Ability == "ark_rad")
                {
                    UpdateRadianceWaves(u, step);
                    UpdateArkRadPurge(u, step);
                }
                if (u.Ability == "ark_wall") UpdateArkWall(u, step);
                if (u.Stability < OverloadThreshold && u.Hp > u.MaxHp * 0.10)
                    u.Hp = Math.Max(u.MaxHp * 0.10, u.Hp - u.MaxHp * 0.10 * step);
                if (u.Regen > 0) u.Hp = Math.Min(u.MaxHp, u.Hp + u.Regen * step);
                if (u.ShieldAuraMax > 0 && u.ShieldHp < u.ShieldAuraMax && Time - u.LastShieldDamageAt >= 4)
                    u.ShieldHp = Math.Min(u.ShieldAuraMax, u.ShieldHp + 100 * step);
                var cell = Cells[u.Row, u.Col];
                if (FactionHas("plant") && !cell.Prion)
                    u.Hp = Math.Min(u.MaxHp, u.Hp + 3 * step);
                if (cell.VineOwner != null)
                    u.Hp = Math.Min(u.MaxHp, u.Hp + cell.VineRegen * step);
                if (u.Ability == "sym_wall" && Time - u.LastDamagedAt >= (u.Def.RegenDelay > 0 ? u.Def.RegenDelay : 10))
                    u.Hp = Math.Min(u.MaxHp, u.Hp + (u.Def.RegenRate > 0 ? u.Def.RegenRate : 100) * step);
                if (u.Ability == "sym_rooter" || u.Ability == "sym_weaver")
                {
                    u.VineCooldown -= step;
                    if (u.VineCooldown <= 0) { u.VineCooldown = 1.0; PaintPlantVines(u); }
                }
                if (u.Ability == "sym_reclaim")
                {
                    u.AbilityTimer -= step;
                    if (u.AbilityTimer <= 0)
                    {
                        u.AbilityTimer = u.Def.ReclaimInterval > 0 ? u.Def.ReclaimInterval : 4.0;
                        TryReclaim(u);
                    }
                }
                if (u.Ability == "obs_phase")
                {
                    if (u.PhaseTimer > 0)
                    {
                        u.PhaseTimer -= step;
                        if (u.PhaseTimer <= 0)
                        {
                            u.PhaseTimer = 0;
                            double burst = u.ObsHigh && u.Def.PhaseBurstHigh > 0
                                ? u.Def.PhaseBurstHigh : (u.Def.PhaseBurst > 0 ? u.Def.PhaseBurst : 40);
                            foreach (var e in Enemies)
                            {
                                if (!e.Alive) continue;
                                double dr = e.Row - u.Row, dc = e.ColF - (u.Col);
                                if (dr * dr + dc * dc <= 1.5 * 1.5) DamageEnemy(e, burst);
                            }
                        }
                    }
                    u.AbilityTimer -= step;
                    if (u.AbilityTimer <= 0 && u.PhaseTimer <= 0)
                    {
                        u.AbilityTimer = u.ObsScatter ? (u.Def.PhaseIntervalScatter > 0 ? u.Def.PhaseIntervalScatter : 4)
                            : (u.Def.PhaseInterval > 0 ? u.Def.PhaseInterval : 6);
                        u.PhaseTimer = u.ObsSpace ? (u.Def.PhaseDurationSpace > 0 ? u.Def.PhaseDurationSpace : 3)
                            : (u.Def.PhaseDuration > 0 ? u.Def.PhaseDuration : 2);
                    }
                }
                if (u.Ability == "sym_shooter" || u.Ability == "sym_reclaim"
                    || u.Ability == "ark_infantry" || u.Ability == "ark_sniper"
                    || u.Ability == "obs_phase")
                {
                    u.Cooldown = Math.Max(0, u.Cooldown - step);
                    if (u.Cooldown > 0) continue;
                    CanonicalEnemy best = FindForwardTarget(u, u.Row, u.Range);
                    if (best == null) continue;
                    double dmg = u.Damage;
                    if (!cell.Prion && FactionHas("plant")) dmg *= 1.2;
                    if (u.Ability == "sym_reclaim" && best.Inherited.Count > 0 && u.BonusCooldown <= 0)
                    {
                        dmg += u.Def.InheritedBonus > 0 ? u.Def.InheritedBonus : 30;
                        u.BonusCooldown = u.Def.InheritedBonusCooldown > 0 ? u.Def.InheritedBonusCooldown : 4;
                    }
                    FireProjectile(u, best, dmg);
                    if (u.Ability == "ark_sniper")
                    {
                        int level = u.Level;
                        int extra = level >= 3 ? int.MaxValue : level >= 2 ? 3 : level >= 1 ? 1 : 0;
                        if (extra > 0)
                        {
                            var line = new List<CanonicalEnemy>();
                            double maxCol = u.Col + u.Range + (level >= 3 ? 60 : 0);
                            foreach (var e in Enemies)
                            {
                                if (!e.Alive || e == best || e.Row != best.Row) continue;
                                if (e.ColF <= best.ColF - 0.05 || e.ColF > maxCol) continue;
                                line.Add(e);
                            }
                            line.Sort((a, b) => a.ColF.CompareTo(b.ColF));
                            for (int hitIndex = 0; hitIndex < line.Count && hitIndex < extra; hitIndex++)
                                DamageEnemy(line[hitIndex], dmg);
                        }
                    }
                    u.Cooldown = AttackDelay(u);
                }
                else if (u.Ability == "sym_multi")
                {
                    u.Cooldown = Math.Max(0, u.Cooldown - step);
                    if (u.Cooldown > 0) continue;
                    if (QueueMultiVolley(u, cell)) u.Cooldown = AttackDelay(u);
                }
                else if (u.Ability == "sym_trap")
                {
                    u.Cooldown = Math.Max(0, u.Cooldown - step);
                    if (u.Cooldown > 0) continue;
                    CanonicalEnemy best = null;
                    double bestDist = double.MaxValue;
                    foreach (var e in Enemies)
                    {
                        if (!e.Alive) continue;
                        double dist;
                        if (u.SynergyLevel == 0)
                        {
                            if (e.Row != u.Row || (int)Math.Floor(e.ColF) != u.Col) continue;
                            dist = 0;
                        }
                        else
                        {
                            double dr = e.Row - u.Row, dc = e.ColF - u.Col;
                            dist = Math.Sqrt(dr * dr + dc * dc);
                            if (dist > u.Range) continue;
                        }
                        if (dist < bestDist) { bestDist = dist; best = e; }
                    }
                    if (best == null) continue;
                    double dmg = u.Damage;
                    if (!cell.Prion) dmg *= 1.2;
                    DamageEnemy(best, dmg);
                    if (u.SynergyLevel >= 8 && best.Hp <= 0)
                        u.Hp = Math.Min(u.MaxHp, u.Hp + best.MaxHp * (u.Def.KillHealRatio > 0 ? u.Def.KillHealRatio : 0.5));
                    u.Cooldown = AttackDelay(u);
                }
                else if (u.Ability == "ark_rad")
                {
                    u.Cooldown = Math.Max(0, u.Cooldown - step);
                    if (u.Cooldown > 0) continue;
                    CanonicalEnemy target = null;
                    double bestDistance = double.MaxValue;
                    foreach (var e in Enemies)
                    {
                        if (!e.Alive) continue;
                        double dr = e.Row - u.Row, dc = e.ColF - (u.Col);
                        double dist = Math.Sqrt(dr * dr + dc * dc);
                        if (dist > u.Range + 0.08 || dist >= bestDistance) continue;
                        bestDistance = dist; target = e;
                    }
                    if (target == null) continue;
                    double damage = u.Damage;
                    if (target.MarkTimer > 0 && !target.Def.MarkImmune) damage *= 1 + target.MarkAmount;
                    if (HasMod(u, "rootdrill") && target.Inherited.Count > 0) damage *= 2.2;
                    if (FactionHas("plant") && !Cells[u.Row, u.Col].Prion) damage *= 1.2;
                    if (FactionHas("human") && IsPinned(target)) damage *= 1.35;
                    if (FactionHas("third") && target.MarkTimer > 0 && !target.Def.MarkImmune) damage *= 1.2;
                    double maxRadius = Math.Max(.5, u.Range);
                    u.RadWaves.Add(new RadianceWave
                    {
                        Row = u.Row, Col = u.Col, Age = 0, MaxRadius = maxRadius,
                        Duration = Math.Max(0, (maxRadius - .5) / 2), TickTimer = .25,
                        Damage = damage, PrimaryId = target.Id
                    });
                    u.Cooldown = AttackDelay(u);
                }
                else if (u.Ability == "ark_shieldman")
                {
                    u.Cooldown = Math.Max(0, u.Cooldown - step);
                    if (u.Cooldown > 0) continue;
                    bool granted = false;
                    double perHit = u.Damage;
                    foreach (var ally in Units)
                    {
                        if (!ally.Alive) continue;
                        if (ally == u) continue;
                        if (Math.Abs(ally.Row - u.Row) > u.Range || Math.Abs(ally.Col - u.Col) > u.Range) continue;
                        double given;
                        ally.ShieldSources.TryGetValue(u.Id, out given);
                        double room = Math.Max(0, perHit * 10 - given);
                        double add = Math.Min(perHit, room);
                        if (add <= 0) continue;
                        ally.ShieldHp += add;
                        ally.ShieldSources[u.Id] = given + add;
                        ally.ShieldMax = Math.Max(ally.ShieldMax, ally.ShieldHp);
                        granted = true;
                    }
                    if (granted) { u.Cooldown = AttackDelay(u); EmitSound("shield"); }
                }
                else if (u.Ability == "ark_arc")
                {
                    u.Cooldown = Math.Max(0, u.Cooldown - step);
                    if (u.Cooldown > 0) continue;
                    int halfRows = Math.Max(0, ((int)u.Def.ArcRows - 1) / 2);
                    CanonicalEnemy first = null;
                    double bestGap = double.MaxValue;
                    foreach (var e in Enemies)
                    {
                        if (!e.Alive || Math.Abs(e.Row - u.Row) > halfRows) continue;
                        double gap = e.ColF - (u.Col);
                        if (gap < -0.3 || gap > u.Range) continue;
                        if (gap < bestGap) { bestGap = gap; first = e; }
                    }
                    if (first == null) continue;
                    int targets = (int)Math.Max(1, u.Def.ChainTargets);
                    if (u.Level >= (int)u.Def.ChainTargetBonusAt) targets++;
                    double[] falloff = u.Level >= (int)u.Def.ChainFalloffUpgradeAt
                        ? u.Def.ChainUpgradedFalloff : u.Def.ChainBaseFalloff;
                    if (falloff == null || falloff.Length == 0) falloff = new[] { 1.0 };
                    var hitSet = new HashSet<int>();
                    var current = first;
                    double chainRadius = u.Def.ChainRadius > 0 ? u.Def.ChainRadius : 1.5;
                    for (int j = 0; j < targets && current != null && current.Alive; j++)
                    {
                        hitSet.Add(current.Id);
                        double f = j < falloff.Length ? falloff[j] : falloff[falloff.Length - 1];
                        DamageEnemy(current, u.Damage * f);
                        CanonicalEnemy next = null;
                        double bestDist = double.MaxValue;
                        foreach (var other in Enemies)
                        {
                            if (!other.Alive || hitSet.Contains(other.Id)) continue;
                            double dr = other.Row - current.Row;
                            double dc = other.ColF - current.ColF;
                            double d = Math.Sqrt(dr * dr + dc * dc);
                            if (d > chainRadius || d >= bestDist) continue;
                            bestDist = d; next = other;
                        }
                        current = next;
                    }
                    u.Cooldown = AttackDelay(u);
                }
                else if (u.Ability == "obs_ranger")
                {
                    u.Cooldown = Math.Max(0, u.Cooldown - step);
                    if (u.Cooldown > 0) continue;
                    var targets = ObsTargets(u, u.ObsSpace, 0, true);
                    if (targets.Count == 0) { u.Cooldown = 0.2; continue; }
                    EmitSound("beam");
                    u.Cooldown = ObsAttackDelay(u, true, 1);
                    int limit = 1 + (u.ObsScatter ? (int)(u.Def.ScatterTargets > 0 ? u.Def.ScatterTargets : 2) : 0);
                    for (int t = 0; t < limit && t < targets.Count; t++)
                    {
                        var e = targets[t];
                        if (!e.Alive) continue;
                        double dmg = u.Damage;
                        if (e.MarkTimer > 0 && !e.Def.MarkImmune) dmg *= 1 + e.MarkAmount;
                        if (FactionHas("third") && e.MarkTimer > 0 && !e.Def.MarkImmune) dmg *= 1.2;
                        DamageEnemy(e, dmg);
                        if (e.Alive && !e.Def.MarkImmune)
                        {
                            e.MarkTimer = Math.Max(e.MarkTimer, (u.Def.MarkTime > 0 ? u.Def.MarkTime : 2.8) * 1.3);
                            e.MarkAmount = Math.Max(e.MarkAmount, u.Def.Mark > 0 ? u.Def.Mark : 0.2);
                        }
                    }
                }
                else if (u.Ability == "obs_freq")
                {
                    u.Cooldown = Math.Max(0, u.Cooldown - step);
                    if (u.Cooldown > 0) continue;
                    var targets = ObsTargets(u, false, u.ObsSpace ? 1 : 0, u.ObsScatter);
                    if (targets.Count == 0) { u.Cooldown = 0.2; continue; }
                    EmitSound("beam");
                    u.Cooldown = ObsAttackDelay(u, false, 1);
                    foreach (var e in targets)
                    {
                        if (!e.Alive) continue;
                        DamageEnemy(e, u.Damage);
                        if (!e.Def.ControlImmune)
                        {
                            e.SlowTimer = Math.Max(e.SlowTimer, u.Def.ObsSlowTime > 0 ? u.Def.ObsSlowTime : 3);
                            e.SlowFactor = Math.Max(e.SlowFactor, u.Def.ObsSlow > 0 ? u.Def.ObsSlow : 0.5);
                            e.DamageDebuffTimer = Math.Max(e.DamageDebuffTimer, u.Def.ObsDebuffTime > 0 ? u.Def.ObsDebuffTime : 3);
                            e.DamageDebuff = Math.Max(e.DamageDebuff, u.Def.ObsDebuff > 0 ? u.Def.ObsDebuff : 0.5);
                        }
                        if (u.ObsHigh && e.Alive)
                            DamageEnemy(e, e.Hp * (u.Def.ObsExecute > 0 ? u.Def.ObsExecute : 0.5));
                    }
                }
                else if (u.Ability == "obs_chrono")
                {
                    u.Cooldown = Math.Max(0, u.Cooldown - step);
                    if (u.Cooldown > 0) continue;
                    var targets = ObsTargets(u, false, u.ObsSpace ? 1 : 0, true);
                    if (targets.Count == 0)
                    {
                        if (TryReviveFromGraveyard(u, u.ObsHigh))
                        {
                            u.Cooldown = ObsAttackDelay(u, true, 0.5);
                            EmitSound("chrono");
                        }
                        continue;
                    }
                    EmitSound("chrono");
                    u.Cooldown = ObsAttackDelay(u, true, 0.5);
                    foreach (var e in targets)
                    {
                        if (!e.Alive) continue;
                        DamageEnemy(e, 1);
                        if (u.ObsHigh && e.Alive) DamageEnemy(e, e.Hp * 0.1);
                        if (e.Alive && !e.Def.ControlImmune)
                            TemporalWarpEnemy(e, u.ObsSpace, u.Def.RewindTime > 0 ? u.Def.RewindTime : 5);
                    }
                }
                else if (u.Ability == "obs_space")
                {
                    var victims = ObsSpaceVictims(u);
                    u.Cooldown = Math.Max(0, u.Cooldown - step);
                    if (u.Cooldown <= 0 && victims.Count > 0)
                    {
                        EmitSound("chrono");
                        foreach (var e in victims) if (e.Alive) DamageEnemy(e, 1);
                        u.Cooldown = ObsAttackDelay(u, false, 0.4);
                    }
                    else if (victims.Count == 0) u.Cooldown = 0.2;
                    if (u.ObsHigh)
                    {
                        u.HighDecayTimer -= step;
                        if (u.HighDecayTimer <= 0)
                        {
                            u.HighDecayTimer = u.Def.HighDecayInterval > 0 ? u.Def.HighDecayInterval : 1;
                            foreach (var e in victims) if (e.Alive) DamageEnemy(e, e.Hp * 0.1);
                        }
                    }
                    else u.HighDecayTimer = u.Def.HighDecayInterval > 0 ? u.Def.HighDecayInterval : 1;
                }
            }
        }

        private void UpdateMixedTechInstability(double step)
        {
            var techs = new List<CanonicalUnit>();
            var types = new HashSet<string>();
            foreach (var u in Units)
            {
                if (!u.Alive) continue;
                if (u.Ability != "chaos_infinite_energy"
                    && u.Ability != "chaos_singularity_device"
                    && u.Ability != "chaos_curvature_collector") continue;
                techs.Add(u);
                types.Add(u.Ability);
            }
            if (types.Count <= 1) return;
            foreach (var u in techs)
            {
                u.Hp -= 100 * step;
                u.LastDamagedAt = Time;
            }
        }

        private void UpdateRadianceWaves(CanonicalUnit u, double step)
        {
            if (u.RadWaves.Count == 0) return;
            foreach (var wave in u.RadWaves)
            {
                wave.Age = Math.Min(wave.Duration, wave.Age + step);
                while (wave.TickTimer <= wave.Age + 1e-9)
                {
                    double tickRadius = Math.Min(wave.MaxRadius, .5 + 2 * wave.TickTimer);
                    foreach (var e in Enemies)
                    {
                        if (!e.Alive || wave.Hit.Contains(e.Id)) continue;
                        double dr = e.Row - wave.Row, dc = e.ColF - wave.Col;
                        if (dr * dr + dc * dc > (tickRadius + .12) * (tickRadius + .12)) continue;
                        wave.Hit.Add(e.Id);
                        DamageEnemy(e, wave.Damage);
                        if (e.Alive && e.Id == wave.PrimaryId && HasMod(u, "blindspore"))
                        {
                            e.SlowTimer = Math.Max(e.SlowTimer, 3);
                            e.SlowFactor = Math.Max(e.SlowFactor, .45);
                        }
                    }
                    wave.TickTimer += .25;
                }
                if (wave.Age >= wave.Duration - 1e-9) wave.Done = true;
            }
            u.RadWaves.RemoveAll(w => w.Done);
        }

        private void UpdateArkRadPurge(CanonicalUnit u, double step)
        {
            if (u.Level < 2) return;
            u.AbilityTimer -= step;
            if (u.AbilityTimer > 0) return;
            u.AbilityTimer = u.Level >= 4 ? .8 : u.Level >= 3 ? 1.4 : 2.2;
            double range = Math.Max(0, u.Range);
            double centerRow = u.Row, centerCol = u.Col;
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    if (!Cells[r, c].Prion) continue;
                    double dr = r - centerRow, dc = c - centerCol;
                    if (dr * dr + dc * dc > (range + .05) * (range + .05)) continue;
                    ClearPrion(r, c);
                    Cells[r, c].PrionBlockUntil = Time + 2;
                    if (u.Level < 4) return;
                }
        }

        private void UpdateArkWall(CanonicalUnit u, double step)
        {
            if (!InBounds(u.Row, u.Col, Rows, Cols)) return;
            Cells[u.Row, u.Col].PrionBlockUntil = Time + 1;
            ClearPrion(u.Row, u.Col);
            if (u.Level < 2) return;
            u.AbilityTimer -= step;
            if (u.AbilityTimer > 0) return;
            u.AbilityTimer = 1.0;
            if (u.Level >= 4) PurgeRotArea(u, 2, true);
            else if (u.Level >= 3)
            {
                PurgeRotArea(u, 1, true);
                PurgeRotArea(u, 2, false);
            }
            else PurgeRotArea(u, 2, false);
        }

        private void PurgeRotArea(CanonicalUnit u, int radius, bool all)
        {
            for (int r = Math.Max(0, u.Row - radius); r <= Math.Min(Rows - 1, u.Row + radius); r++)
                for (int c = Math.Max(0, u.Col - radius); c <= Math.Min(Cols - 1, u.Col + radius); c++)
                {
                    if (!Cells[r, c].Prion) continue;
                    ClearPrion(r, c);
                    Cells[r, c].PrionBlockUntil = Time + 2;
                    if (!all) return;
                }
        }

        private void TemporalWarpEnemy(CanonicalEnemy e, bool space, double seconds)
        {
            if (e.Def.ControlImmune) return;
            if (space)
            {
                e.ColF = Cols + 0.45;
                e.PosRow = e.Row; e.DriftRow = 0; e.DriftCol = 0;
                if (e.EatLeft >= 0) { e.EatTarget = null; e.EatLeft = -1; }
                return;
            }
            for (int i = 0; i < e.History.Count; i++)
            {
                var h = e.History[i];
                if (Time - h.T > seconds + 0.9) continue;
                e.Row = Math.Max(0, Math.Min(Rows - 1, h.Row));
                e.ColF = h.ColF;
                e.PosRow = e.Row; e.DriftRow = 0; e.DriftCol = 0;
                if (e.EatLeft >= 0) { e.EatTarget = null; e.EatLeft = -1; }
                return;
            }
        }

        private bool TryReviveFromGraveyard(CanonicalUnit observer, bool fullHp)
        {
            int rowRadius = observer.ObsSpace ? 1 : 0;
            var candidates = new List<GraveyardRecord>();
            for (int i = Graveyard.Count - 1; i >= 0; i--)
            {
                var record = Graveyard[i];
                if (Math.Abs(record.Row - observer.Row) > rowRadius) continue;
                if (record.Col <= observer.Col + 0.02 || record.Col > observer.Col + observer.Range) continue;
                candidates.Add(record);
            }
            if (candidates.Count == 0) return false;
            var pick = candidates[Math.Min(candidates.Count - 1, (int)(NextRand() * candidates.Count))];
            var def = GameData.Card(pick.CardId);
            if (def == null) { Graveyard.Remove(pick); return false; }
            int size = Math.Max(1, (int)Math.Round(def.Footprint));
            var columns = new List<int>();
            for (int col = 0; col < Cols; col++)
            {
                bool free = true;
                for (int dr = 0; dr < size && free; dr++)
                    for (int dc = 0; dc < size; dc++)
                    {
                        int r = pick.Row + dr, c = col + dc;
                        if (!InBounds(r, c, Rows, Cols) || UnitAtCell(r, c) != null) { free = false; break; }
                        foreach (var e in Enemies)
                            if (e.Alive && e.Row == r && Math.Abs(e.ColF - c) <= 0.85) { free = false; break; }
                        if (!free) break;
                    }
                if (free) columns.Add(col);
            }
            if (columns.Count == 0) return false;
            int chosen = pick.Col;
            if (!columns.Contains(chosen))
            {
                chosen = columns[0];
                foreach (var candidate in columns)
                    if (Math.Abs(candidate - pick.Col) < Math.Abs(chosen - pick.Col)) chosen = candidate;
            }
            Graveyard.Remove(pick);
            var unit = new CanonicalUnit
            {
                Id = NextEntityId++, CardId = def.Id, Def = def, Ability = def.Ability,
                Row = pick.Row, Col = chosen, Size = size, Hp = 1, MaxHp = def.Hp,
                Damage = def.Dmg, Interval = def.Interval, Range = def.Range,
                LastDamagedAt = Time, Cooldown = 0.35,
                BaseImmuneReality = def.ImmuneReality, ImmuneReality = def.ImmuneReality,
                EnergyActive = !(EnergyBrownout && (def.EnergyPerSecond < 0 || def.Ability == "obs_curvature"))
            };
            Units.Add(unit);
            RefreshPlantSynergy();
            unit.Hp = Math.Max(1, Math.Round(unit.MaxHp * (fullHp ? 1.0 : 0.5)));
            unit.Cooldown = Math.Min(1.0, unit.Def.Interval > 0 ? unit.Def.Interval : 1.0);
            return true;
        }

        private List<CanonicalEnemy> ObsTargets(CanonicalUnit u, bool circular, int rowRadius, bool all)
        {
            var list = new List<CanonicalEnemy>();
            double posCol = u.Col;
            foreach (var e in Enemies)
            {
                if (!e.Alive) continue;
                if (circular)
                {
                    double dr = e.Row - u.Row, dc = e.ColF - posCol;
                    if (dr * dr + dc * dc <= (u.Range + 0.08) * (u.Range + 0.08)) list.Add(e);
                }
                else if (Math.Abs(e.Row - u.Row) <= rowRadius
                    && e.ColF >= posCol + 0.02 && e.ColF <= posCol + u.Range + 0.08)
                    list.Add(e);
            }
            list.Sort((a, b) => a.ColF.CompareTo(b.ColF));
            if (!all && list.Count > 1) list.RemoveRange(1, list.Count - 1);
            return list;
        }

        private List<CanonicalEnemy> ObsSpaceVictims(CanonicalUnit u)
        {
            var list = new List<CanonicalEnemy>();
            int rowRadius = u.ObsSpace ? (int)u.Def.SpaceRowRadius : (int)(u.Def.AreaRadius > 0 ? u.Def.AreaRadius : 2);
            foreach (var e in Enemies)
            {
                if (!e.Alive) continue;
                if (Math.Abs(e.Row - u.Row) > rowRadius) continue;
                if (!u.ObsSpace)
                {
                    int ec = Math.Max(0, Math.Min(Cols - 1, (int)Math.Round(e.ColF)));
                    if (Math.Abs(ec - u.Col) > rowRadius) continue;
                }
                list.Add(e);
            }
            return list;
        }

        private static double ObsAttackDelay(CanonicalUnit u, bool highHaste, double scatterMul)
        {
            double interval = AttackDelay(u);
            if (highHaste && u.ObsHigh)
                interval /= 1 + (u.Def.HighEnergyHaste > 0 ? u.Def.HighEnergyHaste : 1);
            if (u.ObsScatter) interval *= scatterMul;
            return Math.Max(0.08, interval);
        }

        private static double AttackDelay(CanonicalUnit u)
        {
            double delay = u.Interval * (u.SuppressTimer > 0 ? 1.2 : 1.0);
            if (u.HasteTimer > 0) delay /= 1 + u.HasteBonus;
            return Math.Max(0.08, delay);
        }

        private CanonicalEnemy FindForwardTarget(CanonicalUnit u, int row, double range)
        {
            CanonicalEnemy best = null;
            foreach (var e in Enemies)
            {
                if (!e.Alive || e.Row != row) continue;
                double gap = e.ColF - (u.Col);
                if (gap < -0.3 || gap > range) continue;
                if (best == null || e.ColF < best.ColF) best = e;
            }
            return best;
        }

        private void FireProjectile(CanonicalUnit u, CanonicalEnemy target, double damage)
        {
            double startCol = u.Col;
            double dr = target.Row - u.Row;
            double dc = target.ColF - startCol;
            double dist = Math.Sqrt(dr * dr + dc * dc);
            if (dist < 0.01) dist = 0.01;
            Projectiles.Add(new CanonicalProjectile
            {
                Id = NextEntityId++, Row = u.Row, RowF = u.Row, Col = startCol,
                DirRow = dr / dist, DirCol = dc / dist, MaxTravel = dist, Damage = damage,
                SourceCard = u.CardId, SourceUnitId = u.Id
            });
            EmitSound(u.Def.Faction == "plant" ? "spore" : "shot");
        }

        private bool QueueMultiVolley(CanonicalUnit u, WebCell cell)
        {
            int n = Math.Max(0, Math.Min(8, u.SynergyLevel));
            int heads = 2 + (int)Math.Round(n / 2.0, MidpointRounding.AwayFromZero) + (n == 8 ? 1 : 0);
            var candidates = MultiShooterCandidates(u);
            if (candidates.Count == 0) return false;
            var assignments = new List<CanonicalEnemy>();
            if (candidates.Count == 1)
            {
                for (int i = 0; i < heads; i++) assignments.Add(candidates[0]);
            }
            else if (candidates.Count >= heads)
            {
                for (int i = 0; i < heads; i++) assignments.Add(candidates[i]);
            }
            else
            {
                int per = heads / candidates.Count;
                int rem = heads % candidates.Count;
                for (int i = 0; i < candidates.Count; i++)
                {
                    int count = per + (i == 0 ? rem : 0);
                    for (int k = 0; k < count; k++) assignments.Add(candidates[i]);
                }
            }
            double dmg = u.Damage;
            if (!cell.Prion && FactionHas("plant")) dmg *= 1.2;
            for (int i = 0; i < assignments.Count; i++)
                PendingShots.Add(new PendingShot { Unit = u, Target = assignments[i], Delay = 0.15 * i, Damage = dmg });
            EmitSound("spore");
            return true;
        }

        private List<CanonicalEnemy> MultiShooterCandidates(CanonicalUnit u)
        {
            int n = Math.Max(0, Math.Min(8, u.SynergyLevel));
            int halfRows = n == 8 ? 2 : 1;
            var candidates = new List<CanonicalEnemy>();
            foreach (var e in Enemies)
            {
                if (!e.Alive) continue;
                if (Math.Abs(e.Row - u.Row) > halfRows) continue;
                double gap = e.ColF - (u.Col);
                if (gap < -0.3 || gap > u.Range) continue;
                candidates.Add(e);
            }
            candidates.Sort((a, b) =>
            {
                double ga = a.ColF - (u.Col), gb = b.ColF - (u.Col);
                int cmp = ga.CompareTo(gb);
                return cmp != 0 ? cmp : a.Id.CompareTo(b.Id);
            });
            return candidates;
        }

        private void UpdatePendingShots(double step)
        {
            if (PendingShots.Count == 0) return;
            var keep = new List<PendingShot>();
            foreach (var shot in PendingShots)
            {
                shot.Delay -= step;
                if (shot.Delay > 0) { keep.Add(shot); continue; }
                if (shot.Unit == null || !shot.Unit.Alive || !Units.Contains(shot.Unit)) continue;
                if (shot.Target == null || !shot.Target.Alive)
                {
                    var candidates = MultiShooterCandidates(shot.Unit);
                    shot.Target = candidates.Count > 0 ? candidates[0] : null;
                }
                if (shot.Target != null) FireProjectile(shot.Unit, shot.Target, shot.Damage);
            }
            PendingShots.Clear(); PendingShots.AddRange(keep);
        }

        private void TryReclaim(CanonicalUnit u)
        {
            double radius = u.Def.ReclaimRadius > 0 ? u.Def.ReclaimRadius : 2.5;
            for (int i = 0; i < Corpses.Count; i++)
            {
                var corpse = Corpses[i];
                double rr = corpse.Row - u.Row, rc = corpse.Col - u.Col;
                if (rr * rr + rc * rc > radius * radius) continue;
                int added = 0;
                bool hadMods = corpse.Mods.Count > 0;
                foreach (var modId in corpse.Mods) if (AddModPart(modId)) added++;
                Corpses.RemoveAt(i);
                if (hadMods && added > 0)
                {
                    StatPartsCollected += added;
                    Energy += u.Def.ReclaimEnergy > 0 ? u.Def.ReclaimEnergy : 8;
                }
                return;
            }
            int max = u.Def.RotClearMax > 0 ? (int)u.Def.RotClearMax : 2;
            int cleared = 0;
            for (int r = 0; r < Rows && cleared < max; r++)
                for (int c = 0; c < Cols && cleared < max; c++)
                {
                    if (!Cells[r, c].Prion) continue;
                    double dr = r - u.Row, dc = c - u.Col;
                    if (dr * dr + dc * dc > radius * radius) continue;
                    if (ClearPrion(r, c))
                    {
                        cleared++;
                        Energy += u.Def.RotClearEnergy > 0 ? u.Def.RotClearEnergy : 3;
                    }
                }
        }

        private void EnemyDamages(CanonicalEnemy e, CanonicalUnit blocker, double step)
        {
            double eatThreshold = (e.Def.Threshold > 0 ? e.Def.Threshold : 0.1)
                + ((!string.IsNullOrEmpty(blocker.ModG) || !string.IsNullOrEmpty(blocker.ModM)) ? 0.044 : 0);
            if (e.Def.Eat && blocker.Hp < blocker.MaxHp * eatThreshold)
            {
                e.EatLeft = e.Def.EatTime > 0 ? e.Def.EatTime : 2.2;
                e.EatTarget = blocker;
                EmitSound("eat");
                return;
            }
            e.AttackCooldown -= step;
            if (e.AttackCooldown <= 0)
            {
                double damage = e.Damage * Math.Max(0, 1 - Math.Max(0, Math.Min(0.9, e.DamageDebuff)));
                if (e.WeakenTimer > 0) damage *= 0.7;
                if (e.Def.Siege > 0 && blocker.MaxHp >= 350) damage *= e.Def.Siege;
                if (e.BlockedTime > 12) damage *= Math.Min(4, 1 + (e.BlockedTime - 12) * 0.09);
                if (HasMod(blocker, "photoskin")) damage *= 1.35;
                DamageUnit(blocker, damage);
                e.AttackCooldown = e.Interval;
            }
        }

        public bool TryExciseCorpseAt(int row, int col)
        {
            for (int i = 0; i < Corpses.Count; i++)
            {
                if (Corpses[i].Row != row || Corpses[i].Col != col) continue;
                if (Energy < ExciseCost) return false;
                Energy -= ExciseCost;
                Corpses.RemoveAt(i);
                EmitSound("excise");
                return true;
            }
            return false;
        }

        public bool RecallUnitAt(int row, int col)
        {
            var unit = UnitAtCell(row, col);
            return unit != null && BenchUnit(unit.Id);
        }

        public bool BenchUnit(int unitId)
        {
            if (Phase != SimPhase.Prep && Phase != SimPhase.Wave)
            { LastError = "当前阶段不能调整备战席"; return false; }
            int index = -1;
            for (int i = 0; i < Units.Count; i++)
                if (Units[i].Alive && Units[i].Id == unitId) { index = i; break; }
            if (index < 0) { LastError = "这个单位不在战场上"; return false; }
            var unit = Units[index];
            Units.RemoveAt(index);
            PendingShots.RemoveAll(p => p.Unit == unit);
            foreach (var e in Enemies)
            {
                if (e.EatTarget == unit) { e.EatTarget = null; e.EatLeft = -1; }
                if (e.ExecuteTarget == unit) { e.ExecuteTarget = null; e.ExecuteLock = 0; }
            }
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    if (Cells[r, c].VineOwner == unit.Id.ToString()) Cells[r, c].VineOwner = null;
            unit.VineSpring = 0;
            unit.PhaseTimer = 0;
            unit.ImmuneReality = unit.BaseImmuneReality;
            unit.HighDecayTimer = 0;
            unit.EmpActivationTimer = 0;
            unit.MoveDuration = 0;
            unit.MovePath.Clear();
            Bench.Insert(0, unit);
            while (Bench.Count > BenchCap)
            {
                var removed = Bench[Bench.Count - 1];
                Bench.RemoveAt(Bench.Count - 1);
                removed.Hp = 0;
            }
            RefreshPlantSynergy();
            LastError = "";
            EmitSound("select");
            return true;
        }

        public bool TryDeployBench(int unitId, int row, int col)
        {
            if (Phase != SimPhase.Prep && Phase != SimPhase.Wave)
            { LastError = "当前阶段不能重新部署"; return false; }
            int index = -1;
            for (int i = 0; i < Bench.Count; i++) if (Bench[i].Id == unitId) { index = i; break; }
            if (index < 0) { LastError = "先选择一个备战席单位"; return false; }
            var unit = Bench[index];
            var def = unit.Def;
            int size = Math.Max(1, unit.Size);
            if (!InBounds(row, col, Rows, Cols)) { LastError = "目标不在草坪上"; return false; }
            var cells = new List<int[]>();
            foreach (var cell in Footprint(row, col, size))
            {
                if (!InBounds(cell[0], cell[1], Rows, Cols))
                { LastError = "完整菱形占地超出草坪边界"; return false; }
                cells.Add(cell);
            }
            if (FactionHas("plant") && def.Faction == "plant")
                foreach (var cell in cells)
                    if (Cells[cell[0], cell[1]].Terrain != WebTerrain.Root)
                    { LastError = "共生单位只能种在根系格上，先让根系延伸过来"; return false; }
            bool allowPrion = FactionHas("human") && def.CorruptDeployE > 0
                && ELevel >= (int)def.CorruptDeployE;
            foreach (var cell in cells)
            {
                if (Cells[cell[0], cell[1]].Prion && !allowPrion)
                { LastError = "腐化格无法部署，先净化"; return false; }
                if (UnitAtCell(cell[0], cell[1]) != null)
                { LastError = size > 1 ? "完整菱形占地内有单位" : "该格已有单位"; return false; }
                if (def.Category == "build")
                    foreach (var e in Enemies)
                        if (e.Alive && e.Row == cell[0] && Math.Abs(e.ColF - cell[1]) < 0.8)
                        { LastError = "敌人正在该格上，建筑无法放置"; return false; }
            }
            Bench.RemoveAt(index);
            unit.Row = row; unit.Col = col;
            unit.Cooldown = Math.Max(unit.Cooldown, 0.2);
            unit.EnergyActive = !(EnergyBrownout && (def.EnergyPerSecond < 0 || def.Ability == "obs_curvature"));
            unit.LastDamagedAt = Time;
            Units.Add(unit);
            RefreshPlantSynergy();
            if (def.RootRadius > 0) GrowRoots(row, col, def.RootRadius);
            if (def.Ability == "ark_wall")
            {
                ClearPrion(row, col);
                Cells[row, col].PrionBlockUntil = Time + 1000000;
            }
            if (def.Ability == "sym_rooter" || def.Ability == "sym_weaver")
            {
                PaintPlantVines(unit);
                unit.VineCooldown = 1.0;
            }
            LastError = "";
            EmitSound("place");
            return true;
        }

        private static double MovePathLength(List<MovePoint> points)
        {
            double total = 0;
            for (int i = 1; i < points.Count; i++)
            {
                double dr = points[i].Row - points[i - 1].Row;
                double dc = points[i].Col - points[i - 1].Col;
                total += Math.Sqrt(dr * dr + dc * dc);
            }
            return total;
        }

        private static void AddMovePoint(List<MovePoint> points, MovePoint point)
        {
            if (points.Count > 0)
            {
                var last = points[points.Count - 1];
                if (Math.Abs(last.Row - point.Row) < 1e-9 && Math.Abs(last.Col - point.Col) < 1e-9) return;
            }
            points.Add(point);
        }

        private static List<MovePoint> BuildMovePath(double fromRow, double fromCol, int toRow, int toCol)
        {
            var start = new MovePoint(fromRow, fromCol);
            int originRow = (int)Math.Floor(fromRow + .5), originCol = (int)Math.Floor(fromCol + .5);
            var exits = new MovePoint[]
            {
                new MovePoint(originRow - .5, originCol - .5), new MovePoint(originRow - .5, originCol + .5),
                new MovePoint(originRow + .5, originCol + .5), new MovePoint(originRow + .5, originCol - .5)
            };
            var entries = new MovePoint[]
            {
                new MovePoint(toRow - .5, toCol - .5), new MovePoint(toRow - .5, toCol + .5),
                new MovePoint(toRow + .5, toCol + .5), new MovePoint(toRow + .5, toCol - .5)
            };
            List<MovePoint> best = null;
            double bestLength = double.MaxValue;
            foreach (var exit in exits)
                foreach (var entry in entries)
                {
                    var points = new List<MovePoint>();
                    AddMovePoint(points, start);
                    AddMovePoint(points, exit);
                    var corner = exit;
                    if (Math.Abs(corner.Col - entry.Col) > 1e-9)
                    {
                        corner.Col = entry.Col;
                        AddMovePoint(points, corner);
                    }
                    if (Math.Abs(corner.Row - entry.Row) > 1e-9)
                    {
                        corner.Row = entry.Row;
                        AddMovePoint(points, corner);
                    }
                    AddMovePoint(points, new MovePoint(toRow, toCol));
                    double length = MovePathLength(points);
                    if (length < bestLength - 1e-9) { bestLength = length; best = points; }
                }
            if (best == null)
            {
                best = new List<MovePoint> { start, new MovePoint(toRow, toCol) };
            }
            return best;
        }

        public static MovePoint MoveVisualPoint(CanonicalUnit unit, double progress)
        {
            double t = Math.Max(0, Math.Min(1, progress));
            if (unit.MovePath == null || unit.MovePath.Count < 2)
                return new MovePoint(unit.MoveFromRow + (unit.Row - unit.MoveFromRow) * t,
                    unit.MoveFromCol + (unit.Col - unit.MoveFromCol) * t);
            double distance = MovePathLength(unit.MovePath) * t;
            for (int i = 1; i < unit.MovePath.Count; i++)
            {
                var a = unit.MovePath[i - 1];
                var b = unit.MovePath[i];
                double dr = b.Row - a.Row, dc = b.Col - a.Col;
                double length = Math.Sqrt(dr * dr + dc * dc);
                if (length <= 1e-9) continue;
                if (distance <= length)
                {
                    double f = distance / length;
                    return new MovePoint(a.Row + dr * f, a.Col + dc * f);
                }
                distance -= length;
            }
            return unit.MovePath[unit.MovePath.Count - 1];
        }

        private void SyncUnitCellToMovePosition(CanonicalUnit unit, double row, double col)
        {
            var rows = new List<int>();
            var cols = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                int r = i == 0 ? (int)Math.Floor(row + .5) : i == 1 ? (int)Math.Floor(row) : (int)Math.Ceiling(row);
                int c = i == 0 ? (int)Math.Floor(col + .5) : i == 1 ? (int)Math.Floor(col) : (int)Math.Ceiling(col);
                r = Math.Max(0, Math.Min(Rows - 1, r)); c = Math.Max(0, Math.Min(Cols - 1, c));
                if (!rows.Contains(r)) rows.Add(r);
                if (!cols.Contains(c)) cols.Add(c);
            }
            double bestDistance = double.MaxValue;
            int bestRow = unit.Row, bestCol = unit.Col;
            foreach (int r in rows)
                foreach (int c in cols)
                {
                    var other = UnitAtCell(r, c);
                    if (other != null && other != unit) continue;
                    double dr = r - row, dc = c - col;
                    double distance = dr * dr + dc * dc;
                    if (distance < bestDistance) { bestDistance = distance; bestRow = r; bestCol = c; }
                }
            if (bestRow == unit.Row && bestCol == unit.Col) return;
            unit.Row = bestRow; unit.Col = bestCol;
            RefreshPlantSynergy();
        }

        private bool MoveDestinationBlocked(CanonicalUnit unit, int row, int col)
        {
            if (!InBounds(row, col, Rows, Cols)) return true;
            var other = UnitAtCell(row, col);
            if (other != null && other != unit) return true;
            foreach (var walker in Units)
            {
                if (walker == unit || !walker.Alive || walker.MoveDuration <= 0 || walker.MovePath.Count == 0) continue;
                var end = walker.MovePath[walker.MovePath.Count - 1];
                if ((int)Math.Floor(end.Row + .5) == row && (int)Math.Floor(end.Col + .5) == col) return true;
            }
            foreach (var corpse in Corpses)
                if (corpse.Row == row && corpse.Col == col) return true;
            bool allowPrion = FactionHas("human") && unit.Def.CorruptDeployE > 0
                && ELevel >= (int)unit.Def.CorruptDeployE;
            return Cells[row, col].Prion && !allowPrion;
        }

        private bool FindNearestFreeMoveCell(CanonicalUnit unit, int targetRow, int targetCol,
            out int bestRow, out int bestCol)
        {
            bestRow = bestCol = -1;
            double bestDistance = double.MaxValue;
            for (int row = 0; row < Rows; row++)
                for (int col = 0; col < Cols; col++)
                {
                    if (row == targetRow && col == targetCol) continue;
                    bool enemyClaimed = false;
                    foreach (var e in Enemies)
                        if (e.Alive && e.Row == row && Math.Abs(e.ColF - col) < .8) { enemyClaimed = true; break; }
                    if (enemyClaimed) continue;
                    double dr = row - targetRow, dc = col - targetCol;
                    double distance = Math.Sqrt(dr * dr + dc * dc);
                    if (distance > bestDistance + 1e-9) continue;
                    if (MoveDestinationBlocked(unit, row, col)) continue;
                    if (distance < bestDistance - 1e-9)
                    {
                        bestDistance = distance;
                        bestRow = row; bestCol = col;
                    }
                }
            return bestRow >= 0;
        }

        private void UpdateUnitMovement(CanonicalUnit unit)
        {
            if (unit.MoveDuration <= 0) return;
            double elapsed = Math.Max(0, Time - unit.MoveStartTime);
            double t = Math.Min(1, elapsed / unit.MoveDuration);
            var pos = MoveVisualPoint(unit, t);
            SyncUnitCellToMovePosition(unit, pos.Row, pos.Col);
            if (unit.MovePath.Count > 0)
            {
                var end = unit.MovePath[unit.MovePath.Count - 1];
                int destRow = (int)Math.Floor(end.Row + .5);
                int destCol = (int)Math.Floor(end.Col + .5);
                if (MoveDestinationBlocked(unit, destRow, destCol))
                {
                    int freeRow, freeCol;
                    unit.MoveDuration = 0;
                    if (FindNearestFreeMoveCell(unit, destRow, destCol, out freeRow, out freeCol))
                    {
                        unit.MoveFromRow = (int)Math.Floor(pos.Row + .5);
                        unit.MoveFromCol = (int)Math.Floor(pos.Col + .5);
                        double directRow = freeRow - pos.Row, directCol = freeCol - pos.Col;
                        double speed = unit.Def.MoveSpeed > 0 ? unit.Def.MoveSpeed : .5;
                        unit.MoveStartTime = Time;
                        unit.MoveDuration = Math.Max(.12, Math.Sqrt(directRow * directRow + directCol * directCol) / speed);
                        unit.MovePath = BuildMovePath(pos.Row, pos.Col, freeRow, freeCol);
                        return;
                    }
                    unit.MovePath.Clear();
                    RefreshPlantSynergy();
                    return;
                }
            }
            if (t >= 1 - 1e-12)
            {
                int endRow = (int)Math.Floor(pos.Row + .5), endCol = (int)Math.Floor(pos.Col + .5);
                var occupant = UnitAtCell(endRow, endCol);
                if (occupant == null || occupant == unit) { unit.Row = endRow; unit.Col = endCol; }
                unit.MoveDuration = 0;
                unit.MovePath.Clear();
                RefreshPlantSynergy();
            }
        }

        public bool OrderUnitMove(int unitId, int row, int col)
        {
            if (Phase != SimPhase.Prep && Phase != SimPhase.Wave)
            { LastError = "当前阶段不能移动"; return false; }
            CanonicalUnit unit = null;
            foreach (var u in Units) if (u.Alive && u.Id == unitId) { unit = u; break; }
            if (unit == null) { LastError = "这个单位不在战场上"; return false; }
            if (unit.Def.MoveSpeed <= 0) { LastError = "该单位不能移动"; return false; }
            if (Time < unit.MoveStartTime + unit.MoveDuration)
            { LastError = "该单位正在移动"; return false; }
            if (unit.Row == row && unit.Col == col)
            { LastError = "已经在该格"; return false; }
            if (!InBounds(row, col, Rows, Cols)) { LastError = "目标不在草坪上"; return false; }
            int size = Math.Max(1, unit.Size);
            foreach (var cell in Footprint(row, col, size))
            {
                if (!InBounds(cell[0], cell[1], Rows, Cols))
                { LastError = "完整菱形占地超出草坪边界"; return false; }
                var other = UnitAtCell(cell[0], cell[1]);
                if (other != null && other != unit)
                { LastError = "该格已有友方单位"; return false; }
                foreach (var corpse in Corpses)
                    if (corpse.Row == cell[0] && corpse.Col == cell[1])
                    { LastError = "该格有残骸"; return false; }
                bool allowPrion = FactionHas("human") && unit.Def.CorruptDeployE > 0
                    && ELevel >= (int)unit.Def.CorruptDeployE;
                if (Cells[cell[0], cell[1]].Prion && !allowPrion)
                { LastError = "该格已被腐化"; return false; }
            }
            foreach (var walker in Units)
            {
                if (walker == unit || !walker.Alive || walker.MoveDuration <= 0 || walker.MovePath.Count == 0) continue;
                var end = walker.MovePath[walker.MovePath.Count - 1];
                int endRow = (int)Math.Floor(end.Row + .5), endCol = (int)Math.Floor(end.Col + .5);
                if (Math.Abs(endRow - row) < size && Math.Abs(endCol - col) < size)
                { LastError = "该格已被其他友方单位预定"; return false; }
            }
            int fromRow = unit.Row, fromCol = unit.Col;
            double direct = Math.Sqrt((row - fromRow) * (row - fromRow) + (col - fromCol) * (col - fromCol));
            double speed = unit.Def.MoveSpeed > 0 ? unit.Def.MoveSpeed : .5;
            unit.MoveFromRow = fromRow; unit.MoveFromCol = fromCol;
            unit.MoveStartTime = Time; unit.MoveDuration = Math.Max(.12, direct / speed);
            unit.MovePath = BuildMovePath(fromRow, fromCol, row, col);
            LastError = "";
            return true;
        }

        private void UpdateModForger(CanonicalEnemy e, double step)
        {
            var def = e.Def;
            e.ForgeTimer -= step;
            if (e.ForgeTimer > 0) return;
            e.ForgeTimer += def.ForgeInterval > 0 ? def.ForgeInterval : 6;
            double radius = def.ForgeRadius > 0 ? def.ForgeRadius : 2.5;
            int capacity = (e.Elite || def.Elite || def.Id == "gearhost") ? 2 : 1;
            int maxForged = def.ForgeMaxMods > 0 ? (int)def.ForgeMaxMods : 2;
            if (e.ForgedMods.Count < maxForged && e.Inherited.Count < capacity)
            {
                Corpse chosen = null;
                double best = double.MaxValue;
                foreach (var c in Corpses)
                {
                    if (c.Life <= 0 || c.Mods.Count == 0) continue;
                    double dist = Math.Sqrt((c.Row - e.Row) * (c.Row - e.Row)
                        + (c.Col - e.ColF) * (c.Col - e.ColF));
                    if (dist > radius + 1e-9 || dist >= best) continue;
                    string available = null;
                    foreach (var id in c.Mods)
                        if (GameData.Mod(id) != null && !e.Inherited.Contains(id)) { available = id; break; }
                    if (available == null) continue;
                    best = dist; chosen = c;
                }
                if (chosen != null)
                {
                    var pool = new List<string>();
                    foreach (var id in chosen.Mods)
                        if (GameData.Mod(id) != null && !e.Inherited.Contains(id)) pool.Add(id);
                    if (pool.Count > 0)
                    {
                        string modId = pool[Math.Min(pool.Count - 1, (int)(NextRand() * pool.Count))];
                        e.Inherited.Add(modId);
                        e.ForgedMods.Add(modId);
                        ApplyInheritedMod(e, modId);
                        chosen.Life = 0;
                        EmitSound("mod");
                        StatInherited++;
                        return;
                    }
                }
            }
            double spawnRadius = def.ForgeSpawnRadius > 0 ? def.ForgeSpawnRadius : 1;
            var candidates = new List<CanonicalEnemy>();
            foreach (var other in Enemies)
            {
                if (other == e || !other.Alive || other.Def.Elite || other.ForgedBirth) continue;
                int cap = other.TypeId == "gearhost" ? 2 : 1;
                if (other.Inherited.Count >= cap) continue;
                double dist = Math.Sqrt((other.Row - e.Row) * (other.Row - e.Row)
                    + (other.ColF - e.ColF) * (other.ColF - e.ColF));
                if (dist > spawnRadius + 1e-9) continue;
                bool hasRoom = false;
                foreach (var id in GameData.Mods.Keys)
                    if (!other.Inherited.Contains(id)) { hasRoom = true; break; }
                if (hasRoom) candidates.Add(other);
            }
            if (candidates.Count == 0) return;
            var target = candidates[Math.Min(candidates.Count - 1, (int)(NextRand() * candidates.Count))];
            var modPool = new List<string>();
            foreach (var id in GameData.Mods.Keys)
                if (!target.Inherited.Contains(id)) modPool.Add(id);
            if (modPool.Count == 0) return;
            string forged = modPool[Math.Min(modPool.Count - 1, (int)(NextRand() * modPool.Count))];
            target.Inherited.Add(forged);
            ApplyInheritedMod(target, forged);
            target.ForgedBirth = true;
            EmitSound("inherit");
            StatInherited++;
        }

        private void ApplyObserverDrift(CanonicalEnemy e, double step, double walkSpeed)
        {
            if (Math.Abs(e.DriftRow) > 1e-12) e.DriftRow *= Math.Exp(-6 * step);
            if (Math.Abs(e.DriftCol) > 1e-12) e.DriftCol *= Math.Exp(-6 * step);
            if (e.Def.ControlImmune) { e.DriftRow = 0; e.DriftCol = 0; return; }
            if (!FactionHas("third")) return;
            double accRow, accCol;
            SampleSpatialAcceleration(e.PosRow, e.ColF, out accRow, out accCol);
            if (Math.Abs(accRow) < 1e-12 && Math.Abs(accCol) < 1e-12) return;
            e.DriftRow += accRow * step;
            e.DriftCol += accCol * step;
            double magnitude = Math.Sqrt(e.DriftRow * e.DriftRow + e.DriftCol * e.DriftCol);
            if (magnitude > 3)
            {
                double scale = 3 / magnitude;
                e.DriftRow *= scale; e.DriftCol *= scale;
            }
            if (walkSpeed > 1e-9 && !InsideSpatialCore(e))
            {
                double maxDrift = walkSpeed * .5;
                if (e.DriftCol > maxDrift) e.DriftCol = maxDrift;
            }
            e.PosRow = Math.Max(0, Math.Min(Rows - 1, e.PosRow + e.DriftRow * step));
            e.ColF = Math.Max(-.6, Math.Min(Cols + .6, e.ColF + e.DriftCol * step));
            e.Row = (int)Math.Floor(e.PosRow + .5);
        }

        private void AddSpatialCellAcceleration(int row, int col, ref double accRow, ref double accCol)
        {
            foreach (var u in Units)
            {
                if (!u.Alive || !u.EnergyActive) continue;
                if (u.Ability == "obs_gravity")
                {
                    double radius = u.Def.GravityRadius > 0 ? u.Def.GravityRadius : 2;
                    if (Math.Abs(row - u.Row) > radius || Math.Abs(col - u.Col) > radius) continue;
                    double pull = (u.Def.Pull > 0 ? u.Def.Pull : .7) * 6;
                    accRow += (u.Row - row) * pull;
                    accCol += (u.Col - col) * pull;
                }
                else if (u.Ability == "obs_space")
                {
                    int centerRow = Math.Max(0, Math.Min(Rows - 1, u.Row));
                    int centerCol = Math.Max(0, Math.Min(Cols - 1, u.Col));
                    bool inRange;
                    if (u.ObsSpace)
                    {
                        double rr = u.Def.SpaceRowRadius > 0 ? u.Def.SpaceRowRadius : 2;
                        inRange = row >= centerRow - rr && row <= centerRow + rr;
                    }
                    else
                    {
                        double rr = u.Def.AreaRadius > 0 ? u.Def.AreaRadius : 2;
                        inRange = Math.Abs(row - centerRow) <= rr && Math.Abs(col - centerCol) <= rr;
                    }
                    if (!inRange) continue;
                    accRow += (centerRow - row) * (u.Def.Pull > 0 ? u.Def.Pull : .8) * 6;
                }
            }
            foreach (var lens in GravityLensFields)
            {
                if (lens.ExpiresAt <= Time) continue;
                if (Math.Abs(row - lens.Row) > 2 || Math.Abs(col - lens.Col) > 2) continue;
                accRow += (lens.Row - row) * .6 * 6;
                accCol += (lens.Col - col) * .6 * 6;
            }
        }

        private void SampleSpatialAcceleration(double row, double col, out double accRow, out double accCol)
        {
            accRow = 0; accCol = 0;
            int cellRow = (int)Math.Floor(row + .5), cellCol = (int)Math.Floor(col + .5);
            if (cellRow < 0 || cellRow >= Rows || cellCol < 0 || cellCol >= Cols) return;
            double r = Math.Max(0, Math.Min(Rows - 1, row));
            double c = Math.Max(0, Math.Min(Cols - 1, col));
            int r0 = (int)Math.Floor(r), c0 = (int)Math.Floor(c);
            int r1 = Math.Min(Rows - 1, r0 + 1), c1 = Math.Min(Cols - 1, c0 + 1);
            double tr = r - r0, tc = c - c0;
            double ar00 = 0, ac00 = 0, ar10 = 0, ac10 = 0, ar01 = 0, ac01 = 0, ar11 = 0, ac11 = 0;
            AddSpatialCellAcceleration(r0, c0, ref ar00, ref ac00);
            AddSpatialCellAcceleration(r1, c0, ref ar10, ref ac10);
            AddSpatialCellAcceleration(r0, c1, ref ar01, ref ac01);
            AddSpatialCellAcceleration(r1, c1, ref ar11, ref ac11);
            accRow = ar00 * (1 - tr) * (1 - tc) + ar10 * tr * (1 - tc)
                + ar01 * (1 - tr) * tc + ar11 * tr * tc;
            accCol = ac00 * (1 - tr) * (1 - tc) + ac10 * tr * (1 - tc)
                + ac01 * (1 - tr) * tc + ac11 * tr * tc;
        }

        private bool InsideSpatialCore(CanonicalEnemy e)
        {
            foreach (var u in Units)
            {
                if (!u.Alive || !u.EnergyActive || u.Ability != "obs_gravity") continue;
                double radius = u.Def.SingularityRadius > 0 ? u.Def.SingularityRadius : 1.5;
                double dr = e.PosRow - u.Row, dc = e.ColF - u.Col;
                if (dr * dr + dc * dc <= radius * radius + 1e-6) return true;
            }
            foreach (var lens in GravityLensFields)
            {
                if (lens.ExpiresAt <= Time) continue;
                double dr = e.PosRow - lens.Row, dc = e.ColF - lens.Col;
                if (dr * dr + dc * dc <= 1.5 * 1.5 + 1e-6) return true;
            }
            return false;
        }

        private void UpdateEnemies(double step)
        {
            foreach (var e in Enemies)
            {
                if (!e.Alive) continue;
                UpdateEnemyPassives(e, step);
                if (!e.Alive) continue;
                if (e.StunTimer > 0) { e.StunTimer = Math.Max(0, e.StunTimer - step); e.DriftRow = 0; e.DriftCol = 0; continue; }
                if (e.Def.ForgeInterval > 0 && e.WeakenTimer <= 0) UpdateModForger(e, step);
                if (e.EatLeft >= 0)
                {
                    e.DriftRow = 0; e.DriftCol = 0;
                    e.EatLeft -= step;
                    if (e.EatTarget == null || !e.EatTarget.Alive || e.EatTarget.ImmuneReality)
                    { e.EatTarget = null; e.EatLeft = -1; }
                    else if (e.EatLeft <= 0)
                    {
                        var victim = e.EatTarget;
                        if (victim.RewindCharm && !victim.RewindCharmSpent)
                        {
                            ActivateRewindCharm(victim);
                            e.StunTimer = Math.Max(e.StunTimer, 1.6);
                            e.EatLeft = -1; e.EatTarget = null; e.AttackCooldown = 0.5;
                        }
                        else if (victim.Shield > 0)
                        {
                            victim.Shield -= 1;
                            victim.Hp = Math.Max(1, victim.Hp);
                            e.StunTimer = 1.6;
                            e.EatLeft = -1;
                        }
                        else
                        {
                            InheritFromVictim(e, victim);
                            victim.Hp = 0;
                            e.EatLeft = -1;
                            e.Hp = Math.Min(e.MaxHp, e.Hp + 80);
                            EmitSound("eatDone");
                        }
                    }
                    continue;
                }
                int cell = (int)Math.Floor(e.ColF);
                CanonicalUnit blocker = InBounds(e.Row, cell, Rows, Cols) ? EnemyBlockerAt(e.Row, cell) : null;
                if (blocker != null && e.ColF - cell < 0.55)
                {
                    e.DriftRow = 0; e.DriftCol = 0;
                    e.BlockedTime += step;
                    EnemyDamages(e, blocker, step);
                    continue;
                }
                e.BlockedTime = Math.Max(0, e.BlockedTime - step * 2);
                if (e.Def.Range > 0)
                {
                    CanonicalUnit rangedTarget = SelectAcidTarget(e);
                    if (rangedTarget != null)
                    {
                        e.DriftRow = 0; e.DriftCol = 0;
                        if (e.AttackCooldown <= 0)
                        {
                            e.AttackCooldown = e.Def.RangedInterval > 0 ? e.Def.RangedInterval : e.Interval;
                            double ratio = e.Def.Dmg > 0 ? e.Def.RangedDmg / e.Def.Dmg : 1;
                            double rangedDamage = e.Damage * ratio;
                            if (e.WeakenTimer > 0) rangedDamage *= 0.7;
                            DamageUnit(rangedTarget, rangedDamage);
                            AcidCells.Add(new AcidCell
                            {
                                Row = rangedTarget.Row, Col = rangedTarget.Col, ExpiresAt = Time + (e.Def.AcidTime > 0 ? e.Def.AcidTime : 3),
                                Dps = e.Def.AcidDps > 0 ? e.Def.AcidDps : 6
                            });
                        }
                        continue;
                    }
                }
                double speed = e.Speed;
                if (ActiveUnitCountWith("chaos_singularity_device") > 0) speed *= 0.5;
                if (e.SlowTimer > 0) speed *= Math.Max(0, 1 - Math.Min(0.6, e.SlowFactor));
                if (InBounds(e.Row, cell, Rows, Cols) && Cells[e.Row, cell].VineOwner != null && !e.Def.ControlImmune)
                {
                    double slow = Math.Min(0.6, Cells[e.Row, cell].VineSlow * (1 - e.Def.SlowResist));
                    speed *= Math.Max(0, 1 - slow);
                }
                int roundedCell = Math.Max(0, Math.Min(Cols - 1, (int)Math.Round(e.ColF)));
                if (e.Def.RotFeast && Cells[e.Row, roundedCell].Prion) speed *= 1.3;
                ApplyObserverDrift(e, step, speed);
                e.ColF -= speed * step;
                if (e.ColF < SideLeakCol)
                {
                    Core = Math.Max(0, Core - e.CoreDmg);
                    e.Hp = 0; e.Leaked = true;
                    StatLeaks++;
                    EmitSound("leak");
                }
            }
        }

        private void InheritFromVictim(CanonicalEnemy e, CanonicalUnit victim)
        {
            var pool = new List<string>();
            if (!string.IsNullOrEmpty(victim.ModG)) pool.Add(victim.ModG);
            if (!string.IsNullOrEmpty(victim.ModM)) pool.Add(victim.ModM);
            int capacity = (e.Elite || e.Def.Elite || e.Def.Id == "gearhost") ? 2 : 1;
            int room = Math.Max(0, capacity - e.Inherited.Count);
            pool.RemoveAll(id => e.Inherited.Contains(id));
            int take = Math.Min(room, pool.Count);
            for (int i = 0; i < take; i++)
            {
                int index = Math.Min(pool.Count - 1, (int)(NextRand() * pool.Count));
                var modId = pool[index];
                pool.RemoveAt(index);
                e.Inherited.Add(modId);
                ApplyInheritedMod(e, modId);
            }
            if (take > 0) { EmitSound("inherit"); StatInherited += take; }
        }

        private static void ApplyInheritedMod(CanonicalEnemy e, string modId)
        {
            var mod = GameData.Mod(modId);
            e.MaxHp = JsRound(e.MaxHp * 1.18);
            e.Hp = Math.Min(e.MaxHp, e.Hp + e.MaxHp * 0.18);
            e.Damage *= 1.12;
            e.Speed *= 1.045;
            if (mod == null) return;
            if (mod.InheritRegen > 0) e.Regen += mod.InheritRegen;
            if (mod.InheritInterval > 0) e.Interval = Math.Max(0.4, e.Interval * mod.InheritInterval);
            if (mod.InheritUnitDamage > 0) e.Damage *= mod.InheritUnitDamage;
            if (mod.InheritHp > 0)
            {
                double oldMax = e.MaxHp;
                e.MaxHp = JsRound(e.MaxHp * mod.InheritHp);
                e.Hp = Math.Min(e.MaxHp, e.Hp + JsRound(oldMax * (mod.InheritHp - 1)));
            }
            if (mod.InheritRot > 0) e.RotOnDeath = mod.InheritRot;
        }

        private void UpdateEnemyPassives(CanonicalEnemy e, double step)
        {
            var def = e.Def;
            if (FactionHas("third"))
            {
                e.HistoryTimer -= step;
                if (e.HistoryTimer <= 0)
                {
                    bool crowded = Enemies.Count > 700;
                    e.HistoryTimer += crowded ? 1.2 : 0.75;
                    e.History.Add(new EnemyHistory { T = Time, Row = e.Row, ColF = e.ColF });
                    int cap = crowded ? 5 : 12;
                    while (e.History.Count > cap) e.History.RemoveAt(0);
                }
            }
            if (e.SlowTimer > 0)
            {
                e.SlowTimer = Math.Max(0, e.SlowTimer - step);
                if (e.SlowTimer <= 0) e.SlowFactor = 0;
            }
            if (e.DamageDebuffTimer > 0)
            {
                e.DamageDebuffTimer = Math.Max(0, e.DamageDebuffTimer - step);
                if (e.DamageDebuffTimer <= 0) e.DamageDebuff = 0;
            }
            if (e.WeakenTimer > 0) e.WeakenTimer = Math.Max(0, e.WeakenTimer - step);
            if (e.MarkTimer > 0) e.MarkTimer = Math.Max(0, e.MarkTimer - step);
            if (e.Regen > 0 && e.Hp < e.MaxHp)
                e.Hp = Math.Min(e.MaxHp, e.Hp + e.Regen * step);
            int roundedCell = Math.Max(0, Math.Min(Cols - 1, (int)Math.Round(e.ColF)));
            if (def.RotFeast && Cells[e.Row, roundedCell].Prion && e.Hp < e.MaxHp)
                e.Hp = Math.Min(e.MaxHp, e.Hp + 16 * step);
            if (def.RotInterval > 0)
            {
                e.RotTimer -= step;
                if (e.RotTimer <= 0)
                {
                    e.RotTimer = def.RotInterval;
                    int[] dr = { -1, 1, 0, 0 };
                    int[] dc = { 0, 0, -1, 1 };
                    int placed = 0;
                    for (int k = 0; k < 4 && placed < 2; k++)
                    {
                        int rr = e.Row + dr[k], cc = roundedCell + dc[k];
                        if (AddPrion(rr, cc)) placed++;
                    }
                }
            }
            if (def.PsychicInterval > 0)
            {
                e.PsychicTimer -= step;
                if (e.PsychicTimer <= 0)
                {
                    e.PsychicTimer = def.PsychicInterval;
                    double raw = Math.Round((def.PsychicDamage > 0 ? def.PsychicDamage : 20) * (1 + e.Inherited.Count * 0.2));
                    foreach (var u in Units)
                    {
                        if (!u.Alive || u.ImmuneReality || u.Row != e.Row) continue;
                        if (u.Ability == "sym_trap" && u.SynergyLevel == 0) continue;
                        DamageUnit(u, raw, true);
                    }
                }
            }
            if (def.ExecuteInterval > 0 && e.WeakenTimer <= 0)
            {
                if (e.ExecuteLock > 0)
                {
                    e.ExecuteLock -= step;
                    if (e.ExecuteLock <= 0)
                    {
                        var target = e.ExecuteTarget;
                        e.ExecuteTarget = null;
                        if (target != null && target.Alive && !target.ImmuneReality)
                        {
                            double dmg = Math.Round(target.MaxHp * (def.ExecuteDamage > 0 ? def.ExecuteDamage : 1.0));
                            DamageUnit(target, dmg, true);
                        }
                        e.ExecuteTimer = def.ExecuteInterval;
                    }
                }
                else
                {
                    e.ExecuteTimer -= step;
                    if (e.ExecuteTimer <= 0)
                    {
                        CanonicalUnit chosen = null;
                        foreach (var u in Units)
                        {
                            if (!u.Alive || u.ImmuneReality || u.Row != e.Row) continue;
                            if (Math.Abs(u.Col - e.ColF) > 6) continue;
                            if (chosen == null || u.MaxHp > chosen.MaxHp) chosen = u;
                        }
                        if (chosen == null) e.ExecuteTimer = 1.5;
                        else
                        {
                            e.ExecuteTarget = chosen;
                            e.ExecuteLock = def.ExecuteLock > 0 ? def.ExecuteLock : 1.8;
                        }
                    }
                }
            }
            if (def.JamInterval > 0)
            {
                e.JamTimer -= step;
                if (e.JamTimer <= 0)
                {
                    e.JamTimer = def.JamInterval;
                    double radius = def.JamRadius > 0 ? def.JamRadius : 3.2;
                    foreach (var u in Units)
                    {
                        if (!u.Alive || u.Row != e.Row) continue;
                        if (Math.Abs(u.Col - e.ColF) <= radius) u.SuppressTimer = Math.Max(u.SuppressTimer, 2.4);
                    }
                }
            }
        }

        private CanonicalUnit SelectAcidTarget(CanonicalEnemy e)
        {
            var def = e.Def;
            CanonicalUnit best = null;
            int bestPriority = int.MaxValue;
            double bestDistance = double.MaxValue;
            foreach (var u in Units)
            {
                if (!u.Alive || u.ImmuneReality || u.Row != e.Row) continue;
                double distance = e.ColF - u.Col;
                if (distance < -0.5 || distance > def.Range) continue;
                int priority = u.Def.Category == "build" ? 0
                    : (u.MaxHp <= (def.PriorityMaxHp > 0 ? def.PriorityMaxHp : 300) ? 1 : 2);
                if (priority < bestPriority || (priority == bestPriority && distance < bestDistance))
                {
                    best = u; bestPriority = priority; bestDistance = distance;
                }
            }
            return best;
        }

        private void UpdateAcidCells(double step)
        {
            for (int i = AcidCells.Count - 1; i >= 0; i--)
            {
                var acid = AcidCells[i];
                if (Time >= acid.ExpiresAt) { AcidCells.RemoveAt(i); continue; }
                var u = UnitAtCell(acid.Row, acid.Col);
                if (u != null && u.Alive && !u.ImmuneReality)
                {
                    DamageUnit(u, acid.Dps * step);
                }
            }
        }

        private void UpdateVineNetwork(double step)
        {
            var weavers = new List<CanonicalUnit>();
            foreach (var u in Units) if (u.Alive && u.Ability == "sym_weaver") weavers.Add(u);
            bool anyVine = false;
            for (int r = 0; r < Rows && !anyVine; r++)
                for (int c = 0; c < Cols; c++)
                    if (Cells[r, c].VineOwner != null) { anyVine = true; break; }
            if (weavers.Count == 0 || !anyVine)
            {
                foreach (var e in Enemies) e.VineAttackTimer = 0;
                return;
            }
            int[,] regionOf = new int[Rows, Cols];
            for (int r = 0; r < Rows; r++) for (int c = 0; c < Cols; c++) regionOf[r, c] = -1;
            var regions = new List<List<int[]>>();
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                {
                    if (Cells[r, c].VineOwner == null || regionOf[r, c] >= 0) continue;
                    int rid = regions.Count;
                    var cells = new List<int[]>();
                    var queue = new Queue<int[]>();
                    queue.Enqueue(new[] { r, c });
                    regionOf[r, c] = rid;
                    while (queue.Count > 0)
                    {
                        var cur = queue.Dequeue();
                        cells.Add(cur);
                        for (int dr = -1; dr <= 1; dr++)
                            for (int dc = -1; dc <= 1; dc++)
                            {
                                if (dr == 0 && dc == 0) continue;
                                int rr = cur[0] + dr, cc = cur[1] + dc;
                                if (!InBounds(rr, cc, Rows, Cols)) continue;
                                if (Cells[rr, cc].VineOwner == null || regionOf[rr, cc] >= 0) continue;
                                regionOf[rr, cc] = rid;
                                queue.Enqueue(new[] { rr, cc });
                            }
                    }
                    regions.Add(cells);
                }
            int count = regions.Count;
            var regionWeavers = new List<CanonicalUnit>[count];
            for (int i = 0; i < count; i++) regionWeavers[i] = new List<CanonicalUnit>();
            foreach (var w in weavers)
            {
                int rid = regionOf[w.Row, w.Col];
                if (rid >= 0) regionWeavers[rid].Add(w);
            }
            double[] spring = new double[count];
            double[] cap = new double[count];
            CanonicalUnit[] holder = new CanonicalUnit[count];
            for (int rid = 0; rid < count; rid++)
            {
                foreach (var w in regionWeavers[rid])
                {
                    spring[rid] += w.VineSpring;
                    w.VineSpring = 0;
                    if (w.MaxHp > cap[rid]) cap[rid] = w.MaxHp;
                    if (holder[rid] == null) holder[rid] = w;
                }
            }
            foreach (var e in Enemies)
            {
                if (!e.Alive) continue;
                int rr = e.Row;
                int cc = Math.Max(0, Math.Min(Cols - 1, (int)Math.Round(e.ColF)));
                if (!InBounds(rr, cc, Rows, Cols) || regionOf[rr, cc] < 0 || regionWeavers[regionOf[rr, cc]].Count == 0)
                {
                    e.VineAttackTimer = 0;
                    continue;
                }
                int rid = regionOf[rr, cc];
                CanonicalUnit nearest = null;
                double nearestDistance = double.MaxValue;
                foreach (var w in regionWeavers[rid])
                {
                    double d = Math.Sqrt((w.Row - e.Row) * (w.Row - e.Row) + (w.Col - e.ColF) * (w.Col - e.ColF));
                    if (d < nearestDistance - 1e-9 || (Math.Abs(d - nearestDistance) <= 1e-9 && nearest != null && w.Id < nearest.Id))
                    { nearest = w; nearestDistance = d; }
                }
                e.VineAttackTimer -= step;
                if (e.VineAttackTimer > 1e-9) continue;
                double before = e.Hp;
                DamageEnemy(e, nearest.Damage);
                double dealt = Math.Min(nearest.Damage, Math.Max(0, before));
                if (dealt > 0 && spring[rid] < cap[rid])
                {
                    double ratio = Math.Min(1, (nearest.Def.VineSpringRatio > 0 ? nearest.Def.VineSpringRatio : 0.5)
                        + nearest.Def.SynergySpringRatio * nearest.SynergyLevel);
                    spring[rid] = Math.Min(cap[rid], spring[rid] + dealt * ratio);
                }
                e.VineAttackTimer = AttackDelay(nearest);
            }
            for (int rid = 0; rid < count; rid++)
            {
                if (spring[rid] <= 1e-9 || regionWeavers[rid].Count == 0) continue;
                var patients = new List<CanonicalUnit>();
                foreach (var u in Units)
                {
                    if (!u.Alive || u.Hp >= u.MaxHp) continue;
                    bool onRegion = false;
                    for (int dr = 0; dr < u.Size && !onRegion; dr++)
                        for (int dc = 0; dc < u.Size; dc++)
                        {
                            int rr = u.Row + dr, cc = u.Col + dc;
                            if (InBounds(rr, cc, Rows, Cols) && regionOf[rr, cc] == rid) { onRegion = true; break; }
                        }
                    if (onRegion) patients.Add(u);
                }
                patients.Sort((a, b) =>
                {
                    int cmp = (a.Hp / a.MaxHp).CompareTo(b.Hp / b.MaxHp);
                    if (cmp != 0) return cmp;
                    cmp = a.MaxHp.CompareTo(b.MaxHp);
                    return cmp != 0 ? cmp : a.Id.CompareTo(b.Id);
                });
                foreach (var ally in patients)
                {
                    if (spring[rid] <= 1e-9) break;
                    double missing = ally.MaxHp - ally.Hp;
                    if (missing <= 1e-9) continue;
                    double heal = Math.Min(missing, spring[rid]);
                    ally.Hp += heal;
                    spring[rid] -= heal;
                }
            }
            for (int rid = 0; rid < count; rid++)
            {
                if (holder[rid] != null) holder[rid].VineSpring = spring[rid];
            }
        }

        private void UpdateObserverWorld(double step)
        {
            if (!FactionHas("third")) return;
            obsBeamClock -= step;
            if (obsBeamClock <= 0)
            {
                obsBeamClock += 0.25;
                var nodes = new List<CanonicalUnit>();
                foreach (var u in Units)
                    if (u.Alive && u.Ability == "obs_node") nodes.Add(u);
                for (int a = 0; a < nodes.Count; a++)
                    for (int b = a + 1; b < nodes.Count; b++)
                    {
                        var na = nodes[a]; var nb = nodes[b];
                        double dr = na.Row - nb.Row, dc = na.Col - nb.Col;
                        double range = Math.Min(na.Def.BeamRadius > 0 ? na.Def.BeamRadius : 8,
                            nb.Def.BeamRadius > 0 ? nb.Def.BeamRadius : 8);
                        if (dr * dr + dc * dc > range * range) continue;
                        foreach (var e in Enemies)
                        {
                            if (!e.Alive) continue;
                            double t;
                            if (PointSegmentDistance(e.Row, e.ColF, na.Row, na.Col,
                                nb.Row, nb.Col, out t) > 0.38) continue;
                            DamageEnemy(e, (na.Def.BeamDamage > 0 ? na.Def.BeamDamage : 10));
                        }
                    }
            }
            foreach (var ctrl in Units)
            {
                if (!ctrl.Alive || ctrl.Ability != "obs_gravity") continue;
                double gr = ctrl.Def.GravityRadius > 0 ? ctrl.Def.GravityRadius : 2;
                double sr = ctrl.Def.SingularityRadius > 0 ? ctrl.Def.SingularityRadius : 1.5;
                double ratio = ctrl.Def.DamageRatio > 0 ? ctrl.Def.DamageRatio : 0.1;
                foreach (var e in Enemies)
                {
                    if (!e.Alive) continue;
                    if (Math.Abs(e.Row - ctrl.Row) > gr || Math.Abs(e.ColF - ctrl.Col) > gr) continue;
                    double ddr = e.Row - ctrl.Row, ddc = e.ColF - ctrl.Col;
                    if (ddr * ddr + ddc * ddc <= sr * sr) DamageEnemy(e, e.MaxHp * ratio * step);
                }
            }
            for (int i = GravityLensFields.Count - 1; i >= 0; i--)
            {
                var field = GravityLensFields[i];
                if (field.ExpiresAt <= Time) { GravityLensFields.RemoveAt(i); continue; }
                foreach (var e in Enemies)
                {
                    if (!e.Alive) continue;
                    if (Math.Abs(e.Row - field.Row) > 2 || Math.Abs(e.ColF - field.Col) > 2) continue;
                    e.SlowTimer = Math.Max(e.SlowTimer, 0.25);
                    e.SlowFactor = Math.Max(e.SlowFactor, 0.8);
                    if (Time >= field.NextTick) DamageEnemy(e, e.MaxHp * 0.1);
                }
                if (Time >= field.NextTick) field.NextTick += 0.5;
            }
        }

        private static double MoveToward(double value, double target, double maxDelta)
        {
            if (Math.Abs(target - value) <= maxDelta) return target;
            return value + Math.Sign(target - value) * maxDelta;
        }

        private void UpdateCorpses(double step)
        {
            for (int i = Corpses.Count - 1; i >= 0; i--)
            {
                Corpses[i].Life -= step;
                if (Corpses[i].Life <= 0) Corpses.RemoveAt(i);
            }
        }

        private void UpdateProjectiles(double step)
        {
            if (Projectiles.Count == 0) return;
            var keep = new List<CanonicalProjectile>();
            foreach (var p in Projectiles)
            {
                double advance = Math.Min(5.0 * step, Math.Max(0, p.MaxTravel - p.Traveled));
                double oldRow = p.RowF;
                double oldCol = p.Col;
                double newRow = oldRow + advance * p.DirRow;
                double newCol = p.Col + advance * p.DirCol;
                CanonicalEnemy hit = null;
                double hitT = double.MaxValue;
                foreach (var e in Enemies)
                {
                    if (!e.Alive) continue;
                    double t;
                    double dist = PointSegmentDistance(e.Row, e.ColF, oldRow, oldCol, newRow, newCol, out t);
                    if (dist > 0.36 + 1e-9) continue;
                    if (t < 0) continue;
                    if (hit == null || t < hitT) { hit = e; hitT = t; }
                }
                if (hit != null)
                {
                    double damage = p.Damage;
                    if (hit.Def.EmShield > 0 && p.Row != hit.Row) damage *= 1 - hit.Def.EmShield;
                    if (FactionHas("human") && IsPinned(hit)) damage *= 1.35;
                    if (hit.MarkTimer > 0 && !hit.Def.MarkImmune) damage *= 1 + hit.MarkAmount;
                    if (FactionHas("third") && hit.MarkTimer > 0 && !hit.Def.MarkImmune) damage *= 1.2;
                    var source = UnitById(p.SourceUnitId);
                    if (source != null)
                    {
                        if (HasMod(source, "rootdrill") && hit.Inherited.Count > 0) damage *= 2.2;
                        if (HasMod(source, "blindspore") && hit.Hp > 0)
                        {
                            hit.SlowTimer = Math.Max(hit.SlowTimer, 3.0);
                            hit.SlowFactor = Math.Max(hit.SlowFactor, 0.45);
                        }
                    }
                    DamageEnemy(hit, damage);
                    continue;
                }
                p.RowF = newRow;
                p.Col = newCol;
                p.Traveled += advance;
                if (p.Traveled < p.MaxTravel - 1e-9) keep.Add(p);
            }
            Projectiles.Clear(); Projectiles.AddRange(keep);
        }

        private static double PointSegmentDistance(double pr, double pc,
            double ar, double ac, double br, double bc, out double t)
        {
            double dr = br - ar, dc = bc - ac;
            double len2 = dr * dr + dc * dc;
            if (len2 <= 1e-12) { t = 0; double rr = pr - ar, cc = pc - ac; return Math.Sqrt(rr * rr + cc * cc); }
            t = ((pr - ar) * dr + (pc - ac) * dc) / len2;
            double ct = Math.Max(0, Math.Min(1, t));
            double qr = ar + dr * ct, qc = ac + dc * ct;
            double er = pr - qr, ec = pc - qc;
            return Math.Sqrt(er * er + ec * ec);
        }

        private CanonicalUnit EnemyBlockerAt(int row, int col)
        {
            foreach (var u in Units)
            {
                if (!u.Alive) continue;
                if (u.ImmuneReality) continue;
                if (u.Ability == "sym_trap" && u.SynergyLevel == 0) continue;
                if (u.Row <= row && row < u.Row + u.Size && u.Col <= col && col < u.Col + u.Size) return u;
            }
            return null;
        }

        private CanonicalUnit UnitById(int id)
        {
            foreach (var u in Units) if (u.Id == id) return u;
            return null;
        }

        private static bool HasMod(CanonicalUnit u, string modId)
        {
            return u.ModG == modId || u.ModM == modId;
        }

        private void ProcessDeaths()
        {
            foreach (var e in Enemies)
            {
                if (e.Alive || e.DeathProcessed) continue;
                e.DeathProcessed = true;
                if (!e.Leaked) EmitSound("kill");
                if (!e.Leaked)
                {
                    StatKills++;
                    if (e.Elite || e.Def.Elite) StatElites++;
                }
                if (!e.Leaked && FactionHas("human")) Energy += 6;
                if (!e.Leaked && e.Def.OnDeathPrion)
                {
                    int cell = (int)Math.Floor(e.ColF);
                    AddPrion(e.Row, cell);
                    int extra = (int)e.Def.DeathRot;
                    if (extra > 0 && InBounds(e.Row, cell, Rows, Cols))
                    {
                        int[] dr = { -1, 1, 0, 0 };
                        int[] dc = { 0, 0, -1, 1 };
                        int placed = 0;
                        for (int k = 0; k < 4 && placed < extra; k++)
                            if (AddPrion(e.Row + dr[k], cell + dc[k])) placed++;
                    }
                }
                if (!e.Leaked && e.Inherited.Contains("selfgear"))
                {
                    int cell = (int)Math.Floor(e.ColF);
                    if (InBounds(e.Row, cell, Rows, Cols))
                    {
                        int[] dr = { -1, 1, 0, 0 };
                        int[] dc = { 0, 0, -1, 1 };
                        int placed = 0;
                        for (int k = 0; k < 4 && placed < 3; k++)
                            if (AddPrion(e.Row + dr[k], cell + dc[k])) placed++;
                    }
                }
                if (!e.Leaked && e.Inherited.Count > 0)
                    foreach (var modId in e.Inherited)
                        if (!e.ForgedMods.Contains(modId)) AddModPart(modId);
            }
            Enemies.RemoveAll(e => !e.Alive);
            for (int i = Units.Count - 1; i >= 0; i--)
                if (!Units[i].Alive)
                {
                    var dead = Units[i];
                    if (!dead.CharmBypassed && dead.RewindCharm && !dead.RewindCharmSpent)
                    {
                        dead.Hp = 1;
                        dead.CharmBypassed = false;
                        ActivateRewindCharm(dead);
                        continue;
                    }
                    dead.CharmBypassed = false;
                    EmitSound("unitDown");
                    var mods = new List<string>();
                    if (!string.IsNullOrEmpty(dead.ModG)) mods.Add(dead.ModG);
                    if (!string.IsNullOrEmpty(dead.ModM)) mods.Add(dead.ModM);
                    if (dead.Stability < OverloadThreshold)
                    {
                        foreach (var modId in mods) AddModPart(modId);
                    }
                    else if (mods.Count > 0)
                    {
                        var corpse = new Corpse
                        {
                            Id = NextEntityId++, Row = dead.Row, Col = dead.Col, Name = dead.Def.Name,
                            Life = 12, MaxLife = 12
                        };
                        corpse.Mods.AddRange(mods);
                        Corpses.Add(corpse);
                    }
                    if (mods.Contains("selfgear") && InBounds(dead.Row, dead.Col, Rows, Cols))
                        AddPrion(dead.Row, dead.Col);
                    if (dead.Ability == "ark_wall" && InBounds(dead.Row, dead.Col, Rows, Cols))
                        Cells[dead.Row, dead.Col].PrionBlockUntil = Time;
                    for (int r = 0; r < Rows; r++)
                        for (int c = 0; c < Cols; c++)
                            if (Cells[r, c].VineOwner == dead.Id.ToString()) Cells[r, c].VineOwner = null;
                    if (FactionHas("third"))
                    {
                        Graveyard.Add(new GraveyardRecord { CardId = dead.CardId, Row = dead.Row, Col = dead.Col });
                        if (Graveyard.Count > 48) Graveyard.RemoveAt(0);
                    }
                    Units.RemoveAt(i);
                }
            RefreshPlantSynergy();
        }

        private void CompleteWave()
        {
            var wave = CurrentWave();
            ClearedWave = (int)wave.Id;
            StatWavesCleared++;
            Energy += wave.Reward;
            if (!Endless && WaveIndex >= GameData.Waves.Length - 1)
            {
                Phase = SimPhase.Won;
                EmitSound("win");
                return;
            }
            EmitSound("clear");
            Core = Math.Min(CoreMax, Core + 6);
            WaveIndex += 1;
            Phase = SimPhase.Prep;
            PrepRemaining = 13;
            PrepDuration = 13;
            GrantParts(GameData.PartsPerWave);
            int target = Endless ? EndlessBoardRowsForWave(ClearedWave) : BoardRowsForWave(WaveIndex);
            if (target > Rows) ExpandBoardTo(target);
        }

        private WaveDef CurrentWave()
        {
            if (Endless) return BuildEndlessWave(WaveIndex + 1);
            return GameData.Waves[Math.Min(WaveIndex, GameData.Waves.Length - 1)];
        }

        public static WaveDef BuildEndlessWave(int waveId)
        {
            int id = Math.Max(1, waveId);
            int[] counts = EndlessWaveCounts(id);
            int normal = counts[0];
            string[] pattern = { "crawler", "crawler", "biter", "crawler", "biter", "gearhost" };
            var entries = new WaveEntryDef[normal];
            for (int i = 0; i < normal; i++)
                entries[i] = new WaveEntryDef { Type = pattern[(i + id) % pattern.Length] };
            if (id >= 4 && normal > 0)
            {
                int acid = Math.Min(normal, (int)JsRound(normal * 0.12));
                for (int k = 0; k < acid; k++)
                {
                    int index = Math.Min(normal - 1, (int)Math.Floor((k + 0.5) * normal / acid));
                    entries[index].Type = "acid_spitter";
                }
            }
            return new WaveDef
            {
                Id = id, Name = "无尽回响 " + id, Sub = "三条协议的边界正在互相吞噬。",
                Reward = 24 + Math.Min(180, id * 3), HpMul = EndlessHpMul(id), DmgMul = 1,
                Entries = entries
            };
        }

        private static void EndlessRawCounts(int id, out double normal, out double elite)
        {
            var e = GameData.Endless;
            normal = Math.Max(1, JsRound(e.NormalBase * Math.Pow(e.NormalGrowth, id - 1)));
            elite = id < (int)e.EliteStartWave ? 0
                : Math.Max(1, JsRound(e.EliteBase * Math.Pow(e.EliteGrowth, id - (int)e.EliteStartWave)));
        }

        public static int[] EndlessWaveCounts(int waveId)
        {
            int id = Math.Max(1, waveId);
            var e = GameData.Endless;
            double normal, elite;
            EndlessRawCounts(id, out normal, out elite);
            if (normal + elite <= e.MaxEnemies) return new[] { (int)normal, (int)elite };
            int probe = Math.Max(1, (int)e.EliteStartWave);
            while (true)
            {
                EndlessRawCounts(probe, out normal, out elite);
                if (normal + elite > e.MaxEnemies) break;
                probe++;
            }
            int cappedNormal = (int)JsRound(e.MaxEnemies * normal / (normal + elite));
            return new[] { cappedNormal, (int)e.MaxEnemies - cappedNormal };
        }

        public static int EndlessEliteCount(int waveId) { return EndlessWaveCounts(waveId)[1]; }

        public static double EndlessHpMul(int waveId)
        {
            return Math.Pow(GameData.Endless.HpGrowth, Math.Max(1, waveId) - 1);
        }

        public static int EndlessBoardRowsForWave(int clearedWave)
        {
            var e = GameData.Endless;
            int initial = (int)e.InitialRows;
            if (clearedWave < 2 || (clearedWave & (clearedWave - 1)) != 0) return initial;
            int exponent = (int)Math.Round(Math.Log(clearedWave, 2));
            return Math.Min((int)e.MaxRows, initial + 2 * (exponent - 1));
        }

        public static double SpawnModChance(int waveId, bool elite, bool endless)
        {
            var e = GameData.Endless;
            int start = elite ? (int)e.EliteModStartWave : (int)e.ModStartWave;
            if (waveId < start) return 0;
            double chance = e.ModBaseChance * (endless
                ? Math.Pow(e.ModGrowth, waveId - start)
                : Math.Pow(1.5, waveId - start));
            return Math.Min(1, chance);
        }

        private void ApplyBirthMod(CanonicalEnemy e)
        {
            double chance = SpawnModChance(ActiveWaveId, e.Elite || e.Def.Elite, Endless);
            if (chance <= 0 || NextRand() >= chance) return;
            var ids = new List<string>(GameData.Mods.Keys);
            if (ids.Count == 0) return;
            string modId = ids[Math.Min(ids.Count - 1, (int)(NextRand() * ids.Count))];
            if (e.Inherited.Contains(modId)) return;
            e.Inherited.Add(modId);
            ApplyInheritedMod(e, modId);
        }

        public static int BoardRowsForWave(int waveIndex)
        {
            return waveIndex < 3 ? 7 : waveIndex < 6 ? 9 : 11;
        }

        private void GrantParts(int count)
        {
            var genes = new List<string>();
            var machines = new List<string>();
            var all = new List<string>();
            foreach (var pair in GameData.Mods)
            {
                all.Add(pair.Key);
                if (pair.Value.Slot == "G") genes.Add(pair.Key);
                else if (pair.Value.Slot == "M") machines.Add(pair.Key);
            }
            var picks = new List<string>();
            if (count >= 1 && genes.Count > 0) picks.Add(genes[(int)(NextRand() * genes.Count)]);
            if (count >= 2 && machines.Count > 0) picks.Add(machines[(int)(NextRand() * machines.Count)]);
            var rest = new List<string>();
            foreach (var id in all) if (!picks.Contains(id)) rest.Add(id);
            while (picks.Count < count && rest.Count > 0)
            {
                int index = Math.Min(rest.Count - 1, (int)(NextRand() * rest.Count));
                picks.Add(rest[index]);
                rest.RemoveAt(index);
            }
            foreach (var id in picks) if (AddModPart(id)) StatPartsCollected++;
        }

        public bool ExpandBoardTo(int newSize)
        {
            if (newSize <= Rows) return false;
            int offset = Math.Max(1, (newSize - Rows) / 2);
            var old = Cells;
            int oldRows = Rows, oldCols = Cols;
            var next = new WebCell[newSize, newSize];
            for (int r = 0; r < newSize; r++)
                for (int c = 0; c < newSize; c++)
                    next[r, c] = new WebCell { Terrain = WebTerrain.Undefined };
            for (int r = 0; r < oldRows; r++)
                for (int c = 0; c < oldCols; c++)
                    next[r + offset, c + offset] = old[r, c];
            for (int r = 0; r < newSize; r++)
                for (int c = 0; c < newSize; c++)
                {
                    int or = r - offset, oc = c - offset;
                    if (or >= 0 && or < oldRows && oc >= 0 && oc < oldCols) continue;
                    int[] dr = { -1, 1, 0, 0 };
                    int[] dc = { 0, 0, -1, 1 };
                    for (int k = 0; k < 4; k++)
                    {
                        int nr = r + dr[k] - offset, nc = c + dc[k] - offset;
                        if (nr < 0 || nr >= oldRows || nc < 0 || nc >= oldCols) continue;
                        if (old[nr, nc].Prion) next[r, c].Prion = true;
                    }
                }
            Cells = next;
            Rows = Cols = newSize;
            foreach (var u in Units)
            {
                u.Row += offset; u.Col += offset;
                u.MoveFromRow += offset; u.MoveFromCol += offset;
                for (int pi = 0; pi < u.MovePath.Count; pi++)
                {
                    var point = u.MovePath[pi]; point.Row += offset; point.Col += offset;
                    u.MovePath[pi] = point;
                }
                foreach (var wave in u.RadWaves) { wave.Row += offset; wave.Col += offset; }
            }
            foreach (var e in Enemies)
            {
                e.Row += offset; e.PosRow += offset; e.ColF += offset;
                foreach (var h in e.History) h.Row += offset;
            }
            foreach (var p in Projectiles) { p.Row += offset; p.RowF += offset; }
            foreach (var mote in Motes) { mote.Row += offset; mote.ColF += offset; }
            foreach (var entry in SpawnQueue) entry.Row += offset;
            foreach (var corpse in Corpses) { corpse.Row += offset; corpse.Col += offset; }
            foreach (var acid in AcidCells) { acid.Row += offset; acid.Col += offset; }
            foreach (var lens in GravityLensFields) { lens.Row += offset; lens.Col += offset; }
            foreach (var field in ObserverActivationFields) { field.Row += offset; field.Col += offset; }
            foreach (var shock in ShockFields)
            {
                shock.Row += offset; shock.Col += offset;
                for (int i = 0; i < shock.CellKeys.Count; i++)
                {
                    int key = shock.CellKeys[i];
                    shock.CellKeys[i] = (key / 100 + offset) * 100 + key % 100 + offset;
                }
            }
            foreach (var grave in Graveyard) { grave.Row += offset; grave.Col += offset; }
            PrionTotal = 0;
            for (int r = 0; r < Rows; r++) for (int c = 0; c < Cols; c++) if (Cells[r, c].Prion) PrionTotal++;
            return true;
        }
    }
}
