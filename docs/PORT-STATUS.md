# GG-LF native Unity port — status audit (latest refresh, round 107)

Head commit: `d069bb2` (plus this audit refresh). Target project:
`D:\GG-LF-Unity\GG-LF-Unity-M0`. The objective is **not complete**; the goal
remains active. This file records what can be relied on now and what is still
missing, so the next iteration does not confuse "implemented approximation"
with "Web parity".

## Verified in this iteration

- **Unity EditMode suite: 98/98 passing** (re-run after the in-flight-move save test;
  see `docs/PORT-PROGRESS.md` for the feature-by-feature history).
- **Native player build**: 0 compile errors; ran at 1920×1080; exit code 0.
  A combat screenshot showed: selected-unit detail card, 03 live hostiles,
  a projectile dot, `-36` damage floaters, top-right/bottom-right HUD panels.
- **Web differential combat probe** (`Tools/Parity/web_multi_formation_probe.mjs`):
  the same full-root 7-wall / 35-multi-shooter formation loses at wave 8 on
  both engines, with cleared=7, kills=153, leaks=15, core=0 (seed 123).
  Re-ran the Web reference probe at round 79: identical guard 10741 result,
  confirming the recorded comparison still reproduces.
  After anchor/spatial corrections the native re-probe still ends at wave 8
  with the same outcome and guard 10780 vs Web 10741 (39 ticks / 1.95s gap,
  narrowed from 134 ticks), which is further evidence of shared balance.
- **Campaign spawning smoke**: actual `StartWave` seven-pulse queues were
  driven through all ten waves; they empty, board grows 7→9→11 and Phase
  becomes Won at ClearedWave 10 (enemies are killed by the test each tick;
  this is not a real-combat win proof).
- Web `tests/game.test.js` was used as the behavioural reference while porting
  individual rules; all 12 original card data records and 8 enemies are
  generated from Web data by `Tools/Data/extract_game_data.mjs`.

## Implemented in the canonical native engine

- All 40 cards across plant / Arkfall / Observer / Chaos; 8 enemies; 6 mods;
  10 campaign waves; Chaos endless formulas, board growth and 1,000-enemy
  scaling; exact protocol costs/cooldowns/prerequisites and live board checks.
- Plant economy, synergy, converter/amp/root/core, clean-lawn bonuses, root
  growth, spores, weavers, traps, reclaim/rot, multi-head shooter queue parity.
- Waves 1–10 spawn pulses, rewards, early start, mod/gear drops, elite
  schedules, inheritance, corpses & excision, warehouse cap.
- Arkfall economy/E levels, guards/shield aura, barrage/heal, infantry/sniper,
  wall/gate, radiance waves, radiation-trooper E2+ rot purge, shieldman/arc.
- Observer accumulators/nodes/beams, curvature drain & EMP shapes, gravity
  controller / lens baseline, EMP shock field, observer stances, chrono rewind
  & graveyard revives, continuous spatial-observer row drift with PosRow/DriftRow.
- Chaos infinite energy, zero cost rules, singularity device, collector cap,
  observer activation field, EMP activation, endless waves & board sizes.
- Procedural audio (26 cues + ambient), select/deny UI feedback, mute.
- Versioned JSON save/continue incl. RNG, board, cards, units/bench, enemies,
  projectiles, pending shots, rot/corpses, warehouse, waves and accumulated
  stats; best score, per-faction win/fail counts and Chaos unlock in PlayerPrefs.
- IMGUI rendering: diamond board, glyph atlas tokens, two-column card tiles,
  bench with recall/redeploy, battle log, wave banner, inspector with bars and
  curvature slider, bottom-right hostile signals, enemy lane projection,
  live projectile dots and enemy/unit damage floaters.
- Move orders for mobile human units with legality checks, duration formula and
  visual slide. It is a destination slide, not Web's corner-by-corner path.

## Known gaps (must not be called "near-indistinguishable" yet)

1. **Profiles & corruption**: native now has three fixed independent save
   slots (slot1/2/3) with scoped saves, editable per-slot names and
   win/fail/best/wave counters (slot 1 preserves old keys) plus a procedural
   failure-corruption tint/crack overlay on the four title glyphs. Names are
   trimmed, length-capped and collision-checked against other slots; the three
   profiles map to lawn codes 03/04/05. Still missing: the exact Web SVG crack
   texture art / corruption stage styling.
2. **Sandbox/codex**: the headless arena core now exists
   (`CanonicalSimulation.CreateSandbox` / `StepSandbox`, neutral 5×5 with a
   centered observed unit, real combat passes, and the Web five-enemy arena
   layout via `SpawnSandboxArenaEnemies`). A minimal native codex overlay is
   reachable from the title (live board, stats, enemy HP, card cycling, restart,
   back), but the observation log/report detail and browser-style art are not
   ported yet.
3. **Movement / fields**: redeploys follow the cell-corner path in real time
   with intermediate Row/Col cell sync and combat, mid-walk rerouting to a
   nearest free cell from the fractional path anchor, and destination
   reservation. The shared controller/lens/space field uses cell-grid bilinear
   sampling and two-axis drift; wider stance-driven spatial attack envelopes
   remain approximate.
4. **Remaining rule edges**: corruption/rot interaction edge cases; full
   spatial attack envelopes; any mechanics only covered by Web tests not yet
   separately ported.
5. **UI fidelity**: many overlays/settings/end-screen variants, codex art,
   damage-type hit FX, exact typography/layout and animations are simplified.
6. **Validation**: the scripted infinite-energy fill policy now clears all ten
   waves by real combat on native (Won, 525 kills, 0 leaks, core 220) and on
   Web (guard 6835 vs native 6815). The Web repo robot also has a
   normal-economy win (plant/balanced/seed1000, wave10, 100% core, 0 leaks,
   2081.4s). Native replay of its 975 action records currently diverges at
   wave5 (action mapping is not equivalent), so no verified native
   normal-economy campaign win yet.
7. **Score parity**: all terms of Web `scoreGame` now have native counters —
   energyCollected via clickable/hover motes (×0.35), weakened via the public
   `WeakenEnemy` operation (×8), plus the earlier kill/elite/inherit/mod/part/
   core/rot/vine/leak/endless-wave terms.

## Recommended next order

1. Reconcile the remaining wave-clear timing delta (39 ticks on the formation
   probe; first robot-replay boundary at 41.5s) and obtain a normal-economy
   native win proof.
2. Port the codex event log/report detail and browser-style codex art; exact
   corruption-title SVG styling.
3. Finish stance-driven spatial attack envelopes, corruption/rot edge cases,
   and the remaining touch/UI/damage-FX polish.
4. Add more automated parity probes (movement, codex, edge rules) and run a
   verified human/release playthrough against Web.
