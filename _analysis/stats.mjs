import levels from '../_reference-wechat/js/classicLevels.js';

const colors = new Set();
const colorCount = {};
let maxPairs = 0, maxCells = 0;
const dist = {};
let withWalls = 0, withReq = 0;

for (const lvl of levels) {
  maxPairs = Math.max(maxPairs, lvl.eyes.length);
  maxCells = Math.max(maxCells, lvl.gridSize.cols * lvl.gridSize.rows);
  const n = lvl.eyes.length;
  dist[n] = (dist[n] || 0) + 1;
  for (const e of lvl.eyes) {
    colors.add(e.color);
    colorCount[e.color] = (colorCount[e.color] || 0) + 1;
  }
  if (lvl.walls && lvl.walls.length) withWalls++;
  if (lvl.required && lvl.required.length) withReq++;
}

console.log('total levels:', levels.length);
console.log('distinct colors:', [...colors].sort());
console.log('color count:', [...colors].length);
console.log('max pairs in one level:', maxPairs);
console.log('max grid cells:', maxCells);
console.log('pairs-per-level distribution:', dist);
console.log('color usage:', colorCount);
console.log('levels with walls:', withWalls, ' with required:', withReq);
// sample grid sizes used
const sizes = new Set(levels.map(l => `${l.gridSize.cols}x${l.gridSize.rows}`));
console.log('distinct grid sizes:', [...sizes]);
