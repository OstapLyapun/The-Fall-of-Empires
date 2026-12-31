// Converts the rigged Meshy spearman to Assets/FoE/Resources/Spearman.bytes and SpearmanSkin.png.
//   node SourceArt/spearman.mjs [path/to/spearman.glb]   (needs ImageMagick `magick` for the texture)
// Layout: joints, parents, inverse binds, one skinned part (as Guard.bytes), then clips
// Idle (first Walking frame), Walk and Thrust sampled at 24 fps.
import fs from 'node:fs';
import {execFileSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
const dir=fileURLToPath(new URL('../Assets/FoE/Resources/',import.meta.url));
const src=process.argv[2]||fileURLToPath(new URL('./Spearman_Meshy.glb',import.meta.url));
const d=fs.readFileSync(src);
const length=d.readUInt32LE(12),g=JSON.parse(d.toString('utf8',20,20+length));
function slice(i){
 const b=g.bufferViews[i],pos=28+length+(b.byteOffset||0);
 if(b.byteStride)throw Error('stride');
 return d.subarray(pos,pos+b.byteLength);
}
function acc(i){
 const a=g.accessors[i],buf=slice(a.bufferView),T={5121:Uint8Array,5123:Uint16Array,5125:Uint32Array,5126:Float32Array}[a.componentType];
 const v=new T(buf.buffer,buf.byteOffset+(a.byteOffset||0),a.count*({SCALAR:1,VEC2:2,VEC3:3,VEC4:4,MAT4:16}[a.type]));
 if(a.normalized)return Float32Array.from(v,x=>x/(a.componentType==5121?255:65535));
 return v;
}
const mat=g.materials[0],image=g.images[g.textures[mat.pbrMetallicRoughness.baseColorTexture.index].source];
const raw=dir+'SpearmanSkin.full.png';
fs.writeFileSync(raw,slice(image.bufferView));
execFileSync('magick',[raw,'-resize','1024x1024','-strip',dir+'SpearmanSkin.png']);fs.unlinkSync(raw);
const output=Buffer.alloc(16e6);let k=0;
function n(i){output.writeInt32LE(i,k);k+=4}
function f(i){output.writeFloatLE(i,k);k+=4}
const joints=g.skins[0].joints;
n(joints.length);
joints.forEach((id,i)=>{
 const p=joints.indexOf(g.nodes.findIndex(o=>o.children?.includes(id)));
 if(p>=i)throw Error('parent after child');n(p);
});
acc(g.skins[0].inverseBindMatrices).forEach(f);
const prims=g.meshes.flatMap(m=>m.primitives);
n(prims.length);
for(const p of prims){
 const {POSITION:P,NORMAL:N,TEXCOORD_0:U,JOINTS_0:J,WEIGHTS_0:W}=p.attributes;
 n(g.accessors[P].count);for(const x of [P,N,U])acc(x).forEach(f);
 acc(J).forEach(n);acc(W).forEach(f);
 const idx=acc(p.indices);n(idx.length);idx.forEach(n);
}
function sample(a,time){
 const tracks={};
 for(const ch of a.channels){
  const s=a.samplers[ch.sampler];
  if((s.interpolation||'LINEAR')!='LINEAR')throw Error('interpolation '+s.interpolation);
  tracks[ch.target.node+ch.target.path]=[acc(s.input),acc(s.output)];
 }
 for(const id of joints){
  for(const [path,def] of [['translation',[0,0,0]],['rotation',[0,0,0,1]],['scale',[1,1,1]]]){
   const tr=tracks[id+path];if(!tr){(g.nodes[id][path]||def).forEach(f);continue;}
   const [t,v]=tr,z=def.length;
   let i=0;while(i<t.length-1&&t[i+1]<time)i++;
   const h=Math.min(i+1,t.length-1),w=i==h?0:Math.min(1,Math.max(0,(time-t[i])/(t[h]-t[i])));
   const A=v.slice(i*z,i*z+z),B=v.slice(h*z,h*z+z);
   const sign=z==4&&A.reduce((s,x,m)=>s+x*B[m],0)<0?-1:1;
   const vals=Array.from(A,(x,m)=>x*(1-w)+sign*B[m]*w);
   const div=z==4?Math.hypot(...vals):1;vals.forEach(x=>f(x/div));
  }
 }
}
function clip(name){const a=g.animations.find(x=>x.name==name);if(!a)throw Error('missing '+name);return a;}
function span(a){return Math.max(...a.samplers.map(s=>{const t=acc(s.input);return t[t.length-1];}));}
n(3);
n(1);sample(clip('Walking'),0);
for(const name of ['Walking','Thrust_Slash']){
 const a=clip(name),frames=Math.max(1,Math.round(span(a)*24));
 n(frames);for(let j=0;j<frames;j++)sample(a,j/24);
}
fs.writeFileSync(dir+'Spearman.bytes',output.subarray(0,k));
console.log(k,'bytes',joints.length,'joints',g.accessors[prims[0].attributes.POSITION].count,'vertices');
