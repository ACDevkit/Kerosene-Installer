'use strict';
// Draws the gallery: first every part in each of its states, with the app's own templates and styles, then every screen as the real app.
{
const el=(tag,cls,html)=>{const e=document.createElement(tag);if(cls)e.className=cls;if(html!==undefined)e.innerHTML=val(html);return e};
const main=$('#g-main'),nav=$('#g-nav');
const section=(id,title,note)=>{const s=el('section');s.id=id;s.append(el('h2','',h`${title}`));if(note)s.append(el('p','',h`${note}`));main.append(s);nav.append(el('a','',h`${title}`));nav.lastChild.href='#'+id;return s};

// ---- Being pointed at, pressed or reached by keyboard, without a mouse or a key ----------------------------------------
// Each rule for those gets a second selector that a class switches on, right where the rule is, so it wins and loses the same way.
const forced=list=>{for(const r of list.cssRules){if(r.selectorText&&/:hover|:active|:focus-visible/.test(r.selectorText))r.selectorText+=','+r.selectorText.replace(/:hover/g,'.is-hover').replace(/:active/g,'.is-press').replace(/:focus-visible/g,'.is-focus');if(r.cssRules&&r.cssRules.length&&!r.selectorText&&!(r instanceof CSSKeyframesRule))forced(r)}};
forced(document.getElementById('app-css').sheet);
const LOOK={normal:['Normal',''],hover:['Pointed at','is-hover'],press:['Pressed','is-hover is-press'],focus:['Keyboard','is-focus'],off:['Off','']};
const ALL=['normal','hover','press','focus'],OFF=[...ALL,'off'];

// One picture of a part. `at` says which element inside takes the state, when it isn't the first control.
const one=(html,look,label,at)=>{const f=el('figure'),d=el('div','',html),want=at&&at[look],t=(want?d.querySelector(want):d.querySelector('button,input,select'));
 if(t&&look){if(LOOK[look][1])t.classList.add(...LOOK[look][1].split(' '));if(look==='off')t.disabled=true}
 d.querySelectorAll('button,input,select,[tabindex]').forEach(x=>x.tabIndex=-1);f.append(d,el('figcaption','',h`${label||LOOK[look][0]}`));return f};
const part=(to,title,note,shape,list)=>{to.append(el('h3','',h`${title}`));if(note)to.append(el('p','',h`${note}`));const s=el('div','g-strip '+(shape||''));s.append(...list);to.append(s)};
const each=(html,looks,at,before)=>looks.map(l=>one(html,l,(before?before+', ':'')+(before?LOOK[l][0].toLowerCase():LOOK[l][0]),at));

function basics(){
 const s=section('look','Look','Colours, type and icons, read from the app itself.'),css=getComputedStyle(document.documentElement);
 const names={base:'Behind everything',surface:'Pages',raised:'Rows and cards',hover:'Pointed at',press:'Pressed',line:'Thin lines',text:'Text',muted:'Second text',faint:'Paths and hints',accent:'Chosen, and main buttons',good:'Fine',warn:'Needs you',bad:'Went wrong',on:'Text on colour',brand:'The one gradient'};
 s.append(el('div','g-sw',h`${Object.keys(names).map(k=>{const v=css.getPropertyValue('--'+k).trim(),light=['text','muted','faint','accent','good','warn','bad','brand'].includes(k);return h`<div style="background:var(--${k});color:var(--${light?'on':'text'})">${names[k]}<code>${k==='brand'?'#ff5a1f to #f0126c':v}</code></div>`})}`));
 s.append(el('h3','','Type'),el('div','g-type',h`<p><small>display, 800</small><span style="font:800 44px/1 var(--d);text-transform:uppercase">Kerosene 0.15.0</span></p><p><small>wide, 700</small><span style="font:700 16px var(--w)">Update ready for LARP</span></p><p><small>sans, 600</small><span style="font-weight:600">Kerosene is up to date</span></p><p><small>sans, 400</small><span>Your settings, saves, addons and themes stay.</span></p><p><small>mono, 400</small><span class="path">D:\\Games\\VODKA\\mods</span></p>`));
 s.append(el('h3','',h`Icons, ${Object.keys(ICONS).length}`),el('div','g-icons',h`${Object.keys(ICONS).map(k=>h`<div>${ic(k)}${k}</div>`)}`))}

async function parts(){
 const x=await ask('scan'),shop=await ask('catalog');S.version=x.version;S.emus=x.emulators;S.online=true;
 let s=section('buttons','Buttons','“Off” is only shown for buttons the app ever turns off.');
 const slab=(t,cls,p)=>new Raw(`<button class="slab${t.length>6?' long':''} ${cls||''}" style="--p:${p||0}"><i></i><em>${t}</em></button>`);
 part(s,'The big button','What Kerosene needs next, or Play.','',each(slab('Play'),OFF));
 part(s,'The big button, longer words','','',each(slab('Update Kerosene'),OFF));
 part(s,'Beside it','','',each(h`<button class="go">Play</button>`,ALL));
 for(const [t,c] of [['Main','main'],['Normal',''],['Quiet','quiet']])part(s,t,'','',each(h`<button class="b ${c}">${{Main:'Update',Normal:'Search again',Quiet:'Not now'}[t]}</button>`,OFF));
 part(s,'With an icon','','',each(h`<button class="b">${ic('folder')}Add a folder</button>`,ALL));
 part(s,'Already installed','On a Workshop item.','',[one(h`<button class="b main">${ic('check')}Installed</button>`,'off')]);
 part(s,'Back','','',each(crumb('Emulators'),ALL));
 part(s,'Facts that can be pressed','On Home and Play.','',[...each(h`<div class="facts"><button>4 mods${ic('right')}</button></div>`,ALL),...each(h`<div class="facts"><button class="chk">${ic('again')}Check again</button></div>`,['normal','hover','press']),one(h`<div class="facts"><button class="chk" aria-busy="true">${ic('again')}Checking</button></div>`,'','Working')]);
 part(s,'The window’s own','','',each(h`<div id="caption"><button aria-label="Search"><svg viewBox="0 0 24 24"><circle cx="11" cy="11" r="7"/><path d="M16 16l5 5"/></svg></button><button aria-label="Close"><svg viewBox="0 0 24 24"><path d="M5 5l14 14M19 5L5 19"/></svg></button></div>`,ALL).concat(one(h`<div id="caption"><button aria-label="Search"></button><button aria-label="Close"><svg viewBox="0 0 24 24"><path d="M5 5l14 14M19 5L5 19"/></svg></button></div>`,'hover','Close, pointed at',{hover:'button:last-child'})));

 s=section('controls','Controls');
 const sw=on=>h`<button class="sw" role="switch" aria-checked="${on}" aria-label="Example"></button>`,box={hover:'.ck',press:'.ck',focus:'input'};
 part(s,'Switch','','',[...each(sw(true),ALL,null,'On'),...each(sw(false),ALL,null,'Off')]);
 part(s,'Tick box','','wide',[...each(check('none',true,'A ticked box','With a second line.'),ALL,box,'Ticked'),...each(check('none',false,'An empty box'),['normal','focus'],box,'Empty'),one(check('none',true,'One that can’t be changed','','off'),'','Off')]);
 part(s,'Value','Left and right change it.','',each(h`<div class="step"><button aria-label="Previous">${ic('left')}</button><output>As soon as it’s out</output><button aria-label="Next">${ic('right')}</button></div>`,ALL));
 part(s,'Text field','','wide',[...each(h`<input class="field" placeholder="Search 9 addons and themes" aria-label="Example">`,['normal','hover','focus']),one(h`<input class="field" value="traffic" aria-label="Example">`,'','With words in it')]);
 part(s,'Drop-down','','',each(choose(),['normal','hover','focus']));
 S.tab=0;part(s,'Tabs','The first is the open one.','wide',[...each(tabs('tab',['Installed','Workshop','Your own files']),ALL,{hover:'button:nth-child(2)',press:'button:nth-child(2)',focus:'button:nth-child(2)'})]);
 part(s,'Keys','','',[one(h`<kbd>F4</kbd> <kbd>RB</kbd> <kbd>D-pad left</kbd>`,'','Menu keys')]);

 s=section('tiles','Tiles, rows and cards');
 const tile=(e,i,v)=>{const was=S.emus,at=S.cur;S.emus=[e];S.cur=i;const r=tiles(v);S.emus=was;S.cur=at;return r},as=(state,more)=>({...S.emus[1],state,...more});
 const kinds=[['Up to date',as('ready',{version:S.version})],['Update ready',S.emus[1]],['No Kerosene yet',as('none',{version:''})],['Newer than the app’s',as('newer',{version:'0.16.0-alpha'})],['Version unknown',as('unknown',{version:'unknown'})],['Not supported',as('no',{version:''})]];
 part(s,'Emulator, on Home','','tiled',[...kinds.map(k=>one(tile(k[1],1,true),'',k[0])),one(tile(kinds[0][1],0,true),'','Chosen'),...each(tile(kinds[1][1],1,true),['hover','press','focus'])]);
 part(s,'Emulator, on Play','','tiled',[...kinds.map(k=>one(tile(k[1],1),'',k[0])),one(tile(kinds[0][1],0),'','Chosen')]);
 part(s,'A row that opens something','','wide',each(h`<button class="row"><span class="wn">${ic('down')}</span><div class="t"><b>Update to 0.15.0</b><span class="sub">Your settings, saves, addons and themes stay.</span></div><span class="end">${ic('right')}</span></button>`,ALL));
 part(s,'What’s new','','full',each(strip(),ALL));
 S.catalog=shop.filter(i=>i.id==='lights');const card=()=>MODS.cards(S.emus[0]),plain=card();S.cart.set('lights',shop.find(i=>i.id==='lights'));const adding=card();S.cart.clear();S.catalog=shop.filter(i=>i.id==='stunt');const has=card();S.catalog=shop.filter(i=>i.type==='theme').slice(0,1);const theme=card();
 part(s,'Workshop card','','',[...each(plain,ALL),one(adding,'','Being added'),one(has,'','Installed'),one(theme,'','A theme')]);

 s=section('frame','Pages and Ko-fi','What’s always at the side.');
 const rail=(k,l,on,n)=>h`<div id="rail"><button ${on?new Raw('aria-current="page"'):''}>${ic(k)}${l}${n?h`<span class="n">${n}</span>`:''}</button></div>`;
 part(s,'A page','','side',[...each(rail('emus','Emulators',false,4),OFF),one(rail('home','Home',true),'','Open')]);
 part(s,'The Ko-fi card','','side kofi',each(new Raw(SHELL.tip),ALL));
 const low=one(new Raw(SHELL.tip),'','In a low window');low.firstChild.className='mid';s.lastChild.append(low);

 s=section('bar-states','Kerosene’s bar','Its looks. The screens further down show its words for each situation.');
 const bar=(title,sub,main,cls,p,side,off)=>{const d=el('div','',new Raw(SHELL.bar)),b=d.querySelector('#slab'),g=d.querySelector('#go');d.querySelector('#bt').textContent=title;d.querySelector('#bs').textContent=sub;b.className='slab'+(main.length>6?' long':'')+(cls?' '+cls:'')+(p===null?' free':'');b.style.setProperty('--p',p||0);b.lastChild.textContent=main;if(off)b.setAttribute('disabled','');g.hidden=!side;g.textContent=side||'';return new Raw(d.innerHTML)};
 part(s,'Ready','','full',[one(bar('Kerosene is up to date','VODKA, menu key F4','Play'),'','One thing to do'),one(bar('Kerosene 0.15.0 is ready for LARP','It has 0.14.5. Your settings and mods stay','Update Kerosene','',0,'Play'),'','Two')]);
 part(s,'Working','','full',[0,.45,1].map(p=>one(bar('Writing files','LARP','' +Math.round(p*100)+'%','busy',p,'Cancel'),'',Math.round(p*100)+'%')).concat(one(bar('Building the archives','VODKA','Working','busy',null,'Cancel'),'','No number, so a piece moves along'),one(bar('Starting VODKA','This can take a moment','Starting','busy',0,'Stop waiting'),'','No percentage')));
 part(s,'Playing, and off','','full',[one(bar('Playing VODKA','Press F4 in story mode for Kerosene','1:02:03','live'),'','Playing'),one(bar('LARP','One box to tick first','Update','',0,'Cancel',true),'','Off')]);

 s=section('messages','Messages and lists');
 part(s,'Notes','','wide',[['','info','A note','Addons are programs that run inside the game. Only add ones you trust.'],['wn','warn','A warning','Another program put its own ViceHook.dll here.'],['bd','warn','A problem','Close VODKA and try again. The installer won’t stop it for you.']].map(n=>one(h`<div class="note ${n[0]}">${ic(n[1])}<p>${n[3]}</p></div>`,'',n[2])));
 part(s,'A short message','','',[one(h`<div id="toast">Every drive was searched. Nothing new</div>`,'','At the bottom right, for 4 seconds')]);
 part(s,'Progress','','wide',[0,1,2].map(at=>{const d=el('div','',TASK.run({mode:'update',at,file:'D:\\Games\\LARP\\mods\\Kerosene.asi'}));return one(new Raw(d.querySelector('.panel').outerHTML),'',['Backing up','Writing','Finishing'][at])}));
 part(s,'Nothing here','','wide',[one(h`<div class="empty"><b>No mods yet</b><p>The Workshop has addons and themes made by other players.</p><div class="acts"><button class="b main">Browse the Workshop</button></div></div>`,'','An empty page')]);
 part(s,'Details and file lists','','wide',[one(h`<dl class="dl"><dt>Folder</dt><dd><span class="path">D:\\Games\\VODKA</span></dd><dt>ViceHook</dt><dd>0.33.0</dd><dt>Opens with</dt><dd><kbd>F4</kbd> in story mode</dd></dl>`,'','Details'),one(h`<div class="list">Replace  D:\\Games\\LARP\\mods\\Kerosene.asi\nReplace  D:\\Games\\LARP\\mods\\ViceHook.dll\nAdd      D:\\Games\\LARP\\mods\\Kerosene\\data\\radio.json</div>`,'','File list')]);
}

// ---- Screens: the real app, one small copy for each state ---------------------------------------------------------------
let W=1104,H=712,text=0,at=0;const shots=[];
const link=(x,more)=>'app.html'+(x.q?'?'+x.q:'')+'#'+encodeURIComponent([x.id,'size='+text,...more].join('|'));
const frame=(x,more)=>{const f=el('iframe');f.title=x.title;f.width=W;f.height=H;f.src=link(x,more);return f};
const fit=s=>{s.pic.style.aspectRatio=W+'/'+H;const f=s.pic.firstChild;if(f)f.style.transform=`scale(${s.pic.clientWidth/W})`};
// Only the ones near the window are running.
const near=new IntersectionObserver(l=>l.forEach(e=>{const s=shots.find(x=>x.pic===e.target);s.near=e.isIntersecting;if(s.near&&!s.pic.firstChild){s.pic.append(frame(s.x,['fire=2','small']));fit(s)}else if(!s.near)s.pic.replaceChildren()}),{rootMargin:'500px 0px'});
const again=()=>{document.documentElement.style.setProperty('--col',W<500?'220px':W>1500?'560px':'400px');shots.forEach(s=>{s.pic.replaceChildren();if(s.near)s.pic.append(frame(s.x,['fire=2','small']));fit(s)})};
function screens(){let grid,name;
 STATES.forEach((x,i)=>{if(x.group!==name){name=x.group;const s=section('screens-'+i,name,x.note);grid=el('div','g-shots');s.append(grid)}
  const f=el('figure'),b=el('button','g-shot'),p=el('span','g-pic');p.inert=true;b.append(p,el('b','',h`${x.title}`),el('code','',h`${x.id}`));b.onclick=()=>look(i);f.append(b);grid.append(f);const s={x,pic:p};shots.push(s);fit(s);near.observe(p)});
 new ResizeObserver(()=>shots.forEach(fit)).observe(main)}

// ---- One at full size, to use -------------------------------------------------------------------------------------------
const dlg=$('#g-view'),stage=dlg.querySelector('.g-stage');
const place=()=>{const f=stage.firstChild;if(!f)return;const k=Math.min(1,stage.clientWidth/W,stage.clientHeight/H);f.style.transform=`scale(${k})`;f.style.left=Math.max(0,(stage.clientWidth-W*k)/2)+'px';f.style.top=Math.max(0,(stage.clientHeight-H*k)/2)+'px'};
const look=i=>{at=(i+STATES.length)%STATES.length;const x=STATES[at];$('#g-title').textContent=x.group+': '+x.title;$('#g-note').textContent=' It’s the real page on sample data, so you can use it. '+(at+1)+' of '+STATES.length;if(!dlg.open)dlg.showModal();stage.replaceChildren(frame(x,[]));place()};
$('#g-prev').onclick=()=>look(at-1);$('#g-next').onclick=()=>look(at+1);$('#g-close').onclick=()=>dlg.close();dlg.addEventListener('close',()=>{stage.replaceChildren();if(shots[at])shots[at].pic.parentNode.focus()});
dlg.addEventListener('keydown',v=>{if(v.key==='ArrowLeft')look(at-1);else if(v.key==='ArrowRight')look(at+1)});new ResizeObserver(place).observe(stage);
$('#g-size').onchange=v=>{[W,H]=v.target.value.split('x').map(Number);again()};$('#g-text').onchange=v=>{text=+v.target.value;again()};

basics();
parts().then(()=>{screens();$('#g-sum').textContent='Every part of the app, and '+STATES.length+' states of its screens. All of it is drawn by the app’s own files on sample data. Press a screen to open and use it.';document.documentElement.dataset.ready='ok'},e=>{$('#g-sum').textContent='This didn’t load: '+e.message;throw e});
}
