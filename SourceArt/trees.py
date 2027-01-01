# python3 SourceArt/trees.py [output folder]
# Procedural oak and birch: tapered bark limbs and a crown of noisy leaf clumps, one 1024 px atlas per species
# (bark on the left half, leaves on the right), written in the game's textured mesh format, 1 unit tall.
import numpy as np,struct,sys,os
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
SPRITES={'oak':(6,424,436,415),'birch':(874,404,347,437)}
def sprite(kind):
    x,y,w,h=SPRITES[kind]
    return np.asarray(Image.open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','Assets','FoE','Resources','Village.png')).convert('RGBA').crop((x,y,x+w,y+h))).astype(np.float32)
def leaves_from(kind,rng):
    # Patches of the sprite's own foliage tiled over the leaf half; rows shade dark (v=0) to lit (v=1).
    src=sprite(kind);H,W=1024,512;P=48
    a=src[...,3];c=src[...,:3]
    green=(a>(250 if kind=='oak' else 100))&(c[...,1]>c[...,2]*1.15)&(c[...,1]>=c[...,0]*.9)
    need=.97 if kind=='oak' else .8
    ok=[(y,x) for y in range(0,src.shape[0]-P,6) for x in range(0,src.shape[1]-P,6) if green[y:y+P,x:x+P].mean()>need]
    # Gaps in a sparse crown (sky, twigs) take the patch's own mean leaf colour.
    c=c.copy();mean=c[green].mean(0)*.8;c[~green]=mean
    if kind=='birch':c=c*np.array([1.12,1.25,1.0])
    out=np.zeros((H,W,3),np.float32);wsum=np.zeros((H,W,1),np.float32)
    win=np.outer(np.hanning(P+2)[1:-1],np.hanning(P+2)[1:-1])[...,None]+1e-3
    for yy in range(-P//2,H,P//3):
        for xx in range(-P//2,W,P//3):
            y,x=ok[rng.integers(len(ok))];patch=c[y:y+P,x:x+P]
            y0,x0=max(yy,0),max(xx,0);y1,x1=min(yy+P,H),min(xx+P,W)
            out[y0:y1,x0:x1]+=patch[y0-yy:y1-yy,x0-xx:x1-xx]*win[y0-yy:y1-yy,x0-xx:x1-xx]
            wsum[y0:y1,x0:x1]+=win[y0-yy:y1-yy,x0-xx:x1-xx]
    out/=wsum
    return out*np.linspace(1.4,.72,H)[:,None,None]
def bark_from(kind,rng):
    if kind=='birch':
        c=bark('birch',rng)
        return c
    src=sprite('oak')[300:395,170:240,:3].copy()
    # The sprite's deep cracks read as holes on a model: lift them to dark bark.
    lum=src.mean(-1,keepdims=True);src=np.where(lum<55,src*.35+np.array([62,48,34])*.65,src)
    tile=np.asarray(Image.fromarray(src.astype(np.uint8)).resize((128,180),Image.BICUBIC)).astype(np.float32)
    return np.tile(tile,(6,4,1))[:1024,:512]
def atlas(kind,seed):
    rng=np.random.default_rng(seed)
    a=np.concatenate([bark_from(kind,rng),leaves_from(kind,rng)],1)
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
ICO={0:icosphere(0),1:icosphere(1),2:icosphere(2)}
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
def rot(v,axis,ang):
    axis=axis/np.linalg.norm(axis);return v*np.cos(ang)+np.cross(axis,v)*np.sin(ang)+axis*(axis@v)*(1-np.cos(ang))
def tree(kind,seed):
    rng=np.random.default_rng(seed);m=Mesh();tips=[]
    def grow(a,d,L,r,depth):
        b=a+d*L;m.limb(a,b,r,r*.62,rng,7 if depth==0 else 5,3 if depth==0 else 2)
        if depth==2 or (kind=='birch' and depth==1):
            tips.append(b)
            if kind=='birch':tips.append(a+d*L*.55)
            return
        n=3 if depth<=1 and kind=='oak' else 2 if depth==0 else 2
        for i in range(n):
            side=rot(np.cross(d,[0,1,0]) if abs(d[1])<.95 else np.array([1.,0,0]),d,2*np.pi*i/n+rng.random())
            nd=rot(d,side,(.55 if kind=='oak' else .35)+.3*rng.random());nd[1]=max(nd[1],.15);nd/=np.linalg.norm(nd)
            grow(b,nd,L*(.62+.12*rng.random()),r*.62,depth+1)
    if kind=='oak':
        # Short flared trunk that splits low into thick spreading limbs.
        m.limb(np.array([0,-.04,0]),np.array([0,.06,0]),.1,.068,rng,10,1)
        top=np.array([0,.22,0]);m.limb(np.array([0,.06,0]),top,.068,.055,rng,10,2)
        for i in range(5):
            g=2*np.pi*i/5+rng.random()*.5;tilt=.75+.4*rng.random()
            d=np.array([np.cos(g)*np.sin(tilt),np.cos(tilt),np.sin(g)*np.sin(tilt)])
            grow(top,d,.3+.06*rng.random(),.045,1)
        clumps=[(t,.085+.02*rng.random(),.85) for t in tips]
        # Small leaf clusters spread evenly over a dome, down its sides, so the crown reads as one
        # round mass of many tufts, as in the oak sprite.
        n=26
        for i in range(n):
            z=1-1.6*(i+.5)/n;e=np.arccos(z);g=i*2.39996+rng.random()*.3;k=.88+.2*rng.random()
            c=np.array([np.sin(e)*np.cos(g)*.4*k,.58+np.cos(e)*.34*k,np.sin(e)*np.sin(g)*.4*k])
            clumps.append((c,.095+.025*rng.random(),.85))
    else:
        # Slender white stem to the top, thin branches rising from it, foliage hanging in long tresses.
        lean=np.array([(rng.random()-.5)*.08,1,(rng.random()-.5)*.08]);lean/=np.linalg.norm(lean)
        m.limb(np.array([0,-.04,0]),lean*.55,.034,.022,rng,8,4);m.limb(lean*.55,lean*.98,.022,.008,rng,7,3)
        for i in range(10):
            h=.22+.66*i/9;a=lean*h;g=i*2.4+rng.random()*.5;tilt=.85+.35*rng.random()
            d=np.array([np.cos(g)*np.sin(tilt),np.cos(tilt),np.sin(g)*np.sin(tilt)])
            grow(a,d,(.32+.08*rng.random())*(1.15-.8*abs(h-.45)),.012,1)
        tips.append(lean*.97)
        clumps=[]
        for t in tips:
            # Weeping tresses: strings of small tufts hanging below each twig.
            for k in range(4):
                clumps.append((t+np.array([(rng.random()-.5)*.08,-.03-.055*k,(rng.random()-.5)*.08]),.052+.014*rng.random(),1.5))
    P=np.array([c for c,r,q in clumps]);top=P[:,1].max()+.1;bottom=P[:,1].min()-.1;cen=P.mean(0)
    for c,r,q in clumps:m.clump(c,r,q,cen,top,bottom,rng,1 if kind=='oak' else 0)
    return m
for kind,name in (('oak','Oak'),('birch','Birch')):
    atlas(kind,{'oak':5,'birch':9}[kind]).save(R+name+'Skin.png',optimize=True)
    for v in (1,2):
        t=tree(kind,v*17+(3 if kind=='oak' else 11)).write(R+name+str(v)+'.bytes')
        print(name,v,'tris',t)
