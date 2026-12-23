using System;
using System.Collections.Generic;

namespace GeneGearSim
{
    public enum CardId { SymAmp, Sprout, WoodWall, PurgeSpore }
    public enum EnemyKind { Prion, Virus, GearHost }
    public enum Phase { Playing, Won, Lost }

    public struct Command
    {
        public int Tick; public CardId Card; public int Col; public int Row; public int ModIndex;
        public static Command Deploy(int tick, CardId c, int col, int row)
        { return new Command { Tick = tick, Card = c, Col = col, Row = row, ModIndex = -1 }; }
        public static Command Equip(int tick, int modIndex, int col, int row)
        { return new Command { Tick = tick, ModIndex = modIndex, Col = col, Row = row }; }
    }

    public sealed class Unit
    {
        public CardId Card; public int Col, Row; public double Hp, MaxHp, CooldownLeft;
        public string ModG, ModM; public int Stability = 100;
        public bool Alive { get { return Hp > 0; } }
    }

    public sealed class Enemy
    {
        public EnemyKind Kind; public double X; public int Row;
        public double Hp, MaxHp, Speed, Dmg, Interval, AttackLeft, Mass;
        public int CoreDmg; public List<string> Inherited = new List<string>();
        public double EatLeft = -1; public Unit EatTarget;
        public bool Alive { get { return Hp > 0; } }
    }

    public sealed class Simulation
    {
        public const int Cols = 7, Rows = 5, TotalWaves = 6;
        public const double Dt = 0.1;
        public int Tick, Wave = 1, Parts, Core = 100;
        public double Energy = 150;
        public Phase Phase = Phase.Playing;
        public List<Unit> Units = new List<Unit>();
        public List<Enemy> Enemies = new List<Enemy>();
        public bool[,] Grey = new bool[Cols, Rows];
        public List<Command> CommandLog = new List<Command>();
        public Dictionary<CardId, double> CardCooldown = new Dictionary<CardId, double>();
        private uint rng; private int spawnLeft; private double spawnTimer, waveTimer;
        private static readonly int[] WaveCounts = { 2, 4, 10, 14, 22, 33 };

        public static double Cost(CardId c)
        { return c == CardId.Sprout ? 20 : 50; }
        public static double Cooldown(CardId c)
        { return c == CardId.WoodWall ? 30 : c == CardId.PurgeSpore ? 10 : 6; }

        public Simulation(uint seed)
        {
            rng = seed == 0 ? 1u : seed;
            foreach (CardId c in Enum.GetValues(typeof(CardId))) CardCooldown[c] = 0;
            StartWave();
        }

        private uint Next() { rng ^= rng << 13; rng ^= rng >> 17; rng ^= rng << 5; return rng; }
        private void StartWave() { spawnLeft = WaveCounts[Wave - 1]; spawnTimer = 0; waveTimer = 0; }

        public Unit UnitAt(int col, int row)
        { foreach (var u in Units) if (u.Alive && u.Col == col && u.Row == row) return u; return null; }

        public bool Apply(Command cmd)
        {
            if (Phase != Phase.Playing) return false;
            bool ok = cmd.ModIndex >= 0 ? Equip(cmd) : Deploy(cmd);
            if (ok) CommandLog.Add(cmd);
            return ok;
        }

        private bool Deploy(Command cmd)
        {
            if (cmd.Col < 0 || cmd.Col >= Cols || cmd.Row < 0 || cmd.Row >= Rows) return false;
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
            double hp = cmd.Card == CardId.SymAmp ? 300 : cmd.Card == CardId.WoodWall ? 5000 : 100;
            Units.Add(new Unit { Card = cmd.Card, Col = cmd.Col, Row = cmd.Row, Hp = hp, MaxHp = hp });
            return true;
        }

        private bool Equip(Command cmd)
        {
            var u = UnitAt(cmd.Col, cmd.Row);
            if (u == null || Parts <= 0) return false;
            // 0=光合皮肤(G) 1=神经加速(G) 2=隔离装甲(M) 3=自复制齿轮(M); 1G1M, second mod overloads (stability 30)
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
        }

        public int SymbiosisLevel(Unit u)
        {
            int n = 0;
            foreach (var o in Units) if (o != u && o.Alive && Math.Abs(o.Col - u.Col) <= 1 && Math.Abs(o.Row - u.Row) <= 1) n++;
            return Math.Min(5, n);
        }

        public void Step()
        {
            if (Phase != Phase.Playing) return;
            Tick++;
            double income = 1.0;
            foreach (var u in Units) if (u.Alive && u.Card == CardId.SymAmp) income += 2.0;
            Energy += income * Dt;
            foreach (CardId c in new List<CardId>(CardCooldown.Keys))
                if (CardCooldown[c] > 0) CardCooldown[c] = Math.Max(0, CardCooldown[c] - Dt);

            waveTimer += Dt;
            if (spawnLeft > 0)
            {
                spawnTimer -= Dt;
                if (spawnTimer <= 0) { Spawn(); spawnLeft--; spawnTimer = Math.Max(.4, 2.2 - Wave * .25); }
            }

            // Sprout shooting: same row, range 2.5, dmg/aspd scale with symbiosis
            foreach (var u in Units)
            {
                if (!u.Alive || u.Card != CardId.Sprout) continue;
                u.CooldownLeft -= Dt;
                if (u.CooldownLeft > 0) continue;
                Enemy best = null;
                foreach (var e in Enemies)
                    if (e.Alive && e.Row == u.Row && Math.Abs(e.X - u.Col) <= 2.5)
                        if (best == null || e.X < best.X) best = e;
                if (best == null) continue;
                int n = SymbiosisLevel(u);
                double dmg = 30 + 5 * n;
                if (u.ModM == "自复制齿轮") dmg *= 1.4;
                best.Hp -= dmg;
                double interval = 3.0 / (1 + .1 * n);
                if (u.ModG == "神经加速") interval /= 1.8;
                u.CooldownLeft = interval;
            }

            // Enemies move left, blocked by unit in cell; virus/gearhost eat low-HP modified units
            foreach (var e in Enemies)
            {
                if (!e.Alive) continue;
                int cell = (int)Math.Floor(e.X);
                Unit blocker = cell >= 0 && cell < Cols ? UnitAt(cell, e.Row) : null;
                if (e.EatLeft >= 0)
                {
                    e.EatLeft -= Dt;
                    if (e.EatTarget == null || !e.EatTarget.Alive) e.EatLeft = -1;
                    else if (e.EatLeft <= 0)
                    {
                        if (e.EatTarget.ModG != null) e.Inherited.Add(e.EatTarget.ModG);
                        if (e.Kind == EnemyKind.GearHost && e.EatTarget.ModM != null) e.Inherited.Add(e.EatTarget.ModM);
                        e.EatTarget.Hp = 0; e.EatLeft = -1; e.Hp = Math.Min(e.MaxHp, e.Hp + 80);
                    }
                    continue;
                }
                if (blocker != null && e.X - cell < .55)
                {
                    bool canEat = e.Kind != EnemyKind.Prion && blocker.Hp < blocker.MaxHp * (blocker.ModG != null || blocker.ModM != null ? .17 : .10);
                    if (canEat) { e.EatLeft = e.Kind == EnemyKind.GearHost ? 2.8 : 2.2; e.EatTarget = blocker; continue; }
                    e.AttackLeft -= Dt;
                    if (e.AttackLeft <= 0) { blocker.Hp -= e.Dmg; e.AttackLeft = e.Interval; }
                }
                else e.X -= e.Speed * Dt;
                if (e.X < 0) { Core -= e.CoreDmg; e.Hp = 0; }
            }

            // Regen / overload burn / grey burn
            foreach (var u in Units)
            {
                if (!u.Alive) continue;
                if (u.ModG == "光合皮肤" && !Grey[u.Col, u.Row]) u.Hp = Math.Min(u.MaxHp, u.Hp + 6 * Dt);
                if (Grey[u.Col, u.Row]) u.Hp -= 4 * Dt;
                if (u.Stability <= 30 && u.Hp > u.MaxHp * .10) u.Hp = Math.Max(u.MaxHp * .10, u.Hp - u.MaxHp * .10 * Dt);
            }

            // Deaths: prion leaves grey
            foreach (var e in Enemies)
                if (!e.Alive && e.Kind == EnemyKind.Prion)
                {
                    int cell = (int)Math.Floor(e.X);
                    if (cell >= 0 && cell < Cols) Grey[cell, e.Row] = true;
                    e.Kind = EnemyKind.Virus; // mark processed without extra state
                    e.X = -99;
                }
            Enemies.RemoveAll(e => !e.Alive);
            Units.RemoveAll(u => !u.Alive);

            if (Core <= 0) { Phase = Phase.Lost; return; }
            if (spawnLeft == 0 && Enemies.Count == 0)
            {
                Parts = Math.Min(30, Parts + 3);
                if (Wave >= TotalWaves) Phase = Phase.Won;
                else { Wave++; StartWave(); }
            }
        }

        public string StateHash()
        {
            long h = Tick * 1000003L + Wave * 1009 + Core * 101 + Parts;
            h += (long)(Energy * 100);
            foreach (var u in Units) h += (long)(u.Hp * 10) + u.Col * 31 + u.Row * 7;
            foreach (var e in Enemies) h += (long)(e.Hp * 10 + e.X * 100) + e.Row * 13;
            return h.ToString();
        }
    }
}
