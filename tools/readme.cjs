// The pictures of the README and the guide, in docs/: the header, its still version, the one for link previews, the buttons,
// one of each page, and adding a game mod step by step.
// The app in it is the real one, on its sample data: see film.cjs, and docs/DEVELOPING.md.
//   node tools/readme.cjs            everything
//   node tools/readme.cjs pages      only the guide's pages
//   node tools/readme.cjs game       only the steps of adding a game mod
//   node tools/readme.cjs 0 2 5      only these seconds of the header, as dist/film/readme-<second>.png, to look at
const {film, webp, shared, tools, sharp, root} = require('./film.cjs'), fs = require('node:fs'), path = require('node:path'), {chromium} = require('playwright');
const docs = path.join(root, 'docs'), out = path.join(root, 'dist/film');
const data = (file, type) => 'data:' + type + ';base64,' + fs.readFileSync(path.join(root, file)).toString('base64');

// What's said on the left, from which second, with its row below.
const SAY = [[0, 'Always<br>up to date', 'Update Kerosene', 'down'], [4.95, 'Play from<br>one app', 'Start your game', 'play'], [7.35, 'Mods in a<br>few clicks', 'Add addons and themes', 'mods'], [9.95, 'Your saves,<br>backed up', 'Back up your progress', 'saves']];
const END = 12.6, FPS = 1000 / 60, STILL = 4.5;
const html = shared + `<style>
#dark{position:absolute;inset:0;background:linear-gradient(90deg,#0d0918 8%,#0d0918d9 34%,#0d091800 62%)}
#logo{position:absolute;left:52px;top:42px;width:250px}
.say{position:absolute;left:54px;top:150px;width:520px}.say h1{font-size:96px;line-height:.9;opacity:0;position:absolute;clip-path:inset(0 -20px)}.say h1 span{display:block}
#rows{position:absolute;left:0;bottom:44px;width:440px}.r{height:52px;padding-left:56px;display:flex;align-items:center;gap:16px;font:700 19px KWide;color:#ada4be;position:relative}
.r svg{width:23px;height:23px;fill:none;stroke:currentColor;stroke-width:2;stroke-linecap:round;stroke-linejoin:round;position:relative}.r span{position:relative}
.r i{position:absolute;inset:0;background:linear-gradient(90deg,#ff1f5a40,#ff1f5a00);opacity:0}.r i::before{content:"";position:absolute;inset:0 auto 0 0;width:5px;background:#ff1f5a}
#app{outline:1px solid #ffffff2e}
</style><div id="dark"></div><img id="logo" src="logo.png"><div class="say hero">${SAY.map(s => `<h1>${s[1].split('<br>').map(l => `<span>${l}</span>`).join('')}</h1>`).join('')}</div>
<div id="rows">${SAY.map(s => `<div class="r"><i></i><svg viewBox="0 0 24 24" data-i="${s[3]}"></svg><span>${s[2]}</span></div>`).join('')}</div>APP` + tools + `<script>
const SAY=${JSON.stringify(SAY)},END=${END};
// How the window stands: x, y, scale, turn, tilt, roll. It never quite stands still.
const POSE=[[0,[880,322,.76,-9,3,.4]],[1.2,[880,322,.76,-9,3,.4]],[2.4,[868,318,.8,-3,1,0]],[4.7,[868,318,.8,-3,1,0]],[5.5,[876,320,.79,7,2,-.5]],[7.1,[876,320,.79,7,2,-.5]],[7.9,[866,318,.8,-5,-2,.3]],[9.7,[866,318,.8,-5,-2,.3]],[10.5,[876,320,.78,5,3,-.3]],[END,[876,320,.78,6,3,-.3]]];
function draw(t){
 const p=along(t,POSE).slice();p[1]+=Math.sin(t/END*6.2832*2)*4;p[3]+=Math.sin(t/END*6.2832*3)*.8;pose(p);
 SAY.forEach((s,i)=>{const from=s[0],to=(SAY[i+1]||[END+9])[0],a=i?span(t,from+.15,from+.6):1,b=span(t,to-.12,to+.16),h=document.querySelectorAll('.say h1')[i];h.style.opacity=a>0&&b<1?1:0;
  [...h.children].forEach((l,k)=>{const u=out(span(a,k*.2,.7+k*.3));l.style.transform='translateX('+((1-u)*-70+b*b*60)+'px)';l.style.opacity=u*(1-b)});
  const on=a*(1-span(t,to,to+.2)),r=document.querySelectorAll('.r')[i];r.querySelector('i').style.opacity=on;r.style.color=on>.5?'#f3eff8':'#ada4be'});
 const s=t<.7?1-span(t,0,.7):span(t,END-.75,END-.05);shut(s,t<1)}
flame.start(0,false);
</script>`;

// What the pointer does: when it gets there, where to, whether it presses. Only the app's own buttons.
const SLAB = '#slab', NAV = a => `#rail [data-a="${a}"]`;
const MOVES = [[1.5, SLAB, 1], [2.35, SLAB, 1], [5.4, SLAB, 1], [7.7, NAV('mods'), 1], [8.35, '.tabs [data-a="1"]', 1], [9.1, '.cw:nth-child(2) .card', 0], [9.6, '.cw:nth-child(1) .card', 0], [10.3, NAV('saves'), 1], [11.1, '[data-do="savecopy"]', 1]];
let from = [1120, 700], move = 0, start = .75, to = null, last = 0;
const frame = async ({t, page, app, mouse}) => {
  if (t === 0) await page.evaluate(() => { for (const s of document.querySelectorAll('[data-i]')) s.innerHTML = app().contentWindow.eval('ICONS')[s.dataset.i] });
  if (t >= 7.15 && last < 7.15) await app.evaluate(() => { ask('leave').then(() => $('#toast').classList.remove('on')); go('home') });
  // The fire behind the window does what the one in it does.
  const level = await app.evaluate(() => flame.level); await page.evaluate(([t, l]) => { flame.level = Math.max(l, .1); draw(t) }, [t, level]);
  const m = MOVES[move]; let at = from, press = 0;
  if (m) {
    if (t >= start) {
      try { to = await page.evaluate(q => spot(q, .55, .55), m[1]) } catch (e) { if (!to) throw e }
      const k = Math.min(1, (t - start) / (m[0] - start)), e = k < .5 ? 4 * k * k * k : 1 - Math.pow(-2 * k + 2, 3) / 2;
      at = [from[0] + (to[0] - from[0]) * e, from[1] + (to[1] - from[1]) * e - Math.sin(k * Math.PI) * 18]; press = k >= 1 ? 1 : 0;
      await mouse.move(at[0], at[1]);
      if (k >= 1) { if (m[2]) { await mouse.down(); await page.evaluate(([x, y]) => flame.hit(x, y, 1), at); await mouse.up() } from = at; to = null; move++; start = Math.max(t + .18, (MOVES[move] || [99])[0] - .75) }
    }
  }
  await page.evaluate(([x, y, o, p]) => cursor(x, y, o, p), [...at, Math.min(1, Math.max(0, (t - .75) / .2)), press]); last = t
};

const font = file => data('fonts/' + file + '.woff2', 'font/woff2');
const fonts = [['Kerosene Display', 800, 'display-800'], ['Kerosene Sans', 400, 'sans-400'], ['Kerosene Sans', 600, 'sans-600'],
               ['Kerosene Sans Wide', 700, 'sans-wide-700'], ['Kerosene Mono', 400, 'mono-400']]
    .map(([name, weight, file]) => `@font-face{font-family:"${name}";font-weight:${weight};src:url(${font(file)})}`).join('');


async function buttons() {
  const browser = await chromium.launch({channel: 'msedge', headless: true});
  try {
    const page = await browser.newPage({deviceScaleFactor: 2});
    // The buttons under it: filled, so they read the same on GitHub's light and dark pages.
    for (const [file, text, main] of [['download', 'Download', true], ['website', 'kerosene.gg'], ['discord', 'Discord'], ['fluxer', 'Fluxer'], ['kerosene', 'Kerosene']]) {
      await page.setContent(`<!doctype html><style>${fonts}*{margin:0}body{background:transparent}b{display:inline-block;font:700 17px/48px "Kerosene Sans Wide";padding:0 24px;color:${main ? '#160f20' : '#fbf9fd'};background:${main ? 'linear-gradient(100deg,#ff5a1f,#ff1f5a 50%,#e0007f)' : '#1e1630'}}</style><b>${text}</b>`);
      await page.evaluate(() => document.fonts.ready);
      await page.locator('b').screenshot({path: path.join(docs, 'button-' + file + '.png'), omitBackground: true})
    }
  } finally {
    await browser.close()
  }
}

// One picture of each page for the guide, a moment after it opens.
async function pages() {
  const LIST = [['preview', 'home'], ['guide-emulators', 'emus'], ['guide-options', 'emu:0'], ['guide-play', 'play'], ['guide-mods', 'mods'], ['guide-saves', 'saves'], ['guide-settings', 'set']];
  const only = '<!doctype html><style>body{margin:0;overflow:hidden}iframe{display:block;border:0}</style>APP<script>window.tick=(old=>m=>old(m))(tick)</script>';
  let n = -1;
  await film({html: only, query: '', size: [1104, 712], view: [1104, 712], seconds: LIST.length * 1.5, fps: 20, frame: async ({t, app}) => {
    const i = Math.floor(t / 1.5); if (i !== n) { n = i; await app.evaluate(p => { S.tab = p === 'mods' ? 1 : 0; go(p) }, LIST[i][1]) }
  }}, async (t, i, shot) => { if (i % 30 === 29) await sharp(await shot()).webp({quality: 88}).toFile(path.join(docs, LIST[n][0] + '.webp')) })
}

// Adding a game mod, a picture for each step of docs/GAME-MODS.md. What to do for it, and the time it takes.
async function gameMods() {
  const LIST = [['guide-game-mods', () => { go('mods'); setTimeout(() => { for (const h of view.querySelectorAll('h2')) if (h.textContent === 'Game mods') view.scrollTop += h.getBoundingClientRect().top - 60 }, 1000) }],
                ['guide-game-review', () => dropped([{name: 'Game mod.zip'}])], ['guide-game-run', () => { window.hold = true; run() }], ['guide-game-done', () => { window.goon = true }]];
  const only = '<!doctype html><style>body{margin:0;overflow:hidden}iframe{display:block;border:0}</style>APP<script>window.tick=(old=>m=>old(m))(tick)</script>';
  let n = -1;
  await film({html: only, query: '?listed', size: [1104, 712], view: [1104, 712], seconds: LIST.length * 2, fps: 20, frame: async ({t, app}) => {
    const i = Math.floor(t / 2); if (i !== n) { n = i; await app.evaluate(LIST[i][1]) }
  }}, async (t, i, shot) => { if (i % 40 === 39) await sharp(await shot()).webp({quality: 88}).toFile(path.join(docs, LIST[n][0] + '.webp')) })
}

(async () => {
  if (process.argv[2] === 'pages') return pages();
  if (process.argv[2] === 'game') return gameMods();
  fs.mkdirSync(out, {recursive: true});
  const only = process.argv.slice(2).map(Number), frames = [], set = {html, query: '', size: [940, 620], seconds: only.length ? Math.max(...only) + 1 / FPS : END, fps: FPS, frame};
  await film(set, async (t, i, shot) => {
    if (only.length) { if (only.some(s => Math.abs(s - t) < .5 / FPS)) fs.writeFileSync(path.join(out, 'readme-' + t.toFixed(2) + '.png'), await shot()); return }
    const png = await shot(); frames.push(png);
    if (Math.abs(t - STILL) < .5 / FPS) { await sharp(png).webp({quality: 90}).toFile(path.join(docs, 'header-still.webp')); await sharp(png).resize(1280).png({palette: true, quality: 95}).toFile(path.join(docs, 'social.png')) }
  });
  if (only.length) return;
  await webp(frames, FPS, path.join(docs, 'header.webp'), 28);
  await pages();
  await gameMods();
  await buttons()
})().catch(e => {
  console.error(e);
  process.exitCode = 1
});
