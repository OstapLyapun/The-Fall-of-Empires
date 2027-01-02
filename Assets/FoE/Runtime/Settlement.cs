using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Xml;
using System.Xml.Serialization;
namespace FoE {
 public class Place {
    public int K,X,Y,Left,Work;
    public Settlement.FishingBoat Boat;
    [System.ComponentModel.DefaultValue(0)] public int Foreign;
    [XmlIgnore] public Place Marker;
    public int ModelKind {get{return Foreign>0?Foreign-1:K;}}
    // Barracks flag as a cell index; -1 keeps recruits at the gate. Older saves omit it.
    [System.ComponentModel.DefaultValue(-1)] public int Rally=-1;
    // Ticks into the current smelt of a foundry; 0 while it waits for ore.
    public int Melt;
    // Ticks into the frigate building at a port; 0 while none is on the slip.
    [System.ComponentModel.DefaultValue(0)] public int Keel;
    // Peasants ordered at the hall or a town centre, and ticks into the first of them.
    public int Queue,Birth;
    // Ticks of digging a mine has banked towards its next ore, one per miner inside.
    public int Dig;
    // Damage done by raiders, in units of building work; at the full work of the building it falls to ruin.
    [System.ComponentModel.DefaultValue(0)] public int Harm;
    // Ticks a felled tree has spent growing back.
    [System.ComponentModel.DefaultValue(0)] public int Grow;
    // Cells of a mill's field already reaped, oldest first; null while the whole field stands ripe.
    public List<int> Stubble;
    public bool Ready {get{return Work==0;}}
    public int Radius {get{return K==Settlement.Deer?0:K==Settlement.Port?4:K==0||K==10||K==Settlement.Academy?3:Settlement.Ore(K)?0:K>=11||K==1||K==2||K==9||K==8?2:0;}}
    public bool Source {get{return (K>=3&&K<=8||Settlement.Ore(K)||K==Settlement.Fishery||K==Settlement.Deer)&&Ready&&Left>0;}}
    public string Resource {get{return K==6?"Камінь":K==7||K==8?"Їжа":K==Settlement.Fishery?"Риба":K==Settlement.Deer?"Дичина":K==14?"Мідь":K==15?"Олово":K==Settlement.Mine?"Руда":"Деревина";}}
 }
 public class Villager {
    public double X,Y;
    public int Job=-1,Destination=-1,Carry,Kind,Action;
    // A miner at work inside a mine: hidden from the map and digging there.
    public bool Inside;
    [System.ComponentModel.DefaultValue(false)] public bool Pioneer;
    // Ticks of illness left: a sick villager walks and works at half speed.
    [System.ComponentModel.DefaultValue(0)] public int Sick;
    // A swordsman (a soldier who is neither spearman nor musketeer) needs no research and is the weakest unit.
    [System.ComponentModel.DefaultValue(false)] public bool Sword;
    public int Origin;public bool Guard;public bool Selected,Soldier,Musket; public int HP=100,MaxHP=100,Reload,Target=-1; public double Angle; [XmlIgnore] public int Damage;
    [XmlIgnore] public Queue<int> Path=new Queue<int>();
    // A spearman or swordsman who ran at a foe by himself, not on an order; any order ends the chase.
    [XmlIgnore] public bool Chase;
 }
 public partial class Settlement {
    // The world in play. The meadow, its river, road and fords are drawn in a fixed frame of 96 × 76
    // (the Meadow and Blades shaders know it by heart); a world is that frame scaled, shifted and mirrored
    // onto a map of its own size. Tests and saves from before beta 2.0 keep the classic valley, where the two coincide.
    public static int W=96,H=76;
    public static double Scale=1,ShiftX,ShiftY;public static bool FlipX,FlipY;
    // Derived from the frame: the crossing rows, the first column of the far bank and the training field.
    public static int FordA=35,FordB=61,East=57,BattleX=30,BattleY=57;
    // The frame, saved with the game so a loaded world is the one that was played.
    public int WorldW=96,WorldH=76;public double WorldScale=1,WorldShiftX,WorldShiftY;public bool MirrorX,MirrorY;
    [System.ComponentModel.DefaultValue(-1)] public int WorldSeed=-1;
    public static bool Pristine {get{return Landform<0&&W==96&&H==76&&Scale==1&&ShiftX==0&&ShiftY==0&&!FlipX&&!FlipY;}}
    public static double PX(double x){return ShiftX+(FlipX?W-x:x)/Scale;}
    public static double PY(double y){return ShiftY+(FlipY?H-y:y)/Scale;}
    public static double MapX(double px){double u=(px-ShiftX)*Scale;return FlipX?W-u:u;}
    public static double MapY(double py){double u=(py-ShiftY)*Scale;return FlipY?H-u:u;}
    public void Adopt(){
        W=WorldW;H=WorldH;Scale=WorldScale;ShiftX=WorldShiftX;ShiftY=WorldShiftY;FlipX=MirrorX;FlipY=MirrorY;
        Landform=WorldLand;
        if(Landform>=0){Shape(WorldSeed);return;}
        if(Pristine){FordA=35;FordB=61;East=GateX=57;BattleX=30;BattleY=57;return;}
        FordA=(int)Math.Round(MapY(35));FordB=(int)Math.Round(MapY(61));
        // The far bank starts three cells past the widest reach of the water.
        int reach=0,shore=W;
        for(int y=0;y<H;y++)for(int x=0;x<W;x++)if(Water(x,y)||Math.Abs(PX(x)-Bank(PY(y))-3)<3.2){reach=Math.Max(reach,x);shore=Math.Min(shore,x);}
        East=GateX=Math.Min(W-14,reach+3);
        BattleY=(int)Math.Round(H*.75);BattleX=Math.Max(16,Math.Min(30,shore-12));
    }
    static void Classic(){new Settlement().Adopt();}
    public int Food=100,Wood=120,Stone=40,Tick,Rate=1,Research=-1,Growth,Consumption;
    // Copper and tin ore and the bronze cast from them. Saves before 0.18 have none.
    public int Copper,Tin,Bronze;
    // The first own smelt starts the bronze age.
    public bool Smelted;
    public bool Paused;

    public List<Place> Sites=new List<Place>();
    public List<Villager> People=new List<Villager>();
    public List<string> Log=new List<string>();
    public string Notice="Оберіть робітників і натисніть ПКМ на дерево, ягоди або камінь";
    public static readonly int[] Cost={200,25,35,0,0,0,0,0,20,50,0,0,0,0,0,0,30,40,80,0,120,30,30,0,40,60,60};
    public static readonly string[] Names={"Зала","Житло","Склад","Дуб","Сосна","Береза","Камінь","Ягоди","Млин","Казарма","Фортеця","Дім","Комора","Гарнізон","Мідь","Олово","Копальня","Ливарня","Центр міста","Руїни","Академія наук","Мисливська хижа","Рибальня","Олені","Лісопилка","Ринок","Порт"};
    public const int Mine=16,Foundry=17,MineReach=5;
    // A mine stands on a deposit and works every deposit under its 5 × 5 footprint. Each miner inside
    // digs one ore every DigTime ticks (less with bronze tools), up to MineCrew miners.
    public const int MineCrew=8,DigTime=24;
    // A built town centre houses five. The hall and every finished centre train peasants:
    // 10 food and 20 s each, up to five in a queue.
    public const int Centre=18,PeasantTime=200,PeasantFood=10,PeasantQueue=5;
    // What is left of a demolished building: nothing stands there and nothing refers to it.
    public const int Razed=19;
    // The academy of sciences opens the tree of knowledge. A new game has none, and until it stands
    // nothing can be studied; saves from before beta 2.1 and the test valley study without it.
    public const int Academy=20;
    [System.ComponentModel.DefaultValue(false)] public bool NeedsAcademy;
    // Hunting and fishing. Herds of deer roam the woods of a new world and are hunted from a lodge
    // within LodgeReach; they breed back while any are left. A fishery stands on the riverbank and
    // never runs dry, though in winter only half a catch comes through the ice.
    public const int Lodge=21,Fishery=22,Deer=23,LodgeReach=14,Herd=60,Calving=300,ShoreReach=4;
    // A mill stands in its wheat: the field reaches FieldReach cells from its centre around the 5 × 5 plot.
    // Peasants sent to the mill or its field spread over it, each reaping a cell of their own, which is
    // left as stubble. At most half the field lies reaped: then the oldest stubble grows back, and
    // every spring the whole field stands ripe again. The neighbouring towns' own mills keep to their plot.
    public const int FieldReach=5;
    public static bool InField(Place a,int x,int y){int d=Distance(x,y,a);return a.K==8&&d>a.Radius&&d<=FieldReach;}
    public static int FieldCells {get{return (2*FieldReach+1)*(2*FieldReach+1)-25;}}
    public bool Fields {get{return World==null;}}
    // How far a building keeps others away: a mill with its field, everything else its plot.
    public int Span(Place a){return a.K==8&&a.Foreign==0&&Fields?FieldReach:a.Radius;}
    // The own finished mill whose field or plot holds (x, y), or -1.
    public int FieldAt(int x,int y){
        if(!Fields)return -1;
        return Sites.FindIndex(a=>a.K==8&&a.Ready&&a.Foreign==0&&Distance(x,y,a)<=FieldReach);
    }
    public static bool Reaped(Place a,int cell){return a.Stubble!=null&&a.Stubble.Contains(cell);}
    void Reap(Place a,int cell){
        if(!InField(a,cell%W,cell/W)||Reaped(a,cell))return;
        if(a.Stubble==null)a.Stubble=new List<int>();
        a.Stubble.Add(cell);
        if(a.Stubble.Count>FieldCells/2)a.Stubble.RemoveAt(0);
    }
    // The field around a new mill: on own dry land, clear of buildings, deposits and herds.
    // Trees, rocks and bushes on it are cleared when the mill is laid out.
    bool FieldFree(int x,int y){
        if(x-FieldReach<1||y-FieldReach<1||x+FieldReach>=W-1||y+FieldReach>=H-1)return false;
        for(int j=y-FieldReach;j<=y+FieldReach;j++)for(int i=x-FieldReach;i<=x+FieldReach;i++)if(Riverside(i,j)||!CanOwn(i,j))return false;
        return !Sites.Any(a=>Exists(a)&&!(a.K>=3&&a.K<=7)&&Distance(x,y,a)<=FieldReach+Span(a));
    }
    // Simplified logistics (new games): the haul goes to the storehouse nearest by the way there, and
    // cells the own peasants walk again and again become trails after TrailSteps steps. On a trail
    // they walk half as fast again. Trails keep off water and the mills' fields; a building laid
    // over one takes its cells. The neighbouring towns do not tread any.
    public const int TrailSteps=24;
    public const double TrailPace=1.5;
    public List<int> Trails;
    [XmlIgnore] int[] tread;
    [XmlIgnore] HashSet<int> trailCells;
    public bool Treads {get{return Hardship&&World==null;}}
    HashSet<int> TrailCells {get{if(trailCells==null)trailCells=new HashSet<int>(Trails??new List<int>());return trailCells;}}
    public bool OnTrail(int x,int y){return Trails!=null&&x>=0&&y>=0&&x<W&&y<H&&TrailCells.Contains(x+y*W);}
    void Tread(Villager u,int cell){
        if(!Treads||u.Soldier||u.Origin!=0||TrailCells.Contains(cell))return;
        if(tread==null||tread.Length!=W*H)tread=new int[W*H];
        if(++tread[cell]<TrailSteps)return;
        int x=cell%W,y=cell/W;
        if(Water(x,y)||Sites.Any(a=>a.Foreign==0&&InField(a,x,y)&&Fields))return;
        if(Trails==null)Trails=new List<int>();
        Trails.Add(cell);TrailCells.Add(cell);
    }
    void Pave(Place a){
        if(Trails==null)return;
        int r=Span(a);
        Trails.RemoveAll(c=>Distance(c%W,c/W,a)<=r);trailCells=null;
        if(Trails.Count==0)Trails=null;
    }
    // Goods being carried to a store: 0 food, 1 timber, 2 stone.
    public int InTransit(int good){
        return People.Where(u=>u.Carry>0&&(good==0?u.Kind>=7:good==1?u.Kind>=3&&u.Kind<=5:u.Kind==6)).Sum(u=>u.Carry);
    }
    public bool Hunted(Place a){return a.K==Deer&&Sites.Any(l=>l.K==Lodge&&l.Ready&&Distance(l.X,l.Y,a)<=LodgeReach);}
    // A fishery's plot must have the river within reach of its edge.
    public static bool Shore(int x,int y){
        for(int j=y-ShoreReach;j<=y+ShoreReach;j++)for(int i=x-ShoreReach;i<=x+ShoreReach;i++)if(i>=0&&i<W&&j>=0&&j<H&&Water(i,j))return true;
        return false;
    }
    // A production chain: the sawmill cuts 3 timber into 2 planks every 20 seconds, but never touches
    // the last SawReserve of timber. Planks, timber, stone and food are sold and bought at the market.
    public const int Sawmill=24,Market=25,Port=26,SawTime=200,SawWood=3,SawPlanks=2,SawReserve=30;
    [System.ComponentModel.DefaultValue(0)] public int Planks;
    public static readonly string[] Goods={"Їжа","Деревина","Камінь","Дошки"};
    public static readonly int[] Lots={10,10,10,5},SellPrices={5,4,6,6};
    public static int BuyPrice(int good){return 2*SellPrices[good];}
    public bool HasMarket {get{return Sites.Any(a=>a.K==Market&&a.Ready);}}
    int Stock(int good){return good==0?Food:good==1?Wood:good==2?Stone:Planks;}
    void Stock(int good,int change){if(good==0)Food+=change;else if(good==1)Wood+=change;else if(good==2)Stone+=change;else Planks+=change;}
    public bool Trade(int good,bool sell){
        if(good<0||good>=Goods.Length)return false;
        if(!HasMarket){Notice="Торгувати можна на ринку";return false;}
        int lot=Lots[good];
        if(sell){
            if(Stock(good)<lot){Notice="Бракує товару: потрібно "+lot+" — "+Goods[good].ToLower();return false;}
            Stock(good,-lot);Gold+=SellPrices[good];
            Note("Продано "+lot+" — "+Goods[good].ToLower()+" за "+SellPrices[good]+" монет");return true;
        }
        if(Gold<BuyPrice(good)){Notice="Бракує грошей: потрібно "+BuyPrice(good)+" монет";return false;}
        Gold-=BuyPrice(good);Stock(good,lot);
        Note("Куплено "+lot+" — "+Goods[good].ToLower()+" за "+BuyPrice(good)+" монет");return true;
    }
    void Saw(){
        foreach(var a in Sites){
            if(a.K!=Sawmill||!a.Ready)continue;
            if(a.Melt==0){
                if(Wood<SawReserve+SawWood)continue;
                Wood-=SawWood;a.Melt=1;continue;
            }
            if(++a.Melt<SawTime)continue;
            a.Melt=0;Planks+=SawPlanks;
        }
    }
    public bool Learned {get{return !NeedsAcademy||Sites.Any(a=>a.K==Academy&&a.Ready);}}
    public static bool Trains(Place a){return (a.K==0||a.K==Centre)&&a.Ready;}
    // Everyone who will need a place in the housing: residents and both queues.
    // Soldiers an ally sent (Origin > 0) are guests: they take no room in the houses.
    public int Waiting {get{return People.Count(a=>a.Origin==0)+QueueSize+Sites.Sum(a=>a.Queue);}}
    public static bool Ore(int k){return k==14||k==15;}
    public static int StoneCost(int k){return k==Sawmill?10:k==Market||k==Port?20:k==9?10:k==2?5:k==Mine?10:k==Foundry?20:k==Centre?40:k==Academy?60:0;}
    // Work units of one builder: 10 per second.
    public static int BuildWork(int k){return k==9||k==Mine||k==Market||k==Port?400:k==2||k==Sawmill?300:k==Lodge||k==Fishery?250:k==Foundry?500:k==Centre||k==0?600:k==Academy?700:200;}


    public bool Known(int i){return Science[i]>=Duration[i];}
    public int Capacity {get{return 10+5*Sites.Count(a=>(a.K==1||a.K==Centre)&&a.Ready);}}
    public int Troops {get{return People.Count(a=>a.Soldier);}}
    public int Selected {get{return People.Count(a=>a.Selected);}}
    public string Clock {get{return string.Format("{0:00}:{1:00}   {2}",Tick/600,Tick/10%60,Paused?"II":Rate+"×");}}
    public void Note(string s){Notice=s;Log.Add(Clock.Substring(0,5)+"   "+s);if(Log.Count>30)Log.RemoveAt(0);}
    // The west bank of the river and the water itself, in the meadow's frame.
    public static double Bank(double py){return 46+Math.Sin(py*.18)*1.6+Math.Sin(py*.35)*.6;}
    // Four seasons of two minutes. In winter the river freezes and can be crossed anywhere.
    public const int SeasonTicks=1200;
    public static readonly string[] Seasons={"Весна","Літо","Осінь","Зима"};
    public int Season {get{return Tick/SeasonTicks%4;}}
    public bool Winter {get{return Season==3;}}
    public static bool Water(int x,int y){if(Landform>=0)return WetAt(x,y);double px=PX(x),py=PY(y),b=Bank(py);return px>=b&&px<b+6&&Math.Abs(py-35)>2&&Math.Abs(py-61)>1;}
    // Distance to the road across the central ford, in map cells.
    public static double Road(double x,double y){if(Landform>=0)return 1e3;return Math.Abs(PY(y)-35-1.4*Math.Sin(.43*PX(x)))*Scale;}
    public bool Exists(Place p){
        if(p.K==Razed||p.K==0&&!HasHall&&p==Sites[0])return false;
        return p.K<3||p.K>=8&&!Ore(p.K)&&p.K!=Deer||p.Left>0;
    }
    // A new game has no hall: Sites[0] only marks the heart of the settlement, where raiders strike
    // and newcomers arrive until there are houses. Older saves keep the hall they had.
    [XmlElement("Settled"),System.ComponentModel.DefaultValue(true)] public bool HasHall=true;
    // Contentment 0-100, ticks without food, and the clock of the next arrival or departure.
    [System.ComponentModel.DefaultValue(70)] public int Mood=70;
    public int Hunger,Migration;
    // New games know disease and damage to buildings; saves from before beta 2.4 and the classic valley do not.
    [System.ComponentModel.DefaultValue(false)] public bool Hardship;
    // Risk of the next illness, built up every 10 seconds by crowding, hunger and the sick themselves.
    public int Contagion;
    public const int SickTime=900,ContagionLimit=20,RepairWood=10;
    public static readonly string[] NeedNames={"Їжа","Житло","Здоров’я","Безпека"};
    public int Sick {get{return People.Count(a=>a.Sick>0);}}
    public bool AtWar {get{return Ruler!=null?Ruler.Status==Treaty.War:Towns.Any(t=>t.Status==Treaty.War);}}
    // What the people need to be content: food, room, health and peace.
    public bool[] Wants(){
        return new[]{Food>0,People.Count(a=>a.Origin==0)<=Capacity,Sick==0,!AtWar&&!Raiders.Any(e=>e.Origin!=0)};
    }
    // An own building that raiders can damage and workers can mend.
    public static bool Breakable(Place a){return a.Foreign==0&&Demolishable(a)&&a.Ready;}
    public static int Distance(int x,int y,Place a){return Math.Max(Math.Abs(a.X-x),Math.Abs(a.Y-y));}
    // A new game: five settlers with the supplies they brought, no hall and no buildings.
    public const int StartFood=100,StartWood=150,StartStone=50;
    public static Settlement Founding(){
        var s=New();
        s.Sites.RemoveAll(a=>a.K==1||a.K==2);
        s.HasHall=false;s.NeedsAcademy=true;s.Hardship=true;s.Gold=StartGold;
        s.Food=StartFood;s.Wood=StartWood;s.Stone=StartStone;
        s.Herds(new Random(23),s.Sites[0].X,s.Sites[0].Y);
        s.StartNeighbours();
        s.People.RemoveRange(5,s.People.Count-5);
        s.Notice="Збудуйте склад: доти здобич носять до табору";
        return s;
    }
    // Herds of deer graze at the edge of the woods, well away from the camp.
    void Herds(Random rng,int hx,int hy){
        var woods=Sites.Where(a=>a.K>=3&&a.K<=5&&Math.Max(Math.Abs(a.X-hx),Math.Abs(a.Y-hy))>=10).ToList();
        for(int i=0;i<Math.Max(4,W*H/1200)&&woods.Count>0;i++){
            var t=woods[rng.Next(woods.Count)];
            Scatter(rng,Deer,t.X+rng.Next(-3,4),t.Y+rng.Next(-3,4),1,2);
        }
    }
    public static Settlement New(){
        Classic();
        var s=new Settlement();
        s.Add(0,27,32);s.Add(1,35,29);s.Add(2,19,37);
        s.Add(6,39,39);s.Add(6,40,40);s.Add(6,38,40);
        s.Add(7,24,44);s.Add(7,26,44);s.Add(7,25,45);
        var rng=new Random(310);
        foreach(int[] c in new[]{new[]{16,27},new[]{24,21},new[]{41,23},new[]{14,46},new[]{38,50},new[]{58,38},new[]{61,24},new[]{74,52},new[]{82,12},new[]{6,11},new[]{24,64},new[]{69,65},new[]{32,12},new[]{87,40},new[]{8,58}}){
            for(int j=0;j<34;j++){
                int x=c[0]+rng.Next(-5,6),y=c[1]+rng.Next(-4,5);
                if(Water(x,y)||s.Sites.Any(a=>Distance(x,y,a)<=a.Radius)||Math.Abs(y-35)<3)continue;
                s.Add(3+rng.Next(3),x,y);
            }
        }
        for(int i=0;i<8;i++)s.People.Add(new Villager{X=28+i%4*1.6,Y=37+i/4*2,Selected=true});
        s.AddOre();s.FoundTowns();return s;
    }
    // Copper lies on the home bank; the only tin is across the central ford, on the raiders' road.
    // Saves before 0.18 get the deposits on load wherever the ground is still free.
    void AddOre(){
        if(Sites.Any(a=>Ore(a.K)))return;
        foreach(var d in new[]{new[]{14,12,40},new[]{14,13,41},new[]{14,11,41},new[]{15,57,40},new[]{15,58,41}})
            if(!Sites.Any(a=>Exists(a)&&Distance(d[1],d[2],a)<=a.Radius))Add(d[0],d[1],d[2]);
    }
    // A new world from a seed: 0 small, 1 medium, 2 large, 3 very large. The frame is scaled to the map, shifted and
    // mirrored at random, so the river, its fords and the road fall differently every time. Five settlers
    // with starting supplies camp on the west bank; forests, stone, berries and copper lie around them,
    // tin across the central ford, and the three towns on the far bank.
    public static readonly string[] Sizes={"Малий","Середній","Великий","Дуже великий"};
    public static readonly int[] Widths={80,96,128,176},Heights={64,76,100,136};
    public static Settlement Generate(int size,int seed){
        size=Math.Max(0,Math.Min(Sizes.Length-1,size));
        var rng=new Random(seed);
        var s=new Settlement{WorldW=Widths[size],WorldH=Heights[size],WorldSeed=seed};
        // The map spans 88 of the frame's 96 columns, so the shade texture still covers all of it.
        s.WorldScale=Math.Round(s.WorldW/88.0,4);
        s.WorldShiftX=Math.Round(rng.NextDouble()*(96-s.WorldW/s.WorldScale),3);
        s.WorldShiftY=Math.Round(2+rng.NextDouble()*(74-s.WorldH/s.WorldScale-2),3);
        s.MirrorX=rng.Next(2)==1;s.MirrorY=rng.Next(2)==1;
        s.Adopt();
        // The camp: midway across the west bank, a few rows off the road.
        int hx=Math.Max(10,Math.Min(BattleX+2,(int)(BattleX*.9)+rng.Next(-3,4)));
        int hy=FordA+(FordB>FordA?-1:1)*rng.Next(3,7);
        hy=Math.Max(9,Math.Min(H-14,hy));
        return s.Settle(rng,hx,hy);
    }
    // Everything but the lie of the land: the camp, the towns, the wild, the settlers and their supplies.
    Settlement Settle(Random rng,int hx,int hy){
        var s=this;
        s.Add(0,hx,hy);
        // The towns first, on open ground; the wild grows around them.
        s.FoundTowns();
        Func<int,int,bool> town=(x,y)=>s.Towns.Any(t=>Math.Abs(x-t.X)<=9&&Math.Abs(y-t.Y)<=15);
        s.Scatter(rng,6,hx+12,hy+7,3,2);s.Scatter(rng,7,hx-3,hy+12,3,2);
        // Forests: one grove for about every 480 cells, none on the water, the road or the camp.
        for(int g=0;g<W*H/480;g++){
            int cx=rng.Next(4,W-4),cy=rng.Next(4,H-4);
            // Among water, a grove grows where there is land.
            for(int t=0;t<20&&Landform>=0&&Water(cx,cy);t++){cx=rng.Next(4,W-4);cy=rng.Next(4,H-4);}
            for(int j=0;j<34;j++){
                int x=cx+rng.Next(-5,6),y=cy+rng.Next(-4,5);
                if(x<2||x>=W-2||y<2||y>=H-2||Water(x,y)||Road(x,y)<3||Math.Abs(x-hx)<7&&Math.Abs(y-hy)<8||town(x,y))continue;
                if(s.Sites.Any(a=>Distance(x,y,a)<=a.Radius))continue;
                s.Add(3+rng.Next(3),x,y);
            }
        }
        // More stone and berries further out, each heap apart from the others.
        for(int i=0;i<2*Math.Max(2,W*H/2400);i++){
            int x=rng.Next(6,W-6),y=rng.Next(6,H-6);
            if(town(x,y)||s.Sites.Any(a=>(a.K==6||Ore(a.K))&&Distance(x,y,a)<OreGap))continue;
            s.Scatter(rng,6+i%2,x,y,3,3);
        }
        // Single deposits, never side by side: copper on the home bank, one of them near the camp, and tin
        // on the raiders' side, one of them by the gate. Larger worlds have more of both.
        int bank=Landform<0?BattleX+6:East-6;
        double turn=rng.NextDouble()*Math.PI*2;
        s.Deposit(14,Math.Min(bank,hx+(int)(Math.Cos(turn)*12)),hy+(int)(Math.Sin(turn)*11),town);
        s.Deposit(15,GateX+3,FordA+(FordB>FordA?5:-5),town);
        s.Deposits(rng,14,2+W*H/4000,6,bank,town);
        s.Deposits(rng,15,1+W*H/5000,Math.Max(6,East+2),W-6,town);
        s.Herds(rng,hx,hy);
        for(int i=0;i<8;i++)s.People.Add(new Villager{X=hx+1+i%4*1.6,Y=hy+5+i/4*2,Selected=true});
        s.Sites.RemoveAll(a=>a.K==1||a.K==2);
        s.HasHall=false;s.NeedsAcademy=true;s.Hardship=true;s.Gold=StartGold;
        s.Food=StartFood;s.Wood=StartWood;s.Stone=StartStone;
        s.StartNeighbours();
        s.ClearLanes();
        s.People.RemoveRange(5,s.People.Count-5);
        s.Notice="Збудуйте склад: доти здобич носять до табору";
        return s;
    }
    // A grove can close a neck of land or a ford with a line of trees. Where the raiders' gate or a town
    // cannot be walked to from the camp, the shortest way over dry land is cleared of trees, rocks and bushes.
    void ClearLanes(){
        var home=Sites[0];
        var targets=new List<int>{GateX+FordA*W};
        foreach(var t in Towns)targets.Add(t.X+t.Y*W);
        foreach(int target in targets){
            var grid=Grid();
            int start=Enumerable.Range(0,W*H).Where(p=>!grid[p]).OrderBy(p=>Distance(p%W,p/W,home)).First();
            var near=new bool[W*H];var open=new Queue<int>();open.Enqueue(start);near[start]=true;
            while(open.Count>0){int c=open.Dequeue();foreach(int q in new[]{c+1,c-1,c+W,c-W})
                if(q>=0&&q<W*H&&Math.Abs(q%W-c%W)<=1&&!near[q]&&!grid[q]){near[q]=true;open.Enqueue(q);}}
            if(new[]{target-1,target+1,target-W,target+W,target}.Any(q=>q>=0&&q<W*H&&near[q]))continue;
            // From the target back to the camp's ground: wild cells may be crossed, nothing else.
            var prev=new int[W*H];for(int i=0;i<prev.Length;i++)prev[i]=-1;
            open.Clear();open.Enqueue(target);prev[target]=target;int meet=-1;
            while(open.Count>0&&meet<0){
                int c=open.Dequeue();
                foreach(int q in new[]{c+1,c-1,c+W,c-W}){
                    if(q<0||q>=W*H||Math.Abs(q%W-c%W)>1||prev[q]>=0||Water(q%W,q/W))continue;
                    if(grid[q]&&Sites.Any(a=>Exists(a)&&!(a.K>=3&&a.K<=7)&&Distance(q%W,q/W,a)<=a.Radius))continue;
                    prev[q]=c;if(near[q]){meet=q;break;}open.Enqueue(q);
                }
            }
            for(int c=meet;c>=0&&c!=target;c=prev[c])Sites.RemoveAll(a=>a.K>=3&&a.K<=7&&Distance(c%W,c/W,a)<=a.Radius);
        }
    }
    // Deposits keep this many cells from one another.
    public const int OreGap=8;
    // Room for a deposit: OreGap cells from any other deposit or heap of stone, off the road, the camp and
    // the towns, with dry ground around it for the mine's 5 × 5 plot.
    bool OreRoom(int x,int y,Func<int,int,bool> town){
        if(x<4||y<4||x>=W-4||y>=H-4||Road(x,y)<3||Distance(x,y,Sites[0])<=6||town(x,y)||!CanOwn(x,y))return false;
        for(int j=y-2;j<=y+2;j++)for(int i=x-2;i<=x+2;i++)if(Riverside(i,j))return false;
        // Each town gets its own copper and tin later (StartNeighbours), north of its centre.
        if(Towns.Any(t=>Math.Max(Math.Abs(x-t.X+3),Math.Abs(y-t.Y+7))<OreGap+3))return false;
        return !Sites.Any(a=>Distance(x,y,a)<=a.Radius+1||(Ore(a.K)||a.K==6)&&Distance(x,y,a)<OreGap);
    }
    // One deposit of ore k at the free spot nearest a point.
    void Deposit(int k,int cx,int cy,Func<int,int,bool> town){
        for(int r=0;r<=30;r++)for(int j=cy-r;j<=cy+r;j++)for(int i=cx-r;i<=cx+r;i++)
            if(Math.Max(Math.Abs(i-cx),Math.Abs(j-cy))==r&&OreRoom(i,j,town)){Add(k,i,j);return;}
    }
    // Up to count deposits of ore k at random between columns west and east.
    void Deposits(Random rng,int k,int count,int west,int east,Func<int,int,bool> town){
        west=Math.Max(4,west);east=Math.Max(west+1,Math.Min(W-4,east));
        for(int placed=0,tries=0;placed<count&&tries<400;tries++){
            int x=rng.Next(west,east),y=rng.Next(6,H-6);
            if(OreRoom(x,y,town)){Add(k,x,y);placed++;}
        }
    }
    // A cluster of one kind near a point: the nearest free dry cells, kept off the road and the camp.
    void Scatter(Random rng,int k,int cx,int cy,int count,int spread){
        cx=Math.Max(4,Math.Min(W-5,cx));cy=Math.Max(4,Math.Min(H-5,cy));
        var home=Sites.Count>0?Sites[0]:null;
        int placed=0;
        for(int r=0;r<=12&&placed<count;r++)for(int j=cy-r;j<=cy+r&&placed<count;j++)for(int i=cx-r;i<=cx+r&&placed<count;i++){
            if(Math.Max(Math.Abs(i-cx),Math.Abs(j-cy))!=r||i<3||i>=W-3||j<3||j>=H-3)continue;
            if(Water(i,j)||Road(i,j)<3||home!=null&&Distance(i,j,home)<=4)continue;
            if(Sites.Any(a=>Distance(i,j,a)<=a.Radius+(Ore(k)?1:0)))continue;
            if(rng.Next(spread)!=0&&r<3)continue;
            Add(k,i,j);placed++;
        }
    }
    void Add(int k,int x,int y){Sites.Add(new Place{X=x,Y=y,K=k,Left=k==8||k==Fishery?int.MaxValue:k==Deer?Herd:k==6?200:k==7?140:k==14?120:k==15?60:75});}
    // Ore can be dug once mining is known and a finished mine stands near the deposit.
    public bool Minable(Place a){return Ore(a.K)&&Known(12)&&Sites.Any(m=>m.K==Mine&&m.Ready&&Distance(m.X,m.Y,a)<=MineReach);}
    public bool NearOre(int x,int y){return Sites.Any(d=>Ore(d.K)&&d.Left>0&&Distance(x,y,d)<=MineReach);}
    // Direction in quarter turns around Unity Y. The port is drawn to the size of the people: its quay,
    // nine cells wide, stands two cells either side of the plot's row, and its jetties run out to
    // PortReach over open water at least seven cells wide. Ice still counts as water.
    public const int PortWing=4,PortReach=5;
    public static int PortFacing(int x,int y){
        int best=-1,score=0;
        for(int d=0;d<4;d++){
            int dx=d==1?1:d==3?-1:0,dy=d==0?-1:d==2?1:0;
            int wet=0;bool clear=true;
            for(int depth=-2;depth<=PortReach+2&&clear;depth++)for(int side=-PortWing;side<=PortWing;side++){
                int i=x+dx*depth-dy*side,j=y+dy*depth+dx*side;
                bool inside=i>=0&&j>=0&&i<W&&j<H,water=inside&&Water(i,j);
                // The back of the quay on dry land; its front may stand on piles over the shallows,
                // and the shore may bend a cell either way before the open water.
                if(depth<=0){if(!inside||water){clear=false;break;}}
                else if(water)wet++;
                else if(depth>=4&&depth<=PortReach&&Math.Abs(side)<PortWing){clear=false;break;}
            }
            if(clear&&wet>score){score=wet;best=d;}
        }
        return best;
    }
    bool PortPlot(int x,int y){
        if(x<3||y<3||x>=W-3||y>=H-3||!CanOwn(x,y))return false;
        int d=PortFacing(x,y);if(d<0)return false;
        int dx=d==1?1:d==3?-1:0,dy=d==0?-1:d==2?1:0;
        // The quay keeps clear of other buildings and ore; trees, stones and bushes on it are cleared.
        for(int depth=-2;depth<=2;depth++)for(int side=-PortWing;side<=PortWing;side++){
            int i=x+dx*depth-dy*side,j=y+dy*depth+dx*side;
            if(Water(i,j))continue;
            if(!CanOwn(i,j)||Sites.Any(a=>Exists(a)&&!(a.K>=3&&a.K<=7)&&Distance(i,j,a)<=Span(a)+1))return false;
            if(People.Concat(Raiders).Any(a=>Math.Abs(a.X-i)<1&&Math.Abs(a.Y-j)<1))return false;
        }
        // Probe the existing navigation grid without changing any orders.
        var shore=new Place{K=Port,X=x,Y=y};
        foreach(var u in People)if(u.Selected&&!u.Soldier&&Route(new Villager{X=u.X,Y=u.Y},-1,null,shore))return true;
        return false;
    }
    public bool CanPlace(int k,int x,int y){
        if(k==Port)return PortPlot(x,y);
        if(k==8&&Fields)return Fit(x,y)&&FieldFree(x,y);
        if(k!=Mine)return Fit(x,y);
        int d=OreAt(x,y);return d>=0&&FitMine(Sites[d].X,Sites[d].Y);
    }
    // The deposit a mine placed at (x, y) snaps onto: the nearest unmined one within two cells.
    public int OreAt(int x,int y){
        return Enumerable.Range(0,Sites.Count).Where(i=>Ore(Sites[i].K)&&Sites[i].Left>0&&Distance(x,y,Sites[i])<=2&&MineOver(Sites[i])<0)
            .OrderBy(i=>Distance(x,y,Sites[i])).DefaultIfEmpty(-1).First();
    }
    public static bool Covers(Place mine,Place d){return mine.K==Mine&&Ore(d.K)&&Distance(mine.X,mine.Y,d)<=2;}
    // The mine standing over a deposit, or -1.
    public int MineOver(Place d){return Sites.FindIndex(m=>Covers(m,d));}
    public int Miners(int mine){return People.Count(u=>u.Inside&&u.Job==mine);}
    public int OreLeft(Place mine){return Sites.Where(d=>Covers(mine,d)).Sum(d=>Math.Max(0,d.Left));}
    // Like Fit, but deposits, trees, rocks and bushes under the footprint are allowed: building the mine clears them.
    static bool Wild(int k){return k>=3&&k<=7||Ore(k)||k==Deer;}
    bool FitMine(int x,int y){
        if(World==null&&Sites.Any(a=>a.Foreign!=0&&Distance(x,y,a)<=a.Radius+2))return false;
        if(!CanOwn(x,y)||x<3||x>=W-3||y<3||y>=H-3||Sites.Any(a=>Exists(a)&&!Wild(a.K)&&Distance(x,y,a)<=Span(a)+2))return false;
        if(People.Any(a=>!a.Inside&&Math.Abs(a.X-x)<2.6&&Math.Abs(a.Y-y)<2.6))return false;
        for(int i=x-2;i<=x+2;i++)for(int j=y-2;j<=y+2;j++)if(Riverside(i,j))return false;
        return true;
    }
    // The water and a cell of bank on either side, where nothing is built.
    static bool Riverside(int x,int y){if(Landform>=0){for(int j=y-1;j<=y+1;j++)for(int i=x-1;i<=x+1;i++)if(WetAt(i,j))return true;return false;}double px=PX(x),b=Bank(PY(y));return px>=b-1/Scale&&px<b+6+1/Scale;}
    // A town's builders may also fell the trees on a plot (felling).
    public bool Fit(int x,int y){return Fit(x,y,false);}
    public bool Fit(int x,int y,bool felling){
        if(!CanOwn(x,y)||x<3||x>=W-3||y<3||y>=H-3||Sites.Any(a=>Exists(a)&&!(felling&&a.K>=3&&a.K<=5)&&Distance(x,y,a)<=Span(a)+2))return false;
        if(People.Any(a=>Math.Abs(a.X-x)<2.6&&Math.Abs(a.Y-y)<2.6))return false;
        for(int i=x-2;i<=x+2;i++)for(int j=y-2;j<=y+2;j++)if(Riverside(i,j))return false;
        return true;
    }
    public void Study(int i){
        if(!Learned){Notice="Наука відкривається в академії наук";return;}
        if(Known(i)){Notice="Цю технологію вже відкрито";return;}
        if(!Available(i)){Notice="Спочатку потрібно — "+Missing(i);return;}
        // The towns pay for their science as we do.
        if(!Paid(i)){
            if(!CanAffordStudy){Notice="Дослідження коштує "+StudyPrice+"   •   "+Shortage(StudyFood,StudyWood,0,0,0,StudyGold);return;}
            Food-=StudyFood;Wood-=StudyWood;Gold-=StudyGold;Funded.Add(i);
        }
        Research=i;Note("Дослідження — "+Tech[i]);
    }
    public void Recruit(){Enlist('S');}
    // The swordsman: trained in any barracks without research, cheap and the weakest in a fight.
    public void Draft(){Enlist('W');}
    public const int SwordFood=6,SwordWood=3,SwordHP=70,SwordHit=18,SwordDelay=18;
    public void All(){foreach(var a in People)a.Selected=!a.Soldier;}
    public const int Reach=20;
    static bool Spent(Place a){return (a.K>=3&&a.K<=7||Ore(a.K)||a.K==Deer)&&a.Ready&&a.Left<=0;}
    static int Group(int k){return k>=3&&k<=5?3:k;}
    bool Retarget(Villager u,int k){
        int x=(int)Math.Round(u.X),y=(int)Math.Round(u.Y);
        var near=Enumerable.Range(0,Sites.Count).Where(i=>Sites[i].Source&&(Sites[i].K<8||Minable(Sites[i])||Hunted(Sites[i]))&&Group(Sites[i].K)==Group(k)&&Distance(x,y,Sites[i])<=Reach)
            .OrderBy(i=>Distance(x,y,Sites[i])).ToList();
        var reached=near.Count>1?new bool[W*H]:null;
        // A failed route has already explored every accessible tile.
        for(int n=0;n<near.Count;n++){
            int i=near[n];
            if(n>0&&!CanGather(reached,Sites[i]))continue;
            Idle(u);u.Job=i;if(Route(u,i,reached))return true;
        }
        Idle(u);Notice="Поблизу немає джерела — "+new Place{K=k}.Resource;return false;
    }
    static bool CanGather(bool[] reached,Place a){
        for(int y=Math.Max(0,a.Y-1);y<=Math.Min(H-1,a.Y+1);y++)
            for(int x=Math.Max(0,a.X-1);x<=Math.Min(W-1,a.X+1);x++)
                if(reached[x+y*W])return true;
        return false;
    }
    public enum Duty { Idle, Wood, Stone, Food, Build, Moving, Military }
    public Duty WorkGroup(Villager u){
        if(u.Soldier)return Duty.Military;
        if(u.Carry==0){
            if(u.Job<0)return u.Path.Count==0&&u.Destination==-1?Duty.Idle:Duty.Moving;
            if(!Sites[u.Job].Ready)return Duty.Build;
        }
        int kind=u.Carry>0?u.Kind:Sites[u.Job].K;
        return kind==6||Ore(kind)||kind==Mine?Duty.Stone:kind>=7?Duty.Food:Duty.Wood;
    }
    public bool SelectWorkers(Duty duty){
        if(duty==Duty.Military||!People.Any(u=>WorkGroup(u)==duty))return false;
        foreach(var u in People)u.Selected=WorkGroup(u)==duty;
        return true;
    }
    static void Idle(Villager u){u.Target=-1;u.Path.Clear();u.Destination=-1;u.Job=-1;u.Action=0;u.Chase=false;}
    public void Stop(){
        foreach(var a in People)if(a.Selected)Idle(a);
        foreach(var f in Fleet)if(f.Selected){f.Path.Clear();f.Goal=-1;}
        Note("Зупинено");
    }
    // Every villager without work comes to the heart of the settlement and stays selected for the next order.
    public int Gather(){
        var idle=People.Where(u=>!u.Soldier&&!u.Inside&&WorkGroup(u)==Duty.Idle).ToList();
        if(idle.Count==0){Notice="Вільних мирних немає: усі при ділі";return 0;}
        foreach(var u in People)u.Selected=idle.Contains(u);
        foreach(var f in Fleet)f.Selected=false;
        var home=Sites[0];
        Command(home.X,home.Y+(Exists(home)?home.Radius+2:2),-1);
        Notice="Скликано вільних: "+idle.Count+". Вони вже вибрані: ПКМ — нова робота";
        return idle.Count;
    }
    // The sandbox (god mode): all science is known, stores never run dry, buildings stand at once
    // and anything can be put on the map: people, soldiers and frigates of both sides, trees, rocks, ore and deer.
    [System.ComponentModel.DefaultValue(false)] public bool Sandbox;
    public const int Plenty=99999,GodFoe=-1;
    public static readonly string[] Spawns={"Селянин","Мечник","Списник","Мушкетер","Ворог-мечник","Ворог-списник","Ворог-стрілець","Фрегат","Ворог-фрегат","Дуб","Сосна","Камінь","Ягоди","Мідь","Олово","Олені","Прибрати"};
    public const int SpawnFrigate=7,SpawnCorsair=8,SpawnRemove=16;
    public void Godlike(){
        Sandbox=true;NeedsAcademy=false;Smelted=true;
        for(int i=0;i<Tech.Length;i++)Science[i]=Duration[i];
        Research=-1;Funded.Clear();Refill();
        Notice="Пісочниця: виберіть ліворуч, що поставити, і клацайте ЛКМ на мапі";
    }
    void Refill(){Food=Wood=Stone=Copper=Tin=Bronze=Gold=Planks=Plenty;}
    // The free dry cell nearest to a click, where no one stands; -1 when there is none close by.
    int FreeCell(int x,int y,int reach){
        var grid=Grid();
        for(int r=0;r<=reach;r++)for(int a=x-r;a<=x+r;a++)for(int b=y-r;b<=y+r;b++){
            if(Math.Max(Math.Abs(a-x),Math.Abs(b-y))!=r||a<1||b<1||a>=W-1||b>=H-1||grid[a+b*W])continue;
            int c=a+b*W;if(!People.Concat(Raiders).Any(u=>Cell(u)==c))return c;
        }
        return -1;
    }
    public bool Spawn(int what,int x,int y){
        if(!Sandbox||what<0||what>=Spawns.Length||x<0||y<0||x>=W||y>=H)return false;
        if(what==SpawnRemove)return Remove(x,y);
        if(what==SpawnFrigate||what==SpawnCorsair){
            if(!Water(x,y)||Fleet.Concat(Corsairs).Any(f=>Math.Abs(f.X-x)<2&&Math.Abs(f.Y-y)<2)){Notice="Фрегат ставлять на воду, не впритул до іншого";return false;}
            if(what==SpawnFrigate){Fleet.Add(new Frigate{X=x,Y=y});Note("З'явився фрегат");return true;}
            Corsairs.Add(new Frigate{X=x,Y=y,Angle=180,Origin=GodFoe});Note("З'явився ворожий фрегат. Він іде на ваші кораблі й берег");return true;
        }
        if(what>SpawnCorsair){
            int k=new[]{3,4,6,7,14,15,Deer}[what-SpawnCorsair-1];
            if(Water(x,y)||FreeCell(x,y,0)!=x+y*W||Sites.Any(a=>a.X==x&&a.Y==y)){Notice="Тут зайнято: виберіть вільну клітинку суходолу";return false;}
            Add(k,x,y);Note("З'явилося — "+Names[k]);return true;
        }
        int cell=FreeCell(x,y,4);
        if(cell<0){Notice="Поруч немає вільного місця";return false;}
        Villager u;
        if(what==0)u=new Villager();
        else if(what<4)u=Enlisted("WSM"[what-1]);
        else{char kind="WSM"[what-4];int hp=kind=='W'?SwordHP:100;u=new Villager{Soldier=true,Musket=kind=='M',Sword=kind=='W',HP=hp,MaxHP=hp,Origin=GodFoe};}
        u.X=cell%W;u.Y=cell/W;
        if(u.Origin==GodFoe){u.Angle=-90;Raiders.Add(u);}else People.Add(u);
        Notice="З'явився — "+Spawns[what]+(u.Origin==GodFoe?". Ворог іде на найближчого вашого воїна":"");return true;
    }
    // God's hand takes away a person, a soldier, a frigate, a tree, a heap or a building at the click.
    bool Remove(int x,int y){
        var ship=Fleet.FirstOrDefault(f=>(f.X-x)*(f.X-x)+(f.Y-y)*(f.Y-y)<=4);
        if(ship!=null){Fleet.Remove(ship);Note("Фрегат прибрано");return true;}
        ship=Corsairs.FirstOrDefault(f=>(f.X-x)*(f.X-x)+(f.Y-y)*(f.Y-y)<=4);
        if(ship!=null){Corsairs.Remove(ship);Note("Ворожий фрегат прибрано");return true;}
        int foe=Raiders.FindIndex(e=>(e.X-x)*(e.X-x)+(e.Y-y)*(e.Y-y)<=2.25);
        if(foe>=0){RemoveEnemy(foe);Note("Ворога прибрано");return true;}
        var own=People.Where(u=>!u.Inside&&(u.X-x)*(u.X-x)+(u.Y-y)*(u.Y-y)<=2.25).OrderBy(u=>(u.X-x)*(u.X-x)+(u.Y-y)*(u.Y-y)).FirstOrDefault();
        if(own!=null){
            if(People.Count==1){Notice="Останнього жителя не прибрати";return false;}
            People.Remove(own);Note((own.Soldier?"Воїна":"Жителя")+" прибрано");return true;
        }
        int site=Sites.FindIndex(a=>Exists(a)&&a.Foreign==0&&a!=Sites[0]&&Distance(x,y,a)<=a.Radius);
        if(site<0){Notice="Тут нічого прибрати";return false;}
        var p=Sites[site];string name=Names[p.K];
        if(Demolishable(p)){if(!Demolish(site))return false;}
        else if(Wild(p.K))p.Left=0;
        else{Notice="Цю споруду не прибрати";return false;}
        Notice="Прибрано — "+name;return true;
    }
    // What is missing for a price, as one line: "Бракує 10 деревини, 5 каменю"; null when all is there.
    public string Shortage(int food,int wood,int stone,int planks,int bronze,int gold){
        var lack=new List<string>();
        if(Food<food)lack.Add((food-Food)+" їжі");
        if(Wood<wood)lack.Add((wood-Wood)+" деревини");
        if(Stone<stone)lack.Add((stone-Stone)+" каменю");
        if(Planks<planks)lack.Add((planks-Planks)+" дощок");
        if(Bronze<bronze)lack.Add((bronze-Bronze)+" бронзи");
        if(Gold<gold)lack.Add((gold-Gold)+" монет");
        return lack.Count==0?null:"Бракує "+string.Join(", ",lack.ToArray());
    }
    public string BuildShortage(int k){return Shortage(0,Cost[k],StoneCost(k),0,0,0);}
    public bool Build(int k,int x,int y){
        if(k!=1&&k!=2&&k!=8&&k!=9&&k!=Mine&&k!=Foundry&&k!=Centre&&k!=Academy&&k!=Lodge&&k!=Fishery&&k!=Sawmill&&k!=Market&&k!=Port)return false;
        if(k==Academy&&Sites.Any(a=>a.K==Academy)){Notice="Академія наук уже є";return false;}
        if(k==8&&!Known(0)){Notice="Для млина потрібне рільництво";return false;}
        if(k==Mine&&!Known(12)){Notice="Для копальні потрібне гірництво";return false;}
        if(k==Foundry&&!Known(13)){Notice="Для ливарні потрібне лиття бронзи";return false;}
        if(!Sandbox&&!People.Any(a=>a.Selected&&!a.Soldier)){Notice="Спочатку виберіть будівельників";return false;}
        if(!CanOwn(x,y)){Notice="Ця земля належить іншому місту";return false;}
        if(k==Mine){
            int d=OreAt(x,y);
            if(d<0){Notice="Копальню ставлять на поклад міді чи олова";return false;}
            x=Sites[d].X;y=Sites[d].Y;
            if(!FitMine(x,y)){Notice="Навколо покладу потрібна вільна ділянка 5 × 5";return false;}
            if(Wood<Cost[k]||Stone<StoneCost(k)){Notice=BuildShortage(k);return false;}
            foreach(var a in Sites)if(a.K>=3&&a.K<=7&&Distance(x,y,a)<=2)a.Left=0;
        }else if(k==Port){
            if(!PortPlot(x,y)){Notice="Потрібен вільний рівний берег завширшки 9 клітинок і відкрита вода перед ним";return false;}
            if(Wood<Cost[k]||Stone<StoneCost(k)){Notice=BuildShortage(k);return false;}
            foreach(var a in Sites)if(a.K>=3&&a.K<=7&&Distance(x,y,a)<=PortWing)a.Left=0;
        }else if(!Fit(x,y)){Notice="Потрібна вільна ділянка 5 × 5";return false;}
        else if(k==8&&Fields){
            if(!FieldFree(x,y)){Notice="Млину потрібна вільна суха ділянка 11 × 11 для поля";return false;}
            if(Wood<Cost[k]){Notice=BuildShortage(k);return false;}
            foreach(var a in Sites)if(a.K>=3&&a.K<=7&&Distance(x,y,a)<=FieldReach)a.Left=0;
        }
        if(k==Fishery&&!Shore(x,y)){Notice="Рибальню ставлять на березі річки";return false;}
        if(Wood<Cost[k]||Stone<StoneCost(k)){Notice=BuildShortage(k);return false;}
        Wood-=Cost[k];Stone-=StoneCost(k);Add(k,x,y);Sites.Last().Work=Sandbox?0:BuildWork(k);Pave(Sites.Last());
        if(Sandbox){Note("Збудовано — "+Names[k]);return true;}
        Command(x,y,Sites.Count-1);return true;
    }
    // Own buildings that can be pulled down. The hall stays: everything depends on it.
    public static bool Demolishable(Place a){return a.K==1||a.K==2||a.K==8||a.K==9||a.K==Mine||a.K==Foundry||a.K==Centre||a.K==Academy||a.K==Lodge||a.K==Fishery||a.K==Sawmill||a.K==Market||a.K==Port;}
    public int Refund(Place a,bool stone){int c=stone?StoneCost(a.K):Cost[a.K];return a.Ready?c/2:c;}
    public bool Demolish(int i){
        if(i<0||i>=Sites.Count||!Demolishable(Sites[i])){Notice="Цю споруду не можна знести";return false;}
        var a=Sites[i];
        if(a.K==9&&Sites.Count(b=>b.K==9&&b.Ready)==1&&a.Ready&&QueueSize>0){Notice="Спершу скасуйте найм у казармі";return false;}
        int wood=Refund(a,false),stone=Refund(a,true);
        string name=Names[a.K];
        Raze(i);Wood+=wood;Stone+=stone;
        Note("Знесено — "+name+". Повернуто "+wood+" деревини"+(stone>0?" і "+stone+" каменю":""));return true;
    }
    // A building comes down: its workers go free and ruins stay on the plot.
    void Raze(int i){
        var a=Sites[i];
        if(a.K==Mine)Release(i);
        foreach(var u in People)if(u.Job==i&&u.Carry==0)Idle(u);else if(u.Job==i)u.Job=-1;
        a.Boat=null;a.Stubble=null;a.K=Razed;a.Work=0;a.Queue=0;a.Melt=0;a.Dig=0;a.Rally=-1;a.Harm=0;
        if(PreferredBarracks==i)PreferredBarracks=-1;
    }
    // A raider at the heart of the settlement also batters the nearest own building within reach.
    void Batter(Villager e){
        if(!Hardship)return;
        int x=Cell(e)%W,y=Cell(e)/W,best=-1,near=0;
        for(int i=0;i<Sites.Count;i++){
            var a=Sites[i];if(!Breakable(a))continue;
            int d=Distance(x,y,a)-a.Radius;
            if(d<=4&&(best<0||d<near)){best=i;near=d;}
        }
        if(best<0)return;
        var b=Sites[best];string name=Names[b.K];
        b.Harm+=(BuildWork(b.K)+5)/6;
        if(b.Harm>=BuildWork(b.K)){Raze(best);Note("Ворог зруйнував — "+name);}
        else Notice="Ворог пошкодив — "+name+". Полагодьте її робітниками (ПКМ)";
    }
    // Crowding and hunger make people ill, and the sick pass it on; illness ends in recovery,
    // or in death when there is no food left.
    void Sickness(){
        int locals=People.Count(a=>a.Origin==0);
        var dead=new List<Villager>();
        foreach(var u in People)if(u.Sick>0&&--u.Sick==0){
            if(Food==0&&locals-dead.Count>1)dead.Add(u);else Note("Житель одужав");
        }
        foreach(var u in dead){People.Remove(u);Note("Житель помер від хвороби: не було їжі");}
        if(Tick%100!=0)return;
        int sick=Sick,risk=(locals>Capacity?3:0)+(Food==0?3:0)+sick;
        if(risk>0&&Winter)risk+=2;
        if(risk==0){Contagion=Math.Max(0,Contagion-5);return;}
        Contagion+=risk;
        if(Contagion<ContagionLimit)return;
        Contagion=0;
        var v=People.Where(a=>a.Origin==0&&a.Sick==0&&!a.Inside).OrderBy(a=>a.Soldier?1:0).FirstOrDefault();
        if(v==null)return;
        v.Sick=SickTime;
        Note("Захворів житель"+(locals>Capacity?": тіснота":Food==0?": голод":": зараза від хворих")+". Хворий ходить і працює вдвічі повільніше");
    }
    // The treasury of a new game: every minute the people pay taxes, the army its wages
    // and every building its upkeep. An empty treasury loses soldiers and lets buildings decay.
    [System.ComponentModel.DefaultValue(0)] public int Gold;
    [System.ComponentModel.DefaultValue(1)] public int TaxLevel=1;
    public const int PayTime=600,StartGold=60,Wage=2,RegrowTime=3000,TreeWood=75;
    public static readonly string[] TaxNames={"Низькі","Звичайні","Високі"};
    public static int Upkeep(int k){return k==2||k==Mine||k==Lodge||k==Fishery||k==Sawmill?1:k==Market?2:k==9||k==Foundry||k==Centre?2:k==Academy?3:0;}
    public int Taxes {get{return (TaxLevel+1)*People.Count(a=>a.Origin==0&&!a.Soldier);}}
    public int Wages {get{return Wage*People.Count(a=>a.Origin==0&&a.Soldier);}}
    public int Costs {get{return Sites.Where(a=>Breakable(a)).Sum(a=>Upkeep(a.K));}}
    // Low taxes please the people, high ones anger them.
    public int TaxMood {get{return TaxLevel==0?10:TaxLevel==2?-15:0;}}
    public void SetTaxes(int level){
        TaxLevel=Math.Max(0,Math.Min(2,level));
        Note("Податки: "+TaxNames[TaxLevel].ToLower()+". "+Taxes+" монет за хвилину"+(TaxMood!=0?", задоволеність "+(TaxMood>0?"+":"")+TaxMood+"%":""));
    }
    void Economy(){
        if(!Hardship)return;
        // Felled groves grow back in five minutes, except in winter and where something now stands.
        // The world does it for the groves and herds a town shares with it.
        if(Tick%10==0&&!Winter&&World==null)foreach(var a in Sites){
            if(a.K<3||a.K>5||a.Left>0||(a.Grow+=10)<RegrowTime)continue;
            if(Sites.Any(b=>b!=a&&b.Radius>0&&Exists(b)&&Distance(a.X,a.Y,b)<=Span(b))||People.Any(u=>Cell(u)==a.X+a.Y*W)){a.Grow=RegrowTime-100;continue;}
            a.Left=TreeWood;a.Grow=0;
        }
        // Herds that are still there breed back, except in winter.
        if(Tick%Calving==0&&!Winter&&World==null)foreach(var a in Sites)if(a.K==Deer&&a.Left>0&&a.Left<Herd)a.Left=Math.Min(Herd,a.Left+5);
        if(Tick%PayTime!=0)return;
        Gold+=Taxes;
        int wages=Wages,costs=Costs;
        if(Gold>=wages)Gold-=wages;
        else{
            Gold=0;
            var deserter=People.LastOrDefault(a=>a.Soldier&&a.Origin==0);
            if(deserter!=null){People.Remove(deserter);Note("Солдат дезертирував: у скарбниці немає на платню");}
        }
        if(Gold>=costs){Gold-=costs;return;}
        Gold=0;
        // Unpaid upkeep: the dearest building to keep falls into disrepair.
        int worst=-1;
        for(int i=0;i<Sites.Count;i++)if(Breakable(Sites[i])&&Upkeep(Sites[i].K)>0&&(worst<0||Upkeep(Sites[i].K)>Upkeep(Sites[worst].K)))worst=i;
        if(worst<0)return;
        var b2=Sites[worst];string name=Names[b2.K];
        b2.Harm+=(BuildWork(b2.K)+5)/6;
        if(b2.Harm>=BuildWork(b2.K)){Raze(worst);Note("Без утримання розвалилася — "+name);}
        else Note("Немає грошей на утримання: занепадає — "+name);
    }
    public const int StarveTime=600,MigrateTime=900;
    // Contentment follows food, room and peace; hunger kills, and contentment draws settlers in or drives them away.
    void Livelihood(){
        int locals=People.Count(a=>a.Origin==0);
        if(Food==0&&locals>0&&Sites[0].Ready){
            if(++Hunger>=StarveTime){
                Hunger=0;
                var victim=People.Where(a=>a.Origin==0&&!a.Inside).OrderBy(a=>a.Soldier?1:0).FirstOrDefault();
                if(victim!=null&&locals>1){People.Remove(victim);Note("Житель помер від голоду. Добудьте їжу");}
            }
        }else Hunger=0;
        if(Tick%100==0){
            var needs=Wants();
            int target=40+(needs[0]?30:-30)+(needs[1]?15:-25)-(needs[2]?0:10)-(needs[3]?0:10)+(Hardship?TaxMood:0);
            target=Math.Max(0,Math.Min(100,target));
            Mood+=Math.Sign(target-Mood)*Math.Min(5,Math.Abs(target-Mood));
        }
        if(Hardship)Sickness();
        if(!Sites[0].Ready){Migration=0;return;}
        if(Mood>=80&&Waiting<Capacity&&Food>=People.Count){
            if(++Migration>=MigrateTime){
                int p=Doorstep(Sites[0]);Migration=0;
                if(p>=0){People.Add(new Villager{X=p%W,Y=p/W});Note("Прибув переселенець: у вас добре живеться");}
            }
        }else if(Mood<=25&&locals>1){
            if(++Migration>=MigrateTime*2/3){
                Migration=0;
                var leaver=People.FirstOrDefault(a=>a.Origin==0&&!a.Soldier&&!a.Inside&&a.Carry==0&&a.Job<0)??People.FirstOrDefault(a=>a.Origin==0&&!a.Soldier&&!a.Inside);
                if(leaver!=null){People.Remove(leaver);Note("Житель покинув поселення: бракує їжі чи місця");}
            }
        }else Migration=0;
    }
    bool[] Grid(){
        if(World!=null)return World.Grid();
        var grid=new bool[W*H];
        bool ice=Winter;
        for(int x=0;x<W;x++)for(int y=0;y<H;y++)grid[x+y*W]=Water(x,y)&&!ice;
        foreach(var a in Sites)if(Exists(a))for(int i=-a.Radius;i<=a.Radius;i++)for(int j=-a.Radius;j<=a.Radius;j++)grid[a.X+i+(a.Y+j)*W]=true;
        return grid;
    }
    static int Cell(Villager u){return (int)Math.Round(u.X)+(int)Math.Round(u.Y)*W;}
    bool Route(Villager u,int dest,bool[] reached=null,Place probe=null){
        u.Path.Clear();u.Destination=dest;
        var grid=Grid();var q=new Queue<int>();var prev=new int[grid.Length];
        int start=Cell(u);q.Enqueue(start);grid[start]=true;
        var site=probe??(dest>=0?Sites[dest]:null);
        // Reapers spread over a finished mill's field, each to a ripe cell no one else has taken.
        bool reap=probe==null&&site!=null&&site.K==8&&site.Ready&&site.Harm==0&&site.Foreign==0&&Fields;
        int stubble=-1;
        var reserved=new HashSet<int>();
        if(site!=null&&probe==null)foreach(var b in People)
            if(b!=u&&b.Destination==dest)reserved.Add(b.Path.Count>0?b.Path.Last():Cell(b));
        int fallback=-1;
        var steps=new[]{1,-1,W,-W};
        while(q.Count>0){
            int p=q.Dequeue();
            if(reached!=null)reached[p]=true;
            if(reap){
                if(InField(site,p%W,p/W)){
                    if(reserved.Contains(p)){if(fallback<0)fallback=p;}
                    else if(!Reaped(site,p))return Commit(u,start,p,prev);
                    else if(stubble<0)stubble=p;
                }
            }else if(site==null?p==-dest-2:Distance(p%W,p/W,site)<=site.Radius+1){
                if(probe!=null)return true;
                if(reserved.Contains(p)){if(fallback<0)fallback=p;if(reserved.Count>=8*(site.Radius+1))return Commit(u,start,p,prev);}
                else return Commit(u,start,p,prev);
            }
            foreach(int d in steps){
                int b=p+d;
                if(b<0||b>=grid.Length||grid[b]||Math.Abs(p%W-b%W)>1)continue;
                grid[b]=true;prev[b]=p;q.Enqueue(b);
            }
        }
        if(stubble>=0)return Commit(u,start,stubble,prev);
        if(fallback>=0)return Commit(u,start,fallback,prev);
        if(probe!=null)return false;
        Idle(u);Notice="Шлях перекрито";return false;
    }
    bool Commit(Villager u,int start,int p,int[] prev){
                var path=new Stack<int>();
                while(p!=start){path.Push(p);p=prev[p];}
                u.Path=new Queue<int>(path);return true;
    }
    void Return(Villager u){
        var stores=Enumerable.Range(0,Sites.Count).Where(i=>(Sites[i].K==0&&HasHall||Sites[i].K==2)&&Sites[i].Ready).ToList();
        if(stores.Count>1){int near=Nearest(u,stores);if(near>=0){Route(u,near);return;}}
        int best=Sites.Select((a,i)=>i).Where(i=>(Sites[i].K==0&&HasHall||Sites[i].K==2)&&Sites[i].Ready)
            .OrderBy(i=>Math.Abs(u.X-Sites[i].X)+Math.Abs(u.Y-Sites[i].Y)).DefaultIfEmpty(0).First();
        // With no storehouse yet the haul is carried to the camp, where the hall used to stand.
        Route(u,best);
    }
    // The store first reached on foot, not the nearest as the crow flies: a river or a wood may lie between.
    int Nearest(Villager u,List<int> stores){
        var grid=Grid();var q=new Queue<int>();int start=Cell(u);q.Enqueue(start);grid[start]=true;
        while(q.Count>0){
            int p=q.Dequeue();
            foreach(int i in stores)if(Distance(p%W,p/W,Sites[i])<=Sites[i].Radius+1)return i;
            foreach(int b in new[]{p+1,p-1,p+W,p-W}){
                if(b<0||b>=grid.Length||grid[b]||Math.Abs(p%W-b%W)>1)continue;
                grid[b]=true;q.Enqueue(b);
            }
        }
        return -1;
    }
    void Stock(Villager u){
        if(u.Kind==6)Stone+=u.Carry;else if(u.Kind==14)Copper+=u.Carry;else if(u.Kind==15)Tin+=u.Carry;else if(u.Kind>=7)Food+=u.Carry;else Wood+=u.Carry;
        u.Carry=0;
    }
    public void Command(int x,int y,int site){
        if(x<0||x>=W||y<0||y>=H)return;
        if(Selected==0){Notice="Виберіть людей лівою кнопкою";return;}
        if(site<0)site=FieldAt(x,y);
        // Ore under a mine is dug from inside it.
        if(site>=0&&Sites[site].Foreign!=0)site=-1;
        if(site>=0&&Ore(Sites[site].K)&&MineOver(Sites[site])>=0&&Sites[MineOver(Sites[site])].Ready)site=MineOver(Sites[site]);
        bool mining=site>=0&&Sites[site].K==Mine&&Sites[site].Ready&&Sites[site].Harm==0;
        if(mining&&OreLeft(Sites[site])==0){Notice="Поклад під копальнею вичерпано";return;}
        if(site>=0&&Sites[site].Ready&&!Sites[site].Source&&!mining&&!(Sites[site].Harm>0&&Breakable(Sites[site])))site=-1;
        if(site>=0&&Ore(Sites[site].K)&&!Minable(Sites[site])){
            Notice=Known(12)?"Біля покладу потрібна готова копальня (9)":"Для видобутку руди дослідіть гірництво";return;
        }
        if(site>=0&&Sites[site].K==Deer&&!Hunted(Sites[site])){Notice="Для полювання потрібна мисливська хижа неподалік (=)";return;}
        var grid=Grid();int assigned=0;
        int crew=mining?Miners(site)+People.Count(b=>!b.Inside&&b.Job==site&&!b.Selected):0;
        foreach(var u in People.Where(a=>a.Selected)){
            if(site>=0&&u.Soldier)continue;
            if(u.Inside)Leave(u);
            if(mining&&crew>=MineCrew){Notice="Копальня повна: до "+MineCrew+" гірників";continue;}
            if(mining)crew++;
            Idle(u);u.Job=site;
            if(u.Carry>0){Return(u);assigned++;continue;}
            if(site>=0){if(Route(u,site))assigned++;continue;}
            int p=-1;
            for(int r=0;r<9&&p<0;r++)for(int a=x-r;a<=x+r&&p<0;a++)for(int b=y-r;b<=y+r;b++)
                if(a>=0&&a<W&&b>=0&&b<H&&!grid[a+b*W]){p=a+b*W;break;}
            if(p>=0&&Route(u,-p-2)){grid[p]=true;assigned++;}
        }
        if(assigned>0)Note((site<0?"Рух":Sites[site].Harm>0&&Breakable(Sites[site])?"Ремонт — "+Names[Sites[site].K]:(Sites[site].Ready?"Збір — "+Sites[site].Resource:"Будівництво — "+Names[Sites[site].K]))+"   ("+assigned+")");
        else Notice="Немає доступних виконавців або шляху";
    }
    // A miner steps out of the mine onto a free cell beside it.
    void Leave(Villager u){
        if(!u.Inside)return;
        u.Inside=false;
        // A miner stands on the mine's centre cell, which finds the mine even after the order was dropped.
        int mine=Sites.FindIndex(m=>m.K==Mine&&m.X==(int)Math.Round(u.X)&&m.Y==(int)Math.Round(u.Y));
        int p=mine>=0?Doorstep(Sites[mine]):-1;
        if(p>=0){u.X=p%W;u.Y=p/W;}
        Idle(u);
    }
    public int Release(int mine){
        int n=0;foreach(var u in People.Where(b=>b.Inside&&b.Job==mine).ToList()){Leave(u);n++;}
        if(n>0)Note("З копальні вийшли гірники ("+n+")");return n;
    }
    void Mining(){
        for(int i=0;i<Sites.Count;i++){
            var m=Sites[i];if(m.K!=Mine||!m.Ready)continue;
            int n=Miners(i);if(n==0)continue;
            m.Dig+=n;int need=Known(1)?DigTime*5/6:DigTime;
            while(m.Dig>=need){
                m.Dig-=need;
                var d=Sites.FirstOrDefault(o=>Covers(m,o)&&o.Left>0);
                if(d==null){m.Dig=0;Release(i);Note("Поклад під копальнею вичерпано");break;}
                d.Left--;if(d.K==14)Copper++;else Tin++;
            }
        }
    }
    public int QueueSize,Training,Hall=500,Waves;
    public List<Villager> Raiders=new List<Villager>();
    public int Form(int x,int y,bool column){return Formation(x,y,column,null);}
    public void PreviewFormation(int x,int y,bool column,List<int> cells){
        cells.Clear();
        Formation(x,y,column,cells);
    }
    int Formation(int x,int y,bool column,List<int> preview){
        var army=People.Where(u=>u.Selected&&u.Soldier).ToList();
        if(army.Count==0){if(preview==null)Notice="Виберіть воїнів для шикування";return 0;}
        if(x<0||x>=W||y<0||y>=H){if(preview==null)Notice="Ціль за межами карти";return 0;}
        var grid=Grid();int target=x+y*W;
        if(grid[target]){if(preview==null)Notice="Ціль недоступна для шикування";return 0;}
        var dist=new int[W*H];for(int i=0;i<dist.Length;i++)dist[i]=-1;
        var steps=new[]{1,-1,W,-W};var order=new List<int>{target};dist[target]=0;
        for(int h=0;h<order.Count;h++){
            int p=order[h];
            foreach(int d in steps){
                int q=p+d;
                if(q<0||q>=grid.Length||grid[q]||dist[q]>=0||Math.Abs(p%W-q%W)>1)continue;
                dist[q]=dist[p]+1;order.Add(q);
            }
        }
        var busy=new HashSet<int>(People.Where(u=>!(u.Selected&&u.Soldier)).Select(Cell));
        Func<int,bool> free=p=>dist[p]>=0&&dist[p]<=Math.Max(Math.Abs(p%W-x),Math.Abs(p/W-y))+4&&!busy.Contains(p);
        double cx=army.Average(u=>u.X),cy=army.Average(u=>u.Y);
        int fx=1,fy=0;
        if(Math.Abs(x-cx)<Math.Abs(y-cy)){fx=0;fy=y>=cy?1:-1;}else if(x<cx)fx=-1;
        int width=column?Math.Min(army.Count,2):Math.Min(army.Count,10);
        var spears=army.Where(u=>!u.Musket).ToList();var guns=army.Where(u=>u.Musket).ToList();
        var slots=new List<int>();var kinds=new List<bool>();int rank=0;
        foreach(var group in new[]{spears,guns}){
            for(int n=0;n<group.Count;rank++){
                int row=Math.Min(width,group.Count-n);
                for(int i=0;i<row;i++,n++){
                    int side=i-(row-1)/2,sx=x-fx*rank-fy*side,sy=y-fy*rank+fx*side;
                    slots.Add(sx>=0&&sx<W&&sy>=0&&sy<H&&free(sx+sy*W)?sx+sy*W:-1);kinds.Add(group==guns);
                }
            }
        }
        var used=new HashSet<int>(slots.Where(p=>p>=0));int spare=0;
        for(int i=0;i<slots.Count;i++)if(slots[i]<0){
            while(spare<order.Count&&(used.Contains(order[spare])||!free(order[spare])))spare++;
            if(spare<order.Count){slots[i]=order[spare];used.Add(order[spare]);}
        }
        if(preview!=null){
            foreach(int p in slots)if(p>=0)preview.Add(p);
            return preview.Count;
        }
        int placed=0;double angle=Math.Atan2(fx,-fy)*180/Math.PI;
        for(int i=0;i<slots.Count;i++){
            if(slots[i]<0)continue;
            var pool=kinds[i]?guns:spears;int p=slots[i];
            var u=pool.OrderBy(v=>Math.Max(Math.Abs(v.X-p%W),Math.Abs(v.Y-p/W))).First();pool.Remove(u);
            Idle(u);u.Angle=angle;
            if(Cell(u)==p||Route(u,-p-2))placed++;
        }
        foreach(var u in spears.Concat(guns))Idle(u);
        if(placed==army.Count)Note((column?"Колона":"Лінія")+"   ("+placed+")");
        else Note("Неповне шикування — "+placed+" з "+army.Count);
        return placed;
    }
    public void Muster(){foreach(var u in People)u.Selected=u.Soldier;Notice="Вибрано військо";}
    public void Dismiss(){
        int n=People.RemoveAll(u=>u.Selected&&u.Soldier);
        if(n>0)Note("Розпущено воїнів — "+n);else Notice="Виберіть воїнів для розпуску";
    }
    // Earlier saves have only QueueSize and contain musketeers exclusively.
    public string TrainingOrder="";
    public bool HasBarracks {get{return Sites.Any(a=>a.K==9&&a.Ready);}}
    public bool SpearFirst {get{return NextUnit=='S';}}
    // The kind at the head of the queue: M musketeer, S spearman, W swordsman.
    public char NextUnit {get{return QueueSize>0&&TrainingOrder.Length>0?TrainingOrder[0]:'M';}}
    public string UnitName(char kind){return kind=='S'?"Списник":kind=='W'?"Мечник":Known(9)?"Стрілець":"Мушкетер";}
    static int UnitFood(char kind){return kind=='M'?12:kind=='W'?SwordFood:10;}
    // What a soldier of this kind still lacks, or null: the tile of a unit the stores cannot pay for is faded.
    public string UnitShortage(char kind){return Shortage(UnitFood(kind),UnitWood(kind),0,0,kind=='S'?1:0,0);}
    static int UnitWood(char kind){return kind=='M'?5:kind=='W'?SwordWood:4;}
    Villager Enlisted(char kind){
        int hp=kind=='W'?SwordHP:100;
        return new Villager{Soldier=true,Musket=kind=='M',Sword=kind=='W',HP=hp,MaxHP=hp};
    }
    public void Hire(){Enlist('M');}
    void Enlist(char kind){
        bool gun=kind=='M';
        if(kind!='W'&&!Known(gun?7:2)){Notice=gun?"Для найму дослідіть порох (5)":"Потрібні бронзові списи";return;}
        if(!HasBarracks){Notice="Спочатку збудуйте казарму (6)";return;}
        if(Waiting>=Capacity){Notice="Потрібне додаткове житло";return;}
        int food=UnitFood(kind),wood=UnitWood(kind),bronze=kind=='S'?1:0;
        if(Food<food||Wood<wood||Bronze<bronze){Notice="Потрібно "+food+" їжі, "+wood+" деревини"+(bronze>0?" та 1 бронза":"");return;}
        Food-=food;Wood-=wood;Bronze-=bronze;
        TrainingOrder+=kind;QueueSize++;
        Note(gun?"Мушкетер у черзі":kind=='W'?"Мечник у черзі":"Списник у черзі");
    }
    // Orders a peasant at the hall or a town centre.
    public bool Train(int site){
        if(site<0||site>=Sites.Count||!Trains(Sites[site])){Notice="Селян навчають у залі або в центрі міста";return false;}
        var a=Sites[site];
        if(a.Queue>=PeasantQueue){Notice="Черга повна — не більше "+PeasantQueue;return false;}
        if(Waiting>=Capacity){Notice="Потрібне додаткове житло";return false;}
        if(Food<PeasantFood){Notice="Потрібно "+PeasantFood+" їжі";return false;}
        Food-=PeasantFood;a.Queue++;Note("Селянин у черзі — "+Names[a.K]);return true;
    }
    public bool CancelTrain(int site){
        if(site<0||site>=Sites.Count||Sites[site].Queue<=0){Notice="Черга порожня";return false;}
        var a=Sites[site];if(--a.Queue==0)a.Birth=0;Food+=PeasantFood;
        Note("Навчання скасовано. Повернуто "+PeasantFood+" їжі");return true;
    }
    public bool CancelHire(){
        if(QueueSize<=0){Notice="Черга найму порожня";return false;}
        char kind=TrainingOrder[QueueSize-1];bool spear=kind=='S';
        int food=UnitFood(kind),wood=UnitWood(kind);
        TrainingOrder=TrainingOrder.Substring(0,--QueueSize);
        Food+=food;Wood+=wood;if(spear)Bronze++;if(QueueSize==0)Training=0;
        Note("Найм скасовано. Повернуто "+food+" їжі та "+wood+" деревини"+(spear?" і 1 бронзу":""));return true;
    }
    public const int RallyReach=8;
    public int PreferredBarracks=-1;
    public bool AssignRally(int site,int x,int y){
        if(!SetRally(site,x,y))return false;
        PreferredBarracks=site;
        return true;
    }
    public bool SetRally(int site,int x,int y){
        if(site<0||site>=Sites.Count||Sites[site].K!=9||!Sites[site].Ready){Notice="Прапор можна поставити лише для готової казарми";return false;}
        if(x<0||x>=W||y<0||y>=H){Notice="Прапор за межами карти";return false;}
        Sites[site].Rally=x+y*W;Note("Точку збору казарми встановлено");return true;
    }
    public bool ClearRally(int site){
        if(site<0||site>=Sites.Count||Sites[site].K!=9||Sites[site].Rally<0){Notice="У казарми немає точки збору";return false;}
        if(PreferredBarracks==site)PreferredBarracks=-1;
        Sites[site].Rally=-1;Note("Точку збору казарми прибрано");return true;
    }
    // Path from the gate to the closest free cell near the flag, or null to use the 0.15 exit.
    List<int> RallyPath(Place hall,int from,bool[] taken){
        if(hall.Rally<0)return null;
        var grid=Grid();int fx=hall.Rally%W,fy=hall.Rally/W,best=-1,score=int.MaxValue;
        var prev=new Dictionary<int,int>();prev[from]=from;
        var queue=new Queue<int>();queue.Enqueue(from);
        var directions=new[]{1,-1,W,-W};
        while(queue.Count>0){
            int p=queue.Dequeue(),d=Math.Max(Math.Abs(p%W-fx),Math.Abs(p/W-fy));
            if(p!=from&&d<=RallyReach&&d<score&&!taken[p]){best=p;score=d;if(d==0)break;}
            foreach(int s in directions){
                int b=p+s;
                if(b<0||b>=W*H||Math.Abs(b%W-p%W)>1||grid[b]||prev.ContainsKey(b))continue;
                prev[b]=p;queue.Enqueue(b);
            }
        }
        if(best<0){Note("Прапор недосяжний — новобранець чекає біля воріт");return null;}
        taken[best]=true;
        var path=new List<int>();
        for(int c=best;c!=from;c=prev[c])path.Add(c);
        path.Reverse();return path;
    }
    bool MarchOut(Place hall,int side,bool[] blocked){
        int y=hall.Y+side*3,x=hall.X;
        if(y<0||y>=H||blocked[x+y*W])return false;
        // Search outward from the gate. Keep the threshold clear for the next recruit.
        int gate=x+y*W;
        var rally=RallyPath(hall,gate,blocked);
        if(rally!=null){
            var r=Enlisted(NextUnit);r.X=x;r.Y=hall.Y+side*1.65;r.Angle=side>0?180:0;r.Destination=-rally[rally.Count-1]-2;
            r.Path.Enqueue(gate);foreach(int c in rally)r.Path.Enqueue(c);People.Add(r);return true;
        }
        var queue=new Queue<int>();var prev=new Dictionary<int,int>();
        prev[gate]=gate;queue.Enqueue(gate);int fallback=-1;
        int[] directions={side*W,1,-1,-side*W};
        while(queue.Count>0||fallback>=0){
            int p=queue.Count>0?queue.Dequeue():fallback;
            int reach=Math.Abs(p%W-x)+Math.Abs(p/W-y);
            if(reach>=4||p==fallback){
                var u=Enlisted(NextUnit);u.X=x;u.Y=hall.Y+side*1.65;u.Angle=side>0?180:0;u.Destination=-p-2;
                var path=new Stack<int>();
                for(int c=p;c!=gate;c=prev[c])path.Push(c);
                path.Push(gate);u.Path=new Queue<int>(path);People.Add(u);return true;
            }
            if(reach>=2)fallback=p;
            foreach(int d in directions){
                int b=p+d;
                if(b<0||b>=W*H||Math.Abs(b%W-p%W)>1||blocked[b]||prev.ContainsKey(b))continue;
                prev[b]=p;queue.Enqueue(b);
            }
        }
        return false;
    }
    void Train(){
        if(QueueSize==0||++Training<TrainTime)return;
        var blocked=Grid();
        foreach(var u in People.Concat(Raiders)){
            blocked[Cell(u)]=true;
            if(u.Path.Count>0)blocked[u.Path.Last()]=true;
        }
        foreach(var a in Sites.Where(t=>t.K==9&&t.Ready).OrderByDescending(t=>PreferredBarracks>=0&&PreferredBarracks<Sites.Count&&t==Sites[PreferredBarracks])){
            if(!MarchOut(a,1,blocked)&&!MarchOut(a,-1,blocked))continue;
            Note(UnitName(NextUnit)+" вийшов із казарми. G — вибрати військо");
            TrainingOrder=TrainingOrder.Substring(1);Training=0;QueueSize--;return;
        }
        Training=TrainTime-1;Notice="Звільніть вихід із казарми";
    }
    public const int HallMax=500,RepairStep=100,RepairBlock=20,RepairReach=8;
    public class Repair {
        public int Amount,Wood,Stone;
        public string Reason;
        public bool Ready {get{return Reason==null;}}
    }
    // Price of the next repair without spending anything: up to 100 points, 2 timber and 1 stone per started 20.
    public Repair QuoteRepair(){
        var q=new Repair();var hall=Sites[0];
        if(Hall>=HallMax){q.Reason="Зала ціла — ремонт не потрібен";return q;}
        if(Raiders.Any(e=>(e.X-hall.X)*(e.X-hall.X)+(e.Y-hall.Y)*(e.Y-hall.Y)<=RepairReach*RepairReach)){q.Reason="Ворог біля зали — ремонт неможливий";return q;}
        int need=Math.Min(RepairStep,HallMax-Hall),blocks=(need+RepairBlock-1)/RepairBlock;
        int paid=Math.Min(blocks,Math.Min(Wood/2,Stone));
        if(paid==0){q.Reason=Wood<2?"Бракує деревини для ремонту":"Бракує каменю для ремонту";return q;}
        q.Amount=Math.Min(need,paid*RepairBlock);q.Wood=2*paid;q.Stone=paid;return q;
    }
    public bool RepairHall(){
        var q=QuoteRepair();
        if(!q.Ready){Notice=q.Reason;return false;}
        Wood-=q.Wood;Stone-=q.Stone;Hall+=q.Amount;
        Note("Залу відремонтовано: +"+q.Amount+" міцності за "+q.Wood+" деревини та "+q.Stone+" каменю");return true;
    }
    public void Raid(){
        if(Raiders.Count>0){Notice="Напад уже триває";return;}
        if(Towns.Any(t=>t.Status==Treaty.War)){Notice="Тренування недоступне під час війни";return;}
        if(!People.Any(u=>u.Soldier)){Notice="Спочатку підготуйте військо";return;}
        var grid=Grid();
        for(int i=0;i<35&&Raiders.Count<Math.Min(3+Waves,9);i++){
            int x=GateX-2+i/5,y=FordA-2+i%5;
            if(grid[x+y*W]||People.Any(u=>Cell(u)==x+y*W))continue;
            var enemy=new Villager{X=x,Y=y,Musket=true,Soldier=true,Angle=-90};
            if(Route(enemy,0))Raiders.Add(enemy);
        }
        if(Raiders.Count==0){Notice=Landform<0?"Немає шляху від броду":"Немає шляху зі сходу";return;}
        Hall=500;Note("Напад зі сходу! Захистіть залу");
    }
    public void Focus(Villager enemy){
        foreach(var u in People)if(u.Selected&&u.Soldier){Idle(u);u.Target=Raiders.IndexOf(enemy);}
        Notice="Військо зосередить вогонь у межах дальності";
    }
    static double Range(Villager a,Villager b){
        double x=a.X-b.X,y=a.Y-b.Y;return x*x+y*y;
    }
    // The arms of a soldier, the same on both sides: a musket reaches ten cells, thirteen with rifling
    // (9), and hits for 37, 55 with rifling; a spearman's stab reaches two cells and hits for 45,
    // 65 with iron heads (5); a swordsman's for SwordHit. The science is his own town's, none for a
    // town without an economy of its own. Raiders of no town, as in the drill, carry the old short
    // muskets: six cells' reach, 28 a hit, 36 ticks to reload.
    public static double ArmReach(Settlement school,Villager u){return u.Musket?(school==null?64:school.Known(9)?169:100):4;}
    static int Blow(Settlement school,Villager u){
        return u.Musket?(school==null?28:school.Known(9)?55:37):u.Sword?SwordHit:(school!=null&&school.Known(5)?65:45);
    }
    // A musket reloads in 32 ticks, 24 with rifling; a swordsman swings every SwordDelay, a spearman every 9.
    public static int Pause(Settlement school,Villager u){return u.Musket?(school==null?36:school.Known(9)?24:32):u.Sword?SwordDelay:9;}
    static void Strike(Settlement school,Villager u,Villager target){Fire(u,target,Blow(school,u),Pause(school,u));}
    // Whose science arms a soldier: an enemy's is his town's, ours and our allies' are ours.
    public Settlement SchoolOf(Villager u){
        if(!Raiders.Contains(u))return this;
        return u.Origin>0&&u.Origin<=Towns.Count?Towns[u.Origin-1].Village:null;
    }
    static void Fire(Villager u,Villager target,int hit,int delay){
        u.Angle=Math.Atan2(target.X-u.X,u.Y-target.Y)*180/Math.PI;
        if(u.Reload==0){target.Damage+=hit;u.Reload=delay;}
    }
    // One step of a raider along its path; false, without a step, when a building now stands on the next cell.
    bool March(Villager e){
        int p=e.Path.Peek();
        if(Sites.Any(a=>a.Radius>0&&Exists(a)&&Distance(p%W,p/W,a)<=a.Radius))return false;
        double dx=p%W-e.X,dy=p/W-e.Y,d=Math.Sqrt(dx*dx+dy*dy);
        e.Angle=Math.Atan2(dx,-dy)*180/Math.PI;
        if(d<=.2){e.X=p%W;e.Y=p/W;e.Path.Dequeue();}else{e.X+=dx*.2/d;e.Y+=dy*.2/d;}
        return true;
    }
    void Defense(){
        Train();
        foreach(var a in People)if(a.Reload>0)a.Reload--;
        Broadsides();
        if(Raiders.Count==0){Toll(People.Where(u=>u.Soldier).ToList());return;}
        bool exercise=Raiders.Any(e=>e.Origin==0);
        var army=People.Where(u=>u.Soldier).ToList();
        // Our soldiers fight by the same rules as the enemy's: the same reach, blows and reload for the
        // same arms and science. A spearman or swordsman at rest runs at a foe within eight cells, as
        // theirs do, and on the march he still strikes back at one within arm's length.
        foreach(var u in army){
            if(u.Inside)continue;
            double r=ArmReach(this,u);
            var t=u.Target>=0&&u.Target<Raiders.Count?Raiders[u.Target]:null;
            if(t==null||Range(u,t)>r)t=Raiders.OrderBy(z=>Range(u,z)).First();
            bool walking=u.Path.Count>0&&!u.Chase;
            if(Range(u,t)<=r&&(!walking||!u.Musket)){Strike(this,u,t);if(u.Chase){u.Path.Clear();u.Destination=-1;}continue;}
            if(u.Musket||walking||Range(u,t)>64)continue;
            int at=Cell(t);
            if(u.Path.Count==0||Math.Abs(u.Path.Last()%W-at%W)+Math.Abs(u.Path.Last()/W-at/W)>2){
                int target=u.Target;
                if(Route(u,-at-2)){u.Chase=true;u.Target=target;}
            }
        }
        foreach(var e in Raiders){
            if(e.Reload>0)e.Reload--;
            var near=army.Where(u=>!u.Inside).OrderBy(u=>Range(e,u)).FirstOrDefault();
            // The arms and the science of the town the soldier came from, as for ours.
            var home=e.Origin>0&&e.Origin<=Towns.Count?Towns[e.Origin-1]:null;
            var school=home!=null&&home.Village!=null?home.Village:null;
            double reach=ArmReach(school,e);
            var ship=Fleet.OrderBy(f=>f.Range(e)).FirstOrDefault();
            if(e.Musket&&ship!=null&&ship.Range(e)<=reach&&(near==null||ship.Range(e)<Range(e,near))){
                e.Angle=Math.Atan2(ship.X-e.X,e.Y-ship.Y)*180/Math.PI;
                if(e.Reload==0){ship.HP-=Blow(school,e);e.Reload=Pause(school,e);}
                continue;
            }
            if(e.Musket&&near!=null&&Range(e,near)<=reach){Strike(school,e,near);continue;}
            // A spearman stabs at arm's length, with iron heads once his town has them, and charges
            // a soldier who comes within eight cells.
            if(!e.Musket&&near!=null&&Range(e,near)<=reach){Strike(school,e,near);e.Path.Clear();continue;}
            if(!e.Musket&&near!=null&&Range(e,near)<=64){
                int at=Cell(near),job=e.Job;
                if(e.Path.Count==0||e.Path.Last()!=at)Route(e,-at-2);
                e.Job=job;
                if(e.Path.Count>0&&!March(e))e.Path.Clear();
                continue;
            }
            // A foe from the sandbox hunts the nearest soldier wherever he is, and stands when there is none.
            if(e.Origin==GodFoe){
                if(near==null){e.Path.Clear();continue;}
                int at=Cell(near);
                if(e.Path.Count==0||Math.Abs(e.Path.Last()%W-at%W)+Math.Abs(e.Path.Last()/W-at/W)>2)Route(e,-at-2);
                if(e.Path.Count>0&&!March(e))e.Path.Clear();
                continue;
            }
            // The garrison walks to its post in front of the fortress and holds it.
            if(e.Guard){if(e.Path.Count>0&&!March(e))e.Path.Clear();continue;}
            // A counterattack holds its stronghold; every other raider goes for the hall.
            int goal=e.Job>=0&&e.Job<Sites.Count?e.Job:0;
            if(goal>0){
                if(Distance(Cell(e)%W,Cell(e)/W,Sites[goal])<=Sites[goal].Radius+2){e.Path.Clear();continue;}
                // A failed route clears the order, so the goal is set again either way.
                if(e.Path.Count==0&&!Route(e,goal)){e.Job=goal;continue;}
                e.Job=goal;
            }
            else if(Distance(Cell(e)%W,Cell(e)/W,Sites[0])<=5){
                e.Angle=Math.Atan2(Sites[0].X-e.X,e.Y-Sites[0].Y)*180/Math.PI;
                if(e.Reload==0){Hall-=50;e.Reload=36;Batter(e);}continue;
            }
            if(e.Path.Count==0&&!Route(e,goal))continue;
            if(goal>0)e.Job=goal;
            if(e.Path.Count==0)continue;
            if(!March(e)){Route(e,goal);if(goal>0)e.Job=goal;}
        }
        Toll(army);
        if(Hall<=0){
            Raiders.Clear();foreach(var u in army)u.Target=-1;
            Hall=500;Waves=0;Food=Math.Max(0,Food-20);Wood=Math.Max(0,Wood-20);
            Note((HasHall?"Залу":"Поселення")+" пограбовано. Втрачено до 20 їжі та 20 деревини");
        }else if(exercise&&!Raiders.Any(e=>e.Origin==0)){Waves++;Hall=500;Note("Оборона успішна! Відбито нападів — "+Waves);}
    }
    // The wounds of the tick: the fallen leave the field and sunk ships the water.
    void Toll(List<Villager> army){
        foreach(var u in army.Concat(Raiders)){u.HP-=u.Damage;u.Damage=0;}
        People.RemoveAll(u=>u.Soldier&&u.HP<=0);
        if(Fleet.RemoveAll(f=>f.HP<=0)>0)Note("Фрегат потоплено");
        foreach(var c in Corsairs.Where(c=>c.HP<=0).ToList()){
            if(c.Origin>0&&c.Origin<=Towns.Count){var t=Towns[c.Origin-1];t.Losses++;t.Shipyard=Tick+CorsairDelay;}
            Corsairs.Remove(c);Note("Ворожий фрегат потоплено");
        }
        for(int i=Raiders.Count-1;i>=0;i--)if(Raiders[i].HP<=0){
            int origin=Raiders[i].Origin;if(origin>0&&origin<=Towns.Count)Towns[origin-1].Losses++;
            RemoveEnemy(i);
        }
    }
    void Seasonal(){
        if(Winter){Note(Landform<0?"Зима: річка замерзла. Її можна перейти будь-де, і ворог теж":"Зима: вода замерзла. Її можна перейти будь-де, і ворог теж");return;}
        if(Season!=0){Note(Seasons[Season]);return;}
        Note("Весна: лід скресає. Переправа знову лише бродами");
        foreach(var a in Sites)a.Stubble=null;
        // Whoever is on the ice steps onto the nearer bank, and every march is planned again without the ice.
        foreach(var u in People.Concat(Raiders)){
            if(u.Inside)continue;
            int x=(int)Math.Round(u.X),y=(int)Math.Round(u.Y);
            if(Landform>=0&&Water(x,y)){int p=Ashore(x,y);u.X=p%W;u.Y=p/W;u.Path.Clear();}
            else if(Water(x,y)){
                int left=x,right=x;while(left>0&&Water(left,y))left--;while(right<W-1&&Water(right,y))right++;
                u.X=x-left<=right-x?left:right;u.Path.Clear();
            }
            if(u.Destination!=-1&&(u.Path.Count>0||Water(x,y))){int job=u.Job;Route(u,u.Destination);if(Raiders.Contains(u))u.Job=job;}
        }
    }
    // The free cell closest to a building, where a newcomer appears.
    int Doorstep(Place a){
        var grid=Grid();
        return Enumerable.Range(0,grid.Length).Where(i=>!grid[i]&&!People.Any(u=>Cell(u)==i)).OrderBy(i=>Distance(i%W,i/W,a)).DefaultIfEmpty(-1).First();
    }
    public const int BoatPrice=20,BoatCatch=5,TripTime=200,RowTicks=8;
    // Only the clock is saved. Rebuild the water route from the same coastline on load.
    public class FishingBoat {
        public int Tick,Trips;
        [XmlIgnore] public int[] Route;
        public int Sailing {get{return (Route.Length-1)*RowTicks;}}
        public string State {get{return Tick<Sailing?"До місця лову":Tick<TripTime-Sailing?"Рибалить":"До порту";}}
        public void Position(double fraction,out double x,out double y,out double angle){
            double time=Math.Min(TripTime,Tick+fraction);
            bool back=time>=TripTime-Sailing;
            double distance=Math.Min(Sailing,back?TripTime-time:time)/RowTicks;
            int i=Math.Min(Route.Length-2,(int)distance);
            int a=Route[i],b=Route[i+1],dx=b%W-a%W,dy=b/W-a/W;
            x=a%W+(distance-i)*dx;y=a/W+(distance-i)*dy;
            angle=Math.Atan2(dy,dx)*180/Math.PI+(back?180:0);
        }
    }
    // Start between the jetties. Search connected water only, favouring open water
    // straight ahead. On a narrow river follow the bank once clear of the piers.
    static int[] FishingRoute(Place port){
        int d=PortFacing(port.X,port.Y);
        if(d<0)return null;
        int dx=d==1?1:d==3?-1:0,dy=d==0?-1:d==2?1:0;
        int start=port.X+dx*4+(port.Y+dy*4)*W;
        var prev=new int[W*H];var depth=new int[W*H];
        var queue=new Queue<int>();queue.Enqueue(start);prev[start]=start+1;
        int best=start,score=0;
        int[] steps={dx+dy*W,-dy+dx*W,dy-dx*W,-dx-dy*W};
        while(queue.Count>0){
            int cell=queue.Dequeue();
            if(depth[cell]>=11)continue;
            foreach(int step in steps){
                int next=cell+step,x=next%W,y=next/W;
                if(next<0||next>=prev.Length||Math.Abs(x-cell%W)>1||prev[next]!=0||!Water(x,y))continue;
                int forward=(x-port.X)*dx+(y-port.Y)*dy;
                int side=Math.Abs((x-port.X)*dy-(y-port.Y)*dx);
                if(forward<5||forward<=7&&side>0&&side<5)continue;
                prev[next]=cell+1;depth[next]=depth[cell]+1;queue.Enqueue(next);
                int value=forward*3+side;
                if(value>score){score=value;best=next;}
            }
        }
        if(best==start)return null;
        var path=new int[depth[best]+1];
        for(int i=path.Length-1;i>=0;i--){path[i]=best;best=prev[best]-1;}
        return path;
    }
    public bool BuyBoat(int site){
        if(site<0||site>=Sites.Count)return false;
        var a=Sites[site];
        if(a.K!=Port||!a.Ready||a.Harm>0||a.Boat!=null)return false;
        if(Gold<BoatPrice){Notice="Човен коштує "+BoatPrice+" монет";return false;}
        var route=FishingRoute(a);
        if(route==null){Notice="Немає виходу на воду";return false;}
        Gold-=BoatPrice;a.Boat=new FishingBoat{Route=route};
        Note("Рибальський човен придбано");return true;
    }
    void Fishing(){
        if(Winter||World!=null)return;
        foreach(var a in Sites){
            if(a.Boat==null||a.K!=Port||!a.Ready||a.Harm>0)continue;
            if(++a.Boat.Tick<TripTime)continue;
            a.Boat.Tick=0;a.Boat.Trips++;Food+=BoatCatch;
        }
    }
    // The frigate: a warship built at a port once shipbuilding is known, of planks, bronze for the guns,
    // timber and coin. It sails only over water, stands still in the winter ice, and its guns fire on
    // enemy ships, then enemy soldiers and the walls of a hostile town within FrigateReach cells; enemy
    // musketeers within eight cells fire back. Towns at war that know shipbuilding send frigates of their own.
    // The guns fire only from the side: the target has to lie within BeamArc degrees of the beam, and a
    // ship at rest turns to bring it there. Nothing nearer than FrigateNear cells can be hit, and of the
    // Guns of a side each finds the mark by chance, less often with range, and two always miss.
    public const int FrigatePlanks=40,FrigateBronze=10,FrigateWood=30,FrigateGold=30,FrigateTime=600;
    public const int FrigateHP=600,FrigateReach=10,FrigateHit=60,FrigateDelay=40;
    public const int FrigateNear=3,Guns=8,Misses=2,GunHit=FrigateHit/(Guns-Misses),BeamArc=35,TurnRate=3;
    public const double FrigateSpeed=.12;
    public class Frigate {
        public double X,Y,Angle;
        public int HP=FrigateHP,Reload;
        public bool Selected;
        // The cell it sails to, or -1; the course itself is planned again on load.
        [System.ComponentModel.DefaultValue(-1)] public int Goal=-1;
        [XmlIgnore] public Queue<int> Path=new Queue<int>();
        // 0 for our own ship; an enemy one keeps the number of its town, or GodFoe from the sandbox.
        [System.ComponentModel.DefaultValue(0)] public int Origin;
        // The last broadside for the guns on screen: when, where it lands and what it strikes.
        [XmlIgnore] public int Fired=-100;[XmlIgnore] public double AimX,AimY;[XmlIgnore] public Struck Target;
        // One bit for every gun of that broadside, bow first, that found the mark.
        [XmlIgnore] public int Hits;
        public double Range(Villager e){double x=X-e.X,y=Y-e.Y;return x*x+y*y;}
        public double Range(Frigate o){double x=X-o.X,y=Y-o.Y;return x*x+y*y;}
        public double Range(double x,double y){x-=X;y-=Y;return x*x+y*y;}
    }
    public enum Struck {Shore,Water,Ship,Building}
    public List<Frigate> Fleet=new List<Frigate>();
    // Enemy frigates: they hunt ours, and off our shore they fire on soldiers and buildings.
    public List<Frigate> Corsairs=new List<Frigate>();
    public const int CorsairDelay=2400;
    public static string FrigatePrice {get{return FrigatePlanks+" дощок, "+FrigateBronze+" бронзи, "+FrigateWood+" деревини, "+FrigateGold+" монет";}}
    // Where a new frigate comes out: open water straight out from the port, past its jetties.
    static int Launch(Place port){
        int d=PortFacing(port.X,port.Y);
        if(d<0)return -1;
        int dx=d==1?1:d==3?-1:0,dy=d==0?-1:d==2?1:0;
        for(int depth=PortReach+2;depth>=4;depth--){
            int x=port.X+dx*depth,y=port.Y+dy*depth;
            if(x>=0&&y>=0&&x<W&&y<H&&Water(x,y))return x+y*W;
        }
        return -1;
    }
    public bool BuildFrigate(int site){
        if(site<0||site>=Sites.Count)return false;
        var a=Sites[site];
        if(a.K!=Port||!a.Ready||a.Harm>0||a.Keel>0)return false;
        if(!Known(Shipbuilding)){Notice="Фрегат потребує кораблебудування: Наука → Порох → Кораблебудування";return false;}
        if(Launch(a)<0){Notice="Немає виходу на воду";return false;}
        string lack=Shortage(0,FrigateWood,0,FrigatePlanks,FrigateBronze,FrigateGold);
        if(lack!=null){Notice="Фрегат: "+lack;return false;}
        Planks-=FrigatePlanks;Bronze-=FrigateBronze;Wood-=FrigateWood;Gold-=FrigateGold;a.Keel=1;
        Note("На стапелі порту закладено фрегат");return true;
    }
    void Shipyard(){
        foreach(var a in Sites){
            if(a.Keel<=0)continue;
            if(a.K!=Port||!a.Ready){a.Keel=0;continue;}
            if(a.Harm>0||++a.Keel<FrigateTime)continue;
            a.Keel=0;int cell=Launch(a);if(cell<0)continue;
            int d=PortFacing(a.X,a.Y);
            Fleet.Add(new Frigate{X=cell%W,Y=cell/W,Angle=d==1?0:d==3?180:d==0?-90:90});
            Note("Фрегат спущено на воду. Виберіть його й клацніть ПКМ по воді");
        }
    }
    // A course over water, four ways from cell to cell; null when the water does not reach there.
    static Queue<int> Course(int from,int to){
        if(from<0||to<0||from>=W*H||to>=W*H||!Water(to%W,to/W))return null;
        var prev=new int[W*H];for(int i=0;i<prev.Length;i++)prev[i]=-1;
        var open=new Queue<int>();open.Enqueue(from);prev[from]=from;
        while(open.Count>0&&prev[to]<0){
            int c=open.Dequeue();
            foreach(int q in new[]{c+1,c-1,c+W,c-W}){
                if(q<0||q>=W*H||Math.Abs(q%W-c%W)>1||prev[q]>=0||!Water(q%W,q/W))continue;
                prev[q]=c;open.Enqueue(q);
            }
        }
        if(prev[to]<0)return null;
        var path=new List<int>();for(int c=to;c!=from;c=prev[c])path.Add(c);
        path.Reverse();return new Queue<int>(path);
    }
    static int Cell(Frigate f){return (int)Math.Round(f.X)+(int)Math.Round(f.Y)*W;}
    // Selected frigates sail to the water nearest the point, side by side.
    public bool Sail(int x,int y){
        var ships=Fleet.Where(f=>f.Selected).ToList();
        if(ships.Count==0)return false;
        x=Math.Max(0,Math.Min(W-1,x));y=Math.Max(0,Math.Min(H-1,y));
        var taken=new HashSet<int>();bool any=false;
        foreach(var f in ships){
            int goal=Enumerable.Range(0,W*H).Where(p=>Water(p%W,p/W)&&!taken.Contains(p)&&Math.Abs(p%W-x)<=8&&Math.Abs(p/W-y)<=8)
                .OrderBy(p=>(p%W-x)*(p%W-x)+(p/W-y)*(p/W-y)).DefaultIfEmpty(-1).First();
            var path=goal<0?null:Course(Cell(f),goal);
            if(path==null)continue;
            f.Path=path;f.Goal=goal;any=true;
            // Neighbours keep three cells apart.
            for(int j=-2;j<=2;j++)for(int i=-2;i<=2;i++)taken.Add(goal+i+j*W);
        }
        Notice=any?"Фрегат пливе":"Туди фрегат не допливе: лише водою";
        return any;
    }
    void Navy(){
        foreach(var c in Corsairs)Hunt(c);
        foreach(var f in Fleet.Concat(Corsairs)){
            if(f.Reload>0)f.Reload--;
            if(Winter)continue;
            // At rest, the ship swings its side to what its guns are trained on.
            if(f.Path.Count==0){
                double x,y;Struck kind;object what;
                if(Quarry(f,out x,out y,out kind,out what))Swing(f,x,y);
                continue;
            }
            int p=f.Path.Peek();
            double dx=p%W-f.X,dy=p/W-f.Y,d=Math.Sqrt(dx*dx+dy*dy);
            if(d>1e-6)f.Angle=Math.Atan2(dy,dx)*180/Math.PI;
            if(d<=FrigateSpeed){f.X=p%W;f.Y=p/W;f.Path.Dequeue();if(f.Path.Count==0)f.Goal=-1;}
            else{f.X+=dx*FrigateSpeed/d;f.Y+=dy*FrigateSpeed/d;}
        }
    }
    // An enemy frigate makes for the nearest of ours, or else for the water off our hall,
    // and lies to within gunshot of it; the course is planned again every three seconds.
    // Closer than point-blank range it stands off again, to water twice as far from its prey.
    // A ship of a town no longer at war with us lies where it is and holds its fire.
    bool Hostile(Frigate c){return c.Origin<=0||c.Origin>Towns.Count||Towns[c.Origin-1].Status==Treaty.War;}
    void Hunt(Frigate c){
        if(!Hostile(c)){c.Path.Clear();c.Goal=-1;return;}
        var prey=Fleet.OrderBy(f=>c.Range(f)).FirstOrDefault();
        double gx=prey!=null?prey.X:Sites[0].X,gy=prey!=null?prey.Y:Sites[0].Y,stop=FrigateReach-2;
        if(prey!=null&&c.Range(prey)<(FrigateNear+1)*(FrigateNear+1)){
            if(Tick%30!=0&&c.Path.Count>0)return;
            c.Path=Toward(Cell(c),c.X+2*(c.X-gx),c.Y+2*(c.Y-gy),1);c.Goal=c.Path.Count>0?c.Path.Last():-1;return;
        }
        if(c.Range(gx,gy)<=stop*stop){c.Path.Clear();c.Goal=-1;return;}
        if(Tick%30!=0&&c.Path.Count>0)return;
        c.Path=Toward(Cell(c),gx,gy,stop);c.Goal=c.Path.Count>0?c.Path.Last():-1;
    }
    // The shortest course over water to the nearest cell within stop of a point, or to the cell closest to it.
    static Queue<int> Toward(int from,double gx,double gy,double stop){
        var prev=new int[W*H];for(int i=0;i<prev.Length;i++)prev[i]=-1;
        var open=new Queue<int>();open.Enqueue(from);prev[from]=from;
        int best=from;double near=double.MaxValue;
        while(open.Count>0){
            int c=open.Dequeue();double d=(c%W-gx)*(c%W-gx)+(c/W-gy)*(c/W-gy);
            if(d<near){near=d;best=c;}
            if(d<=stop*stop)break;
            foreach(int q in new[]{c+1,c-1,c+W,c-W}){
                if(q<0||q>=W*H||Math.Abs(q%W-c%W)>1||prev[q]>=0||!Water(q%W,q/W))continue;
                prev[q]=c;open.Enqueue(q);
            }
        }
        var path=new List<int>();for(int c=best;c!=from;c=prev[c])path.Add(c);
        path.Reverse();return new Queue<int>(path);
    }
    void Shot(Frigate f,double x,double y,Struck target,int hits){f.Reload=FrigateDelay;f.Fired=Tick;f.AimX=x;f.AimY=y;f.Target=target;f.Hits=hits;}
    // The angle of a point off the ship's heading, from -180 to 180 degrees: ±90 is square abeam.
    static double Bearing(Frigate f,double x,double y){
        double b=Math.Atan2(y-f.Y,x-f.X)*180/Math.PI-f.Angle;
        b%=360;if(b>180)b-=360;if(b<=-180)b+=360;return b;
    }
    public static bool Abeam(Frigate f,double x,double y){return Math.Abs(Math.Abs(Bearing(f,x,y))-90)<=BeamArc;}
    // Turns the ship a little toward the heading that puts the point square on the nearer side.
    static void Swing(Frigate f,double x,double y){
        double b=Bearing(f,x,y),turn=b>0?b-90:b+90;
        if(Math.Abs(turn)<1)return;
        f.Angle+=Math.Max(-TurnRate,Math.Min(TurnRate,turn));
        f.Angle%=360;if(f.Angle>180)f.Angle-=360;if(f.Angle<=-180)f.Angle+=360;
    }
    static bool InReach(double range){return range>=FrigateNear*FrigateNear&&range<=FrigateReach*FrigateReach;}
    // What the guns of a ship are trained on: for ours the nearest enemy ship between point-blank
    // range and reach, then enemy soldiers, then a town at war; for an enemy one our ships, then
    // our soldiers in the open, then our buildings along the shore.
    bool Quarry(Frigate f,out double x,out double y,out Struck kind,out object what){
        x=y=0;kind=Struck.Water;what=null;
        if(!Hostile(f))return false;
        if(f.Origin==0){
            var ship=Corsairs.Where(c=>InReach(f.Range(c))).OrderBy(c=>f.Range(c)).FirstOrDefault();
            if(ship!=null){x=ship.X;y=ship.Y;kind=Struck.Ship;what=ship;return true;}
            var t=Raiders.Where(e=>InReach(f.Range(e))).OrderBy(e=>f.Range(e)).FirstOrDefault();
            if(t!=null){x=t.X;y=t.Y;kind=Struck.Shore;what=t;return true;}
            var fort=Towns.FirstOrDefault(w=>w.Status==Treaty.War&&InReach(f.Range(w.X,w.Y)));
            if(fort!=null){x=fort.X;y=fort.Y;kind=Struck.Building;what=fort;return true;}
            return false;
        }
        var prey=Fleet.Where(o=>InReach(f.Range(o))).OrderBy(o=>f.Range(o)).FirstOrDefault();
        if(prey!=null){x=prey.X;y=prey.Y;kind=Struck.Ship;what=prey;return true;}
        var u=People.Where(p=>p.Soldier&&!p.Inside&&InReach(f.Range(p))).OrderBy(p=>f.Range(p)).FirstOrDefault();
        if(u!=null){x=u.X;y=u.Y;kind=Struck.Shore;what=u;return true;}
        int best=-1;double near=double.MaxValue;
        for(int i=0;i<Sites.Count;i++){
            var a=Sites[i];if(!Breakable(a))continue;
            double d=f.Range(a.X,a.Y);if(InReach(d)&&d<near){near=d;best=i;}
        }
        if(best<0)return false;
        x=Sites[best].X;y=Sites[best].Y;kind=Struck.Building;what=Sites[best];return true;
    }
    // Which guns of a broadside hit: two chosen to miss, and each of the rest with a chance that
    // falls from 80% alongside to 40% at the edge of reach. The dice are the tick and the ship's place.
    int Gunnery(Frigate f,double range){
        uint seed=(uint)Tick*2654435761u^(uint)(f.X*977)*40503u^(uint)(f.Y*1489)*69069u;
        Func<uint> next=()=>{seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;return seed;};
        next();
        int a=(int)(next()%Guns),b=(a+1+(int)(next()%(Guns-1)))%Guns;
        double chance=.8-.4*Math.Sqrt(range)/FrigateReach;int hits=0;
        for(int g=0;g<Guns;g++)if(g!=a&&g!=b&&next()%1000<chance*1000)hits|=1<<g;
        return hits;
    }
    static int Count(int bits){int n=0;for(;bits!=0;bits&=bits-1)n++;return n;}
    // Broadsides. Each ship fires at its quarry once the guns are loaded and the quarry lies abeam.
    // Ships and soldiers lose GunHit for every ball that strikes; a town at war loses a wall for
    // every 24 balls in it; a building of ours takes an eighth of its strength for six hits.
    void Broadsides(){
        foreach(var f in Fleet.Concat(Corsairs)){
            if(f.Reload>0)continue;
            double x,y;Struck kind;object what;
            if(!Quarry(f,out x,out y,out kind,out what)||!Abeam(f,x,y))continue;
            int hits=Gunnery(f,f.Range(x,y)),n=Count(hits);
            Shot(f,x,y,kind,hits);
            var ship=what as Frigate;if(ship!=null){ship.HP-=n*GunHit;continue;}
            var man=what as Villager;if(man!=null){man.Damage+=n*GunHit;continue;}
            var fort=what as Town;
            if(fort!=null){
                fort.Shelled+=n;
                if(fort.Shelled>=4*(Guns-Misses)){fort.Shelled-=4*(Guns-Misses);if(fort.Walls>0){fort.Walls--;Note("Гармати фрегата пробили мур — "+fort.Name);}}
                continue;
            }
            var b=(Place)what;string name=Names[b.K];
            b.Harm+=((BuildWork(b.K)+7)/8*n+Guns-Misses-1)/(Guns-Misses);
            if(b.Harm>=BuildWork(b.K)){Raze(Sites.IndexOf(b));Note("Ворожий фрегат зруйнував — "+name);}
            else Notice="Ворожий фрегат обстрілює — "+name+". Полагодьте її робітниками (ПКМ)";
        }
    }
    public void Step(){
        if(Paused)return;
        if(Sandbox)Refill();
        Tick++;if(Tick%SeasonTicks==0)Seasonal();Politics();Navy();Defense();
        Advance();Smelt();Saw();Mining();Livelihood();Economy();Fishing();Shipyard();
        if(!Known(4)||Tick%4!=0)Consumption+=People.Count;
        while(Consumption>=600){Consumption-=600;Food=Math.Max(0,Food-1);}
        if(Sites[0].Ready&&Mood>=40&&Waiting<Capacity&&Food>=2*People.Count&&++Growth>=900){
            int p=Doorstep(Sites[0]);
            if(p>=0){People.Add(new Villager{X=p%W,Y=p/W});Growth=0;Note("Народився новий житель");}
        }
        foreach(var a in Sites){
            if(a.Queue==0||++a.Birth<PeasantTime)continue;
            int p=Doorstep(a);
            if(p<0){a.Birth=PeasantTime-1;continue;}
            a.Queue--;a.Birth=0;People.Add(new Villager{X=p%W,Y=p/W});Note("Новий селянин — "+Names[a.K]);
        }
        foreach(var u in People){
            // A miner whose order was dropped (Stop, a new command) walks out of the mine.
            if(u.Inside){if(u.Job<0||Sites[u.Job].K!=Mine)Leave(u);continue;}
            if(u.Path.Count>0){
                int p=u.Path.Peek();
                // A town's people walk the world's map, so they go round what stands on it.
                var ground=World!=null?World:this;
                if(ground.Sites.Any(obj=>obj.Radius>0&&ground.Exists(obj)&&Distance(p%W,p/W,obj)<=obj.Radius)){Route(u,u.Destination);continue;}
                double dx=p%W-u.X,dy=p/W-u.Y,d=Math.Sqrt(dx*dx+dy*dy);
                double pace=(u.Sick>0?.16:.32)*(OnTrail((int)Math.Round(u.X),(int)Math.Round(u.Y))?TrailPace:1);
                if(d<=pace){u.X=p%W;u.Y=p/W;u.Path.Dequeue();Tread(u,p);}else{u.X+=pace*dx/d;u.Y+=pace*dy/d;}
                continue;
            }
            if(u.Destination==-1)continue;
            if(u.Carry>0){
                Stock(u);if(u.Job>=0&&Spent(Sites[u.Job]))Retarget(u,Sites[u.Job].K);else if(u.Job>=0)Route(u,u.Job);else Idle(u);continue;
            }
            if(u.Job<0){Idle(u);continue;}
            var a=Sites[u.Job];
            // The sick do every other tick of work.
            if(u.Sick>0&&Tick%2==0)continue;
            if(a.Harm>0&&Breakable(a)){
                if(Distance(Cell(u)%W,Cell(u)/W,a)>a.Radius+1){Route(u,u.Job);continue;}
                // One timber for every ten points of repair, paid as the work goes.
                if(a.Harm%RepairWood==0){if(Wood==0){Notice="Бракує деревини для ремонту";Idle(u);continue;}Wood--;}
                if(--a.Harm==0){Note("Відремонтовано — "+Names[a.K]);int mended=u.Job;foreach(var b in People)if(b.Job==mended&&b.Carry==0)Idle(b);}
                continue;
            }
            if(a.K==Mine&&a.Ready){
                // At the mine: go in while there is room and ore.
                if(Miners(u.Job)<MineCrew&&OreLeft(a)>0){u.Inside=true;u.X=a.X;u.Y=a.Y;u.Path.Clear();u.Destination=u.Job;}
                else Idle(u);
                continue;
            }
            if(!a.Ready){
                // Recheck reach even when a route was cleared or restored.
                if(Distance(Cell(u)%W,Cell(u)/W,a)>a.Radius+1){Route(u,u.Job);continue;}
                if(--a.Work==0){Note("Збудовано — "+Names[a.K]);int finished=u.Job;foreach(var b in People)if(b.Job==finished&&b.Carry==0&&a.K!=8&&a.K!=Fishery)Idle(b);}
            }else if(Spent(a))Retarget(u,a.K);
            else if(!a.Source||Ore(a.K)&&!Minable(a)||a.K==Deer&&!Hunted(a))Idle(u);
            else if(++u.Action>=30){
                u.Action=0;u.Kind=a.K;u.Carry=Math.Min(a.Left,a.K==Deer?12:a.K==Fishery?(Winter?5:10):a.K==8?(Known(3)?15:10):Ore(a.K)?(Known(1)?5:4):Known(8)?12:Known(1)?7:5);a.Left-=u.Carry;
                if(a.K==8&&Fields)Reap(a,Cell(u));
                Return(u);
            }
        }
    }
    public static string Slot {get{return Path.Combine(Path.GetDirectoryName(Session.Slot),"Village-v3.xml");}}
    public void Save(string path){
        Directory.CreateDirectory(Path.GetDirectoryName(path));string tmp=path+".tmp";
        using(var stream=File.Create(tmp))new XmlSerializer(typeof(Settlement)).Serialize(stream,this);
        Load(tmp);if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
    }
    // A save that fails to load leaves the world in play as it was.
    public static Settlement Load(string path){
        var keep=new Settlement{WorldW=W,WorldH=H,WorldScale=Scale,WorldShiftX=ShiftX,WorldShiftY=ShiftY,MirrorX=FlipX,MirrorY=FlipY,WorldLand=Landform,WorldSeed=landSeed};
        try{return Read(path);}catch{keep.Adopt();throw;}
    }
    static Settlement Read(string path){
        using(var r=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,MaxCharactersInDocument=4000000})){
            var s=(Settlement)new XmlSerializer(typeof(Settlement)).Deserialize(r);
            if(s.WorldW<40||s.WorldW>200||s.WorldH<30||s.WorldH>160||s.WorldScale<.5||s.WorldScale>2||s.WorldLand<-1||s.WorldLand>=Landforms.Length)throw new InvalidDataException();
            s.Adopt();
            if(s.Sites.Count==0||s.Sites[0].K!=0||s.People.Count==0||s.Rate<1||s.Rate>4||s.Sites.Any(a=>a.X<a.Radius||a.X+a.Radius>=W||a.Y<a.Radius||a.Y+a.Radius>=H))throw new InvalidDataException();
            if(s.QueueSize<0||s.QueueSize>W*H)throw new InvalidDataException();
            if(string.IsNullOrEmpty(s.TrainingOrder))s.TrainingOrder=new string('M',s.QueueSize);
            if(s.TrainingOrder.Length!=s.QueueSize||s.TrainingOrder.Any(c=>c!='M'&&c!='S'&&c!='W'))throw new InvalidDataException();
            foreach(var u in s.People)if(u.Sick<0||u.Sick>SickTime)u.Sick=0;
            foreach(var u in s.People)if(u.Inside&&(u.Job<0||u.Job>=s.Sites.Count||s.Sites[u.Job].K!=Mine||u.Soldier))u.Inside=false;
            foreach(var a in s.Sites){
                if(a.K!=9||a.Rally<-1||a.Rally>=W*H)a.Rally=-1;
                if(a.K==Sawmill?a.Melt<0||a.Melt>=SawTime:a.K!=Foundry||a.Melt<0||a.Melt>=MeltTime)a.Melt=0;
                if(a.Boat!=null){
                    var boat=a.Boat;
                    if(a.K!=Port||!a.Ready||boat.Tick<0||boat.Tick>=TripTime||boat.Trips<0)throw new InvalidDataException();
                    boat.Route=FishingRoute(a);
                    if(boat.Route==null)throw new InvalidDataException();
                }
                if(a.Harm<0||a.Harm>=BuildWork(a.K)||!Breakable(a))a.Harm=0;
                if(!Trains(a)||a.Queue<0||a.Queue>PeasantQueue)a.Queue=0;
                if(a.Queue==0||a.Birth<0||a.Birth>=PeasantTime)a.Birth=0;
            }
            if(s.Copper<0||s.Tin<0||s.Bronze<0||s.Gold<0||s.Planks<0)throw new InvalidDataException();
            s.TaxLevel=Math.Max(0,Math.Min(2,s.TaxLevel));
            foreach(var a in s.Sites)if(a.Grow<0||a.Grow>RegrowTime)a.Grow=0;
            if(s.Trails!=null){
                s.Trails=s.Trails.Where(c=>c>=0&&c<W*H&&!Water(c%W,c/W)).Distinct().ToList();
                if(s.Trails.Count==0)s.Trails=null;
            }
            foreach(var a in s.Sites)if(a.Stubble!=null){
                a.Stubble=a.Stubble.Where(c=>c>=0&&c<W*H&&InField(a,c%W,c/W)).Distinct().Take(FieldCells/2).ToList();
                if(a.Stubble.Count==0)a.Stubble=null;
            }
            if(s.PreferredBarracks<0||s.PreferredBarracks>=s.Sites.Count||s.Sites[s.PreferredBarracks].Rally<0)s.PreferredBarracks=-1;
            foreach(var town in s.Towns){
                if(town.DealOffer<-1||town.DealOffer>Offers-1)town.DealOffer=-1;
                if(town.DealKeep<0)town.DealKeep=0;
                if(town.Trades==null)town.Trades=new List<Trade>();
                town.Trades.RemoveAll(x=>x==null||x.Offer<0||x.Offer>=Offers);
                if(town.Trades.Count>TradeHistory)town.Trades.RemoveRange(0,town.Trades.Count-TradeHistory);
            }
            if(s.Fleet==null)s.Fleet=new List<Frigate>();
            if(s.Corsairs==null)s.Corsairs=new List<Frigate>();
            foreach(var f in s.Fleet.Concat(s.Corsairs)){
                if(f.X<0||f.Y<0||f.X>=W||f.Y>=H||!Water(Cell(f)%W,Cell(f)/W)||f.HP<=0||f.HP>FrigateHP||f.Reload<0)throw new InvalidDataException();
                if(f.Goal>=0)f.Path=Course(Cell(f),f.Goal)??new Queue<int>();
                if(f.Path.Count==0)f.Goal=-1;
            }
            foreach(var f in s.Fleet)f.Origin=0;
            foreach(var f in s.Corsairs)if(f.Origin!=GodFoe&&(f.Origin<1||f.Origin>s.Towns.Count))f.Origin=GodFoe;
            foreach(var a in s.Sites)if(a.Keel<0||a.Keel>=FrigateTime||a.Keel>0&&(a.K!=Port||!a.Ready))a.Keel=0;
            s.RestoreTech();s.AddOre();s.FoundTowns();
            foreach(var t in s.Towns)if(t.Village!=null)s.BindTown(t);
            foreach(var u in s.People.Concat(s.Raiders))if(u.Destination!=-1)s.Route(u,u.Destination);
            return s;
        }
    }
 }
}







