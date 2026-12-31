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
    public Transform[] Spawn(Transform body){
        var bones=new Transform[parent.Length];
        for(int i=0;i<bones.Length;i++){
            bones[i]=new GameObject("Joint "+i).transform;
            bones[i].SetParent(parent[i]<0?body:bones[parent[i]],false);
            bones[i].localPosition=head[i]-(parent[i]<0?V.zero:head[parent[i]]);
        }
        var skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;
        skin.bones=bones;skin.rootBone=bones[0];skin.sharedMaterial=mat;
        skin.localBounds=new Bounds(V.zero,V.one*4);return bones;
    }
    // walk and work blend from 0 to 1; phase is the stride in radians, one step per half turn;
    // swing is the tool's beat as in Craft.Gear: 0 raised overhead, 1 struck down in front.
    public void Animate(Transform[] bones,float walk,float phase,float work,float swing){
        float s=Mathf.Sin(phase),c=Mathf.Cos(phase);
        bones[0].localPosition=head[0]+V.up*(walk*(Mathf.Abs(c)*.04f-.02f)-work*.03f);
        bones[0].localRotation=Quaternion.Euler(0,walk*s*7,0);
        bones[1].localRotation=Quaternion.Euler(walk*5+work*(12+26*swing),-walk*s*9,0);
        bones[2].localRotation=Quaternion.Euler(-walk*3-work*10*swing,walk*s*3,0);
        for(int side=0;side<2;side++){
            float sg=side==0?1:-1;
            int leg=3+2*side,arm=7+2*side;
            bones[leg].localRotation=Quaternion.Euler(-sg*s*22*walk-work*10,0,0);
            bones[leg+1].localRotation=Quaternion.Euler(6+walk*38*Mathf.Max(0,sg*c)+work*14,0,0);
            bones[arm].localRotation=Quaternion.Euler((1-work)*sg*s*26*walk+work*(-150+95*swing),0,(1-work)*-sg*19-work*sg*8);
            bones[arm+1].localRotation=Quaternion.Euler(-(12+10*walk)*(1-work)-work*(28-18*swing),0,0);
        }
    }
 }
}
