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

def building(store):
    beam='59321c'
    sill='996444'
    tile='2c626e'
    h=2.17 if store else 1.83
    box('Footing',0,0,-.09,4.22,3.18,.64,'70604e')
    box('Infill',0,0,h/2,4,3,h,'936342' if store else 'ebdbb5')
    for s in [-1,1]:
        for x in [-1.94,-.78,.78,1.94]:
            box('Timber',x,s*1.51,h*.5,.124,.115,h,beam)
        for z in [.3,h-.08]:
            box('Plate',0,s*1.53,z,4.22,.14,.16,beam)
            box('Rail',s*2,0,z,.15,3.07,.16,beam)
        if store:
            for j in range(10):
                z=.4+.176*j
                col=random.choice(['91603b','83512f','a06d44'])
                box('Log',0,s*1.508,z,4.15,.06,.158,col)
                box('Log',s*2.01,0,z,.06,3.22,.158,col)
        else:
            for x in [-1.34,1.34]:
                box('Window surround',x,s*1.53,1.04,.68,.1,.8,tile)
                box('Glass',x,s*1.60,1.04,.5,.045,.59,'293532')
                box('Glazing bar',x,s*1.64,1.04,.042,.04,.6,'eddebd')
                box('Lintel',x,s*1.65,1.03,.52,.05,.042,'eddebd')
                box('Sill',x,s*1.64,.64,.86,.21,.07,wood)
                for sign in [-1,1]:box('Shutter',x+sign*.424,s*1.57,1.04,.155,.072,.68,'467e84')
            for y in [-.8,.8]:
                box('Side casing',s*2.02,y,1.03,.11,.77,.76,tile)
                box('Glass',s*2.09,y,1.03,.05,.57,.58,dark)
                box('Cross',s*2.14,y,1.03,.05,.055,.58,wall)
                box('Cross',s*2.14,y,1.03,.05,.57,.055,wall)
    box('Doorway',0,-1.59,h/2,1.45,.1,h-.06,dark)
    for j in range(10):box('Door leaf',(j-4.5)*.13,-1.67,h*.5,.121,.1,h-.21,random.choice(['794628','8b5331']))
    for z in [.45,h-.38]:box('Ironwork',0,-1.74,z,1.31,.065,.08,'353132')
    for j in range(2):box('Step',0,-1.8-.25*j,.11-j*.1,1.52,.37,.24,stone)
    rise=1.44 if store else 1.64
    for s in [-1,1]:
        x=s*2
        part('Gable',[(x,-1.5,h),(x,1.5,h),(x,0,h+rise)],[(0,1,2)],'926044' if store else 'e1c599')
        box('Truss',s*2.05,0,h+.49,.11,.133,1.36,beam)
        for sign in [-1,1]:
            box('Rafter',s*2.06,sign*.84,h+.46,.14,2.36,.12,beam,-sign*math.atan(rise/1.86))
        angle=-s*math.atan(rise/1.86)
        box('Roof',0,s*.93,h+rise*.5,4.67,math.hypot(1.86,rise),.19,'73341f' if store else '997038',angle)
        if store:
            for i in range(7):
                t=(i+.5)/7
                for j in range(15):
                    box('Tile',(j-7)*.31,s*t*1.86,h+rise*(1-t)+.145,.306,.39,.075,random.choice(['96432b','ac5033','b45c38','984f34']),angle+.04*s)
        else:
            for j in range(52):
                d=random.uniform(-.055,.055)
                box('Thatch',(j-25.5)*.09,s*(.93+d),h+rise*.5+.1-d,.094,2.56,.23+random.random()*.12,random.choice(['c99746','d4a053','bb853e','deb367','bd8d4a']),angle)
            for t in [.24,.84]:
                box('Binding',0,s*t*1.86,h+rise*(1-t)+.37,4.76,.07,.052,'9c6c31',angle)
    box('Ridge',0,0,h+rise+.2,4.93,.28,.26,wood)
    if store:
        for x,y in [(-1.54,-1.91),(-1,-2.1),(1.67,-1.98)]:
            drum(x,y,0,.3,.34,.78,'ac7443',10)
            for z in [.16,.57,.75]:drum(x,y,z,.348,.348,.056,'473d34',10)
    else:
        box('Chimney',1.32,.63,2.99,.52,.55,1.79,'dbbf9b')
        box('Cap',1.32,.63,3.9,.65,.69,.18,'934832')
        box('Flue',1.32,.63,4,.42,.44,.02,dark)
        for j in range(5):box('Brick',1.32+(-1)**j*.1,.35,3.18+j*.14,.23,.04,.095,'ad6744')
        for j in range(2,6):
            for s in [-1,1]:box('Picket',s*j*.419,-2.28,.22,.105,.11,.88,wood)
        for s in [-1,1]:
            for z in [.25,.51]:box('Fence',s*1.47,-2.28,z,1.49,.08,.1,sill)

for i,name in enumerate(['Cottage','Storehouse']):
    group=bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(group)
    building(i)
    with open(root.parent/('Assets/FoE/Resources/'+name+'.bytes'),'wb') as f:
        for obj in list(bpy.context.collection.objects):
            group.objects.link(obj)
            bpy.context.collection.objects.unlink(obj)
            obj.location.x=i*6-3
            mesh=obj.data
            mesh.calc_loop_triangles()
            for tri in mesh.loop_triangles:
                for j in reversed(tri.vertices):
                    x,y,z=mesh.vertices[j].co
                    f.write(struct.pack('<fff',x,z,y)+bytes.fromhex(mesh.materials[0].name))
        assert 0<f.tell()<65535*15 and f.tell()%45==0
        print(name,f.tell()//45,'triangles')
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'Village.blend'),compress=True)
