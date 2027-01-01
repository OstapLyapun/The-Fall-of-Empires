using System.IO;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 // Textured Meshy peasant (Peasant.bytes) with a skeleton added in SourceArt: hips, spine, head,
 // two-bone legs and arms. Its clips are procedural: idle, a walk with swinging arms and bending
 // knees, and an overhead swing at work that follows the tool's beat.
 sealed class PeasantRig {
    // Thighs, shins, spine and upper arms, for the fall.
    public static readonly int[] Limbs={3,5,4,6,1,7,9};
    readonly Mesh mesh=new Mesh();
    readonly Material mat;
    readonly int[] parent;
    readonly V[] head;
    static V Vec(BinaryReader r){return new V(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
    public PeasantRig(){
        using(var r=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Peasant").bytes))){
            int n=r.ReadInt32(),m=r.ReadInt32();
            var pts=new V[n];var normals=new V[n];var uv=new Vector2[n];var ix=new int[m];
            for(int i=0;i<n;i++){pts[i]=Vec(r);normals[i]=Vec(r);uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());}
            for(int i=0;i<m;i++)ix[i]=r.ReadInt32();
            int count=r.ReadInt32();parent=new int[count];head=new V[count];
            var inv=new Matrix4x4[count];
            for(int j=0;j<count;j++){parent[j]=r.ReadInt32();head[j]=Vec(r);inv[j]=Matrix4x4.Translate(-head[j]);}
            var weights=new BoneWeight[n];
            for(int i=0;i<n;i++)weights[i]=new BoneWeight{boneIndex0=r.ReadInt32(),boneIndex1=r.ReadInt32(),boneIndex2=r.ReadInt32(),boneIndex3=r.ReadInt32()};
            for(int i=0;i<n;i++){weights[i].weight0=r.ReadSingle();weights[i].weight1=r.ReadSingle();weights[i].weight2=r.ReadSingle();weights[i].weight3=r.ReadSingle();}
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException();
            mesh.name="Peasant";mesh.vertices=pts;mesh.normals=normals;mesh.uv=uv;mesh.triangles=ix;
            mesh.bindposes=inv;mesh.boneWeights=weights;
        }
        var tex=Resources.Load<Texture2D>("PeasantSkin");tex.filterMode=FilterMode.Bilinear;
        mat=new Material(Resources.Load<Shader>("Uniform"));mat.mainTexture=tex;mat.SetColor("_Faction",Color.white);
    }
    // Thighs, shins, spine, upper arms and forearms by index; the two hands are extra, unskinned
    // points at the end of the forearms that the tool grip is reached with.
    const int Hips=0,Spine=1,Head=2,ToolArm=7,ToolFore=8,FreeArm=9,FreeFore=10;
    static readonly V Wrist=new V(.09f,-.28f,.02f);
    public Transform[] Spawn(Transform body){
        var bones=new Transform[parent.Length+2];
        for(int i=0;i<parent.Length;i++){
            bones[i]=new GameObject("Joint "+i).transform;
            bones[i].SetParent(parent[i]<0?body:bones[parent[i]],false);
            bones[i].localPosition=head[i]-(parent[i]<0?V.zero:head[parent[i]]);
        }
        for(int side=0;side<2;side++){
            var hand=new GameObject(side==0?"Tool hand":"Free hand").transform;
            hand.SetParent(bones[side==0?ToolFore:FreeFore],false);
            hand.localPosition=new V(side==0?Wrist.x:-Wrist.x,Wrist.y,Wrist.z);bones[parent.Length+side]=hand;
        }
        var skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;
        skin.bones=System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Take(bones,parent.Length));
        skin.rootBone=bones[0];skin.sharedMaterial=mat;
        skin.localBounds=new Bounds(V.zero,V.one*4);return bones;
    }
    // walk and work blend from 0 to 1; phase is the stride in radians, one step per half turn.
    // tool is the job as in Craft.Hold (1 axe, 2 pick, 3 hammer, 4 sickle) and swing its beat: 0 wound up,
    // 1 the blow. The body takes the stance of the job; Grip then puts the hands on the haft.
    public void Animate(Transform[] bones,float walk,float phase,float work,float swing,int tool){
        float s=Mathf.Sin(phase),c=Mathf.Cos(phase),k=swing;
        // Stance per job: yaw and pitch of hips and spine, knee bend, crouch and a step back.
        float hipYaw=0,spineYaw=0,spinePitch=0,headPitch=0,thigh=0,knee=0,drop=0,back=0;
        if(tool==1){hipYaw=Mathf.Lerp(12,-8,k);spineYaw=Mathf.Lerp(32,-24,k);spinePitch=6+8*k;thigh=-8;knee=14;drop=.03f;}
        else if(tool==2){spinePitch=Mathf.Lerp(-8,34,k);headPitch=-spinePitch*.45f;thigh=-(6+16*k);knee=12+22*k;drop=.03f+.07f*k;}
        else if(tool==3){spinePitch=26+6*k;headPitch=-10;thigh=-45;knee=70;drop=.16f;back=.06f;}
        else if(tool==4){hipYaw=Mathf.Lerp(14,-10,k);spineYaw=Mathf.Lerp(30,-30,k);spinePitch=40;headPitch=-18;thigh=-32;knee=50;drop=.13f;back=.04f;}
        bones[Hips].localPosition=head[Hips]+V.up*(walk*(Mathf.Abs(c)*.04f-.02f)-work*drop)-V.forward*work*back;
        bones[Hips].localRotation=Quaternion.Euler(0,walk*s*7+work*hipYaw,0);
        bones[Spine].localRotation=Quaternion.Euler(walk*5+work*spinePitch,-walk*s*9+work*(spineYaw-hipYaw),0);
        bones[Head].localRotation=Quaternion.Euler(-walk*3+work*headPitch,walk*s*3-work*spineYaw*.4f,0);
        for(int side=0;side<2;side++){
            float sg=side==0?1:-1;
            int leg=3+2*side,arm=7+2*side;
            bones[leg].localRotation=Quaternion.Euler(-sg*s*22*walk+work*thigh,0,0);
            bones[leg+1].localRotation=Quaternion.Euler(6+walk*38*Mathf.Max(0,sg*c)+work*knee,0,0);
            bones[arm].localRotation=Quaternion.Euler(sg*s*26*walk,0,-sg*19);
            bones[arm+1].localRotation=Quaternion.Euler(-(12+10*walk),0,0);
        }
    }
    // Puts the tool hand on the grip and the other hand lower on the haft, on the work piece for
    // the hammer, or on the stalks for the sickle; weight blends from the idle arms.
    public void Grip(Transform[] bones,Transform body,int tool,V grip,V axis,float weight){
        if(tool==0||weight<=0)return;
        int n=parent.Length;
        V pole=body.TransformDirection(new V(1,-.6f,-.8f));
        SpearRig.Limb(bones[ToolArm],bones[ToolFore],bones[n],SpearRig.Reach(bones[ToolArm],bones[ToolFore],bones[n],grip),pole,weight);
        V other=tool==3?body.TransformPoint(new V(-.08f,.42f,.66f)):tool==4?body.TransformPoint(new V(-.24f,.46f,.56f)):grip-axis*.2f;
        pole=body.TransformDirection(new V(-1,-.6f,-.8f));
        SpearRig.Limb(bones[FreeArm],bones[FreeFore],bones[n+1],SpearRig.Reach(bones[FreeArm],bones[FreeFore],bones[n+1],other),pole,weight);
    }
 }
}
