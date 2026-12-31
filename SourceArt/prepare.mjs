import fs from 'node:fs';
import {fileURLToPath} from 'node:url';
const dir=fileURLToPath(new URL('../Assets/FoE/Resources/',import.meta.url));
// node SourceArt/prepare.mjs [Musketeer_Meshy.glb] — defaults to the original model.
const d=fs.readFileSync(new URL('./'+(process.argv[2]||'Musketeer_Game.glb'),import.meta.url));
const length=d.readUInt32LE(12),g=JSON.parse(d.toString('utf8',20,20+length));
function slice(i){
 const b=g.bufferViews[i],pos=28+length+(b.byteOffset||0);
 if(b.byteStride)throw Error('stride');
 return d.subarray(pos,pos+b.byteLength);
}
function acc(i){
 const a=g.accessors[i],buf=slice(a.bufferView),T={5121:Uint8Array,5123:Uint16Array,5126:Float32Array}[a.componentType];
 return new T(buf.buffer,buf.byteOffset+(a.byteOffset||0),a.count*({SCALAR:1,VEC2:2,VEC3:3,VEC4:4,MAT4:16}[a.type]));
}
fs.writeFileSync(dir+'GuardPalette.png',slice(g.images[0].bufferView));
const output=Buffer.alloc(8e6);let k=0;
function n(i){output.writeInt32LE(i,k);k+=4}
function f(i){output.writeFloatLE(i,k);k+=4}
const joints=g.skins[0].joints,prims=g.meshes.flatMap(m=>m.primitives);
n(joints.length);
for(const id of joints)n(joints.indexOf(g.nodes.findIndex(o=>o.children?.includes(id))));
acc(g.skins[0].inverseBindMatrices).forEach(f);
n(prims.length);
for(const p of prims){
 let {POSITION:P,NORMAL:N,TEXCOORD_0:U,JOINTS_0:J,WEIGHTS_0:W}=p.attributes;
 n(g.accessors[P].count);for(const x of [P,N,U])acc(x).forEach(f);
 acc(J).forEach(n);acc(W).forEach(f);
 const idx=acc(p.indices);n(idx.length);idx.forEach(n);
}
for(const a of g.animations){
 const frames=a.name=='Idle'?72:24;n(frames);
 const tracks={};
 for(const ch of a.channels){
  const s=a.samplers[ch.sampler];tracks[ch.target.node+ch.target.path]=[acc(s.input),acc(s.output)];
 }
 for(let j=0;j<frames;j++)for(const id of joints){
  for(const [path,def] of [['translation',[0,0,0]],['rotation',[0,0,0,1]],['scale',[1,1,1]]]){
   const tr=tracks[id+path];if(!tr){(g.nodes[id][path]||def).forEach(f);continue;}
   const [t,v]=tr,z=def.length,time=(j+1)/24;
   let i=0;while(i<t.length-1&&t[i+1]<time)i++;
   const h=Math.min(i+1,t.length-1),w=i==h?0:Math.max(0,(time-t[i])/(t[h]-t[i]));
   let A=v.slice(i*z,i*z+z),B=v.slice(h*z,h*z+z);
   const sign=z==4&&A.reduce((s,x,m)=>s+x*B[m],0)<0?-1:1;
   const vals=A.map((x,m)=>x*(1-w)+sign*B[m]*w);
   const div=z==4?Math.hypot(...vals):1;vals.forEach(x=>f(x/div));
  }
 }
}
fs.writeFileSync(dir+'Guard.bytes',output.subarray(0,k));
console.log(k,joints.map(i=>g.nodes[i].name));
