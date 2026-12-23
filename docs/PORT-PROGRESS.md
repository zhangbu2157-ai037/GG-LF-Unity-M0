# Native full-port progress

This file tracks the canonical native rewrite. The legacy `Assets/Sim/Simulation.cs`
still drives the current `GameBootstrap`; the Web-rule engine lives in
`Assets/Sim/Canonical/CanonicalSimulation.cs` (namespace `GeneGearSim.Canonical`).

## Implemented (canonical engine)

- Data-driven 12-card plant catalogue, 7x7 square board with two root columns,
   300 starting energy, 220 core, 22 s prep, 13 s inter-wave prep.
- Converter cost/cooldown compounding, amplifier `x1.1^n` / `x0.9^n` rate,
   0.065/s rot drain, grouped brownout shutdown.
- 8-neighbour root growth, root+rot annihilation, rooter vines, plant clean-lawn
   regen/damage bonus, sprout synergy HP/damage/rate, wood wall regeneration.
- Exact seven-pulse queues for waves 1-2, deterministic rows, HP multipliers,
   early-start bonus, wave reward/+6 core/3 warehouse parts, board growth after
   waves 3 and 6.
- Solar strike chain cost/damage, purge powder.
- 2D projectile shooting at 5 cells/s with first-hit segment collision.
- Extra plant cards: devourer, multi_shooter, spore_reclaimer (corpse salvage
   and rot cleanup now wired), plus weaver with radius 2/3 patches, 8-way
   links to rooters/weavers, vine strikes and life-spring pooling/healing.
- Basic enemy roster: blightlord rot-feast/rot seeding & other-row projectile
   shield, wallbreaker siege + execution lock, silencer psychic pulse/jam,
   acid spitter ranged acid puddles, per-enemy timers; elite spawning uses the
   Web schedule, row order and mod-free base behavior.
- Mods & warehouse slice: 6 data-driven mods, 30-cap warehouse, wave rolls with
   one G + one M, stat recalculation (HP/damage/attack speed/interval/regen),
   stability 100/65/30 overload burn, 18-energy corpse excision, modded death
   corpses, selfgear rot, enemy inherit rolls/stat gains, inherited loot,
   reclaimer corpse salvage, quarantine eat shields, photoskin vulnerability,
   blindspore slow, rootdrill bonus vs inherited targets.
- 19 new EditMode tests in `CanonicalSimulationTests` (32 total in project).
- **Canonical in-game view for Symbiosis**: starting 共生协议 from the title now
  uses `CanonicalSimulation` via `GameBootstrap.Canonical.cs` — diamond 7x7 board
  that follows expansion, live energy rate, 12-card rail, warehouse/mod buttons,
  optional corpse excision, inspector, early-start button, pause/help/end and
  hotkeys. Other protocols still use the legacy M1 view; they are not converted yet.

## Not yet in canonical engine

- Mod Forger corpse/sample forging.
- Bench and free redeploy; full enemy control/stun/spatial drift handling.
- Arkfall, Observer, Chaos cards, endless counts, saves, sandbox, audio, UI swap.
- Arkfall/Observer/Chaos still bind to the legacy M1 `Simulation` view.

## Next order

1. Complete the remaining enemy mechanics and elite waves for a full 10-wave plant run.
2. Move `GameBootstrap` to `CanonicalSimulation` (or an adapter), making the new
   rules visible to the player.
3. Port Arkfall, Observer, Chaos and the remaining UI screens.
