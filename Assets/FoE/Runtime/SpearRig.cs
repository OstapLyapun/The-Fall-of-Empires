using System.IO;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 // Rigged Meshy spearman (SourceArt/spearman.mjs): clips Idle, Walk and Thrust at 24 fps.
 sealed class SpearRig {
    public const int Idle=0,Walk=1,Thrust=2;
    struct Pose {public V pos,scale;public Quaternion rot;}
    readonly Pose[][,] clips;
    readonly Mesh mesh=new Mesh();
    readonly Material mat;
    readonly int[] parent;
    static V Vec(BinaryReader r){return new V(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
    public SpearRig(){
        using(var r=new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Spearman").bytes))){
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
            mesh.name="Spearman";mesh.SetVertices(pts);mesh.SetNormals(normals);mesh.SetUVs(0,uv);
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
        var tex=Resources.Load<Texture2D>("SpearmanSkin");tex.filterMode=FilterMode.Bilinear;
        mat=new Material(Resources.Load<Shader>("Uniform"));mat.mainTexture=tex;mat.SetColor("_Faction",Color.white);
    }
    public Transform[] Spawn(Transform body){
        var bones=new Transform[parent.Length];
        for(int i=0;i<bones.Length;i++){
            bones[i]=new GameObject("Joint "+i).transform;
            bones[i].SetParent(parent[i]<0?body:bones[parent[i]],false);
        }
        var skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;
        skin.bones=bones;skin.rootBone=bones[0];skin.sharedMaterial=mat;
        skin.localBounds=new Bounds(V.zero,V.one*4);return bones;
    }
    // time in seconds; clips loop.
    public void Animate(Transform[] bones,int clip,float time){
        var track=clips[clip];int frames=track.GetLength(0);float t=time*24;
        int a=((int)t%frames+frames)%frames,b=(a+1)%frames;float w=t-Mathf.Floor(t);
        for(int i=0;i<bones.Length;i++){
            Pose u=track[a,i],v=track[b,i];var bone=bones[i];
            bone.SetLocalPositionAndRotation(V.Lerp(u.pos,v.pos,w),Quaternion.Slerp(u.rot,v.rot,w));bone.localScale=V.Lerp(u.scale,v.scale,w);
        }
    }
    public void Free(){Object.Destroy(mesh);Object.Destroy(mat);}
 }
}
