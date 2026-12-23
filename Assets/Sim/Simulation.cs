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
        public double Hp, MaxHp, Speed, Dmg, Interval, AttackLeft, Mass, Regen;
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
            // Commands belong to exactly one simulation tick. Rejecting stale or
            // future commands is what makes CommandLog a deterministic replay.
            if (cmd.Tick != Tick) return false;
            bool ok = cmd.ModIndex >= 0 ? Equip(cmd) : Deploy(cmd);
            if (ok) CommandLog.Add(cmd);
            return ok;
        }

        private bool Deploy(Command cmd)
        {
            if (cmd.Col < 0 || cmd.Col >= Cols || cmd.Row < 0 || cmd.Row >= Rows) return false;
            if (!Enum.IsDefined(typeof(CardId), cmd.Card)) return false;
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

        private void Inherit(Enemy e, string mod)
        {
            if (string.IsNullOrEmpty(mod) || e.Inherited.Contains(mod)) return;
            int capacity = e.Kind == EnemyKind.GearHost ? 2 : e.Kind == EnemyKind.Virus ? 1 : 0;
            if (e.Inherited.Count >= capacity) return;
            e.Inherited.Add(mod);

            // Every inherited gear makes the host permanently stronger. The
            // specific effect mirrors the gear the unit carried (see README).
            double oldMaxHp = e.MaxHp;
            e.MaxHp = oldMaxHp * 1.18;
            e.Hp = Math.Min(e.MaxHp, e.Hp + oldMaxHp * .18);
            e.Dmg *= 1.12;
            e.Speed *= 1.045;
            if (mod == "光合皮肤") e.Regen += 3;
            else if (mod == "神经加速") e.Interval = Math.Max(.4, e.Interval * .65);
            else if (mod == "隔离装甲")
            {
                double before = e.MaxHp;
                e.MaxHp *= 1.4;
                e.Hp = Math.Min(e.MaxHp, e.Hp + before * .4);
            }
            // 自复制齿轮 has no immediate stat bonus; it spreads grey on death.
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
                        var victim = e.EatTarget;
                        if (e.Kind == EnemyKind.GearHost)
                        {
                            Inherit(e, victim.ModG);
                            Inherit(e, victim.ModM);
                        }
                        else if (e.Kind == EnemyKind.Virus) Inherit(e, victim.ModG);
                        victim.Hp = 0; e.EatLeft = -1; e.Hp = Math.Min(e.MaxHp, e.Hp + 80);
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
                if (e.X < 0) { Core = Math.Max(0, Core - e.CoreDmg); e.Hp = 0; }
            }

            // Regen / overload burn / grey burn
            foreach (var u in Units)
            {
                if (!u.Alive) continue;
                if (u.ModG == "光合皮肤" && !Grey[u.Col, u.Row]) u.Hp = Math.Min(u.MaxHp, u.Hp + 6 * Dt);
                if (Grey[u.Col, u.Row]) u.Hp -= 4 * Dt;
                if (u.Stability <= 30 && u.Hp > u.MaxHp * .10) u.Hp = Math.Max(u.MaxHp * .10, u.Hp - u.MaxHp * .10 * Dt);
            }

            // Inherited 光合皮肤 keeps regenerating while the host is alive.
            foreach (var e in Enemies)
                if (e.Alive && e.Regen > 0) e.Hp = Math.Min(e.MaxHp, e.Hp + e.Regen * Dt);

            // Deaths: prion leaves one grey cell; an inherited self-gear
            // scatters up to three (the death cell first, then neighbours).
            foreach (var e in Enemies)
            {
                if (e.Alive) continue;
                int cell = (int)Math.Floor(e.X);
                if (e.Kind == EnemyKind.Prion) { if (cell >= 0 && cell < Cols) Grey[cell, e.Row] = true; }
                else if (e.Inherited.Contains("自复制齿轮")) SpreadGrey(cell, e.Row, 3);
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

        private void SpreadGrey(int centerCol, int centerRow, int count)
        {
            if (centerCol < 0 || centerCol >= Cols || centerRow < 0 || centerRow >= Rows) return;
            int placed = 0;
            if (!Grey[centerCol, centerRow]) { Grey[centerCol, centerRow] = true; placed++; }
            for (int dc = -1; dc <= 1 && placed < count; dc++)
                for (int dr = -1; dr <= 1 && placed < count; dr++)
                {
                    if (dc == 0 && dr == 0) continue;
                    int c = centerCol + dc, r = centerRow + dr;
                    if (c < 0 || c >= Cols || r < 0 || r >= Rows || Grey[c, r]) continue;
                    Grey[c, r] = true; placed++;
                }
        }

        // Re-runs a recorded command log at the ticks it was accepted on. The
        // returned simulation must be byte-for-byte equivalent (same hash) to
        // the original run at the same tick.
        public static Simulation Replay(uint seed, IList<Command> commands, int maxTicks = 200000)
        {
            if (commands == null) throw new ArgumentNullException("commands");
            var sim = new Simulation(seed);
            int i = 0;
            while (sim.Phase == Phase.Playing && sim.Tick < maxTicks)
            {
                while (i < commands.Count && commands[i].Tick == sim.Tick)
                {
                    if (!sim.Apply(commands[i]))
                        throw new InvalidOperationException("Replay rejected command at tick " + sim.Tick);
                    i++;
                }
                if (i < commands.Count && commands[i].Tick < sim.Tick)
                    throw new InvalidOperationException("Replay command log is out of order at tick " + sim.Tick);
                sim.Step();
            }
            return sim;
        }

        public string StateHash()
        {
            // FNV-1a over every state field (including RNG, timers, grey,
            // cooldowns and inherited gear) so an omitted field cannot make a
            // broken replay look deterministic.
            ulong h = 14695981039346656037UL;
            Mix(ref h, (ulong)Tick);
            Mix(ref h, (ulong)Wave);
            Mix(ref h, (ulong)Parts);
            Mix(ref h, (ulong)Core);
            Mix(ref h, (ulong)Phase);
            MixDouble(ref h, Energy);
            Mix(ref h, rng);
            Mix(ref h, (ulong)spawnLeft);
            MixDouble(ref h, spawnTimer);
            MixDouble(ref h, waveTimer);
            foreach (CardId c in Enum.GetValues(typeof(CardId))) MixDouble(ref h, CardCooldown[c]);
            for (int c = 0; c < Cols; c++)
                for (int r = 0; r < Rows; r++) Mix(ref h, Grey[c, r] ? 1UL : 0UL);
            Mix(ref h, (ulong)Units.Count);
            foreach (var u in Units)
            {
                Mix(ref h, (ulong)u.Card); Mix(ref h, (ulong)u.Col); Mix(ref h, (ulong)u.Row);
                MixDouble(ref h, u.Hp); MixDouble(ref h, u.MaxHp); MixDouble(ref h, u.CooldownLeft);
                MixString(ref h, u.ModG); MixString(ref h, u.ModM); Mix(ref h, (ulong)u.Stability);
            }
            Mix(ref h, (ulong)Enemies.Count);
            foreach (var e in Enemies)
            {
                Mix(ref h, (ulong)e.Kind); MixDouble(ref h, e.X); Mix(ref h, (ulong)e.Row);
                MixDouble(ref h, e.Hp); MixDouble(ref h, e.MaxHp); MixDouble(ref h, e.Speed);
                MixDouble(ref h, e.Dmg); MixDouble(ref h, e.Interval); MixDouble(ref h, e.AttackLeft);
                MixDouble(ref h, e.Mass); Mix(ref h, (ulong)e.CoreDmg); MixDouble(ref h, e.Regen);
                MixDouble(ref h, e.EatLeft);
                Mix(ref h, (ulong)e.Inherited.Count);
                foreach (var mod in e.Inherited) MixString(ref h, mod);
                int target = -1;
                if (e.EatTarget != null)
                    for (int i = 0; i < Units.Count; i++)
                        if (ReferenceEquals(Units[i], e.EatTarget)) { target = i; break; }
                Mix(ref h, (ulong)(target + 1));
            }
            return h.ToString("x16");
        }

        private static void Mix(ref ulong h, ulong value)
        {
            unchecked
            {
                for (int i = 0; i < 8; i++) { h ^= (byte)(value >> (i * 8)); h *= 1099511628211UL; }
            }
        }

        private static void MixDouble(ref ulong h, double value)
        {
            Mix(ref h, (ulong)BitConverter.DoubleToInt64Bits(value));
        }

        private static void MixString(ref ulong h, string value)
        {
            if (value == null) { Mix(ref h, ulong.MaxValue); return; }
            Mix(ref h, (ulong)value.Length + 1UL);
            foreach (char ch in value) Mix(ref h, ch);
        }
    }
}
