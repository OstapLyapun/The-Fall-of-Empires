using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 public sealed partial class VillageScene {
    // A textured model: vertex and index counts, then position, normal and UV per vertex, then indices.
    static void LoadTextured(Mesh mesh,string resource){
        var data=Resources.Load<TextAsset>(resource).bytes;
        using(var r=new BinaryReader(new MemoryStream(data))){
            int n=r.ReadInt32(),m=r.ReadInt32();
            var pts=new V[n];var normals=new V[n];var uv=new Vector2[n];var ix=new int[m];
            for(int i=0;i<n;i++){
                pts[i]=new V(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                normals[i]=new V(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle());
            }
            for(int i=0;i<m;i++)ix[i]=r.ReadInt32();
            if(n>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices=pts;mesh.normals=normals;mesh.uv=uv;mesh.triangles=ix;mesh.RecalculateBounds();
        }
    }
    static void LoadBuilding(Mesh mesh,string resource){
        var data=Resources.Load<TextAsset>(resource).bytes;
        int n=data.Length/15;
        var pts=new V[n];var rgb=new Color32[n];var ix=new int[n];
        using(var r=new BinaryReader(new MemoryStream(data)))for(int i=0;i<n;i++){
            pts[i]=new V(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            rgb[i]=new Color32(r.ReadByte(),r.ReadByte(),r.ReadByte(),255);ix[i]=i;
        }
        mesh.vertices=pts;mesh.triangles=ix;mesh.colors32=rgb;mesh.RecalculateNormals();
    }
    sealed class GuardView {
        public Transform root;public Transform[] bones;public float phase,aim;
    }
    readonly Dictionary<Villager,GuardView> guards=new Dictionary<Villager,GuardView>();
    void SyncGuards(float dt){
        foreach(var u in guards.Keys.Where(a=>!s.People.Contains(a)&&!s.Raiders.Contains(a)).ToArray()){
            Drop(u,guards[u].root);guards.Remove(u);poses.Remove(u);
        }
        foreach(var u in s.People.Concat(s.Raiders)){
            if(!u.Musket)continue;
            bool red=s.Raiders.Contains(u);
            V dest=new V((float)u.X,0,-(float)u.Y);dest.y=Height(dest.x,-dest.z);
            GuardView g;
            if(!guards.TryGetValue(u,out g)){
                if(rig==null)rig=new GuardRig();
                g=new GuardView();g.root=new GameObject(red?"Raider":"Guard").transform;
                g.root.SetParent(transform,false);g.root.position=dest;
                g.bones=rig.Spawn(g.root,red?1:0);guards.Add(u,g);
            }
            V delta=dest-g.root.position;delta.y=0;
            bool walk=delta.sqrMagnitude>.0001f;
            if(!s.Paused){
                g.root.position=V.MoveTowards(g.root.position,dest,dt*s.Rate*(red?2.1f:3.4f));
                if(walk)u.Angle=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
                g.phase+=dt*s.Rate*(walk?1.3f:1);
                // Take the firing stance while an enemy is in range, as in the musket skirmish.
                float shot=Mathf.Clamp01((u.Reload-((red?36:s.GunDelay)-6))*.33f),reach=red?64:s.Known(9)?169:100;
                bool foe=!walk&&(red?s.People:s.Raiders).Any(v=>v.Soldier&&(v.X-u.X)*(v.X-u.X)+(v.Y-u.Y)*(v.Y-u.Y)<=reach);
                g.aim=Mathf.MoveTowards(g.aim,walk?0:Mathf.Max(shot,foe?1:0),dt*s.Rate*2.5f);
            }
            g.root.rotation=Quaternion.Euler(0,(float)u.Angle,0);
            if(!red)rig.SetUniform(s.Known(9),s.Known(10));
            rig.Animate(g.bones,walk,g.phase,g.aim);
        }
    }
    sealed class SpearView {
        public Transform root;public Transform[] bones;public float walk,fight,couch;
    }
    readonly Dictionary<Villager,SpearView> spears=new Dictionary<Villager,SpearView>();
    SpearRig spearRig;
    void DropSpears(){
        foreach(var u in spears.Keys.Where(a=>!a.Soldier||a.Musket||!s.People.Contains(a)).ToArray()){
            if(s.People.Contains(u))Destroy(spears[u].root.gameObject);else Drop(u,spears[u].root);
            spears.Remove(u);
        }
    }
    // Draws a spearman with the rigged model; walking uses the stride already travelled.
    void Spear(Villager u,V p,float angle,float stride,bool walking,float dt){
        SpearView v;
        if(!spears.TryGetValue(u,out v)){
            if(spearRig==null)spearRig=new SpearRig();
            v=new SpearView();v.root=new GameObject("Spearman").transform;v.root.SetParent(transform,false);
            v.bones=spearRig.Spawn(v.root);spears.Add(u,v);
        }
        bool foe=!walking&&(u.Reload>0||s.Raiders.Any(e=>(e.X-u.X)*(e.X-u.X)+(e.Y-u.Y)*(e.Y-u.Y)<=4));
        if(!s.Paused){
            v.walk+=stride*.9f;
            v.fight=foe?v.fight+dt*s.Rate:0;
            v.couch=Mathf.MoveTowards(v.couch,foe?1:0,dt*s.Rate*3);
        }
        v.root.position=p;v.root.rotation=Quaternion.Euler(0,foe?(float)u.Angle:angle,0);
        if(walking)spearRig.Animate(v.bones,SpearRig.Walk,v.walk,v.couch);
        else if(foe)spearRig.Animate(v.bones,SpearRig.Thrust,v.fight,v.couch);
        else spearRig.Animate(v.bones,SpearRig.Idle,0,v.couch);
    }
    // Workers are the textured peasant. The model has no skeleton, so it bobs and sways as it walks
    // and leans into each blow at work; the tool and the load are drawn beside it.
    readonly Dictionary<Villager,Transform> peasants=new Dictionary<Villager,Transform>();
    Mesh peasantMesh;Material peasantSkin;
    void DropPeasants(){
        foreach(var u in peasants.Keys.Where(a=>a.Soldier||a.Musket||!s.People.Contains(a)).ToArray()){
            if(s.People.Contains(u))Destroy(peasants[u].gameObject);else Drop(u,peasants[u]);
            peasants.Remove(u);
        }
    }
    void ClearPeasants(){foreach(var t in peasants.Values)if(t!=null)Destroy(t.gameObject);peasants.Clear();}
    void Peasant(Villager u,V p,float angle,float cycle,bool walking,float swing,int tool){
        Transform t;
        if(!peasants.TryGetValue(u,out t)){
            if(peasantMesh==null){
                peasantMesh=new Mesh();LoadTextured(peasantMesh,"Peasant");
                var tex=Resources.Load<Texture2D>("PeasantSkin");tex.filterMode=FilterMode.Bilinear;
                peasantSkin=new Material(Resources.Load<Shader>("Uniform"));peasantSkin.mainTexture=tex;peasantSkin.SetColor("_Faction",Color.white);
            }
            t=Attach(transform,"Peasant",peasantMesh,peasantSkin).transform;peasants.Add(u,t);
        }
        float bob=walking?Mathf.Abs(Mathf.Sin(cycle))*.06f:0,roll=walking?Mathf.Sin(cycle)*4:0;
        float lean=tool!=0?swing*16:walking?5:0;
        t.position=p+V.up*bob;t.rotation=Quaternion.Euler(0,angle,0)*Quaternion.Euler(lean,0,roll);
    }
    // A fallen soldier keeps his last pose, topples around his feet, lies still and sinks into the ground.
    sealed class Corpse {
        public Transform root;public V pos;public Quaternion rot;public float time,pitch,twist;
    }
    readonly List<Corpse> fallen=new List<Corpse>();
    const float Lie=4.5f,Sink=1.5f;
    void Drop(Villager u,Transform root){
        if(u.HP>0){Destroy(root.gameObject);return;}
        fallen.Add(Slain(root));
    }
    static Corpse Slain(Transform root){
        return new Corpse{root=root,pos=root.localPosition,rot=root.localRotation,
            pitch=Random.value<.7f?-1:1,twist=Random.Range(-25f,25f)};
    }
    // Pose of a body that fell time seconds ago; it rests on the ground after 0.75 s.
    static void Topple(Corpse c){
        float k=Mathf.Clamp01(c.time/.75f),angle=88*k*k;
        if(c.time>.75f){float t=c.time-.75f;angle-=9*Mathf.Sin(t*11)*Mathf.Exp(-t*6);}
        float lift=.13f*k-Mathf.Clamp01((c.time-.75f-Lie)/Sink)*.6f;
        c.root.localRotation=c.rot*Quaternion.Euler(0,c.twist*k,0)*Quaternion.Euler(c.pitch*angle,0,0);
        c.root.localPosition=c.pos+V.up*(lift-.08f*Mathf.Sin(k*Mathf.PI));
    }
    void SyncFallen(float dt){
        for(int i=fallen.Count-1;i>=0;i--){
            var c=fallen[i];
            if(!s.Paused)c.time+=dt*s.Rate;
            if(c.time>.75f+Lie+Sink){Destroy(c.root.gameObject);fallen.RemoveAt(i);continue;}
            Topple(c);
        }
    }
    void ClearFallen(){foreach(var c in fallen)Destroy(c.root.gameObject);fallen.Clear();}
    Vector2 GuardPoint(Villager u,float y){
        var p=eye.WorldToScreenPoint(guards[u].root.position+V.up*y);
        return new Vector2(p.x,Screen.height-p.y);
    }
    void GuardBars(){
        foreach(var pair in guards){
            var u=pair.Key;bool red=s.Raiders.Contains(u);
            var p=GuardPoint(u,2.2f);
            Fill(new Rect(p.x-15,p.y,30,5),Color.black);
            Fill(new Rect(p.x-14,p.y+1,28f*Mathf.Clamp01((float)u.HP/Mathf.Max(1,u.MaxHP)),3),red?new Color(1,.2f,.1f):new Color(.21f,.68f,1));
            if(u.Selected)Fill(new Rect(p.x-14,p.y+6,28*(Mathf.Clamp01(1-u.Reload/(float)s.GunDelay)),3),Color.yellow);
            if(u.Reload>=(red?36:s.GunDelay)-2){
                var m=eye.WorldToScreenPoint(rig.Muzzle(pair.Value.bones));
                GUI.color=new Color(1,.68f,.13f);GUI.DrawTexture(new Rect(m.x-14,Screen.height-m.y-14,28,28),shadow);GUI.color=Color.white;
            }
        }
    }
 }
}
