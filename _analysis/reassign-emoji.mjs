// 重新分配第 5 关起每关的 emoji 概念：保证「最近 10 关内不重复」(LRU 贪心)。
// 仅改 pairs 的 conceptId/emojiA/emojiB/colorHex；几何(pos/walls/required/hint/maxMoves)原样保留。
// 保留 L1-4（引导+前几关）不动。关内连线色从 16 色暖调板按序分配（≤16 对即关内唯一）。
import fs from 'fs';
import path from 'path';
import { fileURLToPath } from 'url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const DATA = path.resolve(__dirname, '../EmojiFlow/Assets/EmojiFlow/Data');
const levelsPath = path.join(DATA, 'levels.json');

const set = JSON.parse(fs.readFileSync(levelsPath, 'utf8'));
const L = set.levels;
const C = JSON.parse(fs.readFileSync(path.join(DATA, 'concepts.json'), 'utf8')).concepts;
const byId = {}; C.forEach(c => byId[c.id] = c);

const PAL = ["#B07BA6","#8FAE6E","#9387C4","#7C9EC9","#B58A7A","#C96B7E","#6FAE8F","#E3A93C",
             "#6FA8B8","#C99A6B","#A8A052","#E07A52","#C77BA0","#4E8E8E","#9C7B5E","#7E8CA0"];

const WINDOW = 10;     // 最近 WINDOW 关内不得重复某概念
const START = 4;       // 保留 levels[0..3] = L1-4

const lastUsed = {}; C.forEach(c => lastUsed[c.id] = -999);
const useCount = {};  C.forEach(c => useCount[c.id] = 0);
// 用保留的 L1-4 给窗口/计数打底，保证 L5 也避开 L1-4 最近用过的
for (let i = 0; i < START; i++) L[i].pairs.forEach(p => { lastUsed[p.conceptId] = i; useCount[p.conceptId]++; });

let minGap = Infinity, violations = 0;
const violAt = [];

for (let i = START; i < L.length; i++) {
  const lvl = L[i];
  const n = lvl.pairs.length;
  const targetTier = Math.min(4, 1 + Math.floor((i - START) / 30)); // 难度软递增
  const chosen = [];
  for (let k = 0; k < n; k++) {
    const taken = new Set(chosen);
    const free = C.filter(c => !taken.has(c.id));
    const elig = free.filter(c => (i - lastUsed[c.id]) > WINDOW);   // 硬约束：最近 10 关没用过
    const pool = elig.length ? elig : free;                        // 实在不够则放宽（取间隔最大的）
    pool.sort((a, b) => {
      const ga = i - lastUsed[a.id], gb = i - lastUsed[b.id];
      if (gb !== ga) return gb - ga;                               // 间隔大优先
      if (useCount[a.id] !== useCount[b.id]) return useCount[a.id] - useCount[b.id]; // 全局用得少优先
      const ta = Math.abs(a.tier - targetTier), tb = Math.abs(b.tier - targetTier);
      if (ta !== tb) return ta - tb;                               // tier 贴近当前难度
      return a.id - b.id;
    });
    const pick = pool[0];
    const gap = i - lastUsed[pick.id];
    if (gap <= WINDOW) { violations++; violAt.push(`L${i + 1}:gap${gap}`); }
    if (gap < minGap) minGap = gap;
    chosen.push(pick.id);
    lastUsed[pick.id] = i; useCount[pick.id]++;
  }
  for (let k = 0; k < n; k++) {
    const c = byId[chosen[k]];
    const p = lvl.pairs[k];
    p.conceptId = c.id; p.emojiA = c.emojiA; p.emojiB = c.emojiB;
    p.colorHex = PAL[k % PAL.length];
  }
}

fs.writeFileSync(levelsPath, JSON.stringify(set, null, 1), 'utf8');

const uc = Object.values(useCount);
console.log(`reassigned L5-${L.length}. concepts=${C.length} window=${WINDOW}`);
console.log(`min gap (L5+): ${minGap}  | violations(gap<=${WINDOW}): ${violations}`);
console.log(`per-concept usage: min ${Math.min(...uc)}, max ${Math.max(...uc)}, avg ${(uc.reduce((a,b)=>a+b,0)/uc.length).toFixed(1)}`);
if (violations) console.log('violations:', violAt.slice(0, 20).join(' '), violations > 20 ? '…' : '');
