# GG-LF-Unity-M0 — native Unity C# port

Native Unity C# port of the Web game **《基因齿轮：草坪碎片》 / GG-LF**.
The canonical port lives in `Assets/Sim/Canonical/CanonicalSimulation.cs` and
is driven by the IMGUI runtime client in `Assets/Game/GameBootstrap*.cs`.
The original Web checkout (`D:\GG-LF`) is used as the read-only reference; no
WebView, embedded browser or runtime dependency on the Web game is used.

## Current state

The port is **not yet parity-complete**. See:

- [docs/PORT-STATUS.md](docs/PORT-STATUS.md) — current audit, verified facts and remaining gaps.
- [docs/PORT-PROGRESS.md](docs/PORT-PROGRESS.md) — feature-by-feature iteration log.

Implemented so far: all 40 cards and 8 enemies, 10 campaign waves, Chaos
endless waves, mods/warehouse/bench, Arkfall and Observer core rules, saved
runs, procedural audio, glyph atlas, two-column card grid, inspector, HUD,
projectiles and damage floaters, corner-path movement with mid-walk rerouting,
a bilinear two-axis spatial acceleration field, and a title-reachable codex
sandbox arena. The last verified EditMode run was **97/97 passing** and
includes a real-combat ten-wave win under an infinite-energy fill policy.
A player build was run at 1920×1080 and exited 0.

Remaining work is listed in the status audit: exact corruption-title art,
codex observation log/report detail and full codex art, some Arkfall/Observer
edge rules, more combat/UI art and a normal-economy full playthrough proof.

## Run

Open this directory with Unity 2022.3 LTS (or a compatible newer editor),
open `Assets/Scenes/Main.unity`, and press Play. The title screen starts the
canonical engine for all four protocols. Pick a card, deploy on the diamond
board, then use **提前开战 / Enter** when ready.

Controls: left click deploys/selects; right click cancels the current
selection; **1–6** pick a card; **Enter** starts the wave early; **Space**
pauses; **F** cycles speed; **M** toggles sound.

Three fixed profiles are available from the title header (01/02/03;
`gg_profile_current_slot`) with editable per-slot names. Each is saved to
`Application.persistentDataPath/gglf_canonical_slotN.json` (autosave after
wave clears, every 12 simulated seconds and at a terminal result). Win/fail/best counters are scoped per
profile in PlayerPrefs (slot 1 keeps legacy `gg_progress_*` keys); Chaos is
unlocked per profile after one win with each of plant, human and third.

## Verify

Unity EditMode tests (legacy sim tests plus the canonical suite):

```
Unity.exe -batchmode -runTests -testPlatform EditMode -projectPath <repo> `
  -testResults <result.xml> -logFile <log> -nographics
```

The last full suite was 97 tests, all green. The Web differential formation
probe is in [Tools/Parity/README.md](Tools/Parity/README.md); the Web data
extractor is under `Tools/Data` and generated card/enemy/mod data is in
`Assets/Sim/GameData.cs`.

## Legacy M0

The earlier M0 legacy simulation (`Assets/Sim/Simulation.cs`) is still kept
for its old tests; title starts and the canonical path use
`CanonicalSimulation`. Older design notes remain under `docs/`.
