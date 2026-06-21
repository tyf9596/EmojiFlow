// 把原版 135 关几何（颜色匹配）转换为 emoji 关联配对关卡数据。
// 几何/顺序 1:1 复用原版（空间难度曲线已是循序渐进）；本脚本只负责把每对“贴上”一个 emoji 概念。
// 语义难度随关卡【平滑】递增：
//   - 目标 tier 从 1→3 连续插值（早期最明确，后期最易混）
//   - 同主题“干扰聚类”强度从 0→1 渐增（早期不同主题=伙伴显然；后期同主题扎堆=挑最相关）
//   - 关内每对概念互不相同，字形天然互斥；连线色从 16 色板按关内唯一分配
//   - required.color 唯一对应一对 → 映射到该 pairIndex
import fs from 'fs';
import path from 'path';
import { fileURLToPath } from 'url';
import levels from '../_reference-wechat/js/classicLevels.js';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const DATA_DIR = path.resolve(__dirname, '../EmojiFlow/Assets/EmojiFlow/Data');
const concepts = JSON.parse(fs.readFileSync(path.join(DATA_DIR, 'concepts.json'), 'utf8')).concepts;
const TOTAL = levels.length;

// Warm Cozy 12 大地色（Claude Design D 方向）；>12 对时按 color-on-touch 规则可复用
const PALETTE = [
  '#E3A93C', '#C99A6B', '#E07A52', '#B58A7A', '#C96B7E', '#B07BA6',
  '#9387C4', '#7C9EC9', '#6FA8B8', '#6FAE8F', '#8FAE6E', '#A8A052'
];

// 可复现的种子 RNG
function mulberry32(a) {
  return function () {
    a |= 0; a = a + 0x6D2B79F5 | 0;
    let t = Math.imul(a ^ a >>> 15, 1 | a);
    t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t;
    return ((t ^ t >>> 14) >>> 0) / 4294967296;
  };
}

// 为某关挑 N 个不同概念（平滑难度）
function pickConcepts(idx, N) {
  const d = TOTAL > 1 ? idx / (TOTAL - 1) : 0; // 0..1 难度进度
  const targetTier = 1 + 2 * d;                // 1..3
  const clusterStrength = d;                   // 0..1：越大越鼓励同主题扎堆
  const rnd = mulberry32((idx * 2654435761) >>> 0);

  // 按“与目标 tier 的接近度”排序，加一点种子抖动制造跨关变化
  const pool = concepts
    .map(c => ({ c, key: Math.abs(c.tier - targetTier) + rnd() * 0.6 }))
    .sort((a, b) => a.key - b.key)
    .map(p => p.c);

  const selected = [];
  const usedThemes = new Set();
  // 第一遍：早期回避重复主题（伙伴显然）；后期按 clusterStrength 允许同主题（干扰）
  for (const c of pool) {
    if (selected.length >= N) break;
    if (selected.includes(c)) continue;
    if (usedThemes.has(c.theme) && rnd() > clusterStrength) continue;
    selected.push(c); usedThemes.add(c.theme);
  }
  // 第二遍：补足（放宽主题限制，保证凑够 N 个）
  for (const c of pool) {
    if (selected.length >= N) break;
    if (!selected.includes(c)) selected.push(c);
  }
  return selected.slice(0, N);
}

const out = { levels: [] };
const warnings = [];

for (let idx = 0; idx < levels.length; idx++) {
  const lvl = levels[idx];
  const N = lvl.eyes.length;
  const picks = pickConcepts(idx, N);
  const colorOffset = idx % PALETTE.length;

  const pairs = lvl.eyes.map((e, i) => {
    const c = picks[i];
    return {
      conceptId: c.id, emojiA: c.emojiA, emojiB: c.emojiB,
      colorHex: PALETTE[(colorOffset + i) % PALETTE.length],
      pos1: { col: e.pos1[0], row: e.pos1[1] },
      pos2: { col: e.pos2[0], row: e.pos2[1] },
    };
  });

  const walls = (lvl.walls || []).map(([col, row]) => ({ col, row }));
  const required = (lvl.required || []).map(r => {
    const pairIndex = lvl.eyes.findIndex(e => e.color === r.color);
    if (pairIndex < 0) warnings.push(`L${lvl.level}: required color ${r.color} 未匹配到对`);
    return { pos: { col: r.pos[0], row: r.pos[1] }, pairIndex };
  });

  out.levels.push({ level: lvl.level, cols: lvl.gridSize.cols, rows: lvl.gridSize.rows, maxMoves: lvl.maxMoves, pairs, walls, required });
}

// ── 结构校验 ──
let errors = 0;
for (const L of out.levels) {
  const ids = new Set(), glyphs = new Set();
  for (const p of L.pairs) {
    if (ids.has(p.conceptId)) { console.error(`L${L.level}: 概念重复 ${p.conceptId}`); errors++; }
    ids.add(p.conceptId);
    // 连线色允许复用（>12 对时，color-on-touch 下可接受）
    for (const g of [p.emojiA, p.emojiB]) {
      if (glyphs.has(g)) { console.error(`L${L.level}: 字形重复 ${g}`); errors++; }
      glyphs.add(g);
    }
    for (const pos of [p.pos1, p.pos2])
      if (pos.col < 0 || pos.col >= L.cols || pos.row < 0 || pos.row >= L.rows) { console.error(`L${L.level}: 端点越界`); errors++; }
  }
  const occ = new Set();
  for (const p of L.pairs) for (const pos of [p.pos1, p.pos2]) {
    const k = `${pos.col},${pos.row}`;
    if (occ.has(k)) { console.error(`L${L.level}: 端点重叠 @${k}`); errors++; }
    occ.add(k);
  }
  for (const r of L.required) if (r.pairIndex < 0 || r.pairIndex >= L.pairs.length) { console.error(`L${L.level}: required.pairIndex 非法`); errors++; }
}

fs.writeFileSync(path.join(DATA_DIR, 'levels.json'), JSON.stringify(out, null, 1), 'utf8');
console.log(`生成 ${out.levels.length} 关 → Data/levels.json，结构错误: ${errors}`);
if (warnings.length) console.log('warnings:', warnings);

// ── 展示难度递进：抽样关的概念 + 同主题最大扎堆数（=干扰强度）──
function maxThemeCluster(L) {
  const m = {};
  for (const p of L.pairs) { const c = concepts.find(x => x.id === p.conceptId); m[c.theme] = (m[c.theme] || 0) + 1; }
  return Math.max(...Object.values(m));
}
function avgTier(L) {
  const t = L.pairs.map(p => concepts.find(x => x.id === p.conceptId).tier);
  return (t.reduce((a, b) => a + b, 0) / t.length).toFixed(2);
}
console.log('\n=== 难度递进抽样（avgTier↑、同主题最大扎堆↑ = 干扰↑）===');
for (const i of [0, 9, 24, 49, 74, 99, 119, 134]) {
  const L = out.levels[i];
  console.log(`L${L.level} (${L.cols}x${L.rows}, ${L.pairs.length}对) avgTier=${avgTier(L)} 最大同主题扎堆=${maxThemeCluster(L)}`);
  console.log('   ' + L.pairs.map(p => `${p.emojiA}↔${p.emojiB}`).join('  '));
}
