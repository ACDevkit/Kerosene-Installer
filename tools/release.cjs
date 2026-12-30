// The picture on top of the 2.0.0 release, docs/release.webp: the window of 1.5.0 breaks into triangles, and the app behind it is
// the real one, on its sample data. See film.cjs. Its still version is docs/release-still.webp.
//   node tools/release.cjs           the whole film
//   node tools/release.cjs 1 2 8     only these seconds, as dist/film/release-<second>.png, to look at
const {film, webp, shared, tools, sharp, root} = require('./film.cjs'), fs = require('node:fs'), path = require('node:path');
const docs = path.join(root, 'docs'), out = path.join(root, 'dist/film');
const END = 11.4, FPS = 1000 / 60, STILL = 9.6, HIT = 1.5, BURST = 7.05;
// One word for each part of the app, with the second it comes in.
const WORDS = [[3.0, 'Play', 'Start your game from the app'], [4.3, 'Mods', 'Addons and themes, on and off'], [5.6, 'Saves', 'Back up and restore your progress']];

const html = shared + `<style>
#night{position:absolute;inset:0;background:#0d0918}#dark{position:absolute;inset:0;background:linear-gradient(90deg,#0d0918 6%,#0d0918cc 30%,#0d091800 62%);opacity:0}
#old{position:absolute;left:50px;top:206px;color:#8c83a0}#old h1{font-size:176px;line-height:.86}#old p{font:600 22px/30px KSans;margin-top:18px}
.word{position:absolute;left:50px;top:206px;opacity:0;z-index:5}.word h1{font-size:176px;line-height:.86}.word p{font:600 22px/30px KSans;color:#d9d2e6;margin-top:18px}
#end{position:absolute;left:58px;top:92px;opacity:0;z-index:7}#end img{width:300px;display:block;margin-bottom:26px}#end h1{font-size:330px;line-height:.8;letter-spacing:-5px;margin-left:-8px;transform-origin:0 60%}#end h1 b{display:inline-block;font-weight:800}
#end p{font:800 50px/1 KDisplay;text-transform:uppercase;margin-top:32px}#end div{overflow:hidden}
#app{outline:1px solid #ffffff2e}
</style><div id="night"></div><div id="dark"></div><div id="old"><h1>1.5.0</h1><p>Kerosene Installer</p></div>APP
<div class="hero">${WORDS.map(w => `<div class="word"><h1>${w[1]}</h1><p>${w[2]}</p></div>`).join('')}</div>
<div id="end" class="hero"><img src="logo.png"><h1>${[...'2.0.0'].map(c => `<b>${c}</b>`).join('')}</h1><div><p>More than an installer</p></div></div>` + tools + `<script>
const WORDS=${JSON.stringify(WORDS)},END=${END},HIT=${HIT},BURST=${BURST},W=970,H=690;
const POSE=[[0,[878,320,.68,0,0,0]],[HIT,[878,320,.72,0,0,0]],[2.5,[872,320,.75,0,0,0]],[3.2,[880,318,.76,-12,3,.6]],[4.1,[872,318,.77,-9,2,.4]],[4.7,[880,322,.76,11,-3,-.7]],[5.4,[874,320,.77,8,-2,-.5]],[6.0,[880,318,.76,-10,-3,.5]],[6.5,[872,318,.77,-8,-2,.4]],[BURST,[640,320,.86,0,0,0]]];
const old=new Image;old.src='window-1.5.0.png';let now=null;const SHARDS=mesh(W,H,74,11),IN=[760,652];
// Breaks a picture of the window: each triangle waits for the shock, turns over, glows and flies off.
function shards(c,pic,at,s,x,y,from,speed,wild){
 for(const o of SHARDS){const d=Math.hypot(o.x-from[0],o.y-from[1]),k=at-d/speed-o.r*.08;
  if(k<=0){draw(c,pic,o,1,0,0,0,0,s,x,y);continue}const u=k/(.62+o.q*.35);if(u>=1)continue;
  const a=Math.atan2(o.y-from[1],o.x-from[0]),f=out(u)*(150+o.q*260)*wild;draw(c,pic,o,1-u*u*.9,Math.cos(u*(4+o.r*7)),Math.cos(a)*f,Math.sin(a)*f*.8+u*u*150*(wild>1.5?-.8:1)-u*60,Math.min(1,u*2.6),s,x,y,u)}}
function draw(c,pic,o,z,turn,dx,dy,hot,s,x,y,u=0){
 const cs=hot?turn:1,ax=Math.cos(o.a),ay=Math.sin(o.a),X=x+(o.x-W/2)*s+dx,Y=y+(o.y-H/2)*s+dy;
 // Turned about its own axis, which is o.a: a flat stretch along the other one.
 const m=[ax*ax+ay*ay*cs,ax*ay*(1-cs),ax*ay*(1-cs),ay*ay+ax*ax*cs].map(v=>v*z*s);c.save();c.transform(m[0],m[1],m[2],m[3],X,Y);c.beginPath();for(const [px,py] of o.t)c.lineTo(px-o.x,py-o.y);c.closePath();
 if(hot<1&&cs>0){c.save();c.clip();c.drawImage(pic,-o.x,-o.y,W,H);c.restore();if(!hot){c.strokeStyle='#150f2200';c.restore();return}}
 c.globalAlpha=cs>0?hot:1;c.fillStyle=colour(1.05-u*.9+o.r*.2-.1);c.fill();c.restore()}
let hit=0,burst=0;
function scene(t){
 const p=along(t,POSE).slice();pose(p);app().style.opacity=t>=HIT&&t<BURST?1:0;
 const c=$('#shards').getContext('2d');c.clearRect(0,0,1280,640);
 if(t<HIT)shards(c,old,-9,p[2],p[0],p[1],IN,900,1);else if(t<HIT+2.2)shards(c,old,t-HIT,p[2],p[0],p[1],IN,900,1);
 if(t>=BURST&&t<BURST+2&&now)shards(c,now,t-BURST,.86,640,320,[W/2,H/2],2600,2.4);
 $('#night').style.opacity=.94*(1-span(t,HIT,HIT+.7));$('#dark').style.opacity=span(t,2.7,3.2);
 $('#old').style.opacity=1-span(t,HIT+.1,HIT+.5);$('#old').style.transform='translateX('+-90*span(t,HIT+.1,HIT+.5)**2+'px)';
 WORDS.forEach((w,i)=>{const e=document.querySelectorAll('.word')[i],a=out(span(t,w[0],w[0]+.42)),b=span(t,w[0]+1.12,w[0]+1.34);e.style.opacity=a*(1-b);e.style.transform='translateX('+((1-a)*-130+b*b*90)+'px)';e.lastChild.style.transform='translateX('+(1-out(span(t,w[0]+.12,w[0]+.6)))*-60+'px)'});
 const e=$('#end'),z=t-BURST-.12;e.style.opacity=z>0?1:0;if(z>0){[...e.querySelectorAll('b')].forEach((b,i)=>{const u=span(z,i*.07,i*.07+.5);b.style.opacity=span(u,0,.25);b.style.transform='translateY('+(1-back(u))*-120+'px) scale('+(1+(1-out(u))*.9)+')'});
  const l=e.querySelector('img'),u=out(span(z,.45,.9));l.style.opacity=u;l.style.transform='translateX('+(1-u)*-60+'px)';e.querySelector('p').style.transform='translateY('+(1-out(span(z,.6,1.05)))*110+'%)'}
 if(t>=HIT&&!hit){hit=1;flame.level=1.1;const q=put(...IN);flame.hit(q[0],q[1],1.6)}
 if(hit&&t<BURST)flame.level=t<2.7?1.1:.35;
 if(t>=BURST&&!burst){burst=1;flame.level=1.15;flame.hit(640,320,1.8);flame.kick()}if(burst&&t>BURST+1.3)flame.level=.55;
 shut(t<.6?1-span(t,0,.6):span(t,END-.75,END-.05),t<1)}
flame.start(0,false);
</script>`;

const CUTS = [[2.95, 'play'], [4.25, 'mods'], [5.55, 'saves']];
let cut = 0, taken = false, pressed = false;
const frame = async ({t, page, app, shot}) => {
  if (cut < CUTS.length && t >= CUTS[cut][0]) {
    await app.evaluate(p => { if (p === 'mods') S.tab = 1; go(p); flame.hit(innerWidth * .6, innerHeight * .5, 1.2) }, CUTS[cut][1]);
    await page.evaluate(() => flame.hit(860, 320, 1.3)); cut++
  }
  // Just before it bursts, a picture of the window as it is then.
  if (t >= BURST && !taken) {
    taken = true; const png = await sharp(await shot()).extract({left: Math.round(640 - 970 * .43), top: Math.max(0, Math.round(320 - 690 * .43)), width: Math.round(970 * .86), height: Math.round(690 * .86)}).png().toBuffer();
    await page.evaluate(async u => { now = new Image; now.src = u; await now.decode() }, 'data:image/png;base64,' + png.toString('base64'))
  }
  if (t === 0) await page.evaluate(() => old.decode());
  await app.evaluate(l => { flame.level = l }, t > HIT && t < 2.7 ? .9 : .25);
  await page.evaluate(t => scene(t), t);
  // The pointer goes to the old window's button and presses it.
  const k = Math.min(1, Math.max(0, (t - .55) / .8)), e = k < .5 ? 4 * k * k * k : 1 - Math.pow(-2 * k + 2, 3) / 2, to = await page.evaluate(() => put(850, 652));
  await page.evaluate(a => cursor(...a), [1215 + (to[0] - 1215) * e, 250 + (to[1] - 250) * e, Math.min(1, k * 5) * (1 - Math.min(1, Math.max(0, (t - HIT - .1) / .25))), t > HIT - .1 && t < HIT + .1 ? 1 : 0])
};

(async () => {
  fs.mkdirSync(out, {recursive: true});
  const only = process.argv.slice(2).map(Number), frames = [], near = (a, b) => Math.abs(a - b) < .5 / FPS;
  await film({html, query: '?current', size: [970, 690], seconds: only.length ? Math.max(...only) + 1 / FPS : END, fps: FPS, frame}, async (t, i, shot) => {
    if (only.length) { if (only.some(s => near(s, t))) fs.writeFileSync(path.join(out, 'release-' + t.toFixed(2) + '.png'), await shot()); return }
    const png = await shot(); frames.push(png);
    if (near(t, STILL)) await sharp(png).webp({quality: 90}).toFile(path.join(docs, 'release-still.webp'))
  });
  if (!only.length) await webp(frames, FPS, path.join(docs, 'release.webp'), 44)
})().catch(e => {
  console.error(e);
  process.exitCode = 1
});
