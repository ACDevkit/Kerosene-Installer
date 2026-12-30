// Films the app itself for the pictures in docs/. The page in ui runs on its sample data in a hidden browser, inside a
// stage. Time only moves when the film asks for it, so every frame is exact however long it takes to draw.
const http = require('node:http'), fs = require('node:fs'), path = require('node:path'), sharp = require('sharp');
const {chromium} = require('playwright');
const root = path.resolve(__dirname, '..');
const TYPE = {'.html': 'text/html; charset=utf-8', '.css': 'text/css', '.js': 'text/javascript', '.png': 'image/png', '.svg': 'image/svg+xml', '.woff2': 'font/woff2'};

// Runs first in the stage and in the app: a clock that stands still until tick() moves it, for timers, frames and CSS.
const clock = () => {
  let now = 1000, id = 0, seed = 7;
  const timers = new Map(), frames = new Map(), seen = new Map(), RealDate = Date, epoch = RealDate.UTC(2026, 11, 28, 18);
  performance.now = () => now;
  window.Date = class extends RealDate { constructor(...a) { a.length ? super(...a) : super(epoch + now) } static now() { return epoch + now } };
  Math.random = () => { seed = Math.imul(seed ^ seed >>> 15, 2246822507) + 0x9e3779b9 | 0; return ((seed ^ seed >>> 13) >>> 0) / 4294967296 };
  window.setTimeout = (f, ms = 0, ...a) => (timers.set(++id, {at: now + ms, f: () => f(...a)}), id);
  window.setInterval = (f, ms, ...a) => (timers.set(++id, {at: now + ms, every: ms, f: () => f(...a)}), id);
  window.clearTimeout = window.clearInterval = n => timers.delete(n);
  window.requestAnimationFrame = f => (frames.set(++id, f), id);
  window.cancelAnimationFrame = n => frames.delete(n);
  document.hasFocus = () => true;
  // The graphics card's own drawing, also where the browser has to work it out itself.
  const get = HTMLCanvasElement.prototype.getContext;
  HTMLCanvasElement.prototype.getContext = function(kind, o) { return get.call(this, kind, kind === 'webgl2' ? {...o, failIfMajorPerformanceCaveat: false, preserveDrawingBuffer: true} : o) };
  window.tick = ms => {
    now += ms;
    for (const [n, t] of [...timers]) if (t.at <= now && timers.has(n)) { t.every ? t.at += t.every : timers.delete(n); t.f() }
    const l = [...frames.values()]; frames.clear(); for (const f of l) f(now);
    document.body && document.body.offsetWidth;
    for (const a of document.getAnimations()) {
      if (!seen.has(a)) { seen.set(a, now); a.pause() }
      const end = a.effect.getComputedTiming().endTime, t = now - seen.get(a);
      if (t >= end) { seen.delete(a); a.finish() } else a.currentTime = t
    }
  }
};

// What both stages share: the fonts, the fire behind everything, the app's window in space, the pointer and the shutter.
const shared = `<!doctype html><meta charset="utf-8"><style>
@font-face{font-family:KDisplay;font-weight:800;src:url(display-800.woff2)}@font-face{font-family:KSans;font-weight:400;src:url(sans-400.woff2)}@font-face{font-family:KSans;font-weight:600;src:url(sans-600.woff2)}@font-face{font-family:KWide;font-weight:700;src:url(sans-wide-700.woff2)}@font-face{font-family:KMono;font-weight:400;src:url(mono-400.woff2)}
*{box-sizing:border-box;margin:0}body{width:1280px;height:640px;overflow:hidden;background:#0d0918;color:#f3eff8;font:400 20px/28px KSans;position:relative}
#fire,#shut,#shards{position:absolute;inset:0;width:1280px;height:640px;display:block}#fire[hidden]{visibility:hidden}#shut,#shards,#cursor{pointer-events:none}#shut{z-index:9}#shards{z-index:6}
#app{position:absolute;left:0;top:0;border:0;transform-origin:0 0;background:#0d0918;z-index:4}
#cursor{position:absolute;left:0;top:0;width:30px;z-index:8;opacity:0;filter:drop-shadow(0 3px 4px #000b)}
h1,h2{font-family:KDisplay;font-weight:800;text-transform:uppercase}
</style><canvas id="fire"></canvas>`;
const tools = `<canvas id="shards" width="1280" height="640"></canvas><canvas id="shut" width="2560" height="1280"></canvas>
<svg id="cursor" viewBox="0 0 24 30"><path d="M2 2v21l5.500-5 3.700 8.500 3.800-1.700-3.700-8.300H19z" fill="#fff" stroke="#160f20" stroke-width="1.600" stroke-linejoin="round"/></svg>
<script>
const $=q=>document.querySelector(q),S={game:null},kept={},keep=()=>{},opt=()=>0;
const mix=(a,b,t)=>a+(b-a)*t,span=(t,a,b)=>Math.min(1,Math.max(0,(t-a)/(b-a))),inout=x=>x<.5?4*x*x*x:1-Math.pow(-2*x+2,3)/2,out=x=>1-Math.pow(1-x,3),back=x=>1+2.2*Math.pow(x-1,3)+1.2*Math.pow(x-1,2);
// A value that goes through [time, value] points.
const along=(t,l,e=inout)=>{let i=0;while(i<l.length-1&&l[i+1][0]<=t)i++;const a=l[i],b=l[i+1];return b?Array.isArray(a[1])?a[1].map((v,k)=>mix(v,b[1][k],e(span(t,a[0],b[0])))):mix(a[1],b[1],e(span(t,a[0],b[0]))):a[1]};
// The app's window: x, y of its middle, scale, turn sideways, turn up, roll.
let M=new DOMMatrix;const app=()=>$('#app');
function pose([x,y,s,ry,rx,rz]){const w=app().offsetWidth,h=app().offsetHeight,p=new DOMMatrix;p.m34=-1/1900;M=new DOMMatrix().translate(x,y).multiply(p).rotate(rx,ry,rz).scale(s).translate(-w/2,-h/2);app().style.transform=M.toString()}
function put(x,y){const p=M.transformPoint(new DOMPoint(x,y));return[p.x/p.w,p.y/p.w]}
// Where something in the app is on the stage.
function spot(q,fx=.5,fy=.5){const e=[...app().contentDocument.querySelectorAll(q)].find(e=>e.getBoundingClientRect().width);if(!e)throw new Error('Not there: '+q);const r=e.getBoundingClientRect();return put(r.left+r.width*fx,r.top+r.height*fy)}
const cursor=(x,y,o,press)=>{const c=$('#cursor');c.style.opacity=o;c.style.transform='translate('+(x-3)+'px,'+(y-3)+'px) scale('+(1-.16*press)+')'};
// A sheet of flat triangles, as the fire's: used to cover the stage where the film starts again, and to break things.
const HEAT=[[30,17,48],[82,14,68],[190,8,110],[255,31,90],[255,90,31],[255,164,62]];
const colour=v=>{v=Math.min(.999,Math.max(0,v))*5;const i=v|0,k=v-i;return 'rgb('+HEAT[i].map((a,n)=>Math.round(mix(a,HEAT[i+1][n],k)))+')'};
function mesh(w,h,g,seed){let s=seed;const R=()=>(s=Math.imul(s^s>>>15,2246822507)+0x9e3779b9|0,((s^s>>>13)>>>0)/4294967296),nx=Math.ceil(w/g)+1,ny=Math.ceil(h/g)+1,p=[],l=[];
 for(let y=0;y<=ny;y++)for(let x=0;x<=nx;x++)p.push([Math.min(w,Math.max(0,(x-.5+(x&&x<nx?(R()-.5)*.6:0))*g)),Math.min(h,Math.max(0,(y-.5+(y&&y<ny?(R()-.5)*.6:0))*g))]);
 for(let y=0;y<ny;y++)for(let x=0;x<nx;x++){const a=p[y*(nx+1)+x],b=p[y*(nx+1)+x+1],c=p[(y+1)*(nx+1)+x],e=p[(y+1)*(nx+1)+x+1];for(const t of R()<.5?[[a,b,c],[b,e,c]]:[[a,b,e],[a,e,c]])l.push({t,x:(t[0][0]+t[1][0]+t[2][0])/3,y:(t[0][1]+t[1][1]+t[2][1])/3,r:R(),q:R(),a:R()*3.14})}return l}
const SHUT=mesh(1280,640,92,5);
// 0 is open, 1 is shut. It closes and opens along the cut's own 45 degrees.
function shut(v,opening){const c=$('#shut').getContext('2d');c.setTransform(2,0,0,2,0,0);c.clearRect(0,0,1280,640);if(v<=0)return;
 for(const o of SHUT){const d=(o.x+(640-o.y))/1920,k=out(span(v,(opening?1-d:d)*.62,(opening?1-d:d)*.62+.38));if(!k)continue;c.beginPath();for(const [x,y] of o.t)c.lineTo(o.x+(x-o.x)*k*1.03,o.y+(y-o.y)*k*1.03);c.closePath();c.fillStyle=colour(.05+.3*o.r+(1-span(v,.55,1))*.55);c.fill()}}
</script><script src="flame.js"></script>`;

// Small pictures for the sample mods, made of the same triangles. Only colours: nothing from any game.
function thumb(seed, colours) {
  let s = seed; const R = () => (s = Math.imul(s ^ s >>> 15, 2246822507) + 0x9e3779b9 | 0, ((s ^ s >>> 13) >>> 0) / 4294967296), p = [], out = [];
  for (let y = 0; y <= 5; y++) for (let x = 0; x <= 8; x++) p.push([(x - .5 + (R() - .5) * .7) * 46, (y - .5 + (R() - .5) * .7) * 46]);
  const rgb = c => [1, 3, 5].map(i => parseInt(c.substr(i, 2), 16));
  for (let y = 0; y < 5; y++) for (let x = 0; x < 8; x++) for (const t of [[0, 1, 9], [1, 10, 9]]) {
    const q = t.map(n => p[y * 9 + x + n]), v = Math.min(.999, Math.max(0, (x / 8 + (1 - y / 5)) / 2 + (R() - .5) * .45)) * (colours.length - 1), i = v | 0, a = rgb(colours[i]), b = rgb(colours[i + 1]);
    const f = `rgb(${a.map((c, k) => Math.round(c + (b[k] - c) * (v - i)))})`; out.push(`<path d="M${q.map(z => z.map(n => n.toFixed(1)).join(' ')).join('L')}z" fill="${f}" stroke="${f}"/>`)
  }
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 320 180">${out.join('')}</svg>`
}
const THUMBS = {stunt: ['#150f22', '#3a2d58', '#ff5a1f', '#ffa43e'], camkit: ['#0d0918', '#2a2040', '#8c83a0', '#f3eff8'], lights: ['#10231f', '#2c6b5b', '#6fe3bf', '#ffb547'], photo: ['#150f22', '#520e44', '#e0007f', '#ff7d8f'],
                radio: ['#0d0918', '#520e44', '#ff1f5a', '#ffa43e'], glass: ['#081020', '#123a6b', '#2f8fe0', '#bfe6ff'], fog: ['#20222b', '#4a5060', '#9aa3b5', '#ffd9a0'], neon: ['#2b0a3d', '#e0007f', '#ff7ac8', '#2fe0d0']};

// html: the stage, with APP where the window goes. query: which sample data. frame: sets the scene for a second, before it's drawn.
module.exports = {root, sharp, shared, tools, async film({html, query, size, seconds, fps, frame, view = [1280, 640], scale = 1.25}, use) {
  const server = http.createServer((q, r) => {
    const n = path.basename(q.url.split('?')[0]) || 'stage.html';
    if (n === 'stage.html') { r.writeHead(200, {'Content-Type': TYPE['.html']}); return r.end(html.replace('APP', `<iframe id="app" width="${size[0]}" height="${size[1]}" src="index.html${query}"></iframe>`)) }
    if (n.startsWith('thumb-')) { const k = n.slice(6, -4); r.writeHead(200, {'Content-Type': TYPE['.svg']}); return r.end(thumb(k.length * 31 + k.charCodeAt(0), THUMBS[k])) }
    const f = ['ui', 'fonts', 'art', 'tools'].map(d => path.join(root, d, n)).find(x => fs.existsSync(x));
    if (!f) { r.writeHead(404); return r.end() }
    r.writeHead(200, {'Content-Type': TYPE[path.extname(f)] || 'text/plain'}); fs.createReadStream(f).pipe(r)
  });
  await new Promise(r => server.listen(0, '127.0.0.1', r));
  const browser = await chromium.launch({channel: 'msedge', headless: true, args: ['--enable-unsafe-swiftshader']});
  try {
    const context = await browser.newContext({viewport: {width: view[0], height: view[1]}, deviceScaleFactor: scale}), page = await context.newPage();
    page.on('pageerror', e => { console.error('In the page:', e.message); process.exitCode = 1 });
    await context.addInitScript(clock); await context.addInitScript(() => { localStorage.kerosene = JSON.stringify({licence: 1, size: 0}) });
    await page.goto('http://127.0.0.1:' + server.address().port + '/'); await page.evaluate(() => document.fonts.ready);
    const app = page.frames().find(f => f.url().includes('index.html')), cdp = await context.newCDPSession(page);
    const tick = async ms => { await app.evaluate(m => tick(m), ms); await page.evaluate(m => tick(m), ms) };
    for (let i = 0; i < 90; i++) await tick(20);   // the search is over and the fire burns
    await app.evaluate(() => { document.fonts.ready; ask('catalog').then(l => { S.catalog = l; for (const i of l) i.thumb = 'thumb-' + i.id + '.svg' }) });
    for (let i = 0; i < 20; i++) await tick(20);
    const shot = async () => Buffer.from((await cdp.send('Page.captureScreenshot', {format: 'png', optimizeForSpeed: true})).data, 'base64');
    const n = Math.round(seconds * fps), sub = Math.max(1, Math.round(60 / fps));
    for (let i = 0; i < n; i++) {
      const t = i / fps; await frame({t, page, app, shot, mouse: page.mouse}); for (let k = 0; k < sub; k++) await tick(1000 / fps / sub);
      await use(t, i, shot)
    }
  } finally { await browser.close(); server.close() }
}, async webp(frames, fps, file, quality) {
  // Every frame is whole. Stored as changes to the one before, dark parts keep ghosts of what was there.
  const list = [], size = await sharp(frames[0]).metadata(), u = (v, n) => { const b = Buffer.alloc(n); b.writeUIntLE(v, 0, n); return b };
  const chunk = (name, ...data) => { const d = Buffer.concat(data); return Buffer.concat([Buffer.from(name), u(d.length, 4), d, Buffer.alloc(d.length & 1)]) };
  const box = [u(size.width - 1, 3), u(size.height - 1, 3)], wait = u(Math.round(1000 / fps), 3);
  for (let i = 0; i < frames.length; i += 8)
    list.push(...await Promise.all(frames.slice(i, i + 8).map(f => sharp(f).removeAlpha().webp({quality, effort: 6, preset: 'drawing'}).toBuffer())));
  // A still file is a RIFF header of 12 bytes and its picture. That picture goes in a frame as it is.
  const body = Buffer.concat([Buffer.from('WEBP'), chunk('VP8X', Buffer.from([2, 0, 0, 0]), ...box), chunk('ANIM', Buffer.from([24, 9, 13, 255]), u(0, 2)),
                              ...list.map(f => chunk('ANMF', u(0, 6), ...box, wait, Buffer.from([2]), f.subarray(12)))]);
  fs.writeFileSync(file, Buffer.concat([Buffer.from('RIFF'), u(body.length, 4), body]));
  console.log(path.basename(file), frames.length + ' frames, ' + Math.round(fs.statSync(file).size / 1024) + ' KB')
}};
