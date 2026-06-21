import levels from '../_reference-wechat/js/classicLevels.js';

let reuseLevels = [];
for (let i = 0; i < levels.length; i++) {
  const lvl = levels[i];
  const colors = lvl.eyes.map(e => e.color);
  const distinct = new Set(colors);
  if (colors.length > distinct.size) {
    reuseLevels.push({ idx: i, level: lvl.level, pairs: colors.length, distinct: distinct.size });
  }
}
console.log('levels reusing colors:', reuseLevels.length);
console.log(reuseLevels);

// required-color analysis
console.log('\n=== required levels ===');
for (let i = 0; i < levels.length; i++) {
  const lvl = levels[i];
  if (!lvl.required || !lvl.required.length) continue;
  const colorCount = {};
  for (const e of lvl.eyes) colorCount[e.color] = (colorCount[e.color] || 0) + 1;
  const reqInfo = lvl.required.map(r => ({ color: r.color, pairsWithColor: colorCount[r.color] || 0 }));
  const anyAmbiguous = reqInfo.some(r => r.pairsWithColor !== 1);
  console.log(`L${lvl.level} (idx ${i}): requiredCount=${lvl.required.length} ambiguous=${anyAmbiguous}`, reqInfo);
}
