using System.IO;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 // Shared geometry and local-space samples from the supplied glTF skeleton.
 sealed class GuardRig {
    struct Pose {public V pos,scale;public Quaternion rot;}
    // Thighs, shins, spine and upper arms, for the fall.
    public static readonly int[] Limbs={17,20,18,21,2,9,13};
    Pose[][,] clips=new Pose[2][,];
    readonly Mesh mesh=new Mesh();
    readonly Material[] mats=new Material[2];
    readonly int[] parent;
    // A model whose arms carry no arm-bone weights holds its musket across the chest
    // (Musketeer_Meshy): Weapon.R follows the chest and the shot turns the body sideways.
    readonly bool rigid;
    V butt,muzzle,grip;Quaternion level=Quaternion.identity,turn=Quaternion.identity;
    static bool Limb(int bone,float w){return w>0&&bone>=8&&bone<=15;}
    static float Weight(BoneWeight w,int bone){
        return (w.boneIndex0==bone?w.weight0:0)+(w.boneIndex1==bone?w.weight1:0)+(w.boneIndex2==bone?w.weight2:0)+(w.boneIndex3==bone?w.weight3:0);
    }
    static V Vec(BinaryReader r){return new V(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
    public GuardRig(){
        using(var r=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Guard").bytes))){
            int n=r.ReadInt32();parent=new int[n];
            for(int j=0;j<n;j++)parent[j]=r.ReadInt32();
            var inv=new Matrix4x4[n];
            for(int j=0;j<n;j++)for(int k=0;k<16;k++)inv[j][k]=r.ReadSingle();
            var pts=new List<V>();var normals=new List<V>();var uv=new List<Vector2>();var weights=new List<BoneWeight>();var indices=new List<int>();
            int parts=r.ReadInt32();
            for(int part=0;part<parts;part++){
                int offset=pts.Count,len=r.ReadInt32();
                for(int i=0;i<len;i++)pts.Add(Vec(r));
                for(int i=0;i<len;i++)normals.Add(Vec(r));
                for(int i=0;i<len;i++)uv.Add(new Vector2(r.ReadSingle(),1-r.ReadSingle()));
                var bw=new BoneWeight[len];
                for(int i=0;i<len;i++)bw[i]=new BoneWeight{boneIndex0=r.ReadInt32(),boneIndex1=r.ReadInt32(),boneIndex2=r.ReadInt32(),boneIndex3=r.ReadInt32()};
                for(int i=0;i<len;i++){
                    bw[i].weight0=r.ReadSingle();bw[i].weight1=r.ReadSingle();bw[i].weight2=r.ReadSingle();bw[i].weight3=r.ReadSingle();
                    weights.Add(bw[i]);
                }
                int total=r.ReadInt32();for(int i=0;i<total;i+=3){
                    int a=r.ReadInt32(),b=r.ReadInt32(),c=r.ReadInt32();
                    indices.Add(offset+a);indices.Add(offset+c);indices.Add(offset+b);
                }
            }
            mesh.name="Musketeer_Game";mesh.SetVertices(pts);mesh.SetNormals(normals);mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);mesh.bindposes=inv;mesh.boneWeights=weights.ToArray();
            rigid=true;var gun=new List<V>();
            for(int i=0;i<weights.Count;i++){
                var w=weights[i];
                if(Limb(w.boneIndex0,w.weight0)||Limb(w.boneIndex1,w.weight1)||Limb(w.boneIndex2,w.weight2)||Limb(w.boneIndex3,w.weight3))rigid=false;
                if(Weight(w,16)>.5f)gun.Add(pts[i]);
            }
            if(rigid&&gun.Count>1){
                butt=muzzle=gun[0];
                foreach(var p in gun){if(p.x<butt.x)butt=p;if(p.x>muzzle.x)muzzle=p;}
                V d=muzzle-butt,h=new V(d.x,0,d.z);grip=(butt+muzzle)*.5f;
                level=Quaternion.FromToRotation(d,h);turn=Quaternion.FromToRotation(h,V.forward);
            }else rigid=false;
            for(int c=0;c<2;c++){
                int frames=r.ReadInt32();var clip=new Pose[frames,n];clips[c]=clip;
                for(int f=0;f<frames;f++)for(int j=0;j<n;j++){
                    var a=Vec(r);var q=new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()).normalized;
                    clip[f,j]=new Pose{pos=a,rot=q,scale=Vec(r)};
                }
            }
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException();
        }
        var tex=Resources.Load<Texture2D>("GuardPalette");tex.filterMode=FilterMode.Bilinear;
        for(int i=0;i<2;i++){
            mats[i]=new Material(Resources.Load<Shader>("Uniform"));mats[i].mainTexture=tex;
            mats[i].SetColor("_Faction",i==0?new Color(.95f,1,1.15f):new Color(1.26f,.77f,.62f));
        }
    }
    int uniform;
    public void SetUniform(bool rifles,bool modern){
        int next=rifles?(modern?2:1):0;
        if(next==uniform)return;
        uniform=next;
        mats[0].SetFloat("_Uniform",next);
    }
    public Transform[] Spawn(Transform body,int team){
        Transform[] bones=new Transform[parent.Length];
        for(int i=0;i<bones.Length;i++){
            bones[i]=new GameObject("Joint "+i).transform;
            bones[i].SetParent(parent[i]<0?body:bones[parent[i]],false);
        }
        var skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;
        skin.bones=bones;skin.rootBone=bones[0];skin.sharedMaterial=mats[team];
        skin.localBounds=new Bounds(V.up, V.one*4);return bones;
    }
    public void Animate(Transform[] bones,bool moving,float time,float aim){
        var track=clips[moving?1:0];float t=time*24;
        int a=(int)t%track.GetLength(0),b=(a+1)%track.GetLength(0);float w=t-(int)t;
        for(int i=0;i<bones.Length;i++){
            Pose u=track[a,i],v=track[b,i];var bone=bones[i];
            bone.SetLocalPositionAndRotation(V.Lerp(u.pos,v.pos,w),Quaternion.Slerp(u.rot,v.rot,w));bone.localScale=V.Lerp(u.scale,v.scale,w);
        }
        if(rigid){Shoulder(bones,aim);return;}
        if(aim<=0)return;
        Transform root=bones[0].parent;
        var bind=mesh.bindposes[16].inverse;
        Quaternion rot=Quaternion.FromToRotation(new V(-.153f,.988f,0),V.forward);
        var target=root.TransformPoint(new V(-.20f,1.39f,-.15f)+rot*((V)bind.GetColumn(3)-new V(-.292f,.01f,.16f)));
        V originalPos=bones[16].position;Quaternion originalRot=bones[16].rotation;
        
        Arm(bones[9],bones[10],bones[11],root.TransformPoint(new V(-.19f,1.33f,.37f)),aim);
        Arm(bones[13],bones[14],bones[15],root.TransformPoint(new V(-.20f,1.28f,.12f)),aim);
        bones[16].position=target*aim+originalPos*(1-aim);
        bones[16].rotation=Quaternion.Slerp(originalRot,root.rotation*rot*bind.rotation,aim);
    }
    // Turn sideways so the barrel faces forward and level the musket around its middle.
    void Shoulder(Transform[] bones,float aim){
        aim=Mathf.SmoothStep(0,1,aim);
        if(aim>0){
            var q=Quaternion.Slerp(Quaternion.identity,turn,aim);
            bones[0].SetLocalPositionAndRotation(q*bones[0].localPosition,q*bones[0].localRotation);
        }
        var pose=Matrix4x4.Translate(grip)*Matrix4x4.Rotate(Quaternion.Slerp(Quaternion.identity,level,aim))*Matrix4x4.Translate(-grip);
        var m=bones[3].localToWorldMatrix*mesh.bindposes[3]*pose*mesh.bindposes[16].inverse;
        bones[16].SetPositionAndRotation(m.GetColumn(3),m.rotation);
    }
    public V Muzzle(Transform[] bones){
        if(rigid)return (bones[16].localToWorldMatrix*mesh.bindposes[16]).MultiplyPoint3x4(muzzle);
        return bones[0].parent.TransformPoint(new V(-.2f,1.4f,1.41f));
    }
    static void Arm(Transform a,Transform b,Transform c,V target,float w){
        V hinge=(target+a.position)*.5f-V.up*.22f;
        a.rotation=Quaternion.Slerp(a.rotation,Quaternion.FromToRotation(b.position-a.position,hinge-a.position)*a.rotation,w);
        b.rotation=Quaternion.Slerp(b.rotation,Quaternion.FromToRotation(c.position-b.position,target-b.position)*b.rotation,w);
    }
    public void Free(){Object.Destroy(mesh);foreach(var m in mats)Object.Destroy(m);}
 }
}
