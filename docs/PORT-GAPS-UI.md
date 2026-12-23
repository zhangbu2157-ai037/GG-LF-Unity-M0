# PORT-GAPS-UI — GG-LF Web → Unity native IMGUI player-experience gap analysis

**Target reviewed:** `D:\GG-LF-Unity\GG-LF-Unity-M0` at `258b38c` (`ad8b2b6` + data port). The UI C# is the same as the earlier WIP snapshot `d2cdc56` except the `Awake` clear-camera fix in `Assets/Game/GameBootstrap.cs:49-63`; the reset **removed all art resources** that the WIP snapshot had. `docs/UI-REPLICA.md` still describes the WIP asset state and is stale on assets.
**Web reference:** `D:\GG-LF` (`index.html`, `styles.css`, `src/*`, `src/ui/*`, `src/render/*`, `docs/screenshot-*.png`, `README.md`).
**Method:** static code/doc/screenshot review only. Unity was **not** launched (per instruction), so items marked ⚠ are code-inference that must be confirmed on screen.
**Short notation:** `[U]` = Unity repo-relative files, `[W]` = Web repo-relative files; line numbers are from this snapshot. Priorities: **P0** = required to read as the same game, **P1** = high value, **P2** = polish.

---

## 0. Verdict

The Unity build is a **recognisable wireframe of the Web game, not a replica**. The palette tokens, many copied strings, the 8-section help text, four faction names and the pause/end shells are present, but the actual pixels are mostly Unity's **default IMGUI skin** (gray buttons, default font, no rounded/chamfered panels, no icons). Measured against the Web it lacks the entire right-rail A–D system, the isometric board, hover/card-detail flow, wave HUD, bench interaction, and every audio cue. The Title additionally contains four inert settings boxes and a non-clickable save chip, while the gameplay HUD advertises shortcuts that are not wired.

There are three distinct gap layers that must not be conflated:

1. **Presentation-only gaps** (IMGUI work: layout, styling, input, hover, animations).
2. **Simulation prerequisites** (no prep/early-start, no warehouse part inventory, no corpse/excise, no motes, no live board expansion, 16 vs 40 cards, 6/10 vs 10 waves). No amount of UI code can conjure these.
3. **Data prerequisites** — now largely solved: `Assets/Sim/GameData.cs` (258b38c) contains the full Web catalog (`CardDef`, `Category`, `ModDef`, `WaveDef`, 40 cards, 6 mods, 4 categories, 10 waves) but the UI does not read it yet and there is no `CardId` → Web id adapter.

Biggest single defects found by static review: **no art resources exist in the target at all** (`Assets/Resources` is gone, while `[U] ArtMap.cs` still points into it → every icon lookup returns null); **3D models are explicitly culled** (`cullingMask = 0`, `[U] GameBootstrap.cs:57-59`); **Board cells call default `GUI.Button`**; **pause/help overlays leave the controls underneath clickable**; **no keyboard/right-click/wheel handling exists even though the help footer prints them**; and the newly added `AudioListener` is referenced without `com.unity.modules.audio` in the manifest (verify compilation / add the module).

---

## 1. Current Unity presentation (what actually exists)

### 1.1 Shell, screens, state

- One scene, `Assets/Scenes/Main.unity`, containing only a `GameBootstrap` object. Everything is drawn from `OnGUI`. No Canvas, no EventSystem, no saved UI hierarchy.
- `Start()` reads one PlayerPref key and constructs a simulation; `NewGame(m)` creates a fresh `Simulation` (`GameBootstrap.cs:43-82`). `Awake` (49-63) creates a clear-only camera (`cullingMask = 0`, `depth = -100`) and adds an `AudioListener` if none.
- Screens are implicit booleans: `onTitle`, `showHelp`, `paused`, `sim.Phase` (`GameBootstrap.cs:17-22, 159-164, 244-276`).
  - **Title** — full hero + header + four faction tiles + note. (166-238)
  - **Battle** — topbar, board, right rail, bench/coach, optional inspector. (244-417)
  - **Pause overlay** — 380×260 card with 继续 / 返回主菜单 / 玩法. (418-430)
  - **Help overlay** — 8 short paraphrased sections + a hotkey footer. (446-475)
  - **End overlay** — ✓/✕, SECTOR SECURED/LOST, one-line review label (`Review.Generate`), 再守一次 / 更换起点. (431-445)
  - **Absent:** guardian archive / registration, resume prompt, corrupted-protocol modal, settings persistence, journal export, speed/sound selection persisted, any loading of a saved battle.
- State-flow defects: `NewGame` does not reset `inspected`, `feed` or `speed`; the title-start click sets `paused=false` but the end-screen “再守一次” path does not; a simulation exists while the title is shown; the camera/model sync runs while title; `unlockedWave` is written/read but never used by any UI; Mixed (“混沌协议”) is selectable from first launch.

### 1.2 Title screen (current)

- Copy and structure are loosely copied (`GameBootstrap.cs:166-238`): brand, "GUI 风格 / LAYOUT", rotation buttons, static "守备者档案 / SAVE · 未登记 · 03 号草坪", eyebrow/title (drawn as an 84 px, two-line label `草坪\n碎片` inside a 150 px box, TextAnchor fixed — likely clipped at 1080p ⚠), description, facts, CTA, 玩法简报, four faction cards in a 2×2 grid with name/tag/style/tagline/brief, note, footer.
- **GUI 风格 and display-rotation buttons are painted only** (`Seg` at 234-238 has no click handling). There is no portrait layout and no rotation anywhere (neither whole-app nor canvas). They are not persisted.
- **Save chip is decoration**; there is no click that opens anything. “守备者档案 / SAVE” is not a button.
- Faction cards show tag/style/tagline/brief instead of the Web's **best score + win count / chaos max wave + noun list**. There are no per-faction records. Chaos is always visible and playable. Selecting happens only on click; there is no hover-preview change of the quick-start CTA.
- The title black-fills the whole viewport (`GglfUi.Fill rgb #070A0B`) — none of the Web background layers (start grid, glow, scan line, floating shards) are present.
- Decorative glyphs such as `↻90°`, `↺90°`, `⌂`, `▶`, `✓`, `✕` are used in labels with the default dynamic font — glyph coverage unverified.

### 1.3 Battle screen (current)

Fixed pixel layout at 1920×1080 (all offsets are absolute or `Screen.width*constant`, so it breaks at other sizes):

| Part | Where | Actual |
|---|---|---|
| topbar | `0,0,W,62` | GG mark, LAWN FRAGMENTS, tag, three static resource boxes (能源 / 核心 / 灰腐), a one-line `零件 n  E e  备战席 n/5`, `交战 01 / 06`, pause, speed (`1×→2×→4×→8×`), `?`, `⌂` |
| board | `DrawBoard`, 284-341 | 5 rows × 7 cols. **Trapezoid perspective**, not isometric: top/bottom x edges interpolate 0.303→0.708 and 0.103→0.874, six non-linear row edges 0.320/0.385/0.455/0.535/0.635/0.825, cell boxes `W*0.085` × `H*0.085` scaled 0.55→1.0 with row |
| rail | `DrawRightRail`, 342-379 | fixed `252 px + 10 px` at right, y=72 → bottom. Card library is a single flat list of the mode's cards (44 px rows, 50 px pitch), cut off when `y > H-190`. Then "改造齿轮 · 零件 n" and four mod buttons, and a "回收重部署" button |
| bench/coach | 380-403 | bench at (14, H−118), 330×104, 5 slots; no HP, no mod icons, **slots have no click handler**; coach strip at bottom shows only the last feed string |
| inspector | 404-417 | 250×190 at (14,76); name, HP, shield, stability, ModG/ModM text, cell, "虚化中"; × button. No bars, no actions, no slot buttons, no tooltips |
| end / pause / help | 418-475 | as in §1.1 |

Board specifics (`DrawBoard`, 284-341):
- Each cell calls `GUI.Button(rect, label)` **with the default Unity skin** — no custom style. Gray rounded default buttons are therefore the actual board. Board cell labels are `灰腐`, short card name, HP, `+shield`, G/M markers, `·虚化`.
- If an icon exists it is drawn first inside the same rect and **then** the default button background covers/tints it (alpha is 0.8 for occupied cells, 0.22 for empty) — icons sit under their own button ⚠.
- Empty cells are drawn at 22 % alpha via `GUI.color`; enemies are separate 36 px icons with a 54×30 label box (`◉/眩` marks + HP). Enemy interpolation uses `e.X` between cell centres.
- There is **no** diamond top/bottom vertex, no cell merging for multi-cell footprints, no 45° neighbour highlights, no range preview, no hover highlight, no selected ring, no stability arc, no HP bars, no shield arcs, no status glyphs, no selection range, no motes, no corpses, no vines, no expand animation, no zoom/pan.
- The board/maths never reads `Simulation.EndlessMapSize` and the sim's `Cols/Rows` are `const 7 / 5` — the game is permanently 5×7.

Topbar content gaps: energy has no **rate** (`+x.x/s`), core has no max or track (always `/100`), grey rot has no cap (always "格"), no stage word 布防/入侵中, no wave title/progress; missing 静音 (sound) button; `?`/`⌂` use literal text. Web has energy rate, core `/220 + fill`, grey `/cap + fill`, wave chip with stage + `01 / 10`.

### 1.4 What the player can actually do

Works (mouse-left via `GUI.Button` only):
- pick a faction tile / start (`177-238` transitions), open/close help, pause/resume, speed cycle, return to title;
- select a card in the flat list (always all cards of the mode, no categories); click a board cell to deploy, and simultaneously set `inspected` if the cell is occupied (`291-310`);
- select one of four mods and click a cell to equip; toggle recall mode and click a cell; these ignore `Apply`'s false return, so there is **no feedback** for wrong targets, missing parts, cooldown or unique locks;
- close inspector via ×, show help from pause, restart/change start from the end overlay.

Not wired at all (static content only or advertised-but-missing):
- **Keyboard**: no `Input.*` or `Event.current` read anywhere in `Assets/Game`. Help footer (`GameBootstrap.cs:471-473`) advertises `右键 取消 · Space 暂停 · F 加速 · 滚轮 缩放 · 中键 拖动 · M 静音` — none exist. No `1–6`.
- **Right-click cancel, middle-drag, wheel zoom, touch/pinch**. No zoom/pan state at all.
- **Hover**: no card/gear/slot/cell hover state, no tooltips, no cursor change.
- **Card detail, gear detail, mod target banner, info-feed queue, coach priority hints, stage notice.**
- **Bench click / inspector actions** (“进入备战席”, “进入战场”) and G/M slot pickers.
- **Modal correctness**: `DrawGame` runs first every `OnGUI`; `DrawPause`/`DrawHelp` only paint over it. IMGUI controls underneath remain clickable (the pause panel covers only the centre, the help box only 84 %×86 % — the topbar row is exposed). Paused blocks `Update` simulation only. ⚠ Confirm by click-test; needs a hard modal blocker.
- In `DrawBoard`, empty terrain clicks while recall/equip mode do nothing (no cancel, no message); selecting a card doesn't clear the inspector; speed persists across games; bench is not cleared/validated: `Simulation.Recall` adds without a cap, UI only draws first 5 while HUD prints `count / 5`.

### 1.5 Art, font, audio, animation (target 258b38c)

- **Images: none.** No `Assets/Resources`, `Assets/Art`; `Assets/Game/ArtMap.cs` still maps 14 cards + 3 enemies to `Art/Placeholder/...` resource paths → `Icon()` returns null for everything. (`Icon()` 134-~145; fallback branch loads Sprite.) The canyon photo background is gone; game falls back to flat `#070A0B`. The WIP snapshot's 17 placeholder 128×128 PNGs and `canyon_wetland.jpg` do not exist any more.
- **Sigils:** `GglfUi.Sigil` (62-76) draws faction marks from 28/24 filled 2.5 px dots — jagged approximations of the Web 48-grid SVGs.
- **3D models:** `UnitModelFactory` still builds primitive capsules/spheres/cylinders for every unit/enemy; but the new camera has `cullingMask = 0`, so they are **never rendered**. `SyncModels` still runs every 0.4 s and destroys/recreates every model, allocating a new `Material` per part (`UnitModelFactory.cs:58-69`) with no material cleanup — pure churn.
- **Fonts:** no `.ttf/.otf` in the repo; everything uses Unity's default dynamic IMGUI font. Defaults in Unity 2022.3 are not a chosen CJK face; coverage of Chinese and of symbols (`↻ ↺ ⌂ ✓ ✕ ▶ ⊘ ◎ Ⅱ → 「」 –`) is not guaranteed. No letter-spacing / line-height control exists in `GUIStyle`.
- **Audio:** no `Audio.*` / `AudioSource` / clip / mixer besides the new `AudioListener` in `Awake`. `Packages/manifest.json` lists only `com.unity.ugui`, `com.unity.test-framework`, `com.unity.modules.imgui`, `com.unity.modules.physics2d` — **no `com.unity.modules.audio`**. Verify that `AudioListener` compiles; add the module. No mute state, no SFX, no ambience, no saved mute.
- **Animation:** none. No fades, slides, pops, screen shake, pulse, hover lift, scanline, chaos card slide/fade, crack-in, 800 ms end delay. The only motion is sim-driven position and the 0.4 s pose swap (invisible now).
- **Project:** `ProjectVersion.txt` is **2022.3.40f1** (the earlier WIP snapshot / `docs/UI-REPLICA.md` assumed a newer project). `com.unity.modules.accessibility` is not present.

### 1.6 Defect/approximation list (ranked, static-review)

| # | Defect | Evidence | Impact |
|---|---|---|---|
| 1 | No art resources; every `Icon()` null | `ArtMap.cs` vs missing `Assets/Resources`; `Icon()` 134+ | No card/enemy icon, no backdrop → text-only UI |
| 2 | Board cells are default `GUI.Button` skin; icons drawn under button | `GameBootstrap.cs:284-341` | Entire board looks like stock Unity, not the Web |
| 3 | Pause/help are non-modal; underlying controls live | DrawGame always called; overlays 418-475 | Can deploy while paused/help is open; accidental clicks |
| 4 | Keyboard/right-click/wheel advertised, not implemented | no `Input`/`Event.current` in `Assets/Game`; help footer 471-473 | Core industry-standard controls dead |
| 5 | 3D models culled; SyncModels still allocates materials | `GameBootstrap.cs:49-63, 83-118`; `UnitModelFactory.cs:58-69` | Wasted CPU/memory; no unit art |
| 6 | Title settings inert; save chip inert; chaos ungated; facts "10 波" vs 6-wave sims | 166-238; sim `TotalWaves` | Title is a mock-up |
| 7 | Rail 252 px ≠ W/9 (213 px @1920); flat card list, no categories/pager/minimap | 342-379 | Layout and information architecture wrong |
| 8 | `NewGame`/restart stale state (`inspected`, `feed`, `speed`); `acc` not reset before 258b38c fix (partially fixed) | 66-82 | Stale UI after “再守一次” |
| 9 | New `GUIStyle` allocated on every helper call, per OnGUI pass | 239-242 (`Center/Bold/Sized/Colored`) | GC churn, 2+ passes per frame |
| 10 | Bench overflow: sim has no cap; UI only draws first 5, prints `n/5` | `Simulation.Recall`; 380-403 | Hidden/incorrect bench state |
| 11 | Unbounded catch-up loop (`while(acc >= Dt) Step`) | 119-133 | Long frame spike queues many ticks |
| 12 | `GUI.Button` label clipping/word-wrap defaults; title hero 84 px in 150 px box | 166-238 | ⚠ Clipped text at 1080p |
| 13 | `GglfUi.Btn` sets white backgrounds for normal/hover/active and never sets `GUI.backgroundColor` | `GglfUi.cs:36-41` | ⚠ Primary/ghost buttons likely render white, covering the fill drawn before them |
| 14 | No scaling rules: hard-coded px; 4K tiny, small windows overlap | whole file | No 1440×900 / 4K parity |

`docs/UI-REPLICA.md:13-21` already admits some gaps (isometric, categories/paging/minimap, saves/corruption, portrait/rotation, card detail/feed/wave HUD, 40 cards, fonts, sound). It **omits** defects 1–5, 7–9 and the fact that the “已复刻” title controls are inert. Treat it as a WIP claim list, not as verified parity.

---

## 2. What the Web original contains (the parity target)

### 2.1 Title — guardian archives, corruption, settings

- **Layout/content** `[W] index.html:15-118`, `styles.css:312-785`: two-column start content; brand/header with live dot and `PROTOTYPE 0.1 / 10 WAVES / COMPACT CUT`; eyebrow with lawn code; hero title `基因齿轮` (small) + `草坪 / 碎片` in two rows of two huge glyphs (`font-size: clamp(75.6px, 8.28vw, 127.8px)`); English, 3-line description, facts `10 波次 / 49→121 / 10–16 分钟`, primary CTA with dynamic text `以X协议开始 →`, hidden resume button, 玩法简报, footnote; faction grid with **best score and win count (or chaos max wave)** per card, large symbol, name, 3 nouns; note text; footer.
- **Faction cards** `[W] main.js:901-954`: 3 cards normally → 4 with chaos unlocked (animated `is-unlocking`, 850 ms); click starts (or opens resume prompt if a run exists); hover/focus changes the quick-start faction (and hence CTA colour/text); cards are disabled/gated by chaos unlock; shared `--accent`.
- **Settings** `[W] main.js:958-1050`, `src/orientation.js`, `styles.css:3129-3312`: GUI style `横屏 / 竖屏` and display rotation `0° / ↻90° / 180° / ↺90°`, functional, persisted at `gglf.view.v1`; whole app (title, battle, modals) rotates, pointer coords converted; portrait swaps the battle layout into A/B/C/D (see §2.2). Title's own layout does not get a separate portrait variant (only battle).
- **Guardian archive** `[W] main.js:492-679`, `src/saves.js`, `index.html:372-405`: first visit forces **registration** (boot `main.js:3354-3365`): unique name 1–12 chars (trim + collapse whitespace + case-insensitive), lawn numbers start at 03 and increment; multiple saves each with best/wins/waves/fails per faction and per-faction in-progress runs; switching saves, continue/load, current marker, create-new form with inline error; all localStorage. **Battle autosave** every 12 s and on pause/return/hide/end; title shows a “继续 X 第 N 波” button; starting a faction with an existing run opens a resume prompt (continue / new / cancel) `[W] main.js:792-856`.
- **Corruption** `[W] src/corruption.js:13-225`, `main.js:433-490, 864-876`, `index.html:320-337`: four glyph seats (草/坪/碎/片), five failure stages each; deterministic cracks/stains/blotches grow from that corner **clipped to the glyph strokes** (`background-clip:text`), new stage plays a crack-in flash; fully corrupted title becomes a clickable portal; modal shows four `0–5` bars and `PROTOCOL 04 / CORRUPTED ACCORD` copy. Chaos unlocks after one win in each of the three factions; all four fully corrupt → corrupted protocol entry only.
- **Title motion** `[W] styles.css:300-310, 332-338, 531-560, 434-438`: 9 s scan line, pulsing live dot, 850 ms fourth-card grid expand, hover lift/glow, animated underline, focus-visible ring.

### 2.2 Battle layout — 8:1 and portrait

- **Landscape shell** `[W] README.md:294-322`, `styles.css:791-800, 2171-2192`, `index.html:120-317`:
  - 58 px topbar: brand, three resources with accent bar and micro readouts (`能量变化 +x.x/s`, `核心 n/220` with fill, `灰腐 n/cap` with fill), wave chip (布防 / 入侵中 + `01 / 10`), pause, speed (1×/2×/4×/8×), sound, help.
  - 2-row grid: 58 px topbar then `grid-template-columns: 8fr 1fr` → **left 8 : right 1**. The rail is a flex column of four boxes, gap 8, padding 8, 1 px border.
  - **A** minimap (aspect 1:1, no padding; minimap.redraw every 0.1 s; green/blue friendly dots, red enemies, core marker, grey rot) `[W] src/render/minimap.js`.
  - **B** categories: 4 logo buttons (建筑 #f5a65b / 战术 #8fe3f0 / 常规 #5fd07a / 精英 #f5c542), aspect 1:0.25, one row, active bottom inset + glow, `aria-pressed`.
  - **C** card library: 2 columns × n rows, card aspect **10:9**; page size computed from actual panel height, 2–12; current category only; "战术" also includes warehouse gear grouped by `modId` with `×N`; empty message; cooldown text, cost, selected, cooling saturate, unaffordable/unique-locked dim + reason, pending.
  - **D** pager: `‹ 1 / n ›`, aspect 1:0.15, disabled ends.
  - Stage: `<canvas>` fills the remaining 9/10 × (H−58). Overlaid: wave HUD (top centre, 14 px, 600 px max), stage notice (portrait), bench bottom-left, action panel bottom-right, float layer (card detail, inspector, mod banner, coach, info queue), pause overlay. Stage bottom has vignette + grain.
- **Portrait GUI** `[W] README.md:345-381`, `styles.css:3129-3312`, `main.js:1051-1091`: hidden `GUI 风格=竖屏` on the title; then grid rows **10% / minmax(50%,1fr) / 12% / 12%** and columns `mini | cats | 56px`; A enlarged topbar (two rows, brand hidden); B the stage; C = E 1:1 minimap + F four category logos + G `…` button (opens the inspector bottom sheet only when a unit/bench/corpse is selected, disabled otherwise); D = one horizontal row of 1:0.9 cards, all of the category, drag/wheel/touch scroll, pager hidden. Wave HUD shrinks, bench and action panel shrink, coach/info queue hidden, `#stageNotice` compact bar shows latest notice. ≤720 px: early-start/action timer fold into wave HUD; ≤640 px: inspector scrolls.
- **Rotation**: functional 0/90/180/270 for the entire app; pointer coordinates mapped back; canvas rotation handled; view persists.

### 2.3 Right rail & card library (behaviour)

- `libraryItems()` filters by `category === activeCategory`, hides cards whose availability fails (e.g. prerequisite building missing), and appends grouped warehouse parts only in `tactic` `[W] main.js:1347-1372`.
- Page size: `cardWidth=(gridW−6)/2`, `cardHeight=cardWidth*0.9`, `rows=floor((panelH−12+6)/(cardHeight+6))`, `pageSize=clamp(rows*2,2,12)`; clamps page; text `page / pages`; prev/next `[W] main.js:1559-1566, 1790-1798`.
- Per-frame states via classes: `is-cooling` (+ `x.xs` label), `is-selected`, `is-unaffordable`, `is-unique-locked`, `is-pending`; `aria-disabled`, `aria-pressed`, purpose-built `aria-label` with reason; reason also in `title` `[W] main.js:1672-1719`.
- Click: `handleCardClick` — same card again toggles detail reveal, otherwise `selectCard`; a failed select (cooldown etc.) is reported and **does not clear the selection**; right-click only cancels; fresh selection starts with detail collapsed `[W] main.js:1800-1830, 2788-2810`. Gear cards share the same contract.
- Category switch resets page to 1 and cancels armed selection/targeting `[W] main.js:1777-1788`.
- Hotkeys 1–6 map to the **visible** (category/page) card tiles, not deck indexes `[W] main.js:3181-3193`, `src/view.js:88-94`.
- In portrait the same list is a single horizontal scroller with its own drag-suppression and vertical-wheel→horizontal mapping `[W] main.js:1450-1541`.

### 2.4 Inspector, tooltips, bench, mod banner, feed, coach

- **Inspector** (unit/bench/corpse, `[W] src/ui/inspector.js:435-753`): header symbol + name + `faction · role · DEPLOYED/SUPPORT` + ×; top action (`进入备战席` or `进入战场` or `切除残骸 · -18 能量`); three bars HP/SHIELD/STABILITY with live percentages; SPRING bar for weaver; observer action clock; G/M gear sockets (hover/focus popup with real effects & resulting stats, click empty slot to open the same-slot warehouse picker); overload/shield/level/EMP/moving/synergy etc. notes; card detail text; close clears selection. Numbers update in place; structural DOM is not rebuilt while HP ticks.
- **Gear info popup** `[W] inspector.js:124-164`: hover a G/M socket shows slot mod effect, drawback, and **resulting actual stats** from the selected unit; and tooltip next to the unit's drawn socket (below).
- **Card/gear detail float** `[W] main.js:1949-2037`: one shared float used for cards and gears; hover opens; clicking selected card toggles; pinned; auto-avoids the pointer (hops sides, `is-left`), close button; state text (`就绪 / 冷却 x.xs / 能量不足 / 需前置 / 已选 / 预览`), role, desc, tags (`消耗固定`, `冷却固定`), stat cells (cost, cooldown, root radius/range, mode), detail text; gear version lists buff values green, cost values amber, slot, stability −35, side effects/inheritance; if an inspector is showing it takes priority.
- **Bench** `[W] main.js:2044-2092`, `README:214-219`: 5 slots bottom-left over the stage, each shows seat number (empty), name, ceil(HP)/max, HP bar, mod icons, title/aria; click selects bench unit → inspector shows `进入战场`; deploy from bench preserves HP/mods; queue newest-left, full bench evicts the oldest; redeployable units can be ordered to move on the board. (Sim has these behaviours; the Unity sim implements recall/bench pull but UI only displays icons/names.)
- **Mod install flow** `[W] main.js:2264-2291`, `index.html:243-250`: arming a gear shows a top-of-map banner with gear name, target count or "没有可安装的单位。右键取消安装。", drawback and 取消; valid units are highlighted; clicking invalid cell reports and keeps the gear armed; right-click cancels.
- **Info feed** `[W] src/ui/info-feed.js`: newest-first queue, up to 30, auto-fade at 9 s (600 ms fade), duplicate text refreshes/moves entry, tone classes (danger/prion/good/warn/gene/info), `aria-live=polite`; all notices (unit loss, inherited, parts gained, wave cleared, operation failures, save failures) feed here — no toast covers the board. `complain()` plays 'deny'. In portrait, the newest entry is mirrored into the compact `stageNotice` bar.
- **Coach** `[W] src/ui/coach.js`: priority-ordered one-time hints (first inherit 100, eat 90, prion >0 80, warehouse 75, expansion 85, mote 60, first unit 55, first card 50, lane 30) with 7 s duration, hot/prion tones; after expiry falls back to the selected card/cooldown/unit/corpse contextual tip or the faction tip; reset per battle; hidden in portrait (replaced by stage notice).
- **Wave HUD + action panel** `[W] main.js:2151-2223`: top-centre kicker (`DEPLOYMENT PHASE / HOSTILE CONTACT`, `THREAT 01`), title (布防窗口 / wave name), progress bar, sub copy including enemy count + grid size; topbar stage text. Action panel bottom-right: 布防倒计时 / 下一波倒计时, `FIRST CONTACT / REGROUP`, big timer, 提前开战 `+bonus` (bonus = clamp(floor(rem×1.7),0,36)) or `GO`, note; during a wave it becomes `入侵中 / HOSTILE SIGNALS` + remaining count. Hidden in won/lost. — **Unity sim has no prep phase or early start; this needs Sim work.**
- **Wave state complete vocabulary** also includes: prep countdown, expansion (7→9→11), enemy pulses, elite waves, current grid `GRID 7×7`, wave clear strings, etc. `[W] data.js:1723+`, `README:179-249`.

### 2.5 Overlays, end/review

- Pause modal (`[W] index.html:210-223`): kicker 时间冻结, save line (`存档 名 · 05 号草坪 · 战斗中每 12 秒自动保存` or 尚未登记), buttons 继续 / 返回主菜单 / 玩法 / 导出玩家数据; `aria-modal`, focus trapped, background inert, focus restored; help pauses a running battle and reopens the pause modal if it was paused before.
- Help (`index.html:407-464`): full Web copy 01–08 (long, with bold emphasis), footer of 8 hotkeys. (Unity help: 8 short sections with different text.)
- **End** (`main.js:2303-2357`, `index.html:339-354`): fires **800 ms after** won/lost (board stays visible behind); seal ✓/×; kicker (`SECTOR SECURED / 10 WAVES`, `CORE BREACHED / SIGNAL LOST`, or endless variants); title 草坪守住了/核心被啃穿/无尽回响终止; description incl. leaks; **4 stats** (CORE SURVIVED, HOSTILES DOWN + elites, PARTS INSTALLED + parts collected, SCORE / BEST) in a grid; memory lines (inherited count, excised, prions cleared, best/wins/energy); records written (best/wins/waves/fails); active run cleared; focus on 再守一次; Esc does **not** dismiss; audio ambience off. `再守一次` restarts the same faction, `更换起点` returns to title.
- Other modals: first-run registration/save archive, resume prompt, corrupted protocol; all use the shared focus manager `[W] src/ui/modal-focus.js` (Tab trap, inert siblings, restore opener, Esc rules; end is non-dismissible).
- **Journal export** via pause (`导出玩家数据`) `[W] main.js:2950-2957`; not relevant to core visuals but part of the screen.

### 2.6 Audio

`[W] src/audio.js` — **all synthesized** (WebAudio, no asset files):
- Master gain 0.17 → DynamicsCompressor → destination; noise buffer 0.9 s; init on first pointer/key (`main.js:3225, 2917+`).
- Ambient drone: 3 oscillators 55 Hz sine / 82.41 triangle / 110 sine through 220 Hz lowpass, per-osc LFO (~0.05–0.13 Hz), bus gain 0.018, 4 s fade-in; fades out on pause and end; tab-hidden suspends; returns on show. Muted persisted `gg_lawn_muted`; M key; topbar icon ◉/⊘.
- 26 named SFX cases (`audio.js:192-300`): select, place, deny, collect, shot, beam, spore, bite, kill, unitDown, leak, wave, clear, eat, eatDone, inherit, purge, emp, strike, overclock, mod, shield, chrono, excise, win, lose — mixed multiple tones/noise, attack/decay envelopes, delays. Throttles: shot 34, beam/spore 40, bite 60, prion 120, spark 80 ms.
- `[U]` has none of the above; no `com.unity.modules.audio` in `Packages/manifest.json`.

### 2.7 Input, keyboard, speed, accessibility

- Pointer: left = select/deploy/inspect; **right-click anywhere on the game screen** cancels arming (except while a modal is open); invalid left-click retains the selection and reports; wheel zooms at the pointer (0.4×–4×, absolute cell-scale ceiling 5.4) `[W] src/view.js:134-141`; middle drag pans (clamped, pointer capture); cursor crosshair/pointer/grabbing/not-allowed help; hover sets hoverCell/hoverMote/hoverCorpse/hoverSocket; hover over a mote auto-collects it; touch single tap (on pointerup), two-finger pinch zoom + pan `[W] main.js:2425-2637, 3010-3142`.
- Keyboard (`[W] main.js:3144-3223`): 1–6 visible cards; Space pause; Enter early-start (only prep, not paused); F next speed; M mute; Q quality (only `?perf`); Esc closes top modal (not end), otherwise cancels and explicitly does not clear a preselected card; shortcuts suppressed in typing fields/buttons/ctrl/meta/alt/repeat; modal owns keyboard; Tab is trapped in modals.
- Speed is 1→2→4→8→1 via `nextSpeed`, reset to 1 on new game; sim substep cap and frame budget (`src/view.js:28-81`) keep 8× correct and avoid catch-up spirals.
- Accessibility: `aria-label` / `aria-pressed` / `aria-disabled` with reasons; `aria-live` for feed/notices; dialog roles, `aria-modal`, focus trap/inert/restore; `:focus-visible` rings; 4.5:1+ secondary text (`--mute` adjusted); **`prefers-reduced-motion`** disables canvas shake and spore drift; portrait `…` button exposes the detail panel on small screens instead of a permanent overlay; hotkeys reachable without a pointer; autosave failures are reported through the live feed.

---

## 3. Gap matrix (short)

| Area | Web | Unity @258b38c | Priority |
|---|---|---|---|
| Visual system / fonts | 90 KB CSS design system, Segoe/YaHei/Bahnschrift/Cascadia, gradients, clip-path, transitions | hard-coded rects; default IMGUI font and buttons | **P0** |
| Title layout | 2-column hero (128 px 2×2 glyph), 3/4 stat-first faction cards, hover CTA | approximate text, 2×2 descriptive cards, stat cards missing | **P0** |
| Title settings / saves / corruption | functional + persisted + 3 modals + crack art | static boxes / static chip / absent | **P0** (controls) then P1 (modals/art) |
| Battle frame | 58 topbar, 8fr/1fr, rail A–D | 62 topbar, 252 px list, no A/B/D | **P0** |
| Board | 45° iso, procedural cells, zoom/pan, dynamic size | trapezoid 5×7, stock buttons, static | **P0** |
| Units/enemies/FX | full token/sprite art, HP/shield/stability/status/range, 40 FX kinds, motes/corpses | none visible (icons missing, 3D culled); text labels | **P0** |
| Library | categories, paging, 1:0.9 tiles, 6 states, hover/click rules, 1–6 | flat list; no page/category detail; hotkeys missing | **P0** |
| Card/gear detail | hover float, click-to-reveal, auto-flip, numeric stat cells, gear picker | none | **P0** |
| Inspector | full unit/bench/corpse with bars, actions, slots, clocks | read-only 7-line text panel | **P0** basic, P1 full |
| Bench / mod banner / feed / coach | interactive, queued, priority hints | display-only bench; single feed line | P1 (bench/coach), P0 (feed/errors) |
| Wave HUD + prep + early start | full | absent; sim has no prep phase | P1 + **Sim** |
| Pause/help/end/resume/save/corrupted | six accessible modals | 3 overlays, non-modal, paraphrased help, plain review | P0 modal block, P1 rest |
| End/review | stats grid, memory, records, 800 ms delay | one review label | P1 |
| Audio | 26 synthesized SFX + ambience + mute | none; audio module missing | P1 (module + basic cues earlier) |
| Input | mouse+whell+middle, touch, full keyboard | left-click only | **P0** keyboard/cancel, P1 zoom/touch |
| Portrait/rotation | fully functional | none | P1 |
| Accessibility | ARIA, focus, reduced motion, contrast | none | P2 (semantic layer may need non-IMGUI) |
| Content parity | 40 cards, 6 mods, 10 waves, endless, 3+ enemy sets | 16 cards, 4 mods, 6/10 waves, 3 enemies | P1 (data now exists, Sim not) |
| Persistence | guardian saves, per-faction runs, resume | none; `gg_m0_unlocked` only | P1 |

---

## 4. Prioritised change list

### P0 — must-have before this can be called the same game

1. **Build a real IMGUI design layer.** A cached theme+layout module: reference-vs-current scale, all Web palette tokens (including gene/gear/prion/warn/core/mute which `GglfUi` lacks), text styles (sans/display/mono + CJK), 9-slice panel/button/tile textures, generated gradients/shadows, **no default `GUI.skin.button` anywhere**, no per-call `GUIStyle` allocation. Remove/replace `GglfUi.Btn` white backgrounds and the board's default `GUI.Button`.
2. **Battle frame at 1920×1080:** 58 px topbar (energy rate, core max + bar, grey cap + bar, stage/wave chip, pause/speed/sound/help), left:right **8:1**; right rail **A** minimap 1:1, **B** four coloured category tabs, **C** 2-column × n-row paged library (page size from height, 2–12), **D** pager; default category `建筑` (5 cards for current 16-card deck). This single change fixes the biggest structural gap.
3. **Real board presentation:** replace trapezoid + default buttons with the Web isomorphic projection (`x=(col−row)W/2, y=(row+col)H/2`, y-stretch 1.22, fit math from `src/renderer.js:462-510`) and procedural cell/terrain styling; hover highlight; proper diamond hit-testing; selected unit ring, HP/shield bars, icon glyphs; no photoreal backdrop. Restore icons/card glyphs (art currently missing) from a single generated atlas; if the 3D models are kept, add a light, re-enable a camera culling mask and stop per-0.4 s rebuild/material allocation — but the Web's look is 2D, so prefer 2D tokens.
4. **Core interaction semantics:** selection stays on invalid click and reports the reason; right-click cancels; same-card second click toggles card detail; hover detail; Esc/Space/Enter/F/M/1–6; inspector selection with basic bars and G/M sockets; error/info feed (newest-first, tone, time-out). Replace the single `feed` string.
5. **Modal correctness:** blocking pause/help (and every future dialog) so gameplay controls cannot be clicked behind; freeze `Update` accumulation; closing behaviour matches the Web (help restores pause state); end is not Esc-dismissable. Do this with an explicit UI state/modal stack.
6. **State hygiene:** explicit screen state; reset `inspected/feed/speed/acc` on new game; build sim only on start; start speed at 1; stop invisible model work; remove the unbounded tick catch-up.
7. **Fill the visible control shells now:** grid/rotation buttons must either work (persist, rotate/layout) or be removed; the save chip must open a dialog or be labelled as placeholder; chaos must not be startable before the three wins (or gate it honestly).
8. **Input/initial focus & ownership:** state commands issued from `OnGUI` go through a queue consumed in `Update`; layout passes never mutate sim.

### P1 — high (the full original experience)

- **Title parity:** hero 2×2 glyph scale & layout, start background grid/glow/scanline/shards, faction cards best/wins|max-wave + noun list, hover→CTA switch, 3/4-column chaos slide-in, resume CTA button.
- **Guardian archive + resume flow + autosave** (requires simulation snapshot serialisation; web schema in `src/saves.js`; autosave cadence & failure feedback), per-faction records → unlock chaos; failure counters → corruption.
- **Corruption system:** 4 seats × 5 stages, per-stage art, crack-in animation, clickable title at 4/5, corrupted modal with bars/copy.
- **Portrait GUI + rotation + persisted view settings**, touch pinch/pan, portrait deck drag; responsive breakpoints of the Web (1600/1350/1120/900/720; height 760/640).
- **Inspector full** (actions 进入备战席/进入战场, G/M pickers dragged from warehouse, observer clock, all notes), **bench interaction**, **mod banner**, **coach priorities**, **stage notice**.
- **Wave HUD/action panel/prep/early start** (Sim: prep phase, timer, early-start bonus), wave names/sub copy from `GameData.Waves`, animated progress, correct 10 waves; expansion animation (Sim: live Rows/Cols).
- **End/review parity:** 800 ms delay, 4 stat cells, memory text, records, sounds; help text restored verbatim (8 sections with emphasis) and its hotkey footer becomes true.
- **Audio:** enable module, 26 synthesized SFX + ambient drone + master/mute + throttles + ambient pause/end rules; wire from explicit sim/UI events; `M` and topbar button.
- **Full 40-card/6-mod catalog in UI** using `GameData` (adapter `CardId ↔ web id`; category, role, glyph, desc/detail, tag rules, unique/ prerequisites); 4-cost/cooldown states; "tactic = gears" grouping from warehouse.
- **Art:** source the 40 glyphs/6 gears/40 card glyphs as data-driven glyph textures (Web `src/icons.js` is the source of truth); zoom/pan; minimap details; enemy badges/status; unit/enemy animation (pulse, hover, projectiles, FX).
- **Save/journal export, performance overlay/quality toggle** if time permits.

### P2 — polish

- Hover lift/clip-path chamfers, title scanline/glow, transitions, 800 ms reveal, screen shake, prion flash, chaos slide & crack-in.
- Typographic tracking/kerning (letter-spacing emulation), menu focus-visible rings, reduced-motion and quality settings, cursor sprites.
- 4K / 1440×900 / ultrawide scaling audit, safe-area scaling, DPI text sharpness.
- Screen-reader parity (likely needs UGUI/UI Toolkit layer, not IMGUI), Tab order & focus traps for every modal, save journal export/perf overlay.

### First slice (one iteration, achievable now)

**Theme + readable battle shell, bound to the current 16-card sim; title is left as-is except fonts/buttons.**

1. Add a `UiTheme`/`UiMetrics` foundation: 1080p reference → scale factor from `Screen.height/1080` and fluid widths for rail; cached `GUIStyle`s; load a CJK-capable + display + mono font with OS fallback (or bundled OFL fonts); build cached 9-slice panel/tab/tile/button textures; remove default-button usage and the per-call style allocations; fix button background bug.
2. Rebuild `DrawGame` shell: 58 px topbar (energy value + computed rate, core value + track, grey count + cap, wave chip `交战 N / Total`, pause/speed/help; sound button may stay a disabled placeholder until audio lands); 8:1 split; rail: minimap (grey/units/enemies rectangles), four category tabs, paged 2-col card library (default 建筑), pager.
3. Add a temporary `CardId → GameData` adapter (category/role/desc/glyph) for the 16 current cards; card tile = icon/name/cost/cooldown + selected/cooling/unaffordable states; click semantics & hotkeys 1–6; page keyboard respects visible order; category switch cancels armed state.
4. Replace the trapezoid board with the Web iso projection for 5×7: terrain tint (plain/root-ish vs grey), hover cell, unit icon + name + HP bar + shield/mod markers, selected ring; no 3D models (`SyncModels` disabled) and no canyon background. Click hit-test must be diamond-accurate; inspect full selected unit via basic panel after this slice.
5. Add a minimal card-detail float on hover (name/role/cost/cooldown/desc) and an info-feed queue for failed commands (place → deploy result/reason; equip/recall failures) with tone and auto-expiry. This replaces the one-line coach.
6. Add the modal blocker + state reset fixes; silence the model churn; reset speed on new game.
7. Acceptance: 1920×1080 starts from Title → 以共生协议开始 → 建筑 tab shows 5 cards (共生 5 = 3 rows) in a 2-col grid with cyan-bordered selected card; switch 常规 shows 2 (of 7 available) etc.; 1–6 selects visible card; failed deploy shows a yellow warning in the feed and the card stays selected; right-click cancels; a unit click shows the basic panel. 1440×900 still usable (scaled). No stock-button skin visible. No per-frame `new GUIStyle`; no 3D GameObjects; no exceptions. Note: the 16-card exact category split for the first slice is 建筑 5 (SymAmp, OilWell, ElecAmp, SpaceAcc, ObsNode) / 战术 1 (PurgeSpore; gear tiles later) / 常规 7 (Sprout, WoodWall, Infantry, Sniper, Marker, Frequency, PhaseAnchor) / 精英 3 (VineWeaver, ShieldTroop, SpaceObserver).

Explicitly **out of this slice**: title archive/resume/corruption, rotation/portrait, prep/early-start, 6-mod warehouse, corpse/excise, motes, expansion, end-screen stats, full audio, full 40-card deployment, screen-reader work. Do not spend the first iteration on the title corruption art or 3D models before the battle shell exists.

---

## 5. Native Unity IMGUI feasibility notes (1920×1080, Unity 2022.3)

### 5.1 Layout & scaling

- Web reference numbers at 1920×1080: topbar **58** (fixed px, `styles.css:791-800`), rail = **W/9 = 213.3**, rail padding 8 + 1 px border; minimap ≈195×195; category strip ≈195×49; pager ≈29 high; 2-column library with 6 px gap → cards ≈88 px wide, 79 px high (10:9); page size = clamp(rows×2, 2, 12) ≈ **12**. Wave HUD is 600 px wide at top 14. Title hero main font max **127.8 px**, etc. These are the pixels to reproduce, not the arbitrary current Unity numbers.
- Do **not** assume one linear scale: CSS uses fixed px for bars/rail/topbar and `clamp(min, vw, max)` for type. Port a `UiMetrics` computed per OnGUI from `Screen.width/height` with `VirtualScale = min(W/1920, H/1080)` or, for exact 16:9 parity, `k = H/1080` plus `rail = W/9`; reimplement the Web clamps (`Mathf.Clamp(min, vw*W, max)`) and its breakpoints (1600/1350/1120/900/720 width, 760/640 height). At 1920×1080 the reference is exact.
- Scaling options: (a) multiply every rect/font size by `k` — best text sharpness and simple hit tests; (b) `GUI.matrix` scale — hits are transformed automatically but dynamic-font atlases get resampled/blurry and OnGUI/Δmouse coordinates need care. Prefer (a). `GUIUtility.pixelsPerPoint`/`Screen.dpi` matter for Windows display scaling/4K; design at 1× and regenerate font sizes at the chosen size.
- The current code has no scaling at all (px constants + Screen.W ratios) — 4K is microscopic, small windows overlap.

### 5.2 Font and Chinese coverage — the top readability risk

- No font files exist; the IMGUI default font in 2022.3 is a legacy dynamic font. CJK and symbol coverage cannot be assumed, and the UI uses a lot of symbol glyphs. This affects every screen today.
- Recommended stack: bundle an OFL CJK sans (Noto Sans SC / Source Han Sans SC — subset to the ~1–2k glyphs used), a condensed display face (Bahnschrift exists on Windows 10+ but is **not redistributable**; use `Font.CreateDynamicFontFromOSFont` on Windows or embed an OFL condensed face), and a mono face (Cascadia Mono/Consolas; embed an OFL alternative). Load them as dynamic `Font` assets or create once and assign to every `GUIStyle.font`. Be explicit about fallback lists; test every UI string for missing glyphs (editor test iterating all strings via `Font.HasCharacter`/`GetCharacterInfo`), especially `↻ ↺ ⌂ ✓ ✕ ▶ ⊘ ◎ Ⅱ → 「」 – ·` and fullwidth punctuation.
- `GUIStyle` has no letter-spacing or line-height. Use `fontSize`, `richText` for inline colours, explicit newlines/separate labels for the Web's tight hero lines; emulate tracking by inserting thin spaces or per-char placement only for the few display labels. Cache styles.
- Dynamic font rasterization gets slow for many sizes — keep a small size set (the Web uses ~8–13 px body and a few display sizes). At 1920 no scaling factor is needed, so use the Web sizes directly.

### 5.3 Rounded boxes, shadows, gradients, animations

- IMGUI can draw flat 1 px boxes (as `GglfUi` does). Rounded corners/clip-path chamfers require **9-slice textures**: generate RGBA `Texture2D`s once (white rounded rect + 1–2 px border; cut-corner button; card tile) and set `GUIStyle.border = new RectOffset(...)` / draw via `GUI.DrawTexture`. Cache by colour/size; never allocate per frame.
- Gradients: small vertical/horizontal gradient textures (1×N/N×1) tinted via `GUI.color`; radial glow and soft shadows are alpha textures; `color-mix`, `backdrop-filter`, CSS blur cannot be done directly — use translucent scrims/darker overlays, or pre-blur a capture for the pause backdrop only if truly needed.
- Animations: keep a start timestamp + easing; drive `GUI.color`, rect offsets, sizes each Repaint (e.g. 0.12–0.24 s ease like the Web). Text clip-path (`background-clip:text` cracks) is the one thing not directly portable: bake the per-seat/per-stage crack overlays from the Web SVG generator (`src/corruption.js`) into textures clipped to the glyph outline and draw above the glyph. Chaos-card slide/`grid-template-columns` morph is easiest as manual width interpolation.
- Cursor: IMGUI does not change the pointer shape; `Cursor.SetCursor` with tiny generated textures or skip it. Hover affordances should be visible highlights regardless.
- The whole Web layout is CSS grid/flex with aspect-ratio: compute all Rects manually in a layout function; this is straightforward but needs the formulas in §5.1.

### 5.4 Asset import and art pipeline

- Target has **zero** art assets. `ArtMap` paths (`Art/Placeholder/...`) are WIP-snapshot leftovers; either restore generated placeholder PNGs under `Assets/Resources` or replace the map. For consistency with “replicate the original visual style” (ART-BIBLE.md:1) the target look is the Web's **procedural / geometric 2D** art, not low-poly 3D or the photoreal canyon photo (that photo was already withdrawn in the art bible line 1; WIP only).
- Best route for exactness: reuse the Web render code as the definition. (a) **Bake** the static background/board/under-grid, the 40 card glyph SVGs (`src/icons.js`), 6 gear glyphs, faction marks and textures into PNG at 2× via a headless browser or SVG→PNG, then import; (b) port the dynamic 2D primitives (cells, ranges, HP bars, projectiles, effects) to C# by generating textures/using `GUI.DrawTexture`/`GL`; (c) for `Texture2D`-based IMGUI, import PNGs as Default texture with `alphaIsTransparency=1`, `mipmapEnabled=0`, `wrapMode=Clamp`, compression off for 9-slices, maxSize 256–512. Put in Resources for a simple start or Addressables later.
- The generated `Assets/Sim/GameData.cs` (from `src/data.js`) is available to the game assembly and must become the single source for UI strings/ids/categories; write the `CardId ↔ GameData.Cards` adapter, never duplicate name dictionaries like `GameBootstrap.cs:24-41`.
- `UnitModelFactory` is not a viable path for parity (and adds per-0.4 s GC/allocation + material leaks). If any 3D is retained for DLC, give it its own scene/lighting and do not use it for the core token look.

### 5.5 Board rendering & hit-testing in IMGUI

- Port the Web layout math (`src/renderer.js:462-510`, `src/iso.js`): cell centre `x=(col−row)*W/2`, `y=(row+col)*H/2`, W=120/h=64, `stretch=1.22`, fit `padX=max(40,w*.04)`, `padTop=82`, `padBottom=54`, clamp, `fitSx=min(availW/rawW, availH/(rawH*stretch), 1.35)`; then `sx/sy`, `ox/oy` from a view centre. Build one board texture (or per-cell sprites) once per size/terrain change; draw via `GUI.DrawTexture`. Regenerate only on size change; per-frame overlays for hover/selection/ranges/FX.
- Cell hit-test: inverse iso from `Event.current.mousePosition` — avoid current per-cell `GUI.Button` rectangles (axis-aligned, overlapping for trapezoid). Whole stage gets one event handler; keyboard/pointer conversion done once. For 15×15 (if Sim supports later) 225 quads are still fine as textures; keep a text/label cache.
- The current `OnGUI` runs ≥2 passes/frame; never allocate `GUIStyle`, textures, or Lists in hot paths. Gate HUD string updates to ~15 Hz like the Web.
- Draw order equals code order: board textures → terrain → vines/rot → corpses → ranges → units → enemies → FX → hover; then screen HUD; then modal overlays on top. There is no z-index; get order right in code.
- Zoom/pan (P1) maps local mouse to board coords: wheel anchored at pointer (`zoomAtPoint` in `src/view.js:184+`), pan with `Event.current.button==2` + MouseDrag, clamp. Don't forget `GUI.matrix` is not used, so mouse coords equal pixels.

### 5.6 Input, modality, keyboard

- All mouse/keyboard can be handled via `Event.current` inside OnGUI (`MouseDown/MouseUp/MouseDrag/ScrollWheel/KeyDown/Repaint`, `button` 0/1/2, `delta`, `mousePosition`). `UnityEngine.Input` needs `com.unity.modules.inputlegacy` (not in the manifest) — avoid it or add the module; touch (`Input.touches`, pinch) requires enabling an input module/path.
- Keys on `KeyDown` only; skip when a `GUI.TextField` has focus (`GUI.GetNameOfFocusedControl()`); ignore repeats; ignore Ctrl/Alt/Meta; route Esc by modal stack (end modal must be non-dismissable). The help footer at `GameBootstrap.cs:471-473` should not be shown until all listed keys work.
- **IMGUI has no modal stack.** Drawing a modal does not deactivate the previous controls; the current pause/help screens are not input blockers. Introduce a modal state + `GUI.enabled=false`-style gating or skip committing controls for the covered screen; consume events over the full-screen scrim, and freeze simulation accumulation in the same state. Also suppress hotkeys while a modal is open (as Web does).
- Keyboard focus navigation is not provided meaningfully by IMGUI; implement a manual focus list/ring if required. Screen-reader semantics are not achievable with legacy IMGUI — if this is in scope, plan a UGUI/UI Toolkit accessibility surface for controls and messages.
- Touch: the app is specified as mouse/touch in the Web. Legacy `Input.touches` or the Input System package must be enabled for pinch/pan; alternatively treat single-pointer OnGUI events only in the first slice.

### 5.7 Audio (currently impossible)

- Add `"com.unity.modules.audio": "1.0.0"` to `Packages/manifest.json` (and verify the new `AudioListener` in `GameBootstrap.Awake` compiles); add an `AudioSource` (2D, `playOnAwake=false`, `volume≈0.17`) and perhaps a second for ambience. `AudioSettings` defaults are fine; DynamicsCompressor can be skipped or replaced by soft-clipping generated samples.
- Because the Web sounds are entirely **procedural**, generate `AudioClip.Create` PCM (44.1/48 kHz mono) at startup: sine/triangle/square/saw oscillators with attack + exponential decay, filtered white noise, sum delayed voices per case. 26 clips are tiny; generate once and cache. Ambient: 3 oscillators 55/82.41/110 Hz with slow LFO → pre-render ~8 s seamless loop and set `loop=true`; fade `AudioSource.volume` for pause/end/title rules. Apply throttle table and mute; persist mute in PlayerPrefs (`gg_lawn_muted`), drive the topbar ◉/⊘ + M.
- Hook cues: the sim has no sound-event queue; either add an events list to `Simulation.Step` (shots/hits/kills/inherit), or derive a subset from command results/ui events. Without that, only UI sounds (select/place/deny/win/lose/wave) can be played honestly. 26 cases are at `audio.js:192-300`, ambient at 46-103, throttles 181-188.

### 5.8 Title→battle state flow, saves

- Replace the booleans with an explicit state: `Title → Register(if no save) → Battle → (Pause|Help|…) → End → Title/Restart`. Construct the sim only on start; make `NewGame` clear all UI state; reset speed to 1; flush `acc`; queue commands to `Update` before `Step` so layout passes never mutate the sim. The current `Update` accumulates while title/paused/help are false and calls unbounded `Step` loops (`GameBootstrap.cs:119-133`); replicate the Web frame budget (`src/view.js:56-81`, 0.25 s raw cap, 0.3 s catch-up cap) when necessary.
- Saves/resume are not UI-only: the sim exposes only `StateHash()` — there is no snapshot/restore. To reach “继续 X 第 N 波”, autosave and first-run registration, add deterministic serialise/restore for `Simulation` (web does it in `src/game/save.js`). Use `Application.persistentDataPath` JSON for big snapshots (not PlayerPrefs); keep PlayerPrefs for tiny settings (`gglf.view.v1` view, muted, unlocked seed). The Web save schema is `src/saves.js` (name normalisation, unique, lawn from 03, per-faction `runs`, `best/wins/waves/fails`).
- The Web boot opens the registration dialog when there are no saves and hides the title behind a modal (`main.js:3365`) — this is a required first-run behaviour. The title “continue” button and resume prompt are part of that flow.

### 5.9 Performance/memory

- Immediate costs today: `new GUIStyle` in `Center/Bold/Sized/Colored` on every call (per OnGUI pass); a `GUI.Button` per cell per pass; per-0.4 s destroy+rebuild of every 3D unit + a `new Material` per primitive (`UnitModelFactory.cs:58-69`, `GameBootstrap.cs:83-118`) with no cleanup; icon dictionary cached only in memory each run; `while(acc>=Dt)` catch-up.
- A full 1920×1080 replica is feasible with an immediate-mode approach only if you treat static art as **textures**: bake backdrop/board/cell faces; cache all styles; use one stage event handler instead of 225 Button controls; update HUD at 15 Hz; pool/reuse lists; don't allocate strings in Repaint beyond throttled HUD. IMGUI batches poorly with many distinct textures — generate one atlas per category (icons/glyphs) and use `GUI.DrawTextureWithTexCoords`.
- `OnGUI` is invoked several times per frame and per event; the first line of the current code calls `Ensure()` and drawing helpers allocate styles before any event filtering. Budget for 2 passes and reject any per-pass allocation.
- 15×15 boards (not currently playable due to const Rows/Cols) would make per-frame per-cell GUI controls impractical — baked layers + batched textures are the only sane route.

### 5.10 Manifest / module notes

- `Packages/manifest.json` (target) = `com.unity.ugui 1.0.0`, `com.unity.test-framework 1.1.33`, `com.unity.modules.imgui`, `com.unity.modules.physics2d` only. For audio add `com.unity.modules.audio`. For `UnityEngine.Input` add `com.unity.modules.inputlegacy` or the Input System package. For SVG rasterisation the `com.unity.modules.vectorgraphics` / Vector Graphics package is not present. `com.unity.modules.accessibility` is absent (and IMGUI would not use it anyway).
- Project is Unity **2022.3.40f1** (README agrees). Don't rely on Unity 6-only APIs in the examples above.
- `docs/UI-REPLICA.md` needs updating after any UI work; today it claims title segments/saves etc. implemented (line 7) and its “未复刻” list does not include the issues in §1.6.

---

## 6. Quick reference anchors

- Web layout/style: `styles.css:340-560` (title), `791-885` (topbar), `981-1140` (wave HUD/inspector), `1165-1300` (action panel/coach/gear info), `1371-1456` (card detail), `1958-2110` (feed/bench), `2171-2473` (battle layout/rail), `3129-3312` (portrait). Screens: `docs/screenshot-title.png`, `docs/screenshot-battle.png`, `docs/screenshot-portrait.png`, `docs/screenshot-saves.png`, `docs/screenshot-corrupted.png`.
- Web behaviour: `src/main.js:901-1050` title/cards/settings, `1157-1259` game shell, `1347-1830` library card semantics, `1949-2092` detail + bench, `2096-2291` HUD/inspector/mod, `2303-2357` end, `2639-2887` pointer/cancel/pause/help, `2899-3223` listeners + keyboard; `src/ui/inspector.js:435-753`; `src/ui/coach.js`; `src/ui/info-feed.js`; `src/ui/modal-focus.js`; `src/audio.js`; `src/saves.js`; `src/orientation.js`; `src/corruption.js`; `src/data.js:31-160,166-1160,1569-1723,1723-1840`; `src/renderer.js:462-668`, `src/render/units.js`, `enemies.js`, `fx.js`, `observer.js`, `minimap.js`, `src/icons.js`.
- Unity: `Assets/Game/GameBootstrap.cs` (title 166-238, game 244-276, board 284-341, rail 342-379, bench/coach 380-403, inspector 404-417, pause 418-430, end 431-445, help 446-475, camera 49-63, models 83-118, update/input 119-133), `GglfUi.cs` (palette 7-19, styles 32-49, sigil 62-76), `ArtMap.cs`, `UnitModelFactory.cs`, `Assets/Sim/GameData.cs` (new catalog), `Assets/Sim/Simulation.cs` (const 7×5, TotalWaves 69, no prep/warehouse/corpses; recall has no cap ~195), `Assets/Sim/Review.cs`, `Assets/Scenes/Main.unity`, `Packages/manifest.json`, `ProjectSettings/ProjectVersion.txt`, `docs/UI-REPLICA.md`, `docs/ART-BIBLE.md`.
