// 下载 concepts.json 里用到的 emoji 的 OpenMoji 彩色 PNG 到 Unity Resources。
// OpenMoji 文件名 = 各码点大写十六进制用 '-' 连接，丢弃 FE0F/200D。
import fs from 'fs';
import path from 'path';
import { fileURLToPath } from 'url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const DATA = path.resolve(__dirname, '../EmojiFlow/Assets/EmojiFlow/Data');
const OUT = path.resolve(__dirname, '../EmojiFlow/Assets/EmojiFlow/Resources/Emoji');
fs.mkdirSync(OUT, { recursive: true });

const concepts = JSON.parse(fs.readFileSync(path.join(DATA, 'concepts.json'), 'utf8')).concepts;

// 收集唯一字形
const glyphs = new Set();
for (const c of concepts) { glyphs.add(c.emojiA); glyphs.add(c.emojiB); }

function codeOf(glyph) {
  const cps = [...glyph].map(ch => ch.codePointAt(0))
    .filter(cp => cp !== 0xFE0F && cp !== 0x200D);
  return cps.map(cp => cp.toString(16).toUpperCase()).join('-');
}

const map = {};       // glyph -> code
for (const g of glyphs) map[g] = codeOf(g);

const base = 'https://raw.githubusercontent.com/hfg-gmuend/openmoji/master/color/72x72';
const fails = [];
let ok = 0;

for (const [glyph, code] of Object.entries(map)) {
  const dest = path.join(OUT, `${code}.png`);
  if (fs.existsSync(dest) && fs.statSync(dest).size > 0) { ok++; continue; }
  const url = `${base}/${code}.png`;
  try {
    const res = await fetch(url);
    if (!res.ok) { fails.push({ glyph, code, status: res.status }); continue; }
    const buf = Buffer.from(await res.arrayBuffer());
    if (buf.length < 100) { fails.push({ glyph, code, status: 'empty' }); continue; }
    fs.writeFileSync(dest, buf);
    ok++;
  } catch (e) {
    fails.push({ glyph, code, status: e.message });
  }
}

fs.writeFileSync(path.join(DATA, 'emoji-map.json'), JSON.stringify(map, null, 1), 'utf8');

console.log(`字形总数: ${glyphs.size}, 成功: ${ok}, 失败: ${fails.length}`);
if (fails.length) console.log('失败项:', fails);
console.log('输出目录:', OUT);
