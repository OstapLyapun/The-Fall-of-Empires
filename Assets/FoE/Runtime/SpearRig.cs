using System.IO;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 // Rigged Meshy spearman (SourceArt/spearman.mjs): clips Idle, Walk and Thrust at 24 fps.
 // Meshy weighted the spear to arm and leg bones, which bent it. The spear rides an extra
 // bone instead and leads: it is carried upright with the body, or levelled forward and
 // stabbed. The spear arm reaches its grip by two-bone IK, so hand and spear never part, and
 // in a fight the shield arm holds the shield in front instead of the clip's flailing.
 sealed class SpearRig {
    public const int Idle=0,Walk=1,Thrust=2;
    // Thighs, shins, spine and upper arms, for the fall.
    public static readonly int[] Limbs={1,6,2,7,16,21,34};
    const int Hand=36,Shoulder=34,Elbow=35,ShieldArm=21,ShieldElbow=22,ShieldHand=23;
    // Grip of the levelled spear and of the shield, in body space.
    static readonly V Ready=new V(-.27f,1f,.12f),Guard=new V(.2f,1.02f,.2f);
    struct Pose {public V pos,scale;public Quaternion rot;}
    readonly Pose[][,] clips;
    readonly Mesh mesh=new Mesh();
    // The player's colours and the enemy's, as on the musketeers.
    readonly Material[] mats=new Material[2];
    readonly int[] parent;
    readonly bool spear;
    Matrix4x4 handBind;V low,axis,hips,handGrip;Quaternion couched,handRest;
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
                hips=inv[0].inverse.GetColumn(3);handRest=inv[Hand].inverse.rotation;handGrip=handBind.MultiplyPoint3x4(Along(1.1f));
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
        for(int i=0;i<2;i++){
            mats[i]=new Material(Resources.Load<Shader>("Uniform"));mats[i].mainTexture=tex;
            mats[i].SetColor("_Faction",i==0?Color.white:new Color(1.26f,.77f,.62f));
        }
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
    public Transform[] Spawn(Transform body,int team){
        int n=parent.Length;
        var bones=new Transform[spear?n+1:n];
        for(int i=0;i<bones.Length;i++){
            bones[i]=new GameObject(i<n?"Joint "+i:"Spear").transform;
            bones[i].SetParent(i==n||parent[i]<0?body:bones[parent[i]],false);
        }
        var skin=body.gameObject.AddComponent<SkinnedMeshRenderer>();skin.sharedMesh=mesh;
        skin.bones=bones;skin.rootBone=bones[0];skin.sharedMaterial=mats[team];
        skin.localBounds=new Bounds(V.zero,V.one*4);return bones;
    }
    // time in seconds; clips loop. couch 0 carries the spear upright, 1 levels it forward at the enemy;
    // stab 0..1 drives it forward from the ready grip.
    public void Animate(Transform[] bones,int clip,float time,float couch,float stab){
        var track=clips[clip];int frames=track.GetLength(0);float t=time*24;
        int a=((int)t%frames+frames)%frames,b=(a+1)%frames;float w=t-Mathf.Floor(t);
        for(int i=0;i<parent.Length;i++){
            Pose u=track[a,i],v=track[b,i];var bone=bones[i];
            bone.SetLocalPositionAndRotation(V.Lerp(u.pos,v.pos,w),Quaternion.Slerp(u.rot,v.rot,w));bone.localScale=V.Lerp(u.scale,v.scale,w);
        }
        if(!spear)return;
        couch=Mathf.SmoothStep(0,1,couch);
        var shaft=bones[parent.Length];var body=shaft.parent;
        var q=Quaternion.Slerp(Quaternion.identity,couched,couch);
        // Upright the spear moves with the hips; levelled it is held at the ready and thrust.
        V grip=V.Lerp(Along(1.1f)+bones[0].localPosition-hips,Ready+V.forward*.3f*stab,couch);
        var hand=q*handRest;
        V wrist=body.TransformPoint(grip-hand*handGrip),reached=Reach(bones[Shoulder],bones[Elbow],bones[Hand],wrist);
        grip+=body.InverseTransformVector(reached-wrist);
        Limb(bones[Shoulder],bones[Elbow],bones[Hand],reached,body.TransformDirection(new V(-1,-1,-.3f)),1);
        bones[Hand].rotation=body.rotation*hand;
        if(couch>0){
            V guard=Reach(bones[ShieldArm],bones[ShieldElbow],bones[ShieldHand],body.TransformPoint(Guard));
            Limb(bones[ShieldArm],bones[ShieldElbow],bones[ShieldHand],guard,body.TransformDirection(new V(1,-1,-.5f)),couch);
        }
        shaft.SetLocalPositionAndRotation(grip-q*Along(Mathf.Lerp(.86f,.55f,couch)),q);
    }
    // The point nearest target that the hand can reach from the shoulder.
    public static V Reach(Transform a,Transform b,Transform c,V target){
        float far=(V.Distance(a.position,b.position)+V.Distance(b.position,c.position))*.97f;
        V d=target-a.position;return d.magnitude<=far?target:a.position+d.normalized*far;
    }
    // Two-bone IK: bends the elbow toward pole and puts the wrist on target, blended by weight.
    public static void Limb(Transform a,Transform b,Transform c,V target,V pole,float weight){
        Quaternion upper=a.rotation,lower=b.rotation;
        V s=a.position;float la=V.Distance(s,b.position),lb=V.Distance(b.position,c.position);
        V d=target-s;float dist=Mathf.Clamp(d.magnitude,1e-4f,la+lb-1e-3f);V dir=d.normalized;
        float cos=Mathf.Clamp((la*la+dist*dist-lb*lb)/(2*la*dist),-1,1);
        V side=V.ProjectOnPlane(pole,dir).normalized;
        V elbow=s+dir*la*cos+side*la*Mathf.Sqrt(1-cos*cos);
        a.rotation=Quaternion.FromToRotation(b.position-s,elbow-s)*a.rotation;
        b.rotation=Quaternion.FromToRotation(c.position-b.position,s+dir*dist-b.position)*b.rotation;
        if(weight>=1)return;
        Quaternion fullUpper=a.rotation,fullLower=b.rotation;
        a.rotation=Quaternion.Slerp(upper,fullUpper,weight);b.rotation=Quaternion.Slerp(lower,fullLower,weight);
    }
    public void Free(){Object.Destroy(mesh);foreach(var m in mats)Object.Destroy(m);}
 }
}
