# Blender 5.x: puts the Meshy musketeer (OBJ + PNG) on the Musketeer_Game.glb skeleton
# and writes SourceArt/Musketeer_Meshy.glb. Then run: node SourceArt/prepare.mjs Musketeer_Meshy.glb
#   blender -b --python SourceArt/musketeer.py -- /path/to/model.obj
import bpy, sys, os, mathutils
here=os.path.dirname(os.path.abspath(__file__))
obj=sys.argv[sys.argv.index("--")+1]
TRIS=16000; TEX=1024; ARMS={"Shoulder.L","UpperArm.L","Forearm.L","Hand.L","Shoulder.R","UpperArm.R","Forearm.R","Hand.R","Weapon.R"}
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.join(here,"Musketeer_Game.glb"))
arm=next(o for o in bpy.data.objects if o.type=='ARMATURE')
body=bpy.data.objects["Guard"]
before=set(bpy.data.objects)
bpy.ops.wm.obj_import(filepath=obj)
new=next(o for o in bpy.data.objects if o not in before)
# Feet on the ground, centred like the old body.
new.location.z-=min((new.matrix_world@mathutils.Vector(c)).z for c in new.bound_box)
bpy.context.view_layer.objects.active=new;new.select_set(True)
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
dec=new.modifiers.new("Decimate",'DECIMATE');dec.ratio=TRIS/len(new.data.polygons);dec.use_collapse_triangulate=True
bpy.ops.object.modifier_apply(modifier=dec.name)
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT');bpy.ops.mesh.quads_convert_to_tris();bpy.ops.object.mode_set(mode='OBJECT')
# Bone weights from the nearest point of the old body.
for g in body.vertex_groups:new.vertex_groups.new(name=g.name)
dt=new.modifiers.new("Weights",'DATA_TRANSFER');dt.object=body;dt.use_vert_data=True
dt.data_types_verts={'VGROUP_WEIGHTS'};dt.vert_mapping='POLYINTERP_NEAREST';dt.layers_vgroup_select_src='ALL';dt.layers_vgroup_select_dst='NAME'
bpy.ops.object.modifier_apply(modifier=dt.name)
# The new pose holds the musket across the chest. Arms and musket go to Weapon.R:
# GuardRig keeps that bone locked to the chest and raises it to the shoulder to fire.
# Upper arms fade back to the chest near the shoulder joints.
chest=new.vertex_groups["Chest"];gun=new.vertex_groups["Weapon.R"];names={g.index:g.name for g in new.vertex_groups}
butt=min(new.data.vertices,key=lambda v:v.co.x).co.copy();muzzle=max(new.data.vertices,key=lambda v:v.co.x).co.copy()
shoulders=[arm.matrix_world@arm.data.bones[b].head_local for b in ("UpperArm.L","UpperArm.R")]
def barrel(p):
    d=muzzle-butt;t=max(0.0,min(1.0,(p-butt).dot(d)/d.length_squared));return (butt+d*t-p).length
for v in new.data.vertices:
    w=sum(g.weight for g in v.groups if names[g.group] in ARMS)
    if barrel(v.co)<0.045:w=1.0
    if w<=0:continue
    for g in list(v.groups):
        if names[g.group] in ARMS:new.vertex_groups[names[g.group]].remove([v.index])
    near=min((v.co-s).length for s in shoulders);f=max(0.0,min(1.0,(near-0.06)/0.16))
    if barrel(v.co)<0.045:f=1.0
    for g in list(v.groups):new.vertex_groups[names[g.group]].remove([v.index])
    gun.add([v.index],w*f,'REPLACE')
    if w*f<1:chest.add([v.index],1-w*f,'REPLACE')
# The stance is wider than the old body, so legs are weighted by side and height
# (knee 0.49, ankle 0.1 on the old skeleton) instead of the nearest old surface.
def clamp(x):return max(0.0,min(1.0,x))
for v in new.data.vertices:
    z=v.co.z;cape=sum(g.weight for g in v.groups if names[g.group] in ("Cape","CapeTip"))
    if z>=0.95 or (cape>=0.5 and z>0.6):continue
    left=clamp(0.5+v.co.x/0.24)  # the coat hem between the legs follows both
    hips=clamp((z-0.62)/0.33)**1.5;knee=clamp((z-0.36)/0.26);ankle=clamp((0.2-z)/0.1)
    w={"Hips":hips}
    for side,s in (("L",left),("R",1-left)):
        w["Thigh."+side]=s*(1-hips)*knee;w["Shin."+side]=s*(1-hips)*(1-knee)*(1-ankle);w["Foot."+side]=s*(1-hips)*(1-knee)*ankle
    for g in list(v.groups):new.vertex_groups[names[g.group]].remove([v.index])
    for n,x in w.items():
        if x>0:new.vertex_groups[n].add([v.index],x,'REPLACE')
print("musket butt",tuple(round(x,3) for x in butt),"muzzle",tuple(round(x,3) for x in muzzle))
bpy.ops.object.vertex_group_limit_total(limit=4);bpy.ops.object.vertex_group_normalize_all(lock_active=False)
for o in [body,bpy.data.objects["Musket"]]+[o for o in bpy.data.objects if o.name.startswith("Icosphere")]:bpy.data.objects.remove(o)
new.name="Guard";new.parent=arm;mod=new.modifiers.new("Armature",'ARMATURE');mod.object=arm
img=new.active_material.node_tree.nodes["Image Texture"].image if "Image Texture" in new.active_material.node_tree.nodes else next(n.image for n in new.active_material.node_tree.nodes if n.type=='TEX_IMAGE')
img.scale(TEX,TEX)
bpy.ops.export_scene.gltf(filepath=os.path.join(here,"Musketeer_Meshy.glb"),export_format='GLB',export_image_format='AUTO',
    export_animations=True,export_animation_mode='ACTIONS',export_skins=True,export_yup=True,export_apply=False)
print("musketeer tris",len(new.data.polygons),"verts",len(new.data.vertices))
