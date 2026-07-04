// 反应机制（Gate）关卡 —— 全覆盖版。用「蛇形铺满」按构造生成每对路径：
// 把棋盘切成若干矩形区，每区一对，其蛇形路径恰好铺满该区（相邻合法、每格一次）。
// 门放在"被挡"区蛇形的中段，由"工具"区连通后开启；工具区不含门 → 必可先开门再铺满。
// 内置校验器重放解法（严格全覆盖 + 门 latch + 交叉/撞墙检查），通过才写入 levels.json。
import fs from 'fs';
import path from 'path';
import { fileURLToPath } from 'url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const DATA = path.resolve(__dirname, '../EmojiFlow/Assets/EmojiFlow/Data');
const levelsPath = path.join(DATA, 'levels.json');
const PAL = ["#E07A52", "#7C9EC9", "#8FAE6E", "#B07BA6", "#E3A93C", "#C96B7E", "#6FAE8F", "#9387C4"];

// 工具/障碍
const HAMMER = "🔨", WOOD = "🪵", STONE = "🪨";
const KEY = "🔑", LOCK = "🔒", DOOR = "🚪";
const SCISSORS = "✂️", PAPER = "📄", WEB = "🕸️";
const SUN = "☀️", SHADES = "🕶️", ICE = "🧊";
const AXE = "🪓", PINE = "🌲", TREE = "🌳";

// 矩形区蛇形（按列 boustrophedon），铺满 [c0..c1]×[r0..r1]，从 (c0,r0) 起
function snake(c0, c1, r0, r1) {
  const cells = [];
  for (let c = c0; c <= c1; c++) {
    if ((c - c0) % 2 === 0) for (let r = r0; r <= r1; r++) cells.push([c, r]);
    else for (let r = r1; r >= r0; r--) cells.push([c, r]);
  }
  return cells;
}

// 关卡规格 → 构造 pairs/gates/solution（区按依赖顺序列出：开门者在前）
function build(spec) {
  const regionSnakes = spec.regions.map(rg => snake(...rg.rect));
  const pairs = spec.regions.map((rg, i) => ({ a: rg.a, b: rg.b, p1: regionSnakes[i][0], p2: regionSnakes[i][regionSnakes[i].length - 1] }));
  const gates = (spec.gates || []).map(g => {
    const s = regionSnakes[g.on];
    let at = Math.round((s.length - 1) * g.frac);
    at = Math.max(1, Math.min(s.length - 2, at));   // 不落在端点
    return { pos: s[at], by: g.by, obs: g.obs, tool: g.tool };
  });
  const sol = spec.regions.map((rg, i) => ({ p: i, c: regionSnakes[i] }));  // 区序 = 开门依赖序
  return { name: spec.name, cols: spec.cols, rows: spec.rows, cover: true, pairs, gates, walls: [], sol };
}

const specs = [
  { name: "R1 hammer 4x4", cols: 4, rows: 4,
    regions: [{ rect: [0, 1, 0, 3], a: HAMMER, b: WOOD }, { rect: [2, 3, 0, 3], a: "🐝", b: "🍯" }],
    gates: [{ on: 1, frac: 0.35, by: 0, obs: STONE, tool: HAMMER }] },
  { name: "R2 key 4x4 TB", cols: 4, rows: 4,
    regions: [{ rect: [0, 3, 0, 1], a: KEY, b: LOCK }, { rect: [0, 3, 2, 3], a: "🐶", b: "🦴" }],
    gates: [{ on: 1, frac: 0.5, by: 0, obs: DOOR, tool: KEY }] },
  { name: "R3 scissors 4x4", cols: 4, rows: 4,
    regions: [{ rect: [0, 1, 0, 3], a: SCISSORS, b: PAPER }, { rect: [2, 3, 0, 3], a: "🐱", b: "🐟" }],
    gates: [{ on: 1, frac: 0.6, by: 0, obs: WEB, tool: SCISSORS }] },
  { name: "R4 sun 5x4", cols: 5, rows: 4,
    regions: [{ rect: [0, 1, 0, 3], a: SUN, b: SHADES }, { rect: [2, 4, 0, 3], a: "🐧", b: "🐟" }],
    gates: [{ on: 1, frac: 0.5, by: 0, obs: ICE, tool: SUN }] },
  { name: "R5 axe 5x4", cols: 5, rows: 4,
    regions: [{ rect: [0, 1, 0, 3], a: AXE, b: PINE }, { rect: [2, 4, 0, 3], a: "🐿️", b: "🌰" }],
    gates: [{ on: 1, frac: 0.7, by: 0, obs: TREE, tool: AXE }] },
  { name: "R6 key 4x5 TB", cols: 4, rows: 5,
    regions: [{ rect: [0, 3, 0, 1], a: KEY, b: LOCK }, { rect: [0, 3, 2, 4], a: "🐭", b: "🧀" }],
    gates: [{ on: 1, frac: 0.5, by: 0, obs: DOOR, tool: KEY }] },
  { name: "R7 scissors 5x5", cols: 5, rows: 5,
    regions: [{ rect: [0, 1, 0, 4], a: SCISSORS, b: PAPER }, { rect: [2, 4, 0, 4], a: "🐰", b: "🥕" }],
    gates: [{ on: 1, frac: 0.5, by: 0, obs: WEB, tool: SCISSORS }] },
  { name: "R8 sun 5x5", cols: 5, rows: 5,
    regions: [{ rect: [0, 1, 0, 4], a: SUN, b: SHADES }, { rect: [2, 4, 0, 4], a: "🐧", b: "🐟" }],
    gates: [{ on: 1, frac: 0.7, by: 0, obs: ICE, tool: SUN }] },
  { name: "R9 chain 6x4", cols: 6, rows: 4,   // 双门链：锤开石→钥匙才能连→钥匙开门→蜜蜂才能连
    regions: [{ rect: [0, 1, 0, 3], a: HAMMER, b: WOOD }, { rect: [2, 3, 0, 3], a: KEY, b: LOCK }, { rect: [4, 5, 0, 3], a: "🐝", b: "🍯" }],
    gates: [{ on: 1, frac: 0.5, by: 0, obs: STONE, tool: HAMMER }, { on: 2, frac: 0.5, by: 1, obs: DOOR, tool: KEY }] },
  { name: "R10 chain 6x4", cols: 6, rows: 4,  // 钥匙开门→剪刀才能连→剪刀剪网→猫才能连
    regions: [{ rect: [0, 1, 0, 3], a: KEY, b: LOCK }, { rect: [2, 3, 0, 3], a: SCISSORS, b: PAPER }, { rect: [4, 5, 0, 3], a: "🐱", b: "🐟" }],
    gates: [{ on: 1, frac: 0.5, by: 0, obs: DOOR, tool: KEY }, { on: 2, frac: 0.5, by: 1, obs: WEB, tool: SCISSORS }] },
];

const levels = specs.map(build);

// ── 校验器（严格全覆盖）──
function verify(L) {
  const idx = (c, r) => r * L.cols + c;
  const ep = {}; L.pairs.forEach((p, i) => { ep[idx(...p.p1)] = i; ep[idx(...p.p2)] = i; });
  const gateBy = {}; L.gates.forEach(g => gateBy[idx(...g.pos)] = g.by);
  const occ = {}; const conn = L.pairs.map(() => false);
  const open = {}; Object.keys(gateBy).forEach(k => open[k] = false);
  const recompute = () => { for (const k in gateBy) if (!open[k] && conn[gateBy[k]]) open[k] = true; };
  const blocked = id => (id in gateBy) && !open[id];
  for (const step of L.sol) {
    const p = L.pairs[step.p], cells = step.c.map(([c, r]) => ({ c, r, id: idx(c, r) }));
    const eps = new Set([idx(...p.p1), idx(...p.p2)]);
    if (!eps.has(cells[0].id) || !eps.has(cells[cells.length - 1].id)) return `${L.name} p${step.p}: endpoints`;
    const seen = new Set();
    for (let k = 0; k < cells.length; k++) {
      const cur = cells[k];
      if (cur.c < 0 || cur.c >= L.cols || cur.r < 0 || cur.r >= L.rows) return `${L.name} p${step.p}: OOB`;
      if (seen.has(cur.id)) return `${L.name} p${step.p}: repeat`; seen.add(cur.id);
      if (k > 0) { const q = cells[k - 1]; if (Math.abs(q.c - cur.c) + Math.abs(q.r - cur.r) !== 1) return `${L.name} p${step.p}: adj@${k}`; }
      if (!eps.has(cur.id)) {
        if (blocked(cur.id)) return `${L.name} p${step.p}: blocked gate (${cur.c},${cur.r})`;
        if (cur.id in occ) return `${L.name} p${step.p}: crosses p${occ[cur.id]}`;
        if ((cur.id in ep) && ep[cur.id] !== step.p) return `${L.name} p${step.p}: crosses ep`;
      }
    }
    for (const cell of cells) occ[cell.id] = step.p;
    conn[step.p] = true; recompute();
  }
  recompute();
  for (let i = 0; i < L.pairs.length; i++) if (!conn[i]) return `${L.name}: p${i} not connected`;
  for (const k in gateBy) if (!open[k]) return `${L.name}: gate ${k} not opened`;
  for (const k in gateBy) if (!(k in occ)) return `${L.name}: gate ${k} not traversed`;
  for (let r = 0; r < L.rows; r++) for (let c = 0; c < L.cols; c++)   // 严格全覆盖
    if (!(idx(c, r) in occ)) return `${L.name}: UNCOVERED (${c},${r})`;
  return null;
}

let fail = 0;
for (const L of levels) { const e = verify(L); if (e) { console.log("FAIL:", e); fail++; } else console.log("ok  :", L.name, `(${L.cols}x${L.rows}, ${L.pairs.length}p, ${L.gates.length}gate)`); }
if (fail) { console.log(`\n${fail} failed — NOT writing.`); process.exit(1); }

// ── 追加进 levels.json（基础 135 关之后，幂等）──
const co = (c, r) => ({ col: c, row: r });
const set = JSON.parse(fs.readFileSync(levelsPath, 'utf8'));
const base = set.levels.slice(0, 135);
let n = 135;
for (const L of levels) {
  n++;
  base.push({
    level: n, cols: L.cols, rows: L.rows, maxMoves: L.pairs.length * 10,
    pairs: L.pairs.map((p, i) => ({ conceptId: 0, emojiA: p.a, emojiB: p.b, colorHex: PAL[i % PAL.length], pos1: co(...p.p1), pos2: co(...p.p2) })),
    walls: [], required: [],
    gates: L.gates.map(g => ({ pos: co(...g.pos), unlockedBy: g.by, obstacleEmoji: g.obs, toolEmoji: g.tool })),
    requireCoverage: true, hint: []
  });
}
set.levels = base;
fs.writeFileSync(levelsPath, JSON.stringify(set, null, 1), 'utf8');
console.log(`\nAll ${levels.length} full-coverage reaction levels verified. levels.json = ${set.levels.length} levels (136-${n} reaction).`);
