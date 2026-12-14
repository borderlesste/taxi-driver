// Marea GT. Body coordinates in metres, Y up, Z forward. Run with Node, no dependencies.
// Each draw group is a named glTF mesh. Unity supplies the moving wheels and lamp materials.
import {writeFileSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
import assert from 'node:assert/strict';

const {abs, min, max, sin, cos, sqrt, PI, pow, hypot} = Math, tau = 2*PI;
const lerp=(a,b,t)=>a+(b-a)*t, sat=x=>min(1,max(x,0)), sq=x=>x*x;
const mix=(a,b,t)=>a.map((v,i)=>lerp(v,b[i],t));
const add=(a,b)=>a.map((v,i)=>v+b[i]), sub=(a,b)=>a.map((v,i)=>v-b[i]);
const mul=(a,f)=>a.map(v=>v*f), dot=(a,b)=>a.reduce((d,v,i)=>d+v*b[i],0);
const norm=a=>mul(a,1/(hypot(...a)||1));
const cross=([a,b,c],[x,y,z])=>[b*z-c*y,c*x-a*z,a*y-b*x];
const U=[0,1,0], D=[0,-1,0], F=[0,0,1], R=[0,0,-1], X=[1,0,0];
const range=(n,a=0,b=1)=>Array.from({length:n+1},(_,i)=>lerp(a,b,i/n));
const axes={};
// One indexed mesh per finish. The clearcoat and glass finishes are bound by name in Unity.
const palette={
 Body:[0xff670e,.46,.22], Carbon:[0x242932,.39,.38], Trim:[0x12151a,.21,.37],
 Black:[0x07090b,.06,.64], Glass:[0x0b1823,.56,.095], Alloy:[0x66717b,.87,.25],
 Lens:[0x172636,.63,.16], Seats:[0x21252b,.04,.77], Inlay:[0xca440b,.25,.58],
 Tail:[0xcd140c,.18,.23,0xff1807], Brake:[0xb30508,.15,.23,0xff1006],
 DRL:[0xdcf6ff,.28,.18,0xd6eeff], Beam:[0xe0f0f5,.55,.2,0xc9e2ff],
 Reverse:[0x79848c,.62,.25], IndicatorL:[0x632407,.25,.33], IndicatorR:[0x632407,.25,.33],
 Blue:[0x124dde,.3,.4,0x155fff], Gauge:[0x101b24,.33,.34], Mirror:[0x384453,.38,.19],
 Steering:[0x1b1c20,.2,.52], SteeringTrim:[0x69727a,.79,.28], Mark:[0xff6500,.3,.3]
};
const sets=new Map();
function data(m) {
 assert(m in palette,m);
 if(!sets.has(m))sets.set(m,{v:[],n:[],uv:[],idx:[]});
 return sets.get(m);
}
// Smooth inside a panel, hard seams between stampings. Reference normal controls winding.
function grid(m,us,vs,fn,facing,tex=(u,v,p)=>[p[0]*2+p[1],p[2]*2+p[1]]) {
 if(typeof us==='number')us=range(us);
 if(typeof vs==='number')vs=range(vs);
 const {v,n,uv,idx}=data(m), start=v.length, w=us.length;
 for(const y of vs)for(const x of us) {
  const p=fn(x,y);
  assert(p.every(Number.isFinite),'invalid '+m);
  v.push(p);n.push([0,0,0]);uv.push(tex(x,y,p));
 }
 for(let j=0;j<vs.length-1;j++)for(let i=0;i<w-1;i++){
  const a=start+j*w+i,b=a+1,c=a+w+1,d=a+w;
  const ref=typeof facing==='function'?facing((us[i]+us[i+1])*.5,(vs[j]+vs[j+1])*.5):facing;
  for(let [h,l,r] of [[a,b,c],[a,c,d]]){
   let t=cross(sub(v[l],v[h]),sub(v[r],v[h]));
   if(hypot(...t)<1e-10)continue;
   if(dot(t,ref)<0){[l,r]=[r,l];t=mul(t,-1)}
   idx.push(h,l,r);
   for(const k of [h,l,r])n[k]=add(n[k],norm(t));
  }
 }
 for(let k=start;k<v.length;k++)n[k]=hypot(...n[k])>1e-6?norm(n[k]):U;
}
function quad(m,a,b,c,d,dir){grid(m,1,1,(u,v)=>mix(mix(a,b,u),mix(d,c,u),v),dir)}
function poly(m,ps,dir) {
 for(let i=2;i<ps.length;i++)quad(m,ps[0],ps[i-1],ps[i],ps[0],dir);
}
function box(m,o,size,rot=p=>p) {
 for(let a=0;a<3;a++)for(let s of [-1,1]){
  const d=[0,0,0];d[a]=s;
  grid(m,1,1,(u,v)=>{
   let p=d.map(x=>x*.5);p[(a+1)%3]=u-.5;p[(a+2)%3]=v-.5;
   return add(o,rot(p.map((x,i)=>x*size[i])));
  },rot(d));
 }
}
function rod(m,a,b,r,r2=r,n=8) {
 const z=norm(sub(b,a)),x=norm(cross(z,abs(z[1])<.97?U:X)),y=cross(z,x);
 const normal=t=>add(mul(x,cos(t)),mul(y,sin(t)));
 grid(m,range(n,0,tau),1,(t,f)=>add(mix(a,b,f),mul(normal(t),lerp(r,r2,f))),normal);
}
function pipe(m,p,r,n=6){for(let i=1;i<p.length;i++)rod(m,p[i-1],p[i],r,r,n)}
function profile(t,keys,k) {
 let i=0;
 while(i<keys.length-2 && t>keys[i+1][0])i++;
 const a=keys[i],b=keys[i+1],h=b[0]-a[0],u=sat((t-a[0])/h);
 function tangent(j){
  const p=keys[max(0,j-1)],q=keys[j],r=keys[min(keys.length-1,j+1)];
  if((r[k]-q[k])*(q[k]-p[k])<=0 && j>0 && j<keys.length-1)return 0;
  return (r[k]-p[k])/(r[0]-p[0]);
 }
 return lerp(a[k],b[k],u*u*(3-2*u))+u*(1-u)*h*((1-u)*tangent(i)-u*tangent(i+1));
}
// Longitudinal stations. z, half-beam, fender ridge, centre height, spine half-width.
const K=[
 [-2.22,.88,.728,.811,.524],[-2.06,.962,.782,.83,.537],[-1.72,.992,.828,.864,.55],
 [-1.32,1.008,.852,.953,.565],[-1.03,.991,.840,1.07,.605],[-.764,.952,.821,1.147,.624],
 [-.465,.934,.80,1.182,.638],[-.22,.919,.786,1.19,.641],[.04,.911,.768,1.157,.65],
 [.245,.91,.756,1.072,.666],[.64,.925,.744,.884,.705],[.97,.952,.749,.748,.745],
 [1.305,.97,.821,.686,.59],[1.604,.956,.735,.611,.566],[1.88,.932,.579,.544,.53],
 [2.115,.882,.484,.476,.467],[2.25,.776,.397,.412,.434]
];
const width=z=>profile(z,K,1),ridge=z=>profile(z,K,2),high=z=>profile(z,K,3),spine=z=>profile(z,K,4);
const canopy=z=>sat(min((z+1.73)*2.15,(1.09-z)*4));
const bulge=z=>max(0,1-sq((abs(z)-1.31)/.61));
const seam=z=>ridge(z)-.045-.011*bulge(z);
const fore=z=>sat((z-1.82)/.43),aft=z=>sat((-z-1.86)/.36);
const distance=(z,x)=>z - fore(z)*(.121*x*x+.015*x) + aft(z)*.065*x*x;
function center(s,z,u){
 const x=spine(z)*u;
 const crease=pow(max(0,1-sq((z-1.339)/.481)),2);
 return [s*x,high(z)-(.013+.034*canopy(z))*u*u+crease*(.062+.039*u*u),distance(z,x)];
}
function glassBase(s,z){
 const x=width(z)*(.849-.038*bulge(z));
 return [s*x,ridge(z)-.027-.018*bulge(z),distance(z,x)];
}
function windowSide(s,z,v){
 let p=mix(center(s,z,1),glassBase(s,z),v);
 p[0]+=s*.024*sin(PI*v)*canopy(z);
 p[1]+=(.011+.025*canopy(z))*sin(PI*v);
 return p;
}
const wheelZ=1.31, radius=.345, archR=.387;
function arch(z){
 const d=abs(abs(z)-wheelZ);
 if(d>=archR+.036)return .139;
 if(d>archR)return lerp(.345,.139,(d-archR)/.036);
 return .345+sqrt(max(0,archR*archR-d*d));
}
function shoulder(s,z,v){
 const q=glassBase(s,z);
 let x=lerp(abs(q[0]),width(z),sin(v*PI*.5));
 let h=lerp(q[1],ridge(z),sin(v*PI*.5))-.048*pow(v,4)+.017*bulge(z)*sin(PI*v);
 return [s*x,h,distance(z,x)];
}
function skin(s,z,v){
 const w=width(z),a=arch(z),t=shoulder(s,z,1);
 const pinch=sat(1-pow(abs(z+.07)/1.02,4));
 const x=w-(1-v)*(.025+pinch*.028)-.038*pinch*sin(PI*v)+.015*bulge(z)*(1-v)
   + .024*sin(v*PI)*(1-.6*pinch)+.019*pinch*sin(2*PI*v);
 return [s*x,lerp(a,t[1],v),distance(z,x)];
}
let slices=[...range(78,-2.22,2.25),...K.map(k=>k[0]),-1.54,-.88,-.71,-.63,.085,.135,.975,1.035,1.93,2.06];
for(const s of [-1,1]){
 for(const a of range(32,0,PI))slices.push(s*wheelZ+archR*cos(a));
 for(let k of [-1,1])slices.push(s*wheelZ+k*(archR+.036));
}
slices=slices.sort((a,b)=>a-b).filter((x,i,a)=>!i||x-a[i-1]>.00002);
const panel=(a,b)=>[a,...slices.filter(z=>z>a+.00001&&z<b-.00001),b];
for(const s of [-1,1]) {
 const out=[s,0,0];
 for(const [a,b,m] of [[-2.22,-1.54,'Body'],[-1.54,-.71,'Glass'],[-.71,.135,'Body'],[.135,.975,'Glass'],[.975,2.06,'Carbon'],[2.06,2.25,'Body']]){
  grid(m,panel(a,b),9,(z,u)=>center(s,z,u),U);
 }
 // Body-colour rails, side glazing surrounded by a rubber gasket, V-shaped C pillar.
 grid('Body',slices,8,(z,u)=>windowSide(s,z,u),[s,1,0]);
 function sideLight(u,v,edge) {
  const z=lerp(lerp(-.648,-1.028,v),lerp(.108,.859,v),u);
  const p=windowSide(s,z,lerp(.094,.89,v));
  p[0]+=edge*s;p[1]+=.28*edge;
  return p;
 }
 grid('Trim',25,6,(u,v)=>sideLight(u,v,.011),out);
 for(const [a,b] of [[.022,.211],[.238,.974]])
  grid('Glass',range(20,a,b),range(7,.059,.954),(u,v)=>sideLight(u,v,.018),out);
 grid('Body',slices,7,(z,u)=>shoulder(s,z,u),[s,.8,0]);
 grid('Body',slices,[0,.06,.18,.68,.86,.98,1],(z,v)=>skin(s,z,v),out);
 // Roll the cut edge into a dark wheel well rather than drawing a disk over a flat side.
 for(const axle of [-1,1]){
  const z0=axle*wheelZ,a=z0-archR-.036,b=z0+archR+.036;
  grid('Black',panel(a,b),1,(z,v)=>{
   const p=skin(s,z,0);p[0]=lerp(p[0],s*.48,v);p[1]-=.004*v;return p;
  },(z)=>[0,radius-arch(z),z0-z]);
  grid('Black',panel(a,b),1,(z,v)=>[s*.48,lerp(.137,arch(z),v),z],out);
  const rim=range(30,0,PI).map(t=>skin(s,z0+archR*cos(t),0));
  pipe('Body',rim,.012,6);
 }
 // Lower sills, carbon blade and a recessed triangular extraction vent.
 const skirt=[[-.93,.144,.953],[-.742,.221,.951],[.734,.161,.925],[.924,.142,.935]];
 const side=(z,y,x)=>[s*x,y,z];
 const blade=skirt.map(a=>side(...a));
 poly('Body',blade,out);
 box('Carbon',side(0,.119,.933),[.094,.046,1.79]);
 box('Blue',side(.005,.104,.963),[.01,.009,1.72]);
 const scoop=[[-.916,.173,.962],[-.666,.514,.965],[-.294,.618,.921],[-.57,.239,.96]];
 const inner=[[-.861,.209,.969],[-.655,.47,.967],[-.40,.561,.951],[-.605,.269,.964]];
 const A=scoop.map(a=>side(...a)),B=inner.map(a=>side(...a));
 for(let i=0;i<4;i++){const j=(i+1)%4;quad(i===0?'Body':'Carbon',A[i],A[j],B[j],B[i],out)}
 poly('Black',B,out);
 // The exit of the rear diffuser curves into the fender.
 const wrap=(u,v,h)=>{
  const p=skin(s,lerp(-2.22,lerp(-1.838,-2.106,v),u),lerp(.005,.735-.24*u,v));
  p[0]+=s*h;return p;
 };
 grid('Carbon',12,6,(u,v)=>wrap(u,v,.006),out);
 for(const h of [.23,.45,.67])pipe('Trim',range(9,0,.85).map(u=>wrap(u,h,.012)),.012);
 // Door shut lines follow the same surface as the side panels.
 for(const [u,v,y0,y1] of [[-.42,-.285,.994,.184],[.785,.697,.995,.132]]){
  const path=range(13).map(t=>{
   const p=skin(s,lerp(u,v,t),lerp(y0,y1,t));p[0]+=.002*s;return p;
  });
  pipe('Trim',path,.0036,5);
 }
 const handle=skin(s,-.235,.885);handle[0]+=.004*s;
 box('Trim',handle,[.012,.026,.143]);box('Body',add(handle,[.006*s,.002,0]),[.012,.017,.133]);
 // Mirrors on a swept stalk. Rear surface is satin alloy.
 rod('Carbon',side(.612,.722,.842),side(.508,.815,1.054),.031,.022);
 const c=side(.497,.829,1.044);
 grid('Body',range(18,0,tau),range(8,-.48*PI,.48*PI),(a,f)=>add(c,[.132*cos(f)*sin(a),.054*sin(f),.085*cos(a)*cos(f)]),
 (a,f)=>[sin(a)*cos(f),sin(f),cos(a)*cos(f)]);
 grid('Alloy',range(20,0,tau),range(2,.001,1),(a,t)=>add(c,[.103*t*cos(a),.039*t*sin(a),-.074-.014*(1-t*t)]),R);
 // Front corner lights and hood panel shut lines.
 const hoodEdge=panel(.975,2.06).map(z=>add(center(s,z,1),[0,.002,0]));
 pipe('Trim',hoodEdge,.0045,5);
 const pLamp=(u,v,off)=>{
  const z=lerp(1.625,2.092,u);
  let p=windowSide(s,z,lerp(.12+.66*pow(1-u,2),.96-.2*u,v));
  return add(p,[.002*s,off,.002]);
 };
 grid('Lens',18,5,(u,v)=>pLamp(u,v,.011),U);
 for(const path of [[[.07,.81],[.736,.82],[.934,.17]],[[.35,.72],[.61,.18]]])
  for(let j=1;j<path.length;j++)pipe('DRL',range(7).map(t=>pLamp(...mix(path[j-1],path[j],t),.023)),.009);
 pipe('Beam',range(7,.30,.76).map(u=>pLamp(u,.47,.022)),.017);
 pipe(s<0?'IndicatorL':'IndicatorR',range(8,.15,.69).map(u=>pLamp(u,.98,.023)),.007);
 // Inset vents alongside the engine cover, with louvres.
 for(let k=0;k<6;k++) {
  const z=-1.45+.096*k;
  grid('Black',range(2,z,z+.061),range(5,.045,.514),(t,v)=>add(windowSide(s,t,v),[.004*s,.006,0]),[s,1,0]);
 }
 for(let k=0;k<5;k++){
  const z=-1.5+k*.118;
  grid('Carbon',range(2,z,z+.035),8,(t,u)=>add(center(s,t,u),[0,.012,0]),U);
 }
}
box('Black',[0,.154,0],[1.32,.058,4.21]);

// Front and rear fascias. Wrap both ends around the same silhouette as the wings.
for(const s of [-1,1]) {
 for(const front of [true,false]){
  const dir=front?F:R,z=front?2.25:-2.22,w=width(z);
  function cap(p,v){
   const x=abs(p[0]);
   const y=lerp(.139,p[1],v),t=x*lerp((w-.025)/w,1,v);
   return [s*t,y,distance(z,t)];
  }
  const ends=[u=>center(s,z,u),u=>windowSide(s,z,u),u=>shoulder(s,z,u)];
  for(const end of ends)grid('Body',12,3,(u,v)=>cap(end(u),v),dir);
  const pt=(x,y,k=0)=>[s*x,y,distance(z,x)+(front?1:-1)*(.009+k)];
  const face=(m,arr,k=0)=>poly(m,arr.map(([x,y])=>pt(x,y,k)),dir);
  const stripe=(m,arr,r,k)=>pipe(m,arr.map(([x,y])=>pt(x,y,k)),r);
  if(front){
   // Splitter, central radiator with honeycomb-like ribs, satin-edged corner intakes.
   face('Black',[[0,.115],[0,.327],[.46,.314],[.323,.127]],.008);
   face('Black',[[.405,.13],[.542,.338],[.789,.385],[.818,.132]],.012);
   for(let k=0;k<6;k++){
    const x=.043+k*.052;
    stripe('Trim',[[x,.144],[x+.043,.305]],.006,.018);
   }
   face('Trim',[[0,.1],[0,.149],[.395,.16],[.861,.131],[.839,.082],[.322,.108]],.038);
   face('Body',[[.286,.125],[.48,.337],[.521,.343],[.371,.148]],.03);
   face('Carbon',[[.524,.18],[.775,.346],[.791,.3],[.613,.165]],.041);
   stripe('Alloy',[[.016,.119],[.314,.116],[.842,.104]],.006,.051);
   stripe('DRL',[[.57,.348],[.795,.397]],.012,.018);
   const a=[s*.81,.137,2.19],b=[s*.955,.139,1.75];
   quad('Carbon',a,b,add(b,[-s*.16,0,0]),add(a,[-s*.14,0,0]),U);
   pipe('Carbon',[a,b],.023);
  } else {
   // Full-width negative space, raised light blades, central twin exhaust and diffuser.
   face('Carbon',[[0,.712],[.735,.711],[.894,.555],[.839,.124],[0,.124]],.003);
   face('Black',[[0,.563],[.638,.566],[.812,.351],[.65,.226],[0,.224]],.019);
   face('Body',[[.64,.498],[.77,.518],[.864,.55],[.882,.29],[.753,.427]],.04);
   for(let j=0;j<4;j++)stripe('Trim',[[.02,.285+j*.052],[.688-j*.024,.29+j*.052]],.007,.033);
   face('Lens',[[0,.71],[.742,.724],[.879,.548],[.642,.525],[.555,.572],[0,.57]],.038);
   stripe('Tail',[[.156,.645],[.369,.653],[.689,.656],[.798,.562]],.015,.063);
   stripe('Tail',[[.605,.654],[.69,.588],[.798,.562]],.011,.063);
   stripe('Brake',[[.395,.619],[.62,.62],[.713,.563]],.014,.063);
   stripe('Brake',[[0,.708],[.283,.708]],.009,.048);
   stripe(s<0?'IndicatorL':'IndicatorR',[[.665,.689],[.728,.689],[.815,.602]],.011,.053);
   stripe('Reverse',[[.469,.528],[.609,.528]],.012,.061);
   face('Carbon',[[0,.29],[.53,.29],[.816,.36],[.866,.163],[.652,.09],[0,.088]],.055);
   face('Black',[[0,.254],[.449,.251],[.692,.288],[.767,.147],[0,.128]],.068);
   for(const x of [.185,.398,.622]){
    box('Trim',pt(x,.163,.032),[.019,.146,.148]);
    stripe('Alloy',[[x,.109],[x,.224]],.003,.106);
   }
   stripe('Alloy',[[0,.103],[.58,.104],[.82,.151]],.006,.089);
   // Rolled exhaust tips with a recessed, dark bore.
   const tip=pt(.352,.422,.087), rim=(a,r,d)=>add(tip,[r*cos(a),r*sin(a),d]);
   grid('Alloy',range(30,0,tau),1,(a,v)=>rim(a,.086,.082*v),a=>[cos(a),sin(a),0]);
   grid('Alloy',range(30,0,tau),1,(a,v)=>rim(a,.086-.012*v,0),R);
   grid('Black',range(30,0,tau),1,(a,v)=>rim(a,.073*v,.015),R);
   grid('Trim',range(30,0,tau),1,(a,v)=>rim(a,.074,.016*v),a=>[-cos(a),-sin(a),0]);
   // Floating tail lip with two compact uprights.
   const spoiler=(u,v,h)=>[s*u*.839,.843+.021*v-.029*u*u+h,-2.277+.133*v+.074*u*u];
   grid('Body',12,3,(u,v)=>spoiler(u,v,0),U);
   grid('Carbon',12,3,(u,v)=>spoiler(u,v,-.026),D);
   grid('Body',12,1,(u,v)=>spoiler(u,0,-.026*v),R);
   grid('Body',12,1,(u,v)=>spoiler(u,1,-.026*v),F);
   grid('Carbon',1,1,(u,v)=>spoiler(1,u,-.026*v),[s,0,0]);
   box('Trim',[s*.545,.805,-2.146],[.077,.064,.085]);
  }
 }
}
box('Carbon',[0,.408,-2.293],[.469,.157,.024]);
// Cockpit. Interior faces are separate from the one-sided exterior glass.
box('Seats',[0,.317,.055],[1.6,.085,1.85]);
// Rolled dashboard pad, leather seam, air registers and an instrument binnacle.
box('Trim',[0,.591,.67],[1.46,.111,.434]);
grid('Seats',24,12,(u,v)=>{
 const t=u*2-1;
 return [.769*t,.627+.105*sin(v*PI*.84)+.031*t*t,.399+.521*v-.075*t*t];
},[0,1,-1]);
grid('Seats',24,2,(u,v)=>{
 const t=u*2-1;
 return [.769*t,.605+.05*v+.031*t*t,.398+.023*v-.075*t*t];
},R);
pipe('Inlay',range(32,-1,1).map(t=>[.766*t,.651+.031*t*t,.417-.075*t*t]),.0035);
for(const s of [-1,1]) {
 // Seal the cowl up to the bottom of the windshield, beyond the upper dash.
 grid('Trim',20,6,(u,v)=>mix([s*.767*u,.706+.016*u*u,.714],center(s,.975,u),v),[0,1,-.3]);
 grid('Seats',10,3,(u,v)=>mix([s*.764,.681,.784],windowSide(s,.975,u),v),[-s,1,0]);
}
for(const x of [-.673,-.073,.073,.673]){
 const z=.381-.078*x*x;
 box('Alloy',[x,.638,z],[.108,.057,.018]);
 box('Black',[x,.638,z-.004],[.101,.052,.022]);
 for(let j=-1;j<=1;j++)box('Trim',[x,.638+.012*j,z-.018],[.091,.004,.009]);
}
box('Black',[0,.551,.568],[1.494,.249,.239]);
box('Inlay',[0,.614,.437],[1.46,.014,.019]);
box('Trim',[-.366,.74,.454],[.412,.172,.076]);
box('Black',[-.366,.768,.412],[.381,.108,.018]);
grid('Gauge',1,1,(u,v)=>[lerp(-.548,-.184,u),.73+.088*v,.401],R,(u,v)=>[u,1-v]);
grid('Carbon',24,8,(u,v)=>{
 const t=2*u-1;return [-.366+.225*t,.849-.035*pow(t,6)-.114*v*v,.36+.259*v+.046*t*t];
},[0,1,-.3]);
// The inside roof and windscreen surround form one continuous frame.
grid('Seats',24,8,(u,v)=>{
 const t=2*u-1,z=lerp(-.52,-.046,v);
 return [.647*t,high(z)-.043-.044*t*t,z];
},D);
grid('Trim',24,2,(u,v)=>{
 const t=2*u-1;return [.647*t,high(-.046)-.043-.044*t*t-.013*v,-.046+.014*v];
},[0,-1,1]);
rod('Trim',[-.091,1.127,-.045],[-.091,1.088,.151],.012,.008,10);
box('Trim',[-.091,1.061,.193],[.22,.066,.019]);
grid('Mirror',1,1,(u,v)=>[lerp(-.194,.012,u),1.034+.054*v,.182],R,(u,v)=>[1-u,1-v]);
box('Trim',[0,.427,.016],[.24,.23,1.1]);
for(const s of [-1,1]){
 const rot=([x,y,z])=>[x,y*.981+z*.194,z*.981-y*.194];
 const mid=s*.37;
 box('Seats',[mid,.364,-.257],[.53,.136,.537]);
 box('Seats',[mid,.683,-.525],[.459,.644,.117],rot);
 box('Black',[mid,.963,-.576],[.271,.176,.106],rot);
 for(const b of [-1,1])box('Inlay',[mid+.205*b,.669,-.479],[.043,.476,.108],rot);
 // Thick A-pillars extend all the way from the headliner into the dash.
 const frame=[...range(4,-.19,.023),...range(20,.04,.921)].map(z=>{
  const p=center(s,z,1);p[0]-=s*.012;p[1]-=.054;return p;
 });
 pipe('Seats',frame,.037,10);
 pipe('Trim',frame.map(p=>add(p,[-s*.033,0,-.011])),.009,6);
 box('Trim',[s*.756,.688,-.067],[.099,.065,1.53]);
 box('Seats',[s*.775,.49,-.07],[.065,.434,1.53]);
}
const steer=[-.366,.655,.193];axes.Steering=axes.SteeringTrim=axes.Mark=steer;
function wheel(a,b){
 const r=.167+.017*cos(b);return add(steer,[r*cos(a),max(-.146,r*sin(a)),.017*sin(b)]);
}
grid('Steering',range(48,0,tau),range(10,0,tau),wheel,(a,b)=>[cos(a)*cos(b),sin(a)*cos(b),sin(b)]);
for(const d of [-1,1])pipe('SteeringTrim',[steer,add(steer,[d*.079,0,0]),add(steer,[d*.16,.025,0])],.016,10);
rod('Steering',steer,add(steer,[0,-.143,0]),.029,.022);
rod('Steering',add(steer,[0,0,.024]),add(steer,[0,0,-.026]),.063,.049,24);
grid('Steering',range(24,0,tau),1,(a,t)=>add(steer,[t*.05*cos(a),t*.05*sin(a),-.026]),R);
box('Mark',add(steer,[0,.166,-.002]),[.018,.036,.035]);

// Standards-compliant GLB with authoring coordinates mirrored in X for the Unity glTF importer.
const gltf={asset:{version:'2.0',generator:'Taxi-Driver Marea GT'},scene:0,scenes:[{nodes:[]}],nodes:[],meshes:[],materials:[],accessors:[],bufferViews:[],buffers:[]};
const chunks=[];let size=0;
function append(buf){
 const offset=size;chunks.push(buf);size+=buf.byteLength;
 if(size%4){const padding=Buffer.alloc(4-size%4);chunks.push(padding);size+=padding.length}
 return offset;
}
function write(array,type,dim,target,extents=false) {
 const bytes=Buffer.from(array.buffer),byteOffset=append(bytes);
 const view=gltf.bufferViews.push({buffer:0,byteOffset,byteLength:bytes.length,target})-1;
 const a={bufferView:view,componentType:array instanceof Uint16Array?5123:5126,type,count:array.length/dim};
 if(extents){
   a.min=Array(dim).fill(Infinity);a.max=Array(dim).fill(-Infinity);
   array.forEach((v,k)=>{const j=k%dim;a.min[j]=min(a.min[j],v);a.max[j]=max(a.max[j],v)});
 }
 return gltf.accessors.push(a)-1;
}
const mirror=([x,y,z])=>[-x,y,z], linear=c=>[16,8,0].map(s=>pow(((c>>s)&255)/255,2.2));
let count=0;
for(const [name,{v,n,uv,idx}] of sets){
 assert(v.length<65536&&idx.every(i=>i>=0&&i<v.length));
 const [col,metallicFactor,roughnessFactor,emission]=palette[name];
 const mat={name,pbrMetallicRoughness:{baseColorFactor:[...linear(col),1],metallicFactor,roughnessFactor}};
 if(emission)mat.emissiveFactor=linear(emission);
 const material=gltf.materials.push(mat)-1;
 const origin=axes[name]||[0,0,0];
 const attributes={
  POSITION:write(new Float32Array(v.flatMap(p=>mirror(sub(p,origin)))),'VEC3',3,34962,true),
  NORMAL:write(new Float32Array(n.flatMap(mirror)),'VEC3',3,34962),
  TEXCOORD_0:write(new Float32Array(uv.flat()),'VEC2',2,34962)
 };
 const indices=write(new Uint16Array(idx.reverse()),'SCALAR',1,34963);
 const mesh=gltf.meshes.push({name,primitives:[{attributes,indices,material}]})-1;
 gltf.scenes[0].nodes.push(gltf.nodes.push({name,mesh,translation:mirror(origin)})-1);
 count+=idx.length/3;
}
gltf.buffers=[{byteLength:size}];
const json=Buffer.from(JSON.stringify(gltf));
const padded=Buffer.concat([json,Buffer.alloc((4-json.length%4)%4,32)]);
const words=(...values)=>Buffer.from(new Uint32Array(values).buffer);
const result=Buffer.concat([words(0x46546c67,2,padded.length+size+28,padded.length,0x4e4f534a),padded,words(size,0x004e4942),...chunks]);
const path=fileURLToPath(new URL('../Assets/TaxiDriver/Resources/Models/MareaGT.glb',import.meta.url));
writeFileSync(path,result);
console.log('MareaGT.glb',gltf.nodes.length,'meshes',count,'triangles',result.length,'bytes');
