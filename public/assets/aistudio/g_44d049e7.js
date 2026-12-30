import * as T from 'three';
const W=1600,H=900;let s=5;const R=()=>{s=(s*16807)%2147483647;return s/2147483647},rr=(a,b)=>a+(b-a)*R();
const r=new T.WebGLRenderer({antialias:true,preserveDrawingBuffer:true});r.setPixelRatio(2);r.setSize(W,H);r.outputColorSpace=T.LinearSRGBColorSpace;document.body.style.margin=0;document.body.appendChild(r.domElement);T.ColorManagement.enabled=false;
const S=new T.Scene(),cam=new T.PerspectiveCamera(56,W/H,.1,1500);
const AIR=`
float hs(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
float ns(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);return mix(mix(hs(i),hs(i+vec2(1,0)),f.x),mix(hs(i+vec2(0,1)),hs(i+vec2(1,1)),f.x),f.y);}
float fb(vec2 p){return ns(p)*.5+ns(p*2.03+7.)*.27+ns(p*4.1+3.)*.15+ns(p*8.3)*.08;}
vec3 air(vec3 d){float x=d.x/max(.2,-d.z);float a=smoothstep(-.75,.55,x);
 vec3 lo=mix(vec3(.98,.70,.58),vec3(.36,.80,.86),a),mi=mix(vec3(.99,.80,.66),vec3(.42,.80,.88),a),hi=mix(vec3(.80,.58,.70),vec3(.16,.50,.76),a);
 float y=d.y;vec3 c=mix(lo,mi,smoothstep(0.,.14,y));c=mix(c,hi,smoothstep(.10,.62,y));
 float g=exp(-pow(length(vec2((x+.42)*1.1,(y-.16)*1.7)),2.)*7.);return mix(c,vec3(1.,.93,.76),g*.8);}
vec3 fog(vec3 c,vec3 w){vec3 v=w-cameraPosition;float d=length(v);v/=d;float f=1.-exp(-pow(max(d-7.,0.)*.0215,1.15));float l=exp(-max(w.y+.6,0.)*.30)*smoothstep(10.,46.,d)*.62;
 vec3 a=air(vec3(v.x,max(v.y,.0)*.7+.02,v.z));vec3 deep=mix(a*vec3(.80,.66,.80),a*vec3(.38,.80,1.),smoothstep(-.55,.35,v.x/max(.2,-v.z)));
 vec3 k=mix(deep,a,smoothstep(.55,1.,f));c=mix(c,k,f);return mix(c,mix(a,vec3(.62,.90,.92),.25),l*(1.-f*.4));}
vec3 gcol(vec2 p){float a=fb(p*.16),b=fb(p*.55+9.);vec3 c=mix(vec3(.07,.20,.27),vec3(.13,.33,.30),smoothstep(.3,.65,a));c=mix(c,vec3(.30,.38,.22),smoothstep(.45,.75,b)*.55);
 vec2 q=vec2(dot(p,vec2(.83,-.55)),dot(p,vec2(.55,.83)));float su=smoothstep(.50,.66,fb(vec2(q.x*.055+2.,q.y*.36)))*smoothstep(3.,-6.,p.y)*smoothstep(9.,-3.,p.x);c=mix(c,vec3(.80,.56,.34),su*.62);return c;}`;
const river=z=>[8.6+3.2*Math.sin(z*.06+.3)-Math.max(0,-z-18)*.16,4.2+Math.max(0,-z)*.055];
const ss=(x,a,b)=>T.MathUtils.smoothstep(x,a,b);
const hy=(x,z)=>{let h=Math.sin(x*.13+1)*Math.cos(z*.11)*.7+Math.sin(x*.05-z*.07)*.9+.35*Math.sin(x*.45+z*.3)*Math.sin(z*.38);h*=.3+.7*ss(Math.hypot(x+3,z+15),5,16);h+=ss(-x,14,60)*7+ss(x,30,80)*9;h-=ss(x,1.5,6)*ss(z,-22,-6)*.75;const [c,w]=river(z),d=Math.abs(x-c)/w;return T.MathUtils.lerp(-1.7,h,ss(d,.8,1.35))};
const V='varying vec3 w;varying vec2 u;varying vec3 n;varying vec3 tn;varying float rn;\n';
const vs=V+`void main(){vec4 p=vec4(position,1.);vec3 q=normal;tn=vec3(1.);rn=0.;
#ifdef USE_INSTANCING
p=instanceMatrix*p;q=mat3(instanceMatrix)*q;rn=fract(instanceMatrix[3][0]*3.7+instanceMatrix[3][2]*1.3);
#endif
#ifdef USE_INSTANCING_COLOR
tn=instanceColor;
#endif
w=(modelMatrix*p).xyz;n=normalize(mat3(modelMatrix)*q);u=uv;gl_Position=projectionMatrix*viewMatrix*vec4(w,1.);}`;
const mat=(body,o={})=>{const {uniforms={},...p}=o;return new T.ShaderMaterial({vertexShader:vs,fragmentShader:V+AIR+'uniform sampler2D map;uniform vec3 base;\n'+body,uniforms:{map:{value:null},base:{value:new T.Vector3(1,1,1)},...uniforms},side:T.DoubleSide,...p})};
const cv=(w,h,f)=>{const c=document.createElement('canvas');c.width=w;c.height=h;f(c.getContext('2d'));const t=new T.CanvasTexture(c);t.colorSpace=T.NoColorSpace;t.anisotropy=8;return t};
const rgb=(a,o=1)=>`rgba(${a.map(v=>Math.max(0,Math.min(255,v))|0).join()},${o})`,mx=(a,b,t)=>a.map((v,i)=>v+(b[i]-v)*t);
// sky
{const m=new T.Mesh(new T.SphereGeometry(900,48,32),mat(`void main(){vec3 d=normalize(w-cameraPosition);vec3 c=air(d);vec2 p=vec2(d.x/max(.2,-d.z),d.y);float k=smoothstep(.52,.72,fb(vec2(p.x*2.2+p.y*1.5,p.y*11.)))*smoothstep(.12,.3,p.y);c=mix(c,mix(vec3(1.,.86,.76),vec3(.55,.88,.92),smoothstep(-.6,.5,p.x)),k*.55);gl_FragColor=vec4(c,1.);}`,{depthWrite:false,depthTest:false}));m.renderOrder=-10;m.frustumCulled=false;S.add(m)}
// ---- painted trees
function tree(seed,bare,wide){return cv(640,1536,x=>{s=seed;const cx=320,top=26,bot=1530,lean=rr(-16,16);const tx=t=>cx+lean*Math.sin(t*2.6)+5*Math.sin(t*13);const Y=t=>bot+(top-bot)*t;
 const trunk=()=>{for(let i=0;i<260;i++){const t=i/260,w=17*(1-t)**.8+1.5;x.fillStyle=rgb(mx([26,28,58],[40,46,76],R()));x.fillRect(tx(t)-w,Y(t)-7,w*2,8);x.fillStyle=rgb([150,96,92],.55);if(R()<.75)x.fillRect(tx(t)-w,Y(t)-6,w*rr(.25,.7),6)}};
 for(let i=0;i<16;i++){const t=rr(.06,bare+.12),d=R()<.5?-1:1,l=rr(18,80);x.strokeStyle=rgb([30,30,60]);x.lineWidth=rr(1.5,4);x.beginPath();x.moveTo(tx(t),Y(t));x.quadraticCurveTo(tx(t)+d*l*.5,Y(t)-4,tx(t)+d*l,Y(t)+rr(2,26));x.stroke()}
 const B=[];const n=74;for(let i=0;i<n;i++){const t=bare+(1-bare)*((i+R()*.9)/n)**.93;for(const d of [-1,1])if(R()<.94)B.push([t,d,R()])}
 const whorl=t=>.72+.28*Math.sin(t*58+seed)+.16*Math.sin(t*23+seed*2);
 const draw=(t,d,z,layer)=>{const q=(t-bare)/(1-bare);const l=Math.max(7,wide*(1-q)**.78*(.55+.45*Math.min(1,q*7))*whorl(t)*rr(.62,1.18)*(layer?.62:1));const x0=tx(t),y0=Y(t),dr=l*rr(.26,.52)+8,up=l*rr(.02,.12);
  const N=Math.ceil(l/3.2);const lit=d<0?1:.25;
  for(let k=0;k<=N;k++){const f=k/N,px=x0+d*l*f,py=y0+dr*Math.sin(f*1.75)-up*f*f*2;const hang=(10+l*.17)*(1-f*.72)*rr(.45,1.35);
   for(let j=0;j<3;j++){const sh=R();let c=mx([14,34,62],[24,66,82],sh);if(layer)c=mx(c,[36,92,92],.45*sh);if(j==2)c=mx(c,d<0?[196,132,104]:[52,128,128],lit*.42*R());
    x.strokeStyle=rgb(c,.95);x.lineWidth=rr(2.2,5.2)*(1-f*.5);x.lineCap='round';x.beginPath();const ox=rr(-4,4);x.moveTo(px+ox,py-rr(0,4));x.quadraticCurveTo(px+ox+d*hang*.22,py+hang*.4,px+ox+d*hang*rr(.1,.5),py+hang*(j==2?.5:1));x.stroke()}}};
 B.sort((a,b)=>a[2]-b[2]);B.filter(b=>b[2]<.45).forEach(b=>draw(...b,0));trunk();B.filter(b=>b[2]>=.45).forEach(b=>draw(...b,b[2]>.72?1:0));
 x.strokeStyle=rgb([20,48,72]);x.lineWidth=3;x.beginPath();x.moveTo(tx(.97),Y(.97));x.lineTo(tx(1),top-14);x.stroke()})}
const TT=[tree(11,.12,205),tree(57,.34,168),tree(93,.22,235),tree(131,.46,130),tree(171,.08,150)];
const card=new T.PlaneGeometry(1,1);card.translate(0,.5,0);
const spots=[];s=991;let g0=0;const add=(x,z,h,k)=>spots.push([x,z,h,k??Math.floor(R()*5)]);
add(-10.2,-3.2,17,1);add(-13.5,-8,20,2);add(-7.9,-10.5,15,3);add(11.2,-1.6,18.5,3);add(17.2,-7,21,2);add(20,-13,19,0);add(-17,-14,22,0);
while(spots.length<520&&g0++<40000){const z=-14-R()**1.35*150,x=rr(-1,1)*(16+(-z)*.95);const [c,w]=river(z);if(Math.abs(x-c)<w*1.4)continue;if(x>-13&&x<8&&z>-31)continue;if(z>-60&&fbm(x,z)<.45)continue;if(spots.some(q=>Math.hypot(q[0]-x,q[1]-z)<2.6))continue;add(x,z,rr(10,21)*(R()<.18?.5:1))}
function fbm(x,z){return .5+.3*Math.sin(x*.21+z*.09)+.3*Math.sin(z*.17-x*.08+2)}
const tint=v=>new T.Color(v[0],v[1],v[2]);
TT.forEach((t,k)=>{const L=spots.filter(q=>q[3]===k).sort((a,b)=>b[1]-a[1]);const m=new T.InstancedMesh(card,mat(`void main(){vec4 t=texture2D(map,u);if(t.a<.42)discard;vec3 c=t.rgb/max(t.a,.01)*tn;c*=mix(.62,1.12,smoothstep(.0,.8,u.y));c=mix(c,c*vec3(.55,.62,.95),smoothstep(.45,1.,u.x)*.5);float rim=smoothstep(.5,.1,u.x)*smoothstep(-.1,-.9,(w.x-cameraPosition.x)/max(1.,cameraPosition.z-w.z)+.1);c+=vec3(.32,.13,.06)*rim*.55;gl_FragColor=vec4(fog(c,w),1.);}`,{uniforms:{map:{value:t}}}),L.length),o=new T.Object3D();
 L.forEach((q,i)=>{o.position.set(q[0],hy(q[0],q[1])-.25,q[1]);o.rotation.set(0,Math.atan2(-q[0],6-q[1])*.8,rr(-.025,.025));const h=q[2];o.scale.set(h*.417*(R()<.5?1:1)*rr(.9,1.15),h,1);o.updateMatrix();m.setMatrixAt(i,o.matrix);m.setColorAt(i,tint([rr(.85,1.1),rr(.9,1.12),rr(.9,1.08)]))});m.frustumCulled=false;S.add(m)});
// far forest ridges
const ridge=sd=>cv(4096,512,x=>{x.scale(2,1);s=sd;for(let i=0;i<1050;i++){const px=R()*2048,b=300-70*Math.sin(px/2048*6.283+sd)-34*Math.sin(px/2048*12.566+1),h=rr(40,125)*(R()<.12?1.3:1);x.fillStyle='#fff';let y=b-h;x.beginPath();x.moveTo(px,y-16);x.lineTo(px+1.6,y+h);x.lineTo(px-1.6,y+h);x.fill();for(let k=0;k<13;k++){const w=.5+k*.62*rr(.55,1.35);x.beginPath();x.moveTo(px,y);x.lineTo(px+w,y+rr(9,16));x.lineTo(px-w,y+rr(9,16));x.fill();y+=h/13}x.fillRect(px-8,b-10,16,260)}});
[[-105,44,3,.50,-8],[-160,78,8,.36,20],[-235,130,14,.24,-40]].forEach(([z,h,sd,k,ox])=>{const m=new T.Mesh(card,mat(`uniform float k;void main(){vec4 t=texture2D(map,u);if(t.a<.4)discard;vec3 v=normalize(w-cameraPosition);vec3 a=air(v);float x=v.x/-v.z;vec3 d=mix(a*vec3(.80,.62,.74),a*vec3(.30,.72,.92),smoothstep(-.5,.3,x));gl_FragColor=vec4(mix(a,d,k*2.*smoothstep(.12,.62,u.y)),1.);}`,{uniforms:{map:{value:ridge(sd)},k:{value:k}}}));m.position.set(ox,-6,z);m.scale.set(-z*3.4,h,1);S.add(m)});
// ground
{const g=new T.PlaneGeometry(260,240,300,280);g.rotateX(-Math.PI/2);g.translate(0,0,-100);const p=g.attributes.position;for(let i=0;i<p.count;i++)p.setY(i,hy(p.getX(i),p.getZ(i)));g.computeVertexNormals();S.add(new T.Mesh(g,mat(`void main(){vec3 c=gcol(w.xz);c=mix(c,mix(vec3(.24,.17,.26),vec3(.46,.31,.33),fb(w.xz*vec2(1.3,2.6))),smoothstep(-.15,-.62,w.y));c*=.82+.36*fb(w.xz*vec2(2.2,5.));gl_FragColor=vec4(fog(c,w),1.);}`)))}
// water
{const g=new T.PlaneGeometry(260,240,1,1);g.rotateX(-Math.PI/2);g.translate(0,-.78,-100);S.add(new T.Mesh(g,mat(`void main(){vec3 v=w-cameraPosition;float d=length(v);v/=d;vec2 q=w.xz;float a=fb(q*vec2(.35,1.1)+fb(q*.5)*1.6);vec3 c=mix(vec3(.05,.33,.48),air(vec3(v.x,abs(v.y)+.05+a*.18,v.z)),.42+.45*pow(1.-abs(v.y),3.));c=mix(c,vec3(.06,.26,.42),smoothstep(.45,.62,fb(vec2(q.x*.55,q.y*.12)+4.))*.45);float f=smoothstep(.57,.63,a)*smoothstep(.75,.66,a);c=mix(c,vec3(.80,.97,.95),f*.55*smoothstep(60.,8.,d));c=mix(c,vec3(1.,.86,.70),smoothstep(.6,.7,fb(q*vec2(.7,2.4)+11.))*.35*smoothstep(.5,-.1,v.x));gl_FragColor=vec4(fog(c,w),1.);}`)))}
// ---- grass and plants as painted cards, coloured by the ground under them
const clump=sd=>cv(512,256,x=>{s=sd;for(let i=0;i<120;i++){const b=256+rr(-90,90)*1.1,f=R(),h=rr(70,228)*(1-Math.abs(b-256)/210),k=rr(-60,74);const g=x.createLinearGradient(0,256,0,256-h);g.addColorStop(0,rgb([70,70,70]));g.addColorStop(1,rgb(mx([120,120,120],[228,214,196],f)));x.fillStyle=g;const w=rr(2.6,5.5);x.beginPath();x.moveTo(b-w,256);x.quadraticCurveTo(b-w*.4,256-h*.6,b+k,256-h);x.quadraticCurveTo(b+w*1.5,256-h*.55,b+w,256);x.fill();if(f>.86){x.fillStyle=rgb([240,226,204]);for(let j=0;j<6;j++){x.beginPath();x.ellipse(b+k*(1-j*.035)+rr(-2,2),256-h+j*5,2.6,5,k*.01,0,7);x.fill()}}}});
const place=(tx,n,fn,body)=>{const m=new T.InstancedMesh(card,mat(body,{uniforms:{map:{value:tx}}}),n),o=new T.Object3D(),L=[];let t=0;while(L.length<n&&t++<n*9){const q=fn();if(q)L.push(q)}L.sort((a,b)=>b.z-a.z);L.forEach((q,i)=>{o.position.set(q.x,hy(q.x,q.z)-.06,q.z);o.rotation.set(-.12,Math.atan2(-q.x,6-q.z)+rr(-.5,.5),0);o.scale.set(q.w*(R()<.5?-1:1),q.h,1);o.updateMatrix();m.setMatrixAt(i,o.matrix);m.setColorAt(i,tint(q.c||[1,1,1]))});m.count=L.length;m.frustumCulled=false;S.add(m)};
const free=(x,z,k=1.18)=>{const [c,w]=river(z);return Math.abs(x-c)>w*k&&!(x>-8.6&&x<3.4&&z<-12.2&&z>-20)};
s=31;for(const sd of [3,19,41,77])place(clump(sd),3600,()=>{const z=4.4-R()**1.8*52,x=rr(-1,1)*(5+(4.4-z)*1.0);if(!free(x,z))return;const p=.5+.5*Math.sin(x*.5+Math.cos(z*.6)*2)*Math.cos(z*.45+x*.1);if(R()>.25+p)return;const h=(.22+.62*p)*rr(.65,1.25)*(Math.abs(x+1)<2.4&&z>-12?.55:1);return{x,z,h,w:rr(.9,1.7)}},`void main(){vec4 t=texture2D(map,u);if(t.a<.45)discard;vec3 g=gcol(w.xz)*(.82+.36*fb(w.xz*vec2(2.2,5.)));vec3 c=g*mix(1.,1.75*t.r+.55,smoothstep(.05,.9,u.y));c=mix(c,c+vec3(.20,.12,.03),smoothstep(.55,.95,t.r)*smoothstep(.4,1.,u.y)*smoothstep(8.,-6.,w.x));gl_FragColor=vec4(fog(c,w),1.);}`);
const bush=(sd,A,B)=>cv(512,400,x=>{s=sd;for(let i=0;i<20;i++){x.strokeStyle=rgb([40,26,46]);x.lineWidth=rr(2,5);x.beginPath();x.moveTo(256+rr(-20,20),400);x.quadraticCurveTo(256+rr(-70,70),260,256+rr(-190,190),rr(90,280));x.stroke()}
 const P=[];for(let i=0;i<1500;i++){const a=R()*6.283,q=R()**.5;const ox=Math.cos(a)*q*200,oy=Math.sin(a)*q*140;const k=.75+.25*Math.sin(a*5+sd)+.12*Math.sin(a*11);P.push([256+ox*k,215+oy*k])}P.sort((a,b)=>a[1]*0+R()-.5);P.forEach(([px,py],i)=>{const l=Math.max(0,Math.min(1,(300-py)/230*.7+(256-px)/600+.1+rr(-.18,.18)))*(.35+.65*i/1500);x.fillStyle=rgb(mx(A,B,l));x.save();x.translate(px,py);x.rotate(rr(-1.2,1.2)+(px-256)*.005);x.beginPath();x.moveTo(0,8);x.quadraticCurveTo(-8,0,0,-12);x.quadraticCurveTo(8,0,0,8);x.fill();x.restore()})});
const fern=sd=>cv(512,320,x=>{s=sd;for(let i=0;i<17;i++){const d=(i/16*2-1)*1.0+rr(-.1,.1),l=rr(150,255),a0=-1.571+d*.9;let px=256,py=318;const sh=R();for(let k=0;k<34;k++){const f=k/34,a=a0+d*f*1.25;px+=Math.cos(a)*l/34;py+=Math.sin(a)*l/34+f*f*2;const w=24*Math.sin(Math.min(1,f*3+.25)*1.57)*(1-f)**.7+2;for(const q of [-1,1]){x.strokeStyle=rgb(mx([16,60,66],[104,168,104],(1-py/320)*.8+sh*.25-(q>0?.12:0)));x.lineWidth=4.2*(1-f*.5);x.lineCap='round';x.beginPath();x.moveTo(px,py);x.quadraticCurveTo(px+Math.cos(a+q*1.1)*w*.6,py+Math.sin(a+q*1.1)*w*.6,px+Math.cos(a+q*.8)*w,py+Math.sin(a+q*.8)*w+w*.25);x.stroke()}}}});
const pb=`void main(){vec4 t=texture2D(map,u);if(t.a<.45)discard;vec3 c=t.rgb/max(t.a,.01)*tn*mix(.45,1.05,smoothstep(0.,.6,u.y));gl_FragColor=vec4(fog(c,w),1.);}`;
const fixed=(t,L)=>{let i=0;place(t,L.length,()=>{const [x,z,w,h,c]=L[i++]||L[0];return{x,z,w,h,c}},pb)};
fixed(bush(5,[52,18,48],[196,82,74]),[[13.2,-8.6,2.4,1.6,[.95,.95,1]],[-8.2,-7.6,1.9,1.4],[3.3,-10.4,1.8,1.2],[-12,-13,3,2.1],[3.9,-3.9,1.2,.8]]);
fixed(bush(9,[16,44,62],[92,146,96]),[[-6.3,-3.3,2.6,1.7,[.8,.85,.95]],[4.9,-9,2.2,1.4],[-9.7,-12.6,2.6,1.8],[4.4,-15.2,2.1,1.5],[-7.9,-12.3,1.7,1.1],[17,-3.4,3,2.1,[.6,.7,.9]],[19,-9,3.4,2.4]]);
fixed(bush(23,[40,40,66],[214,166,96]),[[-10.6,-10,2.6,1.7],[7.0,-19,2.6,1.8],[-15,-20,3.6,2.4]]);
s=71;for(const sd of [3,8])place(fern(sd),130,()=>{const z=1.6-R()**1.2*30,x=rr(-1,1)*(5+(4-z)*.9);if(!free(x,z,1.25)||(Math.abs(x+.6)<2.2&&z>-12))return;const h=rr(.5,1.05);return{x,z,h,w:h*1.8,c:[rr(.75,1.1),rr(.8,1.1),rr(.85,1.1)]}},pb);
const flower=cv(256,256,x=>{s=6;for(let i=0;i<26;i++){const px=rr(40,216),h=rr(90,235);x.strokeStyle=rgb([40,96,86]);x.lineWidth=2.6;x.beginPath();x.moveTo(128+(px-128)*.6,256);x.quadraticCurveTo(px,256-h*.5,px,256-h);x.stroke();for(let k=0;k<6;k++){x.fillStyle=rgb([[250,214,196],[246,170,150],[232,236,240]][i%3]);x.beginPath();x.ellipse(px+rr(-5,5),256-h+rr(-5,9),4.5,4,0,0,7);x.fill()}}});
s=17;place(flower,70,()=>{const z=.6-R()*16,x=rr(-7,6);if(!free(x,z,1.25)||Math.sin(x*1.1+z*.7)<.25)return;const h=rr(.45,.8);return{x,z,h,w:h}},pb);
// ---- cabin
const wood=cv(1024,128,x=>{s=44;x.fillStyle='#9a9490';x.fillRect(0,0,1024,128);for(let i=0;i<900;i++){const y=R()*128,l=rr(40,420),p=R()*1024;x.strokeStyle=rgb(mx([70,62,66],[226,208,190],R()),rr(.10,.35));x.lineWidth=rr(1,5);x.beginPath();x.moveTo(p,y);x.bezierCurveTo(p+l*.3,y+rr(-5,5),p+l*.6,y+rr(-5,5),p+l,y+rr(-3,3));x.stroke()}for(let i=0;i<7;i++){const a=R()*1024,b=R()*128;for(let k=5;k>0;k--){x.fillStyle=rgb(mx([48,38,44],[150,130,122],k/6));x.beginPath();x.ellipse(a,b,k*4.4,k*2.2,0,0,7);x.fill()}}});wood.wrapS=wood.wrapT=T.RepeatWrapping;
const lamps=[[-3.6,2.35,-11.6],[.95,1.7,-11.9],[-5.3,1.7,-11.9]];
const solid=(c,k=1)=>mat(`void main(){vec3 N=normalize(n);if(!gl_FrontFacing)N=-N;vec3 t=texture2D(map,u).rgb;vec3 c=base*mix(vec3(1.),t*1.75,${k.toFixed(2)})*tn;float sn=smoothstep(-.05,.55,dot(N,normalize(vec3(-.75,.5,-.25))));vec3 L=mix(vec3(.20,.24,.42),vec3(.52,.62,.80),N.y*.5+.5)+vec3(1.,.62,.38)*sn*.95;
 vec3 l;float d;${lamps.map(p=>`l=vec3(${p.map(v=>v.toFixed(2)).join()})-w;d=length(l);L+=vec3(1.,.55,.22)*(.35+.65*max(dot(N,l/d),0.))*1.15/(1.+d*d*.9);`).join('')}
 c*=.84+.32*fb(w.xy*3.+w.z*2.);gl_FragColor=vec4(fog(c*L,w),1.);}`,{uniforms:{map:{value:wood},base:{value:new T.Vector3(...c)}}});
const cab=new T.Group();s=300;const me=(g,m,x,y,z,rx=0,ry=0,rz=0)=>{const o=new T.Mesh(g,m);o.position.set(x,y,z);o.rotation.set(rx,ry,rz);cab.add(o);return o};
const wob=(g,k)=>{const p=g.attributes.position;for(let i=0;i<p.count;i++){const a=p.getX(i),b=p.getY(i),c=p.getZ(i);p.setXYZ(i,a+k*Math.sin(b*3.1+c*5),b+k*Math.sin(a*4.3+c*3+s%7),c+k*Math.sin(a*2.7+b*6))}g.computeVertexNormals();return g};
const log=(l,ra,c,x,y,z,ry)=>{const g=new T.CylinderGeometry(ra*rr(.9,1.02),ra*rr(.98,1.1),l,14,10);const uv=g.attributes.uv;const o=R();for(let i=0;i<uv.count;i++){const a=uv.getX(i),b=uv.getY(i);uv.setXY(i,b*l/5+o,a+o)}wob(g,.018);g.rotateZ(Math.PI/2);me(g,solid(c),x,y,z,0,ry,rr(-.006,.006))};
const WD=[[.50,.36,.33],[.44,.32,.32],[.55,.39,.33],[.40,.30,.33]];const wc=()=>WD[Math.floor(R()*4)];
for(let i=0;i<10;i++){const y=.3+i*.29;log(6.7+rr(-.15,.25),.165,wc(),0,y,2.1,0);log(4.9+rr(-.1,.2),.165,wc(),-3,y+.14,0,Math.PI/2);log(4.9+rr(-.1,.2),.165,wc(),3,y+.14,0,Math.PI/2)}
for(let i=0;i<8;i++){const w=5.9*(1-i/8.4);log(w,.16,wc(),0,3.2+i*.29,2.1,0)}
const plank=(w,h,d,c,x,y,z,rx=0,ry=0,rz=0)=>{const g=new T.BoxGeometry(w,h,d,8,1,2);wob(g,.014);return me(g,solid(c),x,y,z,rx,ry,rz)};
// shingle roof, uneven and mossy
for(const sd of [-1,1])for(let row=0;row<11;row++){let z=-3;while(z<3){const w=rr(.24,.52),q=row/10.5;const px=sd*(3.75-q*3.75),py=2.72+q*3.05;const mo=Math.sin(z*1.9+row*.7+sd)+Math.sin(row*.9+z*.6)>.75;plank(.62,.07,w*.96,mo?mx([.20,.36,.30],[.34,.44,.26],R()):mx([.27,.23,.34],[.42,.31,.37],R()),px,py+rr(-.02,.03),z+w/2,0,rr(-.05,.05),-sd*(.68+rr(-.05,.05)));z+=w}}
plank(.2,.2,6.3,[.34,.25,.31],0,5.83,0);
for(const sd of [-1,1])plank(5.05,.24,.12,[.42,.30,.32],sd*1.93,4.2,3.03,0,0,-sd*.68);
// porch
for(let i=0;i<13;i++)plank(.5,.1,1.9,wc(),-3.05+i*.51,.12+rr(-.01,.02),3.15);
for(const px of [-3.1,-1.15,1.15,3.1])log(2.6,.085,[.44,.32,.32],px,1.42,3.95,0),cab.children.at(-1).rotation.z=Math.PI/2+rr(-.02,.02);
for(let row=0;row<4;row++){let x=-3.6;while(x<3.55){const w=rr(.26,.5);plank(w*.96,.06,.62,R()<.25?[.24,.36,.29]:mx([.28,.23,.34],[.40,.30,.36],R()),x+w/2,3.02-row*.13+rr(-.01,.02),2.55+row*.47,.27,0,rr(-.03,.03));x+=w}}
log(6.5,.08,[.42,.3,.31],0,2.68,3.95,0);for(const [a,b] of [[-3.1,-1.15],[1.15,3.1]]){log(b-a,.05,[.42,.3,.31],(a+b)/2,.95,3.95,0);for(let k=0;k<5;k++){log(.8,.035,[.40,.3,.32],a+.2+k*.39,.55,3.95,0);cab.children.at(-1).rotation.z=Math.PI/2}}
plank(1.7,.13,.42,[.44,.33,.34],0,-.02,4.35);plank(1.9,.13,.42,[.40,.31,.34],0,-.2,4.75);
// door and windows
for(let i=0;i<4;i++)plank(.27,2.05,.09,mx([.24,.34,.40],[.30,.42,.44],R()),-.42+i*.28,1.2,2.29);plank(1.4,.14,.16,[.36,.26,.28],0,2.3,2.32);for(const q of [-1,1])plank(.14,2.2,.16,[.36,.26,.28],q*.65,1.2,2.32);
const glow=cv(128,128,x=>{const g=x.createRadialGradient(64,78,4,64,70,86);g.addColorStop(0,'#fff0bd');g.addColorStop(.5,'#ffc768');g.addColorStop(1,'#d9793a');x.fillStyle=g;x.fillRect(0,0,128,128);x.fillStyle='rgba(120,50,30,.55)';x.beginPath();x.moveTo(0,0);x.quadraticCurveTo(40,50,14,128);x.lineTo(0,128);x.fill();x.beginPath();x.moveTo(128,0);x.quadraticCurveTo(90,50,114,128);x.lineTo(128,128);x.fill();x.fillRect(48,100,14,28);x.beginPath();x.arc(55,92,13,0,7);x.fill()});
const win=(x,y,z,w,h)=>{me(new T.PlaneGeometry(w,h),mat('void main(){gl_FragColor=vec4(fog(texture2D(map,u).rgb,w),1.);}',{uniforms:{map:{value:glow}}}),x,y,z);const c=[.34,.24,.28];for(const q of [-1,1]){plank(w+.26,.12,.12,c,x,y+q*h/2,z+.03);plank(.12,h+.1,.12,c,x+q*w/2,y,z+.03)}plank(.05,h,.06,c,x,y,z+.02);plank(w,.05,.06,c,x,y+.05,z+.02);plank(w+.3,.2,.24,[.36,.27,.29],x,y-h/2-.18,z+.14)};
win(-1.95,1.6,2.3,1.0,.95);win(1.95,1.6,2.3,1.0,.95);win(0,4.25,2.3,.8,.8);
const stone=(x,y,z,a,c,g=cab)=>{const q=new T.IcosahedronGeometry(1,4);const p=q.attributes.position,k=x*3.1+z*1.7+y;for(let i=0;i<p.count;i++){const X=p.getX(i),Y=p.getY(i),Z=p.getZ(i);const v=1+.16*Math.sin(X*2.6+k)+.13*Math.sin(Y*3.3+k*2)+.10*Math.sin(Z*4.1+X*2+k);const f=Math.min(1,.86/Math.max(Math.abs(X),Math.abs(Y)*1.05,Math.abs(Z),.5));p.setXYZ(i,X*v*f,Y*v*f,Z*v*f)}const o=new T.BufferGeometry();o.copy(q);o.deleteAttribute('normal');o.computeVertexNormals();
 // smooth normals: use the bent sphere direction
 const n=o.attributes.normal;for(let i=0;i<p.count;i++){const v=new T.Vector3(p.getX(i),p.getY(i),p.getZ(i)).normalize();n.setXYZ(i,...v.lerp(new T.Vector3(n.getX(i),n.getY(i),n.getZ(i)),.45).normalize().toArray())}
 const m=new T.Mesh(o,mat(`void main(){vec3 N=normalize(n);float g=fb(w.xz*1.7+w.y*2.3),h=fb(vec2(w.x*2.+w.z,w.y*6.));vec3 c=base*(.70+.5*h);c=mix(c,vec3(.16,.30,.27),smoothstep(.35,.8,N.y+g*.7-.35)*.75);float sn=smoothstep(.0,.6,dot(N,normalize(vec3(-.75,.5,-.25))));vec3 L=mix(vec3(.20,.24,.44),vec3(.62,.74,.90),N.y*.5+.5)+vec3(1.,.62,.40)*sn*.8;gl_FragColor=vec4(fog(c*L,w),1.);}`,{uniforms:{base:{value:new T.Vector3(...c)}}}));m.position.set(x,y,z);m.scale.set(a[0],a[1],a[2]);m.rotation.y=k;g.add(m)};
s=88;for(let i=0;i<8;i++)for(let k=0;k<3;k++)stone(-1.9+(k-1)*.27+rr(-.03,.03),4.1+i*.33,-1.0+rr(-.05,.12),[.21,.19,.34],mx([.38,.36,.46],[.52,.46,.50],R()));
cab.position.set(-2.6,hy(-2.6,-16)-.05,-16);cab.rotation.y=.24;S.add(cab);
for(const [x,z,a,b] of [[-14.5,-11,3.0,2.2],[-11.6,-8.7,1.3,.9],[4.4,-6.4,.7,.5],[5.7,-7.2,1.2,.75],[5.2,-11,.9,.55],[17.5,-11.5,1.7,1.2],[21,-17,3.0,2.2],[15.2,-7.4,1.1,.7],[12.6,-19,1.3,.7],[8.6,-10.5,.55,.35],[9.6,-14,.7,.4],[-5.3,-6.5,.55,.35]])stone(x,Math.max(hy(x,z),-.8)+b*.12,z,[a,b,a*.8],[.44,.40,.50],S);
// ---- soft light, mist, motes
const tex=cv(128,128,x=>{const g=x.createRadialGradient(64,64,0,64,64,64);g.addColorStop(0,'rgba(255,255,255,1)');g.addColorStop(.4,'rgba(255,255,255,.40)');g.addColorStop(1,'rgba(255,255,255,0)');x.fillStyle=g;x.fillRect(0,0,128,128)});
const spr=(x,y,z,w,h,c,o,a)=>{const m=new T.Sprite(new T.SpriteMaterial({map:tex,color:c,opacity:o,transparent:true,depthWrite:false,blending:a?T.AdditiveBlending:T.NormalBlending}));m.position.set(x,y,z);m.scale.set(w,h,1);S.add(m)};
s=77;for(let i=0;i<64;i++){const z=rr(-75,-17),x=rr(-1,1)*(8-z*.7);spr(x,hy(x,z)+rr(.2,2.2),z,rr(12,26),rr(2,5.5),x<z*.12?'#f8cdb8':'#8fdfe6',rr(.10,.26))}
for(let i=0;i<7;i++)spr(rr(8,14),-.3,rr(-30,-11),rr(7,13),rr(.8,1.6),'#b8f0f0',.22);
for(const p of lamps)spr(p[0],p[1],p[2]+.3,3.4,2.8,'#ff9c48',.30,true);
for(let i=0;i<12;i++)spr(-4.7+i*.26+Math.sin(i)*.2,hy(-2.6,-16)+6.9+i*.62,-17.2,.9+i*.36,.9+i*.36,'#f6e2dc',.24-i*.017);
const ray=cv(256,256,x=>{const g=x.createLinearGradient(0,0,256,0);g.addColorStop(0,'rgba(255,255,255,0)');g.addColorStop(.5,'rgba(255,255,255,1)');g.addColorStop(1,'rgba(255,255,255,0)');x.fillStyle=g;x.fillRect(0,0,256,256);x.globalCompositeOperation='destination-in';const v=x.createLinearGradient(0,0,0,256);v.addColorStop(0,'rgba(0,0,0,0)');v.addColorStop(.25,'rgba(0,0,0,1)');v.addColorStop(1,'rgba(0,0,0,0)');x.fillStyle=v;x.fillRect(0,0,256,256)});
s=12;for(let i=0;i<13;i++){const m=new T.Mesh(new T.PlaneGeometry(rr(.7,2.8),24),new T.MeshBasicMaterial({map:ray,color:'#ffc793',transparent:true,opacity:rr(.07,.17),depthWrite:false,blending:T.AdditiveBlending,side:T.DoubleSide}));m.position.set(-15+i*1.55+rr(-.5,.5),6.2,rr(-22,-9));m.rotation.z=.62+i*.018;S.add(m)}
for(let i=0;i<70;i++){const a=rr(.03,.075);spr(rr(-9,9),rr(.4,5.5),rr(-14,1),a,a,i%3?'#ffeccb':'#c9fbff',.85,true)}
cam.position.set(.7,hy(.7,5.6)+2.15,5.6);cam.lookAt(1.7,3.0,-18);
let nf=0;const gl=r.getContext(),px=new Uint8Array(4);r.compile(S,cam);const tick=()=>{r.render(S,cam);gl.finish();gl.readPixels(0,0,1,1,gl.RGBA,gl.UNSIGNED_BYTE,px);if(++nf<24)setTimeout(tick,150);else{document.title='done';console.log('FRAMES')}};tick();
