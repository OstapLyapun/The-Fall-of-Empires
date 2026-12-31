using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 public sealed partial class VillageScene {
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
            Destroy(guards[u].root.gameObject);guards.Remove(u);poses.Remove(u);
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
        public Transform root;public Transform[] bones;public float walk,fight;
    }
    readonly Dictionary<Villager,SpearView> spears=new Dictionary<Villager,SpearView>();
    SpearRig spearRig;
    void DropSpears(){
        foreach(var u in spears.Keys.Where(a=>!a.Soldier||a.Musket||!s.People.Contains(a)).ToArray()){
            Destroy(spears[u].root.gameObject);spears.Remove(u);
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
        }
        v.root.position=p;v.root.rotation=Quaternion.Euler(0,foe?(float)u.Angle:angle,0);
        if(walking)spearRig.Animate(v.bones,SpearRig.Walk,v.walk);
        else if(foe)spearRig.Animate(v.bones,SpearRig.Thrust,v.fight);
        else spearRig.Animate(v.bones,SpearRig.Idle,0);
    }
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
