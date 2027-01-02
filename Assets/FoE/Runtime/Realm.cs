using System;
using System.Linq;
using System.Collections.Generic;
namespace FoE {
 public enum Treaty {Peace,War,Truce,Ally,Owned}
 public class Trade {
    public int Tick,Offer,Paid,Received;
    public string Gave,Got;
 }
 public class Town {
    public string Name;
    public Settlement Village;
    // Last successful exchanges, oldest first. Saves before 0.16 have none.
    public List<Trade> Trades=new List<Trade>();
    public int TradeAfter;
    public bool SentAid;
    public int DisabledUntil; public int X,Y,Stock=10,Level=1,Reserve=2,Until,Next,Siege;
    public int Walls,Losses,Think,OfferUntil;
    // Hits of our frigates' guns on its walls, and the tick its next warship may put to sea.
    public int Shelled,Shipyard;
    // After a capture: the tick the town's survivors strike back at the storehouse, -1 while they attack,
    // 0 once the town is held (or was never taken).
    public int Counter;
    // 0 stone age, 1 bronze age: a bronze town's soldiers are tougher and hit harder.
    public int Era;
    // The next tick an allied town may send a detachment against the player's enemy.
    public int JoinNext;
    public string Age {get{return Era>0?"Бронзова доба":"Кам’яна доба";}}
    // The town's temper, drawn anew for every game: what it builds first, the order it studies in,
    // the army it keeps and how soon it goes to war. Saves from before alpha 1.2 get one on load.
    [System.ComponentModel.DefaultValue(-1)] public int Temper=-1;
    [System.ComponentModel.DefaultValue(6)] public int Army=6;
    public List<int> Lore=new List<int>();
    public string Character {get{return Temper>=0&&Temper<Settlement.Tempers.Length?Settlement.Tempers[Temper]:"";}}
    public Treaty Status,Offer;
    // Optional standing exchange: kind 0-2 as in QuoteExchange, the stock the player keeps,
    // and the tick of the next attempt. Saves before 0.17 have none.
    [System.ComponentModel.DefaultValue(-1)] public int DealOffer=-1;
    public int DealKeep,DealNext;
    public int Dist(int x,int y){return Math.Max(Math.Abs(x-X),Math.Abs(y-Y));}
    public int Dist(Villager u){return Dist((int)Math.Round(u.X),(int)Math.Round(u.Y));}
    public string State {get{return Status==Treaty.Owned&&Counter<0?"Контратака":Status==Treaty.Owned&&Counter>0?"Чекає контратаки":new[]{"Мир","Війна","Перемир’я","Союз","Під контролем"}[(int)Status];}}
 }
 public partial class Settlement {
    // Each independent town runs the same simulation as the player. Local job indices
    // point at its own buildings and shared map deposits. Only the outer map owns diplomacy.
    [System.Xml.Serialization.XmlIgnore] public Settlement World;
    [System.Xml.Serialization.XmlIgnore] public Town Ruler;
    public IEnumerable<Villager> VisibleLocals(){
        foreach(var u in People)yield return u;
        foreach(var t in Towns)if(t.Village!=null)
            foreach(var u in t.Village.People)yield return u;
    }
    // The soldiers the towns trained themselves, at home.
    public IEnumerable<Villager> Garrisons(){
        foreach(var t in Towns)if(t.Village!=null)
            foreach(var u in t.Village.People)if(u.Soldier)yield return u;
    }
    public Settlement Employer(Villager u){
        foreach(var t in Towns)if(t.Village!=null&&t.Village.People.Contains(u))return t.Village;
        return this;
    }
    public bool CoveredDeposit(Place a){
        return MineOver(a)>=0||Sites.Any(p=>p.Foreign==Mine+1&&Distance(a.X,a.Y,p)<=2);
    }
    public string TownReport(){
        var project=Sites.FirstOrDefault(a=>!a.Ready);
        string activity=project==null?(Smelted?"Бронза":"Камінь")+" • мури "+Ruler.Walls:
            Names[project.K]+" "+(100-project.Work*100/BuildWork(project.K))+"%";
        if(project==null&&PlanKind!=0)activity="Ідуть • "+Names[PlanKind];
        else if(project==null&&Ruler.Level==0)activity="Збір матеріалів";
        if(Ruler.Siege>0)activity="Облога "+Ruler.Siege+"%";
        return "Жителі "+People.Count+"  Їжа "+Food+"  Резерв "+Troops+"  Наука "+Learnt+"  "+activity;
    }
    // Builders raise houses and a town centre early and keep a small army; warriors put up the barracks
    // second, train swordsmen before any research and strike sooner; scholars study first and go for ore.
    public static readonly string[] Tempers={"Господарі","Войовники","Вчені"};
    // Before tempers the three towns were Vyshhorod the scholar, Yavoriv the builder and Halych the warrior.
    static readonly int[] Legacy={2,0,1};
    // The buildings in order; a kind named twice is wanted twice. Houses follow while the town is full.
    // Science needs an academy, as ours does; once the town knows shipbuilding a sawmill and a port follow.
    static readonly int[][] Builds={new[]{2,1,Academy,8,1,Mine,Foundry,9,Centre,1,Mine},new[]{2,9,1,Academy,8,Mine,Foundry,1,Mine,Centre},new[]{2,Academy,8,1,Mine,Mine,Foundry,9,1,Centre}};
    static readonly int[] Warfare={1,2,5,7,9,Shipbuilding},Thrift={0,3,4,6,8,10,14},Metal={12,13};
    // New tempers for every town, each different, with an army size and an order of study of their own.
    public void Temperament(Random rng){
        var order=new List<int>{0,1,2};
        for(int i=0;i<Towns.Count;i++){
            var t=Towns[i];
            if(order.Count==0)order.AddRange(new[]{0,1,2});
            int pick=rng.Next(order.Count);t.Temper=order[pick];order.RemoveAt(pick);
            t.Army=t.Temper==1?8+rng.Next(3):t.Temper==0?4+rng.Next(3):5+rng.Next(3);
            var score=new Dictionary<int,double>();
            foreach(int tech in Topics){
                double bias=t.Temper==1?(Warfare.Contains(tech)?-1:Metal.Contains(tech)?-.6:0):
                    t.Temper==0?(Thrift.Contains(tech)?-1:0):(tech==6?-2:Metal.Contains(tech)?-.8:0);
                score[tech]=rng.NextDouble()+bias;
            }
            t.Lore=Topics.OrderBy(tech=>score[tech]).ToList();
        }
    }
    // The free dry cell nearest to (x, y) with room for a mine, six cells off every other deposit.
    int OreSpot(Town t,int x,int y,int other){
        Func<int,int,bool> dry=(i,j)=>{
            if(i<4||j<4||i>=W-4||j>=H-4||Coast(i,j,3)||t.Dist(i,j)>13)return false;
            for(int b=j-2;b<=j+2;b++)for(int c=i-2;c<=i+2;c++)if(Riverside(c,b))return false;
            return (other<0||Math.Max(Math.Abs(i-other%W),Math.Abs(j-other/W))>=6)&&!Sites.Any(a=>Ore(a.K)&&Distance(i,j,a)<6);
        };
        for(int r=0;r<=6;r++)for(int j=y-r;j<=y+r;j++)for(int i=x-r;i<=x+r;i++)
            if(Math.Max(Math.Abs(i-x),Math.Abs(j-y))==r&&dry(i,j))return i+j*W;
        return x+y*W;
    }
    void StartNeighbours(){
        Sites.RemoveAll(a=>a.K>=10&&a.K<=13);
        for(int i=0;i<Towns.Count;i++){Towns[i].Temper=Legacy[i%Legacy.Length];Towns[i].Army=6;Towns[i].Lore=new List<int>();}
        if(Pristine){Towns[0].X=67;Towns[1].Y=59;Towns[2].X=86;}
        foreach(var t in Towns){
            t.Stock=0;
            t.Reserve=t.Era=t.Level=0;
            // The same start and the same rules as ours: a treasury, taxes, wages and upkeep, science
            // paid for and studied in an academy.
            var v=t.Village=new Settlement{Food=StartFood,Wood=StartWood,Stone=StartStone,HasHall=false,World=this,Ruler=t,Hardship=true,NeedsAcademy=true,Gold=StartGold};
            v.Sites.Add(new Place{K=0,X=t.X,Y=t.Y});
            // Clear the settlement plain during map generation, keeping approach
            // lanes between the plots. Resources occupy ordinary, finite map cells.
            Sites.RemoveAll(a=>a.K>=3&&a.K<=5&&Math.Abs(a.X-t.X)<=8&&Math.Abs(a.Y-t.Y)<=15);
            // Three rocks and three berry bushes by the camp, as by ours.
            Add(7,t.X-5,t.Y+2);Add(7,t.X-6,t.Y+3);Add(7,t.X-4,t.Y+3);
            Add(6,t.X-5,t.Y-2);Add(6,t.X-6,t.Y-3);Add(6,t.X-4,t.Y-3);
            // The town's copper and tin, moved off the shore when the water comes too close for a mine.
            int cu=OreSpot(t,t.X-6,t.Y-7,-1);Add(14,cu%W,cu/W);
            int tin=OreSpot(t,t.X,t.Y-7,cu);Add(15,tin%W,tin/W);
            // Keep the camera-facing side of the camp clear for the work crews.
            for(int i=0;i<7;i++)Add(3+i%3,t.X-6+i*2,t.Y-4);
            Add(3,t.X+7,t.Y);Add(4,t.X+6,t.Y+2);Add(5,t.X-7,t.Y+2);
            // Keep the five founders in the clearing, visible between the trees.
            for(int i=0;i<5;i++)v.People.Add(new Villager{X=t.X-3+i*1.5,Y=t.Y+(i%2==0?1:-1)});
        }
        // Deposits a little farther off are the town's too, within reach of its builders.
        foreach(var t in Towns)
            t.Village.Sites.AddRange(Sites.Where(a=>Wild(a.K)&&Math.Abs(a.X-t.X)<=7&&Math.Abs(a.Y-t.Y)<=15||Ore(a.K)&&t.Dist(a.X,a.Y)<=13));
    }
    // XML stores each reference independently. Reconnect the same finite resources
    // after loading, then reconstruct paths against the complete world grid.
    void BindTown(Town t){
        if(t.Temper<0||t.Temper>=Tempers.Length)t.Temper=Legacy[Towns.IndexOf(t)%Legacy.Length];
        if(t.Army<1||t.Army>12)t.Army=6;
        if(t.Lore==null)t.Lore=new List<int>();
        // Orders of study saved before alpha 1.3 end with shipbuilding.
        if(t.Lore.Count>0&&!t.Lore.Contains(Shipbuilding))t.Lore.Add(Shipbuilding);
        var v=t.Village;
        v.World=this;v.Ruler=t;v.RestoreTech();
        for(int i=0;i<v.Sites.Count;i++){
            var p=v.Sites[i];
            if(Wild(p.K))v.Sites[i]=Sites.First(a=>a.K==p.K&&a.X==p.X&&a.Y==p.Y);
            else if(i!=0)p.Marker=Sites.First(a=>a.Foreign==p.K+1&&a.X==p.X&&a.Y==p.Y);
        }
        foreach(var u in v.People)if(u.Destination!=-1&&!u.Inside)v.Route(u,u.Destination);
    }
    void MarkBuilding(Place p){
        // A foreign footprint blocks roads and construction but cannot train, store,
        // provide housing or receive orders for the player.
        var marker=new Place{K=11,Foreign=p.K+1,X=p.X,Y=p.Y,Work=p.Work};
        World.Sites.Add(marker);p.Marker=marker;
    }
    bool FreePlot(int x,int y,int kind,bool felling=false){
        if(Ruler.Dist(x,y)>(felling?18:13)||x<East||x>=W-3||y<3||y>=H-3||kind!=Port&&Coast(x,y,3))return false;
        // A neighbour's ground is not built on, save a deposit nearer to this town than to it.
        if(World.Towns.Any(o=>o!=Ruler&&Math.Abs(x-o.X)<=7&&Math.Abs(y-o.Y)<=15&&!(kind==Mine&&o.Dist(x,y)>Ruler.Dist(x,y))))return false;
        // Free deposits keep room around them for a mine.
        if(kind!=Mine&&World.Sites.Any(a=>Ore(a.K)&&a.Left>0&&Distance(x,y,a)<=5&&!World.CoveredDeposit(a)))return false;
        if(World.Sites.Any(a=>World.Exists(a)&&!(felling&&a.K>=3&&a.K<=5)&&Distance(x,y,a)<=a.Radius+(Wild(a.K)?2:3)&&
            !(kind==Mine&&Wild(a.K)&&Distance(x,y,a)<=2)))return false;
        return !World.VisibleLocals().Concat(World.Raiders).Any(u=>Math.Abs(u.X-x)<3&&Math.Abs(u.Y-y)<3);
    }
    // A plan is an order, not a building. Keep its coordinates across saves.
    public int PlanKind,PlanX,PlanY;
    bool Approach(Villager u,int k,int x,int y){
        if(!FreePlot(x,y,k,true))return false;
        var grid=Grid();
        var edge=new List<int>();
        for(int j=y-3;j<=y+3;j++)for(int i=x-3;i<=x+3;i++){
            if(Math.Max(Math.Abs(x-i),Math.Abs(y-j))!=3||grid[i+j*W])continue;
            edge.Add(i+j*W);
        }
        Idle(u);
        foreach(int cell in edge.OrderBy(p=>Math.Abs(p%W-u.X)+Math.Abs(p/W-u.Y))){
            if(!Route(u,-cell-2))continue;
            PlanKind=k;PlanX=x;PlanY=y;u.Pioneer=true;return true;
        }
        return false;
    }
    void LayFoundation(){
        var u=People.FirstOrDefault(p=>p.Pioneer);
        if(u==null){PlanKind=0;return;}
        if(u.Path.Count>0)return;
        int k=PlanKind;PlanKind=0;u.Pioneer=false;
        // A save taken mid-step leaves him part of a cell short; his cell is what counts.
        if(k==0||Math.Max(Math.Abs(Math.Round(u.X)-PlanX),Math.Abs(Math.Round(u.Y)-PlanY))!=3||!FreePlot(PlanX,PlanY,k,true))return;
        // The trees on the plot and around it are felled first.
        foreach(var a in World.Sites)if(a.K>=3&&a.K<=5&&a.Left>0&&Distance(PlanX,PlanY,a)<=4){a.Left=0;a.Grow=0;}
        foreach(var person in People)person.Selected=person==u;
        if(Build(k,PlanX,PlanY))MarkBuilding(Sites.Last());
        u.Selected=false;
    }
    bool PlaceNext(Villager u,int k){
        if(Wood<Cost[k]||Stone<StoneCost(k))return false;
        if(k==Port){foreach(int c in Harbours())if(Approach(u,k,c%W,c/W))return true;return false;}
        if(k==Mine){
            // The metal it has no mine for comes first: bronze needs both.
            foreach(var a in Sites.Where(o=>Ore(o.K)&&o.Left>0&&MineOver(o)<0).OrderBy(o=>Mined(o.K)?1:0).ThenBy(o=>Ruler.Dist(o.X,o.Y)).ToArray())
                if(FitMine(a.X,a.Y)&&Approach(u,k,a.X,a.Y))return true;
            return false;
        }
        foreach(int dy in new[]{7,-7,13,-13})
        foreach(int dx in new[]{0,-6,6}){
            int x=Ruler.X+dx,y=Ruler.Y+dy;
            if(CanPlace(k,x,y)&&Approach(u,k,x,y))return true;
        }
        // The usual plots are taken: the nearest free one around the town, in rings, trees felled if need be.
        for(int r=5;r<=18;r++)for(int dy=-r;dy<=r;dy++)for(int dx=-r;dx<=r;dx+=Math.Abs(dy)==r?1:2*r){
            int x=Ruler.X+dx,y=Ruler.Y+dy;
            if(x>=3&&y>=3&&x<W-3&&y<H-3&&FreePlot(x,y,k,true)&&Fit(x,y,true)&&Approach(u,k,x,y))return true;
        }
        return false;
    }
    // Shore plots where the town could put its port, nearest first; looked for again every 20 s.
    [System.Xml.Serialization.XmlIgnore] List<int> harbours;int harboursAt=-1000;
    List<int> Harbours(){
        if(harbours!=null&&Tick-harboursAt<200)return harbours;
        harboursAt=Tick;harbours=new List<int>();
        for(int y=Math.Max(3,Ruler.Y-16);y<=Math.Min(H-4,Ruler.Y+16);y++)for(int x=Math.Max(3,Ruler.X-16);x<=Math.Min(W-4,Ruler.X+16);x++)
            if(FreePlot(x,y,Port,true)&&CanPlace(Port,x,y))harbours.Add(x+y*W);
        harbours=harbours.OrderBy(c=>Ruler.Dist(c%W,c/W)).ToList();return harbours;
    }
    static readonly int[] Topics={0,1,12,13,3,4,2,5,7,6,8,9,10,14,Shipbuilding};
    // How many separate free plots are left around the town, counted up to need.
    int Room(int need){
        var taken=new List<int>();
        for(int r=5;r<=16&&taken.Count<need;r++)for(int dy=-r;dy<=r&&taken.Count<need;dy++)for(int dx=-r;dx<=r;dx+=Math.Abs(dy)==r?1:2*r){
            int x=Ruler.X+dx,y=Ruler.Y+dy;
            if(x<3||y<3||x>=W-3||y>=H-3||taken.Any(p=>Math.Max(Math.Abs(p%W-x),Math.Abs(p/W-y))<6))continue;
            if(FreePlot(x,y,1,true)&&Fit(x,y,true)){taken.Add(x+y*W);if(taken.Count>=need)break;}
        }
        return taken.Count;
    }
    // What the town still wants to build, in its temper's order. A kind it cannot raise yet (no science,
    // no free deposit) is passed over, so one missing mine no longer stops the foundry and the barracks.
    IEnumerable<int> Projects(){
        var want=new Dictionary<int,int>();bool waits=false;
        foreach(int k in Builds[Ruler.Temper>=0&&Ruler.Temper<Builds.Length?Ruler.Temper:0]){
            want[k]=want.ContainsKey(k)?want[k]+1:1;
            if(Sites.Count(a=>a.K==k)>=want[k])continue;
            // Room is kept for what waits for science: no extra houses until it stands.
            if(k==8&&!Known(0)||k==Mine&&!Known(12)||k==Foundry&&!Known(13)){waits=true;continue;}
            if(k==Mine&&!Sites.Any(a=>Ore(a.K)&&a.Left>0&&MineOver(a)<0))continue;
            // Past a building that waits for science one plot is kept free for it.
            if(waits&&Room(2)<2)continue;
            yield return k;
        }
        // A town with mines on one metal only wants one more on the other.
        if(Known(12)&&!waits&&Sites.Any(a=>a.K==Mine)&&new[]{14,15}.Any(o=>!Mined(o)&&Sites.Any(a=>a.K==o&&a.Left>0&&MineOver(a)<0)))yield return Mine;
        if(Known(Shipbuilding)&&!waits){
            if(!Sites.Any(a=>a.K==Sawmill))yield return Sawmill;
            else if(!Sites.Any(a=>a.K==Port)&&Harbours().Count>0)yield return Port;
        }
        if(!waits&&Waiting>=Capacity-1&&Capacity<(Ruler.Temper==0?35:25))yield return 1;
    }
    // Whether one of the town's mines stands over a deposit of this metal with ore left.
    bool Mined(int ore){return Sites.Any(m=>m.K==Mine&&Sites.Any(d=>d.K==ore&&d.Left>0&&Covers(m,d)));}
    // When the town's own rocks, bushes or groves are spent, the nearest ones of that kind within
    // eighteen cells that nobody has built on become its own too.
    int Forage(int k){
        var more=World.Sites.Where(a=>Group(a.K)==k&&a.Source&&Ruler.Dist(a.X,a.Y)<=18&&!Sites.Contains(a)&&!World.Towns.Any(o=>o!=Ruler&&o.Dist(a.X,a.Y)<Ruler.Dist(a.X,a.Y)))
            .OrderBy(a=>Ruler.Dist(a.X,a.Y)).FirstOrDefault();
        if(more==null)return -1;
        Sites.Add(more);return Sites.Count-1;
    }
    void Assign(Villager u,int job){
        if(u.Job==job||u.Carry>0)return;
        if(u.Inside)Leave(u);
        Idle(u);
        if(job>=0){u.Job=job;Route(u,job);}
    }
    int ResourceJob(int k){
        return Enumerable.Range(1,Sites.Count-1).Where(i=>Sites[i].Source&&Group(Sites[i].K)==k)
            .OrderBy(i=>Ruler.Dist(Sites[i].X,Sites[i].Y)).DefaultIfEmpty(-1).First();
    }
    void Plan(){
        // Science is studied in the academy and paid for like ours, once there is enough to spare.
        // Farming comes first whatever the temper: without fields the town cannot feed itself.
        var lore=(Ruler.Lore.Count>0?Ruler.Lore:Topics.ToList()).OrderBy(tech=>tech==0?0:1);
        if(Research<0&&Learned)foreach(int tech in lore)if(!Known(tech)&&Available(tech)){if(Paid(tech)||CanAffordStudy)Study(tech);break;}
        // The treasury: high taxes while it runs low, the usual ones once it is full again.
        if(Gold<20&&TaxLevel<2)TaxLevel=2;else if(Gold>=90&&TaxLevel>1)TaxLevel=1;
        var workers=People.Where(u=>!u.Soldier).ToList();
        int centre=Sites.FindIndex(a=>a.K==Centre&&a.Ready);
        if(centre>=0&&workers.Count<Ruler.Army+6&&Food>=40&&Sites[centre].Queue==0)Train(centre);
        // Musketeers once the town knows gunpowder, bronze spearmen before that; warriors take swordsmen meanwhile.
        // A soldier is hired only if the treasury can pay his wages and the fields feed him: five
        // workers more than soldiers, and food in store.
        bool pay=(Gold>=30||Taxes-Wages-Costs>=Wage)&&workers.Count>=Troops+QueueSize+5&&Food>=60;
        if(HasBarracks&&pay&&Troops+QueueSize<Ruler.Army){if(Known(7))Hire();else if(Known(2)&&Bronze>=1)Recruit();else if(Ruler.Temper==1)Draft();}
        int build=Sites.FindIndex(a=>!a.Ready);
        if(build<0&&PlanKind==0){
            var builder=workers.LastOrDefault(u=>!u.Inside&&u.Carry==0);
            // The first wish it cannot pay for waits for its materials; one with no room gives way to the next.
            if(builder!=null)foreach(int k in Projects()){
                if(Wood<Cost[k]||Stone<StoneCost(k))break;
                if(PlaceNext(builder,k))break;
            }
        }
        workers.RemoveAll(u=>u.Pioneer);
        int food=ResourceJob(8);if(food<0)food=ResourceJob(7);if(food<0)food=Forage(7);
        int wood=ResourceJob(3);if(wood<0)wood=Forage(3);
        int stone=ResourceJob(6);if(stone<0&&Stone<80)stone=Forage(6);
        var jobs=new List<int>();
        // Everyone eats a unit of food a minute: a gatherer for every four mouths while the store is
        // not full, more when it runs low.
        int hands=Food>=250?0:Math.Max(1,People.Count/4)+(Food<40?2:0);
        if(food>=0)for(int i=0;i<hands;i++)jobs.Add(food);
        if(build>=0)jobs.Add(build);
        if(wood>=0&&Wood<180)jobs.Add(wood);
        if(stone>=0&&Stone<80)jobs.Add(stone);
        if(build>=0){jobs.Add(build);jobs.Add(build);}
        for(int i=1;i<Sites.Count;i++){
            var m=Sites[i];
            if(m.K==Mine&&m.Ready&&Sites.Any(d=>Covers(m,d)&&d.Left>0&&(d.K==14?Copper<20:Tin<12)))jobs.Add(i);
        }
        for(int i=0;i<workers.Count;i++){
            int job=i<jobs.Count?jobs[i]:Food<300&&food>=0?food:wood>=0?wood:-1;
            Assign(workers[i],job);
        }
    }
    void RunTown(Town t){
        var v=t.Village;
        if(Tick<t.DisabledUntil)return;
        v.Tick=Tick-1;
        if(v.PlanKind!=0)v.LayFoundation();
        if(Tick==1||Tick%20==0)v.Plan();
        v.Step();
        foreach(var a in v.Sites)if(a.Marker!=null)a.Marker.Work=a.Work;
        t.Level=v.HasBarracks&&v.Smelted?3:v.Capacity>10?2:v.Sites.Any(a=>a.K==2&&a.Ready)?1:0;
        t.Era=v.Smelted?1:0;
        t.Reserve=v.Troops;
        if(Tick%100==0&&t.Walls<2&&v.HasBarracks&&v.Stone>=30){v.Stone-=20;t.Walls++;}
        t.Stock=v.Food+v.Wood+v.Stone+v.Tin;
    }
    // Reserve changes in the existing combat code correspond to real departures
    // and withdrawals. Reconcile immediately, including orders between ticks.
    void SyncReserve(Town t){
        var v=t.Village;if(v==null)return;
        int change=t.Reserve-v.Troops;
        while(change<0){v.People.Remove(v.People.Last(u=>u.Soldier));change++;}
        // No soldier comes from nowhere: the count follows the soldiers the town has.
        if(change>0)t.Reserve=v.Troops;
    }
    void Annex(Town t){
        foreach(var a in t.Village.Sites)if(a.Marker!=null){
            var p=a.Marker;p.Foreign=0;
            p.K=a.K;p.Left=a.Left;p.Melt=a.Melt;
        }
        t.Village=null;t.Counter=0;
        Note(t.Name+" захоплено. Будівлі перейшли під ваш контроль");CheckWin();
    }
    public List<Town> Towns=new List<Town>();
    public bool Won;
    // Two stone-age towns east of the river and Halych, a bronze-age state on the eastern edge behind Vyshhorod.
    // Saves made before Halych existed gain it on load.
    public void FoundTowns(){
        // A generated world places them by the fords instead, far enough from the water and the edges
        // for every town's own resources and plots: Vyshhorod by the road, Yavoriv by the second ford,
        // Halych on the far side of the road from it.
        bool classic=Pristine;
        int west=classic?60:East+8,span=W-8-west,top=classic?6:9;
        int away=FordB>FordA?-1:1;
        Func<int,int> row=y=>Math.Max(top,Math.Min(H-10,y));
        var plan=classic?new[]{new Town{Name="Вишгород",X=72,Y=29},new Town{Name="Яворів",X=81,Y=61},new Town{Name="Галич",X=88,Y=26,Era=1}}:
            new[]{new Town{Name="Вишгород",X=west+span/3,Y=row(FordA-3*away)},new Town{Name="Яворів",X=west+span*2/3,Y=row(FordB)},new Town{Name="Галич",X=W-8,Y=row(FordA+16*away),Era=1}};
        if(Landform>=0&&Towns.Count==0)PlanTowns(plan,west,top);
        foreach(var t in plan){
            if(Towns.Any(o=>o.Name==t.Name))continue;
            var cells=Enumerable.Range(0,W*H).Where(i=>i%W>=west&&i%W<=W-8&&i/W>=top&&i/W<=H-10)
                .OrderBy(i=>t.Dist(i%W,i/W));
            foreach(var p in cells){
                int x=p%W,y=p/W;
                if(Towns.Any(o=>o.Dist(x,y)<16))continue;
                if(!TownGround(x,y)||Sites.Any(a=>Exists(a)&&Distance(x,y,a)<=a.Radius+5)||People.Any(u=>Math.Abs(x-u.X)<5&&Math.Abs(y-u.Y)<5))continue;
                t.X=x;t.Y=y;Towns.Add(t);Add(10,x,y);Expand(t);break;
            }
            // A crowded far bank still gets its town: the free cell farthest from the others.
            if(!classic&&!Towns.Contains(t)){
                int best=cells.Where(p=>TownGround(p%W,p/W)&&!Sites.Any(a=>Exists(a)&&Distance(p%W,p/W,a)<=a.Radius+5))
                    .OrderByDescending(p=>Towns.Select(o=>o.Dist(p%W,p/W)).DefaultIfEmpty(99).Min()).DefaultIfEmpty(-1).First();
                if(best>=0){t.X=best%W;t.Y=best/W;Towns.Add(t);Add(10,t.X,t.Y);Expand(t);}
            }
        }
    }
    void Expand(Town t){
        int kind=10+t.Level;
        if(Sites.Any(a=>a.K==kind&&t.Dist(a.X,a.Y)<=9))return;
        int cx=t.X+(kind==11?6:kind==12?1:6),cy=t.Y+(kind==11?-3:kind==12?-7:4);
        for(int r=0;r<=9;r++)for(int x=cx-r;x<=cx+r;x++)for(int y=cy-r;y<=cy+r;y++){
            if(Math.Max(Math.Abs(cx-x),Math.Abs(cy-y))!=r||x<East||x>=W-3||y<3||y>=H-3||t.Dist(x,y)>9||x<t.X-2||Coast(x,y,3))continue;
            if(Sites.Any(a=>Exists(a)&&Distance(x,y,a)<=a.Radius+2)||People.Concat(Raiders).Any(u=>Math.Abs(x-u.X)<3&&Math.Abs(y-u.Y)<3))continue;
            Add(kind,x,y);return;
        }
    }
    public bool CanOwn(int x,int y){return Towns.All(t=>t.Status==Treaty.Owned||t.Dist(x,y)>10&&(t.Village==null||Math.Abs(x-t.X)>8||Math.Abs(y-t.Y)>16));}
    public void Negotiate(Town t,Treaty status){
        if(!Towns.Contains(t)||Won||status==Treaty.Owned||status==t.Status||t.Status==Treaty.Owned)return;
        if(status==Treaty.War){
            if(t.Status!=Treaty.Peace){Notice="Війну можна оголосити лише зі стану миру";return;}
            t.Next=Tick+200;t.Losses=0;
        }else if(status==Treaty.Truce){
            if(t.Status!=Treaty.War)return;
            t.Until=Tick+450;
        }else if(status==Treaty.Ally){
            if(t.Status!=Treaty.Peace||Towns.Any(a=>a.Status==Treaty.Ally)){Notice="Можливий лише один союз із мирним містом";return;}
            if(Wood<25){Notice="Для союзу потрібно 25 деревини";return;}
            Wood-=25;if(t.Village!=null){t.Village.Wood+=25;t.Stock+=25;}
            foreach(var other in Towns)if(other.Offer==Treaty.Ally)other.OfferUntil=0;
        }else if(t.Status==Treaty.War){Notice="Спочатку укладіть перемир’я";return;}
        if(status!=Treaty.War){
            Withdraw(t);SyncReserve(t);t.Siege=0;
        }
        if(status==Treaty.Peace)t.Losses=0;
        t.Status=status;t.OfferUntil=0;t.Think=Tick+200;Note(t.Name+" — "+t.State);CheckWin();
    }
    public const int Calm=3000,OfferTime=300;
    public int Power(Town t){int o=Towns.IndexOf(t)+1;return t.Reserve+t.Walls+Raiders.Count(e=>e.Origin==o);}
    public int Garrison(Town t){return Math.Min(t.Reserve,(Troops+2)/3);}
    public Treaty? Proposal(Town t){
        if(t==null||!Towns.Contains(t)||Won||Tick>=t.OfferUntil||Tick<t.DisabledUntil)return null;
        if(t.Offer==Treaty.Peace&&t.Status==Treaty.Truce&&Tick<t.Until)return Treaty.Peace;
        if(t.Offer==Treaty.Truce&&t.Status==Treaty.War)return Treaty.Truce;
        if(t.Offer==Treaty.Ally&&t.Status==Treaty.Peace&&!Towns.Any(a=>a.Status==Treaty.Ally))return Treaty.Ally;
        return null;
    }
    public bool Accept(Town t){
        var offer=Proposal(t);
        if(offer==null){Notice="Пропозиція вже недійсна";return false;}
        Negotiate(t,offer.Value);return t.Status==offer.Value;
    }
    public bool Reject(Town t){
        if(Proposal(t)==null)return false;
        t.OfferUntil=0;t.Think=Tick+400;Note(t.Name+" • Пропозицію відхилено");return true;
    }
    void Propose(Town t,Treaty offer,string text){
        t.Offer=offer;
        t.OfferUntil=offer==Treaty.Peace?Math.Min(t.Until,Tick+OfferTime):Tick+OfferTime;
        t.Think=t.OfferUntil+100;Note(t.Name+" • "+text);
    }
    bool Grow(Town t){
        if(t.Level>=3||t.Stock<30)return false;
        t.Level++;Expand(t);t.Stock-=30;Note(t.Name+" — рівень "+t.Level);return true;
    }
    bool Arm(Town t){
        if(t.Reserve>=2+t.Level||t.Stock<12)return false;
        t.Stock-=12;t.Reserve++;return true;
    }
    bool Fortify(Town t,int limit){
        if(t.Walls>=limit||t.Stock<20)return false;
        t.Stock-=20;t.Walls++;Note(t.Name+" зміцнює фортецю");return true;
    }
    void Develop(Town t){
        t.Stock=Math.Min(100,t.Stock+5*t.Level);
        bool threat=t.Status==Treaty.War||t.Status==Treaty.Truce||Troops>Power(t);
        if(threat){if(!Arm(t)&&!Fortify(t,2))Grow(t);}
        else if(!Grow(t)&&!Arm(t)&&t.Level==3)Fortify(t,1);
    }
    void Strategy(Town t){
        if(Won||Tick<t.Think)return;
        if(t.Village!=null&&t.Level==0)return;
        int power=Power(t),force=Troops;
        if(t.Status==Treaty.Peace){
            // The bronze-age state is bolder: it strikes from level 2 with a smaller edge.
            // Warriors need a smaller edge, builders a larger one.
            int edge=(t.Era>0?2:3)+(t.Village==null?0:t.Temper==1?-1:t.Temper==0?1:0);
            if((t.Level==3||t.Era>0&&t.Level>=2)&&Tick>=Calm+(t.Village==null?0:Towns.IndexOf(t)*600)&&power>=edge*force+5){
                t.Status=Treaty.War;t.Next=Tick+200;t.Losses=0;t.Think=Tick+600;t.OfferUntil=0;
                Note(t.Name+" оголошує вам війну");
            }else if(!Towns.Any(a=>a.Status==Treaty.Ally)&&(Towns.Any(a=>a!=t&&a.Status==Treaty.War)||force>power+2))
                Propose(t,Treaty.Ally,"пропонує союз за 25 деревини");
        }else if(t.Status==Treaty.War){
            if(t.Losses>=2+t.Level&&power<force)Propose(t,Treaty.Truce,"просить перемир’я");
        }else if(t.Status==Treaty.Truce)Propose(t,Treaty.Peace,"пропонує мир");
    }
    public const int MarketDelay=200, MarketStock=10;
    public bool MarketOpen(Town t){
        return t!=null&&Towns.Contains(t)&&!Won&&Tick>=t.DisabledUntil&&
            (t.Status==Treaty.Peace||t.Status==Treaty.Ally);
    }
    public class Quote {
        public int Offer,Cost,Gain,Wait;
        public string Pay,Get,Reason;
        public bool Ready {get{return Reason==null;}}
        public int WaitSeconds {get{return (Wait+9)/10;}}
    }
    // Kinds of exchange: wood for food, food for wood, food for stone and, after Exchange, food for tin.
    public const int Offers=4;
    public Quote QuoteExchange(Town t,int offer){
        var q=new Quote{Offer=offer};
        if(offer<0||offer>=Offers){q.Reason="Невідомий вид обміну";return q;}
        q.Cost=t!=null&&t.Status==Treaty.Ally?12:15;q.Gain=offer==2?6:offer==3?4:12;
        q.Pay=offer==0?"деревини":"їжі";q.Get=offer==0?"їжі":offer==1?"деревини":offer==2?"каменю":"олова";
        if(!MarketOpen(t)){q.Reason="Торгівля можлива в мирі або союзі";return q;}
        if(offer==3&&!Known(14)){q.Reason="Для купівлі олова дослідіть обмін";return q;}
        q.Wait=Math.Max(0,t.TradeAfter-Tick);
        if(q.Wait>0)q.Reason="Дочекайтеся наступного обміну";
        else if(t.Village!=null?(offer==0?t.Village.Food:offer==1?t.Village.Wood:offer==2?t.Village.Stone:t.Village.Tin)<q.Gain:t.Stock<MarketStock)q.Reason="Місту бракує запасів для обміну";
        else if((offer==0?Wood:Food)<q.Cost)q.Reason=offer==0?"Бракує деревини":"Бракує їжі";
        return q;
    }
    public const int TradeHistory=10,DealRetry=50;
    public bool SetDeal(Town t,int offer,int keep){
        if(t==null||!Towns.Contains(t)||offer<0||offer>=Offers||keep<0){Notice="Невірні умови угоди";return false;}
        if(!MarketOpen(t)){Notice="Угода можлива лише в мирі або союзі";return false;}
        var q=QuoteExchange(t,offer);
        t.DealOffer=offer;t.DealKeep=keep;t.DealNext=Tick+MarketDelay;
        Note(t.Name+" • Регулярний обмін: "+q.Cost+" "+q.Pay+" → "+q.Gain+" "+q.Get+", залишок "+keep);return true;
    }
    public bool CancelDeal(Town t){
        if(t==null||!Towns.Contains(t)||t.DealOffer<0){Notice="Угоди з цим містом немає";return false;}
        EndDeal(t,"скасовано");return true;
    }
    void EndDeal(Town t,string why){t.DealOffer=-1;t.DealNext=0;Note(t.Name+" • Регулярний обмін "+why);}
    // Runs every tick; refusals are silent and simply retry later.
    void Deal(Town t){
        if(t.DealOffer<0)return;
        if(t.Status==Treaty.War||t.Status==Treaty.Owned){EndDeal(t,t.Status==Treaty.War?"скасовано через війну":"скасовано: місто захоплено");return;}
        if(Tick<t.DealNext)return;
        var q=QuoteExchange(t,t.DealOffer);
        if(q.Wait>0){t.DealNext=t.TradeAfter;return;}
        if(!q.Ready||(t.DealOffer==0?Wood:Food)-q.Cost<t.DealKeep){t.DealNext=Tick+DealRetry;return;}
        Exchange(t,t.DealOffer);t.DealNext=t.TradeAfter;
    }
    public bool Exchange(Town t,int offer){
        var q=QuoteExchange(t,offer);
        if(!q.Ready){Notice=q.Reason;return false;}
        if(offer==0){Wood-=q.Cost;Food+=q.Gain;}
        else if(offer==1){Food-=q.Cost;Wood+=q.Gain;}
        else if(offer==2){Food-=q.Cost;Stone+=q.Gain;}
        else {Food-=q.Cost;Tin+=q.Gain;}
        if(t.Village==null)t.Stock-=MarketStock;
        else{
            var v=t.Village;
            if(offer==0){v.Wood+=q.Cost;v.Food-=q.Gain;}
            else{v.Food+=q.Cost;if(offer==1)v.Wood-=q.Gain;else if(offer==2)v.Stone-=q.Gain;else v.Tin-=q.Gain;}
            t.Stock=v.Food+v.Wood+v.Stone+v.Tin;
        }
        t.TradeAfter=Tick+MarketDelay;
        t.Trades.Add(new Trade{Tick=Tick,Offer=offer,Gave=offer==0?"Деревина":"Їжа",Paid=q.Cost,Got=offer==0?"Їжа":offer==1?"Деревина":offer==2?"Камінь":"Олово",Received=q.Gain});
        if(t.Trades.Count>TradeHistory)t.Trades.RemoveRange(0,t.Trades.Count-TradeHistory);
        Note(t.Name+" • Обмін завершено. Отримано "+q.Gain+" "+q.Get);
        return true;
    }
    public string AidBlock(Town t){
        if(t==null||!Towns.Contains(t)||Won||t.Status!=Treaty.Ally)return "Потрібен союз із містом";
        if(t.SentAid)return "Це місто вже передало загін";
        if(!Towns.Any(a=>a.Status==Treaty.War))return "Підкріплення доступне під час війни";
        if(Tick<t.DisabledUntil||t.Reserve<2)return "Потрібно 2 воїни в резерві союзника";
        if(Waiting+2>Capacity)return "Потрібні 2 вільні місця в житлі";
        return null;
    }
    public bool CallAid(Town t){
        string reason=AidBlock(t);
        if(reason!=null){Notice=reason;return false;}
        var grid=Grid();
        foreach(var u in People.Concat(Raiders))grid[Cell(u)]=true;
        var cells=new List<int>();
        for(int r=4;r<=7&&cells.Count<2;r++)
            for(int y=t.Y-r;y<=t.Y+r&&cells.Count<2;y++){
                int x=t.X-r;
                if(x>=0&&x<W&&y>=0&&y<H&&!grid[x+y*W])cells.Add(x+y*W);
            }
        if(cells.Count<2){Notice="Звільніть західний підхід до фортеці";return false;}
        t.Reserve-=2;SyncReserve(t);t.SentAid=true;
        foreach(var u in People)u.Selected=false;
        foreach(int cell in cells)People.Add(new Villager{X=cell%W,Y=cell/W,Selected=true,Soldier=true,Angle=-90});
        Note(t.Name+" • Два списники під вашим командуванням. Виберіть «Вести загін»");
        return true;
    }
    void Withdraw(Town t){
        int origin=Towns.IndexOf(t)+1;
        foreach(var e in Raiders.Where(u=>u.Origin==origin).ToArray()){
            RemoveEnemy(Raiders.IndexOf(e));Recall(t,e);
        }
    }
    // A town with an economy of its own fights with the soldiers it trained: they leave its ranks
    // from where they stand, with their arms and wounds, no tougher than ours.
    Villager Levy(Town t,bool defend){
        var v=t.Village;
        var u=v.People.Where(a=>a.Soldier&&!a.Inside&&a.HP>0).OrderBy(a=>t.Dist(a)).FirstOrDefault();
        if(u==null)return null;
        v.People.Remove(u);Idle(u);
        u.Origin=Towns.IndexOf(t)+1;u.Guard=defend;u.Selected=false;u.Carry=0;u.Reload=0;u.Pioneer=false;
        return u;
    }
    // Back to the ranks of its town, walking home; a town without an economy only counts it.
    void Recall(Town t,Villager e){
        if(t.Village==null){t.Reserve=Math.Min(6,t.Reserve+1);return;}
        var v=t.Village;
        int hp=e.Sword?SwordHP:100;
        e.HP=Math.Max(1,e.HP*hp/Math.Max(1,e.MaxHP));e.MaxHP=hp;
        e.Origin=0;e.Guard=false;e.Damage=0;Idle(e);
        var grid=Grid();foreach(var u in v.People)grid[u.Path.Count>0?u.Path.Last():Cell(u)]=true;
        for(int r=3;r<=7;r++)for(int y=t.Y-r;y<=t.Y+r;y++)for(int x=t.X-r;x<=t.X+r;x++){
            if(Math.Max(Math.Abs(x-t.X),Math.Abs(y-t.Y))!=r||x<0||x>=W||y<0||y>=H||grid[x+y*W])continue;
            if(Route(e,-(x+y*W)-2)){r=8;y=H;break;}
        }
        if(e.Path.Count==0)Idle(e);
        v.People.Add(e);t.Reserve=v.Troops;
    }
    void RemoveEnemy(int i){
        Raiders.RemoveAt(i);
        foreach(var u in People)if(u.Target==i)u.Target=-1;else if(u.Target>i)u.Target--;
    }
    public void March(Town t){
        if(!People.Any(u=>u.Selected&&u.Soldier))Muster();
        if(!People.Any(u=>u.Selected&&u.Soldier)){Notice="Спочатку найміть військо";return;}
        foreach(var u in People)if(!u.Soldier)u.Selected=false;
        Command(t.X-5,t.Y,-1);
    }
    void Send(Town t,bool defend,int count){
        var grid=Grid();
        for(int i=0;i<15&&count>0;i++){
            int x=t.X-4-i/5,y=t.Y-2+i%5;
            if(grid[x+y*W]||Raiders.Any(u=>Cell(u)==x+y*W||u.Path.Count>0&&u.Path.Last()==x+y*W))continue;
            if(t.Village!=null){
                // The garrison forms up in front of the fortress; an attack marches on the hall.
                var u=Levy(t,defend);if(u==null)break;
                if(defend?!Route(u,-(x+y*W)-2):!Route(u,0)){Recall(t,u);if(defend)continue;break;}
                Raiders.Add(u);count--;t.Reserve=t.Village.Troops;continue;
            }
            var e=new Villager{X=x,Y=y,Musket=true,Soldier=true,Angle=-90,Origin=Towns.IndexOf(t)+1,Guard=defend};
            e.MaxHP=e.HP;
            if(!defend&&!Route(e,0))continue;
            Raiders.Add(e);count--;t.Reserve--;
        }
        if(!defend&&Raiders.Any(e=>e.Origin==Towns.IndexOf(t)+1))Note(t.Name+" відправляє загін до вашої зали");
    }
    public const int JoinDelay=900;
    // An ally at peace joins the player's war: every 90 s it sends two musketeers from its reserve
    // that march on the enemy town by themselves. They fight and besiege like the player's own troops.
    void Join(Town t){
        var foe=Towns.FirstOrDefault(o=>o.Status==Treaty.War);
        if(foe==null||Tick<t.JoinNext||t.Reserve<3)return;
        var grid=Grid();foreach(var u in People.Concat(Raiders))grid[Cell(u)]=true;
        int origin=Towns.IndexOf(t)+1,sent=0;
        for(int r=4;r<=7&&sent<2;r++)for(int y=t.Y-r;y<=t.Y+r&&sent<2;y++){
            int x=t.X-r;if(x<0||x>=W||y<0||y>=H||grid[x+y*W])continue;
            // A town with an economy sends two of the soldiers it trained, from where they stand.
            var u=t.Village!=null?Levy(t,false):new Villager{X=x,Y=y,Soldier=true,Musket=true,Angle=-90,Origin=origin};
            if(u==null)break;
            int goal=Enumerable.Range(0,W*H).Where(i=>!grid[i]&&foe.Dist(i%W,i/W)>=5&&foe.Dist(i%W,i/W)<=6&&i%W<foe.X)
                .OrderBy(i=>Math.Abs(i/W-foe.Y)).DefaultIfEmpty(-1).First();
            if(goal<0||!Route(u,-goal-2)){if(t.Village!=null){Recall(t,u);break;}continue;}
            if(t.Village==null)grid[x+y*W]=true;
            grid[goal]=true;People.Add(u);sent++;
        }
        if(sent==0)return;
        t.Reserve=t.Village!=null?t.Village.Troops:t.Reserve-sent;t.JoinNext=Tick+JoinDelay;Note(t.Name+" посилає загін на "+foe.Name);
    }
    public const int CounterDelay=300,Retake=100;
    // What the counterattack goes for: the captured storehouse, or the fortress of a town that had none.
    public int Stronghold(Town t){
        int store=Enumerable.Range(0,Sites.Count).Where(i=>Sites[i].K==2&&Sites[i].Ready&&t.Dist(Sites[i].X,Sites[i].Y)<=9)
            .OrderBy(i=>t.Dist(Sites[i].X,Sites[i].Y)).DefaultIfEmpty(-1).First();
        return store>=0?store:Sites.FindIndex(a=>a.K==10&&a.X==t.X&&a.Y==t.Y);
    }
    // The survivors come from behind the town, east of it, and march on the stronghold.
    void CounterAttack(Town t){
        int goal=Stronghold(t),origin=Towns.IndexOf(t)+1,count=1+t.Level;
        if(goal<0){t.Counter=0;return;}
        var grid=Grid();
        for(int i=0;i<30&&count>0;i++){
            int x=Math.Min(W-4,t.X+6+i/6),y=t.Y-3+i%6;
            if(y<0||y>=H||grid[x+y*W]||Raiders.Any(u=>Cell(u)==x+y*W)||People.Any(u=>Cell(u)==x+y*W))continue;
            var e=new Villager{X=x,Y=y,Musket=true,Soldier=true,Angle=-90,Origin=origin};
            if(!Route(e,goal))continue;
            e.Job=goal;Raiders.Add(e);count--;
        }
        if(!Raiders.Any(e=>e.Origin==origin)){t.Counter=0;CheckWin();return;}
        t.Counter=-1;t.Siege=0;Note(t.Name+": залишки війська йдуть відбивати "+(Sites[goal].K==2?"склад":"фортецю")+"! Захистіть його");
    }
    void Hold(Town t){
        int origin=Towns.IndexOf(t)+1;
        if(!Raiders.Any(e=>e.Origin==origin)){t.Counter=0;t.Siege=0;Note("Контратаку відбито. "+t.Name+" у ваших руках");CheckWin();return;}
        int goal=Stronghold(t);if(goal<0){t.Counter=0;return;}
        var g=Sites[goal];
        bool at=Raiders.Any(e=>e.Origin==origin&&Distance(Cell(e)%W,Cell(e)/W,g)<=g.Radius+2);
        bool guarded=People.Any(u=>u.Soldier&&Distance(Cell(u)%W,Cell(u)/W,g)<=g.Radius+4);
        t.Siege=at&&!guarded?t.Siege+1:Math.Max(0,t.Siege-2);
        if(t.Siege<Retake)return;
        // Retaken: the survivors become the garrison again and the war goes on.
        t.Status=Treaty.War;t.Counter=0;t.Siege=0;t.Reserve=0;t.Losses=0;t.Next=Tick+300;Withdraw(t);
        foreach(var site in Sites)if((site.K==1||site.K==2||site.K==9)&&site.Ready&&t.Dist(site.X,site.Y)<=9)site.K=site.K==9?13:site.K+10;
        Note(t.Name+" відбито ворогом. Війна триває");
    }
    void CheckWin(){
        if(Won||Towns.Count<2||!Towns.Any(t=>t.Status==Treaty.Owned))return;
        if(Towns.All(t=>t.Status==Treaty.Owned&&t.Counter==0||t.Status==Treaty.Ally)){
            Won=true;Note("Перемога! Усі землі під контролем вашої сторони");
        }
    }
    // A town at war lays down a warship as we do: in a port of its own, for the same planks, bronze,
    // timber and coin, and it takes the same minute on the slip. One at a time, and not for four
    // minutes after the last one was sunk.
    void Warship(Town t,int origin){
        var v=t.Village;
        if(v==null||!v.Known(Shipbuilding)||Tick<t.Shipyard||Corsairs.Any(c=>c.Origin==origin)||v.Fleet.Count>0)return;
        int port=v.Sites.FindIndex(a=>a.K==Port&&a.Ready&&a.Harm==0);
        if(port<0||v.Sites[port].Keel>0)return;
        if(v.Shortage(0,FrigateWood,0,FrigatePlanks,FrigateBronze,FrigateGold)!=null)return;
        if(v.BuildFrigate(port))Note(t.Name+" закладає бойовий фрегат");
    }
    // A frigate off the town's slip joins the enemy fleet.
    void Launched(Town t,int origin){
        var v=t.Village;
        if(v==null||v.Fleet.Count==0)return;
        foreach(var f in v.Fleet){f.Origin=origin;f.Selected=false;f.Path.Clear();f.Goal=-1;Corsairs.Add(f);}
        v.Fleet.Clear();Note(t.Name+" спускає на воду бойовий фрегат");
    }
    void Politics(){
        for(int i=0;i<Towns.Count;i++){
            var t=Towns[i];
            if(t.Village!=null){SyncReserve(t);RunTown(t);Launched(t,i+1);}
            Deal(t);
            if(t.Status==Treaty.Owned&&t.Counter>0&&Tick>=t.Counter)CounterAttack(t);
            else if(t.Status==Treaty.Owned&&t.Counter<0)Hold(t);
            if(t.Status==Treaty.Truce&&Tick>=t.Until){
                t.OfferUntil=0;t.Status=Treaty.War;t.Next=Tick+120;Note(t.Name+" — перемир’я завершено");
            }
            if(Tick%100==0){
                if(t.Status==Treaty.Owned){Food+=5;Wood+=4;Stone+=1;continue;}
                if(Tick>=t.DisabledUntil){
                    if(t.Village==null)Develop(t);
                    Strategy(t);
                    if(t.Status==Treaty.Ally){if(t.Village==null){Food+=3;Wood+=2;}
                        else if(t.Village.Food>=13&&t.Village.Wood>=7){t.Village.Food-=3;t.Village.Wood-=2;t.Stock-=5;Food+=3;Wood+=2;}
                        Join(t);SyncReserve(t);}
                }
            }
            if(t.Status!=Treaty.War)continue;
            Warship(t,i+1);
            // A frigate off the shore draws the garrison out as an army at the gates does.
            bool close=People.Any(u=>u.Soldier&&t.Dist(u)<=9)||Fleet.Any(f=>t.Dist((int)Math.Round(f.X),(int)Math.Round(f.Y))<=FrigateReach);
            bool held=People.Any(u=>u.Soldier&&u.Path.Count==0&&t.Dist(u)<=7);
            if(close&&t.Reserve>0)Send(t,true,Math.Min(t.Reserve,6));
            if(!close&&Raiders.Any(e=>e.Origin==i+1&&e.Guard)){
                foreach(var e in Raiders.Where(e=>e.Origin==i+1&&e.Guard).ToArray()){
                    RemoveEnemy(Raiders.IndexOf(e));if(t.Village!=null)Recall(t,e);else t.Reserve++;
                }
            }
            if(!close&&Tick>=t.Next&&!Raiders.Any(e=>e.Origin==i+1)){
                int send=Math.Min(t.Reserve-Garrison(t),2+t.Level);
                if(send>=2&&2*send>=Troops+t.Losses/2){Send(t,false,send);t.Next=Tick+500;}
                else t.Next=Tick+200;
            }
            SyncReserve(t);
            if(!held)t.Siege=Math.Max(0,t.Siege-2);
            else if(t.Reserve==0&&!Raiders.Any(e=>e.Origin==i+1&&t.Dist(e)<=9))t.Siege++;
            if(t.Siege>=100){
                Withdraw(t);t.Status=Treaty.Owned;t.Reserve=0;t.OfferUntil=0;t.Siege=0;t.Counter=Tick+CounterDelay;
                if(t.Village!=null){Annex(t);continue;}
                foreach(var site in Sites)if(site.K>=11&&site.K<=13&&t.Dist(site.X,site.Y)<=9)site.K=site.K==13?9:site.K-10;
                Note(t.Name+" захоплено. Відкрито будівництво та дохід. Готуйтеся до контратаки");CheckWin();
            }
        }
    }
 }
}


