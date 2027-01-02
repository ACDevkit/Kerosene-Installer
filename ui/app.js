'use strict';
const view=$('#view'),dlg=$('#dlg');
let timer=0,toastTimer=0;
const quote=s=>CSS.escape(s);
const mark=el=>el&&el.closest&&el.closest('[data-do]')?`[data-do="${quote(el.closest('[data-do]').dataset.do)}"]`+(el.closest('[data-do]').dataset.a!==undefined?`[data-a="${quote(el.closest('[data-do]').dataset.a)}"]`:''):'';

// Large text in a small window: the bar gives its room to the page.
const squeeze=()=>{const h=innerHeight/[1,1.25,1.5,2][opt('size')];document.body.classList.toggle('short',h<400);document.body.classList.toggle('mid',h<630)};

// ---- Drawing -------------------------------------------------------------------------------------------------------
function draw(fresh){
 const spot=view.contains(document.activeElement)?mark(document.activeElement):'',at=view.scrollTop,on={news:'home',emu:'emus',item:'mods',licences:'set',log:'set'}[route.p]||route.p;
 document.documentElement.style.setProperty('--z',[1,1.25,1.5,2][opt('size')]);document.body.classList.toggle('still',opt('fire')>1);squeeze();
 $('#rail').innerHTML=h`<img src="logo.png" width="520" height="137" alt="Kerosene">${NAV.map(([k,l])=>h`<button data-do="go" data-a="${k}" ${k===on?new Raw('aria-current="page"'):''} ${S.task&&S.task.stage==='run'?new Raw('disabled'):''}>${ic(k)}${l}${k==='emus'&&old().length?h`<span class="n" aria-label="${old().length} to update">${old().length}</span>`:''}</button>`)}`.s;$('#tip').hidden=opt('tip')===1;
 const here=$('#rail [aria-current]');if(here)here.scrollIntoView({block:'nearest',inline:'nearest'});
 view.innerHTML=PAGE[route.p](route.a).s;
 if(fresh){view.scrollTop=0;if(view.firstElementChild)view.firstElementChild.classList.add('enter')}else{view.scrollTop=at;if(spot){const f=view.querySelector(spot);if(f)f.focus({preventScroll:true})}}
 const plain=!view.querySelector('.fire');document.body.classList.toggle('plain',plain);bar();if(!S.game&&!(S.task&&(S.task.stage==='run'||S.task.stage==='done')))flame.level=0;flame.start(route.p==='play'?S.cur+1:route.p==='task'&&S.task.ids.length===1?S.task.ids[0]+1:0,plain);setTimeout(offered)}

// The bar talks about the chosen emulator, except on another one's own page.
const about=()=>route.p==='emu'&&S.emus[route.a]?+route.a:S.cur;
const goal=()=>{const at=about(),e=S.emus[at];if(!e)return null;if(e.state==='none')return ['install',[at]];const l=route.p==='play'||route.p==='emu'?[]:old().map(x=>S.emus.indexOf(x));if(e.state==='update'&&!l.length)return ['update',[at]];return l.length?['update',l]:null};
// What the big button says while something goes on: how far it is, or only that it goes on. Then a piece moves along it.
const far=n=>[n===null?'Working':Math.round(n)+'%','none'];
// The steps of a game mod, by the names C# gives them.
const STEP={check:'Checking the mods folder',loader:'Changing the mod loader',build:'Building the archives',finish:'Finishing'};
function bar(){
 const t=S.task,g=S.game,at=about(),e=g?cur():S.emus[at];let title='',sub='',main=null,side=null,cls='',p=0;
 if(route.p==='task'&&t.stage==='review'){const need=approvals(t).filter(a=>!t.agree[a[0]]),ok=t.ids.length&&t.plan&&t.plan.changes&&(t.mode!=='addons'||S.cart.size)&&!need.length;
  title=!t.ids.length?'Choose where':t.ids.length===1?S.emus[t.ids[0]].name:plural(t.ids.length,'emulator');sub=!t.ids.length?'Tick at least one emulator':t.plan==='busy'?'Working out every file change':t.mode==='addons'&&!S.cart.size?'Pick at least one mod':t.plan instanceof Error?'This can’t start yet':need.length?(need.length===1?'Tick the box above first':'Tick the '+need.length+' boxes above first'):'Ready. Keep the game closed';
  main=ok||!need.length||!t.plan||!t.plan.changes||t.mode==='addons'&&!S.cart.size?[JOB[t.mode][2]+(t.ids.length>1?' '+t.ids.length:''),'run','',!ok]:[JOB[t.mode][2]+(t.ids.length>1?' '+t.ids.length:''),'approve'];if(main[1]==='approve')cls='waits';side=['Cancel','back'];
  if(t.plan==='busy'&&t.got<100){sub='Getting the newest vicerpf first';main=far(t.got);cls='busy';p=t.got/100}}
 else if(route.p==='task'&&t.stage==='run'){title=t.stop?'Putting every file back':t.at===0?'Backing up files':t.at===1?'Writing files':'Finishing';if(t.mod&&!t.stop)title=STEP[t.step];sub=t.ids.map(i=>S.emus[i].name).join(', ');main=far(t.p===null?null:t.p*100);cls='busy';p=t.p;side=t.stop?null:['Cancel','cancel']}
 else if(S.getting&&!g){const n=S.getting.at,here=n===100;title='Getting vicerpf';sub=here?'Checking it':n===null?'Asking GitHub for the newest one':'Downloading it from GitHub';main=far(here?null:n);cls='busy';p=here||n===null?null:n/100}
 else if(route.p==='task'&&t.stage==='done'){title=t.ids.length===1?S.emus[t.ids[0]].name:plural(t.ids.length,'emulator');sub=t.mode==='remove'?'You can install it again any time':'Ready to play';main=t.mode==='remove'||t.ids.length!==1?['Done','finish']:[verb(S.emus[t.ids[0]]),'playthis',t.ids[0]];side=main[1]==='finish'?null:['Done','finish']}
 else if(route.p==='task'){title=t.title;sub=t.stuck&&t.stuck.length?'Look at the files above first':'Every file is as it was';main=['Try again','retry'];side=['Back','finish']}
 else if(g){const at=S.emus.find(x=>x.uid===g.uid)||e,look=g.stage==='waiting';title=g.on?'Playing '+at.name:look?at.name+' needs you':g.stage==='preparing'?'Preparing '+at.name:'Starting '+at.name;
  sub=g.on?(!kero(at)?'Close the game in the game itself':at.key?'Press '+at.key+' in story mode for Kerosene':'The message at the start names Kerosene’s key'):look?'The game hasn’t started. Look at '+at.name+'’s own window':g.stage==='preparing'?'It gets shaders ready. The first time takes a while':'This can take a moment';
  cls=g.on?'live':'busy';main=[g.on?clock(g.s):look?'Waiting':g.stage==='preparing'?'Preparing':'Starting','none'];side=g.on||g.stage==='preparing'?null:['Stop waiting','leave']}
 else if((S.cart.size||t)&&e&&(route.p==='mods'||route.p==='item')){title=S.cart.size?plural(S.cart.size,'mod')+' to add':'Pick what to add';sub=e.name;main=['Review','reviewcart'];side=S.cart.size?['Clear','clearcart']:null}
 else if(!e){const busy=S.scan==='busy'||S.seeking;title=busy?'Looking for your emulators':'No emulator yet';sub=busy?'Every drive is searched, wherever you keep them':'Pick the folder you start the game from';main=['Add a folder','addfolder','',S.scan==='busy']}
 else{const n=goal();
  if(!n){title=e.state==='ready'?'Kerosene is up to date':e.state==='no'||e.state==='held'?e.name:e.name+' is ready';sub=e.state==='no'||e.state==='held'?state(e).text:e.name+(e.key?', menu key '+e.key:'');main=[verb(e),'playthis',at];if(e.play!=='play')sub=e.play==='launcher'?'Press Play in '+(e.state==='no'?'its':e.name+'’s')+' own launcher':'Choose the program you start '+e.name+' with, once'}
  else if(n[0]==='install'){title=e.name+' has no Kerosene yet';sub='You see every change before it’s made';main=['Install Kerosene','install',at];side=[verb(e),'playthis',at]}
  else{const l=n[1].map(i=>S.emus[i]);title='Kerosene '+short(S.version)+' is ready for '+names(l);sub=l.length===1?(l[0].moved?'It’s in a folder '+l[0].name+' doesn’t load any more':'It has '+short(l[0].version))+'. Your settings and mods stay':'Your settings and mods stay';main=l.length===1?['Update Kerosene','update',n[1][0]]:['Update all '+l.length,'updateall'];side=[verb(e),'playthis',at]}}
 $('#bt').textContent=title;$('#bs').textContent=sub;$('#bs').className=cls==='waits'?'wn':'';const b=$('#slab'),o=$('#go');
 b.className='slab'+(main[0].length>6?' long':'')+(cls?' '+cls:'')+(p===null?' free':'');b.style.setProperty('--p',p||0);b.lastChild.textContent=main[0];b.dataset.do=main[1];b.dataset.a=main[2]===undefined?'':main[2];b.disabled=!!main[3];
 b.setAttribute('aria-label',main[0]==='Play'?'Play '+(e||{}).name:main[0]);o.hidden=!side;if(side){o.textContent=side[0];o.dataset.do=side[1];o.dataset.a=side[2]===undefined?'':side[2];o.setAttribute('aria-label',side[0]==='Play'?'Play '+e.name:side[0])}hints()}

// vicerpf can read a big mod for a while. When the page is left before its review is there, that stops. Each review has a
// number, as the next one can get to C# before this does.
let turns=0;
const unlook=()=>{const t=S.task;if(t&&t.mod&&t.stage==='review'&&t.plan==='busy'){ask('leavereview',{turn:t.turn});S.task=null}};
function go(to,keepTrail){const [p,...a]=String(to).split(':');if(S.task&&S.task.stage==='run')return;
 if(!keepTrail)trail.push([route,view.scrollTop,mark(document.activeElement)]);if(NAV.some(n=>n[0]===p)&&!a.length)trail=[]; // opened from another page with "set:1", there's a way back
 if(p!=='task'){unlook();if(p!=='mods'&&p!=='item')S.task=null}route={p,a:a.join(':')};draw(true);load();const f=view.querySelector('h1[tabindex]');if(f)f.focus({preventScroll:true})}
function back(){if(S.task&&S.task.stage==='run')return;const l=trail.pop();if(!l){if(route.p!=='home')go('home',true);return}
 if(route.p==='task'&&l[0].p!=='task'){unlook();S.task=null}route=l[0];if(route.p==='task'&&!S.task)route={p:'home',a:''};draw(true);load();view.scrollTop=l[1];const f=l[2]&&document.querySelector(l[2]);if(f)f.focus({preventScroll:true})}
function load(){
 if((route.p==='mods'||route.p==='item')&&S.catalog===null)shop();
 if(route.p==='mods')gamemods();
 if(route.p==='mods')ask('near').then(n=>{if(n!==S.near){S.near=n;if(route.p==='mods')draw()}},()=>{});
 if(route.p==='saves'){points();ask('backups').then(x=>x,x=>x).then(x=>{S.replaced=x;if(route.p==='saves'&&S.kept)draw()})}
 if(route.p==='licences'&&!S.licences)ask('licences').then(x=>S.licences=x,x=>S.licences=[{name:'Licences',text:x.message}]).then(()=>{S.lic=0;route.p==='licences'&&draw()});
 if(route.p==='set')ask('start').then(x=>{S.start=x;if(route.p==='set')draw()},()=>{});
 if(route.p==='log')ask('log').then(x=>S.log=x,x=>S.log=x.message).then(()=>route.p==='log'&&draw())}
// A change in Kerosene's own settings: shown at once, and turned back when it didn't work.
function flip(e,what,more,show,said,where){if(S.flipping)return;S.flipping=true;const had=JSON.stringify(e);show();draw();ask(what,{target:e.id,...more}).then(l=>{S.flipping=false;take(l);draw();toast(said)},
 x=>{S.flipping=false;Object.assign(e,JSON.parse(had));draw();box('Nothing was changed',x.message+(where?'\n\nWhile you play, you can change this in Kerosene’s menu: '+where+'.':''),[['Close']])})}
// The theme it starts in. One with several looks asks which.
function wear(i,k){const e=cur(),m=e.items[i],l=m&&m.looks[k];if(!l)return;
 flip(e,'wear',{look:l.key},()=>e.items.forEach(x=>{if(x.looks){x.looks.forEach(y=>y.worn=y===l);x.worn=x===m}}),'Kerosene starts in '+l.name+' the next time you play','Settings, Appearance');
 const f=view.querySelector('[data-do="wear"]');if(f&&!view.contains(document.activeElement))f.focus({preventScroll:true})}
// Asked each time the page opens, as vicerpf can be used without this app too.
const gamemods=()=>{const e=cur();if(e&&e.state!=='no')ask('gamemods',{target:e.id}).then(x=>x,x=>({works:true,here:true,used:true,game:true,mods:[],conflicts:[],trouble:x.message})).then(x=>{if(!cur()||cur().uid!==e.uid)return;S.rpf={uid:e.uid,...x};if(route.p==='mods'&&S.tab===0)draw()})};
// Where the game is, for an emulator that doesn't say.
const gamefolder=then=>{const e=cur();ask('gamefolder',{target:e.id}).then(x=>{if(!x||!cur()||cur().uid!==e.uid)return;S.rpf={uid:e.uid,...x};draw();then?then():toast('The app remembers where your game is')},failed)};
const getrpf=then=>{const e=cur();if(S.getting)return;S.getting={at:null};draw();toast('Getting vicerpf from GitHub');ask('gameget',{target:e.id}).then(x=>{S.getting=false;const same=cur()&&cur().uid===e.uid;if(same)S.rpf={uid:e.uid,...x};else if(route.p==='mods')gamemods();draw();same&&then?then():toast('vicerpf is ready')},x=>{S.getting=false;draw();failed(x)})};
// One goes in at a time, with a review of its own. What's missing for it is said first.
function gameadd(m){const e=cur();
 // Asked again after every wait: another task can have begun meanwhile.
 const taken=()=>{const t=S.task;if(t&&t.stage==='run'){toast('Add '+m.name+' again when this is done');return true}
 if(t&&t.stage==='review'&&t.mode!=='gameadd'){box('Game mods go in one at a time',m.name+' changes the game itself, so it gets a review of its own. Finish or cancel this one, then add it again.',[['Close']]);return true}};
 if(taken())return;
 ask('gamemods',{target:e.id}).then(g=>{if(!cur()||cur().uid!==e.uid)return;S.rpf={uid:e.uid,...g};if(taken())return;const go=()=>{if(taken())return;if(route.p==='task')back();start('gameadd',[S.cur],{mod:m})};
  if(!g.works)box('Not on '+e.name+' yet',m.name+' is a game mod. So far the app adds them on LarpCity, VODKA, the VIctory builds, and a LARP that’s new enough to load mods.',[['Close']]);
  else if(!kero(e))box('Kerosene comes first','Install Kerosene on '+e.name+', then add '+m.name+' again.',[['Close'],['Install Kerosene',()=>DO.install(S.cur),1]]);
  else if(!g.here)box('Game mods use vicerpf','To add '+m.name+', the app needs vicerpf. It’s a free program of its own that builds mods into the game’s archives.\n\nThe app downloads it from github.com/0x000NULL/vicerpf, checks it, and only runs it for your game mods.',[['Not now'],['Get vicerpf',()=>getrpf(()=>gameadd(m)),1]]);
  else if(!g.game)box('Where is your game?','To add '+m.name+', the app needs the game’s own files. Choose the folder with game_scarlett_master.exe in it.',[['Not now'],['Choose folder',()=>gamefolder(go),1]]);
  else go()},failed)}
const points=()=>ask('saves').then(x=>x,x=>x).then(x=>{if(!S.saving){S.saves=x;if(route.p==='saves')draw()}});
// One at a time: the buttons are off until it's done.
function saving(what,more,said){if(S.saving)return;S.saving=true;draw();ask(what,more).then(x=>{S.saving=false;S.saves=Array.isArray(x)?x:x.list;if(route.p==='saves')draw();toast(said(x))},x=>{S.saving=false;if(route.p==='saves')draw();points();box('Nothing was changed',x.message,[['Close']])})}
const shop=()=>ask('catalog').then(async x=>{S.catalog=x;S.pulled=await ask('pulled')||[]}).catch(x=>S.catalog=Array.isArray(S.catalog)?S.catalog:x).then(()=>(route.p==='mods'||route.p==='item')&&draw());

// ---- Messages ------------------------------------------------------------------------------------------------------
function toast(t){const o=$('#toast');o.textContent=t;o.classList.add('on');clearTimeout(toastTimer);toastTimer=setTimeout(()=>o.classList.remove('on'),4200)}
let answers=[];
function box(title,body,acts,cls){answers=acts;dlg.className=cls||'';dlg.setAttribute('aria-label',title);dlg.innerHTML=h`<h2>${title}</h2>${body instanceof Raw?body:String(body).split('\n\n').map(p=>h`<p>${p}</p>`)}<div class="acts">${acts.map((a,i)=>h`<button class="b ${a[2]?'main':i?'quiet':''}" data-do="answer" data-a="${i}">${a[0]}</button>`)}</div><div class="pad" aria-hidden="true"></div>`.s;if(!dlg.open)dlg.showModal();const m=dlg.querySelector('.acts .main')||dlg.querySelector('.acts button');if(m)m.focus();hints()}
const failed=e=>box('That didn’t work',e.message,[['Close']]);
const ADDONS='Settings, Advanced, Addon Settings';

// ---- Search everything ----------------------------------------------------------------------------------------------
let hits=[],hit=0;
function finder(){if(S.task&&S.task.stage==='run')return;dlg.className='find';dlg.setAttribute('aria-label','Search');dlg.innerHTML=h`<input class="field" id="q" placeholder="Search pages, emulators, mods and settings" aria-label="Search" autocomplete="off" role="combobox" aria-expanded="true" aria-controls="hits"><div class="hits" id="hits" role="listbox"></div><div class="pad" aria-hidden="true"></div>`.s;dlg.showModal();$('#q').focus();seek('');hints()}
const choosehit=n=>{if(hits.length){hit=(hit+n+hits.length)%hits.length;show()}};
function seek(q){
 const all=[...NAV.map(n=>[n[0],n[1],'Page','go',n[0]]),...S.emus.map((e,i)=>['emus',full(e),state(e).text,'go','emu:'+i]),...(old().length?[['down','Update Kerosene',names(old()),'updateall','']]:[]),['down','Check for updates','Kerosene','check',''],['folder','Add a folder','Emulators','addfolder',''],['info','What’s new in '+short(S.version),'Kerosene',...(news()?['go','news']:['open','releases'])],
  ...(kero(cur())?[['mods','Add mods',full(cur()),'modsfor',S.cur],...(cur().state==='ready'?[['wrench','Repair Kerosene',full(cur()),'repair',S.cur]]:[]),['bin','Uninstall Kerosene',full(cur()),'remove',S.cur]]:[]),
  ...Object.keys(OPT).map(k=>['set',OPT[k][0],'Settings','go','set']),...Object.keys(MENU).map(k=>['set',MENU[k][0],'Kerosene’s menu','go','set:1']),['home','Start menu','Settings','go','set:2'],['info','Licences','Settings','go','licences'],['clock','Log','Settings','go','log'],...(Array.isArray(S.catalog)?S.catalog.map(i=>[i.type==='theme'?'paint':'mods',i.name,(i.type==='theme'?'Theme':'Addon')+' by '+i.author,'go','item:'+i.id]):[])];
 q=q.trim().toLowerCase();hits=all.filter(x=>!q||(x[1]+' '+x[2]).toLowerCase().includes(q)).slice(0,12);hit=0;show()}
function show(){$('#hits').innerHTML=(hits.length?h`${hits.map((x,i)=>h`<button class="hit" role="option" tabindex="-1" data-do="hit" data-a="${i}" aria-selected="${i===hit}">${ic(x[0])}${x[1]}<span>${x[2]}</span></button>`)}`:h`<p class="muted" style="padding:16px 18px">Nothing matches.</p>`).s;const s=$('#hits [aria-selected=true]');if(s)s.scrollIntoView({block:'nearest'})}

// ---- Tasks ---------------------------------------------------------------------------------------------------------
function start(mode,ids,more){if(S.game){toast('Close the game first');return}if(S.task&&S.task.stage==='run')return;
 unlook();trail.push([route,view.scrollTop,mark(document.activeElement)]);S.task={mode,ids,...more,came:route,wide:ids.length>1&&ids.length<5,stage:'review',plan:null,agree:{},set:{},wear:'',dress:[],menu:null,p:0,at:0,file:''};route={p:'task',a:''};draw(true);const f=view.querySelector('h1');if(f)f.focus({preventScroll:true});plan()}
// The mods picked, from the Workshop and the player's own.
const bag=own=>[...S.cart.values()].filter(x=>!!x.own===!!own&&!x.along).map(x=>x.id);
// What a picked addon needs comes along by itself: the review says which, and it goes again when nothing needs it.
const alone=()=>S.cart.forEach((x,id)=>{if(x.along)S.cart.delete(id)});
function plan(){const t=S.task;if(!t.ids.length||t.mode==='addons'&&!S.cart.size){t.plan=null;draw();return}t.plan='busy';t.got=undefined;const n=t.asked=(t.asked||0)+1;draw();
 ask('review',t.mod?{mode:'game',turn:t.turn=++turns,task:t.mode.slice(4),targets:t.ids.map(i=>S.emus[i].id),name:t.mod.name,own:t.mod.id}:{mode:t.mode==='drop'?'addons':t.mode,targets:t.ids.map(i=>S.emus[i].id),...(t.mode==='install'||t.mode==='addons'?{items:bag(),own:bag(1),wear:t.wear}:{items:[]}),...(t.mode==='install'?{menu:t.set}:{}),remove:t.drop||[],...(t.mode==='drop'?{drop:t.mine||[],data:!!t.data}:{}),...(t.from?{backup:t.from.id}:{})}).then(x=>x,x=>x).then(x=>{if(S.task===t&&t.asked===n&&t.stage==='review'){t.plan=x;if(x.changes){t.saved=x.saved;if(t.mode==='install'||t.mode==='addons'){Object.assign(t,{dress:x.looks||[],wear:x.wear||'',menu:x.menu});alone();(x.along||[]).forEach(a=>{const it=Array.isArray(S.catalog)&&S.catalog.find(i=>i.id===a.id);if(it)S.cart.set(it.id,{...it,along:a.need})})}}
  if(t.auto&&route.p==='task'){t.auto=false;if(!x.changes){back();toast('Kerosene wasn’t updated. '+x.message.split('\n')[0]);return}if(x.changes.length&&!approvals(t).length){run();return}}if(route.p==='task')draw()}})}
// The list as it is now. The chosen emulator and the task's stay the same ones, wherever they are in it.
function take(l,was){if(!l)return;const t=S.task,before=cur(),page=route.p==='emu'?S.emus[route.a]:null;
 const at=x=>{if(!x)return -1;const u=x.uid||x,i=l.findIndex(e=>e.uid===u);return i>=0?i:l.findIndex(e=>e.mods&&e.mods===(x.mods||x))},on=t?t.ids.map(i=>S.emus[i]):[],c=at(was||before);
 S.emus=l;S.cur=c>=0?c:Math.max(0,l.findIndex(kero));if(!before||!cur()||before.uid!==cur().uid||before.items.length!==cur().items.length)S.picked.clear();if(t)t.ids=[...new Set(on.map(at))].filter(i=>i>=0);
 if(page){const i=at(page);if(i>=0)route.a=String(i);else route={p:'emus',a:''}}}
// The engine does what the review showed, and nothing else. It answers once every file is written, or put back.
function run(){const t=S.task;if(!t||t.stage!=='review'||!t.plan||!t.plan.changes)return;if(t.agree.licence)keep('licence',1);Object.assign(t,{stage:'run',p:t.mod?null:0,at:0,step:'check',stop:false,file:''});flame.level=.45;draw(true);
 ask('commit',{plan:t.plan.plan}).then(x=>{take(x.emulators);ended(t,x);if(!x.emulators)scan()},x=>ended(t,{done:false,stuck:[],error:x.message}))}
// What vicerpf said before this is old now, so the Mods page waits for its next answer.
function ended(t,x){S.rpf=null;if(dlg.open)dlg.close();t.backup=x.backup;t.stuck=x.stuck;t.said=x.said;
 if(x.done){flame.level=.16;flame.hit(innerWidth*.7,innerHeight*.8,1.4);t.stage='done';if(t.mode==='install'||t.mode==='addons'){t.looks=[...S.cart.values()].every(x=>x.type==='theme');t.wears=(t.dress.find(l=>l.key===t.wear)||{}).name;S.cart.clear()}}
 else{flame.level=0;t.stage='failed';const some=x.stuck.length;t.title=some?'Some files need you':x.cancelled?'Cancelled':'Nothing was changed';
  t.lead=some&&t.mod?(x.stuck.some(f=>/\\rpf$/i.test(f))?'It stopped, and the app can’t tell whether everything was put back. Close the game and open Mods: vicerpf goes on with it there.':'It stopped, and the mods are as they were. Only the mod loader isn’t.')+(x.backup?' The mod loader from before is in the backup, as 00000.bak: copy it into the mods folder and name it vicerpf_mods.dll.':''):some?'It stopped, and '+plural(some,'file')+' couldn’t be put back. The originals are in the backup.':x.cancelled?'Every file was put back the way it was.':'It stopped, and every file is as it was.';t.error=x.cancelled&&!some?'You can start again whenever you like.':x.error}
 draw(true)}
heard=m=>{if(m.fetched!==undefined){fetched(m.fetched);return}if(m.game){playing(m.game);return}if(m.found){found(m.found);return}const t=S.task;if(!t||t.stage!=='run')return;
 if(m.closing){if(!t.stop)box('Stop and put everything back?','The app is still changing files. It can stop now and put back every file it changed, or finish first.',[['Keep going'],['Stop and put back',()=>DO.cancel(),1]]);return}
 const [p,file]=m.progress,free=p<0,at=free?{check:0,finish:2}[file]??1:p<100?p<25&&!t.mod?0:1:2;t.p=free?null:p/100;t.step=free?file:p<100?'build':'finish';t.file=free?'':file;if(!t.stop)flame.level=.45+t.p*.75;if(at!==t.at&&!t.stop){t.at=at;draw()}else{bar();const n=$('#now');if(n)n.textContent=t.file}};
const clock=n=>(n<3600?Math.floor(n/60):Math.floor(n/3600)+':'+String(Math.floor(n%3600/60)).padStart(2,'0'))+':'+String(n%60).padStart(2,'0');
// The game is started and watched by C#. The page only shows what it's told, and nothing here can close a game.
const launcher=e=>ask('launcher',{target:e.id}).then(()=>toast('Opening '+e.name+'’s launcher'),failed);
function play(){const e=cur();if(!e)return;if(S.game){toast('A game is already running');return}
 if(e.play==='launcher'){launcher(e);return}if(e.play!=='play'){DO.program(S.cur);return}
 unlook();S.task=null;route={p:'play',a:''};trail=[];playing({uid:e.uid,stage:'starting',mine:true});
 ask('play',{target:e.id,small:!!(kept.small||{})[e.uid]}).catch(x=>playing({uid:e.uid,stage:'failed',text:x.message}))}
function playing(m){const was=S.game,e=S.emus.find(x=>x.uid===m.uid),at=S.emus.indexOf(e);clearInterval(timer);if(e&&m.played)e.played=m.played;
 if(m.stage==='ended'||m.stage==='failed'){S.game=null;flame.level=0;draw();if(!was||!e)return;
  if(m.stage==='failed')box(e.name+' didn’t start',m.text,[['Close'],e.setup&&/Set it up/.test(m.text)?['Set it up',()=>DO.setup(at),1]:e.launcher?['Open launcher',()=>launcher(e),1]:['Open its folder',()=>DO.root(at),1]]);else if(was.on)toast('Game closed. '+(played(m.played||e.played||{})||''));return}
 const g=S.game={uid:m.uid,stage:m.stage,on:m.stage==='playing',s:m.seconds||0,mine:m.mine||was&&was.mine};if(at>=0&&at!==S.cur)S.cur=at;
 if(!g.on){flame.level=g.stage==='waiting'?.2:.6;draw(!was);return}
 const t0=Date.now()-g.s*1000;flame.level=.3;if(!was||!was.on)flame.hit(innerWidth*.7,innerHeight*.8,1.4);draw();timer=setInterval(()=>{g.s=Math.floor((Date.now()-t0)/1000);bar()},500);
 if(g.mine&&(!was||!was.on)&&opt('after')!==1)tell(opt('after')?'close':'minimise')}
// One that was started some other way, or before this app was opened.
const running=()=>{if(!S.game&&S.emus.length&&!(S.task&&S.task.stage==='run'))ask('game').then(m=>{if(m&&!S.game)playing(m)},()=>{})};
addEventListener('focus',()=>{if(S.scan==='done')running()});

function scan(again){S.scan='busy';S.error='';draw();const was=cur()?null:kept.chosen;
 return ask('scan').then(x=>{S.version=x.version;S.news=x.news;S.app=x.app||{};S.builtin=x.builtin;take(x.emulators,was);S.scan='done'},x=>{S.scan='error';S.error=x.message}).then(()=>{running();if(S.scan==='done')search(again);draw()})}
// What was found last time is there at once. Then C# looks through the drives when it has to, and says what it finds.
function search(again){if(S.seeking)return;S.seeking=true;const n=S.emus.length;ask('search',{again:!!again}).then(l=>{S.seeking=false;found(l);if(again&&l)toast(l.length>n?plural(l.length-n,'emulator')+' more found':'Every drive was searched. '+(l.length?'Nothing new':'No emulator found'))},x=>{S.seeking=false;draw();if(again)failed(x)})}
function found(l){take(l,S.emus.length?null:kept.chosen);if(!(S.task&&S.task.stage==='run'))draw();if(l)running()}
function lookup(aloud){if(S.checking)return;S.checking=true;draw();return ask('check').then(async x=>{const more=x.version!==S.version;S.online=true;S.newApp=x.newApp;S.version=x.version;S.news=x.news;if(more){await scan();if(S.task&&S.task.stage==='review')plan()}
  return aloud&&(()=>old().length?box('Update available','Kerosene '+short(S.version)+' is the latest release. '+names(old())+' can be updated.',[['Not now'],['Update',()=>start('update',old().map(e=>S.emus.indexOf(e))),1]]):box('You’re up to date','Kerosene '+short(S.version)+' is the latest release, and no copy on this PC is older.',[['Close']]))},
 x=>{S.online=false;return aloud&&(()=>box('No answer from GitHub',x.message+'\n\nYou can still install the Kerosene '+short(S.version)+' built into this app.',[['Close'],['Try again',()=>lookup(true),1]]))}).then(say=>{S.checking=false;draw();if(!auto()&&say)say()})}
// "As soon as it's out". The same review looks it over, and it only goes ahead by itself when there's nothing to agree to.
function auto(){const l=old();if(opt('update')!==1||S.online!==true||!l.length||S.game||S.task||dlg.open||S.cart.size||!['home','play'].includes(route.p))return false;start('update',l.map(own),{auto:true});return true}
// Asked once, on a PC where the app isn't in the Start menu or an older one is. It waits for a moment when nothing else is
// going on. An answer is an answer; closing the whole app without one isn't. Settings can still do it later.
const free=()=>S.scan==='done'&&!dlg.open&&!S.task&&!S.game&&['home','play'].includes(route.p);
const offer=()=>ask('start').then(x=>{if(!x)return;S.start=x;if(x.busy){setTimeout(offer,500);return}
 if(x.replaced&&!S.told){S.told=true;toast('Version '+x.replaced+' in your Start menu is now '+S.app.version)}
 if(x.asked!==false||x.state!=='no'&&!(x.state==='other'&&x.version!==S.app.version))return;
 if(!free()){S.offer=true;return}
 DO.startmenu();dlg.addEventListener('close',()=>ask('startlater').catch(()=>{}),{once:true})},()=>{});
const offered=()=>{if(S.offer&&free()){S.offer=false;offer()}};
const addstart=()=>ask('startmenu').then(x=>{S.start=x;draw();box('It’s in your Start menu','Search Windows for Kerosene to open it.'+(x.running?'':' You can delete the file you downloaded once this window is closed.'),[['Close']])},failed);

// ---- What each control does -----------------------------------------------------------------------------------------
const own=e=>{const i=S.emus.indexOf(e);return i<0?0:i};
const DO={
 none(){},go,back,play,finder,
 find(){if(!dlg.open)finder()},
 win(a){tell(a)},
 listed(i){listed(+i)},
 hit(i){const x=hits[i];dlg.close();if(x)DO[x[3]](x[4])},
 answer(i){const a=answers[i];dlg.close();if(a&&a[1])a[1]()},
 tile(i){+i===S.cur?go('emu:'+i):DO.choose(i)}, // the chosen one opens when it's pressed again
 choose(i){if(S.game){toast('Close the game first');return}S.cur=+i;keep('chosen',cur().uid);S.picked.clear();draw();if(route.p==='mods')gamemods()},
 playthis(i){S.cur=+i;keep('chosen',cur().uid);play()},
 leave(){ask('leave').catch(failed)},
 series(i){const e=S.emus[i],l=kept.small||{};keep('small',{...l,[e.uid]:!l[e.uid]});draw()},
 launcher(i){launcher(S.emus[i])},root(i){ask('root',{target:S.emus[i].id}).catch(failed)},
 setup(i){ask('setup',{target:S.emus[i].id}).then(()=>toast('Opening '+S.emus[i].name+'’s setup'),failed)},
 program(i){const e=S.emus[i],pick=()=>ask('program',{target:e.id}).then(l=>{if(!l)return;take(l);draw();toast('The app remembers how '+e.name+' starts')},failed);
  e.launcher?pick():box('How do you start '+e.name+'?','The app found '+e.name+', but not the program that starts it. Choose it once and the app remembers.',[['Not now'],['Open its folder',()=>DO.root(i)],['Choose it',pick,1]])},
 scan(){scan(true)},check(){lookup(true)},
 install(i){start('install',[+i],{over:S.emus[i].state==='unknown'})},update(i){start('update',[+i])},repair(i){start('repair',[+i])},remove(i){start('remove',[+i])},updateall(){start('update',old().map(own))},
 modsfor(i,tab){S.cur=+i;keep('chosen',cur().uid);S.picked.clear();S.tab=tab===undefined?1:tab;go('mods:'+i)},modsof(i){DO.modsfor(i,0)},menufor(i){S.cur=+i;keep('chosen',cur().uid);S.picked.clear();go('set:1')},
 sect(i){route.a=i;draw();view.scrollTop=0},more(k){S.more.add(k);draw()},
 folder(i){ask('folder',{target:S.emus[i].id}).catch(failed)},open(a){ask('open',{link:a}).catch(failed)},
 tip(){ask('open',{link:'kofi'}).then(()=>toast('Ko-fi is opening in your browser'),failed)},
 hook(i){const e=S.emus[i];toast('Asking GitHub for the latest ViceHook');ask('hook',{target:e.id===undefined?+i:e.id}).then(x=>{const old=x.state==='Unknown';x.state==='Current'||x.state==='Newer'?box('ViceHook is up to date',e.name+' has ViceHook '+x.here+(x.state==='Newer'?', newer than the latest release, '+x.latest+'.':', the latest release.'),[['Close']]):box(x.state==='Missing'?'ViceHook is missing':'ViceHook update',(old?'The ViceHook on '+e.name+' doesn’t say which version it is, so it may be a custom build. ':x.here===x.latest?e.name+' has ViceHook '+x.here+', but its loader is older. ':x.here?e.name+' has ViceHook '+x.here+'. ':'Kerosene can’t start without it. ')+'The latest release is '+x.latest+'.'+(x.tested?' Kerosene '+short(S.version)+' was released with '+x.tested+'.':'')+'\n\n'+(x.state==='Missing'?'':'The old one is backed up first. ')+'Kerosene, your mods and your settings stay as they are.',[['Not now'],[x.state==='Missing'?'Install ViceHook':old?'Replace ViceHook':'Update ViceHook',()=>hookin(e,x.latest),1]])},failed)},
 addfolder(){ask('addfolder').then(x=>{if(!x)return;if(!x.length){box('No emulator in that folder','The app doesn’t know a build in there. Pick the folder you start the game from, with the launcher’s program in it.',[['Close'],['Choose another',()=>DO.addfolder(),1]]);return}let n=0;x.forEach(e=>{if(!S.emus.some(o=>o.uid===e.uid)){S.emus.push(e);n++}});draw();toast(n>1?'Added '+plural(n,'emulator'):n?'Added '+x[0].name:'It’s already in your list')},failed)},
 tab(i){S.tab=+i;S.picked.clear();if(route.p!=='mods')go('mods');else draw()},lic(i){S.lic=+i;draw();view.scrollTop=0},
 cart(id){alone();if(S.cart.has(id))S.cart.delete(id);else{const it=S.catalog.find(x=>x.id===id);if(it)S.cart.set(id,it)}if(route.p==='task')plan();else draw()},
 clearcart(){S.cart.clear();draw()},reviewcart(){const t=S.task;if(t&&t.stage==='review'&&(t.mode==='install'||t.mode==='addons')&&t.ids.includes(S.cur)){go('task');plan();return}if(cur().state==='no'){toast(state(cur()).text);return}start(cur().state==='none'?'install':'addons',[S.cur])},morecart(){S.tab=1;S.cur=S.task.ids.length?S.task.ids[0]:S.cur;go('mods')},
 reshop(){S.catalog=null;draw();shop()},
 modswitch(i){const e=cur(),m=e.items[i];flip(e,'switch',{file:m.file,on:!!m.off},()=>{m.off=!m.off},m.name+(m.off?' is on the next time you play':' is off. Its files stay where they are'),ADDONS)},
 addonson(){flip(cur(),'switch',{on:true},()=>{},'Addons are on the next time you play',ADDONS)},
 wear(i){const m=cur().items[i];if(m.looks.length<2){wear(i,0);return}box(m.name,h`<p class="muted">Pick the one Kerosene starts in.</p><div class="rows">${m.looks.map((l,k)=>h`<button class="row" data-do="look" data-a="${i}:${k}" ${l.worn?new Raw('aria-current="true"'):''}><span class="${l.worn?'ok':'muted'}">${ic(l.worn?'check':'paint')}</span><div class="t"><b>${l.name}</b>${l.worn?h`<span class="sub">Kerosene starts in it</span>`:''}</div></button>`)}</div>`,[['Cancel']])},
 look(a){const [i,k]=a.split(':');dlg.close();if(!cur().items[i].looks[k].worn)wear(i,+k)},
 modupdates(){cur().items.map(m=>fresher(cur(),m)).filter(Boolean).forEach(x=>S.cart.set(x.id,x));draw()},
 modupdate(){const l=[...S.picked].map(i=>fresher(cur(),cur().items[i])).filter(Boolean);if(!l.length){toast('The selected mods are up to date');return}l.forEach(x=>S.cart.set(x.id,x));S.picked.clear();draw()},
 modremove(){const l=[...S.picked].map(i=>cur().items[i]);S.picked.clear();start('drop',[S.cur],{drop:l.filter(m=>m.ws).map(m=>m.ws),mine:l.filter(m=>!m.ws).map(m=>m.type==='theme'?'theme:'+m.looks[0].key:'addon:'+m.file),going:l.map(m=>({name:m.name,type:m.type,own:!m.ws}))})},
 modbin(i){S.picked=new Set([+i]);DO.modremove()},
 gamelook(){gamemods()},gameget(){getrpf()},gamefolder(){gamefolder()},gamebuild(){start('gamerebuild',[S.cur],{mod:{name:''}})},
 gameturn(i){const m=S.rpf.mods[i];start(m.off?'gameon':'gameoff',[S.cur],{mod:m})},gamebin(i){start('gameremove',[S.cur],{mod:S.rpf.mods[i]})},
 itemremove(id){const m=cur().items.find(x=>x.ws===id);start('drop',[S.cur],{drop:[id],mine:[],going:[{name:m.name,type:m.type,own:false}]})},
 openitem(id){ask('open',{link:'item',id}).catch(failed)},copylog(){ask('copylog').then(()=>toast('The log is copied'),failed)},
 nearby(){bring('nearby')},ownfiles(){bring('ownfiles')},ownfolder(){bring('ownfolder')},
 resaves(){S.saves=S.replaced=null;draw();load()},kept(i){S.kept=+i;draw()},
 goback(id){const b=S.replaced.find(x=>x.id===id),l=S.emus.map((e,i)=>i).filter(i=>b.on.includes(S.emus[i].uid)),ids=l.filter(i=>!sharing(S.emus[i]).some(x=>S.emus.indexOf(x)<i&&l.includes(S.emus.indexOf(x))));start('back',ids,{from:b})},
 savecopy(i){const g=S.saves[i];saving('savecopy',{slot:g.key},x=>x.made?'Backup made':'Nothing changed since your last backup')},
 restore(a){const [i,j]=a.split(':'),g=S.saves[i],c=g.points[j];box('Restore this backup?',h`<p>Your progress in ${g.name} goes back to ${when(c.when)}.</p><p>${g.there?'What you have now is backed up first, so you can undo this.':'There’s nothing saved there now.'} Close the game before you go on.</p>`,[['Cancel'],['Restore',()=>saving('restore',{slot:g.key,id:c.id},x=>x.before===null?'Your progress is already the same as this backup':'Restored. '+g.name+' is back at '+when(c.when)),1]])},
 savedrop(a){const [i,j]=a.split(':'),g=S.saves[i],c=g.points[j];box('Delete this backup?',h`<p>The one from ${when(c.when)} is deleted for good. Your progress in the game stays as it is.</p>`,[['Keep it'],['Delete',()=>saving('savedrop',{slot:g.key,id:c.id},()=>'Backup deleted'),1]])},
 opt(a){const [k,d]=a.split(':'),n=OPT[k][1].length;keep(k,(opt(k)+ +d+n)%n);draw()},
 menuopt(k){const e=cur(),m=e.menu,on=!m[k];flip(e,'option',{name:k,on},()=>{m[k]=on},MENU[k][0]+(on?': on':': off')+' the next time you play',MENU[k][2])},
 startmenu(){const s=S.start||{};if(s.state==='here'||s.state==='newer'){ask('open',{link:'apps'}).then(()=>toast('Installed apps is opening in Windows Settings'),failed);return}
  box(s.state==='other'?'Replace the one in your Start menu?':'Keep it on this PC?',s.state==='other'?'Your Start menu has '+(s.version===S.app.version?'another build of '+s.version:s.version?'version '+s.version:'an older one')+'. This one, '+S.app.version+', takes its place, so you only have one. Your emulators, mods, settings and backups stay.':'Add Kerosene Installer to Windows, and you can find it with Windows Search and in your Start menu. You can uninstall it like any other app.\n\nIt works without that too, and you can add it later under Settings.',
  [['Not now'],[s.state==='other'?'Replace it':'Add to Start menu',addstart,1]])},
 appupdate(){if(S.game){toast('Close the game first');return}box('Kerosene Installer '+S.newApp,'You have '+(S.app.version||'2.0.0')+'. The app downloads the new one from GitHub, checks it, and opens again.\n\nKerosene, your mods and your settings stay as they are.',[['Later'],['What’s new',()=>DO.open('appnews')],['Update the app',renew,1]])},
 files(){const l=S.task.plan.changes;box(plural(l.length,'file change'),h`<div class="list" tabindex="0">${l.map(c=>c.what.padEnd(8)+' '+c.path).join('\n')}</div>`,[['Close']],'wide')},
 widen(){S.task.wide=true;draw();const b=view.querySelector('[data-do^="where"]');if(b)b.focus({preventScroll:true})},
 approve(){const g=view.querySelector('.agree');if(g){g.classList.remove('nudge');void g.offsetWidth;g.classList.add('nudge')}const b=[...view.querySelectorAll('[data-do^="agree:"]')].find(x=>!x.checked);if(b){b.scrollIntoView({block:'center'});b.focus()}},
 replan(){plan()},run,cancel(){const t=S.task;if(!t||t.stage!=='run'||t.stop)return;t.stop=true;ask('cancel');bar()},
 builtin(){ask('builtin').then(scan).then(()=>S.task&&plan())},
 retry(){const t=S.task;t.stage='review';t.stuck=null;plan()},
 // Back to the page it was started from.
 finish(){const t=S.task,r=t&&t.came||{};S.task=null;trail=[];flame.level=0;if(r.p==='emu'&&t.ids.length===1){trail=[[{p:'emus',a:''},0,'']];go('emu:'+t.ids[0],true)}else{if(t&&t.mode==='addons')S.tab=0;go(r.p==='item'?'mods':['emus','mods','saves','play'].includes(r.p)?r.p:'home',true)}}
};
// The app's own update. It can be stopped until the download is whole. Then the new version opens, and this window closes.
function renew(){S.renewing={at:0};box('Updating the app',h`<p id="fetched" role="status">Downloading Kerosene Installer ${S.newApp}.</p><div class="load"><i></i></div>`,[['Cancel']]);
 ask('appupdate').then(x=>{if(x.done){S.renewing={at:100};box('Opening the new version','This window closes by itself.',[]);return}S.renewing=null;toast('Stopped. The app stays as it is')},x=>{S.renewing=null;if(dlg.open)dlg.close();
  box('The app couldn’t update',x.message+'\n\nThis version still works, and nothing else changed. You can also download the new one yourself.',[['Close'],['Open the download page',()=>DO.open('appget'),1]])})}
const staying=()=>S.renewing&&S.renewing.at===100; // the new version is being put in: its message can't be closed
function fetched(n){const r=S.renewing,t=S.task;if(!r){if(S.getting)S.getting.at=n;else if(t&&t.plan==='busy')t.got=n;bar();return}r.at=n;const i=dlg.querySelector('.load i');if(i)i.style.setProperty('--p',n/100);if(n<100)return;
 $('#fetched').textContent='Checking it. The app opens again in a moment.';dlg.querySelector('.acts').hidden=true}
// Files the engine wrote for ViceHook alone.
function hookin(e,to){toast('Putting in ViceHook '+to);ask('hookupdate',{target:e.id}).then(x=>{take(x.emulators);draw();x.done?box('ViceHook '+to+' is in',e.name+' uses it the next time you start the game.',[['Close']]):failed(new Error(x.error+(x.stuck.length?'\n\nThese couldn’t be put back: '+x.stuck.join(', '):'\n\nEvery file is as it was.')))}).catch(failed)}
// The player's own files, dropped or chosen. C# reads and checks each before it goes on the list.
function bring(what,files){if(S.reading)return;const e=cur();S.reading=true;draw();ask(what,{keep:bag(1)},files).then(x=>{S.reading=false;if(!x){draw();return}
  x.added.forEach(i=>S.cart.set(i.id,i));const t=S.task,here=route.p==='task'&&t&&t.stage==='review'&&(t.mode==='install'||t.mode==='addons');
  // Another emulator can have been chosen meanwhile.
  const then=()=>{const g=x.game,c=cur();if(!g||!c)return;if(e&&e.uid===c.uid)gameadd(g);else box('Add it to '+c.name+'?','You chose '+c.name+' while the app was reading '+g.name+'.',[['Not now'],['Add it',()=>gameadd(g),1]])};
  if(x.added.length&&here)plan();else if(here||x.game&&!x.added.length||S.task&&S.task.stage==='run')draw();else{S.tab=2;route.p==='mods'?draw():go('mods')}
  if(x.refused.length){box(x.added.length||x.game?'Some can’t be added':x.refused.length>1?'These can’t be added':'This can’t be added',h`${x.refused.map(r=>h`<p style="white-space:pre-line"><b>${r.name}</b><br>${r.why}</p>`)}`,[['Close']]);dlg.addEventListener('close',then,{once:true})}
  else if(x.game)then();else toast(x.added.length===1?x.added[0].name+' is on your list':plural(x.added.length,'file')+' are on your list')},x=>{S.reading=false;draw();failed(x)})}
function dropped(files){document.documentElement.classList.remove('drag');if(!files.length||dlg.open||S.reading||S.task&&S.task.stage==='run')return;
 if(!cur()){toast('Add an emulator first');return}if(S.game){toast('Close the game first');return}
 if(host&&!host.postMessageWithAdditionalObjects){toast('Use Choose files here. Dropping needs a newer WebView2');S.tab=2;go('mods');return}bring('own',files)}

document.addEventListener('click',v=>{const b=v.target.closest('button[data-do]');if(b&&!b.disabled&&DO[b.dataset.do])DO[b.dataset.do](b.dataset.a)});
document.addEventListener('change',v=>{const o=v.target,k=o.dataset.do||'',a=o.dataset.a,t=S.task;
 if(k==='pick')DO.choose(o.value);else if(k==='kind'||k==='sort'){S[k]=o.value;draw()}
 else if(k==='where'){const i=+a;t.ids=o.checked?[...t.ids,i].sort((x,y)=>x-y):t.ids.filter(x=>x!==i);plan()}
 else if(k==='whereall'){t.ids=o.checked?[...view.querySelectorAll('[data-do="where"]')].map(x=>+x.dataset.a):[];plan()}
 else if(k==='withdata'){t.data=o.checked;plan()}
 else if(k==='wearin'){t.wear=o.value;plan()}
 else if(k.startsWith('inmenu:')){const n=k.slice(7);if(o.checked===t.menu[n])delete t.set[n];else t.set[n]=o.checked;plan()}
 else if(k.startsWith('agree:')){t.agree[k.slice(6)]=o.checked;bar()}
 else if(k==='pickmod'){o.checked?S.picked.add(+a):S.picked.delete(+a);draw()}
 else if(k==='pickall'){S.picked=new Set(o.checked?cur().items.map((m,i)=>m.kit?-1:i).filter(i=>i>=0):[]);draw()}});
document.addEventListener('input',v=>{if(v.target.id==='q')seek(v.target.value);else if(v.target.id==='findemu'){S.finde=v.target.value;$('#emus').innerHTML=lines().s}else if(v.target.id==='find'){S.find=v.target.value;$('#cards').innerHTML=MODS.cards(cur()).s}});
document.addEventListener('dragover',v=>{v.preventDefault();const f=v.dataTransfer.types.includes('Files');v.dataTransfer.dropEffect=f?'copy':'none';document.documentElement.classList.toggle('drag',f)});
document.addEventListener('dragleave',v=>{if(!v.relatedTarget)document.documentElement.classList.remove('drag')});
document.addEventListener('drop',v=>{v.preventDefault();dropped(v.dataTransfer.files)});
document.addEventListener('mouseup',v=>{if(v.button===3){v.preventDefault();if(!dlg.open)back()}});

// ---- What's in use: mouse, keyboard or controller -------------------------------------------------------------------
// The page only shows hints for the one used last. With a mouse there are none.
let using='mouse';
function use(what,id){
 const kind=what!=='pad'?S.pad:/054c|dualsense|dualshock|playstation/i.test(id)?'ps':/057e|nintendo|joy-con/i.test(id)?'n':'x',other=kind!==S.pad;if(using===what&&!other)return;
 using=what;S.pad=kind;document.body.classList.toggle('usingpad',what==='pad');document.body.classList.toggle('usingkeys',what==='keys');if(other&&!dlg.open)draw();hints()}
function hints(){
 if(using!=='pad')return;const run=S.task&&S.task.stage==='run',l=!dlg.open?[['a','Select'],run?!S.task.stop&&['b','Cancel']:(trail.length||route.p!=='home')&&['b','Back'],!run&&['x','Search'],!run&&['lb','','rb','Pages']]:staying()?[]:[['a',dlg.className==='find'?'Open':'Select'],['b','Close']];
 const to=dlg.open?dlg.querySelector('.pad'):$('#pad'),now=h`${l.filter(Boolean).map(x=>h`<small>${x.map((v,i)=>i%2?v:h`<kbd>${padkey(v)}</kbd>`)}</small>`)}`.s;if(to&&to.innerHTML!==now)to.innerHTML=now;$('#slab .y').innerHTML=val(padkey('y'))}
// A browser shows the focus only after a key. With a controller it always has to, so those rules count for it too.
const rings=l=>{for(const r of l.cssRules){if(r.selectorText&&r.selectorText.includes(':focus-visible'))r.selectorText+=','+r.selectorText.split(',').map(x=>'.usingpad '+x.trim().replace(/:focus-visible/g,':focus')).join();else if(r.cssRules&&r.cssRules.length)rings(r)}};
try{[...document.styleSheets].forEach(rings)}catch(e){} // the gallery, opened from a file, may not read them
document.addEventListener('pointermove',v=>{if(Math.abs(v.movementX)+Math.abs(v.movementY)>2)use('mouse')});
document.addEventListener('pointerdown',()=>use('mouse'));

// A list to choose from, for the keyboard and the controller. The mouse opens Windows' own.
let picking=null;
function pick(o){picking=[mark(o),[...o.options].map(x=>x.text)];const t=o.getAttribute('aria-label'),at=o.selectedIndex;dlg.className='pick';dlg.setAttribute('aria-label',t);
 dlg.innerHTML=h`<h2>${t}</h2><div class="hits">${picking[1].map((x,i)=>h`<button class="hit" data-do="listed" data-a="${i}" aria-pressed="${i===at}">${x}${i===at?h`<span>${ic('check')}</span>`:''}</button>`)}</div><div class="pad" aria-hidden="true"></div>`.s;dlg.showModal();const f=dlg.querySelector('[aria-pressed=true]')||dlg.querySelector('button');if(f){f.focus();f.scrollIntoView({block:'nearest'})}hints()}
// By its words: the page can have been drawn again meanwhile.
function listed(i){const [where,texts]=picking;dlg.close();const o=document.querySelector(where),n=o?[...o.options].findIndex(x=>x.text===texts[i]):-1;if(o)o.focus();if(n>=0&&n!==o.selectedIndex){o.selectedIndex=n;o.dispatchEvent(new Event('change',{bubbles:true}))}}
// Whether Windows' own list is open, which has its own keys.
const native=o=>{if(!o.matches('select'))return false;try{return o.matches(':open')}catch(e){return true}};

// ---- Keyboard and controller: arrows go to the nearest control that way -----------------------------------------------
const room=(o,y)=>y>0?o.scrollHeight-o.clientHeight-o.scrollTop:o.scrollTop;
const seen=(o,box)=>{const a=o.getBoundingClientRect(),b=box.getBoundingClientRect();return a.bottom>b.top+8&&a.top<b.bottom-8};
function move(x,y){
 const root=dlg.open?dlg:document,box=dlg.open?dlg:view,l=[...root.querySelectorAll('button:not(:disabled),input:not(:disabled),select,[tabindex="0"]')].filter(o=>o.offsetParent&&o.tabIndex>=0&&!(root===document&&o.closest('#caption'))),me=document.activeElement;
 if(!l.includes(me)){const f=[...box.querySelectorAll('button:not(:disabled),input')].find(o=>l.includes(o)&&seen(o,box))||l[0];if(f)f.focus();return}
 if(y&&me.matches('div')&&room(me,y)>4){me.scrollBy(0,y*me.clientHeight*.6);return} // a list of files: to its end first
 const a=me.getBoundingClientRect(),cx=a.left+a.width/2,cy=a.top+a.height/2;let best=null,low=1e9,far=0;
 for(const o of l){if(o===me)continue;const r=o.getBoundingClientRect(),dx=r.left+r.width/2-cx,dy=r.top+r.height/2-cy;
  const gap=x?(x>0?r.left-a.right:a.left-r.right):(y>0?r.top-a.bottom:a.top-r.bottom);
  // What lies on a tile or a card is one step to its right, and only from there.
  const on=o.parentNode===me.parentNode&&o.parentNode.matches('.tw,.cw')?me.matches('.tile,.card')?1:-1:0;if(on){if(x===on){best=o;break}continue}if(gap<-6)continue;
  const over=x?Math.max(0,Math.max(a.top,r.top)-Math.min(a.bottom,r.bottom)):Math.max(0,Math.max(a.left,r.left)-Math.min(a.right,r.right)),side=x?Math.abs(dy):Math.abs(dx),d=gap+over*3+side*.15;if(d<low){low=d;best=o;far=gap}}
 // Nothing to press for a while: the page moves, so the words in between can be read.
 if(y&&box.contains(me)&&room(box,y)>40&&(!best||!box.contains(best)||!seen(best,box)&&far>box.clientHeight*.6)){box.scrollBy(0,y*box.clientHeight*.5);return}
 if(best){best.focus();best.scrollIntoView({block:'nearest'})}}
document.addEventListener('keydown',v=>{
 const k=v.key,o=v.target,text=o.matches('input:not([type=checkbox])');if(!['Control','Shift','Alt','AltGraph','Meta'].includes(k))use('keys');if(native(o))return;
 if((v.ctrlKey||v.metaKey)&&k.toLowerCase()==='k'){v.preventDefault();if(!dlg.open)finder();return}
 if(dlg.open&&dlg.className==='find'){if(k==='ArrowDown'||k==='ArrowUp'){v.preventDefault();choosehit(k==='ArrowDown'?1:-1)}else if(k==='Enter'){v.preventDefault();DO.hit(hit)}return}
 if(k==='Escape'&&dlg.open&&staying()){v.preventDefault();return}
 if(k==='Escape'&&!dlg.open){v.preventDefault();if(S.task&&S.task.stage==='run')DO.cancel();else if(trail.length)back();return}
 if(v.altKey&&k==='ArrowLeft'){v.preventDefault();if(!dlg.open)back();return}
 if(o.matches('select')&&(k==='Enter'||k===' '||k==='F4'||v.altKey&&/^Arrow(Up|Down)$/.test(k))){v.preventDefault();pick(o);return}
 const d={ArrowLeft:[-1,0],ArrowRight:[1,0],ArrowUp:[0,-1],ArrowDown:[0,1]}[k];if(d&&!(text&&d[0])&&!v.ctrlKey&&!v.altKey){v.preventDefault();move(...d)}});
dlg.addEventListener('click',v=>{if(v.target===dlg&&!staying())dlg.close()});
dlg.addEventListener('close',()=>{hints();setTimeout(offered);if(!dlg.open&&S.renewing&&S.renewing.at<100)ask('cancel')});

const held={};let polling=false;
const pressed=g=>{const b=i=>!!(g.buttons[i]&&g.buttons[i].pressed),x=g.axes[0]||0,y=g.axes[1]||0;return {l:b(14)||x<-.6,r:b(15)||x>.6,u:b(12)||y<-.6,d:b(13)||y>.6,a:b(0),b:b(1),y:b(3),x:b(2),lb:b(4),rb:b(5)}};
const PRESS={l:()=>move(-1,0),r:()=>move(1,0),
 u(){dlg.open&&dlg.className==='find'?choosehit(-1):move(0,-1)},d(){dlg.open&&dlg.className==='find'?choosehit(1):move(0,1)},
 a(){if(dlg.open&&dlg.className==='find'){if(hits.length)DO.hit(hit);return}const o=document.activeElement;if(!o||o===document.body||o.closest('#caption'))return move(0,1);
  if(view.contains(o)&&!seen(o,view)){o.scrollIntoView({block:'nearest'});return} // never press what can't be seen
  if(o.matches('select'))pick(o);else if(o.matches('input:not([type=checkbox])'))toast('Type here with a keyboard');else o.click()},
 b(){if(dlg.open){if(!staying())dlg.close()}else if(S.task&&S.task.stage==='run')DO.cancel();else back()},
 y(){if(!dlg.open)$('#slab').click()},x(){if(!dlg.open)finder()},lb:()=>turn(-1),rb:()=>turn(1)};
function turn(n){if(dlg.open)return;const i=NAV.findIndex(x=>x[0]===(document.querySelector('#rail [aria-current]')||{dataset:{}}).dataset.a);go(NAV[(i+n+NAV.length)%NAV.length][0])}
function pads(){polling=false;const all=[...navigator.getGamepads()].filter(Boolean);if(!all.length)return;
 const g=all.find(x=>Object.values(pressed(x)).some(Boolean))||all.find(x=>x.mapping==='standard')||all[0],now=performance.now(),press=pressed(g); // more than one: the one that's pressed
 if(document.hasFocus()){if(g.mapping==='standard')flame.steer(g.axes[2]||0,g.axes[3]||0);
  for(const k in press){if(!press[k]){held[k]=0;continue}const again=held[k]&&'lrud'.includes(k)&&now>held[k];if(held[k]&&!again)continue;held[k]=now+(again?110:380);use('pad',g.id||'');PRESS[k]()}}
 polling=true;requestAnimationFrame(pads)}
addEventListener('gamepadconnected',()=>{if(!polling)pads()});
addEventListener('gamepaddisconnected',()=>{if(using==='pad'&&![...navigator.getGamepads()].some(Boolean))use('mouse')});

// ---- Opening --------------------------------------------------------------------------------------------------------
if(opt('start')===1)route={p:'play',a:''};
addEventListener('resize',squeeze);
draw(true);matchMedia('(prefers-reduced-motion:reduce)').addEventListener('change',()=>draw());
document.fonts.ready.then(()=>requestAnimationFrame(()=>requestAnimationFrame(()=>tell('painted'))));
scan().then(offer).then(()=>{if(opt('look')===0)lookup(false)}); // not after a frame: a window behind another one draws none
