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
- **Chaos foundation (canonical)**: all 5 Chaos cards are deployable. Infinite
   Energy locks energy at 1,000,000, reports 20/s and makes non-fixed-cost
   cards free; Singularity Device halves enemy speed and raises all enemy
   damage taken to x1.5; Curvature Collector doubles shield effectiveness and
   caps each hit at 50% current HP; Singularity Activation grants
   space/scatter/high states in a 5x5 field for 30s; EMP Activation adds 3000
   shield and doubles E-scaling for 30s.
- **Chaos endless flow**: procedural endless waves from the Web
   `makeEndlessWave` rules (2/1.1 growth counts, elites from wave 3,
   1.05^(id-1) HP multiplier, crawler/biter/gearhost pattern, 12% acid-spitter
   substitution, 1000-enemy cap with frozen ratio), per-wave rewards and board
   growth at power-of-two cleared waves (5→7→9→11→13→15), continuing past wave 10.
- **Canonical in-game view for all four protocols**: title starts route to
   `CanonicalSimulation` via `GameBootstrap.Canonical.cs`; Chaos uses a 5x5
   board, tabbed 4-faction card library, diamond board, live resources,
   warehouse/mod buttons, corpse excision, inspector, pause/help/end and
   hotkeys.
- **Bench / recall / redeploy**: 5-slot newest-first bench; recalling frees
   footprint, clears vines/pending volleys/enemy eat/execute targets and keeps
   HP, mods and stability; redeploy has no card cost or cooldown, preserves
   state, and replays arrival effects (roots/vines/wall rot block); overflow
   discards the oldest bench unit. Canonical rail shows bench slots, a 回收
   toggle, click-to-bench, then click-target-to-redeploy.
- **Enemy birth mods and Mod Forger**: campaign spawn chance 10% from wave 4
   for normals / wave 8 for elites growing ×1.5 per wave (capped 100%);
   endless grows ×1.1 per wave. Birth picks one of six mods and applies the
   usual inherited stat block. Mod Forger pulses every 6s: consumes the
   nearest mod-bearing corpse in 2.5 cells for one random unused mod (tracked
   as forged, does not drop loot), otherwise forges one eligible normal enemy
   within 1 cell once (`forgedBirth`), respecting 1/2 inheritance capacity.
- **Observer stance/rewind follow-up**: EMP now creates a 10s shock field
   (scatter source) and +100% haste for 10s; enemy position history is sampled
   every 0.75s (cap 12, crowded cap 5); Temporal Observer now rewinds targets to
   their earliest in-window snapshot (or to the lane gate in space stance), and
   with no target revives the newest eligible graveyard ally at half HP (full HP
   in high-energy stance), clearing mods and using the nearest free column.
- **Procedural audio**: ported all 26 WebAudio synthesised cues (select, place,
   deny, collect, shot, beam, spore, bite, kill, unitDown, leak, wave, clear,
   eat, eatDone, inherit, purge, emp, strike, overclock, mod, shield, chrono,
   excise, win, lose) into runtime-generated `AudioClip`s with tone/noise
   layers, envelopes and pitch glides. Ambient low drone loops in the
   background. `M` toggles mute; `gg_lawn_muted` persists via PlayerPrefs.
   Simulation emits sound events for card placement, tactics, waves, kills,
   leaks, mod installs/excisions, forge/inherit, EMP and observer actions.
   UI selection (card tiles, tabs, mod buttons, bench slots, inspector and
   hotkey card picks) now plays `select`; rejected placement/equip/redeploy/move
   actions play `deny`, matching the Web feedback cue behaviour.
- **Save / continue**: `CanonicalSaveSystem` writes a versioned JSON snapshot
   under `Application.persistentDataPath` (atomic tmp→move) with full simulation
   state: RNG, phase/timers/resources, board/Cards, units/bench with mods and
   stability, enemies with inheritance/history/targets, projectiles, pending
   shots, acid, corpses, lens/activation/shock fields, graveyard, warehouse,
   spawn queue/batches/pulse. Title shows local-save status and a 继续上局
   button; auto-save runs after each cleared wave and on win/loss.
- **Arkfall / spatial rider pass**: non-leak kills grant +6 energy; units deal
   x1.35 to pinned enemies (same -0.05..0.72 gap rule, latent devourers
   excluded); Shield Troopers transfer 30/50/80/100% of ally damage at E1/2/3/4
   through their own shields before HP. Spatial Observer now projects a 3x3
   phase-immunity aura while in space stance and is always phase-immune itself
   (psychic/execute bypass remains).
- **Curvature dial**: inspector slider writes a rounded 0–16/s `CurveDrain`
   (`SetCurvatureDrain`); 5% card cooldown reduction per point capped at 80%;
   active curvature aura halves negative energy rates of other units within 2
   cells; active drain >=9 expands EMP targeting from 3x3 to 5x5 (elevated
   curvature drain is ignored under Infinite Energy).
- **Exact EMP shape + field masks**: ported the nine Web `EMP_CURVATURE_SHAPES`
   3×3→5×5 masks (cross at drain 0, stepped outlines, full 5×5 at >=9), not just
   a radius toggle. Shock fields store the exact target cells for scatter-state
   checks; board expansion shifts shock keys, activation fields, graveyards and
   lens fields; SaveObservationField round-trips the field cell keys.
- **Glyph token presentation**: generated a 35-cell transparent atlas from the
   Web `glyphIcon` / `enemyIcon` SVG bodies (all 27 card glyphs and 8 enemy
   types) into `Resources/Art/glyph_atlas.png`; the canonical view now draws
   circular unit/enemy tokens with faction/elite color, glyph icons, HP bars and
   inherited counters. The card rail also shows each card's glyph. The diamond
   board and 5/7/9+ layouts were enlarged to match the Web screenshot scale,
   with a dark green background and the Web resource labels.
- **Canonical HUD layout pass**: top-centre HOSTILE CONTACT / wave name / sub
   banner (matches campaign and endless names), left batlog panel, bottom-left
   five-slot bench with tokenized unit cards and the 回收 toggle, plus an
   adaptive log width for larger boards. The previously duplicated bench rail
   was removed. A player screenshot was checked at 1920×1080.
- **Selected-unit detail card**: floating top-right deployed-unit panel with
   faction glyph token, name, synergy/E, HP/SHIELD/STABILITY bars, mods,
   attack stats, wrapped Web card description, close button and
   「进入备战席」 action. Curvature amplifier keeps the drain slider inside this
   card. A 1920×1080 screenshot with a selected Sprout was checked.
- **Two-column card grid**: the canonical rail now lays cards out as Web-like
   glyph tiles (2 columns): faction-tinted glyph, name, cost, cooldown and
   short label; unavailable cards are dimmed. Chaos keeps its four-faction tab
   buttons above the grid. A 1920×1080 screenshot of the grid was checked.
- **Hostile-signals HUD and title records**: bottom-right 330×104 panel shows
   prep/combat phase, live enemy count, current wave name, rot cells and core;
   title faction cards now show per-faction wins and best score beside the
   style line. Title storage is the same TitleProgress PlayerPrefs records.
- **Projectile & enemy projection**: enemy token Y now follows the Web
   `laneY(row,colF)` formula (removed the old half-cell upward offset), and
   live `CanonicalProjectile` positions are rendered as faction-tinted glowing
   dots from RowF/Col. This makes projectile flights align with target tokens.
- **Damage floaters**: per-frame HP tracing now spawns short-lived rising
   `-N` floaters above damaged enemy and unit tokens (aggregates per frame,
   cap 140, fade after .75s; traces reset on new game/load). No simulation
   state is changed by this HUD-only feature.
- **Hit flash and heal floaters**: a detected HP drop also lights a short
   (0.18s) warm halo around the damaged token, and HP increases of >=8 spawn a
   green `+N` floater (small passive regen is intentionally ignored). These
   use the same per-frame HP trace and remain HUD-only.
- **Post-HUD player build check**: rebuilt the native player after the rail,
   inspector, hostile-signals, projectile, damage-floater and audio-feedback
   changes; ran it at 1920×1080 and captured a combat frame. The screenshot
   showed the selected-unit card, 03 alive hostile count, visible projectile
   dot, two `-36` floaters and top-right/bottom-right HUD panels with no
   runtime errors (player exited 0; build 0 errors).
- **Move orders**: selecting a mobile human unit (MoveSpeed >0) then clicking an
   empty lawn cell issues `OrderUnitMove` — checks phase, friendly occupancy,
   corpses, rot and movement lock; computes duration `max(0.12, distance/speed)`
   and records from/to for a visual slide. The unit stays combat-capable; its
   destination occupancy/attack logic is immediate (no full path re-routing).
   Move fields round-trip through the save snapshot.
- **Title progression**: per-faction win/fail counters persist in PlayerPrefs
   (`gg_progress_wins_*`, `gg_progress_fails_*`); canonical wins/fails are
   recorded exactly once per run (including loaded terminal saves). Chaos is
   locked on the title until plant, human and third each have >=1 win, with a
   locked-card explanation; the canonical start guard still enforces it.
- **Fixed three-profile saves**: title header now selects 01/02/03 save slots
   (`gg_profile_current_slot`). Each slot has its own
   `gglf_canonical_slotN.json`, slot-scoped win/fail/best counters and its own
   Chaos unlock; slot 1 keeps the legacy unprefixed keys. Save/load/clear and
   the continue button use the selected slot. Slots show 已登记/未登记 status.
   The save box also hosts an editable per-slot name (trimmed, max 16 chars,
   default 守备者 01/02/03), persisted under `gg_profile_name_<slot>`. Variable
   lawn numbers, unique-name validation and Web's full named registry UI are
   still missing.
- **Run statistics and best score**: tracks kills, elite kills, inherited mods,
   installed mods, parts collected, leaks, cleared rot cells, vine-purged rot,
   waves cleared and core; computes the Web score formula's currently tracked
   terms (kills/elites/inherited/mods/parts/core/rot/vines/leaks + endless
   wave bonus), persists stats in the save, and records the per-faction best.
   The end overlay now shows score, best, kills/elites, inherited, leaks,
   mods installed, cleared rot and core instead of only wave/core.
- **Spatial row drift**: enemies carry continuous `PosRow`/`DriftRow`; Spatial
   Observer fields apply per-tick acceleration `(centerRow-posRow)*pull*6` in
   its area/5-row band, exponential drag 6/s, drift cap 3 cells, and update the
   integer lane with `floor(posRow+0.5)`; token drawing follows PosRow. PosRow
   and drift round-trip in saves (with an old-save fallback to Row).
- **FireUnit modifier parity**: projectiles now apply mark amount
   (`1 + MarkAmount`) plus the third-faction extra ×1.2 when the target is
   marked; ranger hits use the same formula. Plant clean-lawn ×1.2 and regen
   now use `FactionHas('plant')`, so they also apply to every unit in Chaos.
   Multi-volley cleans up the same condition.
- **Arkfall wall purification**: every tick the wall reasserts a 1s rot block
   and clears its own cell; E>=2 pulses every 1.0s — E2 clears one rot cell in
   its 5x5 area, E3 clears all of the 3x3 then one more in the 5x5, E4 clears
   all of the 5x5. Purged cells get a 2s rot-block window.
- **Full campaign spawn smoke**: a new EditMode test drives real `StartWave` /
   spawn-pulse queues through all 10 campaign waves (killing spawned enemies
   each tick), confirming all queues empty, wave completion advances, the board
   reaches 11×11 and Phase becomes Won with ClearedWave 10.
- **Spawn-total and mote-save assertions**: the campaign smoke now also checks
   each wave's total against Web `startWave().spawnTotal` for plant/seed 77 —
   `2,4,10,14,22,33,51,78,121,190` (elite additions included), 525 kills and
   zero leaks. A separate round-trip test saves a live mote, mote timer/RNG and
   energyCollected stat and asserts restore equality.
- **Multi-head volley parity**: the candidate scan (row band 1, N=8 → 2;
   forward gap −0.3..range, sorted by gap then id) is now shared by queueing
   and retargeting. A queued head whose target died retargets to the next
   candidate instead of fizzling; queued heads are cancelled if the shooter
   leaves the field (e.g. benched) instead of firing from the bench.
- **Differential combat probe**: added
   `Tools/Parity/web_multi_formation_probe.mjs` (+ README). The same
   full-root formation (7 walls + 35 multi-shooters) was run on the Web engine
   and the native engine: both lose at wave 8 with cleared 7, kills 153,
   leaks 15, core 0 (native guard 10607 ticks vs Web 10741). This confirms that
   the bot's wave-8 loss is shared Web balance, not a Unity regression.
   After the unit-anchor and bilinear-field corrections the native re-probe
   reached the same outcome with guard 10780 vs Web 10741: the gate gap had
   narrowed from 134 to 39 ticks (1.95s).
   Wave-transition timeline check (guard tick offsets native − Web): wave1
   start 0 / clear −1, wave2 start −1, wave3 start −1 / clear +1, wave4 start
   +1 / clear −2, wave5 start −2, wave6 start +5 / clear +13, wave7 start +13
   / clear +36, wave8 start +36 / lost +39. Kills and leaks match at every
   transition; wave-8 combat length differs by only 3 ticks. The residual is
   therefore small event-order timing, not a missing wave-8 path.
- **Energy motes**: dedicated deterministic mote RNG stream spawns one every
   4.6–6.8s while in prep/wave (max 3, 10s life, 18% chance value 32 else 22)
   at a random row/colF; clicking the rendered glowing ✦ banks it. Plant/Chaos
   ×1.35 (rounded), adds to Energy and `StatEnergyCollected`, and the Web score
   now includes `energyCollected ×0.35`. Motes, timer, RNG state and stat are
   saved/restored. Painting the pointer across a mote also banks it on the next
   Repaint frame, matching Web's hover-to-auto-collect quality-of-life path.
- **Per-profile wave records**: the highest wave reached in prep/wave now
   persists as `gg_progress[_slotN_]waves_<faction>` and never decreases. The
   title faction cards append 最远 N 波; records are scoped per profile.
- **Failure-corrupted title glyphs**: the big 草坪碎片 title is now four
   separately drawn seat glyphs. Each seat's failure count (clamped 0..5)
   darkens its glyph toward red and overlays up to five procedural crack
   strokes; at 5/5 the glyph is fully reddened. This is an approximation of the
   Web SVG crack art, not the original crack texture set.
- **Unique profile names**: `TitleProgress.SetNameFor` now returns success and
   rejects names already used by another slot (case-insensitive, trimmed);
   the title text field keeps the previous valid name when a collision is
   typed. Empty names still fall back to 守备者 0N.
- **Expansion shift coverage**: board expansion now also translates live
   energy motes, queued SpawnEntry rows, in-flight move origins and active
   radiance-wave anchors; enemy history rows shift too for chrono rewind.
   Two new tests cover mote/queue and move-origin/history shifts.
- **Ark sniper pierce**: after its primary projectile is spawned, E>=1 hits
   following enemies in the same lane behind the primary target (sorted by ColF):
   E1 one, E2 three, E3 all within range (+60 for E3); each takes the same
   computed shot damage immediately. Added a regression test (primary still in
   flight, first behind target loses exactly 400 at E1).
- **Spatial drift shedding**: stunned, eating, blocked, ranged-attacking and
   control-immune enemies now clear spatial DriftRow instead of carrying old
   momentum; control-immune enemies are pinned to zero as in Web. Added a
   stunned/immune regression test.
- **Temporal rewind charm**: the chrono observer is initialised with its
   one-shot charm. Lethal ordinary damage or an eat attempt now consumes the
   charm instead: HP is clamped to 1, phase/immune-to-ordinary-damage begins for
   10s, HP heals at MaxHP/5 per second for the first 5s, then the charm ends.
   Bypass/erase kills skip it. State fields and cooldown timers save/restore.
   Added a lethal-hit + heal regression test.
- **Wallbreaker suppression + mark immunity**: while a wallbreaker lives, nearby
   Arkfall regulars/elites get `UpgradeSuppressTimer=2.5` and their shared E is
   reduced by 1 until the aura clears. Silencer's `MarkImmune` now prevents
   ranger marks and mark-amount/mark-faction damage bonuses. Added 2 tests.
- **Bench clears movement**: benching a mobile unit now zeroes its MoveDuration
   (the pending visual slide is discarded), matching Web's stop-move on bench;
   redeploying it no longer replays the stale origin. Added a regression test.
- **ImmuneReality parity**: units now carry base/current immune reality state
   from `def.ImmuneReality`; spatial phase aura and rewind charm grant it, and
   it expires with the phase timer. Immune-reality units no longer block
   enemies, are skipped by acid/psychic/execute targeting and can't be eaten;
   the picker uses the existing phase check for damage. Fields save/restore.
- **WeakenEnemy parity**: added Web's public weaken operation — first call trims
   current/max HP by 15% (rounded, min 1), refreshes a 6s weaken timer and
   `weakenedBy`, rejects control-immune enemies, and increments
   `StatWeakened` / score ×8. While weakened enemy melee/ranged damage is ×0.7,
   forge/execute/suppression are skipped. Weaken fields are saved/restored.
- **Board hover/selection feedback**: hovering a legal drawing-time diamond
   lightens its fill/border; the currently inspected unit gets an additional
   plant-green ring outside its token so the inspector target is obvious.
- **Field overlays**: active gravity-lens 5×5 zones, observer activation
   fields (5×5) and EMP shock-field cells now tint their diamonds (violet,
   amber and blue-violet respectively) so the player can see active area
   effects instead of only their numeric consequences.
- **Field-overlay player check**: rebuilt the native player (0 errors, exited
   0) and captured a 1920×1080 frame with injected gravity-lens, activation
   and shock fields. The three overlapping violet/amber/blue-violet tints were
   visible over the diamond board without breaking tokens, card rail, HUD or
   the hostile-signals panel.
- **Selected-unit range preview**: while inspecting a unit, cells in its
   approximate attack envelope are tinted amber with a stronger border — lane
   shooters forward, radiance/trap/phase circles, multi-shooter row bands,
   spatial area/space row band, ranger circle in space, etc. Non-attacking
   buildings are not tinted. This is a display approximation of the live
   envelopes, not the full Web range-outline renderer.
- **Range-preview player check**: rebuilt the native player (0 errors, exit 0)
   and captured 1920×1080 with a deployed multi-shooter selected: the
   inspector showed 多头发射手 / HP 300, a green outer selection ring was
   visible, and its forward three-row amber preview region was drawn. (A
   missing sym_core in the first temp probe made that screenshot invalid; the
   corrected build includes sym_core and shows the inspector.)
- **12-second autosave**: canonical play now also snapshots every 12 simulated
   seconds in prep/wave (in addition to wave-clear and terminal saves), using
   the selected profile slot. The save clock is reset on new game and resumes
   from the loaded sim time, so switching profiles cannot cross-save.
- **Charm/immunity save hardening**: restore now derives base ImmuneReality
   from the card definition, treats an old save with no charm fields as an
   unused chrono charm, and keeps current ImmuneReality. Added a save round-trip
   test for charm phase, heal timer and immune-reality state.
- **Profile lawn identity**: the three profiles map to fixed lawn codes
   03/04/05; the title hero label, story paragraph and save-box status now use
   the selected profile's lawn number instead of hard-coded 03.
- **Pinned-bonus correction**: an earlier blanket ImmuneReality exclusion had
   accidentally removed phased/immune allies from the human ×1.35 pinned
   bonus, unlike Web `isPinned`. The exclusion is removed from IsPinned while
   EnemyBlockerAt still skips ImmuneReality; added a regression test.
- **Blocked-time hunger ramp**: enemies blocked against an ally accumulate
   BlockedTime and decay at 2× while free. Past 12s their melee damage rises
   by +9% per extra second, capped at ×4; BlockedTime is saved/restored. This
   adds Web's anti-stalemate pressure. Added a hunger-ramp test.
- **Mixed-tech instability**: when two or more different Chaos megastructures
   (infinite energy / singularity device / curvature collector) are alive at
   once, each bleeds 100 HP/s (bypassing shields); when only one type remains
   the drain stops. Added a durability-drain regression test.
- **Instability HUD warning**: while two or more mixed-tech megastructure
   types are alive, the wave banner area now shows a red
   「混合科技失稳 · 冲突巨构每秒损失 100 耐久」 warning, so the drain is
   visible before watching HP bars.
- **Shieldman self-exclusion**: its periodic shield grant now skips the
   shieldman itself (matching Web `updateShieldman`'s `ally !== unit` filter);
   nearby allies still receive the grant.
- **Shieldman regression test**: an E1 shield trooper pulse now proves it adds
   to a nearby ally's shield while leaving its own damaged shield unchanged.
- **Per-source shield caps**: each ally now keeps a `ShieldSources` ledger per
   shieldman; a giver can contribute at most `10 × its damage` total, and its
   contribution room does not refill when the shield pool is damaged. Grants
   remain additive across different shieldmen, and the ledger round-trips in
   saves. Added cap and save round-trip tests.
- **Unified bilinear spatial field**: gravity controllers, gravity lenses and
   spatial observers now contribute to a per-cell row+column acceleration field;
   enemies sample it with Web's bilinear interpolation (clamped to the board
   lattice), integrate DriftRow/DriftCol with drag 6/s, combined cap 3, and
   outside a core limit forward drift to 50% of walk speed. Direct ColF pulls
   were removed; DriftCol is saved/restored and drift clears on both axes.
   Added a controller row+column drift test.
- **Unit column anchor correction**: unit targeting/range geometry previously
   used `u.Col + 0.5`, while Web's `unitAnchor` uses `u.col` (the cell's
   integer column); that shifted firing ranges, projectile origins, observation
   beams, radiance wave centers, multi-shooter scans and observer targets by
   half a cell. All such unit anchors now use `u.Col`. Updated the radiance
   wave delayed-tick test to its corrected arrival time and added an
   overlapping-enemy regression test (old anchor missed it, new anchor hits).
- **Real-time corner path movement**: `OrderUnitMove` no longer commits the
   unit to its destination immediately. It builds the Web-style corner lattice
   route (start → best cell vertex → horizontal then vertical vertex leg →
   destination corner → center), and each unit update advances along the
   polyline using nearest-free cell selection among the rounded/floor/ceil
   candidate cells. Row/Col therefore move in real time through intermediate
   cells, and the unit remains combat-capable at those positions. Paths are
   saved, shifted by board expansion, cleared on recall, and the renderer
   follows the same polyline. If the destination is claimed while walking,
   the unit picks the nearest free cell (excluding enemy-held fallback cells)
   and restarts its path from the newly synced current cell; new orders also
   reject a destination already reserved by another walker. The rerouted path
   now starts at the exact fractional position on the old polyline (the test
   asserts a non-integer start point), and its duration is measured from that
   anchor.
- **Headless codex sandbox core**: added `CanonicalSimulation.CreateSandbox`
   (unit cards only; neutral 5×5 arena; unit centered; Energy/Core 1e6;
   clear sandbox flag/ticks/observed unit) and `StepSandbox`, which runs the
   real unit/enemy/projectile/observer/vine update passes without campaign
   waves, economy, motes or rot spread. Tests cover neutral terrain, rejection
   of non-unit cards and real combat damage over 60 sandbox ticks. The codex
   observation log/report and UI rendering are not ported yet.
- **Real-combat ten-wave victory proof**: with energy set to 1e9, the plant
   fill policy (initial 7 walls + 35 multi-shooters, then filling new rows
   with multi-shooters after 9/11-row expansion) now clears all 10 waves by
   real combat: native Won, 525 kills, 0 leaks, core 220, 78 units, 11 rows,
   guard 6815. The same JS policy on Web also wins (guard 6835, same outcome),
   leaving a 20-tick timing delta. This proves wave-10 combat completion; it
   is not a normal-economy balance proof (the still-losing low-energy bot
   loses wave 8 on both engines).
- **Codex five-enemy arena layout**: `SpawnSandboxArenaEnemies()` now spawns
   the Web arena's representatives in rows 0–4 at the rightmost column:
   biter, blightlord, crawler, wallbreaker, silencer. Added a layout test
   (types, rows, ColF=4, count) for parity with Web's `arenaEnemyLayout`.
- **Codex overlay UI**: the title now has a 图鉴演练 button opening a native
   codex screen: neutral 5×5 board with live unit/enemy cells and HP, five
   real arena enemies, observed-unit stats/description, previous/next unit
   cycling (all 40 card definitions filtered to unit cards), restart and back
   controls, and sound-queue draining while stepping the sandbox. Captured
   1920×1080 screenshot in the player: readable title/unit header, live enemy
   HP/cells, full right-side stats panel (after fixing initial header clip).
   The observation log/report detail is still not ported.
- **Codex live counters**: the overlay now also shows live sandbox kills,
   leaks, dealt damage and tick count from the real simulation stats;
   SandboxDamageDealt now accumulates DamageEnemy amounts only in sandbox and
   is asserted by the sandbox combat test.
- **End-screen score detail**: the terminal panel now also shows the tracked
   score inputs for energy collected, weakened counter, collected parts and
   vines purged, alongside the existing kill/elite/inherit/mod/rot/core lines.
- **Web normal-economy robot reference**: ran the Web repo's own robot once
   (`gg-robot`: `npm run play -- --factions=plant --personas=balanced --games=1
   --seed=1000`); it reports a win through wave 10 with 100% core, 0 leaks and
   mean 2081.4s, using sprout/devourer/spore_reclaimer without multishooters.
   A first native replay of its 975 action records diverged by wave 5 because
   collect/bench/install-mod replay mapping is not equivalent (505 actions
   accepted, 470 failed), so this is a Web reference, not a native proof yet.
   A follow-up diagnostic used the recorded collect values directly and
   granted missing recorded mod inventory before each install: 579 actions
   were then accepted. The first shortfall at t=41.84s was actually a timing
   boundary. A Web replay of the same action prefix at 41.8s had cleared
   wave1 (kills=2, cleared=1, full 21700 HP, no living enemies, energy 57.68),
   while native was still in wave1 (kills=1, cleared=0, 21689 HP, energy
   29.64) with a single biter alive at 56 HP, colF 3.55, AttackCooldown 0.25.
   Composition and maxHP were identical (3 amp, 3 converter, 1 rooter,
   8 sprout, 2 spore_reclaimer, 2 wood_wall; 21700), so this is a delayed
   final kill, not a unit-stat or economy mismatch. Per-unit dmg/interval/
   synergy values match too (sprout 55/2.02 at synergy5, 45/2.33 at synergy3,
   spore_reclaimer 10/1). Cooldown bookkeeping differs: idle native units keep
   large negative remaining cooldowns while Web reports 0, and the busy
   sprout at row5,col2 is 0.37s native vs 0.82s Web; readiness is equivalent
   for the negative ones. The remaining 56 HP is a firing-order/target
   availability timing difference still to trace. A
   retry-until-available variant
   consumed all 975 actions but diverged further at t=192.32 on a benchDeploy
   root-coverage rejection. These replays remain non-canonical diagnostics,
   not a normal-economy native proof or a test.
- **Post-codex player sanity**: rebuilt the native player after the codex
   overlay, live stats/damage counter, end-screen score details and 97-test
   set: 0 compile errors. Title stayed alive for a 4s launch check with no
   Exception/Error lines in Player.log.
- **Title codex-entry screenshot**: latest 1920×1080 capture confirms the
   「图鉴演练」 button is visible beside 「玩法简报」 on the title screen; the
   build reported 0 errors and the player exited 0.
- **In-flight move save round-trip**: added a test that saves mid-way through a
   real corner-path move, loads it, verifies path points and remaining duration,
   then steps the loaded sim and confirms the unit still arrives at its
   destination cell (3,2) with MoveDuration reset to zero.
- **Non-negative unit cooldowns**: matched Web's global clamp
   (`unit.cd = Math.max(0, unit.cd - step)`) at all ten canonical unit cooldown
   decrement sites. Idle units now store cd=0 instead of accumulating negative
   values (readiness behavior was already equivalent). Added an idle-cooldown
   clamp test. This also makes the t=41.8s cooldown snapshot closer to Web.
- Unity EditMode suite: 99 tests, all green (legacy + canonical).
- **Latest player launch sanity**: rebuilt the native player with the
   mixed-tech instability, blocked-time hunger, immune-reality, rewind-charm
   and per-source shield changes (0 compile errors). The player stayed alive on
   the title for 4s, and the player log contained no Exception/Error lines.
- **Mote/HUD player build check**: rebuilt and ran the current native player at
   1920×1080 after the mote, expansion-shift and drift changes. Build reported
   0 errors; the captured game frame showed the glowing ✦ energy mote on the
   board, Biter/Crawler tokens, two-column card rail, wave banner and HOSTILE
   SIGNALS panel; player exited 0.
- **Title progress build check**: rebuilt the native player after profile
   names, wave records and corruption overlays. In a 1920×1080 title capture
   (test failures 3/5/1/0 restored afterward), the four seat glyphs showed
   proportional red tint/cracks, the editable profile field and 01/02/03 slot
   buttons were present, and all four faction cards rendered their progress
   readouts. Build exited 0, player exited 0.
- **Help overlay copy audit**: removed claims for unimplemented zoom/pan and
   the full corrupted protocol entry; fired help now describes the real
   controls (including 1–6, Enter, F) and the actual 5×5→15×15 endless growth
   and energy-mote pickup. The 08 section references the real war-log/bench UI.
- **Radiance trooper waves**: `ark_rad` now selects the nearest enemy in its
   circular range and spawns a wave anchored at cast time: starts radius 0.5,
   grows 2.0 cells/s to range, damage ticks every 0.25s and each enemy is hit
   once per wave (0.12 collision pad); blindspore primary hit gets the slow.
   At E>=2 it purges one rot cell per 2.2s pulse (E3 1.4s, E4 0.8s/all cells),
   setting the 2s rot-block window.

## Not yet in canonical engine

- Authoritative current audit (including resolved items): `docs/PORT-STATUS.md`.
- Full acceleration fields for gravity controllers/lenses and path re-routing;
   move orders use a destination slide rather than cell-corner path animation.
- Arkfall remaining riders: corruption/rot interaction edge cases and other
   rules covered only by Web tests.
- Observer exact riders: full stance-driven spatial attack envelopes.
- Remaining profile gaps (exact SVG crack art), sandbox/codex and full UI/art
   parity.

## Next order

1. Complete Observer spatial fields, then free unit movement.
2. Finish remaining Observer/Arkfall/Chaos parity and progression.
3. Add sandbox/settings screens, then art and final UI polish.
