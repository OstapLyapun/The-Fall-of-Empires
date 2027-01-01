using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using V=UnityEngine.Vector3;
namespace FoE {
 public sealed partial class VillageScene {
    sealed class Fighter {
        public Transform body; public Transform[] bones;
        public int team,hp=100,damage;
        public V goal,muzzle;
        public float reload,phase,aim,flash;
        public bool chosen,march;
        public Fighter focus;
        public Corpse fall;
        public V pos {get{return body.position;}}
    }
    readonly List<Fighter> line=new List<Fighter>();
    GuardRig rig;
    bool combat,began,frozen,fire=true,over;
    string outcome;
    float battleZoom=7.2f,battleYaw=-12;
    V pivot=new V(30,0,-57);
    void NewFight(){
        foreach(var f in line)Destroy(f.body.gameObject);line.Clear();
        if(rig==null)rig=new GuardRig();
        began=frozen=over=drag=false;fire=true;outcome="Розставте загін і натисніть «До бою»";
        battleZoom=7.2f;battleYaw=-12;pivot=new V(Settlement.BattleX,0,-Settlement.BattleY);
        for(int side=0;side<2;side++)for(int i=0;i<(side==0?10:8);i++){
            var f=new Fighter{team=side,chosen=side==0,phase=i*.31f,reload=.2f+i*.06f};
            f.body=new GameObject(side==0?"Синій мушкетер":"Червоний мушкетер").transform;
            f.body.SetParent(transform,false);
            f.goal=new V(Settlement.BattleX+(side==0?-1:1)*(5.6f+1.7f*(i%2)),0,-Settlement.BattleY+(i/2-2)*1.52f+side*.76f);
            f.goal.y=Height(f.goal.x,-f.goal.z);f.body.position=f.goal;
            f.body.rotation=Quaternion.Euler(0,side==0?90:-90,0);
            f.bones=rig.Spawn(f.body,side);line.Add(f);
        }
    }
    void FightToggle(){
        combat=!combat;keys.Clear();drag=false;Scenery();
        if(combat)actors.Clear();
        foreach(var g in guards.Values)g.root.gameObject.SetActive(!combat);
        foreach(var v in spears.Values)v.root.gameObject.SetActive(!combat);
        foreach(var v in swords.Values)v.root.gameObject.SetActive(!combat);
        ClearFallen();
        if(combat)NewFight();
        else {foreach(var f in line)Destroy(f.body.gameObject);line.Clear();}
    }
    void Deploy(Vector2 m){
        var target=line.Where(f=>f.hp>0&&f.team==1&&Vector2.Distance(Mark(f),m)<29).OrderBy(f=>Vector2.Distance(Mark(f),m)).FirstOrDefault();
        var group=line.Where(f=>f.team==0&&f.hp>0&&f.chosen).ToList();
        if(group.Count==0){outcome="Виберіть мушкетерів";return;}
        var cell=Cell(m);
        int i=0;
        foreach(var f in group){
            f.focus=target;
            if(target==null){
                f.goal=new V(Mathf.Clamp(cell.x-(i%2)*1.45f,19,41),0,Mathf.Clamp(-cell.y+(i/2-(group.Count-1)/4f)*1.4f,-63,-51));
                f.march=true;i++;
            }else f.march=false;
        }
        if(target!=null){began=true;fire=true;}
        outcome=target!=null?"Зосереджений вогонь":"Маневр строєм";
    }
    void BattleStep(float delta){
        float dt=frozen||over?0:delta;
        battleYaw+=(Held(KeyCode.E)-Held(KeyCode.Q))*delta*70;
        pivot+=Quaternion.Euler(0,battleYaw,0)*new V(Held(KeyCode.D)-Held(KeyCode.A),0,Held(KeyCode.W)-Held(KeyCode.S))*delta*battleZoom;
        pivot.x=Mathf.Clamp(pivot.x,Settlement.BattleX-11,Settlement.BattleX+11);pivot.z=Mathf.Clamp(pivot.z,-Settlement.BattleY-6,-Settlement.BattleY+6);
        eye.orthographicSize=battleZoom;eye.transform.rotation=Quaternion.Euler(32,battleYaw,0);eye.transform.position=pivot-eye.transform.forward*140;
        foreach(var f in line){
            if(f.hp<=0){
                // The fallen stay on the field until the next fight.
                if(f.fall!=null){f.fall.time=Mathf.Min(f.fall.time+dt,3);Topple(f.fall);}
                continue;
            }
            f.reload=Mathf.Max(0,f.reload-dt);f.flash=Mathf.Max(0,f.flash-dt);
            if(f.focus!=null&&f.focus.hp<=0)f.focus=null;
            var foe=f.focus;
            if(foe==null)foreach(var z in line)if(z.team!=f.team&&z.hp>0&&(foe==null||(z.pos-f.pos).sqrMagnitude<(foe.pos-f.pos).sqrMagnitude))foe=z;
            if(foe==null)continue;
            V dir=foe.pos-f.pos;dir.y=0;
            bool pursue=began&&(f.team==1||f.focus!=null);
            float range=f.team==0?9.5f:8.6f;
            V run=f.march?f.goal-f.pos:pursue&&dir.magnitude>range?dir:V.zero;run.y=0;
            bool walk=run.magnitude>.055f;
            if(!walk)f.march=false;
            V face=walk?run:dir;
            if(face.sqrMagnitude>.001f)f.body.rotation=Quaternion.RotateTowards(f.body.rotation,Quaternion.LookRotation(face),dt*420);
            if(walk){
                var p=f.pos+run.normalized*Mathf.Min(run.magnitude,dt*2.1f);p.y=Height(p.x,-p.z);f.body.position=p;
            }
            bool aiming=began&&!walk&&dir.magnitude<=range&&(fire||f.team==1)&&f.reload<.65f;
            f.aim=Mathf.MoveTowards(f.aim,aiming?1:0,dt*2.25f);
            if(dt>0&&aiming&&f.aim>=.99f&&f.reload==0&&V.Dot(dir.normalized,f.body.forward)>.97f){
                foe.damage+=f.team==0?36:34;
                f.flash=.65f;f.reload=f.team==0?3.4f:3.8f;
                f.muzzle=rig.Muzzle(f.bones);
            }
            f.phase+=dt*(walk?1.3f:1);
            rig.Animate(f.bones,walk,f.phase,f.aim);
        }
        foreach(var f in line)if(f.damage>0){
            f.hp-=f.damage;f.damage=0;
            if(f.hp<=0){f.chosen=false;f.fall=Slain(f.body,f.bones,GuardRig.Limbs);}
        }
        bool red=line.Any(f=>f.team==1&&f.hp>0),blue=line.Any(f=>f.team==0&&f.hp>0);
        if(!red||!blue){over=true;outcome=blue?"ПЕРЕМОГА":red?"ПОРАЗКА":"НІЧИЯ";}
    }
    Vector2 Mark(Fighter f){var pt=eye.WorldToScreenPoint(f.pos+V.up);return new Vector2(pt.x,Screen.height-pt.y);}
    void BattleGUI(Event e,Vector2 m,float w,float h){
        if(e.type==EventType.Repaint)Point(!over&&line.Any(f=>f.team==0&&f.hp>0&&f.chosen)&&line.Any(f=>f.hp>0&&f.team==1&&Vector2.Distance(Mark(f),m)<29)?Pointer.Attack:Pointer.Arrow);
        if(e.type==EventType.ScrollWheel){battleZoom=Mathf.Clamp(battleZoom*Mathf.Exp(e.delta.y*.055f),2.4f,13);e.Use();}
        if(e.type==EventType.MouseDown&&m.y>58&&m.y<h-92&&!over){
            if(e.button==1)Deploy(m);
            else if(e.button==0){drag=true;anchor=m;}
        }
        var box=Rect.MinMaxRect(Mathf.Min(m.x,anchor.x),Mathf.Min(m.y,anchor.y),Mathf.Max(m.x,anchor.x),Mathf.Max(m.y,anchor.y));
        if(drag&&e.type==EventType.MouseUp){
            drag=false;
            var near=line.Where(f=>f.hp>0&&f.team==0).OrderBy(f=>Vector2.Distance(m,Mark(f))).FirstOrDefault();
            foreach(var f in line)if(f.hp>0&&f.team==0)f.chosen=(e.shift&&f.chosen)||(box.width+box.height<8?f==near&&Vector2.Distance(m,Mark(f))<32:box.Contains(Mark(f)));
        }
        foreach(var f in line)if(f.hp>0){
            var pt=Mark(f);float top=pt.y-h*.54f/battleZoom;
            Fill(new Rect(pt.x-17,top,34,6),Color.black);
            Fill(new Rect(pt.x-16,top+1,.32f*f.hp,4),f.team==0?new Color(.21f,.68f,1):new Color(1,.31f,.2f));
            if(f.chosen)Fill(new Rect(pt.x-16,top+7,32*(1-f.reload/3.4f),2),new Color(1,.84f,.4f));
            if(f.flash>0){
                var p=eye.WorldToScreenPoint(f.muzzle+V.up*(.65f-f.flash));float r=50-35*f.flash;
                GUI.color=f.flash>.55f?new Color(1,.72f,.17f):new Color(.94f,.9f,.8f,f.flash*1.5f);
                GUI.DrawTexture(new Rect(p.x-r,h-p.y-r,r*2,r*2),shadow);GUI.color=Color.white;
            }
        }
        if(drag)Fill(box,new Color(.8f,.9f,1,.22f));
        var bg=new Color(.055f,.096f,.1f,.96f);
        Fill(new Rect(0,0,w,58),bg);Fill(new Rect(0,h-92,w,92),bg);
        var style=new GUIStyle(GUI.skin.label){fontSize=16,fontStyle=FontStyle.Bold};style.normal.textColor=new Color(1,.84f,.58f);
        GUI.Label(new Rect(16,16,w-200,32),"МУШКЕТЕРИ      /      Ваші   "+line.Count(f=>f.team==0&&f.hp>0)+"      Ворог   "+line.Count(f=>f.team==1&&f.hp>0)+"      Вибрано   "+line.Count(f=>f.chosen),style);
        if(GUI.Button(new Rect(w-174,10,162,36),"F8   До поселення")){FightToggle();return;}
        if(GUI.Button(new Rect(14,h-80,137,33),over?"Знову":!began?"До бою":frozen?"Продовжити":"Пауза"))Ready();
        if(GUI.Button(new Rect(158,h-80,145,33),fire?"Вогонь дозволено":"Вогонь стримано"))fire=!fire;
        if(GUI.Button(new Rect(310,h-80,110,33),"R   Спочатку"))NewFight();
        GUI.Label(new Rect(433,h-76,w-440,30),outcome,style);
        GUI.Label(new Rect(15,h-37,w-20,32),"ЛКМ  вибір      ПКМ  рух / ціль      F  усі      X  стій      Пробіл  бій / пауза      WASD  огляд      Q/E  поворот      Колесо  масштаб");
    }
    void Ready(){if(over)NewFight();else if(!began){began=true;outcome="Утримайте галявину";}else frozen=!frozen;}
 }
}


