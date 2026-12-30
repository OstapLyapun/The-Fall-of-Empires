import bpy, math, struct, pathlib, random
from mathutils import Vector, Matrix
root=pathlib.Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
random.seed(35)
materials={}
def part(name,v,f,c):
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(v,[],f)
    mesh.update()
    obj=bpy.data.objects.new(name,mesh)
    bpy.context.collection.objects.link(obj)
    if c not in materials:
        mat=bpy.data.materials.new(c)
        mat.diffuse_color=tuple((k/255)**2.2 for k in bytes.fromhex(c))+(1,)
        materials[c]=mat
    mesh.materials.append(materials[c])
def box(name,x,y,z,w,d,h,c,a=0):
    R=Matrix.Rotation(a,3,'X')
    v=[R@Vector((i*w/2,j*d/2,k*h/2))+Vector((x,y,z)) for k in (-1,1) for j in (-1,1) for i in (-1,1)]
    part(name,v,[(0,2,3,1),(4,5,7,6),(0,1,5,4),(2,6,7,3),(0,4,6,2),(1,3,7,5)],c)
stone='948778'; wall='e0c89e'; wood='633821'; dark='302529'; gold='efbb50'; blue='225798'
box('Foundation',0,0,-.16,4.72,3.15,.81,stone)
box('Plaster',0,0,1.12,4.5,2.96,1.8,wall)
for y in (-1.51,1.51):
    for x in (-2.2,-1.74,-.7,.7,1.74,2.2):
        box('Post',x,y,1.15,.105,.13,1.86,wood)
    for z in (.35,1.72,2):
        box('Beam',0,y,z,4.65,.13,.11,wood)
    for x in (-1.23,1.23):
        box('Window',x,y,1.14,.58,.09,.78,dark)
        box('Mullion',x,y,1.14,.05,.15,.78,stone)
        box('Sill',x,y,.76,.74,.21,.09,wood)
        box('Cross',x,y,1.24,.57,.15,.055,stone)
    box('Gate',0,y,.94,1.26,.15,1.48,dark)
    for i in range(8):box('Plank',(i-3.5)*.15,y,.94,.135,.17,1.4,'925431')
    for z in (.46,1.32):box('Iron',0,y,z,1.23,.19,.08,dark)
    box('Crest',0,y,1.85,.49,.23,.35,blue)
    box('Insignia',0,y,1.85,.11,.25,.26,gold)
for x in (-2.25,2.25):
    part('Gable',[(x,-1.49,2),(x,1.49,2),(x,0,3.03)],[(0,1,2)],wall)
    for y in (-1.42,0,1.42):box('Brace',x,y,1.1,.13,.14,1.85,wood)
for sign in (-1,1):
    for row in range(9):
        y=(row+.5)*.2
        for i in range(15):
            box('Clay tile',(i-7)*.33,y*sign,3.12-.67*y,.329,.264,.085,random.choice(['9b4231','ae5236','b85b3c','a24d38']),-sign*.59)
box('Ridge',0,0,3.15,5,.16,.14,'743528')
box('Tower',1.47,.27,2.45,1.21,1.24,2.25,wall)
for z in (3.18,3.58,4.19):box('Gallery',1.47,.27,z,1.51,1.51,.13,wood)
for i in (-1,1):
    for j in (-1,1):box('Pillar',1.47+i*.59,.27+j*.59,3.54,.11,.11,1.34,wood)
part('Spire',[(1.47+i*.95,.27+j*.95,4.25) for i,j in [(-1,-1),(1,-1),(1,1),(-1,1)]]+[(1.47,.27,5.2)],[(i,(i+1)%4,4) for i in range(4)],'743528')
box('Pole',1.47,.27,5.4,.045,.045,1.41,wood)
for i in range(8):
    def flag(k,z):return (1.47-k*.17,.27+.09*math.sin(k),z-.02*k)
    part('Banner',[flag(i,6),flag(i+1,6),flag(i+1,5.47),flag(i,5.47)],[(0,1,2,3)],gold if i==6 else blue)
for i in range(3):box('Stairs',0,-1.71-i*.26,.09-i*.07,1.59,.34,.31,stone)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Barracks.blend'))
with open(root.parent/'Assets/FoE/Resources/Barracks.bytes','wb') as out:
    for obj in bpy.context.scene.objects:
        m=obj.data
        m.calc_loop_triangles()
        for t in m.loop_triangles:
            for i in t.vertices:
                x,y,z=m.vertices[i].co
                out.write(struct.pack('<fff',x,z,y)+bytes.fromhex(m.materials[0].name))
