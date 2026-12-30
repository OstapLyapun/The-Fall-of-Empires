using UnityEngine;
using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;
namespace FoE {
    [Serializable] public class Scenario {
        public Layout map;
        [Serializable] public class Start {public int[] center,spawn;}
        [Serializable] public class Layout {public int width,height,cellMeters; public int[] riverXInclusive,fordYInclusive;public Start[] starts;}
        public static Layout Load(){
            // JsonUtility cannot read arrays of arrays. Flatten only the two ford ranges.
            string data=Resources.Load<TextAsset>("tin-ford").text;
            data=Regex.Replace(data,@"(""fordYInclusive""\s*:\s*)\[\s*\[([^\]]+)\]\s*,\s*\[([^\]]+)\]\s*\]","$1[$2,$3]");
            var m=JsonUtility.FromJson<Scenario>(data).map;
            if(m.cellMeters!=2||m.fordYInclusive.Length!=4)throw new Exception("Unsupported map");
            return m;
        }
    }
    public sealed class TinFord : MonoBehaviour {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot(){new GameObject("Settlement").AddComponent<VillageScene>();}
        Camera eye;
        Material ink;
        PaintedMesh land,troops;
        Valley v;
        Vector3 focus=new Vector3(86,0,-96);
        float zoom=48,yaw,elapsed;
        const float Interval=.2f;
        bool drag,add,journal;
        Session game;
        void FileAction(bool save){
            try{
                if(save){game.Save(Session.Slot);message="Партію збережено";}
                else{
                    bool backup;var restored=game.Load(Session.Slot,out backup);
                    game=restored;v=game.World;count=v.Units.Length;elapsed=game.Blend*Interval;
                    drag=false;land.Ground(v,camps);DrawArmy();
                    message=backup?"Відновлено резервну копію":"Партію завантажено";
                }
            }catch(Exception ex){Debug.LogWarning(ex.Message);message=save?"Не вдалося зберегти":"Немає справної копії";}
        }
        Vector2 anchor;
        HashSet<KeyCode> down=new HashSet<KeyCode>();
        string message="Виділіть бійців і вкажіть ціль правою кнопкою.";
        int[][] camps;
        int count=100;
        GUIStyle title,text;
        void Awake(){
            foreach(Camera c in Camera.allCameras)c.enabled=false;
            eye=new GameObject("Strategic camera").AddComponent<Camera>();
            eye.transform.SetParent(transform);eye.orthographic=true;eye.clearFlags=CameraClearFlags.SolidColor;
            eye.backgroundColor=new Color32(31,43,48,255);eye.nearClipPlane=.1f;eye.farClipPlane=800;
            ink=new Material(Resources.Load<Shader>("ValleyPaint"));
            land=new PaintedMesh(transform,ink,"River valley",false);
            troops=new PaintedMesh(transform,ink,"Army",true);
            ResetMap(count);
        }
        void ResetMap(int n){
            count=n;var m=Scenario.Load();var r=m.riverXInclusive;
            v=new Valley(m.width,m.height,r[0],r[1],m.fordYInclusive,n);
            camps=new[]{m.starts[0].center,m.starts[1].center};
            TerrainPlan.Create(v,camps);
            var spawn=m.starts[0].spawn;v.Spawn(spawn[0],spawn[1]);land.Ground(v,camps);
            game=new Session(v);elapsed=0;drag=false;message="ПКМ на іншому березі — рух через брід.";DrawArmy();PositionEye();
        }
        void OnDestroy(){
            if(land!=null)Destroy(land.mesh);if(troops!=null)Destroy(troops.mesh);if(ink!=null)Destroy(ink);
        }
        Vector3 World(int p){return new Vector3(2*(p%v.W)+1,0,-2*(p/v.W)-1);}
        Vector2 Project(int u){
            var a=eye.WorldToScreenPoint(Vector3.Lerp(World(v.Previous[u]),World(v.Units[u]),elapsed/Interval)+Vector3.up);
            return new Vector2(a.x,Screen.height-a.y);
        }
        void PositionEye(){
            focus.x=Mathf.Clamp(focus.x,0,2*v.W);focus.z=Mathf.Clamp(focus.z,-2*v.H,0);
            eye.orthographicSize=zoom;eye.transform.rotation=Quaternion.Euler(53,yaw,0);
            eye.transform.position=focus-eye.transform.forward*350;
        }
        int Held(KeyCode k){return down.Contains(k)?1:0;}
        void OnApplicationFocus(bool has){if(!has){down.Clear();drag=false;}}
        void Update(){
            float dt=Mathf.Min(.15f,Time.unscaledDeltaTime);
            yaw+=dt*75*(Held(KeyCode.E)-Held(KeyCode.Q));
            focus+=Quaternion.Euler(0,yaw,0)*new Vector3(Held(KeyCode.D)-Held(KeyCode.A),0,Held(KeyCode.W)-Held(KeyCode.S))*zoom*dt*1.35f;
            PositionEye();
            if(!game.Paused){
                int oldStep=v.Steps;game.Advance(dt);elapsed=game.Blend*Interval;
                
                if(v.Moving>0||oldStep!=v.Steps)DrawArmy();
            }
        }
        void DrawArmy(){
            foreach(var order in v.Orders){
                foreach(int p in order.Slots){var a=World(p);troops.Tile(a.x,a.z,.58f,.58f,.06f,0xfce6a3);}
                var t=World(order.Target);troops.Banner(t.x,t.z,4,0xffc048);
            }
            for(int i=0;i<v.Units.Length;i++){
                var a=Vector3.Lerp(World(v.Previous[i]),World(v.Units[i]),elapsed/Interval);
                troops.Man(a.x,a.z,v.Selected[i],v.Previous[i]!=v.Units[i],i+elapsed*25,count<300);
            }
            troops.Upload();
        }
        int Selected(){int n=0;foreach(bool b in v.Selected)if(b)n++;return n;}
        Rect Box(Vector2 b){return Rect.MinMaxRect(Mathf.Min(anchor.x,b.x),Mathf.Min(anchor.y,b.y),Mathf.Max(anchor.x,b.x),Mathf.Max(anchor.y,b.y));}
        void Select(Vector2 b){
            var box=Box(b);bool click=(anchor-b).magnitude<6;int nearest=-1;float best=24;
            for(int i=0;i<count;i++){
                var a=Project(i);if(!add)v.Selected[i]=false;
                if(click){float d=(a-b).magnitude;if(d<best){nearest=i;best=d;}}
                else if(box.Contains(a))v.Selected[i]=true;
            }
            if(nearest>=0)v.Selected[nearest]=true;
            DrawArmy();
        }
        void Toggle(int k){
            if(!game.Toggle(k)){message="Переправа зайнята. Спочатку виведіть загін.";return;}
            land.Ground(v,camps);
            message=v.Closed[k]?"Переправу перекрито. Загін шукатиме обхід.":"Переправу відкрито.";
        }
        void Command(Vector2 mouse){
            Ray ray=eye.ScreenPointToRay(new Vector3(mouse.x,Screen.height-mouse.y,0));
            float distance;if(!new Plane(Vector3.up,0).Raycast(ray,out distance))return;
            var a=ray.GetPoint(distance);int n=Selected();
            message=n==0?"Спочатку виберіть загін.":game.Move(Mathf.FloorToInt(a.x/2),Mathf.FloorToInt(-a.z/2),Mathf.CeilToInt(Mathf.Sqrt(n)))?"Наказ прийнято":"Недоступне місце. Оберіть вільну ділянку.";
            DrawArmy();
        }
        void Key(KeyCode k){if(k==KeyCode.F10){VillageScene.ReturnToVillage(this);return;}
            if(k==KeyCode.Space)game.Pause();
            if(k==KeyCode.F5)FileAction(true);
            if(k==KeyCode.F9)FileAction(false);
            if(k==KeyCode.J)journal=!journal;
            if(k==KeyCode.V)game.Speed();
            if(k==KeyCode.Alpha1)Toggle(0);
            if(k==KeyCode.Alpha2)Toggle(1);
            if(k==KeyCode.X){game.Stop();DrawArmy();}
            if(k==KeyCode.F){for(int i=0;i<count;i++)v.Selected[i]=true;DrawArmy();}
            if(k==KeyCode.Home){yaw=0;zoom=48;focus=new Vector3(86,0,-96);}
            if(k==KeyCode.R)ResetMap(count);
        }
        void Panel(Rect r,Color c){GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;}
        void OnGUI(){
            if(text==null){
                text=new GUIStyle(GUI.skin.label);text.fontSize=14;text.normal.textColor=Color.white;
                title=new GUIStyle(text);title.fontStyle=FontStyle.Bold;title.fontSize=17;title.normal.textColor=new Color32(242,209,140,255);
            }
            Event e=Event.current;var b=e.mousePosition;float w=Screen.width,h=Screen.height;
            if(e.type==EventType.KeyUp)down.Remove(e.keyCode);
            if(e.type==EventType.KeyDown&&down.Add(e.keyCode))Key(e.keyCode);
            if(e.type==EventType.ScrollWheel){zoom=Mathf.Clamp(zoom*Mathf.Exp(e.delta.y*.05f),10,125);e.Use();}
            if(e.type==EventType.MouseDown&&!(journal&&b.x>w-310*Mathf.Min(1,w/930f)&&b.y<290*Mathf.Min(1,w/930f))&&b.y>48*Mathf.Min(1,w/930f)&&b.y<h-70*Mathf.Min(1,w/930f)){
                if(e.button==0){drag=true;anchor=b;add=e.shift;}
                if(e.button==1)Command(b);
            }
            if(e.type==EventType.MouseUp&&drag&&e.button==0){drag=false;Select(b);}
            if(drag){
                Rect q=Box(b);Panel(q,new Color(.85f,.85f,.4f,.18f));
                Panel(new Rect(q.x,q.y,q.width,1),Color.white);Panel(new Rect(q.x,q.yMax,q.width,1),Color.white);
                Panel(new Rect(q.x,q.y,1,q.height),Color.white);Panel(new Rect(q.xMax,q.y,1,q.height),Color.white);
            }
            float scale=Mathf.Min(1,w/930f);GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));w/=scale;h/=scale;
            Color bg=new Color(.06f,.105f,.13f,.94f);
            Panel(new Rect(0,0,w,48),bg);Panel(new Rect(0,h-70,w,70),bg);
            GUI.Label(new Rect(14,10,245,30),"ОЛОВ’ЯНИЙ БРІД",title);
            GUI.Label(new Rect(201,13,160,28),"Вибрано "+Selected()+" / "+count,text);
            if(GUI.Button(new Rect(w-578,8,151,32),"1  Брід "+(v.Closed[0]?"закритий":"відкритий")))Toggle(0);
            if(GUI.Button(new Rect(w-420,8,163,32),"2  Обхід "+(v.Closed[1]?"закритий":"відкритий")))Toggle(1);
            if(GUI.Button(new Rect(w-250,8,130,32),count==100?"Тест 1 000":"Тест 100"))ResetMap(count==100?1000:100);
            if(GUI.Button(new Rect(w-113,8,99,32),game.Paused?"Далі":"Пауза"))game.Pause();
            GUI.Label(new Rect(16,h-64,w-32,30),v.Stalled?"Шлях перекрито. Відкрийте переправу.":message,title);
            GUI.Label(new Rect(16,h-33,w-24,26),"ЛКМ  вибір    Shift  додати    ПКМ  рух    F  усі    X  стій    WASD  камера    Q/E  поворот    Колесо  масштаб    R  спочатку",text);
            GUI.Label(new Rect(w-385,h-63,380,26),game.Clock+"   F5 зберегти   F9 відновити   J журнал   V ×",text);
            if(journal){
                Panel(new Rect(w-306,55,296,229),bg);
                GUI.Label(new Rect(w-294,63,283,25),"ЖУРНАЛ НАКАЗІВ    /    "+game.Sequence,title);
                int lineY=96;
                foreach(string line in game.Recent){GUI.Label(new Rect(w-294,lineY,282,25),line,text);lineY+=25;}
            }
            GUI.matrix=Matrix4x4.identity;
        }
    }
}



