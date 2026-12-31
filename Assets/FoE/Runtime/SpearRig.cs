using System.IO;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 // Rigged Meshy spearman (SourceArt/spearman.mjs): clips Idle, Walk and Thrust at 24 fps.
 // Meshy weighted the spear to arm and leg bones, which bent it. The spear rides an extra
 // bone instead: it stays straight, follows the right hand and is held upright or forward.
 sealed class SpearRig {
    public const int Idle=0,Walk=1,Thrust=2;
    // Thighs, shins, spine and upper arms, for the fall.
    public static readonly int[] Limbs={1,6,2,7,16,21,34};
    const int Hand=36;
    struct Pose {public V pos,scale;public Quaternion rot;}
    readonly Pose[][,] clips;
    readonly Mesh mesh=new Mesh();
    readonly Material mat;
    readonly int[] parent;
    readonly bool spear;
    Matrix4x4 handBind;V low,axis;Quaternion couched;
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
            var shaft=Shaft(pts,indices);
            if(shaft!=null){
                spear=true;handBind=inv[Hand];couched=Quaternion.FromToRotation(axis,new V(0,-.12f,1));
                System.Array.Resize(ref inv,n+1);inv[n]=Matrix4x4.identity;
                for(int i=0;i<pts.Count;i++)if(shaft[i])weights[i]=new BoneWeight{boneIndex0=n,weight0=1};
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
    // The spear is the UV strips lying along the shaft in the right hand (x < -0.29) that reach
    // past the fist; the fingers around it are small separate pieces.
    bool[] Shaft(List<V> pts,List<int> tris){
        V lo=V.zero,hi=V.zero;int a=0,b=0;
        foreach(var p in pts)if(p.x<-.29f){if(p.y<.95f){lo+=p;a++;}else if(p.y>1.3f){hi+=p;b++;}}
        if(a==0||b==0)return null;
        low=lo/a;axis=(hi/b-low).normalized;
        var root=new int[pts.Count];for(int i=0;i<root.Length;i++)root[i]=i;
        System.Func<int,int> find=i=>{while(root[i]!=i)i=root[i]=root[root[i]];return i;};
        for(int i=0;i<tris.Count;i+=3){root[find(tris[i])]=find(tris[i+1]);root[find(tris[i+1])]=find(tris[i+2]);}
        var far=new Dictionary<int,float>();var bottom=new Dictionary<int,float>();var top=new Dictionary<int,float>();
        for(int i=0;i<pts.Count;i++){
            int r=find(i);float d=V.Cross(pts[i]-low,axis).magnitude,y=pts[i].y;
            if(!far.ContainsKey(r)){far[r]=d;bottom[r]=top[r]=y;continue;}
            far[r]=Mathf.Max(far[r],d);bottom[r]=Mathf.Min(bottom[r],y);top[r]=Mathf.Max(top[r],y);
        }
        var shaft=new bool[pts.Count];int count=0;
        for(int i=0;i<pts.Count;i++){
            int r=find(i);
            if(far[r]<.045f&&(bottom[r]<1.1f||top[r]>1.22f)){shaft[i]=true;count++;}
        }
        return count>50?shaft:null;
    }
    // Point on the shaft at the given height of the bind pose.
    V Along(float y){return low+axis*((y-low.y)/axis.y);}
    // A slain spearman keeps the spear in his hand as he falls.
    public void Release(Transform[] bones){
        if(spear)bones[parent.Length].SetParent(bones[Hand],true);
    }
    public Transform[] Spawn(Transform body){
        int n=parent.Length;
        var bones=new Transform[spear?n+1:n];
        for(int i=0;i<bones.Length;i++){
            bones[i]=new GameObject(i<n?"Joint "+i:"Spear").transform;
            bones[i].SetParent(i==n||parent[i]<0?body:bones[parent[i]],false);
        }
        var skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;
        skin.bones=bones;skin.rootBone=bones[0];skin.sharedMaterial=mat;
        skin.localBounds=new Bounds(V.zero,V.one*4);return bones;
    }
    // time in seconds; clips loop. couch 0 holds the spear upright with the butt on the ground,
    // 1 levels it forward at the enemy.
    public void Animate(Transform[] bones,int clip,float time,float couch){
        var track=clips[clip];int frames=track.GetLength(0);float t=time*24;
        int a=((int)t%frames+frames)%frames,b=(a+1)%frames;float w=t-Mathf.Floor(t);
        for(int i=0;i<parent.Length;i++){
            Pose u=track[a,i],v=track[b,i];var bone=bones[i];
            bone.SetLocalPositionAndRotation(V.Lerp(u.pos,v.pos,w),Quaternion.Slerp(u.rot,v.rot,w));bone.localScale=V.Lerp(u.scale,v.scale,w);
        }
        if(!spear)return;
        couch=Mathf.SmoothStep(0,1,couch);
        var shaft=bones[parent.Length];var body=shaft.parent;
        V grip=body.InverseTransformPoint((bones[Hand].localToWorldMatrix*handBind).MultiplyPoint3x4(Along(1.1f)));
        var q=Quaternion.Slerp(Quaternion.identity,couched,couch);
        shaft.SetLocalPositionAndRotation(grip-q*Along(Mathf.Lerp(.86f,.55f,couch)),q);
    }
    public void Free(){Object.Destroy(mesh);Object.Destroy(mat);}
 }
}
