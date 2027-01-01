using System.Collections.Generic;
using System.IO;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 public sealed partial class VillageScene {
    // Rowing_LOD2.glb. Row_Loop has 72 intervals and repeats its first key at 3 s.
    sealed class RowPart {
        public Mesh mesh;
        public V[] positions;
        public Quaternion[] rotations;
        public bool textured;
        public RowPart(BinaryReader r,int colors){
            int count=r.ReadInt32();
            var points=new List<V>();var normals=new List<V>();
            var uv=new List<Vector2>();var tris=new List<int>();
            for(int i=0;i<count;i++){
                int color=r.ReadInt32(),n=r.ReadInt32(),indices=r.ReadInt32(),start=points.Count;
                textured=color==0;
                for(int j=0;j<n;j++)points.Add(PortPart.Vector(r));
                for(int j=0;j<n;j++)normals.Add(PortPart.Vector(r));
                for(int j=0;j<n;j++)uv.Add(textured?new Vector2(r.ReadSingle(),1-r.ReadSingle()):new Vector2((color+.5f)/colors,.5f));
                for(int j=0;j<indices;j+=3){
                    int a=r.ReadUInt16(),b=r.ReadUInt16(),c=r.ReadUInt16();
                    tris.Add(start+a);tris.Add(start+c);tris.Add(start+b);
                }
            }
            mesh=new Mesh();mesh.SetVertices(points);mesh.SetNormals(normals);mesh.SetUVs(0,uv);mesh.SetTriangles(tris,0);
            positions=new V[r.ReadInt32()];
            for(int i=0;i<positions.Length;i++)positions[i]=PortPart.Vector(r);
            rotations=new Quaternion[r.ReadInt32()];
            for(int i=0;i<rotations.Length;i++)rotations[i]=new Quaternion(r.ReadSingle(),-r.ReadSingle(),-r.ReadSingle(),r.ReadSingle());
        }
        public void Apply(Transform node,float time){
            int f=(int)time;float t=time-f;
            node.localPosition=positions.Length==1?positions[0]:V.Lerp(positions[f],positions[f+1],t);
            node.localRotation=rotations.Length==1?rotations[0]:Quaternion.Slerp(rotations[f],rotations[f+1],t);
        }
    }
    RowPart[] rowParts;
    Material hullSkin,rowerSkin;
    readonly Dictionary<Place,Transform> fishingViews=new Dictionary<Place,Transform>();
    void LoadBoat(){
        if(rowParts!=null)return;
        var asset=Resources.Load<TextAsset>("FishingBoat");
        var data=asset!=null?asset.bytes:File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"FishingBoat.bytes"));
        using(var r=new BinaryReader(new MemoryStream(data))){
            var skin=new Texture2D(2,2,TextureFormat.RGBA32,true);
            skin.LoadImage(r.ReadBytes(r.ReadInt32()),true);
            var shader=Resources.Load<Shader>("Uniform");
            hullSkin=new Material(shader){mainTexture=skin};
            int colors=r.ReadInt32();
            var palette=new Texture2D(colors,1,TextureFormat.RGBA32,false){filterMode=FilterMode.Point};
            for(int i=0;i<colors;i++)palette.SetPixel(i,0,new Color(r.ReadSingle(),r.ReadSingle(),r.ReadSingle()).gamma);
            palette.Apply(false,true);
            rowerSkin=new Material(shader){mainTexture=palette};
            rowParts=new RowPart[r.ReadInt32()];
            for(int i=0;i<rowParts.Length;i++)rowParts[i]=new RowPart(r,colors);
        }
    }
    void ClearBoats(){
        foreach(var root in fishingViews.Values)Destroy(root.gameObject);
        fishingViews.Clear();
    }
    void ReleaseBoats(){
        ClearBoats();
        if(rowParts==null)return;
        foreach(var part in rowParts)Destroy(part.mesh);
        Destroy(hullSkin.mainTexture);Destroy(rowerSkin.mainTexture);
        Destroy(hullSkin);Destroy(rowerSkin);rowParts=null;
    }
    void DrawBoats(float dt){
        if(ports.Count==0)return;
        foreach(var pair in houses){
            var a=pair.Key;
            if(a.Boat==null||a.K!=Settlement.Port)continue;
            var boat=a.Boat;
            bool stopped=s.Winter||a.Harm>0;
            double x,y,angle;
            double fraction=stopped?0:Mathf.Clamp01(clock*10);
            boat.Position(fraction,out x,out y,out angle);
            Transform root;
            if(!fishingViews.TryGetValue(a,out root)){
                LoadBoat();
                root=new GameObject("Рибальський човен").transform;
                root.SetParent(transform,false);root.localScale=V.one*.48f;
                foreach(var part in rowParts)Attach(root,"Row_Loop",part.mesh,part.textured?hullSkin:rowerSkin);
                root.localRotation=Quaternion.Euler(0,(float)angle,0);
                fishingViews.Add(a,root);
            }
            root.localPosition=new V((float)x,.115f,-(float)y);
            if(!s.Paused&&!stopped)root.localRotation=Quaternion.RotateTowards(root.localRotation,Quaternion.Euler(0,(float)angle,0),dt*s.Rate*180);
            float stroke=stopped?0:Mathf.Repeat((float)(boat.Tick+fraction)*2.4f,72);
            for(int i=0;i<rowParts.Length;i++)rowParts[i].Apply(root.GetChild(i),stroke);
        }
    }
 }
}
