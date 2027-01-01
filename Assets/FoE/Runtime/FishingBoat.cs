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
        foreach(var root in frigateViews.Values)Destroy(root.gameObject);
        frigateViews.Clear();
    }
    void ReleaseBoats(){
        ClearBoats();
        if(frigateMesh!=null){Destroy(frigateMesh);Destroy(frigateSkin);frigateMesh=null;}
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
    // The frigate of the ship kit (SourceArt/frigate.py): one mesh with one baked skin, drawn to the
    // size of the map, bow along +X like the fishing boat. It glides after its cell on the map, turns
    // to its heading and rocks on the swell; in the winter ice it stands still.
    Mesh frigateMesh;Material frigateSkin;
    readonly Dictionary<Settlement.Frigate,Transform> frigateViews=new Dictionary<Settlement.Frigate,Transform>();
    readonly List<Settlement.Frigate> sunk=new List<Settlement.Frigate>();
    void DrawFleet(float dt){
        sunk.Clear();
        foreach(var f in frigateViews.Keys)if(!s.Fleet.Contains(f))sunk.Add(f);
        foreach(var f in sunk){Destroy(frigateViews[f].gameObject);frigateViews.Remove(f);}
        foreach(var f in s.Fleet){
            var at=new V((float)f.X,.05f,-(float)f.Y);
            var heading=Quaternion.Euler(0,(float)f.Angle,0);
            Transform root;
            if(!frigateViews.TryGetValue(f,out root)){
                if(frigateMesh==null){
                    frigateSkin=Skin("Frigate");if(frigateSkin==null)return;
                    frigateMesh=new Mesh();LoadTextured(frigateMesh,"Frigate");
                }
                root=new GameObject("Фрегат").transform;root.SetParent(transform,false);
                var sway=new GameObject("Гойдання").transform;sway.SetParent(root,false);
                Attach(sway,"Корпус",frigateMesh,frigateSkin);
                root.localPosition=at;root.localRotation=heading;
                frigateViews.Add(f,root);
            }
            if(!s.Paused){
                root.localPosition=V.Lerp(root.localPosition,at,1-Mathf.Exp(-dt*8));
                root.localRotation=Quaternion.RotateTowards(root.localRotation,heading,dt*s.Rate*90);
            }
            float swell=s.Winter?0:1,t=Time.time+f.GetHashCode()%7;
            root.GetChild(0).localRotation=Quaternion.Euler(1.6f*swell*Mathf.Sin(t*1.1f),0,.8f*swell*Mathf.Sin(t*.7f));
        }
    }
    Vector2 ShipPoint(Settlement.Frigate f,float y){
        Transform root;
        var p=frigateViews.TryGetValue(f,out root)?root.localPosition:new V((float)f.X,0,-(float)f.Y);
        var q=eye.WorldToScreenPoint(transform.TransformPoint(new V(p.x,y,p.z)));
        // Behind the camera: off the screen.
        return q.z<=0?new Vector2(-1e4f,-1e4f):new Vector2(q.x,Screen.height-q.y);
    }
    // Over each frigate its strength, blue and framed in mint while selected; a flash at its side
    // and a splash where the shot lands for a moment after a broadside.
    void FleetBars(){
        foreach(var f in s.Fleet){
            var p=ShipPoint(f,7.4f);
            if(f.Selected){Fill(new Rect(p.x-24,p.y-2,48,11),mint);}
            Fill(new Rect(p.x-22,p.y,44,7),Color.black);
            Fill(new Rect(p.x-21,p.y+1,42f*Mathf.Clamp01((float)f.HP/Settlement.FrigateHP),5),new Color(.21f,.68f,1));
            int since=s.Tick-f.Fired;
            if(since<0||since>8)continue;
            float life=1-since/9f;
            var side=ShipPoint(f,.9f);
            GUI.color=new Color(1,.7f,.2f,life);GUI.DrawTexture(new Rect(side.x-22,side.y-22,44,44),shadow);
            var hit=eye.WorldToScreenPoint(transform.TransformPoint(new V((float)f.AimX,Height((float)f.AimX,(float)f.AimY)+.4f,-(float)f.AimY)));
            GUI.color=new Color(.85f,.82f,.76f,life*.9f);GUI.DrawTexture(new Rect(hit.x-18,Screen.height-hit.y-18,36,36),shadow);
            GUI.color=Color.white;
        }
    }
 }
}
