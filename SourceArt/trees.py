# python3 SourceArt/trees.py [output folder]
# Procedural oak and birch: tapered bark limbs and a crown of noisy leaf clumps, one 1024 px atlas per species
# (bark on the left half, leaves on the right), written in the game's textured mesh format, 1 unit tall.
import numpy as np,struct,sys
from PIL import Image,ImageDraw,ImageFilter
R=sys.argv[1] if len(sys.argv)>1 else 'Assets/FoE/Resources/'
if not R.endswith('/'):R+='/'
def noise2(h,w,scale,rng):
    g=rng.random((h//scale+2,w//scale+2))
    im=Image.fromarray((g*255).astype(np.uint8)).resize((w+2*scale,h+2*scale),Image.BICUBIC)
    return np.asarray(im).astype(np.float32)[scale:scale+h,scale:scale+w]/255
def fbm(h,w,rng,scales=(64,32,16,8,4)):
    a=sum(noise2(h,w,s,rng)*(s/64)**.6 for s in scales);return (a-a.min())/(a.max()-a.min())
def bark(kind,rng):
    H,W=1024,512
    if kind=='oak':
        n=fbm(H,W,rng);f=noise2(H,W//24,6,rng);f=np.asarray(Image.fromarray((f*255).astype(np.uint8)).resize((W,H),Image.BICUBIC))/255
        ridge=np.abs(np.sin(np.linspace(0,22*np.pi,W))[None,:]+.6*(f-.5)*3)
        v=.35+.45*n-.35*np.clip(1-ridge*2.2,0,1)
        c=np.stack([v*112,v*82,v*56],-1)
    else:
        n=fbm(H,W,rng,(32,16,8,4));v=.82+.16*n
        c=np.stack([v*236,v*232,v*222],-1)
        im=Image.fromarray(c.clip(0,255).astype(np.uint8));d=ImageDraw.Draw(im)
        for _ in range(420):
            x=rng.integers(0,W);y=rng.integers(0,H);l=rng.integers(8,60);t=rng.integers(2,7)
            d.rectangle([x,y,x+l,y+t],fill=tuple(int(a) for a in rng.integers(20,60,3)))
        for _ in range(60):
            x=rng.integers(0,W);y=rng.integers(0,H);r=rng.integers(10,34)
            d.ellipse([x-r,y-r*.6,x+r,y+r*.6],fill=(38,34,30))
        c=np.asarray(im.filter(ImageFilter.GaussianBlur(1.2))).astype(np.float32)
    return c
def leaves(kind,rng):
    # Rows run dark (shaded underside, v=0) to sunlit (v=1); many small leaf blotches.
    H,W=1024,512
    base=np.array([58,92,34] if kind=='oak' else [120,170,62],np.float32)
    im=Image.new('RGB',(W,H),tuple(int(a*.55) for a in base));d=ImageDraw.Draw(im)
    for _ in range(9000):
        x=rng.integers(0,W);y=rng.integers(0,H);r=rng.integers(5,13) if kind=='oak' else rng.integers(4,10)
        a=rng.random()*np.pi;dx,dy=np.cos(a)*r,np.sin(a)*r
        light=.55+.75*rng.random()*(.35+.65*(1-y/H))
        col=base*light*(1+.18*(rng.random(3)-.5))
        d.polygon([(x-dx,y-dy),(x-dy*.45,y+dx*.45),(x+dx,y+dy),(x+dy*.45,y-dx*.45)],fill=tuple(int(a) for a in col.clip(0,255)))
    c=np.asarray(im.filter(ImageFilter.GaussianBlur(.7))).astype(np.float32)
    shade=np.linspace(1.12,.5,H)[:,None,None]  # image row 0 is v=1 (top, lit)
    return c*shade
def atlas(kind,seed):
    rng=np.random.default_rng(seed)
    a=np.concatenate([bark(kind,rng),leaves(kind,rng)],1)
    return Image.fromarray(a.clip(0,255).astype(np.uint8))
def icosphere(n):
    t=(1+5**.5)/2
    V=[(-1,t,0),(1,t,0),(-1,-t,0),(1,-t,0),(0,-1,t),(0,1,t),(0,-1,-t),(0,1,-t),(t,0,-1),(t,0,1),(-t,0,-1),(-t,0,1)]
    F=[(0,11,5),(0,5,1),(0,1,7),(0,7,10),(0,10,11),(1,5,9),(5,11,4),(11,10,2),(10,7,6),(7,1,8),(3,9,4),(3,4,2),(3,2,6),(3,6,8),(3,8,9),(4,9,5),(2,4,11),(6,2,10),(8,6,7),(9,8,1)]
    V=[np.array(v,float)/np.linalg.norm(v) for v in V]
    for _ in range(n):
        mid={};F2=[]
        def m(a,b):
            k=(min(a,b),max(a,b))
            if k not in mid:
                p=V[a]+V[b];V.append(p/np.linalg.norm(p));mid[k]=len(V)-1
            return mid[k]
        for a,b,c in F:
            ab,bc,ca=m(a,b),m(b,c),m(c,a);F2+=[(a,ab,ca),(b,bc,ab),(c,ca,bc),(ab,bc,ca)]
        F=F2
    return np.array(V),np.array(F)
ICO={1:icosphere(1),2:icosphere(2)}
class Mesh:
    def __init__(s):s.P=[];s.N=[];s.U=[];s.I=[]
    def add(s,P,N,U,F):
        o=sum(len(p) for p in s.P);s.P.append(P);s.N.append(N);s.U.append(U);s.I.append(F+o)
    def limb(s,a,b,ra,rb,rng,sides=8,rings=4):
        ax=b-a;L=np.linalg.norm(ax);ax/=L
        x=np.cross(ax,[0,0,1] if abs(ax[2])<.9 else [1,0,0]);x/=np.linalg.norm(x);y=np.cross(ax,x)
        P=[];N=[];U=[];F=[];u0=rng.random()*.3
        for i in range(rings+1):
            t=i/rings;c=a+ax*L*t+(rng.random(3)-.5)*L*.06*(0<i<rings);r=ra+(rb-ra)*t
            for j in range(sides+1):
                g=2*np.pi*j/sides;n=np.cos(g)*x+np.sin(g)*y
                P.append(c+n*r*(1+.08*np.sin(3*g+i)));N.append(n);U.append((.01+.48*((u0+j/sides*.7)%1),min(.99,.02+t*L*1.3+u0)))
        for i in range(rings):
            for j in range(sides):
                p=i*(sides+1)+j;q=p+sides+1;F+=[(p,q,p+1),(p+1,q,q+1)]
        s.add(np.array(P),np.array(N),np.array(U),np.array(F))
    def clump(s,c,r,squash,crown,top,bottom,rng,level=2):
        V,F=ICO[level];k=rng.random(3)*9
        d=1+.22*np.sin(V[:,0]*4+k[0])*np.sin(V[:,1]*5+k[1])*np.sin(V[:,2]*4+k[2])+.1*np.sin(V@np.array([7,3,5])+k[2])
        P=c+V*d[:,None]*r*np.array([1,squash,1])
        out=P-crown;out/=np.linalg.norm(out,axis=1,keepdims=True)
        N=V*.45+out*.55;N/=np.linalg.norm(N,axis=1,keepdims=True)
        # Leaf UV: around for u, height in the crown and outwardness pick the shade row.
        lit=np.clip((P[:,1]-bottom)/(top-bottom),0,1)*.6+.4*np.clip(out[:,1]*.5+.5,0,1)
        ang=np.arctan2(V[:,2],V[:,0])/(2*np.pi)+.5
        U=np.stack([.51+.48*((ang*1.7+rng.random())%1),.03+.94*lit],1)
        s.add(P,N,U,F)
    def write(s,path):
        P=np.concatenate(s.P);N=np.concatenate(s.N);U=np.concatenate(s.U);I=np.concatenate(s.I)
        h=P[:,1].max();P=P/h
        buf=struct.pack('<ii',len(P),I.size)+np.hstack([P,N,U]).astype('<f4').tobytes()+I.astype('<i4').tobytes()
        open(path,'wb').write(buf);return len(I)
def tree(kind,seed):
    rng=np.random.default_rng(seed);m=Mesh()
    if kind=='oak':
        H=1.0;trunk_top=np.array([0,.36,0]);m.limb(np.array([0,-.04,0]),trunk_top,.085,.06,rng,10,4)
        crown=np.array([0,.66,0]);R=.36;n=9
    else:
        H=1.0;trunk_top=np.array([0,.5,0]);m.limb(np.array([0,-.04,0]),trunk_top,.042,.03,rng,8,5)
        m.limb(trunk_top,np.array([0,.86,0]),.03,.012,rng,7,3)
        crown=np.array([0,.68,0]);R=.19;n=18
    tips=[]
    for i in range(n):
        g=2*np.pi*(i/n)+rng.random()*.5
        if kind=='oak':
            up=.08+.3*rng.random();rad=R*(.45+.5*rng.random())
            c=crown+np.array([np.cos(g)*rad,up*(1 if i%3 else -.5),np.sin(g)*rad])
            r=.15+.07*rng.random()
        else:
            g=i*2.4+rng.random()*.4;yy=i/(n-1);rad=R*(.4+.6*rng.random())*(1-.55*abs(yy-.42)*1.6)
            c=np.array([np.cos(g)*rad,.42+yy*.5,np.sin(g)*rad]);r=.075+.04*rng.random()
        tips.append((c,r))
    if kind=='oak':tips.append((crown+np.array([0,.2,0]),.2))
    else:tips.append((np.array([0,.95,0]),.07))
    for c,r in tips:
        start=trunk_top if kind=='oak' else np.array([0,np.clip(c[1]-.12,.45,.85),0])
        m.limb(start,start+(c-start)*.8,.034 if kind=='oak' else .012,.012 if kind=='oak' else .005,rng,6,2)
    ys=[c[1] for c,r in tips];top=max(ys)+.2;bottom=min(ys)-.2;cen=np.mean([c for c,r in tips],0)
    for c,r in tips:m.clump(c,r,.8 if kind=='oak' else 1.25,cen,top,bottom,rng,2 if kind=='oak' else 1)
    return m
for kind,name in (('oak','Oak'),('birch','Birch')):
    atlas(kind,{'oak':5,'birch':9}[kind]).save(R+name+'Skin.png',optimize=True)
    for v in (1,2):
        t=tree(kind,v*17+(3 if kind=='oak' else 11)).write(R+name+str(v)+'.bytes')
        print(name,v,'tris',t)
