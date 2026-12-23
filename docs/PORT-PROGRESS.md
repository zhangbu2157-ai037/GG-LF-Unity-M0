# Native full-port progress

This file tracks the canonical native rewrite. The legacy `Assets/Sim/Simulation.cs`
still drives unconverted protocols; the Web-rule engine lives in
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
- **Arkfall foundation (canonical)**: all 12 Arkfall cards are deployable. Oil
   well, energy amplifier E level, electric accelerator cooldown aura, E-scaled
   regular/elite HP/damage/range/rate, guard shield aura with absorption and
   4s-delay regeneration, artillery barrage + rot blocker, emergency heal,
   infantry/sniper projectiles, rot-wall, radiation trooper area strike,
   shield trooper ally shield grants, arc scatterer chain falloff.
- **Observer foundation (canonical)**: all 11 Observer cards are deployable.
   Accumulator/node energy, node beam damage ticks and high-energy 3x3/beam
   state, curvature drain cooldown reduction, gravity controller pull +
   singularity drain, gravity lens field, EMP stun/damage/rot clear, ranger
   lane/circle marks, frequency slow/debuff/high execute, phase anchor phase
   invulnerability + burst, plus baseline ranger/temporal/spatial actions.
- **Canonical in-game view for Symbiosis, Arkfall and Observer**: starting any of
   the three from the title uses `CanonicalSimulation` via
   `GameBootstrap.Canonical.cs` — diamond
   board following expansion, live energy rate, 12-card rail, warehouse/mod
   buttons, corpse excision, inspector, early-start button, pause/help/end and
   hotkeys. Chaos still uses the legacy M1 view.
- Unity EditMode suite: 39 tests, all green (legacy + canonical).

## Not yet in canonical engine

- Mod Forger corpse/sample forging.
- Bench and free redeploy; full enemy control/stun/spatial drift handling.
- Arkfall exact riders: +6 kill energy and pinned-target +35% faction bonus,
   shield trooper damage transfer at E>=1, progressive radiation rings at
   0.25s cadence and accelerated rot cleanse, shield source caps, exact
   corruption/rot interactions.
- Observer exact riders: EMP shock fields and scatter state, spatial observer
   projected phase/pull fields, temporal observer rewind and graveyard revival,
   curvature amp drain slider and ally energy discount, full stance-driven
   spatial attack envelopes; Chaos (5 cards + mixed rules), endless counts,
   saves, sandbox, audio, art and full UI parity.

## Next order

1. Complete Observer stances/EMP fields/chrono revival and curvature slider.
2. Port Chaos (5 cards + mixed rules), then remaining Arkfall riders and bench.
3. Move the remaining screens to canonical, then saves/audio/art polish.
