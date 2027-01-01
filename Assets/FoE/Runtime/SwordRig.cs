using System.IO;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 // Rigged Meshy swordsman (SourceArt/swordsman.py): clips Idle (the rest pose), Walk and Run at 24 fps.
 // The sword is weighted wholly to the right hand, so it stays straight and follows the fist.
 // The clips have no blow: the fight raises the sword arm over the head and brings it down.
 sealed class SwordRig {
    public const int Idle=0,Walk=1,Run=2;
    // Thighs, shins, spine and upper arms, for the fall.
    public static readonly int[] Limbs={44,48,45,49,1,7,26};
    const int Arm=26,Forearm=27;
    struct Pose {public V pos,scale;public Quaternion rot;}
    readonly Pose[][,] clips;
    readonly Mesh mesh=new Mesh();
    // The player's colours and the enemy's, as on the other soldiers.
    readonly Material[] mats=new Material[2];
    readonly int[] parent;
    static V Vec(BinaryReader r){return new V(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
    public SwordRig(){
        using(var r=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Swordsman").bytes))){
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
            mesh.name="Swordsman";mesh.SetVertices(pts);mesh.SetNormals(normals);mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0);mesh.bindposes=inv;mesh.boneWeights=weights.ToArray();
            clips=new Pose[r.ReadInt32()][,];
            for(int c=0;c<clips.Length;c++){
                int frames=r.ReadInt32();var clip=new Pose[frames,n];clips[c]=clip;
                for(int f=0;f<frames;f++)for(int j=0;j<n;j++){
                    var a=Vec(r);var q=new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle()).normalized;
                    clip[f,j]=new Pose{pos=a,rot=q,scale=Vec(r)};
                }
            }
            if(r.BaseStream.Position!=r.BaseStream.Length)throw new InvalidDataException();
        }
        var tex=Resources.Load<Texture2D>("SwordsmanSkin");tex.filterMode=FilterMode.Bilinear;
        for(int i=0;i<2;i++){
            mats[i]=new Material(Resources.Load<Shader>("Uniform"));mats[i].mainTexture=tex;
            mats[i].SetColor("_Faction",i==0?Color.white:new Color(1.26f,.77f,.62f));
        }
    }
    public Transform[] Spawn(Transform body,int team){
        var bones=new Transform[parent.Length];
        for(int i=0;i<bones.Length;i++){
            bones[i]=new GameObject("Joint "+i).transform;
            bones[i].SetParent(parent[i]<0?body:bones[parent[i]],false);
        }
        var skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;
        skin.bones=bones;skin.rootBone=bones[0];skin.sharedMaterial=mats[team];
        skin.localBounds=new Bounds(V.zero,V.one*4);return bones;
    }
    // time in seconds; clips loop. raise 0 leaves the arm to the clip, 1 holds the sword over the head.
    public void Animate(Transform[] bones,int clip,float time,float raise){
        var track=clips[clip];int frames=track.GetLength(0);float t=time*24;
        int a=((int)t%frames+frames)%frames,b=(a+1)%frames;float w=t-Mathf.Floor(t);
        for(int i=0;i<parent.Length;i++){
            Pose u=track[a,i],v=track[b,i];var bone=bones[i];
            bone.SetLocalPositionAndRotation(V.Lerp(u.pos,v.pos,w),Quaternion.Slerp(u.rot,v.rot,w));bone.localScale=V.Lerp(u.scale,v.scale,w);
        }
        if(raise==0)return;
        // The arm swings forward and up about the shoulder, the elbow bending a little, in the body's frame.
        var q=bones[0].parent.rotation;
        Turn(bones[Arm],q,-150*raise);Turn(bones[Forearm],q,-40*raise);
    }
    static void Turn(Transform bone,Quaternion body,float pitch){
        bone.rotation=body*Quaternion.Euler(pitch,0,0)*Quaternion.Inverse(body)*bone.rotation;
    }
    public void Free(){Object.Destroy(mesh);foreach(var m in mats)Object.Destroy(m);}
 }
}
