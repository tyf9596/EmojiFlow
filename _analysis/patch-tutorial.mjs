// 引导改版（对照设计 B1/B2/B3）：两关引导 + 第三关进入正常游玩。
// L1 1×3「只连接」(requireCoverage=false)；L2 2×2「填满四格」；L3 4×4 真实关（无引导）。
// L1/L2 带 hint 路径（手指 + 虚线动画提示正确路线）。均已验证可解。
import fs from 'node:fs';

const p = 'EmojiFlow/Assets/EmojiFlow/Data/levels.json';
const data = JSON.parse(fs.readFileSync(p, 'utf8'));

const pair = (conceptId, a, b, hex, c1, r1, c2, r2) => ({
  conceptId, emojiA: a, emojiB: b, colorHex: hex,
  pos1: { col: c1, row: r1 }, pos2: { col: c2, row: r2 },
});
const co = (c, r) => ({ col: c, row: r });

// L1 · Connect — 1×3 一行，连通即过：🐝→🍯
const L1 = {
  level: 1, cols: 3, rows: 1, maxMoves: 99,
  pairs: [pair(2, '🐝', '🍯', '#E3A93C', 0, 0, 2, 0)],
  walls: [], required: [], requireCoverage: false,
  hint: [co(0, 0), co(1, 0), co(2, 0)],
};

// L2 · Fill — 2×2 只有蜂/蜜，必须蛇形铺满 4 格：🐝(0,0)→🍯(1,0)，绕下方
const L2 = {
  level: 2, cols: 2, rows: 2, maxMoves: 99,
  pairs: [pair(2, '🐝', '🍯', '#E3A93C', 0, 0, 1, 0)],
  walls: [], required: [], requireCoverage: true,
  hint: [co(0, 0), co(0, 1), co(1, 1), co(1, 0)],
};

// L3 · 第一关真实关 — 4×4 三对（无引导，正常步数+道具）：
//   A 🐝→🍯(顶行) / B 🐶→🦴(第2行) / C 🔑→🔒(下两行蛇形)。已验证全覆盖可解。
const L3 = {
  level: 3, cols: 4, rows: 4, maxMoves: 8,
  pairs: [
    pair(2, '🐝', '🍯', '#E3A93C', 0, 0, 3, 0),
    pair(1, '🐶', '🦴', '#8FAE6E', 0, 1, 3, 1),
    pair(10, '🔑', '🔒', '#7C9EC9', 0, 2, 0, 3),
  ],
  walls: [], required: [], requireCoverage: true,
};

data.levels[0] = L1;
data.levels[1] = L2;
data.levels[2] = L3;

fs.writeFileSync(p, JSON.stringify(data, null, 1), 'utf8');
console.log('patched first 3 levels:');
for (let i = 0; i < 3; i++) {
  const l = data.levels[i];
  console.log(`  L${l.level}: ${l.cols}x${l.rows} reqCover=${l.requireCoverage} hint=${(l.hint || []).length} pairs=` +
    l.pairs.map(pr => `${pr.emojiA}${pr.emojiB}`).join(','));
}
console.log('total levels:', data.levels.length);
