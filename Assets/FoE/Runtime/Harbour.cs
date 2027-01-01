using System.Collections.Generic;
using System.IO;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 public sealed partial class VillageScene {
    // Port_LOD1.glb, Harbour_Loop. The final sample repeats frame zero.
    // Share all geometry and both cloth deformations across every port.
    const int Frames=192;
    Material portSkin;
    Mesh portPreview;
    readonly List<PortPart> portParts=new List<PortPart>();
    class PortPart {
        public Mesh mesh;
        public int track;
        public V origin;
        public V[] points,normals,work,lighting;
        public V[][] motion,bends;
        public float[] samples;
        public static V Vector(BinaryReader r){return new V(-r.ReadSingle(),r.ReadSingle(),r.ReadSingle());}
        static V[] Vectors(BinaryReader r,int n){
            var a=new V[n];for(int i=0;i<n;i++)a[i]=Vector(r);return a;
        }
        public PortPart(BinaryReader r){
            int count=r.ReadInt32(),indices=r.ReadInt32();
            points=Vectors(r,count);normals=Vectors(r,count);
            var uv=new Vector2[count];
            for(int i=0;i<count;i++)uv[i]=new Vector2(r.ReadSingle(),1-r.ReadSingle());
            var tri=new int[indices];
            for(int i=0;i<indices;i+=3){
                tri[i]=r.ReadUInt16();tri[i+2]=r.ReadUInt16();tri[i+1]=r.ReadUInt16();
            }
            mesh=new Mesh{vertices=points,normals=normals,uv=uv,triangles=tri};
            origin=Vector(r);track=r.ReadInt32();
            if(track==0)return;
            if(track==4){
                mesh.MarkDynamic();motion=new V[6][];bends=new V[6][];
                work=new V[count];lighting=new V[count];
                for(int j=0;j<6;j++){motion[j]=Vectors(r,count);bends[j]=Vectors(r,count);}
            }
            samples=new float[(Frames+1)*(track==4?6:track==2?4:3)];
            for(int i=0;i<samples.Length;i++)samples[i]=r.ReadSingle();
        }
        float Sample(int i,int stride,float t){return Mathf.Lerp(samples[i],samples[i+stride],t);}
        Quaternion Rotation(int i){return new Quaternion(samples[i],-samples[i+1],-samples[i+2],samples[i+3]);}
        public void Pose(Transform part,int frame,float t){
            if(track==2){part.localRotation=Quaternion.Slerp(Rotation(frame*4),Rotation(frame*4+4),t);return;}
            if(track==1||track==3){
                int f=frame*3;
                V value=new V(Sample(f,3,t),Sample(f+1,3,t),Sample(f+2,3,t));
                if(track==3)part.localScale=value;
                else part.localPosition=new V(-value.x,value.y,value.z);
            }
        }
        public void Wave(int frame,float t){
            if(track!=4)return;
            points.CopyTo(work,0);normals.CopyTo(lighting,0);
            for(int j=0;j<6;j++){
                float weight=Sample(frame*6+j,6,t);
                if(weight==0)continue;
                for(int i=0;i<points.Length;i++){
                    work[i]+=motion[j][i]*weight;lighting[i]+=bends[j][i]*weight;
                }
            }
            mesh.vertices=work;mesh.normals=lighting;
        }
    }
    void LoadHarbour(){
        if(portSkin!=null)return;
        var asset=Resources.Load<TextAsset>("Harbour");
        byte[] bytes=asset!=null?asset.bytes:File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"Harbour.bytes"));
        using(var r=new BinaryReader(new MemoryStream(bytes))){
            var skin=new Texture2D(2,2,TextureFormat.RGBA32,true);
            skin.LoadImage(r.ReadBytes(r.ReadInt32()),true);
            skin.filterMode=FilterMode.Trilinear;skin.anisoLevel=4;
            portSkin=new Material(Resources.Load<Shader>("Uniform")){mainTexture=skin};
            int count=r.ReadInt32();
            var all=new List<CombineInstance>();
            var fixedParts=new List<CombineInstance>();
            for(int i=0;i<count;i++){
                var part=new PortPart(r);
                var item=new CombineInstance{mesh=part.mesh,transform=Matrix4x4.Translate(part.origin)};
                all.Add(item);
                if(part.track==0)fixedParts.Add(item);else portParts.Add(part);
            }
            portPreview=new Mesh();portPreview.CombineMeshes(all.ToArray());
            portBase=new Mesh();portBase.CombineMeshes(fixedParts.ToArray());
            foreach(var item in fixedParts)Destroy(item.mesh);
        }
    }
    Mesh portBase;
    const float PortScale=.29f;
    void OrientHarbour(Transform root,int x,int y){
        int direction=Mathf.Max(0,Settlement.PortFacing(x,y));
        root.localRotation=Quaternion.Euler(0,90*direction,0);
        // Drawn 1.75 times the size of the file, so its houses stand as tall as a cottage beside the
        // people; the quay's front edge (z = -2 in the file) meets the water three cells out.
        root.localPosition=new V(x,.06f,-y)+root.localRotation*V.forward*(2.5f+2*PortScale);
        root.localScale=V.one*PortScale;
    }
    readonly List<Transform> ports=new List<Transform>();
    GameObject PlaceHarbour(int x,int y){
        LoadHarbour();
        var root=Attach(transform,"Порт",portBase,portSkin).transform;
        OrientHarbour(root,x,y);
        foreach(var part in portParts){
            var child=Attach(root,"Harbour_Loop",part.mesh,portSkin).transform;
            child.localPosition=part.origin;
        }
        ports.Add(root);return root.gameObject;
    }
    void AnimateHarbour(){
        if(ports.Count==0)return;
        float time=Mathf.Repeat(Time.time,8)*24;
        int frame=(int)time;float t=time-frame;
        for(int i=0;i<portParts.Count;i++){
            var part=portParts[i];part.Wave(frame,t);
            foreach(var root in ports)part.Pose(root.GetChild(i),frame,t);
        }
    }
    void ReleaseHarbour(){
        if(portSkin==null)return;
        Destroy(portSkin.mainTexture);Destroy(portSkin);Destroy(portPreview);Destroy(portBase);
        foreach(var part in portParts)Destroy(part.mesh);
        portParts.Clear();ports.Clear();
    }
 }
}
