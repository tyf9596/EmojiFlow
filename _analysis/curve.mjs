import levels from '../_reference-wechat/js/classicLevels.js';

// 逐关复杂度维度
const rows = levels.map((l, i) => ({
  idx: i, lvl: l.level,
  size: `${l.gridSize.cols}x${l.gridSize.rows}`,
  cells: l.gridSize.cols * l.gridSize.rows,
  pairs: l.eyes.length,
  moves: l.maxMoves,
  walls: (l.walls || []).length,
  req: (l.required || []).length,
}));

// 每 10 关一段的概览
console.log('=== 每 10 关概览（cells/pairs/moves 均值，含墙/必经的关数）===');
for (let s = 0; s < levels.length; s += 10) {
  const seg = rows.slice(s, s + 10);
  const avg = k => (seg.reduce((a, r) => a + r[k], 0) / seg.length).toFixed(1);
  const sizes = [...new Set(seg.map(r => r.size))].join(',');
  const wallLvls = seg.filter(r => r.walls > 0).length;
  const reqLvls = seg.filter(r => r.req > 0).length;
  console.log(`L${s + 1}-${Math.min(s + 10, levels.length)}: cells~${avg('cells')} pairs~${avg('pairs')} moves~${avg('moves')} sizes={${sizes}} 墙关=${wallLvls} 必经关=${reqLvls}`);
}

// 关键引入点
const firstSize = {};
rows.forEach(r => { if (!(r.size in firstSize)) firstSize[r.size] = r.lvl; });
console.log('\n=== 各网格尺寸首次出现 ===');
console.log(firstSize);
console.log('\n首个含墙关:', rows.find(r => r.walls > 0)?.lvl);
console.log('首个含必经格关:', rows.find(r => r.req > 0)?.lvl);

// pairs 是否单调（检查难度回落点）
console.log('\n=== pairs 序列（每关）===');
console.log(rows.map(r => r.pairs).join(' '));
console.log('\n=== moves/pairs 比（步数余量，越大越宽松）抽样 ===');
[0, 9, 19, 39, 59, 79, 99, 119, 134].forEach(i => {
  const r = rows[i];
  console.log(`L${r.lvl}: ${r.size} ${r.pairs}对 ${r.moves}步 比=${(r.moves / r.pairs).toFixed(1)}`);
});
