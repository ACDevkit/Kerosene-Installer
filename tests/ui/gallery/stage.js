'use strict';
// Loaded before the app's own files, only in the gallery. Puts the page into one state: app.html?<sample data>#<id>|size=2|fire=0|small
const [stateId,...stateMore]=decodeURIComponent(location.hash.slice(1)).split('|');
const stateOf=k=>{const x=stateMore.find(m=>m.startsWith(k+'='));return x?+x.slice(k.length+1):0};
{
 // Its own settings, so that nothing here changes the gallery's other pictures or anything kept in this browser.
 const x=STATES.find(s=>s.id===stateId)||{};
 Object.defineProperty(window,'localStorage',{value:{kerosene:JSON.stringify({size:stateOf('size'),fire:stateOf('fire'),...x.keep})}});
 // The small pictures: no graphics card (a browser allows only 16 at once), and nothing that scrolls or takes the focus of the page around them.
 if(stateMore.includes('small')){const get=HTMLCanvasElement.prototype.getContext;HTMLCanvasElement.prototype.getContext=function(k,o){return k==='webgl2'?null:get.call(this,k,o)};
  Element.prototype.scrollIntoView=HTMLElement.prototype.focus=function(){}}
}
const nap=ms=>new Promise(r=>setTimeout(r,ms));
const till=async f=>{for(let i=0;i<1500;i++){if(f())return;await nap(20)}throw new Error('waited too long for '+f)};
const planned=()=>till(()=>S.task&&S.task.plan&&S.task.plan!=='busy');
const shelf=async i=>{go('mods');await till(()=>S.catalog);S.tab=i||0;draw()};
const pointed=async()=>{go('saves');await till(()=>S.saves);await nap(150)};
const game=(stage,more)=>{go('play');playing({uid:cur().uid,stage,...more})};
const gamezip=async i=>{if(i)DO.choose(i);await shelf();dropped([{name:'Game mod.zip'}]);await till(()=>S.task);await planned()};
const task=async(mode,ids,more)=>{start(mode,ids,more);await planned()};
const writing=async(mode,ids,p,at,more)=>{await task(mode,ids,more);Object.assign(S.task,{stage:'run',p,at,file:S.emus[ids[0]].mods+'\\Kerosene.asi'});flame.level=.45+p*.75;draw(true)};
const over=async(mode,ids,x,more)=>{await task(mode,ids,more);ended(S.task,{done:false,cancelled:false,error:null,stuck:[],backup:true,...x})};
addEventListener('load',async()=>{const x=STATES.find(s=>s.id===stateId),d=document.documentElement.dataset;
 try{await till(()=>S.scan==='done'&&!S.checking&&(!S.seeking||location.search.includes('wait2')));if(x&&x.run)await x.run();if(x&&x.dialog)await till(()=>dlg.open);await nap(60);clearTimeout(toastTimer);d.staged='ok'}
 catch(e){d.staged=e.message}});
