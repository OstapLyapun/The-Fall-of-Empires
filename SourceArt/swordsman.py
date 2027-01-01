"""Converts the rigged Meshy swordsman to Assets/FoE/Resources/Swordsman.bytes and SwordsmanSkin.png.

Usage: python3 SourceArt/swordsman.py [path/to/swordsman.glb]   (default SourceArt/Swordsman_Meshy.glb). Needs numpy, pillow.
Layout as Spearman.bytes (spearman.mjs): joints, parents, inverse binds, one skinned part, then clips
Idle (the rest pose: standing, arms down), Walk and Run sampled at 24 fps.

Meshy weighted the sword to the thigh and shin, so it bent with every stride. Its pieces are found here
(grey metal hanging from the right fist along the leg) and given wholly to the right hand, so the blade
stays straight and follows the fist.
"""
import json,struct,sys,os,io
import numpy as np
from PIL import Image
here=os.path.dirname(os.path.abspath(__file__))
R=os.path.join(here,'..','Assets','FoE','Resources')+os.sep
src=sys.argv[1] if len(sys.argv)>1 else os.path.join(here,'Swordsman_Meshy.glb')
d=open(src,'rb').read()
n=struct.unpack_from('<I',d,12)[0];g=json.loads(d[20:20+n]);base=28+n
def view(i):
    b=g['bufferViews'][i];o=base+b.get('byteOffset',0)
    if b.get('byteStride'):raise ValueError('stride')
    return d[o:o+b['byteLength']]
def acc(i):
    a=g['accessors'][i];b=g['bufferViews'][a['bufferView']]
    t={5121:np.uint8,5123:np.uint16,5125:np.uint32,5126:np.float32}[a['componentType']]
    c={'SCALAR':1,'VEC2':2,'VEC3':3,'VEC4':4,'MAT4':16}[a['type']]
    v=np.frombuffer(d,t,a['count']*c,base+b.get('byteOffset',0)+a.get('byteOffset',0))
    if a.get('normalized'):v=v/(255. if t==np.uint8 else 65535.)
    return v.reshape(a['count'],c) if c>1 else v
mat=g['materials'][0]
img=g['images'][g['textures'][mat['pbrMetallicRoughness']['baseColorTexture']['index']]['source']]
skin=Image.open(io.BytesIO(view(img['bufferView']))).convert('RGB').resize((1024,1024),Image.LANCZOS)
skin.save(R+'SwordsmanSkin.png',optimize=True)
joints=g['skins'][0]['joints'];names=[g['nodes'][j]['name'].split(':')[-1] for j in joints]
hand=names.index('RightHand')
out=bytearray()
def i32(*v):out.extend(struct.pack('<%di'%len(v),*v))
def f32(a):out.extend(np.asarray(a,'<f4').tobytes())
i32(len(joints))
for i,j in enumerate(joints):
    p=next((k for k,o in enumerate(g['nodes']) if j in o.get('children',[])),-1)
    p=joints.index(p) if p in joints else -1
    if p>=i:raise ValueError('parent after child')
    i32(p)
f32(acc(g['skins'][0]['inverseBindMatrices']))
prims=[p for m in g['meshes'] for p in m['primitives']]
i32(len(prims))
for p in prims:
    A=p['attributes'];P=acc(A['POSITION']);UV=acc(A['TEXCOORD_0']);J=acc(A['JOINTS_0']).astype(np.int32);W=acc(A['WEIGHTS_0']).astype(np.float32)
    I=acc(p['indices']).astype(np.int32)
    # Pieces of the mesh: vertices joined by triangles.
    root=np.arange(len(P))
    def find(x):
        while root[x]!=x:root[x]=root[root[x]];x=root[x]
        return x
    for t in I.reshape(-1,3):
        a,b,c=find(t[0]),find(t[1]),find(t[2]);root[a]=b;root[find(c)]=b
    piece=np.array([find(i) for i in range(len(P))])
    tex=np.asarray(skin).astype(np.float32)
    col=tex[np.clip((UV[:,1]*1023).astype(int),0,1023),np.clip((UV[:,0]*1023).astype(int),0,1023)]
    grey=col.max(1)-col.min(1)
    sword=np.zeros(len(P),bool)
    for r in np.unique(piece):
        m=piece==r;q=P[m]
        # Plain grey metal, below the fist and on the sword side, reaching out in front of the leg.
        if m.sum()>=3 and grey[m].mean()<12 and col[m].mean()>80 and q[:,0].max()<-.04 and q[:,1].max()<.95 and q[:,2].max()>.2:
            sword|=m
    if not 150<sword.sum()<400:raise ValueError('sword not found: %d'%sword.sum())
    # Along the blade to the fist, where the hilt sits inside the hand.
    c=P[sword].mean(0);ax=np.linalg.svd(P[sword]-c)[2][0];ax*=np.sign(ax[1])
    t=(P-c)@ax;off=np.linalg.norm(P-c-np.outer(t,ax),axis=1)
    top=t[sword].max()
    for r in np.unique(piece):
        m=piece==r
        if not sword[m].any() and off[m].max()<.03 and grey[m].mean()<12 and (t[m]>top-.05).all() and (t[m]<top+.04).all():sword|=m
    J[sword]=[hand,0,0,0];W[sword]=[1,0,0,0]
    print('sword',int(sword.sum()),'vertices on',names[hand])
    i32(len(P));f32(P);f32(acc(A['NORMAL']));f32(UV)
    out.extend(J.astype('<i4').tobytes());f32(W)
    i32(len(I));out.extend(I.astype('<i4').tobytes())
def sample(a,time):
    tracks={}
    for ch in (a['channels'] if a else []):
        s=a['samplers'][ch['sampler']]
        if s.get('interpolation','LINEAR')!='LINEAR':raise ValueError(s['interpolation'])
        tracks[(ch['target']['node'],ch['target']['path'])]=(acc(s['input']),acc(s['output']))
    for j in joints:
        for path,default in (('translation',[0,0,0]),('rotation',[0,0,0,1]),('scale',[1,1,1])):
            tr=tracks.get((j,path))
            if tr is None:f32(g['nodes'][j].get(path,default));continue
            t,v=tr;i=0
            while i<len(t)-1 and t[i+1]<time:i+=1
            h=min(i+1,len(t)-1);w=0 if i==h else min(1,max(0,(time-t[i])/(t[h]-t[i])))
            A_,B=v[i].astype(float),v[h].astype(float)
            if len(default)==4 and A_@B<0:B=-B
            x=A_*(1-w)+B*w
            f32(x/np.linalg.norm(x) if len(default)==4 else x)
def clip(name):
    for a in g['animations']:
        if a['name']==name:return a
    raise ValueError('missing '+name)
def span(a):return max(acc(s['input'])[-1] for s in a['samplers'])
i32(3)
i32(1);sample(None,0)
for name in ('Walking','Running'):
    a=clip(name);frames=max(1,round(span(a)*24))
    i32(frames)
    for f in range(frames):sample(a,f/24)
open(R+'Swordsman.bytes','wb').write(out)
print(len(out),'bytes',len(joints),'joints')
