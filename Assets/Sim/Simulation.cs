using System;
using System.Collections.Generic;

namespace GeneGearSim
{
    public enum ProtocolMode { Symbiosis, Ark, Observer, Mixed }
    public enum CardId
    {
        SymAmp, Sprout, WoodWall, PurgeSpore, VineWeaver,          // 共生
        OilWell, Infantry, Sniper, ElecAmp, ShieldTroop,            // 方舟
        SpaceAcc, Marker, Frequency, PhaseAnchor, ObsNode, SpaceObserver // 观测
    }
    public enum EnemyKind { Prion, Virus, GearHost }
    public enum Phase { Playing, Won, Lost }

    public struct Command
    {
        public int Tick; public CardId Card; public int Col; public int Row; public int ModIndex; public int Value;
        public static Command Deploy(int tick, CardId c, int col, int row)
        { return new Command { Tick = tick, Card = c, Col = col, Row = row, ModIndex = -1 }; }
        public static Command Equip(int tick, int modIndex, int col, int row)
        { return new Command { Tick = tick, ModIndex = modIndex, Col = col, Row = row }; }
        // ModIndex -2 = 回收可重部署单位（保留生命/改造进备战席）
        public static Command Recall(int tick, int col, int row)
        { return new Command { Tick = tick, ModIndex = -2, Col = col, Row = row }; }
        // 观测节点部署并手动编号（M1.5 简化：格子放置代替边线，编号决定配对）
        public static Command DeployGate(int tick, int col, int row, int gateNumber)
        { return new Command { Tick = tick, Card = CardId.ObsNode, Col = col, Row = row, ModIndex = -1, Value = gateNumber }; }
        // ModIndex -3 = 修改已有观测节点编号
        public static Command RenumberGate(int tick, int col, int row, int gateNumber)
        { return new Command { Tick = tick, ModIndex = -3, Col = col, Row = row, Value = gateNumber }; }
    }

    public sealed class Unit
    {
        public CardId Card; public int Col, Row; public double Hp, MaxHp, CooldownLeft;
        public string ModG, ModM; public int Stability = 100;
        public double Shield; public double PhaseTimer; public bool Phased;
        public int GateNumber; public bool GateOpen = true; public double MirrorTimer;
        public bool Alive { get { return Hp > 0; } }
    }

    public sealed class Enemy
    {
        public EnemyKind Kind; public double X; public int Row;
        public double Hp, MaxHp, Speed, Dmg, Interval, AttackLeft, Mass;
        public int CoreDmg; public List<string> Inherited = new List<string>();
        public double EatLeft = -1; public Unit EatTarget;
        public double Stability = 100; public double MarkLeft; public double StunLeft; public double SlowLeft;
        public double PortalCooldown; public double GravityAcc;
        public bool Alive { get { return Hp > 0; } }
    }

    // 逐波记录：供结算复盘助手（路线图 §5.10 第一形态）与机器人平衡验收
    public sealed class WaveRecord
    {
        public int Wave;
        public Dictionary<string, int> Friendly = new Dictionary<string, int>();
        public Dictionary<string, int> EnemiesSpawned = new Dictionary<string, int>();
        public double EnergyEnd; public int CoreEnd; public int Kills; public int InheritedCount;
        public int[] LeaksByRow = new int[Simulation.Rows];
    }

    public sealed class Simulation
    {
        public const int Cols = 7, Rows = 5;
        public const double Dt = 0.1;
        public readonly ProtocolMode Mode;
        public int TotalWaves { get { return Mode == ProtocolMode.Mixed ? 10 : 6; } }
        public int Tick, Wave = 1, Parts, Core = 100;
        public double Energy = 200;
        public Phase Phase = Phase.Playing;
        public List<Unit> Units = new List<Unit>();
        public List<Enemy> Enemies = new List<Enemy>();
        public List<Unit> Bench = new List<Unit>(); // 回收保留生命的可重部署单位
        public bool[,] Grey = new bool[Cols, Rows];
        public List<Command> CommandLog = new List<Command>();
        public Dictionary<CardId, double> CardCooldown = new Dictionary<CardId, double>();
        public List<WaveRecord> Records = new List<WaveRecord>();
        private WaveRecord cur;
        private uint rng; private int spawnLeft; private double spawnTimer;
        // Web 参考波次总量（10 波）；单协议取前 6 波。待机器人验证。
        private static readonly int[] WaveCounts = { 2, 4, 10, 14, 22, 33, 51, 78, 121, 190 };

        // 无尽地图扩张表（路线图：5x7 开局，逐级扩至 15x15 后锁定）；返回 (rows, cols)
        public static void EndlessMapSize(int wave, out int rows, out int cols)
        {
            if (wave >= 87) { rows = 15; cols = 15; }
            else if (wave >= 77) { rows = 13; cols = 15; }
            else if (wave >= 67) { rows = 13; cols = 13; }
            else if (wave >= 57) { rows = 11; cols = 13; }
            else if (wave >= 47) { rows = 11; cols = 11; }
            else if (wave >= 37) { rows = 9; cols = 11; }
            else if (wave >= 27) { rows = 9; cols = 9; }
            else if (wave >= 17) { rows = 7; cols = 9; }
            else if (wave >= 7) { rows = 7; cols = 7; }
            else { rows = 5; cols = 7; }
        }
        // 无尽波次敌量：10 波内用表，之后按 1.55 倍递推（待验证）
        public static int WaveEnemyCount(int wave)
        {
            if (wave <= 10) return WaveCounts[Math.Max(1, wave) - 1];
            double n = WaveCounts[9];
            for (int w = 11; w <= wave; w++) n *= 1.55;
            return (int)Math.Round(n);
        }

        public int ELevel { get { int n = 0; foreach (var u in Units) if (u.Alive && u.Card == CardId.ElecAmp) n++; return n; } }

        public static bool CardInMode(ProtocolMode m, CardId c)
        {
            if (m == ProtocolMode.Mixed) return true;
            int i = (int)c;
            if (m == ProtocolMode.Symbiosis) return i <= 4;
            if (m == ProtocolMode.Ark) return i >= 5 && i <= 9;
            return i >= 10;
        }
        public static bool Redeployable(CardId c)
        { return c == CardId.Infantry || c == CardId.Sniper || c == CardId.ShieldTroop; }

        // 数值：Web data.js 参考 / 路线图基线（标记 +30%、频域 -5 稳定/击、阈值眩晕 1s），待机器人验证
        public static double Cost(CardId c)
        {
            switch (c)
            {
                case CardId.Sprout: return 20; case CardId.VineWeaver: return 100;
                case CardId.OilWell: return 75; case CardId.Infantry: return 35;
                case CardId.Sniper: return 100; case CardId.ElecAmp: return 300;
                case CardId.ShieldTroop: return 75; case CardId.SpaceAcc: return 50;
                case CardId.Marker: return 50; case CardId.Frequency: return 100;
                case CardId.PhaseAnchor: return 100; case CardId.ObsNode: return 50; case CardId.SpaceObserver: return 200; default: return 50;
            }
        }
        public static double Cooldown(CardId c)
        {
            switch (c)
            {
                case CardId.WoodWall: return 30; case CardId.PurgeSpore: return 10;
                case CardId.VineWeaver: return 15; case CardId.OilWell: return 12;
                case CardId.Infantry: return 4; case CardId.Sniper: return 8;
                case CardId.ElecAmp: return 30; case CardId.ShieldTroop: return 15;
                case CardId.SpaceAcc: return 12; case CardId.Marker: return 5;
                case CardId.Frequency: return 10; case CardId.PhaseAnchor: return 12; case CardId.ObsNode: return 0; case CardId.SpaceObserver: return 20;
                default: return 6;
            }
        }
        private static double BaseHp(CardId c)
        {
            switch (c)
            {
                case CardId.SymAmp: return 300; case CardId.WoodWall: return 5000;
                case CardId.VineWeaver: return 1200; case CardId.OilWell: return 600;
                case CardId.Infantry: return 300; case CardId.Sniper: return 300;
                case CardId.ElecAmp: return 600; case CardId.ShieldTroop: return 1500;
                case CardId.SpaceAcc: return 300; case CardId.Marker: return 300;
                case CardId.Frequency: return 300; case CardId.PhaseAnchor: return 900; case CardId.ObsNode: return 300; case CardId.SpaceObserver: return 300;
                default: return 100;
            }
        }

        public Simulation(uint seed) : this(seed, ProtocolMode.Symbiosis) { }
        public Simulation(uint seed, ProtocolMode mode)
        {
            Mode = mode;
            rng = seed == 0 ? 1u : seed;
            foreach (CardId c in Enum.GetValues(typeof(CardId))) CardCooldown[c] = 0;
            StartWave();
        }

        private uint Next() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return rng; }
        private void StartWave()
        {
            spawnLeft = WaveCounts[Wave - 1]; spawnTimer = 0;
            cur = new WaveRecord { Wave = Wave };
        }
        private void FinishWaveRecord()
        {
            foreach (var u in Units) if (u.Alive)
            { int n; cur.Friendly.TryGetValue(u.Card.ToString(), out n); cur.Friendly[u.Card.ToString()] = n + 1; }
            cur.EnergyEnd = Energy; cur.CoreEnd = Core;
            Records.Add(cur);
        }

        public Unit UnitAt(int col, int row)
        { foreach (var u in Units) if (u.Alive && u.Col == col && u.Row == row) return u; return null; }

        public bool Apply(Command cmd)
        {
            if (Phase != Phase.Playing) return false;
            bool ok = cmd.ModIndex == -2 ? Recall(cmd) : cmd.ModIndex == -3 ? Renumber(cmd) : cmd.ModIndex >= 0 ? Equip(cmd) : Deploy(cmd);
            if (ok) CommandLog.Add(cmd);
            return ok;
        }

        private bool Recall(Command cmd)
        {
            var u = UnitAt(cmd.Col, cmd.Row);
            if (u == null || !Redeployable(u.Card) || u.Stability <= 30) return false; // 过载不可进备战席
            Units.Remove(u); Bench.Add(u);
            return true;
        }

        private bool Renumber(Command cmd)
        {
            var u = UnitAt(cmd.Col, cmd.Row);
            if (u == null || u.Card != CardId.ObsNode) return false;
            u.GateNumber = cmd.Value; u.GateOpen = true;
            return true;
        }

        private bool Deploy(Command cmd)
        {
            if (cmd.Col < 0 || cmd.Col >= Cols || cmd.Row < 0 || cmd.Row >= Rows) return false;
            if (!CardInMode(Mode, cmd.Card)) return false;
            if (Energy < Cost(cmd.Card) || CardCooldown[cmd.Card] > 0) return false;
            if (cmd.Card == CardId.PurgeSpore)
            {
                Energy -= Cost(cmd.Card); CardCooldown[cmd.Card] = Cooldown(cmd.Card);
                for (int c = Math.Max(0, cmd.Col - 1); c <= Math.Min(Cols - 1, cmd.Col + 1); c++)
                    for (int r = Math.Max(0, cmd.Row - 1); r <= Math.Min(Rows - 1, cmd.Row + 1); r++) Grey[c, r] = false;
                foreach (var u in Units)
                    if (Math.Abs(u.Col - cmd.Col) <= 1 && Math.Abs(u.Row - cmd.Row) <= 1)
                        u.Hp = Math.Min(u.MaxHp, u.Hp + 50);
                return true;
            }
            if (UnitAt(cmd.Col, cmd.Row) != null) return false;
            Energy -= Cost(cmd.Card); CardCooldown[cmd.Card] = Cooldown(cmd.Card);
            // 备战席同卡单位优先再部署，保留生命/改造/稳定性
            for (int i = 0; i < Bench.Count; i++)
                if (Bench[i].Card == cmd.Card)
                {
                    var b = Bench[i]; Bench.RemoveAt(i);
                    b.Col = cmd.Col; b.Row = cmd.Row; Units.Add(b); return true;
                }
            double hp = BaseHp(cmd.Card);
            Units.Add(new Unit { Card = cmd.Card, Col = cmd.Col, Row = cmd.Row, Hp = hp, MaxHp = hp, GateNumber = cmd.Value });
            return true;
        }

        private bool Equip(Command cmd)
        {
            var u = UnitAt(cmd.Col, cmd.Row);
            if (u == null || Parts <= 0) return false;
            string[] names = { "光合皮肤", "神经加速", "隔离装甲", "自复制齿轮" };
            if (cmd.ModIndex < 0 || cmd.ModIndex > 3) return false;
            bool gene = cmd.ModIndex < 2;
            if (gene && u.ModG != null) return false;
            if (!gene && u.ModM != null) return false;
            if (gene) u.ModG = names[cmd.ModIndex]; else u.ModM = names[cmd.ModIndex];
            Parts--; u.Stability = (u.ModG != null && u.ModM != null) ? 30 : 65;
            if (u.ModM == "隔离装甲") { u.MaxHp *= 1.6; u.Hp *= 1.6; }
            return true;
        }

        private void Spawn()
        {
            int roll = (int)(Next() % 100);
            EnemyKind kind = Wave >= 4 && roll < 12 ? EnemyKind.GearHost
                : Wave >= 2 && roll < 35 ? EnemyKind.Virus : EnemyKind.Prion;
            var e = new Enemy { Kind = kind, X = Cols + 0.5, Row = (int)(Next() % Rows) };
            if (kind == EnemyKind.Prion) { e.Hp = e.MaxHp = 152; e.Speed = .62; e.Dmg = 7; e.Interval = 1; e.CoreDmg = 10; e.Mass = 1; }
            if (kind == EnemyKind.Virus) { e.Hp = e.MaxHp = 320; e.Speed = .376; e.Dmg = 11; e.Interval = 1; e.CoreDmg = 16; e.Mass = 1; }
            if (kind == EnemyKind.GearHost) { e.Hp = e.MaxHp = 780; e.Speed = .33; e.Dmg = 21; e.Interval = 1.25; e.CoreDmg = 22; e.Mass = 3; }
            Enemies.Add(e);
            int n; cur.EnemiesSpawned.TryGetValue(kind.ToString(), out n);
            cur.EnemiesSpawned[kind.ToString()] = n + 1;
        }

        public int SymbiosisLevel(Unit u)
        {
            int n = 0;
            foreach (var o in Units) if (o != u && o.Alive && Math.Abs(o.Col - u.Col) <= 1 && Math.Abs(o.Row - u.Row) <= 1) n++;
            return Math.Min(5, n);
        }

        private void DamageEnemy(Enemy e, double dmg)
        {
            if (e.MarkLeft > 0) dmg *= 1.30; // 标记增伤 30%（路线图基线）
            e.Hp -= dmg;
        }

        private void DamageUnit(Unit u, double dmg, bool shared)
        {
            if (u.Phased) return; // 相位锚虚化免疫现实伤害
            if (!shared)
                foreach (var s in Units)
                    if (s.Alive && s != u && s.Card == CardId.ShieldTroop
                        && Math.Abs(s.Col - u.Col) <= 2 && Math.Abs(s.Row - u.Row) <= 2)
                    { DamageUnit(s, dmg * 0.5, true); dmg *= 0.5; break; } // 护盾兵分担 50%（简化）
            if (u.Shield > 0) { double absorbed = Math.Min(u.Shield, dmg); u.Shield -= absorbed; dmg -= absorbed; }
            u.Hp -= dmg;
        }

        public void Step()
        {
            if (Phase != Phase.Playing) return;
            Tick++;
            double income = 1.0;
            foreach (var u in Units) if (u.Alive)
            {
                if (u.Card == CardId.SymAmp) income += 2.0;
                else if (u.Card == CardId.OilWell) income += 5.0;
                else if (u.Card == CardId.ElecAmp) income -= 1.0;
                else if (u.Card == CardId.SpaceAcc) income += 3.0;
            }
            // 传送门负载：每道开启的门 2 能量/s（路线图基线）；能量不足安全关闭
            int openGates = 0;
            foreach (var u in Units) if (u.Alive && u.Card == CardId.ObsNode && u.GateOpen) openGates++;
            double gateLoad = openGates * 2.0;
            if (gateLoad > 0 && Energy + income * Dt < gateLoad * Dt)
            {
                foreach (var u in Units) if (u.Card == CardId.ObsNode) u.GateOpen = false;
                Energy = Math.Max(0, Energy + income * Dt);
            }
            else Energy += (income - gateLoad) * Dt;
            foreach (CardId c in new List<CardId>(CardCooldown.Keys))
                if (CardCooldown[c] > 0) CardCooldown[c] = Math.Max(0, CardCooldown[c] - Dt);

            if (spawnLeft > 0)
            {
                spawnTimer -= Dt;
                if (spawnTimer <= 0) { Spawn(); spawnLeft--; spawnTimer = Math.Max(.35, 2.2 - Wave * .22); }
            }

            int E = ELevel;
            // 射手类单位统一结算
            foreach (var u in Units)
            {
                if (!u.Alive) continue;
                double range, dmg, interval;
                switch (u.Card)
                {
                    case CardId.Sprout: range = 2.5; dmg = 30 + 5 * SymbiosisLevel(u); interval = 3.0 / (1 + .1 * SymbiosisLevel(u)); break;
                    case CardId.VineWeaver: range = 2.5; dmg = 30 + 10 * SymbiosisLevel(u); interval = 1.0; break;
                    case CardId.Infantry: range = 2.5; dmg = 45 * (1 + .15 * E); interval = 1.6 / (1 + .1 * E); break;
                    case CardId.Sniper: range = 6; dmg = 350 * (1 + .15 * E); interval = 5.0 / (1 + .1 * E); break;
                    case CardId.Marker: range = 5; dmg = 30; interval = 1.0; break;
                    case CardId.Frequency: range = 5; dmg = 0; interval = 1.0; break;
                    default: continue;
                }
                u.CooldownLeft -= Dt;
                if (u.CooldownLeft > 0) continue;
                Enemy best = null;
                foreach (var e in Enemies)
                    if (e.Alive && e.Row == u.Row && Math.Abs(e.X - u.Col) <= range)
                        if (best == null || e.X < best.X) best = e;
                if (best == null) continue;
                if (u.ModM == "自复制齿轮") dmg *= 1.4;
                if (u.Card == CardId.Frequency)
                {
                    // 频域只降稳定性、无法杀死基频；达阈值眩晕 1s 后稳定性回升防永久控制（基线待验证）
                    best.Stability -= 5;
                    if (best.Stability <= 30) { best.StunLeft = Math.Max(best.StunLeft, 1.0); best.Stability = 60; }
                }
                else DamageEnemy(best, dmg);
                if (u.Card == CardId.Marker) best.MarkLeft = 2.8;
                if (u.Card == CardId.VineWeaver) best.SlowLeft = 2.0;
                if (u.ModG == "神经加速") interval /= 1.8;
                u.CooldownLeft = interval;
            }

            // 护盾兵：范围内友军护盾再生（简化）
            foreach (var s in Units) if (s.Alive && s.Card == CardId.ShieldTroop)
                foreach (var u in Units) if (u.Alive && Math.Abs(u.Col - s.Col) <= 2 && Math.Abs(u.Row - s.Row) <= 2)
                    u.Shield = Math.Min(200 + 100 * E, u.Shield + 40 * Dt);

            // 相位锚：6s 周期虚化 2s，退出半径 1.5 范围 40 伤害
            foreach (var u in Units) if (u.Alive && u.Card == CardId.PhaseAnchor)
            {
                u.PhaseTimer += Dt;
                bool was = u.Phased;
                u.Phased = (u.PhaseTimer % 6.0) >= 4.0;
                if (was && !u.Phased)
                    foreach (var e in Enemies)
                        if (e.Alive && Math.Abs(e.Row - u.Row) <= 1 && Math.Abs(e.X - u.Col) <= 1.5)
                            DamageEnemy(e, 40);
            }

            // M1.5 空间原型：传送门改道 / 引力聚行 / 双面镜投影
            foreach (var e in Enemies)
            {
                if (!e.Alive) continue;
                if (e.PortalCooldown > 0) e.PortalCooldown -= Dt;
                int ecell = (int)Math.Floor(e.X);
                if (e.PortalCooldown <= 0 && ecell >= 0 && ecell < Cols)
                    foreach (var node in Units)
                    {
                        if (!node.Alive || node.Card != CardId.ObsNode || !node.GateOpen) continue;
                        if (node.Col != ecell || node.Row != e.Row) continue;
                        foreach (var pair in Units)
                            if (pair != node && pair.Alive && pair.Card == CardId.ObsNode
                                && pair.GateOpen && pair.GateNumber == node.GateNumber)
                            {
                                e.X = pair.Col + 0.5; e.Row = pair.Row; e.PortalCooldown = 3.0;
                                break;
                            }
                        break;
                    }
                foreach (var so in Units)
                {
                    if (!so.Alive || so.Card != CardId.SpaceObserver) continue;
                    if (Math.Abs(e.Row - so.Row) > 2 || Math.Abs(e.X - so.Col) > 3) continue;
                    // 引力加速度 = 场强/质量：普通(1)约1s聚一行，齿轮宿主(3)约3s抗聚
                    e.GravityAcc += Dt / Math.Max(0.1, e.Mass);
                    if (e.GravityAcc >= 1.0 && e.Row != so.Row)
                    { e.Row += Math.Sign(so.Row - e.Row); e.GravityAcc = 0; }
                }
            }
            // 相位锚双面镜（简化）：友军火力投影每秒打击同行最近敌人，伤害同步本体；
            // 敌人复制体与本体同伤（投影伤害即本体伤害，不另设复制体血量）
            foreach (var anchor in Units) if (anchor.Alive && anchor.Card == CardId.PhaseAnchor)
            {
                anchor.MirrorTimer += Dt;
                if (anchor.MirrorTimer < 1.0) continue;
                anchor.MirrorTimer = 0;
                Enemy nearest = null;
                foreach (var e in Enemies)
                    if (e.Alive && e.Row == anchor.Row && Math.Abs(e.X - anchor.Col) <= 4)
                        if (nearest == null || e.X < nearest.X) nearest = e;
                if (nearest != null) DamageEnemy(nearest, 30);
            }

            foreach (var e in Enemies)
            {
                if (!e.Alive) continue;
                if (e.MarkLeft > 0) e.MarkLeft -= Dt;
                if (e.SlowLeft > 0) e.SlowLeft -= Dt;
                if (e.StunLeft > 0) { e.StunLeft -= Dt; continue; }
                int cell = (int)Math.Floor(e.X);
                Unit blocker = cell >= 0 && cell < Cols ? UnitAt(cell, e.Row) : null;
                if (e.EatLeft >= 0)
                {
                    e.EatLeft -= Dt;
                    if (e.EatTarget == null || !e.EatTarget.Alive) e.EatLeft = -1;
                    else if (e.EatLeft <= 0)
                    {
                        if (e.EatTarget.ModG != null) { e.Inherited.Add(e.EatTarget.ModG); cur.InheritedCount++; }
                        if (e.Kind == EnemyKind.GearHost && e.EatTarget.ModM != null) { e.Inherited.Add(e.EatTarget.ModM); cur.InheritedCount++; }
                        e.EatTarget.Hp = 0; e.EatLeft = -1; e.Hp = Math.Min(e.MaxHp, e.Hp + 80);
                    }
                    continue;
                }
                if (blocker != null && e.X - cell < .55)
                {
                    bool canEat = e.Kind != EnemyKind.Prion && blocker.Hp < blocker.MaxHp * (blocker.ModG != null || blocker.ModM != null ? .17 : .10);
                    if (canEat) { e.EatLeft = e.Kind == EnemyKind.GearHost ? 2.8 : 2.2; e.EatTarget = blocker; continue; }
                    e.AttackLeft -= Dt;
                    if (e.AttackLeft <= 0) { DamageUnit(blocker, e.Dmg, false); e.AttackLeft = e.Interval; }
                }
                else e.X -= e.Speed * (e.SlowLeft > 0 ? 0.5 : 1.0) * Dt;
                if (e.X < 0) { Core -= e.CoreDmg; cur.LeaksByRow[e.Row]++; e.Hp = 0; e.X = -99; }
            }

            foreach (var u in Units)
            {
                if (!u.Alive) continue;
                if (u.ModG == "光合皮肤" && !Grey[u.Col, u.Row]) u.Hp = Math.Min(u.MaxHp, u.Hp + 6 * Dt);
                if (Grey[u.Col, u.Row]) u.Hp -= 4 * Dt;
                if (u.Stability <= 30 && u.Hp > u.MaxHp * .10) u.Hp = Math.Max(u.MaxHp * .10, u.Hp - u.MaxHp * .10 * Dt);
            }

            foreach (var e in Enemies)
                if (!e.Alive && e.X > -50)
                {
                    cur.Kills++;
                    if (e.Kind == EnemyKind.Prion)
                    {
                        int cell = (int)Math.Floor(e.X);
                        if (cell >= 0 && cell < Cols) Grey[cell, e.Row] = true;
                    }
                    e.X = -99;
                }
            Enemies.RemoveAll(e => !e.Alive);
            Units.RemoveAll(u => !u.Alive);

            if (Core <= 0) { FinishWaveRecord(); Phase = Phase.Lost; return; }
            if (spawnLeft == 0 && Enemies.Count == 0)
            {
                Parts = Math.Min(30, Parts + 3);
                FinishWaveRecord();
                if (Wave >= TotalWaves) Phase = Phase.Won;
                else { Wave++; StartWave(); }
            }
        }

        public string StateHash()
        {
            long h = Tick * 1000003L + Wave * 1009 + Core * 101 + Parts + (int)Mode * 7919;
            h += (long)(Energy * 100);
            foreach (var u in Units) h += (long)(u.Hp * 10) + u.Col * 31 + u.Row * 7 + (int)u.Card * 131 + u.GateNumber * 17 + (u.GateOpen ? 1 : 0);
            foreach (var e in Enemies) h += (long)(e.Hp * 10 + e.X * 100) + e.Row * 13;
            return h.ToString();
        }
    }
}
