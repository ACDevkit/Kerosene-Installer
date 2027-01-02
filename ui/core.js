'use strict';
const $=q=>document.querySelector(q);

// ---- HTML ----------------------------------------------------------------------------------------------------------
// Everything put into a page goes through h``, which escapes it. Names come from folders and the Workshop: never trusted.
class Raw{constructor(s){this.s=s}}
const esc=s=>String(s).replace(/[&<>"']/g,c=>'&#'+c.charCodeAt(0)+';');
const val=v=>v==null||v===false?'':v instanceof Raw?v.s:Array.isArray(v)?v.map(val).join(''):esc(v);
const h=(s,...v)=>new Raw(s.reduce((a,x,i)=>a+val(v[i-1])+x));

// Icon shapes after Lucide (ISC licence).
const ICONS={home:'<path d="M12 2c1 4 6 6 6 12a6 6 0 0 1-12 0c0-3 2-4 2-7 2 1 3 2 3 4 1-2 2-5 1-9z"/>',play:'<path d="M6 3l14 9-14 9z"/>',
emus:'<rect x="3" y="4" width="18" height="7"/><rect x="3" y="14" width="18" height="7"/><path d="M7 7.500h.01M7 17.500h.01"/>',
mods:'<path d="M12 2l9 5v10l-9 5-9-5V7z"/><path d="M3 7l9 5 9-5M12 12v10"/>',saves:'<path d="M4 3h13l4 4v14H4z"/><path d="M8 3v6h8V3M8 21v-7h9v7"/>',
set:'<path d="M4 7h10M18 7h2M4 17h2M10 17h10"/><path d="M14 4v6M10 14v6"/>',check:'<path d="M4 13l5 5L20 6"/>',down:'<path d="M12 3v12M7 10l5 5 5-5M5 21h14"/>',
plus:'<path d="M12 5v14M5 12h14"/>',left:'<path d="M15 5l-7 7 7 7"/>',right:'<path d="M9 5l7 7-7 7"/>',folder:'<path d="M3 5h6l2 3h10v12H3z"/>',
info:'<circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 7.500h.01"/>',warn:'<path d="M12 3L2 20h20zM12 10v4M12 17h.01"/>',wrench:'<path d="M15 6a4 4 0 0 1 5-3l-3 3 1 2 2 1 3-3a5 5 0 0 1-7 6l-8 9-3-3 9-8a5 5 0 0 1 1-4z"/>',
bin:'<path d="M4 6h16M9 6V3h6v3M6 6l1 15h10l1-15"/>',out:'<path d="M14 4h6v6M20 4l-9 9M18 14v6H4V6h6"/>',paint:'<path d="M12 3a9 9 0 1 0 0 18c2 0 1-3 2-4s5 0 6-3c1-6-3-11-8-11z"/><path d="M8 9h.01M12 7h.01M16 9h.01"/>',
clock:'<circle cx="12" cy="12" r="9"/><path d="M12 7v5l3 2"/>',find:'<circle cx="11" cy="11" r="7"/><path d="M16 16l5 5"/>',
cup:'<path d="M3 6h14v8.500a4.500 4.500 0 0 1-4.500 4.500h-5A4.500 4.500 0 0 1 3 14.500zM17 8.200h1.600a3.200 3.200 0 0 1 0 6.400H17"/>',again:'<path d="M20 12a8 8 0 1 1-2.400-5.700L20 9"/><path d="M20 4v5h-5"/>',radio:'<path d="M3 9h18v11H3zM6 9l11-5"/><circle cx="8.500" cy="14.500" r="2.500"/><path d="M14 13h4M14 16h4"/>',
gauge:'<path d="M5 19a9 9 0 1 1 14 0"/><path d="M12 14l4-5"/><path d="M12 14h.01"/>',siren:'<path d="M6 17v-4a6 6 0 0 1 12 0v4M4 17h16v4H4z"/><path d="M12 2v2M3 6l1.500 1.500M21 6l-1.500 1.500"/>',
plate:'<path d="M3 7h18v10H3zM7 11v2M10.500 11v2M14 11v2M17 11v2"/>',camera:'<path d="M3 7h4l2-3h6l2 3h4v13H3z"/><circle cx="12" cy="13" r="4"/>'};
const ic=n=>new Raw(`<svg viewBox="0 0 24 24" aria-hidden="true">${ICONS[n]}</svg>`);

// What the buttons are called on each controller: x for Xbox, ps for PlayStation, n for Nintendo, where the letters sit the other way round.
const shape=d=>new Raw(`<svg viewBox="0 0 24 24">${d}</svg>`);
const PADS={x:{a:'A',b:'B',x:'X',y:'Y',lb:'LB',rb:'RB'},n:{a:'B',b:'A',x:'Y',y:'X',lb:'L',rb:'R'},
 ps:{a:shape('<path d="M5 5l14 14M19 5L5 19"/>'),b:shape('<circle cx="12" cy="12" r="8"/>'),x:shape('<path d="M5 5h14v14H5z"/>'),y:shape('<path d="M12 4l9 16H3z"/>'),lb:'L1',rb:'R1'}};
const padkey=k=>PADS[S.pad][k];

// ---- The app's own settings, kept on this PC -----------------------------------------------------------------------
const OPT={start:['Start on',['Home','Play']],after:['When the game starts',['Minimise','Stay open','Close'],()=>opt('after')===2?'Time played isn’t counted while the app is closed.':''],look:['Look for updates',['When it opens','Only when I ask']],
 update:['Update Kerosene',['Ask me','As soon as it’s out'],()=>opt('update')?'When the app finds it, after a backup. If there’s something to agree to, it waits for you.':''],size:['Text size',['100%','125%','150%','200%']],
 fire:['Background',['Wild','Calm','Still','Off'],()=>matchMedia('(prefers-reduced-motion:reduce)').matches&&opt('fire')<2?'Windows has animations turned off, so it stays still.':['It moves, changes shape and reacts.','Slower, and it doesn’t change by itself.','A picture that doesn’t move.','Plain, with nothing drawn behind the page.'][opt('fire')]],
 touch:['Background follows the mouse',['On','Off']],tip:['Ko-fi card',['Shown','Hidden'],()=>'The one under the pages. Kerosene is free either way, and a tip doesn’t unlock anything.']};
const kept=(()=>{try{return Object.assign({},JSON.parse(localStorage.kerosene||'{}'))}catch(e){return {}}})();
const keep=(k,v)=>{kept[k]=v;try{localStorage.kerosene=JSON.stringify(kept)}catch(e){}};
const opt=k=>{const i=kept[k];return Number.isInteger(i)&&i>=0&&i<OPT[k][1].length?i:0};

// ---- What the app knows --------------------------------------------------------------------------------------------
// Where the app is, and the way back from there: [page, how far down, what had the focus].
let route={p:'home',a:''},trail=[];
const S={scan:'busy',error:'',version:'',builtin:'',emus:[],cur:0,online:null,app:{},newApp:null,catalog:null,saves:null,replaced:null,kept:0,saving:false,flipping:false,reading:false,task:null,game:null,cart:new Map(),picked:new Set(),
 seeking:false,find:'',finde:'',more:new Set(),kind:'all',sort:'top',tab:0,checking:false,start:null,renewing:null,rpf:null,getting:false,pad:'x',near:0,pulled:[]};
const short=v=>String(v||'').replace(/-alpha$/,'');
const cur=()=>S.emus[S.cur]||null;
// Whether version a is newer than b, the way the engine compares them.
const ahead=(a,b)=>{const p=v=>String(v||'').replace(/^v/i,'').split('-'),[x,s]=p(a),[y,r]=p(b),m=x.split('.'),n=y.split('.');for(let i=0;i<4;i++){const d=(+m[i]||0)-(+n[i]||0);if(d)return d>0}return !s&&!!r};
// Why a Workshop item can't go in this emulator, for the Kerosene that's there now.
const unfit=(it,e)=>kero(e)&&it.at&&e.version in it.at?it.at[e.version]:it.no;
// Whether Kerosene is in there. "no" is a build it can't go into.
const kero=e=>!!e&&e.state!=='none'&&e.state!=='no';
// Several builds can load their mods from one folder. An update there counts once.
const sharing=e=>e.mods?S.emus.filter(x=>x!==e&&x.mods.toLowerCase()===e.mods.toLowerCase()):[];
const old=()=>S.emus.filter((e,i)=>e.state==='update'&&!sharing(e).some(x=>S.emus.indexOf(x)<i));
const plural=(n,a,b)=>n+' '+(n===1?a:b||a+'s');
const names=l=>l.length===1?l[0].name:l.length===2?l[0].name+' and '+l[1].name:plural(l.length,'emulator');
const STATE={ready:['ok','check',e=>'Kerosene '+short(e.version)+', up to date'],update:['wn','down',e=>'Kerosene '+short(e.version)+(e.moved?', in an older folder':', update ready')],none:['muted','plus',()=>'No Kerosene yet'],
 no:['muted','info',e=>e.needs?'Needs Kerosene '+e.needs:e.why?'Kerosene can’t go in here':'Kerosene doesn’t support it yet'],unknown:['wn','info',()=>'Kerosene, version unknown'],held:['wn','info',e=>'Kerosene '+short(e.version)+', needs '+e.needs],newer:['muted','info',e=>'Kerosene '+short(e.version)+', newer than this app’s']};
// What the big button does for this build: start the game, open its launcher, or ask once which program that is.
const verb=e=>e.play==='play'?'Play':e.play==='launcher'?'Open launcher':'Choose launcher';
const long=s=>s<60?'under a minute':s<3600?Math.round(s/60)+' min':Math.floor(s/3600)+' h'+(Math.floor(s%3600/60)?' '+Math.floor(s%3600/60)+' min':'');
const played=p=>{const d=new Date(p.when),day=x=>new Date(x.getFullYear(),x.getMonth(),x.getDate()),n=Math.round((day(new Date())-day(d))/864e5);return isNaN(d)?'':'Played '+(n<=0?'today':n===1?'yesterday':n<7?n+' days ago':'on '+d.toLocaleDateString([],{day:'numeric',month:'long',...(d.getFullYear()===new Date().getFullYear()?{}:{year:'numeric'})}))+(p.last>=60?', '+long(p.last):'')};
const state=e=>{const s=STATE[e.state]||STATE.unknown;return{cls:s[0],icon:s[1],text:s[2](e)}};

// ---- The other side ------------------------------------------------------------------------------------------------
// In the app, C# answers. In a browser, sample.js does. Every request is one of a fixed list that C# checks again.
const host=window.chrome&&chrome.webview,waiting=new Map();let asked=0;
// files: what was dropped. C# learns where they are from WebView2, the page never does.
const ask=(what,more,files)=>new Promise((yes,no)=>{const id=++asked;
 if(host){waiting.set(id,[yes,no]);const m=JSON.stringify({id,ask:what,...more});files?host.postMessageWithAdditionalObjects(m,files):host.postMessage(m)}
 else sample.then(f=>f(what,files?{...more,files}:more||{})).then(yes,no)});
// What C# says unasked: {game:{uid,stage,text,seconds,played}} when the game starts, shows or closes, {found:[...]} while the drives are searched, {progress:[percent,file]} while it writes, or {progress:[-1,step]} for a step nobody has a number for, {fetched:percent} while the app's own update or vicerpf downloads, {closing:true} when the window is asked to close then.
let heard=()=>{};
if(host)host.addEventListener('message',e=>{const m=e.data,w=waiting.get(m.id);if(!w){heard(m);return}waiting.delete(m.id);m.failed?w[1](new Error(m.failed)):w[0](m.data)});
const sample=host?null:new Promise((yes,no)=>{const s=document.createElement('script');s.src='sample.js';s.onload=()=>yes(window.sampleAnswer);s.onerror=no;document.head.append(s)});
const tell=what=>{if(host)host.postMessage(JSON.stringify({id:0,ask:what}))};
