// The gallery: every part of the interface in every state, and every screen, on one page made from the app's own files.
//   node tests/ui/gallery.cjs           makes dist/gallery/index.html and opens it
//   node tests/ui/gallery.cjs --check   also checks each state, and saves a picture of each in dist/gallery/pictures
const fs=require('fs'),path=require('path'),root=path.join(__dirname,'../..'),ui=path.join(root,'ui'),mine=path.join(__dirname,'gallery'),out=path.join(root,'dist/gallery'),file=path.join(out,'index.html');
const read=(...p)=>fs.readFileSync(path.join(...p),'utf8');
function build(){
 fs.mkdirSync(path.join(out,'pictures'),{recursive:true});const put=(from,l)=>l.forEach(n=>fs.copyFileSync(path.join(from,n),path.join(out,n)));
 put(ui,fs.readdirSync(ui).filter(n=>n!=='index.html'));put(mine,['gallery.css','gallery.js','stage.js','states.js']);put(path.join(root,'fonts'),fs.readdirSync(path.join(root,'fonts')).filter(n=>n.endsWith('.woff2')));put(path.join(root,'art'),['logo.png','kofi.png']);
 const page=read(ui,'index.html'),first='<script src="core.js"></script>',take=re=>{const m=page.match(re);if(!m)throw new Error('ui/index.html has no '+re);return m[0]};take(/<script src="core\.js"><\/script>/);
 fs.writeFileSync(path.join(out,'app.html'),page.replace(first,()=>'<script src="states.js"></script>\n<script src="stage.js"></script>\n'+first));
 const shell={bar:take(/<footer id="bar">[\s\S]*?<\/footer>/),tip:take(/<button id="tip"[\s\S]*?<\/button>/)};
 fs.writeFileSync(file,read(mine,'index.html').replace('/*APP*/',()=>read(ui,'app.css')).replace('/*SHELL*/',()=>JSON.stringify(shell).replace(/</g,'\\u003c')))}

async function check(){
 const slow=!!process.env.CI;  // as in check.cjs
 let passed=0,bad=0;const is=(ok,what,x)=>{ok?passed++:bad++;if(!ok)console.log('FAIL',what,x===undefined?'':JSON.stringify(x))};
 const {chromium}=require('playwright'),fits=require('./fits.cjs'),at=require('url').pathToFileURL(out).href+'/',b=await chromium.launch({channel:'msedge',headless:true,args:slow?['--disable-gpu']:[]});
 const STATES=new Function(read(mine,'states.js')+';return STATES')(),pic=n=>path.join(out,'pictures',n+'.png');
 is(new Set(STATES.map(x=>x.id)).size===STATES.length,'every state has its own name');
 const fresh=async(w,h)=>{const p=await(await b.newContext({viewport:{width:w,height:h}})).newPage();p.setDefaultTimeout(slow?60000:15000);return p};
 const left=STATES.slice(),work=async()=>{for(let x;x=left.shift();){const p=await fresh(1104,712);p.on('pageerror',e=>is(false,x.id+' page error',e.message));
  try{await p.goto(at+'app.html'+(x.q?'?'+x.q:'')+'#'+encodeURIComponent(x.id+'|fire='+(x.keep&&x.keep.fire||2)));await p.waitForFunction(()=>document.documentElement.dataset.staged);
   const r=await p.evaluate(()=>[document.documentElement.dataset.staged,[...(dlg.open?[dlg]:[view,$('#bar')]),$('#toast')].map(e=>e.innerText).join(' ').replace(/\s+/g,' ')]);
   is(r[0]==='ok',x.id+' gets there',r[0]);is(new RegExp(x.words.source,x.words.flags+'i').test(r[1]),x.id+' shows its words',r[1].slice(0,400));const f=await p.evaluate(fits);is(!f.length,x.id+' fits',f);await p.screenshot({path:pic(x.id)})}
  catch(e){is(false,x.id,e.message.split('\n')[0])}await p.context().close()}};
 const page=async()=>{const p=await fresh(1440,1000);p.on('pageerror',e=>is(false,'gallery page error',e.message));p.on('requestfailed',r=>is(/ERR_ABORTED/.test(r.failure().errorText),'gallery loads '+r.url()));
  await p.goto(at+'index.html');await p.waitForFunction(()=>document.documentElement.dataset.ready==='ok');await p.evaluate(()=>document.fonts.ready);
  is(await p.locator('.g-shot').count()===STATES.length,'the gallery lists every state');is(await p.evaluate(()=>[...document.querySelectorAll('.is-hover')].length>30),'parts are shown pointed at');
  is(await p.evaluate(()=>{const c=l=>getComputedStyle([...document.querySelectorAll('#buttons h3')].find(x=>x.textContent==='Normal').nextElementSibling.children[l].querySelector('button'));return c(0).backgroundColor!==c(1).backgroundColor&&c(3).outlineStyle==='solid'&&c(4).opacity<1}),'and look it');
  // Pressed has to look different from only pointed at, everywhere.
  const same=await p.evaluate(()=>{const look=e=>['','::before'].map(x=>{const c=getComputedStyle(e,x);return [c.backgroundColor,c.filter,c.color].join()}).join('|'),own=e=>[...e.classList].filter(c=>!c.startsWith('is-')).join(),name=e=>e.closest('figure').lastChild.textContent.toLowerCase();document.querySelectorAll('.g-strip *').forEach(e=>e.style.transition='none');
   return [...document.querySelectorAll('.g-strip .is-press')].map(e=>{const s=e.closest('.g-strip'),h=[...s.querySelectorAll('.is-hover:not(.is-press)')].filter(x=>name(x).replace('pointed at','pressed')===name(e)&&own(x)===own(e))[0];return !h||look(h)===look(e)?s.previousElementSibling.textContent+': '+name(e):''}).filter(Boolean)});is(!same.length,'pressed looks different from pointed at',same);
  const cut=await p.evaluate(()=>[...document.querySelectorAll('.g-strip .tile span,.g-strip .tile strong')].filter(e=>e.scrollWidth>e.clientWidth).map(e=>e.textContent));is(!cut.length,'no words are cut off on the tiles',cut);
  is(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),'the gallery fits');
  await p.addStyleTag({content:'.g-bar{position:static!important}'});for(const s of ['look','buttons','controls','tiles','frame','bar-states','messages'])await p.locator('#'+s).screenshot({path:pic('parts-'+s)});
  await p.addStyleTag({content:'.g-bar{position:sticky!important}'});await p.locator('.g-shots').first().scrollIntoViewIfNeeded();await p.waitForTimeout(2500);await p.screenshot({path:pic('gallery-screens')});const n=await p.locator('.g-pic iframe').count();is(n>2&&n<40,'only the screens near the window run',n);
  await p.locator('.g-shot').nth(2).click();await p.waitForTimeout(1500);is(await p.locator('.g-stage iframe').count()===1,'a screen opens');await p.screenshot({path:pic('gallery-open')});await p.click('#g-next');is(await p.textContent('#g-title')==='Home: The chosen one has no Kerosene','Next goes to the next one',await p.textContent('#g-title'));await p.click('#g-close');is(await p.locator('.g-stage iframe').count()===0,'and closes');
  await p.selectOption('#g-size','420x760');await p.waitForTimeout(1500);await p.screenshot({path:pic('gallery-narrow')});await p.setViewportSize({width:400,height:800});await p.waitForTimeout(300);is(await p.evaluate(()=>document.documentElement.scrollWidth<=innerWidth),'the gallery fits a small window',await p.evaluate(()=>document.documentElement.scrollWidth))};
 await Promise.all([page().catch(e=>is(false,'the gallery',e.message.split('\n')[0])),...Array.from({length:slow?3:6},work)]);await b.close();console.log((bad?bad+' failed, ':'')+'Passed '+passed+' gallery checks, '+STATES.length+' states');process.exit(bad?1:0)}

build();
if(process.argv.includes('--check'))check();
else{console.log(file);if(!process.argv.includes('--build'))require('child_process').spawn('explorer.exe',[file],{detached:true,stdio:'ignore'}).unref()}
