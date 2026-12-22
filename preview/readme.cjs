// The README's pictures, in docs/: the header, its still version and the buttons. Run Build.ps1 -Test first, then
// "dist\\InstallerTests.exe --pictures" for the app's own pages, then this. See docs/DEVELOPING.md.
//   node preview/readme.cjs            everything
//   node preview/readme.cjs 0 2 5      only these seconds of the header, as dist/readme-<second>.png, to look at
const {chromium} = require('playwright'), fs = require('node:fs'), path = require('node:path'), sharp = require('sharp');
const root = path.resolve(__dirname, '..'), dist = path.join(root, 'dist'), docs = path.join(root, 'docs');
const data = (file, type) => 'data:' + type + ';base64,' + fs.readFileSync(path.join(root, file)).toString('base64');
const png = file => data(file, 'image/png'), font = file => data('fonts/' + file + '.woff2', 'font/woff2');
const installs = [...Array(11).keys()].map(n => 'install-' + String(n).padStart(2, '0'));
const pages = ['home', ...installs, 'done'];

const fonts = [['Kerosene Display', 800, 'display-800'], ['Kerosene Sans', 400, 'sans-400'], ['Kerosene Sans', 600, 'sans-600'],
               ['Kerosene Sans Wide', 700, 'sans-wide-700'], ['Kerosene Mono', 400, 'mono-400']]
    .map(([name, weight, file]) => `@font-face{font-family:"${name}";font-weight:${weight};src:url(${font(file)})}`).join('');

const wall = [['main', 'car', 'favorites'], ['search', 'sports', 'duke']].map((column, i) => `<div class="col c${i}">` +
    column.map(n => `<img src="${png('dist/panel-' + n + '.png')}">`).join('') + '</div>').join('');
const steps = [['Pick your emulator', ''], ['Install', ''], ['Press <kbd>F4</kbd> and play', '']];

// The installer's own layout, wider: its rail with the logo, the wall and the steps on the left, its page on the right.
const scene = `<!doctype html><meta charset="utf-8"><style>${fonts}
*{box-sizing:border-box;margin:0}
body{width:1280px;height:640px;overflow:hidden;background:#0d0918;color:#fbf9fd;font:400 19px/28px "Kerosene Sans";position:relative}
.wall{position:absolute;left:700px;top:-150px;width:560px;height:1000px;transform:rotate(-6deg);opacity:.55}
.col{position:absolute;width:250px}.col img{width:100%;display:block;margin-bottom:16px}.c0{left:0;top:-120px}.c1{left:266px;top:20px}
.shade{position:absolute;inset:0;background:linear-gradient(90deg,#0d0918 44%,#0d091800 80%)}
.logo{position:absolute;left:52px;top:44px;width:232px}
.what{position:absolute;left:57px;top:134px;font:700 15px/20px "Kerosene Sans Wide";letter-spacing:1.6px;text-transform:uppercase;color:#fbf9fdcc}
h1{position:absolute;left:56px;top:164px;font:800 88px/80px "Kerosene Display";text-transform:uppercase;width:520px;letter-spacing:-.3px}
.steps{position:absolute;left:0;bottom:56px;width:500px}
.step{height:50px;padding-left:56px;display:flex;align-items:center;position:relative;font-size:21px;color:#ada4be}
.step.now{color:#fbf9fd;font-weight:600}
.step i{position:absolute;inset:0;opacity:0;background:linear-gradient(90deg,#ff1f5a33,#ff1f5a00)}
.step i:before{content:"";position:absolute;left:0;top:0;bottom:0;width:4px;background:#ff1f5a}
.step span{position:relative;display:flex;align-items:center;gap:9px}
.step svg{position:absolute;left:24px;top:16px;opacity:0}
kbd{font:400 17px/22px "Kerosene Mono";border:1.5px solid;border-bottom-width:3px;border-radius:3px;padding:1px 8px}
.app{position:absolute;left:560px;top:52px;width:668px;height:533px;overflow:hidden;isolation:isolate;background:#150f22;outline:1px solid #ffffff24;box-shadow:0 24px 60px #0009}
.app img{position:absolute;left:-255px;top:0;width:923px;opacity:0}
.ring{position:absolute;border:2.5px solid #ff1f5a;border-radius:6px;opacity:0}
.menu{position:absolute;right:28px;top:100px;width:340px;border-bottom:2px solid #ff5aa0;box-shadow:0 20px 80px #000,0 0 0 1px #0008;opacity:0}
.menu img{width:100%;display:block}
.cursor{position:absolute;left:0;top:0;width:26px;opacity:0;filter:drop-shadow(0 3px 5px #000a)}
.line{position:absolute;left:0;right:0;bottom:0;height:5px;background:linear-gradient(100deg,#ff5a1f,#ff1f5a 50%,#e0007f)}
</style><div class="wall">${wall}</div><div class="shade"></div>
<img class="logo" src="${png('art/logo.png')}"><div class="what">Installer / Windows</div><h1>Installed in a few clicks.</h1>
<div class="steps">${steps.map(([t]) => `<div class="step"><i></i><svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="#6fe3bf" stroke-width="3"><path d="m3 13 6 6L21 5"/></svg><span>${t}</span></div>`).join('')}</div>
<div class="app">${pages.map(n => `<img id="${n}" src="${png('dist/picture-' + n + '.png')}">`).join('')}<div class="ring"></div></div>
<div class="menu"><img src="MENU"></div>
<svg class="cursor" viewBox="0 0 24 30"><path d="M2 2v21l5.500-5 3.700 8.500 3.800-1.700-3.700-8.300H19z" fill="#fff" stroke="#160f20" stroke-width="1.600" stroke-linejoin="round"/></svg>
<div class="line"></div>
<script>
const INSTALLS=${JSON.stringify(installs)};
const $=s=>document.querySelector(s),mix=(a,b,t)=>a+(b-a)*t;
const span=(t,a,b)=>Math.min(1,Math.max(0,(t-a)/(b-a))),ease=x=>x<.5?4*x*x*x:1-Math.pow(-2*x+2,3)/2,out=x=>1-Math.pow(1-x,3);
// Everything in the scene is a function of the time, so any moment can be drawn on its own.
window.at=t=>{
  const end=span(t,END-.4,END);
  const fade={home:Math.max(1-span(t,2.3,2.5),end),done:Math.min(span(t,4.7,4.9),1)};
  $('#home').style.opacity=t<2.6||end?fade.home:0;
  INSTALLS.forEach((n,i)=>{const from=2.3+i*.22;$('#'+n).style.opacity=t>=from&&t<5?(i?1:span(t,2.3,2.5)):0});
  $('#done').style.opacity=fade.done*(1-end);
  $('#home').style.zIndex=end?3:1;
  // The pointer goes to Install and presses it.
  const go=ease(span(t,.9,1.900)),press=span(t,2.05,2.15)-span(t,2.2,2.35);
  const c=$('.cursor');c.style.opacity=span(t,.7,.95)*(1-span(t,2.6,2.85));
  c.style.transform='translate('+mix(1010,TARGET[0],go)+'px,'+mix(600,TARGET[1],go)+'px) scale('+(1-.14*press)+')';
  const ring=$('.ring'),box=t<4?BUTTON:KEY,glow=t<4?span(t,1.85,2)*(1-span(t,2.3,2.45)):span(t,5.6,5.8)*(1-span(t,6.6,6.9));
  Object.assign(ring.style,{left:box[0]+'px',top:box[1]+'px',width:box[2]+'px',height:box[3]+'px',opacity:glow,zIndex:4});
  // F4: the menu it installed.
  const m=out(span(t,6.1,6.7));$('.menu').style.opacity=m*(1-end);$('.menu').style.transform='translateY('+mix(46,0,m)+'px)';
  const now=end>.5||t<2.3?0:t<4.8?1:2;
  document.querySelectorAll('.step').forEach((s,i)=>{s.classList.toggle('now',i===now);s.querySelector('i').style.opacity=i===now?1:0;s.querySelector('svg').style.opacity=i<now?1:0});
};
const END=10,S=923/970,BUTTON=[0,0,0,0],KEY=[0,0,0,0],TARGET=[0,0];
// Where Install and F4 are in the app's own pages, in its pixels.
const place=(to,x,y,w,h)=>{to[0]=(x-268)*S-3;to[1]=y*S-3;to[2]=w*S+6;to[3]=h*S+6};
</script>`;

const STILL = 8.5, FPS = 25;
(async () => {
  // The main menu, down to its last row. Its version is painted over with the banner beside it, so the picture doesn't age.
  const art = path.join(root, 'art/kerosene-menu-showcase.png');
  const plain = await sharp(art).extract({left: 1092, top: 254, width: 4, height: 46}).resize(230, 46, {fit: 'fill'}).png().toBuffer();
  const shown = await sharp(art).extract({left: 70, top: 68, width: 1278, height: 1867})
                    .composite([{input: plain, left: 1022, top: 186}]).png().toBuffer();
  const menu = await sharp(shown).resize(680).png().toBuffer();
  const browser = await chromium.launch({channel: 'msedge', headless: true});
  try {
    const page = await browser.newPage({viewport: {width: 1280, height: 640}, deviceScaleFactor: 2});
    await page.setContent(scene.replace('MENU', 'data:image/png;base64,' + menu.toString('base64')));
    await page.evaluate(() => {
      place(BUTTON, 798, 0, 92, 32);
      return document.fonts.ready
    });
    const spots = JSON.parse(fs.readFileSync(path.join(dist, 'pictures.json')));
    await page.evaluate(({install, key}) => {
      place(BUTTON, ...install);
      place(KEY, ...key);
      TARGET[0] = 560 + BUTTON[0] + BUTTON[2] * .6;
      TARGET[1] = 52 + BUTTON[1] + BUTTON[3] * .55
    }, spots);
    const shot = async t => {
      await page.evaluate(t => at(t), t);
      return page.screenshot({type: 'png'})
    };
    const only = process.argv.slice(2);
    if (only.length) {
      for (const t of only) fs.writeFileSync(path.join(dist, 'readme-' + t + '.png'), await shot(+t));
      return
    }
    const still = await shot(STILL);
    await sharp(still).webp({quality: 90}).toFile(path.join(docs, 'header-still.webp'));
    await sharp(still).resize(1280).png({palette: true, quality: 95}).toFile(path.join(docs, 'social.png'));
    // Frames that don't change are one longer frame.
    const frames = [], delay = [];
    let last;
    for (let i = 0; i < 10 * FPS; i++) {
      const png = await shot(i / FPS);
      if (last && png.equals(last)) delay[delay.length - 1] += 1000 / FPS;
      else {
        frames.push(await sharp(png).resize(1600).png({compressionLevel: 1}).toBuffer());
        delay.push(1000 / FPS);
        last = png
      }
    }
    await sharp(frames, {join: {animated: true}}).webp({quality: 82, effort: 4, delay, loop: 0, minSize: true, mixed: true}).toFile(path.join(docs, 'header.webp'));
    console.log(frames.length + ' frames, ' + Math.round(fs.statSync(path.join(docs, 'header.webp')).size / 1024) + ' KB');
    // The buttons under it: filled, so they read the same on GitHub's light and dark pages.
    for (const [file, text, main] of [['download', 'Download', true], ['website', 'kerosene.gg'], ['discord', 'Discord'], ['fluxer', 'Fluxer'], ['kerosene', 'Kerosene']]) {
      await page.setContent(`<!doctype html><style>${fonts}*{margin:0}body{background:transparent}b{display:inline-block;font:700 17px/48px "Kerosene Sans Wide";padding:0 24px;color:${main ? '#160f20' : '#fbf9fd'};background:${main ? 'linear-gradient(100deg,#ff5a1f,#ff1f5a 50%,#e0007f)' : '#1e1630'}}</style><b>${text}</b>`);
      await page.evaluate(() => document.fonts.ready);
      await page.locator('b').screenshot({path: path.join(docs, 'button-' + file + '.png'), omitBackground: true})
    }
  } finally {
    await browser.close()
  }
})().catch(e => {
  console.error(e);
  process.exitCode = 1
});
