// 反应机制（Gate）关卡：作者手写关卡 + 已知解，内置校验器重放解法，
// 保证每关可解、门确实在关键路径上。校验通过后追加进 levels.json（基础 135 关之后）。
import fs from 'fs';
import path from 'path';
import { fileURLToPath } from 'url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const DATA = path.resolve(__dirname, '../EmojiFlow/Assets/EmojiFlow/Data');
const levelsPath = path.join(DATA, 'levels.json');

const PAL = ["#E07A52","#7C9EC9","#8FAE6E","#B07BA6","#E3A93C","#C96B7E","#6FAE8F","#9387C4"];

// 工具/障碍
const HAMMER="🔨", WOOD="🪵", STONE="🪨";
const KEY="🔑", LOCK="🔒", DOOR="🚪";
const SCISSORS="✂️", PAPER="📄", WEB="🕸️";
const SUN="☀️", SHADES="🕶️", ICE="🧊";
const AXE="🪓", PINE="🌲", TREE="🌳";

// 进阶1：单门为主 + 末关双门。connect-only（靠墙把唯一通路逼到门上）。
const levels = [
  { name:"R1 hammer-stone", cols:3, rows:4, cover:false,
    pairs:[{a:HAMMER,b:WOOD,p1:[0,0],p2:[2,0]},{a:"🐝",b:"🍯",p1:[1,1],p2:[1,3]}],
    gates:[{pos:[1,2],by:0,obs:STONE,tool:HAMMER}],
    walls:[[0,2],[2,2]],
    sol:[{p:0,c:[[0,0],[1,0],[2,0]]},{p:1,c:[[1,1],[1,2],[1,3]]}] },

  { name:"R2 key-door", cols:4, rows:3, cover:false,
    pairs:[{a:KEY,b:LOCK,p1:[3,0],p2:[3,2]},{a:"🐶",b:"🦴",p1:[0,0],p2:[0,2]}],
    gates:[{pos:[1,1],by:0,obs:DOOR,tool:KEY}],
    walls:[[0,1],[2,1]],
    sol:[{p:0,c:[[3,0],[3,1],[3,2]]},{p:1,c:[[0,0],[1,0],[1,1],[1,2],[0,2]]}] },

  { name:"R3 scissors-web", cols:3, rows:4, cover:false,
    pairs:[{a:SCISSORS,b:PAPER,p1:[0,0],p2:[2,0]},{a:"🐱",b:"🐟",p1:[1,1],p2:[1,3]}],
    gates:[{pos:[1,2],by:0,obs:WEB,tool:SCISSORS}],
    walls:[[0,2],[2,2]],
    sol:[{p:0,c:[[0,0],[1,0],[2,0]]},{p:1,c:[[1,1],[1,2],[1,3]]}] },

  { name:"R4 sun-ice", cols:3, rows:5, cover:false,
    pairs:[{a:SUN,b:SHADES,p1:[0,0],p2:[2,0]},{a:"🐧",b:"🐟",p1:[1,1],p2:[1,4]}],
    gates:[{pos:[1,2],by:0,obs:ICE,tool:SUN}],
    walls:[[0,2],[2,2],[0,3],[2,3]],
    sol:[{p:0,c:[[0,0],[1,0],[2,0]]},{p:1,c:[[1,1],[1,2],[1,3],[1,4]]}] },

  { name:"R5 axe-tree", cols:5, rows:3, cover:false,
    pairs:[{a:AXE,b:PINE,p1:[0,2],p2:[4,2]},{a:"🐿️",b:"🌰",p1:[1,0],p2:[3,0]}],
    gates:[{pos:[2,0],by:0,obs:TREE,tool:AXE}],
    walls:[[0,1],[1,1],[3,1],[4,1]],
    sol:[{p:0,c:[[0,2],[1,2],[2,2],[3,2],[4,2]]},{p:1,c:[[1,0],[2,0],[3,0]]}] },

  { name:"R6 key-door L", cols:4, rows:4, cover:false,
    pairs:[{a:KEY,b:LOCK,p1:[0,0],p2:[3,0]},{a:"🐭",b:"🧀",p1:[0,2],p2:[3,3]}],
    gates:[{pos:[2,2],by:0,obs:DOOR,tool:KEY}],
    walls:[[0,1],[1,1],[2,1],[1,3],[2,3]],
    sol:[{p:0,c:[[0,0],[1,0],[2,0],[3,0]]},{p:1,c:[[0,2],[1,2],[2,2],[3,2],[3,3]]}] },

  { name:"R7 scissors-web long", cols:3, rows:6, cover:false,
    pairs:[{a:SCISSORS,b:PAPER,p1:[0,0],p2:[2,0]},{a:"🐰",b:"🥕",p1:[1,1],p2:[1,5]}],
    gates:[{pos:[1,2],by:0,obs:WEB,tool:SCISSORS}],
    walls:[[0,1],[2,1],[0,2],[2,2],[0,3],[2,3],[0,4],[2,4],[0,5],[2,5]],
    sol:[{p:0,c:[[0,0],[1,0],[2,0]]},{p:1,c:[[1,1],[1,2],[1,3],[1,4],[1,5]]}] },

  { name:"R8 sun-ice L", cols:4, rows:4, cover:false,
    pairs:[{a:SUN,b:SHADES,p1:[0,0],p2:[3,0]},{a:"🐧",b:"🐟",p1:[0,2],p2:[3,3]}],
    gates:[{pos:[2,2],by:0,obs:ICE,tool:SUN}],
    walls:[[0,1],[1,1],[2,1],[1,3],[2,3]],
    sol:[{p:0,c:[[0,0],[1,0],[2,0],[3,0]]},{p:1,c:[[0,2],[1,2],[2,2],[3,2],[3,3]]}] },

  { name:"R9 hammer-stone wide", cols:5, rows:3, cover:false,
    pairs:[{a:HAMMER,b:WOOD,p1:[0,2],p2:[4,2]},{a:"🐄",b:"🥛",p1:[1,0],p2:[3,0]}],
    gates:[{pos:[2,0],by:0,obs:STONE,tool:HAMMER}],
    walls:[[0,1],[1,1],[3,1],[4,1]],
    sol:[{p:0,c:[[0,2],[1,2],[2,2],[3,2],[4,2]]},{p:1,c:[[1,0],[2,0],[3,0]]}] },

  { name:"R10 two gates", cols:3, rows:6, cover:false,
    pairs:[{a:HAMMER,b:WOOD,p1:[0,0],p2:[2,0]},{a:"🐝",b:"🍯",p1:[1,1],p2:[1,4]},{a:KEY,b:LOCK,p1:[0,5],p2:[2,5]}],
    gates:[{pos:[1,2],by:0,obs:STONE,tool:HAMMER},{pos:[1,3],by:2,obs:DOOR,tool:KEY}],
    walls:[[0,1],[2,1],[0,2],[2,2],[0,3],[2,3],[0,4],[2,4]],
    sol:[{p:0,c:[[0,0],[1,0],[2,0]]},{p:2,c:[[0,5],[1,5],[2,5]]},{p:1,c:[[1,1],[1,2],[1,3],[1,4]]}] },
];

// ── 校验器：重放 sol，按引擎语义检查（门 latch、撞墙/撞门/交叉、连通、覆盖、门被使用）──
function verify(L) {
  const idx = (c, r) => r * L.cols + c;
  const wall = new Set((L.walls || []).map(([c, r]) => idx(c, r)));
  const ep = {}; L.pairs.forEach((p, i) => { ep[idx(...p.p1)] = i; ep[idx(...p.p2)] = i; });
  const gateBy = {}; (L.gates || []).forEach(g => gateBy[idx(...g.pos)] = g.by);
  const occ = {}; const connected = L.pairs.map(() => false);
  const open = {}; Object.keys(gateBy).forEach(k => open[k] = false);
  const recompute = () => { for (const k in gateBy) if (!open[k] && connected[gateBy[k]]) open[k] = true; };
  const blocked = id => wall.has(id) || ((id in gateBy) && !open[id]);

  for (const step of L.sol) {
    const p = L.pairs[step.p];
    const cells = step.c.map(([c, r]) => ({ c, r, id: idx(c, r) }));
    const eps = new Set([idx(...p.p1), idx(...p.p2)]);
    if (!eps.has(cells[0].id) || !eps.has(cells[cells.length - 1].id) || cells[0].id === cells[cells.length - 1].id)
      return `${L.name} pair${step.p}: endpoints mismatch`;
    const seen = new Set();
    for (let k = 0; k < cells.length; k++) {
      const cur = cells[k];
      if (cur.c < 0 || cur.c >= L.cols || cur.r < 0 || cur.r >= L.rows) return `${L.name} pair${step.p}: OOB (${cur.c},${cur.r})`;
      if (seen.has(cur.id)) return `${L.name} pair${step.p}: repeats (${cur.c},${cur.r})`;
      seen.add(cur.id);
      if (k > 0) { const pr = cells[k - 1]; if (Math.abs(pr.c - cur.c) + Math.abs(pr.r - cur.r) !== 1) return `${L.name} pair${step.p}: not adjacent @${k}`; }
      const ownEp = eps.has(cur.id);
      if (!ownEp) {
        if (blocked(cur.id)) return `${L.name} pair${step.p}: hits blocked (${cur.c},${cur.r})`;
        if (cur.id in occ) return `${L.name} pair${step.p}: crosses pair${occ[cur.id]} (${cur.c},${cur.r})`;
        if ((cur.id in ep) && ep[cur.id] !== step.p) return `${L.name} pair${step.p}: crosses endpoint of pair${ep[cur.id]}`;
      }
    }
    for (const cell of cells) occ[cell.id] = step.p;
    connected[step.p] = true; recompute();
  }
  recompute();
  for (let i = 0; i < L.pairs.length; i++) if (!connected[i]) return `${L.name}: pair${i} not connected`;
  for (const k in gateBy) if (!open[k]) return `${L.name}: gate ${k} never opened`;
  for (const k in gateBy) if (!(k in occ)) return `${L.name}: gate ${k} opened but never traversed (pointless)`;
  if (L.cover) for (let r = 0; r < L.rows; r++) for (let c = 0; c < L.cols; c++) {
    const id = idx(c, r); if (wall.has(id)) continue;
    if ((id in gateBy) && !open[id]) continue;
    if (!(id in occ)) return `${L.name}: uncovered (${c},${r})`;
  }
  return null;
}

let fail = 0;
for (const L of levels) { const e = verify(L); if (e) { console.log("FAIL:", e); fail++; } else console.log("ok  :", L.name); }
if (fail) { console.log(`\n${fail} level(s) failed — NOT writing.`); process.exit(1); }

// ── 转成 LevelData JSON 形状，追加到基础 135 关之后 ──
const co = (c, r) => ({ col: c, row: r });
const set = JSON.parse(fs.readFileSync(levelsPath, 'utf8'));
const base = set.levels.slice(0, 135);          // 幂等：丢弃之前追加的反应关
let n = 135;
for (const L of levels) {
  n++;
  base.push({
    level: n, cols: L.cols, rows: L.rows, maxMoves: 12,
    pairs: L.pairs.map((p, i) => ({ conceptId: 0, emojiA: p.a, emojiB: p.b, colorHex: PAL[i % PAL.length], pos1: co(...p.p1), pos2: co(...p.p2) })),
    walls: (L.walls || []).map(([c, r]) => co(c, r)),
    required: [],
    gates: (L.gates || []).map(g => ({ pos: co(...g.pos), unlockedBy: g.by, obstacleEmoji: g.obs, toolEmoji: g.tool })),
    requireCoverage: !!L.cover,
    hint: []
  });
}
set.levels = base;
fs.writeFileSync(levelsPath, JSON.stringify(set, null, 1), 'utf8');
console.log(`\nAll ${levels.length} reaction levels verified. levels.json now has ${set.levels.length} levels (136-${n} are reaction).`);
