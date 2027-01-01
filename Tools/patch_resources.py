"""Puts resources from Assets/FoE/Resources into a built player without Unity.

Usage: python3 Tools/patch_resources.py <player folder> <name> [<name> ...]
Each name is a file in Assets/FoE/Resources: Name.bytes becomes a TextAsset and NameSkin.png
(any .png) a Texture2D (DXT1 with a full mip chain). A resource already in the player is replaced in place;
a new one is cloned from an existing one (the first Barracks, PeasantSkin: its data is replaced) and added to the ResourceManager,
so Resources.Load finds it. Icons.bytes is always refreshed. Needs: pip install UnityPy pillow.
"""
import UnityPy,copy,struct,sys,os
from PIL import Image
R=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','Assets','FoE','Resources')+os.sep
D=os.path.join(sys.argv[1],'TheFallOfEmpires_Data')+os.sep
names=['Icons']+[n for n in sys.argv[2:] if n!='Icons']
env=UnityPy.load(D+'resources.assets',D+'resources.assets.resS')
sf=list(env.files.values())[0];objs=sf.objects
for o in list(objs.values()):o.set_raw_data(o.get_raw_data())
def st(b):
    p=struct.pack('<i',len(b))+b;return p+b'\0'*((-len(p))%4)
def find(t,n,first=False):
    h=[p for p,o in objs.items() if o.type.name==t and o.peek_name()==n];assert first or len(h)<=1,(t,n,h);return h[0] if h else None
def clone(src):
    nid=max(objs)+1;o=copy.copy(objs[src]);o.path_id=nid;o.set_raw_data(objs[src].get_raw_data());objs[nid]=o;return nid
ADD=[]
for nm in names:
    texture=os.path.exists(R+nm+'.png') and not os.path.exists(R+nm+'.bytes')
    if not texture:
        pid=find('TextAsset',nm)
        if pid is None:pid=clone(find('TextAsset','Barracks',True));ADD.append((nm.lower(),pid))
        objs[pid].set_raw_data(st(nm.encode())+st(open(R+nm+'.bytes','rb').read()))
    else:
        pid=find('Texture2D',nm)
        if pid is None:pid=clone(find('Texture2D','PeasantSkin',True));ADD.append((nm.lower(),pid))
        t=objs[pid].read();t.m_Name=nm
        t.m_StreamData.offset=0;t.m_StreamData.size=0;t.m_StreamData.path=''
        # A full mip chain down to 1 × 1: 12 levels for 2048, 11 for 1024. A count beyond the data leaves
        # the texture unloadable and the model black.
        img=Image.open(R+nm+'.png').convert('RGB');mips=max(img.size).bit_length()
        t.set_image(img,target_format=10,mipmap_count=mips);t.m_MipCount=mips;t.save()
    print(nm,'texture' if texture else 'text','new' if any(p==pid for _,p in ADD) else 'replaced')
open(D+'resources.assets','wb').write(sf.save())
if ADD:
    g=UnityPy.load(D+'globalgamemanagers')
    for x in g.objects:
        if x.type.name=='ResourceManager':
            tt=x.read_typetree();c=tt['m_Container']
            fid=[v for k,v in c if k=='peasantskin'][0]['m_FileID']
            c+=[(k,{'m_FileID':fid,'m_PathID':v}) for k,v in ADD];c.sort(key=lambda z:z[0])
            tt['m_Container']=c;x.save_typetree(tt);gf=x.assets_file
    for x in list(gf.objects.values()):
        if x.data is None:x.set_raw_data(x.get_raw_data())
    open(D+'globalgamemanagers','wb').write(gf.save())
# Read everything back.
env=UnityPy.load(D+'resources.assets',D+'resources.assets.resS')
for o in env.objects:
    if o.type.name=='TextAsset' and o.peek_name() in names:
        d=o.read();b=d.m_Script.encode('utf-8','surrogateescape') if isinstance(d.m_Script,str) else bytes(d.m_Script)
        assert b==open(R+o.peek_name()+'.bytes','rb').read(),o.peek_name()
print('ok')
