using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 public sealed partial class VillageScene {
    // A textured model: vertex and index counts, then position, normal and UV per vertex, then indices.
    static void LoadTextured(Mesh mesh,string resource){
        var asset=Resources.Load<TextAsset>(resource);
        // The portable Windows player carries the pickaxe in StreamingAssets.
        var data=asset==null&&resource=="Pickaxe"
            ?File.ReadAllBytes(Path.Combine(Application.streamingAssetsPath,"Pickaxe.bytes")):asset.bytes;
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
        foreach(var u in guards.Keys.Where(a=>!a.Musket||!s.Raiders.Contains(a)&&!s.Employer(a).People.Contains(a)).ToArray()){
            Drop(u,guards[u].root,guards[u].bones,GuardRig.Limbs);guards.Remove(u);poses.Remove(u);
        }
        // The towns' own musketeers wear the enemy colours at home and on the march.
        foreach(var u in s.People.Concat(s.Raiders).Concat(s.Garrisons())){
            if(!u.Musket)continue;
            bool red=s.Raiders.Contains(u);
            V dest=new V((float)u.X,0,-(float)u.Y);dest.y=Height(dest.x,-dest.z);
            GuardView g;
            if(!guards.TryGetValue(u,out g)){
                if(rig==null)rig=new GuardRig();
                g=new GuardView();g.root=new GameObject(red?"Raider":"Guard").transform;
                g.root.SetParent(transform,false);g.root.position=dest;
                g.bones=rig.Spawn(g.root,red||!s.People.Contains(u)?1:0);guards.Add(u,g);
            }
            V delta=dest-g.root.position;delta.y=0;
            bool walk=delta.sqrMagnitude>.0001f;
            if(!s.Paused){
                g.root.position=V.MoveTowards(g.root.position,dest,dt*s.Rate*(red?2.1f:3.4f));
                if(walk)u.Angle=Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg;
                g.phase+=dt*s.Rate*(walk?1.3f:1);
                // Take the firing stance while an enemy is in range, as in the musket skirmish.
                var school=s.SchoolOf(u);
                float shot=Mathf.Clamp01((u.Reload-(Settlement.Pause(school,u)-6))*.33f),reach=(float)Settlement.ArmReach(school,u);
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
        foreach(var u in spears.Keys.Where(a=>!a.Soldier||a.Musket||a.Sword||!s.Raiders.Contains(a)&&!s.Employer(a).People.Contains(a)).ToArray()){
            if(s.Employer(u).People.Contains(u))Destroy(spears[u].root.gameObject);
            else{spearRig.Release(spears[u].bones);Drop(u,spears[u].root,spears[u].bones,SpearRig.Limbs);}
            spears.Remove(u);
        }
    }
    // Draws a spearman with the rigged model; walking uses the stride already travelled.
    void Spear(Villager u,V p,float angle,float stride,bool walking,float dt){
        SpearView v;
        if(!spears.TryGetValue(u,out v)){
            if(spearRig==null)spearRig=new SpearRig();
            v=new SpearView();v.root=new GameObject("Spearman").transform;v.root.SetParent(transform,false);
            v.bones=spearRig.Spawn(v.root,s.People.Contains(u)?0:1);spears.Add(u,v);
        }
        var rivals=s.Raiders.Contains(u)?s.People.Where(e=>e.Soldier):s.Raiders;
        bool foe=!walking&&(u.Reload>0||rivals.Any(e=>(e.X-u.X)*(e.X-u.X)+(e.Y-u.Y)*(e.Y-u.Y)<=4));
        if(!s.Paused){
            v.walk+=stride*.9f;
            v.fight=foe?v.fight+dt*s.Rate:0;
            v.couch=Mathf.MoveTowards(v.couch,foe?1:0,dt*s.Rate*3);
        }
        v.root.position=p;v.root.rotation=Quaternion.Euler(0,foe?(float)u.Angle:angle,0);
        if(walking)spearRig.Animate(v.bones,SpearRig.Walk,v.walk,v.couch,0);
        else if(foe)spearRig.Animate(v.bones,SpearRig.Thrust,v.fight,v.couch,Stab(v.fight));
        else spearRig.Animate(v.bones,SpearRig.Idle,0,v.couch,0);
    }
    sealed class SwordView {
        public Transform root;public Transform[] bones;public float walk,fight,raise;
    }
    readonly Dictionary<Villager,SwordView> swords=new Dictionary<Villager,SwordView>();
    SwordRig swordRig;
    void DropSwords(){
        foreach(var u in swords.Keys.Where(a=>!a.Soldier||!a.Sword||!s.Raiders.Contains(a)&&!s.Employer(a).People.Contains(a)).ToArray()){
            if(s.Employer(u).People.Contains(u))Destroy(swords[u].root.gameObject);
            else Drop(u,swords[u].root,swords[u].bones,SwordRig.Limbs);
            swords.Remove(u);
        }
    }
    // Draws a swordsman: the walk follows the stride, in a fight he raises the sword and chops.
    void Sword(Villager u,V p,float angle,float stride,bool walking,float dt){
        SwordView v;
        if(!swords.TryGetValue(u,out v)){
            if(swordRig==null)swordRig=new SwordRig();
            v=new SwordView();v.root=new GameObject("Swordsman").transform;v.root.SetParent(transform,false);
            v.bones=swordRig.Spawn(v.root,s.People.Contains(u)?0:1);swords.Add(u,v);
        }
        var rivals=s.Raiders.Contains(u)?s.People.Where(e=>e.Soldier):s.Raiders;
        bool foe=!walking&&(u.Reload>0||rivals.Any(e=>(e.X-u.X)*(e.X-u.X)+(e.Y-u.Y)*(e.Y-u.Y)<=4));
        if(!s.Paused){
            v.walk+=stride*.75f;
            v.fight=foe?v.fight+dt*s.Rate:0;
            v.raise=foe?Chop(v.fight):Mathf.MoveTowards(v.raise,0,dt*s.Rate*3);
        }
        v.root.position=p;v.root.rotation=Quaternion.Euler(0,foe?(float)u.Angle:angle,0);
        swordRig.Animate(v.bones,walking?SwordRig.Walk:SwordRig.Idle,v.walk,v.raise);
    }
    // A blow every 1.8 s, as the swordsman strikes: the sword held forward, raised over the head, brought down.
    static float Chop(float time){
        float p=Mathf.Repeat(time/1.8f,1);
        return p<.5f?Mathf.Lerp(.2f,1,Mathf.SmoothStep(0,1,p/.5f)):p<.62f?Mathf.Lerp(1,.12f,(p-.5f)/.12f):Mathf.Lerp(.12f,.2f,(p-.62f)/.38f);
    }
    // A thrust every 1.2 s: a quick lunge forward, then the spear is drawn back to the ready.
    static float Stab(float time){
        float p=Mathf.Repeat(time/1.2f,1);
        return p<.16f?p*p/(.16f*.16f):p<.66f?Mathf.SmoothStep(0,1,1-(p-.16f)/.5f):0;
    }
    // Workers are the textured peasant with a procedural skeleton: they walk with swinging arms and
    // bending knees and swing the tool overhead; the pickaxe is its own textured model in their
    // hands, the axe and the load are drawn with the other residents.
    sealed class PeasantView {
        public Transform root,pick;public Transform[] bones;public float walk,work;public int tool;
    }
    Mesh pickMesh;Material pickMat;
    Transform Pickaxe(Transform parent){
        if(pickMesh==null){
            pickMesh=new Mesh{name="Pickaxe"};LoadTextured(pickMesh,"Pickaxe");pickMesh.RecalculateTangents();
            // A player built without the Forged shader falls back to the plain textured one.
            var forged=Resources.Load<Shader>("Forged");
            pickMat=new Material(forged!=null?forged:Resources.Load<Shader>("Uniform"));
            if(forged==null)pickMat.SetColor("_Faction",Color.white);
            foreach(var map in new[]{"_MainTex:PickaxeAlbedo","_Surface:PickaxeSurface","_BumpMap:PickaxeNormal"}){
                var tex=Resources.Load<Texture2D>(map.Split(':')[1]);
                  if(tex==null&&map.StartsWith("_MainTex")){
                      string path=Path.Combine(Application.streamingAssetsPath,"PickaxeAlbedo.png");
                      if(File.Exists(path)){
                          tex=new Texture2D(2,2,TextureFormat.RGBA32,true);
                          tex.LoadImage(File.ReadAllBytes(path));
                      }
                  }
                  if(tex==null)continue;
                tex.filterMode=FilterMode.Trilinear;tex.anisoLevel=4;pickMat.SetTexture(map.Split(':')[0],tex);
            }
        }
        var pick=Attach(parent,"Pickaxe",pickMesh,pickMat);pick.gameObject.SetActive(false);return pick.transform;
    }
    readonly Dictionary<Villager,PeasantView> peasants=new Dictionary<Villager,PeasantView>();
    PeasantRig peasantRig;
    void DropPeasants(){
        // The towns' peasants are kept too: rebuilt every frame, they would never start a step or a swing.
        foreach(var u in peasants.Keys.Where(a=>a.Soldier||a.Musket||!s.Employer(a).People.Contains(a)).ToArray()){
            var v=peasants[u];v.pick.gameObject.SetActive(false);
            if(s.Employer(u).People.Contains(u))Destroy(v.root.gameObject);else Drop(u,v.root,v.bones,PeasantRig.Limbs);
            peasants.Remove(u);
        }
    }
    void ClearPeasants(){foreach(var v in peasants.Values)if(v.root!=null)Destroy(v.root.gameObject);peasants.Clear();}
    void Peasant(Villager u,V p,float angle,float cycle,bool walking,float swing,int tool,float dt){
        PeasantView v;
        if(!peasants.TryGetValue(u,out v)){
            if(peasantRig==null)peasantRig=new PeasantRig();
            v=new PeasantView();v.root=new GameObject("Peasant").transform;v.root.SetParent(transform,false);
            v.bones=peasantRig.Spawn(v.root);v.pick=Pickaxe(v.root);peasants.Add(u,v);
        }
        if(!s.Paused){
            v.walk=Mathf.MoveTowards(v.walk,walking?1:0,dt*s.Rate*5);
            v.work=Mathf.MoveTowards(v.work,tool!=0?1:0,dt*s.Rate*4);
        }
        if(!v.root.gameObject.activeSelf)v.root.gameObject.SetActive(true);
        v.root.position=p;v.root.rotation=Quaternion.Euler(0,angle,0);
        if(tool!=0)v.tool=tool;
        peasantRig.Animate(v.bones,v.walk,cycle,v.work,swing,v.tool);
        if(v.tool!=0){V hold,haft,blade;Craft.Hold(p,angle,swing,v.tool,out hold,out haft,out blade);peasantRig.Grip(v.bones,v.root,v.tool,hold,haft,v.work);}
        // The model's haft runs along +Y with the grip 0.195 m above the butt, the pick point along +X.
        v.pick.gameObject.SetActive(tool==2);
        if(tool==2){
            V grip,axis,edge;Craft.Hold(p,angle,swing,tool,out grip,out axis,out edge);
            v.pick.rotation=Quaternion.LookRotation(V.Cross(edge,axis),axis);
            v.pick.position=grip-axis*.195f;
        }
    }
    // A fallen soldier buckles at the knees, topples around his feet with his arms falling open,
    // lies still and sinks into the ground.
    sealed class Corpse {
        public Transform root;public V pos;public Quaternion rot;public float time,pitch,twist,low;
        public Transform[] bones,legs;public int[] limbs;public Quaternion[] rest;
    }
    readonly List<Corpse> fallen=new List<Corpse>();
    const float Fall=.9f,Lie=4.5f,Sink=1.5f;
    void Drop(Villager u,Transform root,Transform[] bones,int[] limbs){
        if(u.HP>0){Destroy(root.gameObject);return;}
        fallen.Add(Slain(root,bones,limbs));
    }
    static Corpse Slain(Transform root,Transform[] bones,int[] limbs){
        var c=new Corpse{root=root,pos=root.localPosition,rot=root.localRotation,
            pitch=Random.value<.7f?-1:1,twist=Random.Range(-25f,25f),bones=bones,limbs=limbs};
        c.rest=new Quaternion[limbs.Length];
        for(int i=0;i<limbs.Length;i++)c.rest[i]=bones[limbs[i]].localRotation;
        c.legs=bones.Where(b=>b.IsChildOf(bones[limbs[0]])||b.IsChildOf(bones[limbs[1]])).ToArray();
        c.low=Lowest(c);
        return c;
    }
    static float Lowest(Corpse c){
        float low=float.MaxValue;
        foreach(var b in c.legs)low=Mathf.Min(low,c.root.InverseTransformPoint(b.position).y);
        return low;
    }
    // Turns a joint about an axis of the body; its children follow.
    static void Turn(Corpse c,int limb,V euler){
        var b=c.bones[c.limbs[limb]];var q=c.root.rotation;
        b.rotation=q*Quaternion.Euler(euler)*Quaternion.Inverse(q)*b.rotation;
    }
    // Bends the knees by amount 0..1 from the pose he died in and returns how far the hips drop.
    static float Crumple(Corpse c,float amount){
        for(int i=0;i<c.limbs.Length;i++)c.bones[c.limbs[i]].localRotation=c.rest[i];
        Turn(c,0,new V(-38*amount,0,0));Turn(c,1,new V(-38*amount,0,0));
        Turn(c,2,new V(75*amount,0,0));Turn(c,3,new V(75*amount,0,0));
        Turn(c,4,new V(22*amount,0,0));
        for(int i=5;i<7;i++){
            float side=Mathf.Sign(c.root.InverseTransformPoint(c.bones[c.limbs[i]].position).x);
            Turn(c,i,new V(0,0,side*55*amount));
        }
        return c.low-Lowest(c);
    }
    static void Topple(Corpse c){
        float buckle=Mathf.SmoothStep(0,1,c.time/.45f),k=Mathf.Clamp01((c.time-.2f)/(Fall-.2f)),angle=88*k*k;
        if(c.time>Fall){float t=c.time-Fall;angle-=9*Mathf.Sin(t*11)*Mathf.Exp(-t*6);}
        float lift=.13f*k-Mathf.Clamp01((c.time-Fall-Lie)/Sink)*.6f;
        c.root.localRotation=c.rot*Quaternion.Euler(0,c.twist*k,0)*Quaternion.Euler(c.pitch*angle,0,0);
        float settle=Crumple(c,buckle*(1-.6f*k))*(1-k);
        c.root.localPosition=c.pos+V.up*(lift-.08f*Mathf.Sin(k*Mathf.PI)+settle);
    }
    void SyncFallen(float dt){
        for(int i=fallen.Count-1;i>=0;i--){
            var c=fallen[i];
            if(!s.Paused)c.time+=dt*s.Rate;
            if(c.time>Fall+Lie+Sink){Destroy(c.root.gameObject);fallen.RemoveAt(i);continue;}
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
            var u=pair.Key;bool red=s.Raiders.Contains(u),foreign=red||!s.People.Contains(u);
            var p=GuardPoint(u,2.2f);
            Fill(new Rect(p.x-15,p.y,30,5),Color.black);
            Fill(new Rect(p.x-14,p.y+1,28f*Mathf.Clamp01((float)u.HP/Mathf.Max(1,u.MaxHP)),3),foreign?new Color(1,.2f,.1f):new Color(.21f,.68f,1));
            if(u.Selected)Fill(new Rect(p.x-14,p.y+6,28*(Mathf.Clamp01(1-u.Reload/(float)s.GunDelay)),3),Color.yellow);
            if(u.Reload>=Settlement.Pause(s.SchoolOf(u),u)-2){
                var m=eye.WorldToScreenPoint(rig.Muzzle(pair.Value.bones));
                GUI.color=new Color(1,.68f,.13f);GUI.DrawTexture(new Rect(m.x-14,Screen.height-m.y-14,28,28),shadow);GUI.color=Color.white;
            }
        }
    }
 }
}
