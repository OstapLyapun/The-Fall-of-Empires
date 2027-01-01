# python3 SourceArt/copper.py [output folder]
# A copper deposit: a cracked pit in the ground, floored with dark rubble and glowing copper veins,
# broken grey slabs on its rim, veined boulders inside and dark cracks running out into the grass.
# Writes Copper.bytes (the game's textured mesh format, about 1 unit across) and CopperSkin.png.
import numpy as np,struct,sys
from PIL import Image,ImageDraw,ImageFilter
R=sys.argv[1] if len(sys.argv)>1 else 'Assets/FoE/Resources/'
if not R.endswith('/'):R+='/'
rng=np.random.default_rng(14)
def noise2(h,w,scale):
    g=rng.random((h//scale+2,w//scale+2))
    im=Image.fromarray((g*255).astype(np.uint8)).resize((w+2*scale,h+2*scale),Image.BICUBIC)
    return np.asarray(im).astype(np.float32)[scale:scale+h,scale:scale+w]/255
def fbm(h,w,scales=(64,32,16,8,4)):
    a=sum(noise2(h,w,s)*(s/64)**.6 for s in scales);return (a-a.min())/(a.max()-a.min())
def veins(h,w,width):
    # Thin ridges of a noise field: where it crosses its middle value.
    n=fbm(h,w,(128,64,32,16));d=np.abs(n-.5);return np.clip(1-d/width,0,1)
S=1024
# Left half: grey rock with copper veins (boulders and slabs).
H,W=S,S//2
g=fbm(H,W);v=veins(H,W,.022)
rock=np.stack([88+70*g,86+66*g,84+60*g],-1)
ore=np.array([196,72,38]);hot=np.array([255,150,70])
rock=rock*(1-v[...,None]*.9)+(ore*v[...,None]*.9)+hot*(v[...,None]**6)*.5
# Right half: the pit floor, dark rubble cells with molten-looking copper between them.
cells=np.zeros((H,W),np.float32);im=Image.new('L',(W,H),0);d=ImageDraw.Draw(im)
for _ in range(1100):
    x,y=rng.integers(0,W),rng.integers(0,H);r=rng.integers(9,26)
    pts=[(x+np.cos(a)*r*(.7+.5*rng.random()),y+np.sin(a)*r*(.7+.5*rng.random())) for a in np.linspace(0,2*np.pi,7)[:-1]]
    d.polygon(pts,fill=int(140+100*rng.random()))
cells=np.asarray(im.filter(ImageFilter.GaussianBlur(1))).astype(np.float32)/255
gap=np.clip(1.25-cells*4,0,1)
g2=fbm(H,W)
floor=np.stack([40+60*cells*g2+20*cells,38+55*cells*g2+16*cells,36+50*cells*g2+14*cells],-1)
glow=gap*np.clip(fbm(H,W,(64,32,16))*1.7-.32,0,1)
floor=floor*(1-glow[...,None])+(np.array([178,42,22])*glow[...,None])+np.array([255,120,40])*(glow[...,None]**3)*.6
tex=np.concatenate([rock,floor],1)
tex[:40,:40]=(24,20,18)  # crack colour
Image.fromarray(tex.clip(0,255).astype(np.uint8)).save(R+'CopperSkin.png',optimize=True)
CRACK=(20/S,1-20/S)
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
ICO={0:icosphere(0),1:icosphere(1)}
P=[];N=[];U=[];I=[]
def add(p,n,u,f):
    o=sum(len(x) for x in P);P.append(np.asarray(p,float));N.append(np.asarray(n,float));U.append(np.asarray(u,float));I.append(np.asarray(f)+o)
# The pit: a jagged star, sunk in the middle, floor texture mapped from above.
k=22;ang=(np.arange(k)+(rng.random(k)-.5)*.6)*2*np.pi/k;rad=np.where(np.arange(k)%2==0,.42,.31)*(1+.3*(rng.random(k)-.5))
rim=np.stack([np.cos(ang)*rad,np.full(k,.012),np.sin(ang)*rad],1)
ring2=rim*np.array([.86,0,.86])+np.array([0,-.06,0])
pts=np.vstack([[0,-.07,0],ring2,rim])
uv=np.stack([.5+.5*(.5+pts[:,0]*.95),.5+pts[:,2]*.95],1)
f=[]
for i in range(k):
    j=(i+1)%k;f+=[(0,1+j,1+i),(1+i,1+j,1+k+j),(1+i,1+k+j,1+k+i)]
add(pts,np.tile([0,1,0],(len(pts),1)),uv,np.array(f))
# Its broken wall, in rock texture, from the rim down to the floor.
wall=np.vstack([rim,ring2]);wu=np.stack([.02+.46*(np.arange(2*k)%k)/k,np.r_[np.full(k,.3),np.full(k,.22)]],1)
wf=[]
for i in range(k):
    j=(i+1)%k;wf+=[(i,j,k+j),(i,k+j,k+i)]
out=np.vstack([rim*np.array([-1,0,-1]),rim*np.array([-1,0,-1])]);out/=np.linalg.norm(out,axis=1,keepdims=True)
add(wall,out,wu,np.array(wf))
def boulder(c,r,squash,yaw=0,level=1):
    V,F=ICO[level];q=rng.random(3)*9
    d=1+.18*np.sin(V[:,0]*3+q[0])*np.sin(V[:,1]*4+q[1])*np.sin(V[:,2]*3+q[2])
    # Faceted, chipped stone: flatten the noise into a few planes.
    p=V*d[:,None]*r*np.array([1,squash,1]);cy,sy=np.cos(yaw),np.sin(yaw)
    p=p@np.array([[cy,0,-sy],[0,1,0],[sy,0,cy]])
    u=np.stack([.02+.46*((np.arctan2(V[:,2],V[:,0])/(2*np.pi)+.5+rng.random())%1),.05+.9*(V[:,1]*.5+.5)*.5+rng.random()*.4],1)
    add(p+c,V,u,F)
# Broken slabs standing on the rim, leaning out.
for i in rng.choice(k,7,replace=False):
    c=rim[i]*.9;boulder(c+np.array([0,.02,0]),.04+.02*rng.random(),1.5+.5*rng.random(),ang[i],0)
# Veined boulders in the pit.
for _ in range(9):
    a=rng.random()*2*np.pi;r=.22*np.sqrt(rng.random())
    boulder(np.array([np.cos(a)*r,-.055,np.sin(a)*r]),.025+.025*rng.random(),.6+.3*rng.random(),rng.random()*6,0)
# Dark cracks running out from the rim into the ground, forking once.
def crack(a,b,w0,w1):
    d=b-a;L=np.linalg.norm(d);d/=L;s=np.array([-d[2],0,d[0]])
    p=[a+s*w0,a-s*w0,b+s*w1,b-s*w1];p=[q+np.array([0,.014,0]) for q in p]
    add(p,np.tile([0,1,0],(4,1)),np.tile(CRACK,(4,1)),np.array([(0,2,1),(1,2,3)]))
for i in range(k):
    if rng.random()<.45:continue
    a=rim[i].copy();a[1]=0;d=a/np.linalg.norm(a);w=.008
    for seg in range(3+rng.integers(0,2)):
        t=np.arctan2(d[2],d[0])+(rng.random()-.5)*.9;d=np.array([np.cos(t),0,np.sin(t)])
        b=a+d*(.04+.04*rng.random());crack(a,b,w,w*.7)
        if seg==1:
            t2=t+(.6 if rng.random()<.5 else -.6);crack(b,b+np.array([np.cos(t2),0,np.sin(t2)])*.07,w*.6,.002)
        a=b;w*=.7
P=np.concatenate(P);N=np.concatenate(N);U=np.concatenate(U);I=np.concatenate(I)
open(R+'Copper.bytes','wb').write(struct.pack('<ii',len(P),I.size)+np.hstack([P,N,U]).astype('<f4').tobytes()+I.astype('<i4').tobytes())
print('copper tris',len(I),'span',P[:,0].min(),P[:,0].max())
