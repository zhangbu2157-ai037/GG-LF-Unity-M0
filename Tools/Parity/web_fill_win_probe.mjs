// Web reference for the native infinite-energy fill-policy victory test.
// Run: $env:GG_LF_ROOT='D:\GG-LF'; node Tools\Parity\web_fill_win_probe.mjs [seed]
// Builds full-root plant, 7 walls + 35 multi-shooters, then fills new rows
// with multi-shooters as the board expands (energy 1e9). Seed 123: Won in 6835 ticks.
import path from 'node:path';
import { pathToFileURL } from 'node:url';
const root = process.env.GG_LF_ROOT || 'D:/GG-LF';
const { createGame, update, playCard, growRoots } = await import(pathToFileURL(path.join(root, 'src', 'game.js')).href);
const seed = Number(process.argv[2] ?? 123);
const g = createGame('plant', { seed });
g.energy = 1e9;
growRoots(g, 3, 3, 40);
function place(id, r, c) {
  const index = g.cards.findIndex(slot => slot.defId === id);
  if (index < 0) throw new Error(`missing card ${id}`);
  g.cards[index].cooldown = 0;
  return playCard(g, index, r, c).ok;
}
place('sym_amp', 0, 0); place('sym_converter', 0, 1); place('sym_rooter', 0, 2); place('sym_core', 2, 0);
for (let r = 0; r < g.rows; r += 1) place('wood_wall', r, 6);
for (let r = 0; r < g.rows; r += 1) for (let c = 0; c < 7; c += 1) {
  const occupied = g.units.some(u => !u.dead && r >= u.row && r < u.row + (u.size || 1) && c >= u.col && c < u.col + (u.size || 1));
  if (!occupied) place('multi_shooter', r, c);
}
let guard = 0; let filledRows = g.rows;
while (g.phase !== 'won' && g.phase !== 'lost' && guard < 120000) {
  update(g, 0.05); guard += 1;
  if (g.phase === 'prep' && g.rows > filledRows) {
    for (let r = 0; r < g.rows; r += 1) for (let c = 0; c < 7; c += 1) {
      const occupied = g.units.some(u => !u.dead && r >= u.row && r < u.row + (u.size || 1) && c >= u.col && c < u.col + (u.size || 1));
      if (!occupied) place('multi_shooter', r, c);
    }
    filledRows = g.rows;
  }
}
console.log(JSON.stringify({seed,phase:g.phase,guard,wave:g.waveIndex+1,cleared:g.clearedWave,core:+g.core.toFixed(2),kills:g.stats.kills,leaks:g.stats.leaks,units:g.units.length,rows:g.rows}));