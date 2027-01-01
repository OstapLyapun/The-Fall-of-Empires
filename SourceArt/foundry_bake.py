"""Bakes the procedural PBR foundry (foundry.py) into the game's model format.

Run with Blender's Python module:  python foundry_bake.py   (pip install bpy==5.3.1)
foundry.py builds the foundry with 13 PBR materials. The game's shader reads one texture,
so base colour, ambient occlusion and the glow of molten metal are baked by Cycles into one
atlas (Assets/FoE/Resources/FoundrySkin.png). The mesh goes to Foundry.bytes: Y up, 5.4 wide.
"""
import bpy,mathutils,numpy as np,struct,os,runpy
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
R=os.path.join(HERE,'..','Assets','FoE','Resources')+os.sep
runpy.run_path(os.path.join(HERE,'foundry.py'),run_name='foundry')['main']()
# Only the building and the props around it: the wide ground and far piles stay out.
bpy.context.view_layer.update()
keep=[]
for o in list(bpy.data.objects):
    if o.type!='MESH':continue
    ws=[o.matrix_world@mathutils.Vector(c) for c in o.bound_box]
    lo=[min(w[i] for w in ws) for i in range(3)];hi=[max(w[i] for w in ws) for i in range(3)]
    if o.name in('Cube','FD_Ground') or lo[0]<-9 or hi[0]>9 or lo[1]<-6.6 or hi[1]>6.6:
        bpy.data.objects.remove(o,do_unlink=True);continue
    keep.append(o)
print('kept',len(keep))
bpy.ops.object.select_all(action='DESELECT')
for o in keep:o.select_set(True)
bpy.context.view_layer.objects.active=keep[0]
bpy.ops.object.join()
ob=bpy.context.view_layer.objects.active
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
me=ob.data
me.uv_layers[0].active_render=True
at=me.uv_layers.new(name='atlas');me.uv_layers.active_index=1
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=0.004,area_weight=0.0,scale_to_bounds=False)
bpy.ops.object.mode_set(mode='OBJECT')
me=ob.data;at=me.uv_layers['atlas'];src=me.uv_layers['UVMap']
me.uv_layers.active_index=1
src.active_render=True
S=2048
sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.device='CPU'
sc.render.bake.margin=6;sc.render.bake.use_clear=True
def target(name,noncolor):
    img=bpy.data.images.new(name,S,S,float_buffer=True)
    if noncolor:img.colorspace_settings.name='Non-Color'
    for m in me.materials:
        if m is None or not m.use_nodes:continue
        nt=m.node_tree
        for n in [n for n in nt.nodes if n.name=='BAKE_T']:nt.nodes.remove(n)
        t=nt.nodes.new('ShaderNodeTexImage');t.name='BAKE_T';t.image=img
        for n in nt.nodes:n.select=False
        t.select=True;nt.nodes.active=t
    return img
def grab(img):
    return np.array(img.pixels[:],np.float32).reshape(S,S,4)[::-1,:,:3]
img=target('color',False);sc.cycles.samples=4
bpy.ops.object.bake(type='DIFFUSE',pass_filter={'COLOR'},uv_layer='atlas');col=grab(img)
img=target('ao',True);sc.cycles.samples=48
bpy.ops.object.bake(type='AO',uv_layer='atlas');ao=grab(img)[...,0]
img=target('emit',False);sc.cycles.samples=4
bpy.ops.object.bake(type='EMIT',uv_layer='atlas');em=grab(img)
# Geometry: one vertex per corner; Blender's Z-up right-handed frame becomes the game's
# (x, z, y), which mirrors it, so the winding is reversed., Blender Z-up right-handed -> game Y-up (x, z, y), winding reversed
me.calc_loop_triangles()
P=[];N=[];U=[];I=[]
for t in me.loop_triangles:
    for k in (0,2,1):
        l=t.loops[k];v=me.vertices[me.loops[l].vertex_index].co;n=t.split_normals[k];uv=at.data[l].uv
        P.append((v.x,v.z,v.y));N.append((n[0],n[2],n[1]));U.append((uv.x,uv.y));I.append(len(I))
P=np.array(P,np.float32);N=np.array(N,np.float32);U=np.array(U,np.float32)
lin=col*(.42+.58*ao[...,None])+em
srgb=np.where(lin<=.0031308,12.92*lin,1.055*np.power(np.clip(lin,0,None),1/2.4)-.055)
Image.fromarray((np.clip(srgb,0,1)*255+.5).astype(np.uint8)).save(R+'FoundrySkin.png',optimize=True)
P[:,0]-=(P[:,0].min()+P[:,0].max())/2;P[:,2]-=(P[:,2].min()+P[:,2].max())/2
P*=5.4/max(np.ptp(P[:,0]),np.ptp(P[:,2]));P[:,1]-=P[:,1].min()+.04
n=len(P)
open(R+'Foundry.bytes','wb').write(struct.pack('<ii',n,n)+np.hstack([P,N,U]).astype('<f4').tobytes()+np.arange(n,dtype='<i4').tobytes())
print('Foundry:',n//3,'triangles')
