"""Bakes the frigate of the ship kit (frigate_static.glb) into the game's model format.

Run with Blender's Python module:  python3 SourceArt/frigate.py [path/to/frigate_static.glb]
(default SourceArt/frigate_static.glb; pip install bpy==5.3.1). Needs numpy, pillow.
The kit's frigate has 19 PBR materials and about 125 thousand triangles. The game's shader reads
one texture, so the ship is decimated, unwrapped to one atlas, and its base colour with ambient
occlusion is baked by Cycles into Assets/FoE/Resources/FrigateSkin.png. Metals bake as their
base colour, because the diffuse pass of a metal is black. The mesh goes to Frigate.bytes:
Y up, the bow along +X, the waterline at y = 0, scaled from metres to map cells.
"""
import bpy,mathutils,numpy as np,struct,os,sys
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
R=os.path.join(HERE,'..','Assets','FoE','Resources')+os.sep
src=sys.argv[1] if len(sys.argv)>1 else os.path.join(HERE,'frigate_static.glb')
SCALE=.17      # 38 m of hull become six and a half cells
KEEP=.3        # share of triangles kept by the decimation
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
parts=[o for o in bpy.data.objects if o.type=='MESH']
# Empties (gun muzzles) and the node hierarchy are not needed: everything becomes one mesh.
bpy.ops.object.select_all(action='DESELECT')
for o in parts:o.select_set(True)
bpy.context.view_layer.objects.active=parts[0]
bpy.ops.object.join()
ob=bpy.context.view_layer.objects.active
ob.parent=None
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
ob.matrix_world=mathutils.Matrix.Identity(4)
for o in list(bpy.data.objects):
    if o!=ob:bpy.data.objects.remove(o,do_unlink=True)
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=.0005)
bpy.ops.object.mode_set(mode='OBJECT')
d=ob.modifiers.new('less','DECIMATE');d.ratio=KEEP;d.use_collapse_triangulate=True
bpy.ops.object.modifier_apply(modifier='less')
me=ob.data
print('triangles',sum(len(p.vertices)-2 for p in me.polygons))
# Metals bake as their colour.
for m in me.materials:
    if m is None or not m.use_nodes:continue
    for n in m.node_tree.nodes:
        if n.type!='BSDF_PRINCIPLED':continue
        s=n.inputs['Metallic']
        for l in list(s.links):m.node_tree.links.remove(l)
        s.default_value=0
src_uv=me.uv_layers[0].name if me.uv_layers else None
at=me.uv_layers.new(name='atlas');me.uv_layers.active=at
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=.002,area_weight=0.0,scale_to_bounds=False)
bpy.ops.object.mode_set(mode='OBJECT')
me=ob.data;at=me.uv_layers['atlas']
if src_uv:me.uv_layers[src_uv].active_render=True
me.uv_layers.active=at
S=2048
sc=bpy.context.scene;sc.render.engine='CYCLES';sc.cycles.device='CPU'
sc.render.bake.margin=4;sc.render.bake.use_clear=True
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
img=target('ao',True);sc.cycles.samples=32
bpy.ops.object.bake(type='AO',uv_layer='atlas');ao=grab(img)[...,0]
# Blender Z-up right-handed -> game Y-up (x, z, y), which mirrors it, so the winding is reversed.
me.calc_loop_triangles()
P=[];N=[];U=[]
for t in me.loop_triangles:
    for k in (0,2,1):
        l=t.loops[k];v=me.vertices[me.loops[l].vertex_index].co;n=t.split_normals[k];uv=at.data[l].uv
        P.append((v.x,v.z,v.y));N.append((n[0],n[2],n[1]));U.append((uv.x,uv.y))
P=np.array(P,np.float32)*SCALE;N=np.array(N,np.float32);U=np.array(U,np.float32)
lin=col*(.45+.55*ao[...,None])
srgb=np.where(lin<=.0031308,12.92*lin,1.055*np.power(np.clip(lin,0,None),1/2.4)-.055)
Image.fromarray((np.clip(srgb,0,1)*255+.5).astype(np.uint8)).save(R+'FrigateSkin.png',optimize=True)
n=len(P)
open(R+'Frigate.bytes','wb').write(struct.pack('<ii',n,n)+np.hstack([P,N,U]).astype('<f4').tobytes()+np.arange(n,dtype='<i4').tobytes())
print('Frigate:',n//3,'triangles; bounds',P.min(0),P.max(0))
