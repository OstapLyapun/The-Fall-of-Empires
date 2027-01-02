using UnityEngine;
using System.Linq;
namespace FoE {
 public sealed partial class VillageScene {
    static Color Hex(int v){return new Color32((byte)(v>>16),(byte)(v>>8),(byte)v,255);}
    static readonly Color brass=Hex(0xe4ba70),ivory=Hex(0xffefd2),iron=Hex(0x101d28),muted=Hex(0xc3c8c4),mint=Hex(0x8ee1c5);
    static readonly Color enamel=Hex(0x21394b),edge=Hex(0x84633b),sea=Hex(0x1b6566);
    Texture2D timber,chart,seal;
    GUIStyle lettering;
    float BarH {get{return Mathf.Clamp(Screen.height*.20f,144,196);}}
    string hint;
    static readonly Rect HireBar=new Rect(5,51,422,36);
    readonly int[] workers=new int[6];
    static readonly string[] duties={"I Вільні","Ліс","Камінь","Їжа","Будова","У дорозі"};
    void Gather(){
        if(s.Gather()==0)return;
        rallySite=-1;build=-1;god=-1;armed=null;formation=FormationMode.Off;
        center=new Vector3(s.Sites[0].X,0,-s.Sites[0].Y);
    }
    void FocusWorkers(Settlement.Duty duty){
        if(!s.SelectWorkers(duty)){s.Notice="У цій групі немає робітників";return;}
        rallySite=-1;build=-1;armed=null;formation=FormationMode.Off;
        var u=s.People.First(v=>v.Selected);
        center=new Vector3((float)u.X,0,-(float)u.Y);
    }
    // The mouse pointer: one strip of 32 × 32 pictures in Resources/Cursors, cut once.
    enum Pointer { Arrow, Build, Chop, Dig, Reap, Attack, Flag }
    static readonly Vector2[] hotspots={new Vector2(2,2),new Vector2(4,4),new Vector2(2,10),new Vector2(2,9),new Vector2(4,6),new Vector2(2,2),new Vector2(5,30)};
    Texture2D[] pointers;
    Pointer pointer=(Pointer)(-1);
    void Point(Pointer p){
        if(p==pointer)return;
        if(pointers==null){
            var asset=Resources.Load<TextAsset>("Cursors");if(asset==null)return;
            var strip=new Texture2D(2,2,TextureFormat.RGBA32,false);strip.LoadImage(asset.bytes);
            pointers=new Texture2D[strip.width/32];
            for(int i=0;i<pointers.Length;i++){
                var t=new Texture2D(32,32,TextureFormat.RGBA32,false);
                t.SetPixels(strip.GetPixels(i*32,0,32,32));t.Apply();pointers[i]=t;
            }
            Destroy(strip);
        }
        pointer=p;
        Cursor.SetCursor(pointers[(int)p],hotspots[(int)p],CursorMode.Auto);
    }
    void ReleasePointers(){
        Cursor.SetCursor(null,Vector2.zero,CursorMode.Auto);
        if(pointers!=null)foreach(var t in pointers)Destroy(t);
        pointers=null;pointer=(Pointer)(-1);
    }
    // What a click on the map would do: build, fell, dig, reap, strike, plant a flag or just point.
    Pointer Intent(Vector2 m){
        if(rallySite>=0||formation!=FormationMode.Off)return Pointer.Flag;
        if(build>=0||god>=0)return god==Settlement.SpawnRemove?Pointer.Attack:Pointer.Build;
        if(s.People.Any(u=>u.Selected&&u.Soldier)&&s.Raiders.Any(u=>guards.ContainsKey(u)&&Vector2.Distance(m,GuardPoint(u,1))<22))return Pointer.Attack;
        if(!s.People.Any(u=>u.Selected&&!u.Soldier))return Pointer.Arrow;
        var hit=display.LastOrDefault(a=>a.place!=null&&a.box.Contains(m));
        if(hit==null){var cell=Cell(m);return s.FieldAt(cell.x,cell.y)>=0?Pointer.Reap:Pointer.Arrow;}
        if(hit.place.Foreign!=0)return Pointer.Arrow;
        var p=hit.place;
        if(!p.Ready||p.Harm>0&&Settlement.Breakable(p))return Pointer.Build;
        if(!p.Source&&p.K!=Settlement.Mine)return Pointer.Arrow;
        if(p.K==Settlement.Deer)return s.Hunted(p)?Pointer.Attack:Pointer.Arrow;
        return p.K>=3&&p.K<=5?Pointer.Chop:p.K==7||p.K==8||p.K==Settlement.Fishery?Pointer.Reap:Pointer.Dig;
    }
    // Under the population counter: the four needs that set contentment, each met or not.
    Vector2 needsAt;
    void Wants(Vector2 at){
        var met=s.Wants();int locals=s.People.Count(u=>u.Origin==0),sick=s.Sick;
        string[] detail={s.Food>0?"запас "+s.Food:"їжа скінчилася  −30%",locals<=s.Capacity?locals+" з "+s.Capacity+" місць":"тіснота: "+locals+" на "+s.Capacity+" місць  −25%",
            sick==0?"усі здорові":"хворих: "+sick+"  −10%",s.AtWar?"війна  −10%":!met[3]?"напад ворога  −10%":"мир"};
        var box=new Rect(at.x,at.y,300,34+22*4);
        Frame(box,iron,true);
        Label(new Rect(box.x+10,box.y+6,280,20),"Потреби жителів  •  задоволеність "+s.Mood+"%",14,brass,false,true);
        if(s.Hardship&&s.TaxMood!=0){
            box.height+=22;Frame(box,iron,true);
            Label(new Rect(box.x+10,box.y+6,280,20),"Потреби жителів  •  задоволеність "+s.Mood+"%",14,brass,false,true);
            Label(new Rect(box.x+28,box.y+30+22*4,260,20),"Податки "+Settlement.TaxNames[s.TaxLevel].ToLower()+"  "+(s.TaxMood>0?"+":"")+s.TaxMood+"%",13,s.TaxMood>0?mint:Hex(0xffaa82),false);
        }
        for(int i=0;i<4;i++){
            var row=new Rect(box.x+10,box.y+30+22*i,280,20);
            Fill(new Rect(row.x,row.y+5,10,10),met[i]?mint:Hex(0xe0603f));
            Label(new Rect(row.x+18,row.y,90,20),Settlement.NeedNames[i],14,ivory,false);
            Label(new Rect(row.x+104,row.y,176,20),detail[i],13,met[i]?muted:Hex(0xffaa82),false);
        }
    }
    // Under the treasury: what comes in and goes out every minute, and the tax level.
    Vector2 treasuryAt;
    void Treasury(Vector2 at){
        int taxes=s.Taxes,wages=s.Wages,costs=s.Costs,net=taxes-wages-costs;
        var box=new Rect(at.x,at.y,330,34+22*5);
        Frame(box,iron,true);
        Label(new Rect(box.x+10,box.y+6,310,20),"Скарбниця  •  "+s.Gold+" монет",14,brass,false,true);
        string[] names={"Податки ("+Settlement.TaxNames[s.TaxLevel].ToLower()+")","Платня війську","Утримання будівель","За хвилину"};
        int[] sums={taxes,-wages,-costs,net};
        for(int i=0;i<4;i++){
            var row=new Rect(box.x+10,box.y+30+22*i,310,20);
            Label(new Rect(row.x,row.y,200,20),names[i],14,i==3?brass:ivory,false,i==3);
            Label(new Rect(row.x+210,row.y,90,20),(sums[i]>0?"+":"")+sums[i],14,sums[i]<0?Hex(0xffaa82):sums[i]>0?mint:muted,false,i==3);
        }
        Label(new Rect(box.x+10,box.y+30+22*4,310,20),"Клік або T — змінити податки",12,muted,false);
    }
    void InitHud(){
        timber=new Texture2D(256,128,TextureFormat.RGBA32,false);
        for(int x=0;x<256;x++)for(int y=0;y<128;y++){
            float g=Mathf.PerlinNoise(x*.014f,y*.43f+Mathf.Sin(x*.05f)*.5f);
            float b=.4f+.34f*g+.19f*Mathf.PerlinNoise(x*.22f,y*.27f)+.18f*y/128;
            timber.SetPixel(x,y,new Color(.086f*b,.173f*b,.232f*b));
        }
        timber.Apply();
        // One reusable brass bezel for resources and the selection portrait.
        seal=new Texture2D(96,96,TextureFormat.RGBA32,true);
        for(int y=0;y<96;y++)for(int x=0;x<96;x++){
            float d=Vector2.Distance(new Vector2(x,y),new Vector2(47.5f,47.5f));
            Color rim=Color.Lerp(edge,ivory,(y+95-x)/190f);
            Color c=d>46?iron:d>43?rim:d>41?iron:d>40?brass:Color.Lerp(enamel,iron,d/42);
            c.a=Mathf.Clamp01(48-d);seal.SetPixel(x,y,c);
        }
        seal.Apply(true,true);
    }
    // The minimap of the world in play: river, road and woods, one pixel per cell.
    void Chart(){
        if(chart!=null)Destroy(chart);
        int W=Settlement.W,H=Settlement.H;
        chart=new Texture2D(W,H,TextureFormat.RGBA32,false);chart.filterMode=FilterMode.Point;chart.wrapMode=TextureWrapMode.Clamp;
        for(int x=0;x<W;x++)for(int y=0;y<H;y++){
            Color c=Settlement.Water(x,y)?Hex(0x447f94):Settlement.Landform<0&&System.Math.Abs(Settlement.PY(y)-35)*Settlement.Scale<2?Hex(0xbf985d):Color.Lerp(Hex(0x566033),Hex(0xaaa560),Mathf.PerlinNoise(x*.11f,y*.11f));
            chart.SetPixel(x,H-1-y,c);
        }
        foreach(var a in s.Sites)if(a.K>=3&&a.K<=5)chart.SetPixel(a.X,H-1-a.Y,Hex(0x2d4426));
        chart.Apply();
    }
    void Label(Rect r,string msg,int size,Color c,bool centerText=false,bool bold=false){
        if(lettering==null)lettering=new GUIStyle(GUI.skin.label){padding=new RectOffset(1,1,0,0),clipping=TextClipping.Clip};
        lettering.fontSize=size;lettering.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;
        lettering.alignment=centerText?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
        lettering.wordWrap=true;lettering.normal.textColor=c;GUI.Label(r,msg,lettering);
    }
    void Frame(Rect r,Color inner,bool wood=false){
        Fill(r,Hex(0x090f14));r=Inset(r,1);Fill(r,wood?brass:edge);
        r=Inset(r,1);
        if(wood)GUI.DrawTexture(r,timber);else Fill(r,inner);
        Fill(new Rect(r.x,r.y,r.width,1),new Color(1,.89f,.62f,.22f));
        Fill(new Rect(r.x,r.yMax-2,r.width,2),new Color(0,0,0,.28f));
    }
    static Rect Inset(Rect r,float n){return new Rect(r.x+n,r.y+n,r.width-2*n,r.height-2*n);}
    bool Button(Rect r,string msg,bool active=false){
        bool hover=r.Contains(Event.current.mousePosition);
        Frame(r,active?sea:hover?Hex(0x6b492a):enamel);
        if(active||hover)Fill(new Rect(r.x+3,r.yMax-4,r.width-6,2),active?mint:brass);
        Label(Inset(r,3),msg,r.width<90?12:14,hover?Color.white:ivory,true,true);
        return GUI.Button(r,GUIContent.none,GUIStyle.none);
    }
    void Person(Rect r,int kind){
        GUI.DrawTextureWithTexCoords(r,people,new Rect((kind*543+69)/2172f,1-412/724f,410/2172f,412/724f));
    }
    void SiteIcon(Rect r,int id){
        var a=atlas[id];GUI.DrawTextureWithTexCoords(r,village,new Rect(a.x/1254f,1-a.yMax/1254f,a.width/1254f,a.height/1254f));
    }
    void Line(Vector2 a,Vector2 b,float thickness,Color c){
        var prev=GUI.matrix;Vector2 d=b-a;
        GUIUtility.RotateAroundPivot(Mathf.Atan2(d.y,d.x)*Mathf.Rad2Deg,a);
        Fill(new Rect(a.x,a.y-thickness*.5f,d.magnitude,thickness),c);GUI.matrix=prev;
    }
    bool Enterable(Place a){return s.Exists(a)&&(a.Ready&&(Settlement.Trains(a)||a.K==9||a.K==Settlement.Mine)||Settlement.Demolishable(a));}
    int razing=-1;
    // Panel of the open building: a rounded red board. The upper row of sockets holds what the
    // building makes, as photos of the models like the building card; the lower row is its queue.
    // The column beside them tells about the socket under the pointer, or what is being made.
    Rect Inside(float w,float h,bool draw=false){
        var box=new Rect(Mathf.Round(w/2-220),Mathf.Round(h-BarH-222),440,190);
        if(!draw)return box;
        if(opened>=s.Sites.Count||opened>=0&&!Enterable(s.Sites[opened]))opened=-1;
        if(opened<0||science||council)return box;
        var a=s.Sites[opened];
        foreach(var d in display)if(d.place==a){var b=d.box;Fill(new Rect(b.x,b.y,b.width,2),mint);Fill(new Rect(b.x,b.yMax-2,b.width,2),mint);Fill(new Rect(b.x,b.y,2,b.height),mint);Fill(new Rect(b.xMax-2,b.y,2,b.height),mint);}
        Board(box);
        Engraved(new Rect(box.x+20,box.y+12,240,24),Settlement.Names[a.K],17);
        if(Knob(new Rect(box.xMax-46,box.y+12,28,26),"×"))opened=-1;
        // Demolition asks twice: the first click only arms the button.
        if(Settlement.Demolishable(a)){
            int wood=s.Refund(a,false),stone=s.Refund(a,true);
            bool armed=razing==opened;
            if(Knob(new Rect(box.xMax-218,box.y+12,166,26),armed?"Точно знести?":"Знести  +"+wood+" дер."+(stone>0?" +"+stone+" кам.":""),armed)){
                if(armed){s.Demolish(opened);razing=-1;opened=-1;return box;}
                razing=opened;
            }
        }else razing=-1;
        var text=new Rect(box.x+20,box.y+46,box.width-40,box.height-62);
        if(a.K==Settlement.Port&&a.Ready&&a.Harm==0){Port(box,a);return box;}
        if(a.K==Settlement.Market&&a.Ready&&a.Harm==0){
            // Each good in its own row: sell a lot for coin, or buy one for twice the price.
            for(int g=0;g<Settlement.Goods.Length;g++){
                float ry=box.y+48+g*31;int lot=Settlement.Lots[g];
                Label(new Rect(box.x+22,ry+2,112,24),Settlement.Goods[g],15,ink,false,true);
                if(Knob(new Rect(box.x+140,ry,136,26),"Продати "+lot+"  +"+Settlement.SellPrices[g]))s.Trade(g,true);
                if(Knob(new Rect(box.x+284,ry,136,26),"Купити "+lot+"  −"+Settlement.BuyPrice(g)))s.Trade(g,false);
            }
            return box;
        }
        if(!a.Ready||!Settlement.Trains(a)&&a.K!=9&&a.K!=Settlement.Mine){
            string about=!a.Ready?"Будується: "+(100-100*a.Work/Settlement.BuildWork(a.K))+"%. Знесення поверне все витрачене":
                a.K==1?"Житло на 5 людей":a.K==2?"Склад: сюди носять здобич":a.K==8?"Млин дає їжу з пшеничного поля навколо: виберіть селян і ПКМ по полю, вони розійдуться по ньому жати":a.K==Settlement.Foundry?"Ливарня виплавляє бронзу":a.K==Settlement.Academy?"Академія наук відкриває дерево технологій (5)":a.K==Settlement.Lodge?"Мисливці полюють на оленів у радіусі "+Settlement.LodgeReach+" клітинок: виберіть робітників і ПКМ по оленях":a.K==Settlement.Fishery?"Рибальня дає рибу без кінця: виберіть робітників і ПКМ по ній. Узимку улов менший":a.K==Settlement.Sawmill?"Лісопилка ріже "+Settlement.SawWood+" деревини на "+Settlement.SawPlanks+" дошки за 20 с. Останні "+Settlement.SawReserve+" деревини лишаються на будівництво":"";
            if(a.Ready&&a.Harm>0)about="Пошкоджено на "+(100*a.Harm/Settlement.BuildWork(a.K))+"%. Виберіть робітників і ПКМ по будівлі: ремонт коштує 1 деревину за 10 міцності";
            Label(new Rect(text.x,text.y,text.width,66),about,15,ink,false);
            Label(new Rect(text.x,text.y+72,text.width,44),"Знесена споруда повертає половину деревини й каменю, недобудована — усе",13,faint,false);
            return box;
        }
        if(a.K==Settlement.Mine){
            // Each miner inside digs one ore every DigTime ticks, so the yield grows with the crew.
            int n=s.Miners(opened),left=s.OreLeft(a);float per=n*600f/(s.Known(1)?Settlement.DigTime*5/6:Settlement.DigTime);
            Label(new Rect(text.x,text.y,text.width,26),"Гірників усередині  "+n+" / "+Settlement.MineCrew,16,ink,false,true);
            Label(new Rect(text.x,text.y+28,text.width,24),n>0?"Видобуток  "+per.ToString("0")+" руди за хвилину":"Виберіть людей і клацніть правою кнопкою по копальні",14,faint,false);
            Label(new Rect(text.x,text.y+54,text.width,24),"У покладі лишилося  "+left,14,faint,false);
            if(n>0&&Knob(new Rect(box.xMax-156,box.yMax-50,136,30),"Вивести всіх"))s.Release(opened);
            return box;
        }
        aboutSocket=null;
        if(a.K==9){
            bool spear=s.Known(2),gun=s.Known(7);string gunner=s.UnitName('M');
            if(Socket(0,0,box,SwordPhoto,"Мечник",Settlement.SwordFood+" їжі, "+Settlement.SwordWood+" деревини","Найслабший воїн, зате без досліджень",false,s.UnitShortage('W'))){s.PreferredBarracks=opened;s.Draft();}
            if(Socket(1,0,box,SpearPhoto,"Списник","10 їжі, 4 деревини, 1 бронза",spear?"Міцний у ближньому бою":"Потрібне дослідження: бронзові списи",!spear,s.UnitShortage('S'))){s.PreferredBarracks=opened;s.Recruit();}
            if(Socket(2,0,box,MusketPhoto,gunner,"12 їжі, 5 деревини",gun?"Б’є здалеку":"Потрібне дослідження: порох",!gun,s.UnitShortage('M'))){s.PreferredBarracks=opened;s.Hire();}
            for(int i=0;i<3;i++){
                int photo=i<s.QueueSize&&i<s.TrainingOrder.Length?(s.TrainingOrder[i]=='S'?SpearPhoto:s.TrainingOrder[i]=='W'?SwordPhoto:MusketPhoto):-1;
                Waiting(i,box,photo,i==0&&s.QueueSize>0?s.Training/(float)s.TrainTime:-1,i==2?s.QueueSize-3:0);
            }
            int seconds=Mathf.Max(0,(s.TrainTime+9-s.Training)/10);
            Tell(box,s.QueueSize>0?s.UnitName(s.NextUnit):"Черга порожня",s.QueueSize>0?"Вийде за "+seconds+" с   •   у черзі "+s.QueueSize:"Клацніть на воїна вгорі, щоб найняти",null);
            if(s.QueueSize>0&&Knob(CancelRect(box),"Скасувати"))s.CancelHire();
            Housing(box);
            return box;
        }
        if(Socket(0,0,box,PeasantPhoto,"Селянин",Settlement.PeasantFood+" їжі   •   20 с","Збирає їжу, рубає ліс, добуває камінь і будує",false,s.Food<Settlement.PeasantFood?"Бракує їжі":null))s.Train(opened);
        Hollow(SocketRect(box,1,0));Hollow(SocketRect(box,2,0));
        for(int i=0;i<3;i++)Waiting(i,box,i<a.Queue?PeasantPhoto:-1,i==0&&a.Queue>0?a.Birth/(float)Settlement.PeasantTime:-1,i==2?a.Queue-3:0);
        int left2=Mathf.Max(0,(Settlement.PeasantTime+9-a.Birth)/10);
        Tell(box,a.Queue>0?"Селянин":"Черга порожня",a.Queue>0?"Вийде за "+left2+" с   •   у черзі "+a.Queue+" / "+Settlement.PeasantQueue:"Клацніть на селянина вгорі, щоб навчити",null);
        if(a.Queue>0&&Knob(CancelRect(box),"Скасувати"))s.CancelTrain(opened);
        Housing(box);
        return box;
    }
    // The port: a fishing boat to buy and a frigate to lay down; the slip below.
    void Port(Rect box,Place a){
        aboutSocket=null;
        var boat=a.Boat;
        string boatNote=boat==null?(s.Gold<Settlement.BoatPrice?"Бракує монет":null):null;
        if(Socket(0,0,box,BoatPhoto,"Рибальський човен",boat==null?Settlement.BoatPrice+" монет":"Уже куплено",boat==null?"+"+Settlement.BoatCatch+" їжі за рейс (20 с), з весни до осені":"Вилов: "+(s.Winter?"лід, чекає весни":boat.State)+"   •   доставлено їжі "+(boat.Trips*Settlement.BoatCatch),false,boatNote,boat!=null)&&boat==null)s.BuyBoat(opened);
        bool known=s.Known(Settlement.Shipbuilding);
        string lack=known&&a.Keel==0?s.Shortage(0,Settlement.FrigateWood,0,Settlement.FrigatePlanks,Settlement.FrigateBronze,Settlement.FrigateGold):null;
        if(Socket(1,0,box,FrigatePhoto,"Фрегат",Settlement.FrigatePrice,!known?"Потрібне дослідження: Наука → Порох → Кораблебудування":"Гармати б’ють ворога за "+Settlement.FrigateReach+" клітинок   •   60 с",!known,lack,a.Keel>0)){
            if(!known){science=true;opened=-1;return;}
            if(a.Keel==0)s.BuildFrigate(opened);
        }
        Waiting(0,box,a.Keel>0?FrigatePhoto:-1,a.Keel>0?a.Keel/(float)Settlement.FrigateTime:-1,0);
        Waiting(1,box,boat!=null?BoatPhoto:-1,boat!=null?boat.Tick/(float)Settlement.TripTime:-1,0);
        Waiting(2,box,-1,-1,0);Hollow(SocketRect(box,2,0));
        Tell(box,a.Keel>0?"Фрегат на стапелі":"Флот: "+s.Fleet.Count,a.Keel>0?"Ще "+Mathf.CeilToInt((Settlement.FrigateTime-a.Keel)/10f)+" с. Готовий вийде на воду перед портом":"Дошки дає лісопилка, бронзу ливарня. Фрегат ведуть ПКМ по воді",null);
    }
    // The board's colours, after the red panel with dark sockets.
    static readonly Color rim=Hex(0xae5b57),faceTop=Hex(0xca8b89),faceFoot=Hex(0xae6d5e),hollow=Hex(0x6c4a48),hollowLit=Hex(0x8a625d),
        ink=Hex(0x3a1c19),faint=Hex(0x5c3430),cream=Hex(0xfff3e6),alarm=Hex(0x8e1a10);
    readonly System.Collections.Generic.Dictionary<string,Texture2D> roundels=new System.Collections.Generic.Dictionary<string,Texture2D>();
    // A rounded rectangle of the given size in pixels, shading from one colour at the top to another at the foot.
    Texture2D Roundel(int w,int h,int radius,Color top,Color foot){
        string key=w+"x"+h+"r"+radius+top+foot;
        Texture2D t;if(roundels.TryGetValue(key,out t)&&t!=null)return t;
        t=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
        var px=new Color[w*h];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            float dx=Mathf.Max(0,Mathf.Max(radius-x-.5f,x+.5f-(w-radius))),dy=Mathf.Max(0,Mathf.Max(radius-y-.5f,y+.5f-(h-radius)));
            var c=Color.Lerp(foot,top,h>1?y/(h-1f):1);c.a*=Mathf.Clamp01(radius+.5f-Mathf.Sqrt(dx*dx+dy*dy));px[x+y*w]=c;
        }
        t.SetPixels(px);t.Apply(false);roundels[key]=t;return t;
    }
    void Round(Rect r,int radius,Color top,Color foot){GUI.DrawTexture(r,Roundel(Mathf.Max(1,Mathf.RoundToInt(r.width)),Mathf.Max(1,Mathf.RoundToInt(r.height)),radius,top,foot));}
    void ReleaseRoundels(){foreach(var t in roundels.Values)if(t!=null)Destroy(t);roundels.Clear();}
    void Board(Rect box){
        Round(new Rect(box.x+3,box.y+5,box.width,box.height),12,new Color(0,0,0,.35f),new Color(0,0,0,.35f));
        Round(box,12,rim,rim);
        Round(Inset(box,9),8,faceTop,faceFoot);
        Round(new Rect(box.x+9,box.y+9,box.width-18,2),1,new Color(1,.93f,.9f,.35f),new Color(1,.93f,.9f,.35f));
    }
    // A title cut into the board: cream letters over a dark shadow.
    void Engraved(Rect r,string msg,int size){Label(new Rect(r.x+1,r.y+1,r.width,r.height),msg,size,new Color(.2f,.07f,.06f,.6f),false,true);Label(r,msg,size,cream,false,true);}
    bool Knob(Rect r,string msg,bool active=false){
        bool hover=r.Contains(Event.current.mousePosition);
        Round(r,6,active?Hex(0x8e3b2f):hover?hollowLit:hollow,active?Hex(0x7a2f25):hover?Hex(0x7a5450):Hex(0x5e3e3c));
        Label(Inset(r,2),msg,r.width<90?13:14,cream,true,true);
        return GUI.Button(r,GUIContent.none,GUIStyle.none);
    }
    const float Hole=58,Gap=12;
    Rect SocketRect(Rect box,int column,int row){return new Rect(box.x+22+column*(Hole+Gap),box.y+50+row*(Hole+Gap),Hole,Hole);}
    string aboutSocket,aboutCost,aboutLack;
    void DrawPhoto(Rect r,int photo){
        var strip=Photo();
        if(photo>=0&&strip!=null)GUI.DrawTextureWithTexCoords(r,strip,new Rect(photo/(float)Photos,0,1f/Photos,1));
    }
    // One socket of the upper row: a dark hollow with the photo. Under the pointer it lights up and
    // the column beside tells the name, the cost and what is missing.
    bool Socket(int column,int row,Rect box,int photo,string name,string cost,string about,bool locked,string lack,bool current=false){
        var r=SocketRect(box,column,row);
        bool hover=r.Contains(Event.current.mousePosition);
        if(hover){Round(Inset(r,-2),8,cream,cream);aboutSocket=name;aboutCost=cost+"\n"+about;aboutLack=locked?null:lack;hint=name+"   •   "+cost+(lack!=null&&!locked?"\n"+lack:"");}
        Round(r,6,hover?hollowLit:hollow,hover?Hex(0x7a5450):Hex(0x5e3e3c));
        Round(new Rect(r.x+2,r.y+2,r.width-4,3),1,new Color(0,0,0,.25f),new Color(0,0,0,.25f));
        if(locked)GUI.color=new Color(.5f,.46f,.44f);
        DrawPhoto(Inset(r,3),photo);
        GUI.color=Color.white;
        if(locked)Lock(new Rect(r.xMax-17,r.y+8,13,11));
        if(current)Round(new Rect(r.x+5,r.yMax-6,r.width-10,3),1,mint,mint);
        // What the stores cannot pay for yet shows through, half transparent.
        if(lack!=null&&!locked)Round(r,6,new Color(hollow.r,hollow.g,hollow.b,.6f),new Color(hollow.r,hollow.g,hollow.b,.6f));
        return GUI.Button(r,GUIContent.none,GUIStyle.none)&&(locked||lack==null);
    }
    // A socket of the lower row: what waits in the queue, the first with its progress, the last with how many more.
    void Waiting(int column,Rect box,int photo,float progress,int more){
        var r=SocketRect(box,column,1);
        Hollow(r);
        if(photo<0)return;
        DrawPhoto(Inset(r,5),photo);
        if(progress>=0){
            var bar=new Rect(r.x+5,r.yMax-9,r.width-10,5);
            Round(bar,2,new Color(0,0,0,.55f),new Color(0,0,0,.55f));
            if(progress>0)Round(new Rect(bar.x,bar.y,Mathf.Max(4,bar.width*Mathf.Clamp01(progress)),bar.height),2,mint,Hex(0x5fbf9f));
        }
        if(more>0){var tag=new Rect(r.xMax-26,r.y+4,22,16);Round(tag,5,ink,ink);Label(tag,"+"+more,11,cream,true,true);}
    }
    // An empty socket, a shade darker than one that holds something.
    void Hollow(Rect r){
        Round(r,6,Hex(0x634240),Hex(0x573a38));
        Round(new Rect(r.x+2,r.y+2,r.width-4,3),1,new Color(0,0,0,.25f),new Color(0,0,0,.25f));
    }
    // The column beside the sockets: the socket under the pointer, or else what the building is doing.
    void Tell(Rect box,string title,string line,string warn){
        var c=new Rect(box.x+22+3*(Hole+Gap)+4,box.y+48,box.width-(22+3*(Hole+Gap)+4)-20,0);
        if(aboutSocket!=null){title=aboutSocket;line=aboutCost;warn=aboutLack;}
        Label(new Rect(c.x,c.y-2,c.width,22),title,16,ink,false,true);
        Label(new Rect(c.x,c.y+20,c.width,60),line,13,faint,false);
        if(warn!=null)Label(new Rect(c.x,c.y+78,c.width,20),warn,13,alarm,false,true);
    }
    // Under the column: the room left in the houses, and the cancel button beside it.
    void Housing(Rect box){
        Label(new Rect(box.x+22+3*(Hole+Gap)+4,box.yMax-40,92,28),"Житло  "+s.Waiting+" / "+s.Capacity,13,s.Waiting>=s.Capacity?alarm:faint,false,true);
    }
    Rect CancelRect(Rect box){return new Rect(box.xMax-116,box.yMax-40,96,28);}
    void Lock(Rect lockRect){
        Fill(new Rect(lockRect.x+2,lockRect.y-3,9,7),brass);
        Fill(new Rect(lockRect.x+4,lockRect.y-1,5,5),iron);
        Fill(lockRect,brass);Fill(new Rect(lockRect.x+5,lockRect.y+3,3,5),iron);
    }
    static readonly Color copperTint=new Color(1,.66f,.42f),tinTint=new Color(.78f,.86f,.95f);
    // The mines on the map, the player's and the towns', with the ore under each, what is left and whose it is.
    struct MineSign {public Place mine;public bool copper;public int left;public string owner;}
    System.Collections.Generic.List<MineSign> mineSigns=new System.Collections.Generic.List<MineSign>();int mineFrame=-1;
    System.Collections.Generic.List<MineSign> Mines(){
        // Found once a frame: OnGUI runs several times in one.
        if(mineFrame==Time.frameCount)return mineSigns;
        mineFrame=Time.frameCount;var list=mineSigns;list.Clear();
        foreach(var m in s.Sites){
            bool own=m.K==Settlement.Mine&&s.Exists(m),foreign=m.Foreign==Settlement.Mine+1;
            if(!own&&!foreign)continue;
            var ore=s.Sites.Where(d=>Settlement.Ore(d.K)&&Settlement.Distance(m.X,m.Y,d)<=2).ToList();
            if(ore.Count==0)continue;
            var town=foreign?s.Towns.FirstOrDefault(t=>t.Village!=null&&t.Village.Sites.Any(v=>v.Marker==m)):null;
            list.Add(new MineSign{mine=m,copper=ore.Any(d=>d.K==14),left=ore.Sum(d=>System.Math.Max(0,d.Left)),owner=own?"":town!=null?town.Name:"Чужа"});
        }
        return list;
    }
    // Over every mine in the world: which ore it digs and how much is left; a town's mine names the town.
    void MineSigns(float h){
        foreach(var m in Mines()){
            var a=m.mine;var p=eye.WorldToScreenPoint(new Vector3(a.X,Height(a.X,a.Y)+3.2f,-a.Y));
            if(p.z<=0)continue;
            float top=h-p.y-12;if(top<50||top>h-BarH-40||p.x<0||p.x>Screen.width)continue;
            string text=(m.copper?"Мідь":"Олово")+"  "+(m.left>0?m.left.ToString():"вичерпано")+(m.owner.Length>0?"  ·  "+m.owner:"");
            float width=m.owner.Length>0?158:96;var r=new Rect(p.x-width/2,top,width,22);
            Fill(r,new Color(.04f,.09f,.09f,.9f));Fill(new Rect(r.x,r.y,3,r.height),m.copper?copperTint:tinTint);
            Label(new Rect(r.x+5,r.y+1,r.width-8,20),text,12,m.copper?copperTint:tinTint,true);
        }
    }
    void Insignia(Rect r,int id){
        if(id==0||id==1||id==2||id==5||id==10){SiteIcon(r,id==5||id==10?0:id==2?8:id+1);return;}
        if(id==8){GUI.color=copperTint;SiteIcon(r,6);GUI.color=Color.white;Fill(new Rect(r.x+r.width*.42f,r.y+r.height*.08f,r.width*.08f,r.height*.6f),Hex(0x6b4a2c));return;}
        if(id==9){
            float u=r.width/100;
            Fill(new Rect(r.x+22*u,r.y+30*u,56*u,62*u),Hex(0x6f6660));Fill(new Rect(r.x+28*u,r.y+36*u,44*u,50*u),Hex(0x4a423d));
            Fill(new Rect(r.x+36*u,r.y+58*u,28*u,24*u),Hex(0xf0a040));Fill(new Rect(r.x+42*u,r.y+64*u,16*u,14*u),Hex(0xffe08a));
            Fill(new Rect(r.x+58*u,r.y+6*u,14*u,26*u),Hex(0x5a514b));return;
        }
        if(id==3||id==7){Person(r,id==3?2:3);return;}
        if(id==11){
            // Antlers over a log wall.
            float u=r.width/100;
            for(int j=0;j<3;j++)Fill(new Rect(r.x+20*u,r.y+(56+j*12)*u,60*u,10*u),Hex(j%2==0?0x7a5232:0x5f3f27));
            for(int side=-1;side<=1;side+=2){
                Vector2 b=new Vector2(r.x+(50+side*6)*u,r.y+50*u),t=new Vector2(r.x+(50+side*34)*u,r.y+10*u);
                Line(b,t,5*u,ivory);
                for(int n=1;n<=2;n++){var m=Vector2.Lerp(b,t,n*.33f);Line(m,m+new Vector2(-side*10*u,-14*u),4*u,ivory);}
            }
            return;
        }
        if(id==15){
            float u=r.width/100;
            Fill(new Rect(r.x+8*u,r.y+83*u,84*u,6*u),Hex(0x53acc4));
            Fill(new Rect(r.x+47*u,r.y+9*u,5*u,55*u),brass);
            for(int j=0;j<40;j+=4){
                Fill(new Rect(r.x+(45-j*.7f)*u,r.y+(16+j)*u,(1+j*.7f)*u,5*u),ivory);
                Fill(new Rect(r.x+55*u,r.y+(24+j*.8f)*u,(1+j*.6f)*u,4*u),brass);
            }
            for(int j=0;j<15;j+=4)Fill(new Rect(r.x+(9+j)*u,r.y+(62+j)*u,(82-j*2)*u,5*u),Hex(0xbe7945));
            return;
        }
        if(id==12){
            // A fish over the water.
            float u=r.width/100;
            Fill(new Rect(r.x+8*u,r.y+74*u,84*u,8*u),Hex(0x3f7f95));
            for(int j=0;j<22;j++){float t=j/21f,hh=Mathf.Sin(t*Mathf.PI)*20*u;Fill(new Rect(r.x+(18+j*2.6f)*u,r.y+44*u-hh,3*u,2*hh),Hex(0xb9c4c8));}
            Line(new Vector2(r.x+76*u,r.y+44*u),new Vector2(r.x+92*u,r.y+30*u),5*u,Hex(0x8e9ca2));
            Line(new Vector2(r.x+76*u,r.y+44*u),new Vector2(r.x+92*u,r.y+58*u),5*u,Hex(0x8e9ca2));
            Fill(new Rect(r.x+26*u,r.y+39*u,5*u,5*u),iron);
            return;
        }
        float q=r.width/100;float x=r.x,y=r.y;
        if(id==4){
            for(int i=0;i<2;i++){
                var page=new Rect(x+q*(5+45*i),y+q*19,45*q,65*q);
                Fill(page,Hex(0x9f5033));Fill(Inset(page,q*4),ivory);
                for(int j=0;j<5;j++)Fill(new Rect(page.x+9*q,page.y+(13+j*9)*q,26*q,2*q),Hex(0x875e39));
            }
            Line(new Vector2(x+53*q,y+70*q),new Vector2(x+89*q,y+4*q),5*q,brass);
        }else{
            for(int i=0;i<2;i++){
                Vector2 a=new Vector2(x+q*(13+74*i),y+83*q),b=new Vector2(x+q*(91-82*i),y+12*q);
                Line(a,b,11*q,iron);Line(a,b,6*q,Hex(0xc3ced1));Line(a,Vector2.Lerp(a,b,.39f),12*q,Hex(0xb87236));
                Line(a,Vector2.Lerp(a,b,.15f),16*q,brass);
            }
        }
    }
    void Map(Rect r){
        Frame(r,iron);r=Inset(r,5);GUI.DrawTexture(r,chart);
        float dx=r.width/Settlement.W,dy=r.height/Settlement.H;
        foreach(var a in s.Sites)if(s.Exists(a)&&(a.K<3||a.K==9||a.K>=Settlement.Mine))Fill(new Rect(r.x+a.X*dx-3,r.y+a.Y*dy-3,7,7),Hex(0x65caff));
        foreach(var a in s.Sites)if(Settlement.Ore(a.K)&&a.Left>0)Fill(new Rect(r.x+a.X*dx-2,r.y+a.Y*dy-2,5,5),a.K==14?Hex(0xe08a3c):Hex(0xd6e2ee));
        // Every mine, own or a town's, as a framed square in the colour of its ore.
        foreach(var sign in Mines()){var p=new Rect(r.x+sign.mine.X*dx-4,r.y+sign.mine.Y*dy-4,9,9);Fill(p,iron);Fill(Inset(p,2),sign.copper?copperTint:tinTint);}
        foreach(var t in s.Towns){
            var p=new Rect(r.x+t.X*dx-5,r.y+t.Y*dy-5,11,11);Fill(p,iron);Fill(Inset(p,2),Ink(t));
            if(t.Village!=null)foreach(var u in t.Village.People)if(!u.Soldier&&!u.Inside)
                Fill(new Rect(r.x+(float)u.X*dx-1,r.y+(float)u.Y*dy-1,3,3),Ink(t));
        }
        foreach(var u in s.People)if(u.Soldier)Fill(new Rect(r.x+(float)u.X*dx,r.y+(float)u.Y*dy,4,4),Color.cyan);
        foreach(var u in s.Raiders)Fill(new Rect(r.x+(float)u.X*dx,r.y+(float)u.Y*dy,4,4),Color.red);
        foreach(var f in s.Fleet){var p=new Rect(r.x+(float)f.X*dx-4,r.y+(float)f.Y*dy-3,9,7);Fill(p,iron);Fill(Inset(p,1),f.Selected?mint:Color.white);}
        foreach(var f in s.Corsairs){var p=new Rect(r.x+(float)f.X*dx-4,r.y+(float)f.Y*dy-3,9,7);Fill(p,iron);Fill(Inset(p,1),Hex(0xdd4433));}
        foreach(var a in s.Sites)if(a.K==9&&a.Rally>=0){
            var marker=new Rect(r.x+(a.Rally%Settlement.W)*dx-3,r.y+(a.Rally/Settlement.W)*dy-3,7,7);
            Fill(marker,iron);Fill(Inset(marker,1),mint);
        }
        var p0=new Vector2(r.x+center.x*dx,r.y-center.z*dy);
        var axis=new Vector2(Mathf.Cos(yaw*Mathf.Deg2Rad),Mathf.Sin(yaw*Mathf.Deg2Rad));
        var right=axis*(dx*zoom*eye.aspect);var down=new Vector2(-axis.y,axis.x)*(dy*zoom*1.18f);
        GUI.BeginGroup(r);p0-=r.position;
        for(int j=-1;j<=1;j+=2){Line(p0+j*right-down,p0+j*right+down,1.5f,Color.white);Line(p0+j*down-right,p0+j*down+right,1.5f,Color.white);}
        GUI.EndGroup();
        var e=Event.current;var m=e.mousePosition;
        if(r.Contains(m)&&e.button==0&&(e.type==EventType.MouseDown||e.type==EventType.MouseDrag)){
            center=new Vector3((m.x-r.x)/dx,0,-(m.y-r.y)/dy);drag=false;e.Use();
        }
    }
    static readonly string[] orders={"Житло","Склад","Млин","Списник","Наука","Казарма","Стрілець","Маневри","Копальня","Ливарня","Центр","Хижа","Рибальня","Лісопилка","Ринок","Порт"};
    static readonly string[] tips={"Житло   •   25 деревини   •   +5 місць","Склад   •   35 деревини, 5 каменю","Млин із полем   •   20 деревини   •   потрібне рільництво","Списник   •   10 їжі, 4 деревини, 1 бронза   •   потрібні бронзові списи й казарма","Відкрити дерево технологій","Казарма   •   50 деревини, 10 каменю   •   R  Точка збору","Найм   •   12 їжі, 5 деревини   •   потрібні порох і казарма","Тренувальний напад або перехід до бою",
        "Копальня   •   30 деревини, 10 каменю   •   ставиться на поклад міді чи олова","Ливарня   •   40 деревини, 20 каменю   •   2 міді, 1 олово, 1 деревина → 2 бронзи за 30 с",
        "Центр міста   •   80 деревини, 40 каменю   •   +5 місць   •   селянин кожні 30 с за 10 їжі",
        "Мисливська хижа   •   30 деревини   •   мисливці полюють на оленів у радіусі 14 клітинок",
        "Рибальня   •   30 деревини   •   ставиться на березі, риба не вичерпується, узимку улов удвічі менший",
        "Лісопилка   •   40 деревини, 10 каменю   •   3 деревини → 2 дошки за 20 с, останні 30 деревини не чіпає",
        "Ринок   •   60 деревини, 20 каменю   •   продаж і купівля їжі, деревини, каменю й дощок за гроші",
        "Порт   •   60 деревини, 20 каменю   •   на березі завширшки 9 клітинок, перед відкритою водою"};
    // The next step towards spearmen along the bronze road.
    string SpearRoad(){
        if(!s.Known(12))return "Наука → Гірництво → Лиття бронзи → Бронзові списи";
        if(!s.Known(13))return "Наука → Лиття бронзи → Бронзові списи";
        if(!s.Smelted)return s.Sites.Any(a=>a.K==Settlement.Foundry&&a.Ready)?"Ливарні потрібні 2 міді, 1 олово й 1 деревина":"0   Збудуйте ливарню й виплавте першу бронзу";
        return s.Known(1)?"5   Наука → Бронзові списи":"5   Наука → Знаряддя → Бронзові списи";
    }
    static readonly string[] resourceNames={"Їжа","Деревина","Камінь","Мідь","Олово","Бронза","Жителі","Військо","Гроші","Дошки"};
    // Where each good comes from and what it is for, shown over the top bar.
    static readonly string[] resourceTips={
        "Їжа: ягоди, мисливська хижа (=), рибальня ([), човен у порту, поле біля млина (3). Люди їдять щохвилини",
        "Деревина: робітники рубають ліс (ПКМ по дереву). Потрібна для будівель, найму й досліджень",
        "Камінь: робітники ламають сірі брили (ПКМ по каменю). Для складу, казарми, академії й ринку",
        "Мідь: копальня (9) на покладі міді, помаранчеві точки на мапі. Потрібне гірництво",
        "Олово: копальня (9) на покладі олова, світлі точки на мапі, або обмін із містами",
        "Бронза: ливарня (0) виплавляє 2 бронзи з 2 міді, 1 олова й 1 деревини. Для списників і фрегатів",
        "","Військо: казарма (6). Мечники без досліджень, списники з бронзою, мушкетери з порохом","",
        "Дошки: лісопилка (]) робить 2 дошки з 3 деревини. Для фрегатів і на продаж на ринку"};
    Vector2 resourceAt;int resourceTip;
    static readonly int[] buildOrders={1,2,8,-1,-1,9,-1,-1,Settlement.Mine,Settlement.Foundry,Settlement.Centre,Settlement.Lodge,Settlement.Fishery,Settlement.Sawmill,Settlement.Market,Settlement.Port};
    // The command card changes with the selection: peasants build, soldiers form up and fight,
    // and with nobody chosen it gathers the people and runs the settlement. Buildings and units
    // are shown by photos of their own models, cut from one strip in Resources/Icons.
    sealed class Tile {public string name,key,tip;public int photo=-1,sign=-1;public System.Action act;public bool locked,current,poor;}
    readonly System.Collections.Generic.List<Tile> card=new System.Collections.Generic.List<Tile>();
    const int Photos=19,PeasantPhoto=10,SpearPhoto=11,MusketPhoto=12,AcademyPhoto=9,SwordPhoto=16,BoatPhoto=17,FrigatePhoto=18;
    static readonly int[] orderPhotos={0,1,2,SpearPhoto,AcademyPhoto,3,MusketPhoto,-1,4,5,6,7,8,13,14,15};
    Texture2D photos;bool photosTried;
    Texture2D Photo(){
        if(!photosTried){
            photosTried=true;var asset=Resources.Load<TextAsset>("Icons");
            if(asset!=null){photos=new Texture2D(2,2,TextureFormat.RGBA32,false);photos.LoadImage(asset.bytes);photos.wrapMode=TextureWrapMode.Clamp;}
        }
        return photos;
    }
    void ReleasePhotos(){if(photos!=null)Destroy(photos);photos=null;photosTried=false;}
    static string OrderKey(int i){return i==10?"-":i==11?"=":i==12?"[":i==13?"]":i==15?"B":i==14?"'":""+(i+1)%10;}
    bool Locked(int i){return i==2&&!s.Known(0)||i==3&&(!s.Known(2)||!s.HasBarracks)||i==6&&(!s.Known(7)||!s.HasBarracks)||i==8&&!s.Known(12)||i==9&&!s.Known(13);}
    string OrderTip(int i){
        if(i==3){
            if(!s.Known(2))return SpearRoad();
            if(!s.HasBarracks)return "6   Збудуйте казарму для найму списників";
            if(s.Bronze<1)return "Немає бронзи   •   "+(s.Sites.Any(a=>a.K==Settlement.Foundry&&a.Ready)?"ливарні потрібні мідь, олово й деревина":"збудуйте ливарню (0)");
        }
        if(i==4&&!s.Learned)return "Академія наук   •   120 деревини, 60 каменю   •   відкриває науку";
        if(i==8&&!s.Known(12))return "5   Наука → Гірництво";
        if(i==9&&!s.Known(13))return s.Known(12)?"5   Наука → Лиття бронзи":"5   Наука → Гірництво → Лиття бронзи";
        return tips[i];
    }
    Tile Order(int i){
        int n=i;
        // A building the stores cannot pay for yet: its name turns red and the tip says what is missing.
        int k=i==4&&!s.Learned?Settlement.Academy:buildOrders[i];
        string lack=Locked(i)?null:k>=0?s.BuildShortage(k):i==3?s.UnitShortage('S'):i==6?s.UnitShortage('M'):null;
        return new Tile{name=i==7&&s.Raiders.Count>0?"До бою":i==6?(s.Known(9)?"Стрілець":"Мушкетер"):i==4?(s.Learned?"Наука":"Академія"):orders[i],
            key=OrderKey(i),tip=OrderTip(i)+(lack!=null?"\n"+lack:""),photo=orderPhotos[i],sign=i,locked=Locked(i),poor=lack!=null,act=()=>Act(n),
            current=build>=0&&buildOrders[i]==build||i==4&&(science||build==Settlement.Academy)};
    }
    Tile Command(string name,string key,string tip,int photo,int sign,System.Action act,bool current=false){
        return new Tile{name=name,key=key,tip=tip,photo=photo,sign=sign,act=act,current=current};
    }
    // The title of the card and its tiles for what is selected now.
    string Deal(){
        card.Clear();
        bool army=s.People.Any(u=>u.Selected&&u.Soldier),hands=s.People.Any(u=>u.Selected&&!u.Soldier);
        if(army){
            card.Add(Command("Лінія","L","Шикування в лінію   •   ЛКМ на місце",-1,100,()=>ChooseFormation(FormationMode.Line),formation==FormationMode.Line));
            card.Add(Command("Колона","C","Шикування колоною по двоє   •   ЛКМ на місце",-1,101,()=>ChooseFormation(FormationMode.Column),formation==FormationMode.Column));
            card.Add(Order(7));
            card.Add(Command("Збір","R","Точка збору казарми: сюди виходять новобранці",-1,102,NextBarracks,rallySite>=0));
            card.Add(Order(3));card.Add(Order(6));
            card.Add(Command("Стій","X","Зупинити вибраних",-1,103,()=>s.Stop()));
            card.Add(Command("Розпустити","Del","Розпустити вибраних воїнів",-1,104,()=>s.Dismiss()));
            return hands?"Загін":"Військо";
        }
        if(hands){
            // A building still waiting for its science is not shown at all.
            foreach(int i in new[]{0,1,2,5,8,9,10,11,12,13,14,15})if(!Locked(i))card.Add(Order(i));
            card.Add(Order(4));
            return "Будівництво";
        }
        if(s.Fleet.Any(f=>f.Selected)){
            card.Add(Command("Стій","X","Зупинити вибрані фрегати",-1,103,()=>s.Stop()));
            return "Флот";
        }
        card.Add(Command("Робітники","F","Вибрати всіх робітників",PeasantPhoto,-1,()=>s.All()));
        card.Add(Command("Вільні","I","Знайти робітників без роботи",PeasantPhoto,105,()=>FocusWorkers(Settlement.Duty.Idle)));
        card.Add(Command("Скликати","U","Скликати всіх вільних мирних до табору   •   вони одразу вибрані для нового наказу",PeasantPhoto,-1,Gather));
        card.Add(Command("Військо","G","Вибрати всіх воїнів",SpearPhoto,-1,()=>s.Muster()));
        card.Add(Order(4));
        card.Add(Order(3));card.Add(Order(6));card.Add(Order(7));
        card.Add(Command("Темп "+s.Rate+"×","V","Швидкість гри: 1×, 2×, 4×",-1,106,()=>Key(KeyCode.V),s.Rate>1));
        return "Поселення";
    }
    void Card(float w,float y,float gw,float bh){
        string title=Deal();
        var head=new Rect(w-gw+3,y+4,gw-8,18);
        Label(head,title.ToUpper(),12,brass,false,true);
        Fill(new Rect(head.x,head.yMax,head.width,1),edge);
        int columns=Mathf.Max(4,(card.Count+1)/2);
        float cw=(gw-10)/columns,ch=(bh-30)/2;
        for(int i=0;i<card.Count;i++){
            var t=card[i];
            var r=new Rect(w-gw+3+i%columns*cw,y+25+i/columns*ch,cw-3,ch-3);
            bool hover=r.Contains(Event.current.mousePosition);
            if(hover)hint=t.tip;
            Frame(r,t.current?sea:hover?Hex(0x694a30):t.locked?iron:enamel);
            if(t.current)Fill(new Rect(r.x+3,r.yMax-4,r.width-6,2),mint);
            float side=Mathf.Min(r.width-8,r.height-22);
            var pic=new Rect(r.center.x-side*.5f,r.y+2,side,side);
            if(t.locked)GUI.color=new Color(.55f,.52f,.48f);
            var strip=Photo();
            if(t.photo>=0&&strip!=null)GUI.DrawTextureWithTexCoords(pic,strip,new Rect(t.photo/(float)Photos,0,1f/Photos,1));
            else if(t.sign>=100)Sign(Inset(pic,side*.14f),t.sign);
            else if(t.sign>=0)Insignia(Inset(pic,side*.06f),t.sign);
            GUI.color=Color.white;
            var badge=new Rect(r.x+3,r.y+3,t.key.Length>1?27:17,17);
            Fill(badge,iron);Label(badge,t.key,12,brass,true,true);
            Label(new Rect(r.x+2,r.yMax-20,r.width-4,18),t.name,cw<95?11:13,t.locked?muted:t.poor?Hex(0xffaa82):ivory,true,true);
            if(t.locked)Lock(new Rect(r.xMax-19,r.y+7,13,11));
            // What the stores cannot pay for yet shows through, half transparent.
            if(t.poor)Fill(r,new Color(iron.r,iron.g,iron.b,.55f));
            if(GUI.Button(r,GUIContent.none,GUIStyle.none))t.act();
        }
    }
    // Drawn signs for commands that have no model: ranks, a flag, stop, dismissal, idleness and tempo.
    void Sign(Rect r,int id){
        float u=r.width/100;
        if(id==100||id==101){
            for(int j=0;j<(id==100?2:5);j++)for(int i=0;i<(id==100?5:2);i++){
                float cx=id==100?14+i*18:38+i*24,cy=id==100?36+j*26:8+j*20;
                Fill(new Rect(r.x+cx*u,r.y+cy*u,13*u,13*u),iron);Fill(new Rect(r.x+(cx+2)*u,r.y+(cy+2)*u,9*u,9*u),j==0?brass:ivory);
            }
        }else if(id==102){
            Fill(new Rect(r.x+26*u,r.y+6*u,7*u,90*u),iron);Fill(new Rect(r.x+28*u,r.y+8*u,3*u,86*u),ivory);
            for(int j=0;j<10;j++)Fill(new Rect(r.x+31*u,r.y+(8+j*4)*u,(50-4*j)*u,4*u),mint);
        }else if(id==103){
            Fill(new Rect(r.x+14*u,r.y+14*u,72*u,72*u),iron);Fill(new Rect(r.x+20*u,r.y+20*u,60*u,60*u),Hex(0xc0553c));
            Fill(new Rect(r.x+32*u,r.y+32*u,36*u,36*u),ivory);
        }else if(id==104){
            Line(new Vector2(r.x+14*u,r.y+14*u),new Vector2(r.x+86*u,r.y+86*u),12*u,Hex(0xc0553c));
            Line(new Vector2(r.x+86*u,r.y+14*u),new Vector2(r.x+14*u,r.y+86*u),12*u,Hex(0xc0553c));
        }else if(id==105){
            var strip=Photo();
            if(strip!=null){GUI.color=new Color(.7f,.7f,.7f);GUI.DrawTextureWithTexCoords(r,strip,new Rect(PeasantPhoto/(float)Photos,0,1f/Photos,1));GUI.color=Color.white;}
            Label(new Rect(r.x+52*u,r.y,48*u,40*u),"z z",Mathf.Max(10,(int)(22*u)),brass,true,true);
        }else{
            for(int k=0;k<2;k++)for(int j=0;j<24;j++){
                float t=j/23f,hh=(1-t)*30*u;
                Fill(new Rect(r.x+(12+k*40+t*36)*u,r.y+50*u-hh,2*u,2*hh),k<s.Rate/2+1?brass:edge);
            }
        }
    }
    void Hud(float w,float h){
        float bh=BarH,y=h-bh,mw=bh*1.26f,gw=Mathf.Min(w*.41f,bh*3.4f),x=mw+10,sw=w-gw-x-6;
        Frame(new Rect(0,0,w,48),iron,true);
        bool compact=w<1160;
        float buttons=compact?230:342,clockWidth=compact?112:160,quality=w>=1460?126:0;
        // A new game adds the treasury to the bar.
        int cells=s.Hardship?10:8;
        float step=(w-buttons-clockWidth-quality-14)/cells;
        for(int i=0;i<cells;i++){
            float a=7+step*i;
            bool showIcon=step>=91;
            if(showIcon){
                var icon=new Rect(a,6,35,35);GUI.DrawTexture(icon,seal);icon=Inset(icon,4);
                if(i<3)SiteIcon(icon,i==0?7:i==1?4:6);
                else if(i<6){GUI.color=i==3?copperTint:i==4?tinTint:brass;SiteIcon(icon,6);GUI.color=Color.white;}
                else if(i<8)Person(icon,i==6?1:2);
                else if(i==9)for(int j=0;j<3;j++){Fill(new Rect(icon.x+1,icon.y+4+j*8,icon.width-2,6),Hex(0x5a3a20));Fill(new Rect(icon.x+2,icon.y+5+j*8,icon.width-4,4),Hex(j==1?0xd9a66a:0xc79358));}
                else{GUI.color=Hex(0xf2c44e);GUI.DrawTexture(Inset(icon,3),seal);GUI.color=Hex(0x8a5a12);GUI.DrawTexture(Inset(icon,9),seal);GUI.color=Color.white;}
            }
            float pad=showIcon?38:0;
            string value=i==0?s.Food.ToString():i==1?s.Wood.ToString():i==2?s.Stone.ToString():
                i==3?s.Copper.ToString():i==4?s.Tin.ToString():i==5?s.Bronze.ToString():
                i==6?s.People.Count+"/"+s.Capacity:i==7?s.Troops.ToString():i==8?s.Gold.ToString():s.Planks.ToString();
            // Next to the population: contentment, red when people are about to leave.
            int net=s.Taxes-s.Wages-s.Costs;
            // Food, timber and stone carried to a store, not yet in it.
            int carried=i<3?s.InTransit(i):0;
            Label(new Rect(a+pad,5,step-pad-3,16),resourceNames[i]+(i==6?"  "+s.Mood+"%":i==8?"  "+(net>=0?"+":"")+net:carried>0?"  +"+carried:""),step-pad<65?11:12,i==6&&s.Mood<=25||i==8&&net<0?Hex(0xffaa82):brass,!showIcon);
            Label(new Rect(a+pad,20,step-pad-3,22),value,value.Length>5?13:16,
                i==6&&s.Waiting>=s.Capacity?Hex(0xffaa82):ivory,!showIcon,true);
            Fill(new Rect(a+step-3,10,1,28),edge);
            var cell=new Rect(a,0,step,48);
            if(i==6&&cell.Contains(Event.current.mousePosition))needsAt=new Vector2(a,50);
            if(i!=6&&i!=8&&cell.Contains(Event.current.mousePosition)){resourceAt=new Vector2(Mathf.Min(a,w-346),50);resourceTip=i;}
            if(i==8&&cell.Contains(Event.current.mousePosition)){
                treasuryAt=new Vector2(Mathf.Min(a,w-336),50);
                if(Event.current.type==EventType.MouseDown&&Event.current.button==0){s.SetTaxes((s.TaxLevel+1)%3);Event.current.Use();}
            }
        }
        if(Button(new Rect(w-buttons-quality-clockWidth,7,clockWidth-3,34),Settlement.Seasons[s.Season]+"  "+s.Clock,s.Paused||s.Winter))s.Paused=!s.Paused;
        if(quality>0&&Button(new Rect(w-buttons-quality,7,quality-3,34),economy?"F6  Економний":"F6  Деталі",economy))Key(KeyCode.F6);
        int pending=OfferCount();
        string diplomacy="P   Дипломатія";
        if(pending>0){
            int ticks=Settlement.OfferTime;
            foreach(var town in s.Towns)if(s.Proposal(town).HasValue)ticks=Mathf.Min(ticks,town.OfferUntil-s.Tick);
            diplomacy="P   Посли "+pending+"  •  "+((ticks+9)/10)+" с";
        }
        if(Button(new Rect(w-buttons,7,compact?125:164,34),compact&&pending==0?"P  Рада":diplomacy,council||pending>0))CouncilToggle();
        if(Button(new Rect(w-buttons+(compact?128:167),7,compact?96:168,34),compact?"F8  Бій":"F8   Мушкетери")){rallySite=-1;FightToggle();return;}
        Frame(new Rect(0,y,w,bh),iron,true);Map(new Rect(4,y+4,mw-6,bh-8));
        // Paired rails separate the command grid from the unit portrait.
        float rail=w-gw-3;
        Fill(new Rect(rail,y+6,1,bh-12),edge);
        Fill(new Rect(rail+2,y+6,1,bh-12),brass);
        for(int corner=0;corner<4;corner++){
            float cx=corner%2==0?7:mw-5,cy=corner<2?y+7:h-7;
            Fill(new Rect(cx-4,cy-4,8,8),iron);
            Fill(new Rect(cx-3,cy-3,6,6),brass);
            Fill(new Rect(cx-1,cy-1,2,2),edge);
        }
        hint=null;Card(w,y,gw,bh);
        var lead=s.People.FirstOrDefault(a=>a.Selected);float size=Mathf.Min(bh-55,sw*.26f);
        var portrait=new Rect(x,y+10,size,size);GUI.DrawTexture(portrait,seal);
        int ships=s.Fleet.Count(f=>f.Selected);
        if(lead==null&&ships>0)TechEmblem(Inset(portrait,8),Settlement.Shipbuilding);
        else if(lead==null)SiteIcon(Inset(portrait,12),0);else if(lead.Musket)Insignia(Inset(portrait,8),6);else Person(Inset(portrait,11),lead.Soldier?2:1);
        float tx=x+size+11,tw=sw-size-14;
        int troops=s.People.Count(a=>a.Selected&&a.Soldier);
        string who=lead==null?(ships>0?"Фрегат":"Олов’яний брід"):troops==0?"Робітники":troops==s.Selected?"Військо":"Змішаний загін";
        Label(new Rect(tx,y+7,tw,25),who+(lead==null?(ships>1?"   × "+ships:""):"   × "+s.Selected),17,ivory,false,true);
        if(lead==null&&ships>0){
            int hp=s.Fleet.Where(f=>f.Selected).Sum(f=>f.HP);
            var life=new Rect(x+4,portrait.yMax-4,size-8,6);
            Fill(life,iron);Fill(new Rect(life.x,life.y,life.width*hp/(float)(ships*Settlement.FrigateHP),6),hp*3<ships*Settlement.FrigateHP?Hex(0xee8467):mint);
        }
        Label(new Rect(tx,y+32,tw,21),Settlement.Ages[s.Era]+"   •   "+s.Science.Where((v,i)=>s.Known(i)).Count()+" / "+Settlement.Tech.Length,14,muted);
        if(troops>0){
            int hp=0,max=0,guns=0;
            foreach(var u in s.People)if(u.Selected&&u.Soldier){hp+=u.HP;max+=u.MaxHP;if(u.Musket)guns++;}
            var life=new Rect(x+4,portrait.yMax-4,size-8,6);
            Fill(life,iron);Fill(new Rect(life.x,life.y,life.width*hp/Mathf.Max(1,max),6),hp*3<max?Hex(0xee8467):mint);
            if(tw>340)Label(new Rect(tx+tw-158,y+8,158,22),"Списи "+(troops-guns)+"   Стрільці "+guns,12,brass,true);
        }
        int n=s.Research;
        var bar=new Rect(tx,y+57,tw,Mathf.Min(35,bh-102));Frame(bar,iron);
        float fraction=n<0?0:Mathf.Clamp01((float)s.Science[n]/Settlement.Duration[n]);
        if(n>=0)Fill(new Rect(bar.x+2,bar.y+2,(tw-4)*fraction,bar.height-4),sea);
        Label(bar,n<0?"5   Обрати дослідження":Settlement.Tech[n]+"   "+s.Seconds(n)+" с",tw<180?11:13,ivory,true,true);
        if(GUI.Button(bar,GUIContent.none,GUIStyle.none))Act(4);
        if(bh>=165)Label(new Rect(tx,y+92,tw,24),rallySite>=0?"ЛКМ — прапор, ПКМ — скасувати":troops>0?"Лінія або колона   •   ЛКМ підтвердити":lead==null&&ships>0?(s.Winter?"Узимку вода замерзла: флот стоїть":"ПКМ по воді   Плисти   •   гармати б’ють самі"):"ПКМ   Рух або робота",12,muted);
        System.Array.Clear(workers,0,workers.Length);
        foreach(var worker in s.People)if(!worker.Soldier)workers[(int)s.WorkGroup(worker)]++;
        int columns=w>=900?6:w>=700?4:1;
        float cellWidth=Mathf.Min(110,w*.62f/columns),noticeWidth=w-12-cellWidth*columns;
        for(int i=0;i<columns;i++){
            var rect=new Rect(6+noticeWidth+i*cellWidth,y-31,cellWidth-1,30);
            if(Button(rect,duties[i]+" "+workers[i],i==0&&workers[i]>0))FocusWorkers((Settlement.Duty)i);
        }
        Fill(new Rect(6,y-31,noticeWidth,30),new Color(.04f,.09f,.13f,.95f));
        if(rallySite<0&&s.HasBarracks&&formation==FormationMode.Off&&build<0&&noticeWidth>=300){
            noticeWidth-=119;
            if(Button(new Rect(6+noticeWidth,y-30,118,28),"R  Точка збору"))NextBarracks();
        }
        if(rallySite>=0){
            float half=(noticeWidth-4)/2;
            if(Button(new Rect(6,y-30,half,28),"R  Наступна"))NextBarracks();
            if(Button(new Rect(8+half,y-30,half,28),"Зняти прапор")){s.ClearRally(rallySite);rallySite=-1;}
        }else Label(new Rect(15,y-30,noticeWidth-16,29),formation!=FormationMode.Off?"ЛКМ  Шикувати    ПКМ  Скасувати":(build>=0?"ЛКМ   Розмістити     ПКМ   Скасувати":god>=0&&Time.unscaledTime<godNotice?"ЛКМ   "+Settlement.Spawns[god]+"     ПКМ   Скасувати":s.Notice),14,ivory);
        if(needsAt.y>0){Wants(needsAt);needsAt=Vector2.zero;}
        if(resourceAt.y>0){var tip=new Rect(resourceAt.x,resourceAt.y,340,58);Frame(tip,iron);Label(Inset(tip,7),resourceTips[resourceTip],13,ivory);resourceAt=Vector2.zero;}
        if(treasuryAt.y>0){Treasury(treasuryAt);treasuryAt=Vector2.zero;}
        if(hint!=null&&rallySite<0&&formation==FormationMode.Off&&!council){
            float tipWidth=Mathf.Min(490,w-12);
            var tipBox=new Rect(w-tipWidth-6,y-98,tipWidth,64);
            Frame(tipBox,iron);Label(Inset(tipBox,6),hint,14,ivory,true);
        }
        if(s.QueueSize>0||s.Raiders.Count>0){
            Frame(HireBar,iron);
            if(s.QueueSize>0){
                string unit=s.UnitName(s.NextUnit);
                int seconds=Mathf.Max(0,(s.TrainTime+9-s.Training)/10);
                Label(new Rect(13,55,232,26),unit+"  "+seconds+" с   •   У черзі "+s.QueueSize,14,ivory);
                if(Button(new Rect(245,54,178,30),"Скасувати останнього"))s.CancelHire();
            }
            if(s.Raiders.Count>0){
                float row=s.QueueSize>0?87:51;
                if(row>51)Frame(new Rect(5,row,422,36),iron);
                Label(new Rect(14,row+4,400,26),"Вороги  "+s.Raiders.Count+(s.HasHall?"    Зала  ":"    Поселення  ")+s.Hall+" / 500",14,ivory);
            }
        }
        DrawGoal(w);
        DrawGod(h);
        Inside(w,h,true);
        Council(w);
        if(journal){Frame(new Rect(12,91,505,165),iron);int row=0;foreach(var l in s.Log.Skip(Mathf.Max(0,s.Log.Count-6)))Label(new Rect(21,98+row++*25,480,25),l,13,ivory);}
        if(science)Tree(w,h);
    }
    // The goal: the next step of the game read from the state of the settlement, in a slim bar under the
    // top bar between the army's bar and the council. It says what to do and why; a click starts it
    // (picks the workers and the building, or opens science, the barracks or the council).
    bool goalHidden;
    const int Goals=11;
    string Goal(out System.Action act,out int step){
        act=null;step=0;
        System.Action work=()=>{if(!s.People.Any(u=>u.Selected&&!u.Soldier))s.All();};
        if(s.Won)return null;
        step++;if(!s.Sites.Any(a=>a.K==2)){act=()=>{work();Act(1);};return "Збудуйте склад (2): туди носять здобич, і їй не треба йти до табору";}
        step++;if(s.Sites.Count(a=>a.K==1)<2){act=()=>{work();Act(0);};return "Збудуйте житло (1): кожне дає +5 місць, і людей стає більше";}
        step++;if(!s.Sites.Any(a=>a.K==8||a.K==Settlement.Lodge||a.K==Settlement.Fishery)){act=()=>{work();Act(11);};return "Подбайте про їжу: мисливська хижа (=) або рибальня ([) біля води";}
        step++;if(!s.Learned){act=()=>{work();Act(4);};return s.Sites.Any(a=>a.K==Settlement.Academy)?"Академія наук будується: пошліть туди робітників (ПКМ)":"Збудуйте академію наук (5): вона відкриває дослідження";}
        step++;if(s.Learnt==0&&s.Research<0){act=()=>Act(4);return "Оберіть перше дослідження (5). Кожне коштує їжу й деревину, наступні дорожчі";}
        step++;if(!s.Sites.Any(a=>a.K==9)){act=()=>{work();Act(5);};return "Збудуйте казарму (6): там наймають військо";}
        step++;if(s.Troops==0&&s.QueueSize==0){act=()=>{int b=s.Sites.FindIndex(a=>a.K==9&&a.Ready);if(b>=0)opened=b;};return "Клацніть на казарму й найміть мечників: вони не потребують досліджень";}
        step++;if(!s.Known(12)){act=()=>Act(4);return "Дослідіть гірництво (5): копальні дають мідь і олово для бронзи";}
        step++;if(!s.Sites.Any(a=>a.K==Settlement.Mine)){act=()=>{work();Act(8);};return "Поставте копальню (9) на поклад: мідь — помаранчеві точки на мапі, олово — світлі";}
        step++;if(!s.Smelted){act=()=>{if(s.Known(13)){work();Act(9);}else Act(4);};return s.Known(13)?"Ливарня (0): 2 міді, 1 олово й 1 деревина дають першу бронзу й бронзову добу":"Дослідіть лиття бронзи (5), потім збудуйте ливарню (0)";}
        step++;act=CouncilToggle;return "Захопіть місто: Дипломатія (P) → війна, потім ведіть військо до фортеці. Фрегати б’ють з води";
    }
    Rect GoalBox(float w){
        if(goalHidden||menu||combat||s.Won||s.Sandbox)return new Rect();
        float left=432,right=w-388,room=right-left;
        if(room>=320){float width=Mathf.Min(620,room);return new Rect(left+(room-width)/2,52,width,32);}
        return new Rect(5,s.QueueSize>0||s.Raiders.Count>0?(s.QueueSize>0&&s.Raiders.Count>0?126:90):52,422,32);
    }
    void DrawGoal(float w){
        var box=GoalBox(w);if(box.width==0)return;
        System.Action act;int step;string goal=Goal(out act,out step);if(goal==null)return;
        bool hover=box.Contains(Event.current.mousePosition);
        Frame(box,hover?Hex(0x20443e):new Color(.04f,.09f,.13f,.95f));
        Label(new Rect(box.x+10,box.y+1,54,30),"МЕТА",13,brass,false,true);
        Label(new Rect(box.x+62,box.y+1,box.width-140,30),goal,box.width<480?12:13,ivory);
        Label(new Rect(box.xMax-76,box.y+1,46,30),step+" / "+Goals,12,muted,true);
        var close=new Rect(box.xMax-28,box.y+4,24,24);
        if(Button(close,"×")){goalHidden=true;return;}
        if(act!=null&&GUI.Button(new Rect(box.x,box.y,box.width-30,box.height),GUIContent.none,GUIStyle.none))act();
    }
    // The start screen over the world it is about to start. A new size or seed generates the valley
    // behind it again at once; the saved game can be continued instead.
    bool menu=true;int worldSize=1,worldLand=Settlement.Rivers;string seedText="1";float reseed=-1;GUIStyle seedStyle;
    void StartScreen(Event e,float w,float h){
        if(e.type==EventType.KeyDown&&(e.keyCode==KeyCode.Return||e.keyCode==KeyCode.KeypadEnter)){e.Use();NewGame();return;}
        float pw=Mathf.Min(520,w-40),ph=Mathf.Min(h-40,800);
        var panel=new Rect(24,(h-ph)/2,pw,ph);Frame(panel,iron,true);
        var r=Inset(panel,20);float top=r.y;
        Label(new Rect(r.x,top,r.width,40),"THE FALL OF EMPIRES",28,brass,true,true);
        Label(new Rect(r.x,top+38,r.width,20),"alpha 1.5   ·   новий світ",13,muted,true);
        top+=76;
        Label(new Rect(r.x,top,r.width,22),"Розмір світу",15,ivory,false,true);
        int sizes=Settlement.Sizes.Length;float bw=(r.width-8*(sizes-1))/sizes;
        for(int i=0;i<sizes;i++){
            var b=new Rect(r.x+i*(bw+8),top+26,bw,48);
            if(Button(b,Settlement.Sizes[i]+"\n"+Settlement.Widths[i]+" × "+Settlement.Heights[i],i==worldSize)&&i!=worldSize){worldSize=i;Regenerate();}
        }
        top+=90;
        Label(new Rect(r.x,top,r.width,22),"Тип світу",15,ivory,false,true);
        for(int i=0;i<Settlement.Landforms.Length;i++){
            int row=i/3,cols=row==0?3:Settlement.Landforms.Length-3;float lw=(r.width-8*(cols-1))/cols;
            var b=new Rect(r.x+(i%3)*(lw+8),top+26+row*40,lw,34);
            if(Button(b,Settlement.Landforms[i],i==worldLand)&&i!=worldLand){worldLand=i;Regenerate();}
        }
        top+=110;
        Label(new Rect(r.x,top,r.width,22),"Зерно світу: те саме число дає той самий світ",15,ivory,false,true);
        if(seedStyle==null)seedStyle=new GUIStyle(GUI.skin.textField){fontSize=17,alignment=TextAnchor.MiddleLeft,padding=new RectOffset(10,10,4,4)};
        string next=GUI.TextField(new Rect(r.x,top+26,r.width-158,36),seedText,9,seedStyle);
        next=new string(next.Where(char.IsDigit).ToArray());
        if(next!=seedText){seedText=next;reseed=Time.unscaledTime+.6f;}
        if(Button(new Rect(r.xMax-150,top+26,150,36),"Інше зерно")){seedText=UnityEngine.Random.Range(1,1000000000).ToString();Regenerate();}
        top+=80;
        // The map of the world behind, with the camp and the three towns.
        bool saved=System.IO.File.Exists(Settlement.Slot);
        float buttons=r.yMax-(saved?4:3)*52+6;
        float room=buttons-top-46,mw=Mathf.Min(r.width,room*Settlement.W/Settlement.H),mh=mw*Settlement.H/Settlement.W;
        var map=new Rect(r.x+(r.width-mw)/2,top,mw,mh);Frame(map,iron);var inner=Inset(map,3);
        if(chart!=null)GUI.DrawTexture(inner,chart);
        float dx=inner.width/Settlement.W,dy=inner.height/Settlement.H;
        var camp=s.Sites[0];var at=new Rect(inner.x+camp.X*dx-5,inner.y+camp.Y*dy-5,11,11);Fill(at,iron);Fill(Inset(at,2),Hex(0x65caff));
        foreach(var t in s.Towns){var p=new Rect(inner.x+t.X*dx-5,inner.y+t.Y*dy-5,11,11);Fill(p,iron);Fill(Inset(p,2),Ink(t));}
        string towns=string.Join(", ",s.Towns.Select(t=>t.Name).ToArray());
        Label(new Rect(r.x,map.yMax+6,r.width,36),Settlement.Landform<0?"Табір на західному березі   ·   "+towns+" за річкою":"Табір на заході   ·   "+towns+" на сході",13,muted,true);
        if(Button(new Rect(r.x,buttons,r.width,44),"Почати гру   ·   Enter",true))NewGame();
        if(Button(new Rect(r.x,buttons+52,r.width,44),"Пісочниця   ·   режим бога"))Sandbox();
        if(saved&&Button(new Rect(r.x,buttons+104,r.width,44),"Продовжити збережену гру"))Resume();
        if(Button(new Rect(r.x,buttons+(saved?156:104),r.width,44),"Вийти"))Application.Quit();
    }
    // The same world in god mode: everything known and free, and a panel to put anything on the map.
    void Sandbox(){s.Godlike();god=-1;NewGame();}
    // Every new game draws the towns' tempers anew, so they do not play the same way twice.
    void NewGame(){s.Temperament(new System.Random());Begin();}
    // The sandbox panel, at the left above the notice line: what god's hand puts on the map
    // (a click sets it, the left button places it again and again, the right one lets it go),
    // and the buildings, which stand at once and cost nothing.
    int god=-1;float godNotice;
    static readonly int[] godBuildings={1,2,8,9,Settlement.Mine,Settlement.Foundry,Settlement.Centre,Settlement.Academy,Settlement.Lodge,Settlement.Fishery,Settlement.Sawmill,Settlement.Market,Settlement.Port};
    static readonly string[] godNames={"Житло","Склад","Млин","Казарма","Копальня","Ливарня","Центр міста","Академія","Хижа","Рибальня","Лісопилка","Ринок","Порт"};
    const float GodRow=30;
    Rect GodBox(float h){
        if(!s.Sandbox||menu||combat)return new Rect();
        int rows=(Settlement.Spawns.Length+2)/3+(godBuildings.Length+2)/3;
        float height=56+rows*GodRow;
        return new Rect(5,Mathf.Max(52,h-BarH-37-height),396,height);
    }
    void DrawGod(float h){
        var box=GodBox(h);if(box.width==0)return;
        Frame(box,iron);
        Label(new Rect(box.x+10,box.y+4,box.width-20,20),"ПІСОЧНИЦЯ   •   ЛКМ поставити   •   ПКМ зняти вибір",12,brass,false,true);
        float cw=(box.width-16)/3,top=box.y+26;
        for(int i=0;i<Settlement.Spawns.Length;i++){
            var r=new Rect(box.x+8+i%3*cw,top+i/3*GodRow,cw-4,GodRow-3);
            if(Button(r,Settlement.Spawns[i],god==i)){god=god==i?-1:i;build=-1;godNotice=Time.unscaledTime+4;}
        }
        top+=(Settlement.Spawns.Length+2)/3*GodRow+2;
        Label(new Rect(box.x+10,top,box.width-20,20),"БУДІВЛІ   •   стають одразу й безкоштовно",12,brass,false,true);
        top+=22;
        for(int i=0;i<godBuildings.Length;i++){
            int k=godBuildings[i];
            var r=new Rect(box.x+8+i%3*cw,top+i/3*GodRow,cw-4,GodRow-3);
            if(Button(r,godNames[i],build==k)){build=build==k?-1:k;god=-1;}
        }
    }
    void Regenerate(){
        int seed;if(!int.TryParse(seedText,out seed)){seed=1;seedText="1";}
        reseed=-1;s=Settlement.Generate(worldSize,seed,worldLand);armed=null;build=-1;View();
    }
    // Behind the start screen the camera turns slowly between the camp and the river.
    void View(){center=new Vector3((s.Sites[0].X+Settlement.East)/2f,0,-s.Sites[0].Y);zoom=19;}
    void Begin(){menu=false;s.Paused=false;clock=0;build=-1;Home();}
    void Resume(){
        try{s=Settlement.Load(Settlement.Slot);}
        catch{
            try{s=Settlement.Load(Settlement.Slot+".bak");}
            catch(System.Exception ex){s.Notice="Збереження не відкрилося: "+ex.Message;return;}
        }
        armed=null;Begin();s.Notice="Поселення відновлено";
    }
 }
}
