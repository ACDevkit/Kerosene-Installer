'use strict';
// The living background: one sheet of flat triangles, coloured by heat. Each frame, step() works out every triangle's heat,
// push, size and turn, and the graphics card draws them all at once. Without a usable card, the same frame goes to a 2D canvas.
//   flame.level  how high it burns, 0 to 1.1      flame.start(who, dim)  0 is Kerosene's own shape, each emulator has another
//   flame.hit(x, y, power)  a shock from there    flame.kick()  look at the settings again
const flame=(()=>{
 const RAMP=[[0,18,12,31],[.14,30,17,48],[.34,82,14,68],[.54,190,8,110],[.7,255,31,90],[.86,255,90,31],[1,255,164,62],[1.25,255,206,120]];
 // Shapes: five tongues each, [x, y of the root, direction, sideways, width, length, bend]. Moving between two moves the tongues.
 const FORM={
  wing:[[.66,1.02,-1,0,.24,1,0],[.66,1.02,-1,-.2,.15,.68,0],[.66,1.02,-1,.19,.16,.6,0],[.66,1.06,-1,-.3,.02,.05,0],[.66,1.06,-1,.3,.02,.05,0]],
  phoenix:[[.76,1.04,-1.57,0,.13,1.02,0],[.76,.64,-2.3,0,.13,.74,-.35],[.76,.64,-.84,0,.13,.74,.35],[.76,.76,-2.75,0,.1,.56,.2],[.76,.76,-.39,0,.1,.56,-.2]],
  inferno:[[.77,1.05,-1.55,0,.14,1.28,.05],[.55,1.05,-1.62,0,.12,.86,-.1],[.98,1.05,-1.62,0,.13,1.12,-.1],[.66,1.05,-1.5,0,.09,.74,.1],[.88,1.05,-1.5,0,.09,.8,.1]],
  vortex:[[.74,.46,-1,0,.15,.62,.95],[.74,.46,-2.257,0,.15,.62,.95],[.74,.46,.257,0,.15,.62,.95],[.74,.46,-3.513,0,.15,.62,.95],[.74,.46,1.513,0,.15,.62,.95]],
  ring:[[.77,.4,-1,.3,.11,.46,-2],[.77,.4,-2.257,.3,.11,.46,-2],[.77,.4,.257,.3,.11,.46,-2],[.77,.4,-3.513,.3,.11,.46,-2],[.77,.4,1.513,.3,.11,.46,-2]],
  blade:[[.62,1.1,-1.02,0,.12,1.5,0],[.4,1.1,-1.02,0,.09,1.5,0],[.84,1.1,-1.02,0,.1,1.2,0],[.73,1.1,-1.02,0,.04,1.1,0],[.51,1.1,-1.02,0,.04,1.2,0]]};
 // How each one moves: speed and strength of the heat running along it, wobble, how high it leaps, wing beat, spin, grain.
 const MOVE={wing:[3.4,.26,1,1,0,0,.34],phoenix:[3.6,.3,.5,.6,.3,0,.24],inferno:[5,.34,1.2,1.9,0,0,.26],vortex:[4.4,.3,1,.6,0,.55,.26],ring:[4.6,.42,.3,.2,0,.3,.2],blade:[7,.42,.35,.7,0,0,.22]};
 const TOUR=['wing','phoenix','vortex','wing','inferno','ring','wing','blade'],OWN=['phoenix','blade','inferno','vortex','ring','wing'];
 // What each step down for a slower PC costs: pixels, pictures a second, embers.
 const TIER=[{px:2,fps:60,bits:110},{px:1,fps:60,bits:60},{px:.75,fps:30,bits:36},{px:.5,fps:30,bits:18},{px:.5,fps:15,bits:0}];
 const MAX=110,calm=matchMedia('(prefers-reduced-motion:reduce)'),forced=matchMedia('(forced-colors:active)'),me={level:0,start,kick,hit,steer,info};
 let cv=$('#fire'),nogl=false;
 const wild=()=>!calm.matches&&opt('fire')===0,still=()=>calm.matches||opt('fire')===2,off=()=>forced.matches||opt('fire')===3,touch=()=>opt('touch')===0;
 const ease=(k,dt)=>1-Math.exp(-k*dt),clamp=(v,a,b)=>v<a?a:v>b?b:v;
 const random=s=>()=>(s=Math.imul(s^s>>>15,2246822507)+0x9e3779b9|0,((s^s>>>13)>>>0)/4294967296);

 // ---- The sheet: S8 never changes (three corners round the middle, the middle), D5 does (push x y, size, heat, turn) -------
 let w=0,h=0,N=0,shape,rest,D,heat,flipAt,left=0,top=0,gw=0,gh=0,cell=50,field,next;
 const bits={n:0,shape:new Float32Array(MAX*9),D:new Float32Array(MAX*5),x:new Float32Array(MAX),y:new Float32Array(MAX),vx:new Float32Array(MAX),vy:new Float32Array(MAX),age:new Float32Array(MAX).fill(9),life:new Float32Array(MAX).fill(1),size:new Float32Array(MAX),at:0};
 for(let i=0;i<MAX;i++){const a=Math.random()*6.28;for(let k=0;k<3;k++){bits.shape[i*9+k*2]=Math.cos(a+k*2.1+Math.random()*.5);bits.shape[i*9+k*2+1]=Math.sin(a+k*2.1+Math.random()*.5)}bits.shape[i*9+8]=Math.random()*3.14}
 function build(){
  const g=Math.max(34,Math.min(64,w/17),w/36),R=random(31676),nx=Math.ceil(w/g)+2,ny=Math.ceil(h/g)+2,pt=[];
  for(let y=0;y<=ny;y++)for(let x=0;x<=nx;x++)pt.push([(x-1+(R()-.5)*.62)*g,(y-1+(R()-.5)*.62)*g]);
  N=nx*ny*2;shape=new Float32Array(N*9);rest=new Float32Array(N*4);D=new Float32Array(N*5);const was=heat;heat=new Float32Array(N);const old=grid;grid=[nx,ny,g];flipAt=new Float32Array(N).fill(-9);let i=0;
  for(let y=0;y<ny;y++)for(let x=0;x<nx;x++){const a=pt[y*(nx+1)+x],b=pt[y*(nx+1)+x+1],c=pt[(y+1)*(nx+1)+x],e=pt[(y+1)*(nx+1)+x+1];
   for(const t of R()<.5?[[a,b,c],[b,e,c]]:[[a,b,e],[a,e,c]]){const mx=(t[0][0]+t[1][0]+t[2][0])/3,my=(t[0][1]+t[1][1]+t[2][1])/3;
    for(let k=0;k<3;k++){shape[i*9+k*2]=t[k][0]-mx;shape[i*9+k*2+1]=t[k][1]-my}shape[i*9+6]=mx;shape[i*9+7]=my;const r=R();shape[i*9+8]=r*3.14;
    rest[i*4]=r;rest[i*4+1]=R()*6.28;rest[i*4+2]=.5+R()*1.3;rest[i*4+3]=R();if(old)heat[i]=was[(clamp(Math.floor(my/old[2])+1,0,old[1]-1)*old[0]+clamp(Math.floor(mx/old[2])+1,0,old[0]-1))*2+(i&1)];i++}}
  cell=g;gw=Math.ceil(w/g)+2;gh=Math.ceil(h/g)+2;field=new Float32Array(gw*gh);next=new Float32Array(gw*gh);cap=new Float32Array(N).fill(9);spare='';around()}
 // The fire parts round big words that sit right on it, and round the window's buttons: how hot each triangle may get.
 let dpr=0,cap,grid=null,blank=false,spare='',word=[0,0,0,0];
 function around(){
  const l=[...document.querySelectorAll('.hero h1')].map(o=>{const r=document.createRange();r.selectNodeContents(o);return r.getBoundingClientRect()}).filter(r=>r.width).map(r=>[r.left-left,r.top-top,r.right-left,r.bottom-top,.42]);
  const b=$('#caption button');if(b){const r=b.getBoundingClientRect();l.push([r.left-left,r.top-top,w,r.bottom-top,.45])}
  const id=l.join();if(id===spare)return;spare=id;word=l.length>(b?1:0)?l[0]:[0,0,0,0];
  for(let i=0;i<N;i++){const x=shape[i*9+6],y=shape[i*9+7];let c=9;for(const [a,t,z,e,m] of l){const d=Math.hypot(Math.max(a-x,0,x-z),Math.max(t-y,0,y-e));c=Math.min(c,m+Math.max(0,d-cell*.35)/cell*.42)}cap[i]=c}}

 // ---- What it's doing ------------------------------------------------------------------------------------------------
 const T=FORM.wing.map(t=>Float64Array.from(t)),V=T.map(()=>new Float64Array(7)),M=Float64Array.from(MOVE.wing);
 let form='wing',who=-1,dim=false,rot=0,spin=0,tour=0,nextForm=0,nextFlare=6,born=0,now=.9,flow=0,clock=4,wind=0,busyUntil=0;
 const mouse={x:0,y:0,px:0,py:0,on:0,want:0,speed:0,seen:false,at:-9},spark={x:0,y:0,vx:0,vy:0,till:0},shocks=[];let winX=screenX,winY=screenY;
 function become(f,x,y){if(form===f)return;form=f;busyUntil=clock+2.2;if(!wild())return;
  if(N)for(let i=0;i<N;i++){const d=Math.hypot(shape[i*9+6]-x,shape[i*9+7]-y);flipAt[i]=clock+d/820+rest[i*4+3]*.16}}
 function warm(x,y,r,v){const cx=x/cell+.5,cy=y/cell+.5,q=r/cell;for(let j=Math.max(0,Math.floor(cy-q));j<=Math.min(gh-1,cy+q);j++)for(let i=Math.max(0,Math.floor(cx-q));i<=Math.min(gw-1,cx+q);i++){
  const k=1-Math.hypot(i-cx,j-cy)/q;if(k>0)field[j*gw+i]=Math.min(1.15,field[j*gw+i]+v*k)}}
 function ember(x,y,vx,vy,size,life){const m=mode==='gl'?TIER[tier].bits:Math.min(24,TIER[tier].bits);if(!m)return;const i=bits.at=(bits.at+1)%m;bits.x[i]=x;bits.y[i]=y;bits.vx[i]=vx;bits.vy[i]=vy;bits.age[i]=0;bits.life[i]=life;bits.size[i]=size}
 function hit(x,y,power){if(!N||!wild())return;
  // Quick clicks share one ring, so it never flashes fast. The spark is blown away.
  if(!shocks.length||clock-shocks[shocks.length-1].t>.34)shocks.push({x,y,t:clock,p:power});if(shocks.length>4)shocks.shift();const d=Math.hypot(spark.x-x,spark.y-y)+40;spark.vx+=(spark.x-x)/d*1100*power;spark.vy+=(spark.y-y)/d*1100*power-200;warm(x,y,cell*2.2,power*.8);busyUntil=Math.max(busyUntil,clock+1.4);
  for(let n=0;n<14*power;n++){const a=Math.random()*6.28,v=90+Math.random()*330*power;ember(x,y,Math.cos(a)*v,Math.sin(a)*v-90,4+Math.random()*10,.7+Math.random()*1.1)}kick()}
 // A control under the mouse, or reached with the keyboard or a controller, throws a few sparks from its top edge.
 function puff(el){if(!N||!wild()||!touch())return;const r=el.getBoundingClientRect(),y=clamp(r.top-top,0,h);if(r.right<left)return;
  for(let k=0;k<5;k++){const x=r.left-left+r.width*(k+Math.random())/5;warm(x,y,cell*1.5,.3);ember(x,y,(Math.random()-.5)*70,-70-Math.random()*130,3+Math.random()*5,.6+Math.random()*.9)}busyUntil=Math.max(busyUntil,clock+1)}
 function steer(x,y){if(!touch()||Math.hypot(x,y)<.25)return;point(clamp(mouse.x+x*15,0,w),clamp(mouse.y+y*15,0,h))}
 function point(x,y){if(!mouse.seen){mouse.px=x;mouse.py=y;mouse.seen=true}mouse.x=x;mouse.y=y;mouse.want=1;mouse.at=clock;busyUntil=Math.max(busyUntil,clock+2.5)}

 // The spark: a small fire that flies out of a flare on its own, circles the mouse while it moves, and burns what it passes.
 function fly(dt,t){
  const o=spark,near=touch()&&mouse.on>.4&&t-mouse.at<2.2;if(near){if(o.till<t){o.x=T[0][0]*w;o.y=h*.6;o.vx=o.vy=0}o.till=Math.max(o.till,t+.5)}if(o.till<t)return;busyUntil=Math.max(busyUntil,t+.6);
  const x=near?mouse.x+Math.cos(t*4.4)*cell*1.9:w*(.77+.2*Math.sin(t*1.25)),y=near?mouse.y+Math.sin(t*4.4)*cell*1.5:h*(.27+.22*Math.sin(t*1.9+1)),k=near?26:11;
  o.vx+=((x-o.x)*k-o.vx*4.2)*dt;o.vy+=((y-o.y)*k-o.vy*4.2)*dt;const v=Math.hypot(o.vx,o.vy),n=Math.min(6,1+(v*dt/cell*2|0));
  for(let i=1;i<=n;i++)warm(o.x+o.vx*dt*i/n,o.y+o.vy*dt*i/n,cell*1.25,(5+v*.012)*dt/n*Math.min(1,(o.till-t)*2));o.x+=o.vx*dt;o.y+=o.vy*dt;
  if(Math.random()<dt*(8+v*.03))ember(o.x,o.y,o.vx*.25+(Math.random()-.5)*60,o.vy*.25-30,3+Math.random()*6,.5+Math.random()*.9)}

 // One frame. dt is in seconds; 0 draws the resting picture.
 function step(dt){
  const quiet=dt===0,W=wild()&&!quiet,amp=quiet?0:W?1:.45,t=clock;
  now=quiet?me.level:now+(me.level-now)*ease(born<1?.5:2.4,dt);born=quiet?1:Math.min(1,born+dt/1.5);
  // The tongues move to their new shape on springs, so they overshoot a little.
  const F=FORM[form],how=MOVE[form];for(let k=0;k<7;k++)M[k]=quiet?how[k]:M[k]+(how[k]-M[k])*ease(2.6,dt);flow+=M[0]*(1+now*1.2)*dt;
  for(let i=0;i<5;i++)for(let k=0;k<7;k++){if(quiet){T[i][k]=F[i][k];V[i][k]=0;continue}V[i][k]+=((F[i][k]-T[i][k])*(16-i*1.5)-V[i][k]*5.6)*dt;T[i][k]+=V[i][k]*dt}
  if(quiet){rot=0;spin=0}else{spin+=(how[5]*(W?1:.4)*(1+now*2.8)-spin)*ease(1.6,dt);rot+=spin*dt;if(!how[5]){const home=Math.round(rot/6.2832)*6.2832;rot+=(home-rot)*ease(2.2,dt)}}
  wind+=((W?Math.sin(t*.23)*.12+Math.sin(t*.71+1)*.08:0)-wind)*ease(1.8,dt);
  // The mouse: where it's been keeps burning for a moment.
  let speed=0;if(!quiet&&mouse.seen){const dx=mouse.x-mouse.px,dy=mouse.y-mouse.py,d=Math.hypot(dx,dy);speed=d/dt;mouse.speed+=(speed-mouse.speed)*ease(9,dt);mouse.on+=(mouse.want-mouse.on)*ease(5,dt);
   if(mouse.want>.35)mouse.want=Math.max(.35,mouse.want-dt*.5);
   if(W&&d>.5){const n=Math.min(12,Math.ceil(d/(cell*.6))),v=clamp(speed/1300,.12,.8);for(let k=1;k<=n;k++)warm(mouse.px+dx*k/n,mouse.py+dy*k/n,cell*1.4,v*.95);wind=clamp(wind+dx/w*.55,-.7,.7);
    if(speed>900&&Math.random()<.55)ember(mouse.x,mouse.y,dx/dt*.16+(Math.random()-.5)*90,dy/dt*.16-60,3+Math.random()*6,.6+Math.random())}
   mouse.px=mouse.x;mouse.py=mouse.y}
  if(W&&!dim)fly(dt,t);
  // Heat left behind curls up and cools.
  if(!quiet){const up=3.4*dt,cool=Math.exp(-1.25*dt);
   for(let j=0;j<gh;j++){const side=(wind*5+amp*1.3*Math.sin(j*1.1+t*2.7))*dt,y=Math.min(gh-1.001,j+up),y0=y|0,fy=y-y0;for(let i=0;i<gw;i++){const x=clamp(i-side,0,gw-1.001),x0=x|0,fx=x-x0,q=y0*gw+x0;
    next[j*gw+i]=Math.max(0,((field[q]*(1-fx)+field[q+1]*fx)*(1-fy)+(field[q+gw]*(1-fx)+field[q+gw+1]*fx)*fy)*cool-.13*dt)}}[field,next]=[next,field]}
  while(shocks.length&&t-shocks[0].t>1.7)shocks.shift();
  if(quiet){field.fill(0);wind=0}
  // Every triangle.
  const L=Math.max(h,w*.5)*1.12,cs=[],sn=[],len=[],sway=[],lean=mouse.on*(touch()&&!quiet?1:0);
  for(let i=0;i<5;i++){const o=T[i];let a=o[2]+rot;if(lean>.02&&o[5]>.2&&!how[5]){let d=Math.atan2(mouse.y-o[1]*h,mouse.x-o[0]*w)-a;d=Math.atan2(Math.sin(d),Math.cos(d));a+=clamp(d,-1,1)*.28*lean*(W?1:.4)}
   if(i&&M[4]>.01)a-=(Math.cos(o[2])>0?1:-1)*M[4]*amp*(Math.sin(t*2.7-(i>2?.7:0))+.25);
   cs[i]=Math.cos(a);sn[i]=Math.sin(a);len[i]=Math.max(.01,o[5]*(.82+now*.42)*(1+amp*M[3]*(.13*Math.sin(t*1.25+i*2.1)+.08*Math.sin(t*3.1+i*4.7))));sway[i]=amp*(.1*Math.sin(t*.8+i*1.9)+.05*Math.sin(t*2.1+i))+wind*.5}
  const hot=amp*(1+now*1.6),lx=lean>.05?mouse.x:w*(.5+.55*Math.sin(t*.19)),ly=lean>.05?mouse.y:h*(.45+.4*Math.cos(t*.27)),R=Math.max(130,w*.13),up=quiet?1:ease(13,dt),down=quiet?1:ease(5.5,dt),rise=born*1.35,stir=.2+Math.min(.8,mouse.speed/900);
  for(let i=0,p=0,q=0,s=0;i<N;i++,p+=4,q+=5,s+=9){
   const x=shape[s+6],y=shape[s+7],r=rest[p];let m=-1,run=0;
   for(let k=0;k<5;k++){const o=T[k];if(o[4]<.03&&o[5]<.08)continue;const dx=(x-o[0]*w)/L,dy=(y-o[1]*h)/L,u=dx*cs[k]+dy*sn[k],uu=u>0?u:0;let v=dy*cs[k]-dx*sn[k];
    v-=o[3]*(1-uu*.5)+(o[6]+sway[k])*uu*uu+amp*M[2]*uu*.075*Math.sin(uu*9-t*(3.4+now*4)+k*2.3);const f=1-uu/len[k];
    if(u<0&&o[1]<.95)v=Math.hypot(u,v);if(f>0){const z=(1-(v<0?-v:v)/(o[4]*Math.pow(f,.7)))*(.55+.5*f);if(z>m){m=z;run=uu*7.4+o[2]*2}}}
   let a=m>0?.2+m*.8+(r-.5)*M[6]+Math.sin(t*rest[p+2]*(1+now*2.2)*1.35+rest[p+1])*(.05+hot*.07)+now*.12:r*.13+(m>-.6?(m+.6)*.12:0);
   // Heat runs along the tongues in waves, from the root out.
   if(m>0&&amp){const z=Math.sin(run-flow);a+=((z>0?z*z*z:0)-.12)*M[1]*amp*Math.min(1,m*2.5)}
   // Words sit on the left, so it burns lower there.
   const side=x/w,room=side>.62?1:side<.2?.4:.4+.6*(side-.2)/.42;if(a>.2)a=.2+(a-.2)*room;
   const fi=clamp(x/cell+.5,0,gw-1.001),fj=clamp(y/cell+.5,0,gh-1.001),i0=fi|0,j0=fj|0,b=j0*gw+i0,fx=fi-i0,fy=fj-j0,trail=(field[b]*(1-fx)+field[b+1]*fx)*(1-fy)+(field[b+gw]*(1-fx)+field[b+gw+1]*fx)*fy;
   a+=trail*(.45+.5*room)*(.75+r*.5);
   // Light: each triangle faces its own way, and flashes as the mouse passes.
   const gx=lx-x,gy=ly-y,gd=Math.sqrt(gx*gx+gy*gy)+1,g=(Math.cos(rest[p+1])*gx+Math.sin(rest[p+1])*gy)/gd;if(g>0&&!quiet)a+=g*g*.16/(1+gd*gd/(R*R*3.2));
   let px=0,py=0,size=1,turn=0;
   if(lean>.02&&gd<R&&W){const f=(1-gd/R),k=f*f*lean;px=-gx/gd*k*7;py=-gy/gd*k*7;size=1+k*.4;turn=k*stir*.5;a+=k*stir*.6*(.4+.6*room)}
   for(const c of shocks){const age=t-c.t,dx=x-c.x,dy=y-c.y,d=Math.sqrt(dx*dx+dy*dy)+1,z=(d-age*820)/70;if(z<2.4&&z>-2.4){const k=Math.exp(-z*z)*c.p*(1-age/1.7);px+=dx/d*k*30;py+=dy/d*k*30;turn+=k*.95;a+=k*.8*(.5+.5*room);size+=k*.1}}
   const fl=t-flipAt[i];if(fl>0&&fl<.75){const e=fl/.75;turn+=6.2832*(e*e*(3-2*e));a+=Math.sin(e*3.1416)*.3*room}
   if(born<1){const z=rise-(1-y/h)-r*.25;a=z<0?r*.1:a+Math.max(0,.5-z*1.4)*room;}
   if(dim&&a>.62)a=.62;if(a>cap[i])a=cap[i]+(rest[p+3]-.5)*.07;
   const was=heat[i];heat[i]=a=was+(a-was)*(a>was?up:down);
   D[q]=px;D[q+1]=py;D[q+2]=size;D[q+3]=a;D[q+4]=turn}
  // Embers leave where it's hottest.
  if(W&&!dim){let n=dt*(16+now*75)*born;while(n>Math.random()){n--;const i=Math.random()*N|0;if(heat[i]>.62)ember(shape[i*9+6],shape[i*9+7],(Math.random()-.5)*50+wind*160,-50-Math.random()*130*(1+now),3+Math.random()*7,1.2+Math.random()*2.2)}}
  bits.n=0;for(let i=0;i<MAX;i++){if(quiet||bits.age[i]>=bits.life[i])continue;bits.age[i]+=dt;const a=bits.age[i]/bits.life[i];if(a>=1)continue;
   bits.vx[i]+=(Math.sin(t*2.3+i)*70+wind*190)*dt;bits.vy[i]+=(-75-bits.vy[i]*.7)*dt;bits.vx[i]*=1-.9*dt;bits.x[i]+=bits.vx[i]*dt;bits.y[i]+=bits.vy[i]*dt;
   const o=bits.n*9,q=bits.n*5,f=Math.sin(Math.min(1,a*5)*1.57)*(1-a*a);sorted[o+6]=bits.x[i];sorted[o+7]=bits.y[i];for(let k=0;k<6;k++)sorted[o+k]=bits.shape[i*9+k];sorted[o+8]=bits.shape[i*9+8];
   bits.D[q]=0;bits.D[q+1]=0;bits.D[q+2]=bits.size[i]*f;bits.D[q+3]=(1.15-a*.75)*(.55+.45*clamp(bits.x[i]/w*1.6,0,1));
   // Behind the big words they glow low, so none looks like a dot in the version number.
   if(bits.x[i]>word[0]-6&&bits.x[i]<word[2]+6&&bits.y[i]>word[1]&&bits.y[i]<word[3])bits.D[q+3]=Math.min(.44,bits.D[q+3]);bits.D[q+4]=t*(3+i%5)+i;bits.n++}}
 const sorted=new Float32Array(MAX*9);

 // ---- Drawing: the graphics card, or a 2D canvas -----------------------------------------------------------------------
 let mode='',gl=null,cx=null,prog,buf,tier=Math.max(0,(kept.firetier|0)-1),sized=false;if(tier>4)tier=4;
 const LUT=Array.from({length:81},(_,n)=>{const v=n/64;let i=1;while(RAMP[i][0]<v&&i<RAMP.length-1)i++;const a=RAMP[i-1],b=RAMP[i],k=clamp((v-a[0])/(b[0]-a[0]),0,1);return `rgb(${[1,2,3].map(c=>Math.round(a[c]+(b[c]-a[c])*k)).join()})`});
 const VS=`#version 300 es
layout(location=0) in vec4 ab;layout(location=1) in vec4 cm;layout(location=2) in float axis;layout(location=3) in vec4 d;layout(location=4) in float turn;
uniform vec2 size;uniform vec4 ramp[8];flat out vec3 colour;
void main(){vec2 p=gl_VertexID==0?ab.xy:gl_VertexID==1?ab.zw:cm.xy;vec2 a=vec2(cos(axis),sin(axis));float c=cos(turn);
 p=(a*dot(p,a)+(p-a*dot(p,a))*c)*d.z+cm.zw+d.xy;gl_Position=vec4(p/size*vec2(2.,-2.)+vec2(-1.,1.),0.,1.);
 float v=clamp(d.w,0.,1.25)+(1.-abs(c))*.12*step(.2,d.w);vec3 k=ramp[0].yzw;for(int i=1;i<8;i++)k=mix(k,ramp[i].yzw,clamp((v-ramp[i-1].x)/(ramp[i].x-ramp[i-1].x),0.,1.));colour=k/255.;}`;
 const FS='#version 300 es\nprecision mediump float;flat in vec3 colour;out vec4 o;void main(){o=vec4(colour,1.);}';
 function program(){
  const make=(k,s)=>{const o=gl.createShader(k);gl.shaderSource(o,s);gl.compileShader(o);return o};prog=gl.createProgram();gl.attachShader(prog,make(gl.VERTEX_SHADER,VS));gl.attachShader(prog,make(gl.FRAGMENT_SHADER,FS));gl.linkProgram(prog);
  if(!gl.getProgramParameter(prog,gl.LINK_STATUS))throw new Error(gl.getProgramInfoLog(prog)||'link');gl.useProgram(prog);gl.uniform4fv(gl.getUniformLocation(prog,'ramp'),RAMP.flat());prog.size=gl.getUniformLocation(prog,'size');
  buf=[0,1].map(()=>{const vao=gl.createVertexArray(),a=gl.createBuffer(),b=gl.createBuffer();gl.bindVertexArray(vao);
   const at=(n,size,stride,off)=>{gl.enableVertexAttribArray(n);gl.vertexAttribPointer(n,size,gl.FLOAT,false,stride,off);gl.vertexAttribDivisor(n,1)};
   gl.bindBuffer(gl.ARRAY_BUFFER,a);at(0,4,36,0);at(1,4,36,16);at(2,1,36,32);gl.bindBuffer(gl.ARRAY_BUFFER,b);at(3,4,20,0);at(4,1,20,16);return{vao,a,b}});gl.clearColor(13/255,9/255,24/255,1)}
 const swap=()=>{const n=cv.cloneNode();watch.disconnect();cv.replaceWith(n);cv=n;gl=null;nogl=blank=true;watch.observe(n)};
 function open(){
  if(mode)return;
  if(!nogl)try{gl=cv.getContext('webgl2',{alpha:false,antialias:true,depth:false,stencil:false,powerPreference:'low-power',failIfMajorPerformanceCaveat:true});if(gl){program();mode='gl';return}}catch(e){swap()}
  // A canvas keeps the first kind of context it's given, so a failed one is replaced.
  cx=cv.getContext('2d',{alpha:false});mode=cx?'2d':'none';if(cx)tier=Math.max(2,tier)}
 cv.addEventListener('webglcontextlost',e=>{e.preventDefault();halt();mode='lost';setTimeout(()=>{if(mode==='lost'){mode='';swap();kick()}},4000)});
 cv.addEventListener('webglcontextrestored',()=>{if(mode==='lost')try{program();mode='gl';sized=false;blank=true;kick()}catch(e){mode='none'}});
 function resize(){
  const r=cv.getBoundingClientRect();left=r.left;top=r.top;dpr=devicePixelRatio;if(!r.width||!r.height)return;const px=Math.min(TIER[tier].px,Math.max(.5,devicePixelRatio||1),mode==='2d'?1:2,Math.sqrt(9e6/(r.width*r.height)));
  if(Math.abs(r.width-w)>.5||Math.abs(r.height-h)>.5){w=r.width;h=r.height;build();sized=false}
  const a=Math.max(1,Math.round(w*px)),b=Math.max(1,Math.round(h*px));if(cv.width!==a||cv.height!==b){cv.width=a;cv.height=b;blank=true}
  if(mode==='gl'&&!sized){gl.bindBuffer(gl.ARRAY_BUFFER,buf[0].a);gl.bufferData(gl.ARRAY_BUFFER,shape,gl.STATIC_DRAW);sized=true}}
 function put(b,n,d){gl.bindVertexArray(b.vao);gl.bindBuffer(gl.ARRAY_BUFFER,b.b);gl.bufferData(gl.ARRAY_BUFFER,d.subarray(0,n*5),gl.STREAM_DRAW);gl.drawArraysInstanced(gl.TRIANGLES,0,3,n)}
 function flat(s,d,n,seam){for(let i=0;i<n;i++){const o=i*9,q=i*5,z=d[q+2],c=Math.cos(d[q+4]),ax=Math.cos(s[o+8]),ay=Math.sin(s[o+8]),mx=s[o+6]+d[q],my=s[o+7]+d[q+1];cx.beginPath();
   for(let k=0;k<3;k++){const x=s[o+k*2],y=s[o+k*2+1],t=(x*ax+y*ay)*(1-c);cx.lineTo((ax*t+x*c)*z+mx,(ay*t+y*c)*z+my)}cx.closePath();cx.fillStyle=LUT[clamp(d[q+3]*64|0,0,80)];cx.fill();if(seam&&z>.97){cx.strokeStyle=cx.fillStyle;cx.stroke()}}}
 function paint(){blank=false;
  if(mode==='gl'){gl.viewport(0,0,cv.width,cv.height);gl.clear(gl.COLOR_BUFFER_BIT);gl.uniform2f(prog.size,w,h);put(buf[0],N,D);if(bits.n){gl.bindBuffer(gl.ARRAY_BUFFER,buf[1].a);gl.bufferData(gl.ARRAY_BUFFER,sorted.subarray(0,bits.n*9),gl.STREAM_DRAW);put(buf[1],bits.n,bits.D)}}
  else if(mode==='2d'){cx.setTransform(1,0,0,1,0,0);cx.fillStyle='#0d0918';cx.fillRect(0,0,cv.width,cv.height);cx.setTransform(cv.width/w,0,0,cv.height/h,0,0);cx.lineWidth=.8;flat(shape,D,N,true);flat(sorted,bits.D,bits.n,false)}}

 // ---- When to draw. Nothing is drawn while the window is hidden or the game runs, and less when nobody's looking --------------
 let raf=0,nap=0,last=0,prev=0,every=1,drew=false,hz=16.7,beat=[],took=[],from=0,slow=0,fine=0,pace=0,probe=null,playing=0;
 const halt=()=>{cancelAnimationFrame(raf);clearTimeout(nap);raf=nap=0},mid=l=>l.sort((x,y)=>x-y)[l.length>>1]||0;
 const lower=()=>{if(tier<TIER.length-1){tier++;slow=fine=0;keep('firetier',tier);resize();if(blank)paint()}};
 const rate=()=>{let f=TIER[tier].fps;if(mode==='2d')f=Math.min(dim?10:20,f);if(!document.hasFocus())f=Math.min(20,f);else if(!wild()||dim||clock>busyUntil&&now<.05)f=Math.min(30,f);return f};
 function loop(ms){
  raf=0;if(document.hidden||still()||off()||mode==='lost'||mode==='none')return;
  if(S.game&&S.game.on){if(!playing)playing=ms;if(ms-playing>2500)return}else playing=0;
  // The screen's own pace is read between two frames where the first drew nothing; only a frame drawn every time has to use the other kind.
  const d=prev?ms-prev:0;if(d&&d<60&&(!drew||every<2||d>hz*(every-.5)))hz+=(Math.max(3,d)-hz)*.08;prev=ms;drew=false;
  // Late twice: is it us or the screen? Six frames with nothing drawn tell.
  if(probe){raf=requestAnimationFrame(loop);if(d)probe.push(d);if(probe.length<7)return;const g=mid(probe.slice(1));probe=null;hz=g;last=ms-g;if(g*1.35<me.gap)lower();else{pace=g;slow=0}return}
  if(hz<pace*.7)pace=0;
  const r=1000/rate()/hz;if(Math.abs(r-every)>.55)every=Math.max(1,Math.floor(r+.4));
  const rest=last+every*hz-ms-hz*.5;if(rest>0){const z=rest-hz*1.5;if(z>5){prev=0;nap=setTimeout(()=>{nap=0;raf=requestAnimationFrame(loop)},z)}else raf=requestAnimationFrame(loop);return}
  raf=requestAnimationFrame(loop);drew=true;
  const gap=ms-last,dt=clamp(gap/1000,.004,.1);last=ms;clock+=dt;
  const dx=screenX-winX,dy=screenY-winY;if(dx||dy){winX=screenX;winY=screenY;if(Math.abs(dx)+Math.abs(dy)<900&&wild()){wind=clamp(wind-dx/w*2.4,-.8,.8);busyUntil=clock+1.5}}
  if(wild()&&!dim&&clock>nextForm&&me.level<.2){const l=who?[OWN[(who-1)%6],'wing']:TOUR;tour=(tour+1)%l.length;become(l[tour],w*(.55+Math.random()*.4),h*Math.random());nextForm=clock+(who?14:9)+Math.random()*3}
  // Between shapes it flares up now and then, by itself.
  if(wild()&&!dim&&clock>nextFlare){nextFlare=clock+3.5+Math.random()*4;const o=T[Math.random()*3|0],u=.15+Math.random()*.5,L=Math.max(h,w*.5)*o[5],x=o[0]*w+Math.cos(o[2]+rot)*u*L,y=o[1]*h+Math.sin(o[2]+rot)*u*L;warm(x,y,cell*(2+Math.random()*2),.75);if(spark.till<clock){spark.x=x;spark.y=y;spark.vx=(Math.random()-.5)*700;spark.vy=-500}spark.till=clock+3.2;wind=clamp(wind+(Math.random()-.5)*.7,-.7,.7);for(let k=0;k<9;k++)ember(x+(Math.random()-.5)*120,y+(Math.random()-.5)*90,(Math.random()-.3)*130,-90-Math.random()*190,4+Math.random()*8,1+Math.random()*1.6);busyUntil=Math.max(busyUntil,clock+1.6)}
  if(devicePixelRatio!==dpr)resize();
  const a=performance.now();step(dt);paint();took.push(performance.now()-a);
  // Too slow for a second or two, twice: one step down. The next start tries one step up again.
  if(gap<250&&document.hasFocus())beat.push(gap/(every*Math.min(hz,17)));if(!from)from=ms;if(took.length>=50||took.length>14&&ms-from>2500){const late=mid(beat)*every*Math.min(hz,17),cost=mid(took);me.cost=cost;me.gap=late;
   const heavy=cost>(mode==='gl'?7:16);
   if(beat.length>10&&(heavy||hz>Math.max(24,pace*1.3)&&TIER[tier].fps===60||late>Math.max(1000/rate(),pace)*1.6)){fine=0;if(++slow>1&&tier<TIER.length-1){if(heavy)lower();else probe=[]}}
   else{slow=0;if((mode==='2d'||rate()===TIER[tier].fps)&&++fine>11&&tier<(kept.firetier|0))keep('firetier',tier)}beat=[];took=[];from=0}}
 function kick(){
  const none=off();cv.hidden=none;document.body.classList.toggle('nofire',none);if(none){halt();return}
  open();resize();if(N)around();if(!N||mode==='lost'||mode==='none')return;
  if(still()){halt();const c=clock;clock=4;step(0);paint();clock=c;return}
  if(blank&&!document.hidden){step(.004);paint()}
  if(!raf&&!nap&&!document.hidden){last=performance.now();prev=0;raf=requestAnimationFrame(loop)}}
 function start(n,low){dim=!!low;if(n!==who){who=n;tour=0;nextForm=clock+(n?13:8);become(n?OWN[(n-1)%6]:'wing',mouse.seen?mouse.x:w*.7,mouse.seen?mouse.y:h)}kick()}
 function info(){return{mode,tier,n:N,form,level:now,bits:bits.n,cost:me.cost,gap:me.gap,hz,running:!!(raf||nap),rate:rate()}}

 const watch=new ResizeObserver(()=>kick());watch.observe(cv);
 document.addEventListener('visibilitychange',()=>{beat=[];took=[];from=0;probe=null;kick()});for(const e of ['focus','blur'])addEventListener(e,()=>{beat=[];took=[];from=slow=0;probe=null});
 calm.addEventListener('change',kick);forced.addEventListener('change',kick);
 addEventListener('pointermove',e=>{if(touch()&&N)point(e.clientX-left,e.clientY-top)},{passive:true});
 document.documentElement.addEventListener('pointerleave',()=>{mouse.want=0});
 addEventListener('pointerdown',e=>{if(touch()&&N)hit(e.clientX-left,e.clientY-top,e.target.closest('.slab')?1.25:.8)},{passive:true});
 const HOT='.tile,.news,.slab,.go,.b.main,.card,.facts button,#rail button,#tip';let over=null;
 addEventListener('pointerover',e=>{const o=e.target.closest&&e.target.closest(HOT);if(o&&o!==over)puff(o);over=o},{passive:true});
 addEventListener('focusin',e=>{if(e.target.matches(HOT)&&e.target.matches(':focus-visible,.usingpad :focus'))puff(e.target)});
 return me})();
