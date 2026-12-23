# GG-LF Web → Unity native simulation gap analysis

**Baseline:** Unity `main` at `258b38c` (on top of `ad8b2b6`; `Assets/Sim/Simulation.cs` is the same source analysed from `d2cdc56`); Web reference working tree at `d04aa404`. This is a static, read-only review. I did not run Unity or .NET, and did not modify source code.

Line references below are pinned to those snapshots. Since the supplied analysis snapshot, commit `258b38c` added the generated catalogue `Assets/Sim/GameData.cs` (40 cards, 8 enemies, 6 mods, factions, waves, endless constants), `Tools/Data/extract_game_data.mjs`, and `Assets/Tests/GameDataTests.cs`. That closes the *data-authoring* gap only: `Simulation.cs` still uses its hard-coded switches and classes described below, so all runtime gaps remain. The catalogue has not been wired into the simulation.

## 0. Bottom line

The native port is not a near-identical implementation of the Web simulation yet. `Simulation.cs` is a 495-line prototype that approximates a small subset of the plant/Arkfall/Observer cards, runs a fixed 7-column × 5-row board, and uses balance values that are neither Data.js values nor a coherent subset of the Web rules. It is useful as a UI-driving mock, not as the port foundation.

The largest parity risks, in player-visible order, are:

1. **25 of 40 cards are absent from the runtime simulation**, as are almost all signature abilities of the 15 that have a C# counterpart. The generated `GameData.cs` catalogue now contains all 40 definitions, but `Simulation` neither reads them nor supports their ids.
2. **Match shape is wrong:** Web campaigns are ten waves on a square 7×7 board growing to 9×9 then 11×11; Chaos is an *endless* 40-card mode starting at 5×5. C# has 6-wave single-faction / 10-wave “Mixed” finite games on a fixed 7×5 board.
3. **Economy, cost/cooldown rules and prerequisites are mostly not implemented**, so every build/ECONOMY decision differs.
4. **Enemy roster and wave director are wrong:** only three ordinary enemies, no elites, no seven-pulse scheduling, no deterministic row assignment, no acid spitter/Mod Forger, no proper endless formulas.
5. **Terrain, placement legality, projectiles, observer states and modifications** are absent or replaced by simplified inventions.

Current documentation overstates what is in the snapshot: `docs/M1-scope.md:26-32,50-60` claims four-mode bots and four new headless/EditMode tests; at this commit `Tools/Headless/Program.cs` only runs two Symbiosis checks, and `Assets/Tests/SimulationTests.cs` has only three small tests. Treat the Web code plus its tests as the oracle, not the M1 status notes.

**Source authority warning.** The Web docs are not internally consistent. Use `src/data.js` + `src/game.js` + `tests/game.test.js` over prose. Examples: `docs/protocol-cards.md:40` describes Amplifier as flat `+2/s`; current code applies `×1.1^n` to the final positive rate (`game.js:563-571,666-678`, tested `game.test.js:864-894`). `protocol-cards.md:3` says 35 basic cards (12/12/11) but its section headings still say 11/12/10; `README.md:411-418` and `data.js:52-58,81-87,110-115,150-159` confirm 12/12/11 + 5 Chaos = 40. `M1-scope.md` also documents intentional balance changes (oil 75 etc.) that diverge from Web; those must be labelled a deliberate fork, not parity.

---

## 1. What the current C# simulation implements

### 1.1 State, modes, tick

`Assets/Sim/Simulation.cs` defines:

- `ProtocolMode { Symbiosis, Ark, Observer, Mixed }` and a 16-value `CardId` enum (`Simulation.cs:6-12`). Fifteen values correspond to Web card ids; `ObsNode` is an extra gate prototype. Enum order is used as faction membership (`CardInMode`, `Simulation.cs:110-117`), unlike Web's data-driven card lists.
- `EnemyKind { Prion, Virus, GearHost }` only (`Simulation.cs:13`), mapping to Web `crawler`, `biter`, `gearhost` only.
- Fixed `Cols=7`, `Rows=5`, `Dt=0.1`; initial `Energy=200`, `Core=100`, `Parts=0`; no prep phase; no time/rng cursor exposed as state (`Simulation.cs:64-79,161-168`). Web starts with energy **300**, core **220** (plant/human/chaos) or **140** (third), a **22 s prep**, and `dt` is clamped to **0.08 s** (`game.js:81-120,2371-2375`).
- Constructor only filters modes by enum integers and starts wave 1 immediately (`Simulation.cs:161-175`). A single-protocol game has `TotalWaves=6`; Mixed has 10 (`Simulation.cs:69`). Success is always `Phase.Won` after that count (`Simulation.cs:477-483`).
- A step, in order: add income and apply a custom “open gate” load; decrement card cooldowns; spawn at most one enemy on a timer; let units fire, regenerate shields, phase, run custom portal/gravity/mirror effects; advance enemies, eating/attacks/leaks; unit regen/rot/overload; collect deaths; check loss/wave clear (`Simulation.cs:294-484`).
- `Apply(Command)` executes deploy/equip/recall/renumber immediately if `Phase==Playing` and logs only successes (`Simulation.cs:187-193`). The command's `Tick` is never checked. There are no stable entity ids, snapshots, save format, rollback or replay API.
- RNG is xorshift32 (`Simulation.cs:170`); Web is seeded `mulberry32` with a serializable RNG cursor (`src/game/shared.js:18-33`, `src/game.js:81-91`, `src/game/save.js:56-77`). Same seed will not produce the same run.

### 1.2 Cards that exist, and what they actually do

All numeric/runtime definitions are hard-coded switches in `Simulation` (`Cost` 122-146, `BaseHp` 147-159, unified attack switch 327-360); the new `Assets/Sim/GameData.cs` catalogue is not referenced by `Simulation.cs` yet. “Present” means the name survives in the runtime, not parity.

| C# ID | Web id | Current C# approximation | Material difference from Web |
|---|---|---|---|
| `SymAmp` | `sym_amp` | 50 E / 6 s, 300 HP, +2 energy/s. | Root radius 2 and per-card cooldown prerequisite missing; energy is added to a flat total, without the final ×1.1/×0.9 amplifier transform. |
| `Sprout` | `sprout` | 20 / 6 s, 100 HP; `30+5N` damage, interval `3/(1+0.1N)`, range 2.5, same-row hitscan. | No +100 HP per N, no projectile, no plant-only neighbour filter, base interval is 3.0 instead of `1/0.33`. |
| `WoodWall` | `wood_wall` | 50 / 30 s, 5000 HP, does nothing. | No 100 HP/s regeneration after 10 s undamaged, no `sym_rooter` prerequisite. |
| `PurgeSpore` | `purge_spore` | 50 / 10 s; clears `Grey` and heals 50 in a 3×3 block. | No `sym_amp` prerequisite; `Grey` is not Web rot/terrain; no Web placement/phase semantics. |
| `VineWeaver` | `weaver` | 100 / 15 s, 1200 HP, range 2.5, `30+10N` dmg, interval 1 s, slows 2 s. | Web is a 5000-HP **vine-network** unit (30+5N, 1 s, spring conversion, 8-cell links, patch strikes/healing), not a lane shooter. |
| `OilWell` | `ark_oil` | 75 / 12 s, 600 HP, +5/s. | Cost is 75 rather than Web 100; otherwise close on base rate. No 2×2/etc. prerequisite system applies. |
| `Infantry` | `ark_infantry` | 35 / 4 s, 300 HP, range 2.5; damage `45*(1+.15E)`, interval `1.6/(1+.1E)`, hitscan; `Recall` allowed. | Web 50 / 5 s, 300 HP, 30 dmg / 2 s, E gives +150 HP, +10 dmg, +25% attack rate; can be deployed on rot at E>0 and moves/redeploys on the board. C# values are the M1 balance fork. |
| `Sniper` | `ark_sniper` | 100 / 8 s, 300 HP, range 6; damage `350*(1+.15E)`, interval `5/(1+.1E)`. | Web 100 / 12 s, 300 dmg, 6.67 s, +50 HP/+100 dmg/+1 range per E, E-gated line piercing. C# ignores HP/range/pierce. |
| `ElecAmp` | `ark_amp` | 300 / 30 s, 600 HP, 1×1, -1/s, counts itself toward global `E`. | Web cost 500, **2×2**, 30 s, -1/s; provides E only while active (brownout disables all consumers); E affects all Arkfall regulars/elites, not only two shooters. |
| `ShieldTroop` | `ark_shieldman` | 75 / 15 s, 1500 HP, no attack; auto-redirects 50% of damage to first nearby shield troop; regenerates shields at 40/s in 5×5. | Web 100 / 15 s, 5000 HP, 2-range attack cycle grants shields (300 at base) and E>1..4 transfers 30/50/80/100% of allies’ damage split among troopers. No 40/s aura regen. |
| `SpaceAcc` | `space_accumulator` | 50 / 12 s, 300 HP, +3/s. | Close on base values; missing generic prerequisites and the common energy formula. |
| `Marker` | `observer` | 50 / 5 s, 300 HP, range 5, 30 dmg / 1 s; marks 2.8 s and all damage gets +30%. | Web mark is +20% damage (and an additional ×1.2 from the Observer passive), duration is `2.8×1.3=3.64 s`; stances change range/targets/attack speed. |
| `Frequency` | `gravity_well` | 100 / 10 s, 300 HP, range 5, 0 dmg / 1 s; subtracts 5 “stability”, stuns 1 s below 30 then resets stability to 60. | Web has 1 dmg / 1 s / range 8, slows 50% for 3 s and applies a 50% damage debuff; stances give 3-row/penetration/execute. There is no enemy stability/stun model in the current Web code. |
| `PhaseAnchor` | `phase_anchor` | 100 / 12 s, 900 HP, blocks, 6 s cycle with 2 s phased immunity and 40 burst, plus a custom mirror shot (30 dmg/s in 4 cells). | Missing stance-dependent durations/damage; mirror projection is not this card in Web. C# burst uses a rectangular filter and has no high-energy 80 damage. |
| `ObsNode` | *(custom)* | A 50-cost 1×1 deployable that costs 0 card cooldown; pairs by `GateNumber` and teleports enemies by cell anchor; unknown/invalid numbers can be accepted. | Web `protocol_tower` is a 50 / 15 s node with a 0.25 s, 10-dmg straight beam network within radius 8, gives nearby observers high-energy, drains 1/s. Web has no numbered edge gates. |
| `SpaceObserver` | `overclock` | 200 / 20 s, 300 HP; accumulates `Dt/Mass` within a box, shifts one row, then adds a 30-dmg mirror-like hit. | Web 200 / 30 s, 300 HP, self-phased/immune; passive 3×3 space stance, 5×5 row gravity/field, 5 s action, stance-dependent 5-row band, 10% current-HP decay at high energy. No mirror shot. |

The remaining **25 Web cards have no C# enum entry at all**: plant `sym_converter, sym_core, sym_rooter, solar_strike, devourer, multi_shooter, spore_reclaimer` (7); Arkfall `ark_accel, ark_guard, ark_barrage, ark_heal, ark_wall, ark_rad, arc_scatterer` (7); Observer `curvature_amp, gravity_controller, emp_beacon, gravity_lens, chrono_anchor, protocol_tower` (6); all five Chaos mixed-tech cards (5). That is 25 missing, leaving 15 name-equivalent implemented cards plus the custom `ObsNode`.

### 1.3 Modifications, bench, records, review

- Mods are four hard-coded Chinese name strings selected by integer (`Simulation.cs:240-253`): Photoskin, Nerve, Quarantine, Self-Gear. Web has six data-defined mods with G/M slot rules, cost 35 stability each, drawback effects and inherited enemy effects (`data.js:1569-1655`, `game.js:2284-2316,5443-5459`). C# gives one mod “65 stability”, two “30”; Web computes `100 - sum(cost)=65/30` and overloads at `<40` (`game.js:381-382,2291`). C# never applies Nerve's −25% max HP or its enemy-inheritance counterpart, and has no Blind Spore/Root Drill at all.
- Enemy `Inherited` is a list of strings filled in one place (`Simulation.cs:437-438`) but **never read to change any stat**. C# only lets a Gear Host inherit the eaten target's machine mod, never a Virus's one random mod or a Gear Host/elite's up-to-two mods. Web inheritance permanently multiplies enemy max HP ×1.18, HP by the same increment, damage ×1.12, speed ×1.045 and applies inherited mod effects (`game.js:5405-5459`). Web also creates lootable corpses and energy-cost excise, overload recovery, Reclaimer salvage and Mod Forger loot; none exist in C# (`game.js:2325-2357,3595-3640,5443-5590`).
- `Bench` is a C#-only list: only Infantry/Sniper/ShieldTroop may be recalled, unlimited size, no prep gate, no order/FIFO, and deployment of the same card silently consumes the first benched unit while charging energy/cooldown (`Simulation.cs:118-119,195-201,228-234`). Web bench holds any unit, cap 5 newest, can be used in prep or wave, retains HP/mods/stability, has explicit pending/atomic redeploy APIs that are **free and do not charge card cooldown**, and cancels in-progress eating when benched (`game.js:125-127,1506-1587,1631-1736`). Recalling a C# target does not clear the enemy's `EatTarget`, so a benched unit can still be finished off by an enemy (C# is acting on an object no longer in `Units`).
- `WaveRecord` stores wave, live friendly card counts, spawned enemy counts, end energy/core, kills, inherited count, and a fixed 5-row leak array (`Simulation.cs:54-62,176-182`). Only some fields are consumed by `Review`. `Review.Generate` prints title, worst leak wave, worst row, inheritance hint, energy-end text and a wave table (`Review.cs:10-41`). It omits overload losses, rot spread/inflection, type comparisons, friendly losses, friendly deployed totals, energy trend by source, elites, etc., and its “energy >300/<50” advice is not backed by Web data. `Friendly`/`EnemiesSpawned` are never used. `Review` has no seed/save provenance or record-before-damage detail.
- No serialization, save-slot model, restore normalization, sandbox, codex arena, replay verifier or balance bot adapter exists in the C# simulation. The only Unity-side persistence found is `PlayerPrefs` for an unlocked-wave counter (`GameBootstrap.cs:53-54,111-115`).

### 1.4 View coupling that will block a dynamic board

`GameBootstrap` assumes `Simulation.Cols`/`Simulation.Rows` constants (`GameBootstrap.cs:89,99,283-287,314`) and has a six-edge, five-row projection table (`GameBootstrap.cs:74-80`). Even after changing the sim, the current IMGUI/background path cannot render a 7×7→11×11 or 5×5→15×15 board without making dimensions state-driven. `docs/M1-scope.md:59` acknowledges the presentation was still fixed at 5×7 at that point.

---

## 2. Missing systems and content, in impact order

### 2.1 Canonical 40-card content and abilities (P0)

Single source: `src/data.js:166-1162`. Commit `258b38c` already generated these values into `Assets/Sim/GameData.cs` (with shape tests and `Tools/Data/extract_game_data.mjs`), so the remaining P0 is to make the runtime consume that catalogue rather than re-keying switches. Cost is energy, CD is card manufacturing cooldown, not attack interval.

**Plant — 12** (`data.js:170-466`)

| Card | Cost/CD | Required gameplay (data.js) |
|---|---:|---|
| `sym_amp` 光合增幅器 | 50/6 | 300 HP, root 2; +2/s included before the final amplifier transform; prerequisite root for most plant plays. |
| `sym_converter` 光合转换器 | 25/8 fixed CD | 300 HP, root 2; −1/s; other cards cost/CD ×0.9 per converter, itself exempt; prerequisite `sym_amp`. |
| `sym_core` 光合聚能器 | 500/30 | 1000 HP, 2×2 footprint, root 2, unique; requires converter; unlocks Solar Strike. |
| `sym_rooter` 根系延申者 | 100/15 | 5000 HP, root 4, radius-2 vines (slow 50%, ally +5 HP/s); vines count as root; requires amplifier. |
| `solar_strike` 光能打击 | 10/3 fixed CD | Requires `sym_core`; 3×3, damage `100×(1+N)` and cost `10×2^N`; N is consecutive casts within 15 s. |
| `purge_spore` 净化粉末 | 50/10 | Requires amplifier; 3×3 heal 50 and clear rot; may target occupied cells. |
| `sprout` 芽孢射手 | 20/6 | 100 HP, 30 dmg, `1/0.33` s, range 2.5; synergy N≤5 = adjacent plant allies in 8 cells: +100 max HP, +5 dmg, +10% attack rate. Fires travelling projectiles. |
| `devourer` 吞食笼草 | 200/15 | 600 HP, 300 bite, 30 s base; N≤8; N=0 latent (non-blocking, untargetable except own cell, 30 s), 0<N<8 radius 1.5 and `30−4N` s, N=8 1 s/radius 2.5 and 50% of victim max HP heal on kill. |
| `wood_wall` 实木壁垒 | 50/30 | 5000 HP; no attack; after 10 s without damage regen 100 HP/s; requires rooter. |
| `weaver` 藤网编织者 | 100/15 | 5000 HP, root 4, radius-2 vines (N=8:radius 3), 8-way links to other weavers/rooters within 8; N≤8 gives 30+5N dmg, 1 s, 50%+5%N spring conversion; nearest-weaver strikes on the patch, banked and healing lowest-HP patch ally; patch caps/merge rules in `game/vines.js:187-350`. |
| `multi_shooter` 多头射手 | 150/15 | 300 HP, range 6, 30+5·floor(N/2) dmg, interval `1.5−0.1·floor(N/2)`; heads `2+round(N/2)+[N=8]`, 3 front rows→5 at N=8; each head independently targets and fires 0.15 s apart with projectile volley allocation rules. |
| `spore_reclaimer` 孢囊回收者 | 75/12 | 350 HP, 10 dmg/1 s, range 2.5; every 4 s salvages one modded corpse in radius 2.5 (+8 E if stored), else clears ≤2 rot cells (+3 each); attacks enemies with inherited mods for +30 dmg on a 4 s separate cooldown. |

**Arkfall — 12** (`data.js:469-757`)

| Card | Cost/CD | Required gameplay |
|---|---:|---|
| `ark_oil` 石油矿井 | 100/12 | 600 HP; +5/s. |
| `ark_accel` 电能加速器 | 50/12 | 600 HP, 2×2; −0.5/s; all card CD ×0.8 per active accelerator; prerequisite oil. |
| `ark_amp` 电能增幅器 | 500/30 | 600 HP, 2×2; −1/s; active count sets shared E for Arkfall regulars/elites; requires accelerator. |
| `ark_guard` 电磁保护器 | 150/15 | 5000 HP, unique; all friendly units get a 1000 shield that regenerates 100/s after 4 s without damage; requires accelerator. |
| `ark_barrage` 火炮打击 | 100/10 | Requires oil; 3×3, 1000 damage, clears rot, blocks incoming rot for 15 s. |
| `ark_heal` 紧急治疗 | 50/30 | Requires guard; 3×3 heal 60% of each unit's own max HP. |
| `ark_infantry` 动员步兵 | 50/5 | 300 HP, 30 dmg/2 s, range 2.5, E adds 150 HP/10 dmg/+25% rate; mobile at 0.5; E gates rot deployment/resistance; re-deployable. |
| `ark_wall` 电能隔离墙 | 25/15 | 2000 HP, −0.5/s; own cell always clean/immune; E>1/E>2/E>3 progressive radius purification per source (`data.js:642-643`, game wall update 2904-2918); requires guard. |
| `ark_sniper` 狙击手 | 100/12 | 300 HP, 300 dmg, 6.67 s, range 6; per E +50 HP/+100 dmg/+1 range; E>1/+1, E>2/+3, E>3 all-line pierce; requires accelerator. |
| `ark_rad` 电磁辐射兵 | 150/15 | 600 HP, 50 dmg, attack speed `0.5×1.05^E`/s, range 1.5; expanding 0.5→range ring at 2 cells/s, 0.25 s hits, one hit per enemy per release; E raises damage/range/HP and rot purification. |
| `ark_shieldman` 电磁护盾兵 | 100/15 | 5000 HP, range 2, 2 s; no direct damage; each pulse grants attack-power shields up to 10 pulses per trooper; E1..4 transfers 30/50/80/100% incoming ally damage, split across helpers. |
| `arc_scatterer` 弧光散射兵 | 75/8 | 350 HP, 25 dmg/1.6 s, range 3, E adds 50 HP/+5 dmg; 3-row front targeting, chains within 1.5 to 3 targets at 100/60/30%; E≥2 adds a 4th target; E≥4 becomes 100/75/50/25%; move 0.5. |

**Observer — 11** (`data.js:763-1041`)

| Card | Cost/CD | Required gameplay |
|---|---:|---|
| `space_accumulator` 空间蓄能器 | 50/12 | 300 HP; +3/s. |
| `protocol_tower` 观测节点 | 50/15 | 300 HP; −1/s; every pair within 8 connects, beams deal 10 dmg every 0.25 s to enemies touching the segment; grants high-energy to observers in its 3×3 or crossed by a beam. |
| `curvature_amp` 曲率增幅器 | 150/30 | 1000 HP, unique; 0→16/s manual drain gives 5% CD reduction per 1/s (cap 80%), halves negative energy rates of allies in its 5×5 aura, brownout-safe; expands EMP shapes; requires gravity controller. |
| `gravity_controller` 引力控制器 | 500/30 | 3000 HP, −5/s; 5×5 vector field toward itself; 1.5-radius core deals 10% max HP/s; multi-source vector sum with ≥50% core-ward progress reservation; requires node. |
| `emp_beacon` 电磁震荡 | 50/10 | Dynamic footprint from `EMP_CURVATURE_SHAPES` (cross→full 5×5), 100 damage, 5 s control immunity-aware stun, clears rot, 10 s haste field for observers +100% attack speed; requires accumulator. |
| `gravity_lens` 引力透镜 | 500/30 | Requires gravity controller; 5×5 10 s singularity, −80% speed, 10% max HP/0.5 s, pulls toward center. |
| `observer` 标记观察者 | 50/5 | 300 HP, 30 dmg/1 s, range 5; apply mark +20% damage and 3.64 s (third passive); silent lane, space circular, scatter +2 targets, high-energy +100% attack rate. |
| `gravity_well` 频域观察者 | 100/10 | 300 HP, 1 dmg/1 s, range 8; hit slows 50%/3 s and reduces outgoing damage 50%/3 s; space 3 rows, scatter hits all, high-energy removes extra 50% current HP. |
| `chrono_anchor` 时域观察者 | 200/30 | 300 HP, range 9, 10 s action; lethal-hit rewind charm (phase 10 s, heal over 5 s, then consumed); idle revives a fallen ally in range for 50% HP; with enemies deals 1 damage and rewinds them 5 s (space widens to 3 rows, scatter halves interval, high-energy adds 10% current HP and full-HP revive). |
| `overclock` 空间观察者 | 200/30 | 300 HP, 1 dmg, 5 s, range 2, self reality-immune; 3×3 grants nearby allies space stance; 5×5 row-ward gravity field ticks 1 damage/5 s; space uses a full 5-row band and phases 3×3 allies, scatter interval −60%, high-energy 10% current HP/s. |
| `phase_anchor` 相位锚 | 100/12 | 900 HP, range 1.5, 15 dmg/1.5 s; blocks; every 6 s phases for 2 s (space 3 s, scatter next interval 4 s), still blocks, only ordinary/ranged acid blocked by phasing; end burst 40 (high energy 80) in radius 1.5. |

**Chaos — 5 mixed-tech cards** (`data.js:1047-1162`): all are unique, 3×3, 1000 HP, cost 10000, cooldown 300 s, fixed cost/cooldown. Three 3×3 buildings plus two 5×5/30 s tactics:

- `chaos_infinite_energy`: requires `sym_core`+`ark_amp`; fixes energy total at 1,000,000 and reported rate at +20/s; all non-fixed-cost cards become free while it lives; on removal the total remains 1,000,000 and normal rates return.
- `chaos_singularity_device`: requires `curvature_amp`+`sym_core`; all enemies −50% speed and take ×1.5 damage; unlocks `chaos_singularity_activation`.
- `chaos_curvature_collector`: requires `curvature_amp`+`ark_amp`; shields ×2 and each incoming hit capped at 50% of current HP; unlocks `chaos_emp_activation`.
- `chaos_singularity_activation` (1000/30): 5×5 field grants space+scatter+high for 30 s. `chaos_emp_activation` (1000/30): +3000 shields and doubles E for 30 s, refresh not stack.
- Any two different megastructures standing simultaneously makes **all** of them lose 100 HP/s (`game.js:2514-2534`). Current C# has none of this.

### 2.2 Enemy roster and behavior (P0)

`data.js:1184-1379` defines **8** enemies, not the three C# knows. The C# first three stats match the new normal-HP×2 values (`Simulation.cs:261-263`), but all behavior below is missing except a tiny hit/leak approximation.

| Enemy | HP / speed / hit / interval / core | Missing Web behavior |
|---|---|---|
| `crawler` 朊粒爬行者 | 152 / .62 / 7 / 1.0 s / 10 | No eat; leaves grey rot on death (C# only on death, at floor cell, with no spread/cap/annihilation). |
| `biter` 病毒 | 320 / .376 / 11 / 1.0 s / 16 | Eats below `threshold .10 + .022` when modded, 2.2 s, inherits 1. C# uses .10/.17 arbitrary and inherits only G in a non-random way. |
| `gearhost` 齿轮宿主 | 780 / .33 / 21 / 1.25 s / 22 | Threshold .124 +.022 modded, eat 2.8 s, inherits up to 2; C# threshold .17 and only a machine mod. |
| `blightlord` 电磁腐根 | 640 / .29 / 29 / 1.4 s / 28 | Plant elite: other-row projectile damage −82%, 16 HP/s regen on rot, periodic rot seeding (≤2 every 3.2 s), death rot 3 cells, eat 3 s. |
| `wallbreaker` 处刑破壁者 | 840 / .24 / 36 / 1.8 s / 33 | Arkfall elite: ×2.2 vs max HP≥350, half slow, 8.5 s locks highest-E lane unit within 6, 1.8 s later erases 100% max HP without corpse; 3.6-radius E suppression; eat 3.4 s. |
| `silencer` 静默体 | 520 / .40 / 23 / 1.1 s / 26 | Observer elite: mark/control immune; 24 shield-piercing psychic damage to its lane every 5 s; 4.5 s jam 3.2 radius; eat 2.6 s. |
| `acid_spitter` 酸液喷吐者 | 260 / .34 / 10 (ranged 18 / 3 / 1.6 s) / core 14 | From wave 4 replaces ~12% of normal entries. Stops and shoots from 3 in-lane; buildings then maxHP≤300 units prioritized; leaves 3 s acid at 6/s refreshed not stacked; melee 10/1 s when blocked; no eat. |
| `mod_forger` 改造锻造者 | 720 / .27 / 26 / 1.5 s / 30 | From wave 7 in elite rotation. Every 6 s consumes one modded corpse in 2.5 for a random mod (max 2), or gives a nearby unhit normal an birth mod once; forged mods do not drop; eat 3 s. |

Elite schedule is `{3:1,4:1,5:2,6:4,7:8,8:16,9:32,10:64}` (`data.js:1558-1567`), and all 64 on wave 10 plus 126 normal = 190. C# never distinguishes an elite and its `WaveCounts[9]=190` is spawned as ordinary random enemies.

### 2.3 Waves, pulses, campaign shape, endless (P0)

- **Campaign length:** all three basic Web protocols have the same 10 WAVES (`data.js:1723-1824`, `README.md:183-196`). Current M1's 6-wave single-protocol rule is a deliberate different mode, not Web parity. C# uses 6 for every non-Mixed mode and 10 for a non-endless Mixed mode.
- **Normal composition:** `WAVES[i].entries.length = 2,4,9,13,20,29,43,62,89,126`; adding elite counts gives full queue `2,4,10,14,22,33,51,78,121,190`. C#'s `WaveCounts` copies the **full** list and treats it as normal spawns, so wave 3 already has 10 ordinary enemies where Web has 9+1 elite. HP multipliers `1,1.04,1.09,1.14,1.2,1.27,1.35,1.43,1.52,1.68` and damage multipliers `1,1.02,1.05,1.08,1.1,1.13,1.16,1.2,1.24,1.3` are ignored (only one HP per enemy kind is used).
- **Pulses:** wave start waits 1.15 s, then releases 7 batches (`[0.1×5, 0.2, 0.3]` largest-remainder, one per pulse for totals <7). Next pulse waits until alive from previous pulse ≤5% of that pulse's size, or 60 s max. Enemy rows are deterministic: `step=(rows odd?2:1)`, normal `row=(index*step+waveId*3)%rows`; elites insert at `min(len,floor(len*.66)+i*2)` with `row=(waveId*3+i*step)%rows`. C# ignores all this and spawns one random enemy per `max(.35, 2.2-wave*.22)` seconds in a random row (`Simulation.cs:255-266,319-323`).
- **Spawn composition:** Web builds normal entries by weighted crawler/biter/gearhost counts, then replaces evenly spaced ~12% normal entries with acid spitters from wave 4; normal elites own signature from wave 3, both own+Mod Forger alternating from wave 7; Chaos cycles all three from wave 3 and all four from wave 7. Current C# uses random percentages based only on Wave (`Simulation.cs:257-263`).
- **Birth mods:** campaign normals get 10% from wave 4, elites 10% from wave 8, both then +50% relative per wave, capped 100% (`game.js:2614-2625`); endless ×1.1 per wave. Not in C#.
- **Prep/rewards:** initial prep 22 s; early-start yields `clamp(floor(prepRemaining*1.7),0,36)` energy; clearing wave grants its `reward` and +6 core (capped), goes to 13 s prep, and grants 3 mod parts (G/M mix), not +3 generic `Parts` capped 30. C# has no prep, no early start, no wave reward/core regen, and grants no actual mod parts (`Simulation.cs:477-483`).
- **Map sizing:** `boardRowsForWave(waveIndex)` is 7 for <3, 9 for <6, 11 otherwise; expansion happens *after* clearing waves 3 and 6 (`game.js:5929-5933`, `data.js:1401-1406`). Every growth adds one ring (+2 rows and cols), shifts old cells/units `(row+1,col+1)`, enemy `colF +1`, keeps old terrain, and gives the new ring the worse (rot) terrain of side-adjacent old edge cells (`game.js:5725-5903`). C# is fixed 7×5 (`Simulation.cs:66`).
- **Endless:** C# `EndlessMapSize`/`WaveEnemyCount` are unused and wrong: Web starts **5×5**, grows only after exact powers of two `≥2` by `min(15, 5+2*(log2(clearedWave)-1))` (after waves 4,8,16,32,64 →7,9,11,13,15; wave2 is a no-op); never `won`, no finite wave count (`data.js:1408-1508`, `game.js:5912-5933`). Normal count `max(1,round(2*1.1^(w-1)))`, elite `max(1,round(1*1.1^(w-3)))` from w3, capped by frozen split 708 normal/292 elite at w63+; HP `1.05^(w-1)` forever. `EndlessMapSize` returns rectangular 11×13 etc. on wave 7/17/…/87 and `WaveEnemyCount` uses 1.55× after w10 (`Simulation.cs:84-106`), all contrary to Web.

### 2.4 Terrain, map legality, economy, cooldown (P0/P1)

- **Terrain missing:** C# has only `bool[,] Grey` (all false initially), no root/space overlays. Web has independent `terrain ∈ {undefined,root,space}` and `prion` overlay (`battle-map.js:17-27`); plant/human/chaos start with root columns 0–1, observer blank; plant cards may only be placed on all-root footprints (`game.js:81-90,896-900`). Roots grow by **8-neighbour rings** (not Manhattan/square radius), root+rot annihilate to undefined, vine growth clears rot and turns undefined to root; grey rot spreads every 4.6 s along 4-neighbours up to capacity `28+6*(rows-7)`, drains energy `0.065/s` each and burns units 1.8 HP/s (`game.js:224-230,791-862,2555-2578,2777-2800,5684-5723`). None of those are C#.
- **No footprint/prerequisite/unique/phase checks:** C# checks only the anchor cell for occupancy (`Simulation.cs:211-238`). Web requires every footprint cell free/in bounds, `footprint=N` is the complete N×N block (2×2=4 cells, 3×3=9, not a diamond ring); checks live prerequisites/conditions on every readiness query; enforces unique cards; rejects rot unless human card's `corruptDeployE` is met; buildings cannot be placed over enemy-occupied cells while regulars/elites can; corpses block placement; spells can target occupied cells and have separate legality (`game.js:386-424,681-768,882-918`). C# never checks `requires`/`condition`/`unique`, allows plant anywhere, ignores rot in placement, and accepts `SymCore` in data only by name (not implemented).
- **Economy:** Web base regen **0.1/s**. Formula is `amplify(sum(active unit energy rates) + 0.1 - 0.065*prionCount)` where `amplify(r)=r*1.1^n` for r>0 and `r*0.9^n` for r<0 using living `sym_amp` count; each amp contributes +2 first, then the whole net rate is amplified. Converters/accelerators/amps/walls are negative consumers; when `energy + grossRate*dt <0` **all** consumers switch off together; they return only when `energy >= max(1,totalConsumerDrain)` (`game.js:557-678,2449-2497`). C# starts with flat +1/s and +2 linear amps, adds +3 space accumulators, no rot drain/exponential transform/brownout grouping; energy can go negative because no `max(0,...)` when gate load is 0 (`Simulation.cs:298-315`). Card rewards and manual mote pickups/35% plant bonus are absent (`game.js:971-999,2537-2553`).
- **Cost/cooldown:** use live prerequisites/unique, not enum filtering. C# has reverse costs (oil, infantry, amp, shieldman) and reverse cooldowns (infantry, sniper, protocol tower, spatial observer), no converter or accelerator discounts, no curvature CD ladder, fixed-cost/fixed-cooldown tags, or Solar chain scaling. Exact formulas are in §3.
- **Missing energy mechanics:** Ark +6 energy per kill (`game.js:5505-5507`), plant +20% damage / +3 HP/s on clean ground, Ark +35% damage vs pinned enemies, Observer +20% vs marked targets and ×1.3 mark duration; all absent. C# mark is a flat +30% multiplier, frequency invents an enemy stability/stun system, and no faction payoffs exist.

### 2.5 Target selection, projectiles, statuses, and identities (P1)

- C# only considers the same integer `Row`, uses `|e.X-u.Col|<=range`, picks smallest `X`, hits instantly (`Simulation.cs:325-360,343-355`). Web targeting has lane/3-row/circle/all-target shapes, front-only (`col< enemy`), continuous `colF`/`posRow` positions, nearest by gap, multi-target split, stances, pierce, chain, radius, direct target list and ordered heads; moving units have real position/path and keep attacking during movement (`game.js:3121-3200,3983-4041,4043-4051`). Missing entirely.
- Web `sprout` and every multi-shooter head fire **travelling projectiles** at 5.0 cells/s toward firing-time target direction; each head delayed 0.15 s; hit radius 0.36; resolve only the first enemy intersected by this tick's segment, so a front enemy can absorb a shot aimed behind it (`game.js:74-76,4528-4716`). C# has no projectile list and applies all damage instantly.
- Missing state/field systems: observation beams, high/space/scatter observer states, node high-energy aura, curvature drain, gravity vector fields, core damage, EMP masks/haste field, gravity lens, phase stance differences, chrono charm/rewind/revive, and the Web star “pinned” condition for Ark bonus. The C# gravity is a per-enemy accumulator, not a per-cell vector field; its box uses ±3 columns vs. Web 5×5 ±2 and has no mass/silencer immunity; its `Phased` grants blanket immunity and its mirror/gate logic is custom.
- Web continuous positions also matter to every spatial feature: targets/areas use Euclidean `(row,col)` distances, enemy rows can drift spatially and return, Acid Spitter stops at range. C# integer rows + `double X` are already unable to represent that (`Enemy` at `Simulation.cs:43-51`).
- Movement/bench missing: 5 mobile Arkfall cards use `moveSpeed .5`; Web orders path via cell corners/edges and updates actual occupancy while walking, retargets when destination blocked by friendly but not enemy, and can bench/redeploy for free; C# has no move command or path (`game.js:1189-1485,2321-2454` tests).

### 2.6 Modifications, corpses, inventory, saves, sandbox and review (P1/P2)

- `warehouse`/true mod inventory and 6 MOD definitions are missing; current `Parts` integer is not a replacement. Need 30 capacity, per-wave grant of three with at least one G and one M, install conditions (one G/one M), stats/drawbacks, corpse artifact life and excise (18 energy), enemy birth/inheritance roll, loot-on-kill, overload ejection, Reclaimer salvage, Forger non-loot flag (`data.js:1552-1655`, `game.js:2161-2357,3534-3692,5443-5599`).
- Overload: Web threshold `<40`, `100-sum(mod.cost)=65` after one mod and `30` after two; 10% maxHP/s burn; attack interval ×1.18 while overloaded; overload death recovers all installed mods to warehouse if capacity allows and creates no corpse; time rewind charm can still save it first (`game.js:64,381-382,4049,2783-2791,5546-5590`). C# uses ≤30, no interval penalty, no mod recovery, no charm.
- Save/restore: Web serializes entire state including RNG cursor, entity IDs, unit/enemy history, pending heads, queues, corpse/motes/fields, corpus of stats/flags; restore canonicalizes/clamps and rejects forged data. Save layer has guardian profiles, per-faction runs, autosave, versioning, legacy migration (`src/game/save.js:1-77`, `src/saves.js:13-20,277-300`). C# has no analogue.
- Sandbox/codex: Web creates the real simulation on a **5×5 neutral lawn**, one selected unit at center (2×2/3×3 anchored inside), clears roots/vines, starts at energy 1e6/core1e6, disables waves/economy/rot spread, spawns five real enemies in rightmost column: biter, blightlord, crawler, wallbreaker, silencer, and exposes timing/shots/hits/waves (`battle-map.js:113-152`, `game/sandbox.js:40-212`). C# has no sandbox, log or codex observation APIs.
- Review: current `Review.Generate` is only a small template and its inputs are incomplete. It cannot report overload losses, rot spread/inflection, elite contribution, per-wave starting/ending energy trend, leak types, or a reproducible evidence trail. `Review.cs:13` also says “核心失守” for any `Phase != Won`, so calling it during `Playing` (or any new phase) mislabels the state. Record `Friendly`/`EnemiesSpawned` are unused, and the leak row array is fixed to the 7×5 constant (`Simulation.cs:61`, `Review.cs:15-39`).

### 2.7 Protocol/meta semantics (P1)

`Mixed` is not Web Chaos: Web Chaos is only the 40-card, 5×5-start, endless mode with three passives and five mixed-tech cards; there is no 10-wave victory (`README.md:230-246`, `data.js:126-160`). Base factions also have different core maxima (220/220/140) and card lists, plus 12/12/11 cards; C# gives all `Core=100` and only mode filters. No title unlock/records (three basic clears unlock Chaos; `README.md:232-234`) exist in the sim port. Those are meta, but they fix what a “new game” means and must not be conflated with M1's separate 6/10 split.

---

## 3. Recommended first implementation slice (S1)

### 3.1 Scope and why

**S1 — “canonical rules shell + plant 8-card vertical slice (prep through wave 2)”** is the smallest high-leverage step that stops all later work from being built on wrong rules. It is not a full M1. Keep it pure C#, data-driven, and reject unimplemented gameplay explicitly rather than silently running C# approximations.

In scope:

1. Adopt the already-generated `GameData.cs` catalogue (commit `258b38c`) as the runtime source for the 40 cards, 8 enemies, 6 mods, 10 waves and endless constants; verify field coverage from `data.js` and use stable string ids. Do not maintain a second copy in `Simulation` switches. Keep all 40 metadata rows even though only 8 card behaviours run.
2. Replace hard-coded costs/cooldowns/faction enum checks with the shared rules below: state initialization, 0.05 s fixed update, prep/wave/win/loss, board/terrain, live prereqs, readiness, placement, wave director and dynamic expansion. Implement normal campaign layout; implement/test endless size/count formulas as pure functions.
3. Only enable plant gameplay cards `sym_amp, sym_converter, sym_rooter, sym_core, solar_strike, purge_spore, sprout, wood_wall`. All other ids return `NotImplemented` and are not offered as playable. This deliberately excludes Devourer, Weaver, Multi-Head, Reclaimer, all Arkfall/Observer/Chaos behavior and every enemy except crawler/biter. Stop the playable loop before wave 3 (the first elite); wave-3+ director fixtures may be data tests only.
4. Port the exact common mechanics needed by those cards: roots/vines, clean-ground plant bonuses, projectiles, synergy, shield-free damage, card discounts, fixed cooldowns, Solar chain, brownout, reward/core+6/3 parts, expansion shift and prep early-start. No mods/bench/corpse loop yet (parts can be stored as inert items; do not pretend the old 4-string mods are Web mods).

This gives a player-verifiable vertical slice: start → 22 s prep → build with energy math → roots → two correct pulsed waves → 13 s prep → clear wave 2. The next slice should add the enemy roster/elites (to reach waves 3–10), then Arkfall, then Observer/Chaos.

### 3.2 Exact rules for S1 (source formulas)

**Initialization / time**

- `createGame(faction='plant')`: `rows=cols=7`, `energy=300`, `core=coreMax=220`, `phase=prep`, `prepRemaining=22`, `waveIndex=0`, `clearedWave=0`, warehouse empty/cap30, cards in Web order. For plant/chaos, cells with `col<2` start `ROOT`; for human/third no initial root. `createBoard` consumes one RNG roll per cell for visual phase, so deterministic clone/RNG state must include that cursor if matching Web streams (`battle-map.js:40-54`, `game.js:81-91`).
- Clamp each update to `0 <= dt <= 0.08`; use fixed `0.05` for tests/network. A C# `Dt=0.1` is not Web-equivalent. `update` increments time, handles prep countdown, energy, card cooldown (`cooldown=max(0,cooldown-dt)`), tech effects, spawns, then units/enemies/projectiles; do not vary the order accidentally (`game.js:2371-2441`).
- `TotalWaves` for all basic campaigns is **10**, with no win for Chaos endless. S1 only reaches wave 2; keep this foundational rule intact.

**Readiness, cost, cooldown**

- A card is ready only if its live prerequisites and conditional anchors exist, it is before victory/loss, its slot cooldown is 0, and `energy >= effectiveCost`. Prerequisites are *living buildings*, not one-time unlocks; destroying the anchor hides the dependent card. `unique` blocks a second living copy. Missing requirements/conditional anchor reasons are part of the verdict (`game.js:386-433`).
- `effectiveCost`: if `def.fixedCost`, return `max(0,def.cost)`. If a living Infinite Energy aura zeroes other non-fixed cards, return 0 (Chaos only). Otherwise `mult = 1`; if card is not `sym_converter`, `mult *= 0.9^(active converter count)`; for `solar_strike`, `mult *= 2^(solarChain)`; return `max(0, round(def.cost*mult))` using JS `Math.round` semantics (non-negative: floor(x+0.5)). Apply the same fixed/aura rules everywhere, not a switch (`game.js:440-466`).
- `effectiveCooldown`: if `def.fixedCooldown`, return `max(0,def.cooldown)`. Otherwise `mult=1`; non-self converters `mult *= 0.9^n`; if faction has human, `mult *= 0.8^(active ark_accel)`; if faction has third, compute `reduction = curvatureDrainRate * 0.05`; if >0, `mult *= max(0.2, 1-reduction)`. Return `max(0, def.cooldown*mult)`. On successful play, set the card slot's cooldown to that effective value (`game.js:480-512,1162-1169`).
- S1 concrete values (Web tests): one converter at energy100/roots: sprout cost20→18, CD6→5.4; two → cost16 (20×.81 rounded), CD4.86; converter itself always25/8; solar CD always3 (`game.test.js:1689-1703,1841-1871`). Leave fixed-cost chaos cards out of runtime.

**Energy / brownout**

```
active units = living units with energyActive != false (curvature included as consumer)
unitRate = def.energyPerSecond, except curvature = -configuredDrain
  if unitRate < 0 and it is within Chebyshev 2 of an active curvature amplifier
      and is not that amplifier: unitRate *= 0.5
rate = sum(unitRate for living active units)
if plant or chaos? plant factionHas: (faction-specific passive is +35% on *motes*, not rate)
rate = rate + 0.1 - 0.065 * prionCount
if sym_amp count n > 0 and abs(rate) >= 1e-9:
    rate = rate>0 ? rate*1.1^n : rate*0.9^n
brownout check (before economy):
    consumers = living negative-energy units + curvature
    consumerDrain = sum(max(0,-unitRate(includeInactive)))
    if not brownout and grossRate < 0 and energy + grossRate*dt < 0:
        set all consumers energyActive=false; brownout=true
    if brownout: keep all consumers off until energy >= max(1, consumerDrain); then enable all
energy = max(0, energy + effectiveRate*dt)
```

`energyPerSecond` in Web is the displayed/final net rate (`game.js:563-678`); no initial +1 income, no per-tick flat +3 Space Accumulator outside the data-defined card. In S1 `sym_amp` and converter are the only energy cards; 0 amps = 0.1/s; 1 amp = `(0.1+2)*1.1 = 2.31/s`; 2 amps = `(0.1+4)*1.21 = 4.961/s`; 1 amp + 3 converters = `(0.1+2-3)*0.9 = -0.81/s` (`game.test.js:864-894`). Empty rot count; once rot is added, each cell costs 0.065/s. A brownout must disable converter discounts as well as its drain; energy at 0 after paying one converter's drain shuts the converter down and sprout costs 20 again (`game.test.js:1706-1724`).

**Board, roots, placement, expansion**

- `growRoots(row,col,radius)`: BFS through all 8 neighbours for `round(radius)` rings; seed included. For every visited cell: if `prion`, clear it, remove its vine, leave `/undefined` (annihilation), do not paint root; else if not already root paint root. Count changed cells. Radius zero still paints the seed (`game.js:778-832`). `plantRootRadius` uses explicit `def.rootRadius`, fallback 2 for footprint>1 otherwise1 (`game.js:778-783`).
- Plant cards (in a state with plant passive, including plant cards in Chaos) may only deploy if **every footprint cell** is `ROOT`; non-plant cards do not require root. Plant units on a non-prion anchor cell regenerate 3 HP/s and deal ×1.2 damage (clean lawn passive; S1 should wire it). Rot cannot be deployed on unless `corruptDeployE` and current E allow (`game.js:896-905,2777-2779,4369-4375`).
- Unit placement: in bounds; no unique conflict; no living unit in any footprint cell; footprint is N×N from top-left `(row,col)`; no corpse; rot check above; buildings cannot overlap enemies within `<0.8` in col on the same row, regulars/elites can. Spells instead validate target cells and may target occupied cells (`game.js:882-918,1138-1155`). A unit's effects on placement include root growth for its `rootRadius` and vine painting for rooter.
- Normal growth: after clearing wave3 (after incrementing `waveIndex` to3), ring-grow to9×9; after wave6 to11×11. Old cell `(r,c)`→`(r+1,c+1)`; new cells use `UNDEFINED`, `prion` inherited from any side-neighbour old edge with rot; all cell/lane/projectile/queue/entity coordinates shift +1/+1 accordingly and enemy colF +1 (`game.js:5725-5903`, tests `game.test.js:582-622`). Endless pure function must follow §2.3, not the C# table.

**Prep, early start, waves, rewards**

- Prep countdown: when ≤0, start wave. Early-start bonus before that: `max(0,min(36,floor(prepRemaining*1.7)))` added to energy, then start (`game.js:1001-1021`; test: remaining15 → +25).
- Queue formulas (normal campaign): weighted `makeWave`/`scaleCounts` produces normal entries; add `eliteCount` at insertion index `min(len, floor(len*.66)+i*2)`; rows per §2.3; elite types own faction from wave3 plus `mod_forger` from wave7 alternating. All queue creation is deterministic (no per-enemy random type/row).
- Pulses per §2.3. Wave 1 is exactly `[crawler@row3, biter@row5]`, HP `[152,320]`; wave 2 is exactly `[crawler@row6, biter@row1, crawler@row3, biter@row5]`, HP `[158,333,158,333]` (`ceil/round(152*1.04)=158`, `round(320*1.04)=333`). Their batch sizes are `[1,1,0,0,0,0,0]` and `[1,1,1,1,0,0,0]`; first spawn after 1.15 s; next pulse gates at ≤5% survivors or 60 s. (Derived from `data.js:1723-1750,1689-1721,1723-1750`, `game.js:1037-1108,2580-2612`; golden expectations fit `game.test.js:486-515,698-760,3859-3975`.)
- Wave 1 reward28, wave2 reward38 (`WAVES[].reward`), wave clear adds that energy and `core=min(coreMax,core+6)`, increments waveIndex, sets prepRemaining=13, starts next prep immediately; after wave 2 does not grant a 10-wave victory. Three parts with ≥1 G and ≥1 M are generated on each clear (can be inert in S1, but count/cap30 must be right) (`game.js:5905-5950,2161-2210`).
- Expansion uses `boardRowsForWave(waveIndexAfterIncrement)`: 7 if <3, 9 if <6, 11 otherwise; the expansion only fires on the 3 and 6 crossings. Keep update order: wave complete, reward, parts, expansion, next active wave.

**Exact S1-card behavior**

- `sym_amp`: 300 HP, cost50/CD6, root radius2; the +2/s unit rate described above; no attack.
- `sym_converter`: 300 HP, cost25/CD8 fixed, root2, −1/s, discount exactly as §3.2; prerequisite amp.
- `sym_rooter`: 5000 HP, cost100/CD15, root4, vine radius2, slow .5, regen5; requires amp. On deploy, paint roots around its 8-neighbour radius4 and vines in radius2 (8-neighbour rings). A new vine on `UNDEFINED` changes it to ROOT; on rot it clears rot; overlapping vines keep first owner; enemy on vine speed ×.5, ally on vine +5 HP/s; rooter re-paints at 1 s intervals (`game/vines.js:82-185`). No weaver network/spring in S1.
- `sym_core`: 1000 HP, cost500/CD30, **2×2** footprint, unique, root2; requires converter; no energy; presence unlocks solar and no other effect.
- `solar_strike`: spell cost10/CD3 fixed; requires live core; 3×3 `blockCells(radius1)` clipped target. Cost at current chain `10*2^N` (then converter discount; fixedCost is false); damage `100*(1+N)` to every enemy in the target block. Success increments `solarChain` and sets `solarLastAt=time`; `solarChain` resets when `time-last>15` (`game.js:474-478,2485-2489,1177-1180`). Initial N=0, successive costs 10,20,40,… and damages100,200,300,…
- `purge_spore`: 50/10, requires amp; 3×3 clipped rectangle heal50 to every friendly unit in it and clear any rot there; like all spells it may target occupied cells (`game.js:1951+` castSpell; data `287-304`). Root/rot mutation must use the true terrain model.
- `sprout`: 100 HP base, 20/6, requires amp, root1, range2.5, row-only forward target. N = count of **other living plant units** in the 8 neighbour cells, cap5. Stats: `maxHp=100+100N`, `dmg=30+5N`, `interval=(1/0.33)/(1+0.1N)`; when N changes, add/subtract the max-HP delta to current HP and clamp to `[1,maxHp]` so mods/bonuses survive (`game.js:1740-1808`, data `305-330`). At fire, target the nearest forward enemy in its row within range; travel at5 cells/s along the normalized `(targetRow−shooterRow, targetColF−shooterCol)` vector; maxTravel=distance at launch; move `min(maxTravel-traveled,5dt)` this tick; hit the first living enemy whose point is within0.36 of the travelled segment; consume the projectile on hit or max travel (`game.js:4362-4465,4528-4716`).
- `wood_wall`: 5000 HP, 50/30, requires rooter; no attack; if `hp<maxHp` and `time-lastDamagedAt>=10`, regen100 HP/s (track exact damage time; partial ticks allowed) (`game.js:2764-2768`, data `358-380`).

**S1 acceptance tests (port these before expanding scope)**

- `createGame('plant')` canonical 12-card catalog, `energy=300`, `core=220`, `rows=cols=7`, `phase=prep`, `prepRemaining=22`, warehouse 0/cap30; initial `(0,0)` and `(4,1)` root, `(2,2)` undefined.
- Plant placement on `(2,1)` makes `(2,2)` root; placement on undefined `(2,4)` rejects and spends nothing; root growth is an 8-neighbour ring.
- Energy cases from `game.test.js:864-894` (0/1/2 amps → .1/2.31/4.961/s; negative rate with one amp → −.81/s), converter −1.9/s example, cost/CD 18/5.4,16/4.86,25/8,3; brownout case at `game.test.js:1706-1724`.
- Solar chain: 10 energy/100 damage at N0, then20/200,40/300; after15.5 s reset to10/100 (`game.test.js:1799-1839`).
- Golden wave 1/2 queues, rows, HP and batch sizes above; first pulse only after 1.15 s, next only at ≤5% survivors or 60 s; clearing adds28/38 energy, +6 core, 3 parts (≥1 G/M), waveIndex++ and 13 s prep (`game.test.js:698-760,3859-3975`).
- Early start at prepRemaining15 adds25; after wave3 then6 a 7×7 board becomes9×9 then11×11 with old units/cells shifted +1,+1 (`game.test.js:572-622`); endless pure-function cases from `game.test.js:4383-4423`.
- Same seed + same command sequence must produce equal **canonical full-state** snapshots after every step; serialize→restore mid-wave→continue yields identical next states; commands with a stale/future Tick are rejected, never silently applied (`Simulation.cs` currently fails this contract).

Explicitly out of S1: all other card/enemy behaviors, wave3+ gameplay, all modifications/bench/corpse/warehouse, Arkfall/Observer/Chaos play, save slots, sandbox, final Review. Keep the code seams so these can be added without changing the rules shell.

---

## 4. Obvious current C# defects to fix before/with S1

1. **State hash is not a state fingerprint.** `StateHash` is an additive `long` starting from tick/wave/core/parts/mode/energy and only adds HP/position/card/gate for living units and HP/X/row for enemies (`Simulation.cs:486-493`). It omits phase, RNG cursor, spawn queue/timer, cooldown slots, bench, grey map, max HP, mods, stability, shields, phase, attack timers, inherited mods, eating target, slow/stun/mark, gravity/portal timers, records, command log, etc.; field order is commutative, floats are truncated (`Hp*10`, `X*100`), and long overflow is unchecked. Two different states can report the same hash. The determinism test (`SimulationTests.cs:6-13`) only proves two identical copies with one initial deployment agree after600 ticks, not full-state equality.
2. **Command/tick validation is absent.** `Command.Tick` exists (`Simulation.cs:16-31`) but `Apply` ignores it (`Simulation.cs:187-193`); commands can arrive early, late, out of order, or twice, and a caller may call `Step` any number of times without a sequence check. `CommandLog` records only accepted commands and excludes some initial state. Need an explicit `ApplyAtTick` contract plus a full snapshot/replay check. Also validate enum values: `CardInMode(Mixed, (CardId)999)` returns true and the deploy path falls through to default cost/CD/HP (`Simulation.cs:110-117,122-159,211-238`).
3. **Enemy inheritance has no effect.** `Inherited` is populated but not read, so C# enemies never get the Web +18% max HP, +18% HP, +12% damage, +4.5% speed or inherited mod effects; only Gear Host gets one machine mod and no corpse/loot path exists (`Simulation.cs:437-439`, Web `game.js:5405-5459`). This is not a cosmetic omission: killing/inheriting is the Web core loop.
4. **Recall while being eaten leaves a dangling target.** `Recall` removes a living unit from `Units` without cancelling `Enemy.EatTarget/EatLeft`; `DamageUnit` is not involved, so the enemy can finish and set HP 0 on the benched object, adding an inherited mod from an unavailable target. Web explicitly cancels eating on bench (`game.js:1544-1563,4074-4093`). Also no FIFO cap on `Bench` and selecting/using a bench unit is implicit rather than explicit.
5. **Overload and modifiers are only labels.** C# checks stability only with `<=30` (Web `<40`), never applies the Web ×1.18 attack-interval penalty, never recovers mods on overload death, never gives nerve's max-HP penalty. Equip hard-codes `65/30` instead of `100-sum(cost)`, and `ModIndex` indexes a Chinese name array rather than data records (`Simulation.cs:240-253,348,454-460`).
6. **Energy can go negative and consumers are not gated.** Non-gate path `Energy += (income-gateLoad)*Dt` has no clamp and no brownout group shutdown (`Simulation.cs:298-315`); a negative consumer can keep running. This violates both the Web `max(0,...)` and the energyActive semantics that gate cost/CD/level/purification.
7. **Card stats and mode semantics contain direct contradictions.** `SymbiosisLevel` counts every friendly card, not plant cards, and never applies the +100 HP per level (`Simulation.cs:269-274,327-335`). Mark applies +30% to all damage for 2.8 s (`Simulation.cs:276-279,356`), while Web is +20% ×1.2 observer passive for3.64 s. `Frequency` invents a stability/stun threshold not present in Web. `Cost`/`Cooldown`/`BaseHp` defaults and wrong values (see§1.2) silently accept unknown cards.
8. **`Review` can mislabel live state and rests on incomplete records.** `Review.cs:13` treats any non-`Won` state as a core-loss review; `Review.cs:15-39` ignores the type dictionaries recorded in `WaveRecord`; no finished-phase guard. The text's advice thresholds are magic numbers, not a rule from the Web telemetry.
9. **Documentation/test claims are ahead of the runtime.** At `258b38c`, `M1-scope.md:28-31,50-60` says four-mode automatic games and four new Headless/EditMode cases PASS, but `Tools/Headless/Program.cs:5-42` contains only the old Symbiosis determinism/loop checks, and `Assets/Tests/SimulationTests.cs:4-27` has three tests. `Assets/Tests/GameDataTests.cs` added by `258b38c` verifies catalogue *shape*, not these mechanics. Fix the claim or land the missing tests; otherwise a green suite gives false confidence. The `protocol-cards.md` stale counts and energy description reinforce that problem.
10. **View depends on the constants that parity must remove.** `GameBootstrap` row edges and normalized positions use `Simulation.Rows/Cols` (`GameBootstrap.cs:74-100,283-315`); a sim that correctly changes board size will render off-board or clip until the view consumes per-state `rows/cols` and `terrainVersion`.

---

## 5. Suggested order after S1

1. **Enemy/content slice:** all8 types, 6 mods + corpse loop, elite rotation, waves3–10, exact per-wave/scaled stats and mod spawning, then full Chaos endless director.
2. **Arkfall slice:** remaining7 cards, E-driven stats, shields/guard, purification, mobile path/redeploy, chain and radiance waves. Then **Observer slice:** node beams, curvature, gravity vector field, all observer stances, temporal rewind/revive, phase anchor; then five Chaos cards.
3. **Save/replay/sandbox/review:** canonical snapshot, RNG cursor/entity IDs, restore hardening, five-unit codex sandbox, full per-wave records and rule-based review; port the Web test suites incrementally into NUnit/headless, with golden fixtures from Web at each slice boundary.

A useful non-negotiable rule for those slices: an unimplemented Web id must return a clear “not ported” failure; it must not fall through to a default 50-cost/6-cooldown/100-HP unit. That is currently possible because of the enum/switch defaults (`Simulation.cs:122-159`).
