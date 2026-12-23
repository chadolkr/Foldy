// 설명서 "여러 도구를 Foldy 하나로" 그림을 5개 언어로 만든다. 쓰는 법과 로고 라이선스는 README.md.
import { readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, extname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const { chromium } = createRequire(import.meta.url)('playwright');
const here = dirname(fileURLToPath(import.meta.url));
const root = join(here, '..', '..');
const { tools, text } = JSON.parse(readFileSync(join(here, 'one-app.json'), 'utf8'));

const mime = { '.svg': 'image/svg+xml', '.png': 'image/png', '.otf': 'font/otf' };
const dataUrl = (path) => `data:${mime[extname(path)]};base64,${readFileSync(path).toString('base64')}`;
const font = (weight, file) =>
  `@font-face{font-family:Pretendard;font-weight:${weight};src:url(${dataUrl(join(root, 'assets/fonts', file))})}`;
const cjkCss = process.env.CJK_FONT_CSS ? readFileSync(process.env.CJK_FONT_CSS, 'utf8') : '';

// 로고를 쓸 수 없는 도구는 우리가 그린 기능 그림으로 보여 준다
const glyphs = {
  search: '<circle cx="21" cy="21" r="11"/><path d="M29.5 29.5 39 39"/>',
  lock: '<rect x="11" y="21" width="26" height="19" rx="4"/><path d="M16 21v-5a8 8 0 0 1 16 0v5M24 28v5"/>',
  server: '<rect x="9" y="9" width="30" height="13" rx="3"/><rect x="9" y="26" width="30" height="13" rx="3"/><path d="M16 15.5h.01M16 32.5h.01M24 15.5h8M24 32.5h8"/>',
};
const picture = (t) =>
  t.logo
    ? `<img src="${dataUrl(join(here, 'logos', t.logo))}" alt="">`
    : `<svg viewBox="0 0 48 48" fill="none" stroke="#5b6472" stroke-width="3.4" stroke-linecap="round" stroke-linejoin="round">${glyphs[t.glyph]}</svg>`;

const page = (lang, s) => `<!doctype html><html lang="${lang}"><meta charset="utf-8"><style>
${font(500, 'Pretendard-Medium.otf')}${font(700, 'Pretendard-Bold.otf')}${cjkCss}
*{box-sizing:border-box;margin:0}
body{width:800px;background:transparent;font-family:Pretendard,"Noto Sans JP Variable","Noto Sans SC Variable","Yu Gothic UI","Microsoft YaHei UI",sans-serif;font-weight:500;color:#23272f}
html[lang=zh-Hans] body{font-family:Pretendard,"Noto Sans SC Variable","Microsoft YaHei UI",sans-serif}
main{background:#f6f4f1;border-radius:18px;padding:20px 20px 16px;text-align:center}
.grid{display:grid;grid-template-columns:repeat(5,minmax(0,1fr));gap:10px}
.tile{background:#fff;border:1px solid #e4dfd8;border-radius:12px;padding:14px 2px 12px}
.tile img,.tile svg{display:block;width:46px;height:46px;object-fit:contain;margin:0 auto 9px}
.job{font-weight:700;font-size:15px;line-height:1.3;white-space:nowrap}
.name{font-size:13px;color:#5b6472;margin-top:3px;white-space:nowrap}
.down{display:block;margin:9px auto 7px}
.foldy{display:flex;align-items:center;justify-content:center;gap:16px;background:#fff;border:2.5px solid #e8792b;border-radius:14px;padding:13px}
.foldy img{width:54px;height:54px}
.foldy b{font-size:25px}
.note{font-size:13px;color:#5b6472;margin-top:10px}
</style><main>
<div class="grid">${tools.map((t) => `<div class="tile">${picture(t)}<div class="job">${s[t.id]}${t.star ? '*' : ''}</div><div class="name">${t.name}</div></div>`).join('')}</div>
<svg class="down" width="46" height="24" viewBox="0 0 46 24" fill="none" stroke="#e8792b" stroke-width="5" stroke-linecap="round" stroke-linejoin="round"><path d="M6 5 23 19 40 5"/></svg>
<div class="foldy"><img src="${dataUrl(join(root, 'assets/icons/png/foldy-256.png'))}" alt=""><b>${s.title}</b></div>
<div class="note">${s.note}</div>
</main></html>`;

const browser = await chromium.launch();
const tab = await browser.newPage({ viewport: { width: 800, height: 600 }, deviceScaleFactor: 2 });
for (const [lang, s] of Object.entries(text)) {
  await tab.setContent(page(lang, s));
  await tab.evaluate(() => document.fonts.ready);
  const cut = await tab.$$eval('.tile div', (els) => els.filter((e) => e.scrollWidth > e.clientWidth).map((e) => e.textContent));
  if (cut.length) throw new Error(`${lang}: 칸을 넘는 글 ${cut.join(', ')}`);
  await tab.locator('main').screenshot({ path: join(root, 'assets/help', s.out), omitBackground: true });
  console.log(s.out);
}
await browser.close();
