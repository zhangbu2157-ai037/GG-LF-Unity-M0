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
- Extra plant cards: devourer, multi_shooter, spore_reclaimer (corpse salvage part
   still pending; rot-clean part works).
- Basic enemy roster: blightlord rot-feast/rot seeding & other-row projectile
   shield, wallbreaker siege + execution lock, silencer psychic pulse/jam,
   acid spitter ranged acid puddles, per-enemy timers; elite spawning uses the
   Web schedule, row order and mod-free base behavior.
- 14 new EditMode tests in `CanonicalSimulationTests` (27 total in project).

## Not yet in canonical engine

- Weaver and its vine-network spring/healing; Mod Forger corpse/sample forging.
- Corpse / excision / real 6-mod warehouse / inheritance / stability / bench.
- Exact elite integration (e.g. enemy-specific fx/sfx/notifications), enemy
   inherited-mod stat multipliers, eat-cancel threshold checks, spatial drift.
- Arkfall, Observer, Chaos cards, endless counts, saves, sandbox, audio, UI swap.
- The current IMGUI bootstrap still binds to the legacy `Simulation`.

## Next order

1. Complete the remaining enemy mechanics and elite waves for a full 10-wave plant run.
2. Move `GameBootstrap` to `CanonicalSimulation` (or an adapter), making the new
   rules visible to the player.
3. Port Arkfall, Observer, Chaos and the remaining UI screens.
