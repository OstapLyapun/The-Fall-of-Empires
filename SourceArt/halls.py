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

def drum(x,y,z,r,s,h,c,n=16):
    points=[(x+rad*math.cos(i*math.tau/n),y+rad*math.sin(i*math.tau/n),level)
            for level,rad in [(z,r),(z+h,s)] for i in range(n)]
    part('Rotunda',points,[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)]+[tuple(range(n,2*n)),tuple(reversed(range(n)))],c)

def ensign(x,z):
    drum(x,0,z,.046,.046,1.55,wood,8)
    for i in range(9):
        def edge(j,h):return x-.16*j,.12*math.sin(.85*j),z+h-.012*j
        part('Standard',[edge(i,1.49),edge(i+1,1.49),edge(i+1,.84),edge(i,.84)],[(0,1,2,3)],gold if i==7 else blue)

def hall(e):
    stucco=['b18a5d','dcac71','dfc79f','edd6b0','a64e37','ded7bc'][e]
    trim=[wood,wood,wood,'e6ccb0','d5b891','8b9a9c'][e]
    roof=['ab773b','a34a31','41485b','41776c','464550','418487'][e]
    h=[1.8,2.35,3.4,3.7,4,3.55][e]
    for i in range(3):
        box('Plinth',0,0,i*.16-.18,6.6-.24*i,5-.25*i,.38,stone if i<2 else trim)
        box('Steps',0,-2.44-.25*i,.18-.12*i,2.12,.55,.3,stone)
    box('Council chamber',0,0,h/2,5.8,4.1,h,stucco)
    for sign in [-1,1]:
        for x in [-2.84,-1.38,1.38,2.84]:
            box('Pier',x,sign*2.07,h/2,.16,.21,h,trim)
        for level in ([1.1,h-.76] if e>=2 else [1.14]):
            for x in [-2.08,2.08]:
                box('Reveal',x,sign*2.08,level,.84,.14,.97,trim)
                box('Glass',x,sign*2.16,level,.64,.05,.79,dark if e<4 else '33505e')
                box('Mullion',x,sign*2.2,level,.055,.06,.8,trim)
                box('Lintel',x,sign*2.18,level+.49,1,.21,.09,trim)
            for y in [-1.42,-.48,.48,1.42]:
                box('Side window',sign*2.92,y,level,.09,.44,.72,dark if e<4 else '365964')
                box('Sill',sign*2.99,y,level-.38,.2,.68,.09,trim)
    box('Entrance',0,-2.12,1,1.55,.2,1.92,dark)
    for i in range(10):box('Oak',i*.14-.63,-2.24,1,.125,.08,1.72,wood)
    for z in [.62,1.48]:box('Strap',0,-2.3,z,1.39,.05,.08,gold)
    for z in ([.42,2.03,h] if e>=2 else [.4,h]):box('Frieze',0,0,z,6.07,4.38,.16,trim)
    if e in (0,2,3):
        rise=[1.85,0,2.13,1.33][e]
        for side in [-1,1]:
            for j in range(9):
                t=(j+.5)/9
                box('Eaves',0,side*t*2.55,h+rise*(1-t),6.68,.41,.13,roof if j%2 else ['be914e','','50586b','508778'][e],-side*math.atan(rise/2.55))
        for x in [-2.9,2.9]:part('Gable',[(x,-2.1,h),(x,2.1,h),(x,0,h+rise)],[(0,1,2)],stucco)
        box('Ridge',0,0,h+rise,6.95,.22,.24,wood if e==0 else gold)
        peak=h+rise
        if e==2:
            for x in [-2.52,2.52]:
                drum(x,-1.61,0,.89,.78,4.7,stone,10)
                drum(x,-1.61,4.6,1.02,.05,2.33,roof,10)
                for z in [1.98,4.42]:drum(x,-1.61,z,.91,.91,.15,trim,10)
                box('Slit',x,-2.41,3.55,.17,.1,.67,dark)
        if e==3:
            drum(0,0,4,1,1,1.86,stucco,8)
            drum(0,0,5.85,1.28,.57,.84,roof,8)
            drum(0,0,6.69,.57,.04,.92,roof,8)
            peak=7.6
        ensign(0,peak)
    else:
        box('Cornice',0,0,h+.15,6.42,4.71,.22,roof)
        if e==1:
            for i in range(4):box('Terrace',0,0,h+.4+i*.31,5.7-i,4-i*.71,.33,stucco if i%2 else roof)
            ensign(0,h+1.6)
        if e==4:
            for x in [-2.23,-1.23]:
                drum(x,.95,h,.38,.24,3.1,stucco,12)
                for z in [6.48,7]:drum(x,.95,z,.32,.32,.16,trim,12)
            box('Clock tower',1.63,0,4.82,1.87,2,3,stucco)
            box('Clock',1.63,-1.02,5.42,1.21,.1,1.21,'ffe7b9')
            box('Hand',1.63,-1.1,5.64,.08,.05,.49,dark)
            box('Hand',1.8,-1.1,5.42,.4,.05,.08,dark)
            drum(1.63,0,6.31,1.63,.52,1,roof,4)
            ensign(1.63,7.3)
        if e==5:
            for x in [-1.25,-.94,.94,1.25]:box('Portico',x,-2.46,1.98,.19,.2,3.48,stucco)
            box('Canopy',0,-2.35,3.74,3.1,1.2,.22,trim)
            drum(0,0,3.8,1.78,1.78,.63,'364c56')
            for j in range(6):
                r=lambda k:1.95*math.cos(k*.237)
                drum(0,0,4.43+j*.28,r(j),r(j+1),.28,roof if j%2 else '529390',24)
            ensign(0,6.11)

for era in range(6):
    collection=bpy.data.collections.new('Age %d'%era)
    bpy.context.scene.collection.children.link(collection)
    hall(era)
    with open(root.parent/('Assets/FoE/Resources/Hall%d.bytes'%era),'wb') as out:
        for obj in list(bpy.context.collection.objects):
            collection.objects.link(obj)
            bpy.context.collection.objects.unlink(obj)
            obj.location=((era%3-1)*10,(era//3)*11,0)
            m=obj.data
            m.calc_loop_triangles()
            for t in m.loop_triangles:
                for i in reversed(t.vertices):
                    x,y,z=m.vertices[i].co
                    out.write(struct.pack('<fff',x,z,y)+bytes.fromhex(m.materials[0].name))
        assert 0<out.tell()<65535*15
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Halls.blend'),compress=True)
