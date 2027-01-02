"""Renders the photos on the command card: Assets/FoE/Resources/Icons.bytes, a strip of 128 px PNGs.

Usage: python3 Tools/icons.py [yaw]   (default -25 degrees). Needs numpy and pillow.
Order (Hud.cs orderPhotos): 0 House, 1 Storehouse, 2 Mill, 3 Barracks, 4 Mine, 5 Foundry, 6 TownCenter,
7 Lodge, 8 Fishery, 9 Academy, 10 Peasant, 11 Spearman, 12 Musketeer, 13 Sawmill, 14 Market, 15 Port, 16 Swordsman,
17 FishingBoat, 18 Frigate.
A new photo goes at the end; Hud.Photos counts them. A preview on a dark ground goes to the temp folder.
"""
import numpy as np,struct,sys,os,tempfile,io
from PIL import Image
R=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','Assets','FoE','Resources')+os.sep
I=tempfile.gettempdir()+os.sep
def textured(name):
    b=open(R+name+'.bytes','rb').read();n,m=struct.unpack('<ii',b[:8])
    v=np.frombuffer(b[8:8+n*32],'<f4').reshape(n,8);F=np.frombuffer(b[8+n*32:],'<i4').reshape(-1,3)
    return v[:,:3].copy(),F,v[:,6:8].copy()
def harbour():
    # Resources/Harbour.bytes as VillageScene.LoadHarbour reads it, every part in its rest place.
    b=open(R+'Harbour.bytes','rb').read();o=0
    def i32():
        nonlocal o;v=struct.unpack_from('<i',b,o)[0];o+=4;return v
    def f32(n):
        nonlocal o;v=np.frombuffer(b,'<f4',n,o).copy();o+=4*n;return v
    size=i32();open(I+'HarbourSkin.png','wb').write(b[o:o+size]);o+=size
    Ps=[];Fs=[];Us=[];base=0
    for _ in range(i32()):
        n=i32();m=i32()
        P=f32(n*3).reshape(n,3);P[:,0]*=-1;f32(n*3)
        U=f32(n*2).reshape(n,2);U[:,1]=1-U[:,1]
        t=np.frombuffer(b,'<u2',m,o).astype(np.int64).reshape(-1,3);o+=2*m
        org=f32(3);org[0]*=-1;track=i32()
        if track==4:f32(6*n*6)
        if track:f32(193*(6 if track==4 else 4 if track==2 else 3))
        Ps.append(P+org);Fs.append(t[:,[0,2,1]]+base);Us.append(U);base+=n
    assert o==len(b)
    return np.vstack(Ps),np.vstack(Fs),np.vstack(Us)
def mill():
    # The mill with its sails turned a little off the cross, about the hub as the game turns them.
    P,F,U=textured('Mill');Ps,Fs,Us=textured('MillSails')
    a=np.radians(20);ax=np.array([0,-.14,.99]);ax/=np.linalg.norm(ax)
    K=np.array([[0,-ax[2],ax[1]],[ax[2],0,-ax[0]],[-ax[1],ax[0],0]]);Rm=np.eye(3)+np.sin(a)*K+(1-np.cos(a))*K@K
    Ps=Ps@Rm.T+np.array([0,5.906,-2.606])
    return np.vstack([P,Ps]),np.vstack([F,Fs+len(P)]),np.vstack([U,Us])
def colored(name):
    b=open(R+name+'.bytes','rb').read();n=len(b)//15;P=[];C=[]
    for i in range(n):
        P.append(struct.unpack_from('<3f',b,i*15));C.append(b[i*15+12:i*15+15])
    return np.array(P,np.float32),np.arange(n).reshape(-1,3),np.array([list(c) for c in C],np.float32)
def peasant():
    b=open(R+'Peasant.bytes','rb').read();n,m=struct.unpack('<ii',b[:8])
    v=np.frombuffer(b[8:8+n*32],'<f4').reshape(n,8);F=np.frombuffer(b[8+n*32:8+n*32+4*m],'<i4').reshape(-1,3)
    return v[:,:3].copy(),F,v[:,6:8].copy()
def rigged(name):
    b=open(R+name+'.bytes','rb').read();o=0
    def i32():
        nonlocal o;x=struct.unpack_from('<i',b,o)[0];o+=4;return x
    n=i32();o+=4*n+64*n;parts=i32();P=[];U=[];F=[];base=0
    for _ in range(parts):
        L=i32();p=np.frombuffer(b[o:o+12*L],'<f4').reshape(L,3);o+=24*L
        u=np.frombuffer(b[o:o+8*L],'<f4').reshape(L,2).copy();o+=8*L;u[:,1]=1-u[:,1];o+=32*L
        t=i32();f=np.frombuffer(b[o:o+4*t],'<i4').reshape(-1,3)[:,[0,2,1]]+base;o+=4*t
        P.append(p);U.append(u);F.append(f);base+=L
    return np.vstack(P),np.vstack(F),np.vstack(U)
def boat():
    # Resources/FishingBoat.bytes as FishingBoat.LoadBoat reads it: the hull and its rowers at the first
    # frame of the stroke. Palette parts take their colour from a band added under the skin.
    b=open(R+'FishingBoat.bytes','rb').read();o=0
    def i32():
        nonlocal o;v=struct.unpack_from('<i',b,o)[0];o+=4;return v
    def f32(n):
        nonlocal o;v=np.frombuffer(b,'<f4',n,o).copy();o+=4*n;return v
    size=i32();skin=np.asarray(Image.open(io.BytesIO(b[o:o+size])).convert('RGB')).astype(np.float32);o+=size
    colors=i32();pal=(np.clip(f32(colors*3).reshape(colors,3),0,1)**(1/2.2))*255
    H,W=skin.shape[:2];band=16;cell=W//colors
    strip=np.zeros((band,W,3),np.float32)
    for c in range(colors):strip[:,c*cell:(c+1)*cell]=pal[c]
    tex=np.vstack([skin,strip]);TH=H+band
    Ps=[];Fs=[];Us=[];base=0
    for _ in range(i32()):
        first=len(Ps)
        for _ in range(i32()):
            color=i32();n=i32();m=i32()
            P=f32(n*3).reshape(n,3);P[:,0]*=-1;f32(n*3)
            if color==0:U=f32(n*2).reshape(n,2);U[:,1]=1-(1-U[:,1])*H/TH
            else:U=np.tile([[(color+.5)*cell/W,band*.5/TH]],(n,1)).astype(np.float32)
            t=np.frombuffer(b,'<u2',m,o).astype(np.int64).reshape(-1,3);o+=2*m
            Ps.append(P);Fs.append(t+base);Us.append(U);base+=n
        k=i32();pos=f32(3*k).reshape(k,3);pos[:,0]*=-1
        k=i32();rot=f32(4*k).reshape(k,4);x,y,z,w=rot[0,0],-rot[0,1],-rot[0,2],rot[0,3]
        M=np.array([[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]])
        for j in range(first,len(Ps)):Ps[j]=Ps[j]@M.T+pos[0]
    assert o==len(b),(o,len(b))
    return np.vstack(Ps),np.vstack(Fs),np.vstack(Us),tex
def shoot(P,F,look,yaw,pitch=-24,size=128,pad=.08,uv=True,flipv=False):
    S=size*3
    a=np.radians(yaw);Ry=np.array([[np.cos(a),0,np.sin(a)],[0,1,0],[-np.sin(a),0,np.cos(a)]])
    b=np.radians(pitch);Rx=np.array([[1,0,0],[0,np.cos(b),-np.sin(b)],[0,np.sin(b),np.cos(b)]])
    V=P@Ry.T@Rx.T;lo=V.min(0);hi=V.max(0);c=(lo+hi)/2;sc=S*(1-2*pad)/max(hi[0]-lo[0],hi[1]-lo[1])
    X=(V[:,0]-c[0])*sc+S/2;Y=S/2-(V[:,1]-c[1])*sc;Z=V[:,2]
    img=np.zeros((S,S,4),np.float32);zb=np.full((S,S),1e9);L=np.array([-.35,.8,-.5]);L/=np.linalg.norm(L)
    if uv:tex=look[0];TH,TW=tex.shape[:2];U=look[1]
    for t in F:
        x,y,z=X[t],Y[t],Z[t];n=np.cross(V[t[1]]-V[t[0]],V[t[2]]-V[t[0]]);nn=np.linalg.norm(n)
        if nn==0:continue
        sh=.55+.55*abs(n@L/nn)
        x0,x1=int(max(0,x.min())),int(min(S-1,x.max()+1));y0,y1=int(max(0,y.min())),int(min(S-1,y.max()+1))
        if x1<x0 or y1<y0:continue
        gx,gy=np.meshgrid(np.arange(x0,x1+1)+.5,np.arange(y0,y1+1)+.5)
        den=(y[1]-y[2])*(x[0]-x[2])+(x[2]-x[1])*(y[0]-y[2])
        if abs(den)<1e-9:continue
        w0=((y[1]-y[2])*(gx-x[2])+(x[2]-x[1])*(gy-y[2]))/den;w1=((y[2]-y[0])*(gx-x[2])+(x[0]-x[2])*(gy-y[2]))/den;w2=1-w0-w1
        mk=(w0>=0)&(w1>=0)&(w2>=0)
        if not mk.any():continue
        zz=w0*z[0]+w1*z[1]+w2*z[2];sub=zb[y0:y1+1,x0:x1+1];mk&=zz<sub
        if uv:
            q=U[t];u=w0*q[0,0]+w1*q[1,0]+w2*q[2,0];v=w0*q[0,1]+w1*q[1,1]+w2*q[2,1]
            px=np.clip((np.mod(u,1)*TW).astype(int),0,TW-1);py=np.clip(((1-np.mod(v,1))*TH).astype(int),0,TH-1)
            col=tex[py,px]
        else:
            C=look[t];col=w0[...,None]*C[0]+w1[...,None]*C[1]+w2[...,None]*C[2]
        sub[mk]=zz[mk];blk=img[y0:y1+1,x0:x1+1];blk[...,:3][mk]=(col*sh)[mk];blk[...,3][mk]=255
    im=Image.fromarray(img.clip(0,255).astype(np.uint8),'RGBA').resize((size,size),Image.LANCZOS)
    return im
def T(n):return np.asarray(Image.open(R+n).convert('RGB')).astype(np.float32)
Y=float(sys.argv[1]) if len(sys.argv)>1 else -25
out=[]
for k,(loader,skin,yaw) in enumerate([(lambda:textured('House'),'HouseSkin.png',Y),(lambda:colored('Storehouse'),None,Y),(mill,'MillSkin.png',Y),
    (lambda:textured('Barracks'),'BarracksSkin.png',Y),(lambda:textured('Mine'),'MineSkin.png',Y),(lambda:textured('Foundry'),'FoundrySkin.png',Y),
    (lambda:textured('TownCenter'),'TownCenterSkin.png',Y),(lambda:textured('Lodge'),'LodgeSkin.png',Y),(lambda:textured('Fishery'),'FisherySkin.png',Y),
    (lambda:textured('Academy'),'AcademySkin.png',Y),(peasant,'PeasantSkin.png',Y+180),(lambda:rigged('Spearman'),'SpearmanSkin.png',Y+180),(lambda:rigged('Guard'),'GuardPalette.png',Y+180),(lambda:textured('Sawmill'),'SawmillSkin.png',Y),(lambda:textured('Market'),'MarketSkin.png',Y),(harbour,None,Y+180),(lambda:rigged('Swordsman'),'SwordsmanSkin.png',Y+180),(boat,'BOAT',Y+90),(lambda:textured('Frigate'),'FrigateSkin.png',Y)]):
    if loader is None:
        v=Image.open(R+'Village.png').convert('RGBA').crop((844,890,844+405,890+317))
        cv=Image.new('RGBA',(405,405));cv.paste(v,(0,44));out.append(cv.resize((128,128),Image.LANCZOS));continue
    if loader is boat:
        P,F,L,tex=boat();out.append(shoot(P,F,(tex,L),yaw));continue
    P,F,L=loader()
    if loader is harbour:skin='HARBOUR'
    out.append(shoot(P,F,(T(skin) if skin!='HARBOUR' else np.asarray(Image.open(I+'HarbourSkin.png').convert('RGB')).astype(np.float32),L) if skin else L,yaw,uv=skin is not None))
sheet=Image.new('RGBA',(128*len(out),128))
for i,im in enumerate(out):sheet.paste(im,(128*i,0))
sheet.save(R+'Icons.bytes',format='PNG',optimize=True)
prev=Image.new('RGBA',sheet.size,(60,44,30,255));prev.alpha_composite(sheet);prev.convert('RGB').save(I+'foe-icons-preview.png');print('preview:',I+'foe-icons-preview.png')
