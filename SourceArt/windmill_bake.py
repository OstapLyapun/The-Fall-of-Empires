"""Bakes the stone windmill (Windmill.blend) and a wheat field around it into the game's model format.

Run with Blender's Python module:  python windmill_bake.py   (pip install bpy==5.3.1)
Windmill.blend holds the tower, cap, rotor and animated sails with PBR materials. This script adds
the field procedurally: a trodden yard around the tower, a path to the door and four plots of wheat
in furrowed rows. The game's shader reads one texture, so base colour and ambient occlusion are
baked by Cycles into one atlas (Assets/FoE/Resources/MillSkin.png). The still parts go to Mill.bytes;
the sails go to MillSails.bytes, around the hub, so the game turns them on the rotor's axis.
The hub and the axis in game units are printed at the end for VillageScene.MillHub and MillAxis.
"""
import bpy,bmesh,mathutils,numpy as np,struct,os,math,random
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
R=os.path.join(HERE,'..','Assets','FoE','Resources')+os.sep
SCALE=.55     # metres in the file to game units: the tower stands 5 units, under three people
FIELD=7.0     # half the side of the field in metres: 3.9 units, about the old field picture
YARD=5.0      # trodden earth around the tower
bpy.ops.wm.open_mainfile(filepath=os.path.join(HERE,'Windmill.blend'))
sc=bpy.context.scene;sc.frame_set(1)
sails=bpy.data.objects['Sails']
hub=sails.matrix_world.translation.copy()
# The sails turn about their own Y axis (checked against frame 11: that column stays put).
axis=(sails.matrix_world.to_3x3()@mathutils.Vector((0,1,0))).normalized()
for o in bpy.data.objects:
    o.animation_data_clear()
bpy.context.view_layer.update()
# Every part in world space, unparented.
meshes=[o for o in bpy.data.objects if o.type=='MESH']
for o in meshes:
    w=o.matrix_world.copy();o.parent=None;o.matrix_world=w
for o in [o for o in bpy.data.objects if o.type!='MESH']:bpy.data.objects.remove(o,do_unlink=True)
bpy.ops.object.select_all(action='DESELECT')
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=meshes[0]
bpy.ops.object.make_single_user(object=True,obdata=True)
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)

# The stone and the shingles are dark under the game's light: brighter before baking.
for name,gain in(('M_Stone',1.55),('M_WoodShingle',1.3)):
    nt=bpy.data.materials[name].node_tree;bc=nt.nodes['Principled BSDF'].inputs['Base Color']
    src=bc.links[0].from_socket;hsv=nt.nodes.new('ShaderNodeHueSaturation');hsv.inputs['Value'].default_value=gain
    nt.links.new(src,hsv.inputs['Color']);nt.links.new(hsv.outputs['Color'],bc)
def material(name,build):
    m=bpy.data.materials.new(name);m.use_nodes=True;nt=m.node_tree
    bsdf=nt.nodes['Principled BSDF'];bsdf.inputs['Roughness'].default_value=.9
    nt.links.new(build(nt),bsdf.inputs['Base Color']);return m
def ramp(nt,src,stops):
    r=nt.nodes.new('ShaderNodeValToRGB');cr=r.color_ramp
    for i,(p,c) in enumerate(stops):
        e=cr.elements[i] if i<2 else cr.elements.new(p);e.position=p;e.color=(*c,1)
    nt.links.new(src,r.inputs['Fac']);return r.outputs['Color']
def noise(nt,scale,detail=6):
    n=nt.nodes.new('ShaderNodeTexNoise');n.inputs['Scale'].default_value=scale;n.inputs['Detail'].default_value=detail
    c=nt.nodes.new('ShaderNodeTexCoord');nt.links.new(c.outputs['Object'],n.inputs['Vector']);return n.outputs['Fac']
def mix(nt,a,b,fac):
    m=nt.nodes.new('ShaderNodeMix');m.data_type='RGBA';m.blend_type='MULTIPLY'
    m.inputs['Factor'].default_value=fac;nt.links.new(a,m.inputs[6]);nt.links.new(b,m.inputs[7]);return m.outputs[2]
def stalks(nt):
    # Thin upright stripes: a wave across x and y, stretched tall.
    w=nt.nodes.new('ShaderNodeTexWave');w.wave_type='BANDS';w.bands_direction='DIAGONAL'
    w.inputs['Scale'].default_value=38;w.inputs['Distortion'].default_value=6;w.inputs['Detail'].default_value=3
    c=nt.nodes.new('ShaderNodeTexCoord');m=nt.nodes.new('ShaderNodeMapping');m.inputs['Scale'].default_value=(1,1,.08)
    nt.links.new(c.outputs['Object'],m.inputs['Vector']);nt.links.new(m.outputs['Vector'],w.inputs['Vector'])
    return ramp(nt,w.outputs['Fac'],[(.25,(.62,.5,.32)),(.75,(1,1,1))])
# Ripe wheat: gold in broad patches, with stalks drawn through it.
wheat=material('M_Wheat',lambda nt:mix(nt,ramp(nt,noise(nt,5),[(.3,(.62,.45,.15)),(.7,(.9,.74,.34))]),stalks(nt),1))
# Ploughed soil and the trodden yard.
soil=material('M_Soil',lambda nt:ramp(nt,noise(nt,14),[(.3,(.2,.13,.07)),(.7,(.33,.23,.13))]))
yard=material('M_Yard',lambda nt:ramp(nt,noise(nt,6),[(.3,(.36,.28,.18)),(.75,(.5,.41,.28))]))

bm=bmesh.new();mats=[]
def box(x0,y0,x1,y1,z0,z1,mat,taper=0):
    if mat not in mats:mats.append(mat)
    v=[bm.verts.new(p) for p in((x0,y0,z0),(x1,y0,z0),(x1,y1,z0),(x0,y1,z0),(x0+taper,y0+taper,z1),(x1-taper,y0+taper,z1),(x1-taper,y1-taper,z1),(x0+taper,y1-taper,z1))]
    for f in((0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7)):
        face=bm.faces.new([v[i] for i in f]);face.material_index=mats.index(mat)
def disc(r,z,mat,n=48):
    if mat not in mats:mats.append(mat)
    face=bm.faces.new([bm.verts.new((r*math.cos(a),r*math.sin(a),z)) for a in np.linspace(0,2*math.pi,n,endpoint=False)])
    face.material_index=mats.index(mat)
random.seed(7)
box(-FIELD,-FIELD,FIELD,FIELD,-.05,.03,soil)
disc(YARD,.05,yard)
PATH=1.1
# Four plots of wheat: ridges in rows along x, cut back from the yard and the path to the door (-y).
# Each ridge is one strip with a rounded, uneven top, so the rows read as standing wheat.
def ridge(xs,y0,y1):
    if wheat not in mats:mats.append(wheat)
    mi=mats.index(wheat);cols=[]
    for x in xs:
        top=.66+.12*math.sin(x*2.3+y0*5)+random.uniform(-.05,.05)
        cols.append([bm.verts.new(p) for p in((x,y0,.02),(x,y0+.07,top-.1),(x,(y0+y1)/2,top),(x,y1-.07,top-.1),(x,y1,.02))])
    for a,b in zip(cols,cols[1:]):
        for i in range(4):bm.faces.new((a[i],b[i],b[i+1],a[i+1])).material_index=mi
    for c in(cols[0],cols[-1][::-1]):bm.faces.new(c).material_index=mi
def keep(x,y):return math.hypot(x,y)>YARD+.3 and abs(x)>PATH and abs(y)>.15
ROW,GAP=.66,.3
y=-FIELD+.25
while y+ROW<=FIELD-.25:
    run=[]
    for x in np.arange(-FIELD+.25,FIELD-.24,.18):
        if keep(x,y+ROW/2):run.append(x)
        elif run:
            if len(run)>1:ridge(run,y,y+ROW)
            run=[]
    if len(run)>1:ridge(run,y,y+ROW)
    y+=ROW+GAP
fm=bpy.data.meshes.new('Field');bm.to_mesh(fm);bm.free()
for m in mats:fm.materials.append(m)
field=bpy.data.objects.new('Field',fm);sc.collection.objects.link(field)
fm.uv_layers.new(name=meshes[0].data.uv_layers[0].name)

still=[o for o in bpy.data.objects if o.type=='MESH' and o.name!='Sails']
bpy.ops.object.select_all(action='DESELECT')
for o in still:o.select_set(True)
bpy.context.view_layer.objects.active=still[0];bpy.ops.object.join()
mill=bpy.context.view_layer.objects.active;mill.name='Mill'
parts=[mill,sails]
# One atlas for both, packed together.
for o in parts:
    me=o.data;me.uv_layers[0].active_render=True
    me.uv_layers.new(name='atlas');me.uv_layers.active_index=1
bpy.ops.object.select_all(action='DESELECT')
for o in parts:o.select_set(True)
bpy.context.view_layer.objects.active=mill
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=0.003,area_weight=0.0,scale_to_bounds=False)
bpy.ops.object.mode_set(mode='OBJECT')
S=2048
sc.render.engine='CYCLES';sc.cycles.device='CPU'
sc.render.bake.margin=6;sc.render.bake.use_clear=True
def target(name,noncolor):
    img=bpy.data.images.new(name,S,S,float_buffer=True)
    if noncolor:img.colorspace_settings.name='Non-Color'
    for o in parts:
        for m in o.data.materials:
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
lin=1.1*col*(.52+.48*ao[...,None])
srgb=np.where(lin<=.0031308,12.92*lin,1.055*np.power(np.clip(lin,0,None),1/2.4)-.055)
Image.fromarray((np.clip(srgb,0,1)*255+.5).astype(np.uint8)).save(R+'MillSkin.png',optimize=True)
# Blender's Z-up right-handed frame becomes the game's (x, z, y), which mirrors it: winding reversed.
def game(v):return np.array((v[0],v[2],v[1]),np.float32)*SCALE
def write(o,name,origin):
    me=o.data;me.calc_loop_triangles();at=me.uv_layers['atlas']
    P=[];N=[];U=[]
    for t in me.loop_triangles:
        for k in(0,2,1):
            l=t.loops[k];n=t.split_normals[k]
            P.append(game(me.vertices[me.loops[l].vertex_index].co)-origin);N.append((n[0],n[2],n[1]));U.append(tuple(at.data[l].uv))
    n=len(P)
    open(R+name+'.bytes','wb').write(struct.pack('<ii',n,n)+np.hstack([np.array(P,np.float32),np.array(N,np.float32),np.array(U,np.float32)]).astype('<f4').tobytes()+np.arange(n,dtype='<i4').tobytes())
    print(name+':',n//3,'triangles')
write(mill,'Mill',np.zeros(3,np.float32))
h=game(hub);write(sails,'MillSails',h)
a=np.array((axis.x,axis.z,axis.y))
print('MillHub new V(%.3ff,%.3ff,%.3ff)  MillAxis new V(%.3ff,%.3ff,%.3ff)'%(*h,*a))
