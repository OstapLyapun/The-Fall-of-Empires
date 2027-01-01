"""Builds the wheat field around the mill and bakes it into the game's model format.

Run with Blender's Python module:  python field.py   (pip install bpy==5.3.1)
The field is laid out of tiles, one map cell (1 unit) each, around the mill's yard. Two tiles:
ripe wheat in two furrowed rows with ears standing over them (Field.bytes), and the same plot
reaped: low stubble, loose straw and a bound sheaf (FieldStubble.bytes). The rows run along x and
their height repeats every unit, so neighbouring tiles join into one field. Both tiles share one
atlas with base colour and ambient occlusion baked by Cycles (Assets/FoE/Resources/FieldSkin.png).
Units are the game's: a person stands 1.75, the wheat about 0.6.
"""
import bpy,bmesh,numpy as np,struct,os,math,random
from PIL import Image
HERE=os.path.dirname(os.path.abspath(__file__))
R=os.path.join(HERE,'..','Assets','FoE','Resources')+os.sep
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
random.seed(11)

def material(name,build):
    m=bpy.data.materials.new(name);m.use_nodes=True;nt=m.node_tree
    bsdf=nt.nodes['Principled BSDF'];bsdf.inputs['Roughness'].default_value=.9
    nt.links.new(build(nt),bsdf.inputs['Base Color']);return m
def ramp(nt,src,stops):
    r=nt.nodes.new('ShaderNodeValToRGB');cr=r.color_ramp
    for i,(p,c) in enumerate(stops):
        e=cr.elements[i] if i<2 else cr.elements.new(p);e.position=p;e.color=(*c,1)
    nt.links.new(src,r.inputs['Fac']);return r.outputs['Color']
def coords(nt,scale=(1,1,1)):
    c=nt.nodes.new('ShaderNodeTexCoord');m=nt.nodes.new('ShaderNodeMapping');m.inputs['Scale'].default_value=scale
    nt.links.new(c.outputs['Object'],m.inputs['Vector']);return m.outputs['Vector']
def noise(nt,scale,detail=6):
    n=nt.nodes.new('ShaderNodeTexNoise');n.inputs['Scale'].default_value=scale;n.inputs['Detail'].default_value=detail
    nt.links.new(coords(nt),n.inputs['Vector']);return n.outputs['Fac']
def mix(nt,a,b):
    m=nt.nodes.new('ShaderNodeMix');m.data_type='RGBA';m.blend_type='MULTIPLY'
    m.inputs['Factor'].default_value=1;nt.links.new(a,m.inputs[6]);nt.links.new(b,m.inputs[7]);return m.outputs[2]
def stripes(nt,scale,dark):
    # Thin upright stripes: stalks side by side.
    w=nt.nodes.new('ShaderNodeTexWave');w.wave_type='BANDS';w.bands_direction='DIAGONAL'
    w.inputs['Scale'].default_value=scale;w.inputs['Distortion'].default_value=6;w.inputs['Detail'].default_value=3
    nt.links.new(coords(nt,(1,1,.08)),w.inputs['Vector'])
    return ramp(nt,w.outputs['Fac'],[(.25,dark),(.75,(1,1,1))])
# Ripe wheat in broad gold patches with the stalks drawn through; the ears a deeper gold.
wheat=material('M_Wheat',lambda nt:mix(nt,ramp(nt,noise(nt,3),[(.3,(.64,.47,.16)),(.7,(.9,.75,.35))]),stripes(nt,70,(.6,.48,.3))))
ears=material('M_Ears',lambda nt:ramp(nt,noise(nt,9),[(.3,(.62,.43,.13)),(.7,(.82,.62,.24))]))
# Ploughed soil, and the pale straw of the stubble and the sheaf.
soil=material('M_Soil',lambda nt:ramp(nt,noise(nt,9),[(.3,(.2,.13,.07)),(.7,(.33,.23,.13))]))
straw=material('M_Straw',lambda nt:mix(nt,ramp(nt,noise(nt,6),[(.3,(.66,.55,.32)),(.7,(.86,.75,.48))]),stripes(nt,90,(.55,.46,.3))))
twine=material('M_Twine',lambda nt:ramp(nt,noise(nt,20),[(.3,(.42,.3,.16)),(.7,(.52,.38,.2))]))

class Tile:
    def __init__(self):self.bm=bmesh.new();self.mats=[]
    def mi(self,m):
        if m not in self.mats:self.mats.append(m)
        return self.mats.index(m)
    def face(self,pts,m):
        self.bm.faces.new([self.bm.verts.new(p) for p in pts]).material_index=self.mi(m)
    def ground(self):
        # A thin slab, a little below the grass so a slope does not show its edge.
        v=[self.bm.verts.new(p) for p in((-.5,-.5,-.06),(.5,-.5,-.06),(.5,.5,-.06),(-.5,.5,-.06),(-.5,-.5,.03),(.5,-.5,.03),(.5,.5,.03),(-.5,.5,.03))]
        for f in((0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7),(4,5,6,7)):self.bm.faces.new([v[i] for i in f]).material_index=self.mi(soil)
    def ridge(self,y0,y1,top,m,step=.05):
        # One row along x: a strip with a rounded top whose height is a function of x of period 1.
        mid=(y0+y1)/2;cols=[]
        for x in np.arange(-.5,.5001,step):
            h=top(x);cols.append([self.bm.verts.new(p) for p in((x,y0,.02),(x,y0+.035,h*.8),(x,mid,h),(x,y1-.035,h*.8),(x,y1,.02))])
        for a,b in zip(cols,cols[1:]):
            for i in range(4):self.bm.faces.new((a[i],b[i],b[i+1],a[i+1])).material_index=self.mi(m)
        for c in(cols[0],cols[-1][::-1]):self.bm.faces.new(c).material_index=self.mi(m)
    def blade(self,base,tip,width,m):
        # A thin upright card; the game's shader draws both sides.
        d=np.array(tip)-np.array(base);side=np.cross(d,(0,0,1));side=side/(np.linalg.norm(side)+1e-9)*width/2
        if np.linalg.norm(side)<1e-6:side=np.array((width/2,0,0))
        b=np.array(base);t=np.array(tip)
        self.face([tuple(b-side),tuple(b+side),tuple(t+side*.6),tuple(t-side*.6)],m)
    def cylinder(self,x,y,z0,z1,r0,r1,m,n=10):
        lo=[self.bm.verts.new((x+r0*math.cos(a),y+r0*math.sin(a),z0)) for a in np.linspace(0,2*math.pi,n,endpoint=False)]
        hi=[self.bm.verts.new((x+r1*math.cos(a),y+r1*math.sin(a),z1)) for a in np.linspace(0,2*math.pi,n,endpoint=False)]
        k=self.mi(m)
        for i in range(n):self.bm.faces.new((lo[i],lo[(i+1)%n],hi[(i+1)%n],hi[i])).material_index=k
        self.bm.faces.new(hi).material_index=k
    def object(self,name):
        me=bpy.data.meshes.new(name);self.bm.to_mesh(me);self.bm.free()
        for m in self.mats:me.materials.append(m)
        o=bpy.data.objects.new(name,me);sc.collection.objects.link(o);return o

ROWS=((-.43,-.07),(.07,.43))   # two rows a cell, a furrow between them and at the edges
def wave(x,phase,tall):
    return tall+.05*math.sin(2*math.pi*(2*x+phase))+.025*math.sin(2*math.pi*(5*x+2*phase))

field=Tile();field.ground()
for r,(y0,y1) in enumerate(ROWS):
    phase=.37*r
    field.ridge(y0,y1,lambda x:wave(x,phase,.56),wheat)
    # Ears standing over the row, nodding a little with the wind.
    for x in np.arange(-.47,.48,.045):
        for y in(y0+.08,(y0+y1)/2,y1-.08):
            h=wave(x,phase,.56)*(.93 if y!=(y0+y1)/2 else 1)+random.uniform(-.03,.02)
            lean=(random.uniform(-.03,.03),random.uniform(-.02,.05))
            base=(x+random.uniform(-.012,.012),y,h-.05);tip=(base[0]+lean[0],y+lean[1],h+.11+random.uniform(0,.04))
            field.blade(base,tip,.028,ears)
wheat_tile=field.object('Field')

stubble=Tile();stubble.ground()
for r,(y0,y1) in enumerate(ROWS):
    phase=.37*r
    stubble.ridge(y0,y1,lambda x:.1+.015*math.sin(2*math.pi*(3*x+phase)),straw)
    # Cut stalks sticking out of the rows.
    for x in np.arange(-.47,.48,.06):
        for y in(y0+.06,(y0+y1)/2,y1-.06):
            base=(x+random.uniform(-.02,.02),y+random.uniform(-.02,.02),.06)
            stubble.blade(base,(base[0]+random.uniform(-.015,.015),base[1],.15+random.uniform(0,.04)),.018,straw)
# Loose straw in the furrow.
for i in range(14):
    x=random.uniform(-.45,.45);y=random.uniform(-.06,.06);a=random.uniform(0,math.pi);l=random.uniform(.12,.22)
    stubble.face([(x,y,.035),(x+l*math.cos(a),y+l*math.sin(a),.035),(x+l*math.cos(a),y+l*math.sin(a)+.02,.04),(x,y+.02,.04)],straw)
# A bound sheaf standing in the row: stalks splaying below the twine, ears fanned on top.
SX,SY=.2,.25
stubble.cylinder(SX,SY,.02,.24,.085,.06,straw)
stubble.cylinder(SX,SY,.24,.29,.062,.062,twine)
stubble.cylinder(SX,SY,.29,.48,.06,.11,straw)
for i in range(16):
    a=i*2*math.pi/16+random.uniform(-.1,.1);r=random.uniform(.05,.1)
    stubble.blade((SX+.05*math.cos(a),SY+.05*math.sin(a),.44),(SX+r*1.6*math.cos(a),SY+r*1.6*math.sin(a),.6+random.uniform(0,.05)),.035,ears)
reaped_tile=stubble.object('FieldStubble')

parts=[wheat_tile,reaped_tile]
for o in parts:o.data.uv_layers.new(name='atlas')
bpy.ops.object.select_all(action='DESELECT')
for o in parts:o.select_set(True)
bpy.context.view_layer.objects.active=wheat_tile
bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.15,island_margin=0.004,area_weight=0.0,scale_to_bounds=False)
bpy.ops.object.mode_set(mode='OBJECT')
S=1024
sc.render.engine='CYCLES';sc.cycles.device='CPU'
sc.render.bake.margin=4;sc.render.bake.use_clear=True
# Soft sky light for the ambient occlusion pass.
sc.world=bpy.data.worlds.new('Sky');sc.world.use_nodes=True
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
lin=1.1*col*(.55+.45*ao[...,None])
srgb=np.where(lin<=.0031308,12.92*lin,1.055*np.power(np.clip(lin,0,None),1/2.4)-.055)
Image.fromarray((np.clip(srgb,0,1)*255+.5).astype(np.uint8)).save(R+'FieldSkin.png',optimize=True)
# Blender's Z-up right-handed frame becomes the game's (x, z, y), which mirrors it: winding reversed.
def game(v):return np.array((v[0],v[2],v[1]),np.float32)
def write(o,name):
    me=o.data;me.calc_loop_triangles();at=me.uv_layers['atlas']
    P=[];N=[];U=[]
    for t in me.loop_triangles:
        for k in(0,2,1):
            l=t.loops[k];n=t.split_normals[k]
            P.append(game(me.vertices[me.loops[l].vertex_index].co));N.append((n[0],n[2],n[1]));U.append(tuple(at.data[l].uv))
    n=len(P)
    open(R+name+'.bytes','wb').write(struct.pack('<ii',n,n)+np.hstack([np.array(P,np.float32),np.array(N,np.float32),np.array(U,np.float32)]).astype('<f4').tobytes()+np.arange(n,dtype='<i4').tobytes())
    print(name+':',n//3,'triangles')
write(wheat_tile,'Field');write(reaped_tile,'FieldStubble')
