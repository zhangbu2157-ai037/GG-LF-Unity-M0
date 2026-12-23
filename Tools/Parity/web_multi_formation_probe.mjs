// Reference-engine formation probe. Run from the Unity port repo:
//   GG_LF_ROOT=D:/GG-LF node Tools/Parity/web_multi_formation_probe.mjs [seed]
// It builds the same 7-wall + 35 multi-shooter formation as the native port's
// temporary EditMode probe and prints the outcome as one JSON line.
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const root = process.env.GG_LF_ROOT || 'D:/GG-LF';
const gameUrl = pathToFileURL(path.join(root, 'src', 'game.js')).href;
const { createGame, update, playCard, growRoots } = await import(gameUrl);

const seed = Number(process.argv[2] ?? 123);
const g = createGame('plant', { seed });
g.energy = 1e9;
growRoots(g, 3, 3, 40);

function place(id, r, c) {
  const index = g.cards.findIndex(slot => slot.defId === id);
  if (index < 0) throw new Error(`missing card ${id}`);
  g.cards[index].cooldown = 0;
  const verdict = playCard(g, index, r, c);
  if (!verdict.ok) throw new Error(`${id} @ ${r},${c}: ${verdict.reason}`);
  return true;
}

place('sym_amp', 0, 0);
place('sym_converter', 0, 1);
place('sym_rooter', 0, 2);
place('sym_core', 2, 0);
let walls = 0;
for (let r = 0; r < g.rows; r += 1) if (place('wood_wall', r, 6)) walls += 1;
let placed = 0;
for (let r = 0; r < g.rows; r += 1)
  for (let c = 0; c < 7; c += 1) {
    const occupied = g.units.some(u => !u.dead
      && r >= u.row && r < u.row + (u.size || 1)
      && c >= u.col && c < u.col + (u.size || 1));
    if (occupied) continue;
    if (place('multi_shooter', r, c)) placed += 1;
  }

let guard = 0;
while (g.phase !== 'won' && g.phase !== 'lost' && guard < 120000) {
  update(g, 0.05);
  guard += 1;
}

console.log(JSON.stringify({
  seed, phase: g.phase, guard, walls, placed, units: g.units.length,
  wave: g.waveIndex + 1, cleared: g.clearedWave, core: g.core,
  enemies: g.enemies.length, kills: g.stats.kills, leaks: g.stats.leaks,
}));
