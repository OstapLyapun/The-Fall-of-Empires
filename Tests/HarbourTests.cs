using System;
using System.IO;
using System.Linq;
using FoE;
class HarbourTests {
 static void Check(bool ok,string message){if(!ok){Console.WriteLine(message);Environment.Exit(1);}}
 // The frigate: research first, then planks, bronze, timber and coin at a port, a minute on the slip,
 // a course over water only, broadsides at enemy soldiers and musket fire back; a save keeps the fleet.
 static void Frigate(Settlement s,int port,string path){
    int w=Settlement.W;
    s.Planks=Settlement.FrigatePlanks;s.Bronze=Settlement.FrigateBronze;s.Wood=Settlement.FrigateWood;s.Gold=Settlement.FrigateGold;
    Check(!s.BuildFrigate(port)&&s.Notice.Contains("кораблебудування")&&s.Planks==Settlement.FrigatePlanks,"frigate needs shipbuilding");
    s.Science[Settlement.Shipbuilding]=Settlement.Duration[Settlement.Shipbuilding];
    s.Planks--;
    Check(!s.BuildFrigate(port)&&s.Notice.Contains("1 дощок")&&s.Bronze==Settlement.FrigateBronze,"frigate needs planks");
    s.Planks++;
    Check(s.BuildFrigate(port)&&s.Planks==0&&s.Bronze==0&&s.Wood==0&&s.Gold==0&&!s.BuildFrigate(port),"one frigate on the slip");
    for(int t=0;t<Settlement.FrigateTime&&s.Fleet.Count==0;t++)s.Step();
    Check(s.Fleet.Count==1&&s.Sites[port].Keel==0,"launched");
    var f=s.Fleet[0];
    Check(Settlement.Water((int)f.X,(int)f.Y),"afloat");
    // The water cell furthest from the launch that the water reaches.
    int from=(int)f.X+(int)f.Y*w,far=from;
    var seen=new bool[w*Settlement.H];var open=new System.Collections.Generic.Queue<int>();open.Enqueue(from);seen[from]=true;
    while(open.Count>0){int c=open.Dequeue();far=c;foreach(int q in new[]{c+1,c-1,c+w,c-w}){
        if(q<0||q>=seen.Length||Math.Abs(q%w-c%w)>1||seen[q]||!Settlement.Water(q%w,q/w))continue;seen[q]=true;open.Enqueue(q);}}
    Check(!s.Sail(far%w,far/w),"only selected frigates sail");
    f.Selected=true;
    Check(s.Sail(far%w,far/w)&&f.Goal==far&&f.Path.All(c=>Settlement.Water(c%w,c/w)),"course over water");
    for(int t=0;t<20;t++)s.Step();
    s.Save(path);s=Settlement.Load(path);f=s.Fleet[0];
    Check(s.Fleet.Count==1&&f.Goal==far&&f.Path.Count>0&&f.HP==Settlement.FrigateHP,"fleet saved");
    for(int t=0;t<20000&&f.Goal>=0;t++){s.Step();Check(Settlement.Water((int)Math.Round(f.X),(int)Math.Round(f.Y)),"stays on water");}
    Check((int)f.X+(int)f.Y*w==far,"arrived");
    // An enemy musketeer on the nearest dry cell past point-blank range: the frigate turns its side,
    // fires, and he fires back.
    int shore=Enumerable.Range(0,seen.Length).Where(c=>!Settlement.Water(c%w,c/w)&&f.Range(c%w,c/w)>=Settlement.FrigateNear*Settlement.FrigateNear)
        .OrderBy(c=>(c%w-f.X)*(c%w-f.X)+(c/w-f.Y)*(c/w-f.Y)).First();
    double gap=Math.Sqrt((shore%w-f.X)*(shore%w-f.X)+(shore/w-f.Y)*(shore/w-f.Y));
    s.Raiders.Add(new Villager{X=shore%w,Y=shore/w,Musket=true,Soldier=true,HP=Settlement.GunHit,Origin=1});
    for(int t=0;t<Settlement.FrigateDelay*6&&s.Raiders.Count>0;t++)s.Step();
    Check(gap>Settlement.FrigateReach||s.Raiders.Count==0&&f.Fired>0,"broadsides");
    Check(gap>8||f.HP<Settlement.FrigateHP,"musket fire back");
    Console.WriteLine("shore "+gap.ToString("0.0")+" hp "+f.HP);
 }
 // A sea fight in the sandbox: an enemy frigate hunts ours, both fire broadsides and one goes down;
 // alone it shells a soldier on the shore, then a building, and a town at war sends its own warship.
 static void Sea(){
    var s=Settlement.Generate(1,7,Settlement.Mediterranean);s.Godlike();
    int w=Settlement.W,h=Settlement.H;
    Func<int,bool> open=c=>{int x=c%w,y=c/w;if(x<2||y<2||x>=w-2||y>=h-2)return false;for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)if(!Settlement.Water(x+i,y+j))return false;return true;};
    int a=Enumerable.Range(0,w*h).Where(open).OrderBy(c=>Settlement.Distance(c%w,c/w,s.Sites[0])).First();
    var steps=new int[w*h];for(int i=0;i<steps.Length;i++)steps[i]=-1;
    var q=new System.Collections.Generic.Queue<int>();q.Enqueue(a);steps[a]=0;
    while(q.Count>0){int c=q.Dequeue();foreach(int n in new[]{c+1,c-1,c+w,c-w}){if(n<0||n>=w*h||Math.Abs(n%w-c%w)>1||steps[n]>=0||!Settlement.Water(n%w,n/w))continue;steps[n]=steps[c]+1;q.Enqueue(n);}}
    int b=Enumerable.Range(0,w*h).Where(c=>open(c)&&steps[c]>=22).OrderBy(c=>steps[c]).First();
    Check(s.Spawn(Settlement.SpawnFrigate,a%w,a/w)&&s.Spawn(Settlement.SpawnCorsair,b%w,b/w)&&s.Corsairs.Count==1&&s.Corsairs[0].Origin==Settlement.GodFoe,"spawn both sides");
    var ours=s.Fleet[0];var foe=s.Corsairs[0];double gap=ours.Range(foe);
    for(int t=0;t<60;t++)s.Step();
    Check(ours.Range(foe)<gap,"the enemy closes in");
    int ourShot=-1,foeShot=-1;
    for(int t=0;t<4000&&s.Fleet.Count>0&&s.Corsairs.Count>0;t++){
        s.Step();
        if(ours.Fired==s.Tick)ourShot=(int)ours.Target;
        if(foe.Fired==s.Tick)foeShot=(int)foe.Target;
    }
    Check(ourShot==(int)Settlement.Struck.Ship&&foeShot==(int)Settlement.Struck.Ship,"ship against ship: "+ourShot+" "+foeShot);
    Check(s.Fleet.Count+s.Corsairs.Count<2,"a ship goes down");
    s.Fleet.Clear();s.Corsairs.Clear();
    // A soldier on the dry cell nearest to open water, and an enemy frigate off the shore.
    int shore=Enumerable.Range(0,w*h).Where(c=>!Settlement.Water(c%w,c/w)&&s.Fit(c%w,c/w)&&Enumerable.Range(0,w*h).Any(o=>open(o)&&Math.Abs(o%w-c%w)<=5&&Math.Abs(o/w-c/w)<=5)).First();
    int sea=Enumerable.Range(0,w*h).Where(o=>open(o)&&Math.Abs(o%w-shore%w)<=5&&Math.Abs(o/w-shore/w)<=5).First();
    foreach(var u in s.People)u.Selected=false;
    Check(s.Spawn(1,shore%w,shore/w)&&s.People.Last().Soldier,"a swordsman on the shore");
    var man=s.People.Last();int hp=man.HP;
    Check(s.Spawn(Settlement.SpawnCorsair,sea%w,sea/w),"an enemy frigate off the shore");
    foe=s.Corsairs[0];
    for(int t=0;t<Settlement.FrigateDelay+5&&man.HP==hp&&s.People.Contains(man);t++)s.Step();
    Check(foe.Target==Settlement.Struck.Shore&&(man.HP<hp||!s.People.Contains(man)),"shells the soldier");
    s.People.RemoveAll(u=>u.Soldier);
    string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
    try{s.Save(path);var back=Settlement.Load(path);Check(back.Corsairs.Count==1&&back.Corsairs[0].Origin==Settlement.GodFoe&&back.Corsairs[0].HP==foe.HP,"enemy fleet saved");}
    finally{File.Delete(path);}
    // A building within gunshot of the water, once the enemy has come to rest off our hall.
    for(int t=0;t<2000&&(t<30||foe.Path.Count>0);t++)s.Step();
    int bx=-1,by=-1;
    for(int y=3;y<h-3&&bx<0;y++)for(int x=3;x<w-3;x++)if(foe.Range(x,y)<=36&&foe.Range(x,y)>=16&&s.CanPlace(9,x,y)){bx=x;by=y;break;}
    if(bx>=0){
        Check(s.Build(9,bx,by),"barracks on the shore");
        var fort=s.Sites.Last();
        for(int t=0;t<Settlement.FrigateDelay*8&&fort.Harm==0&&fort.K==9;t++)s.Step();
        Check(foe.Target==Settlement.Struck.Building&&(fort.Harm>0||fort.K!=9),"shells the building");
    }else Console.WriteLine("no building plot by the water");
    // A town at war builds its frigate as we do: in a port of its own, for planks, bronze, timber and
    // coin, and only after a minute on the slip; with no port it has none.
    var world=Settlement.Generate(1,7,Settlement.Mediterranean);
    int town=-1,px=-1,py=-1;
    for(int i=0;i<world.Towns.Count&&town<0;i++){
        var c=world.Towns[i];
        for(int y=Math.Max(3,c.Y-16);y<=Math.Min(h-4,c.Y+16)&&town<0;y++)for(int x=Math.Max(3,c.X-16);x<=Math.Min(w-4,c.X+16);x++)
            if(c.Village.CanPlace(Settlement.Port,x,y)){town=i;px=x;py=y;break;}
    }
    if(town>=0){
        var t=world.Towns[town];var v=t.Village;t.Status=Treaty.War;t.Think=100000;
        v.Science[Settlement.Shipbuilding]=Settlement.Duration[Settlement.Shipbuilding];
        Action stock=()=>{v.Wood=Settlement.FrigateWood;v.Bronze=Settlement.FrigateBronze;v.Planks=Settlement.FrigatePlanks;v.Gold=Settlement.FrigateGold+50;};
        stock();world.Step();
        Check(world.Corsairs.Count==0&&v.Bronze==Settlement.FrigateBronze,"no port, no warship");
        v.Sites.Add(new Place{K=Settlement.Port,X=px,Y=py});
        stock();world.Step();
        Check(world.Corsairs.Count==0&&v.Bronze==0&&v.Planks==0&&v.Sites.Last().Keel>0,"the keel is laid and paid for");
        for(int i=0;i<Settlement.FrigateTime+2&&world.Corsairs.Count==0;i++)world.Step();
        Check(world.Corsairs.Count==1&&world.Corsairs[0].Origin==town+1&&v.Fleet.Count==0,"a warship from "+t.Name);
        stock();world.Step();Check(world.Corsairs.Count==1&&v.Sites.Last().Keel==0,"one at a time");
        t.Status=Treaty.Truce;t.Until=world.Tick+100000;var ship=world.Corsairs[0];ship.Reload=0;
        for(int i=0;i<50;i++)world.Step();
        Check(ship.Fired<=0&&ship.Path.Count==0,"a ship of a town at peace holds its fire");
    }else Console.WriteLine("no town by the sea");
    Console.WriteLine("sea ok");
 }
 // The guns fire from the side only, never point-blank, and never all find the mark.
 static void Gunnery(){
    var s=Settlement.Generate(1,7,Settlement.Mediterranean);s.Godlike();
    int w=Settlement.W,h=Settlement.H;
    Func<int,int,bool> open=(x,y)=>{if(x<2||y<2||x>=w-2||y>=h-2)return false;for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)if(!Settlement.Water(x+i,y+j))return false;return true;};
    // Two ships on one row of open water, six cells apart: the enemy dead ahead of ours.
    int ax=-1,ay=-1;
    for(int y=2;y<h-2&&ax<0;y++)for(int x=2;x<w-8;x++)if(Enumerable.Range(0,7).All(i=>open(x+i,y))){ax=x;ay=y;break;}
    Check(ax>=0,"open water for a duel");
    Check(s.Spawn(Settlement.SpawnFrigate,ax,ay)&&s.Spawn(Settlement.SpawnCorsair,ax+6,ay),"two ships");
    var ours=s.Fleet[0];var foe=s.Corsairs[0];
    ours.Angle=0;foe.Angle=180;ours.Reload=foe.Reload=0;
    Check(!Settlement.Abeam(ours,foe.X,foe.Y)&&Settlement.Abeam(new Settlement.Frigate{X=ax,Y=ay,Angle=90},foe.X,foe.Y)&&Settlement.Abeam(new Settlement.Frigate{X=ax,Y=ay,Angle=-70},foe.X,foe.Y),"abeam is the side");
    s.Step();
    Check(ours.Fired<0&&foe.Fired<0,"no shot over the bow");
    int turned=-1;
    for(int t=0;t<200&&turned<0;t++){s.Step();if(ours.Fired>0)turned=t;}
    Check(turned>0&&Math.Abs(Math.Abs(ours.Angle)-90)<=Settlement.BeamArc+Settlement.TurnRate,"turns its side and fires: "+turned+" "+ours.Angle);
    Check(foe.Fired>0,"the enemy too");
    // Point-blank: two cells apart, nothing is fired.
    s.Fleet.Clear();s.Corsairs.Clear();
    Check(s.Spawn(Settlement.SpawnFrigate,ax,ay)&&s.Spawn(Settlement.SpawnCorsair,ax+2,ay),"side by side");
    ours=s.Fleet[0];foe=s.Corsairs[0];ours.Angle=90;foe.Angle=90;ours.Reload=foe.Reload=0;
    int hp=foe.HP;
    for(int t=0;t<5;t++)s.Step();
    Check(ours.Fired<0&&foe.HP==hp,"not point-blank");
    // Over many broadsides two guns always miss, and at range fewer balls hit.
    int[] near=new int[Settlement.Guns+1],far=new int[Settlement.Guns+1];
    s.Fleet.Clear();s.Corsairs.Clear();
    Check(s.Spawn(Settlement.SpawnFrigate,ax,ay)&&s.Spawn(Settlement.SpawnCorsair,ax+6,ay),"a duel again");
    ours=s.Fleet[0];foe=s.Corsairs[0];
    for(int n=0;n<400;n++){
        foreach(var f in new[]{ours,foe}){f.Angle=90;f.Reload=0;f.HP=Settlement.FrigateHP;f.Path.Clear();}
        foe.X=ax+(n%2==0?3:9);
        s.Step();
        if(ours.Fired!=s.Tick)continue;
        int hits=0;for(int b=ours.Hits;b!=0;b&=b-1)hits++;
        (n%2==0?near:far)[hits]++;
        Check(hits<=Settlement.Guns-Settlement.Misses&&ours.Hits<(1<<Settlement.Guns),"two always miss");
    }
    Func<int[],double> mean=c=>{double sum=0,all=0;for(int i=0;i<c.Length;i++){sum+=i*c[i];all+=c[i];}return all>0?sum/all:-1;};
    Check(near.Sum()>50&&far.Sum()>50&&mean(near)>mean(far)&&mean(far)>0&&near[Settlement.Guns-Settlement.Misses]>0,"aim falls with range: "+mean(near).ToString("0.0")+" "+mean(far).ToString("0.0"));
    Console.WriteLine("gunnery ok: near "+mean(near).ToString("0.0")+", far "+mean(far).ToString("0.0")+" hits of "+Settlement.Guns);
 }
 static void Main(){
    Gunnery();
    Sea();
    for(int land=0;land<5;land++){
        var s=Settlement.Generate(0,42,land);
        s.All();
        const int k=Settlement.Port;
        int w=Settlement.W,h=Settlement.H;
        int found=-1,nearest=int.MaxValue;
        for(int y=3;y<h-3;y++)for(int x=3;x<w-3;x++){
            int d=Settlement.Distance(x,y,s.Sites[0]);
            if(d<nearest&&s.CanPlace(k,x,y)){found=x+y*w;nearest=d;}
        }
        Check(found>=0,"no coast on "+land);
        int px=found%w,py=found/w;
        int inland=Enumerable.Range(0,w*h).First(i=>s.Fit(i%w,i/w)&&!Settlement.Shore(i%w,i/w));
        int water=Enumerable.Range(0,w*h).First(i=>Settlement.Water(i%w,i/w));
        int wood=s.Wood,stone=s.Stone;
        foreach(int i in new[]{inland,water}){
            Check(!s.CanPlace(k,i%w,i/w)&&!s.Build(k,i%w,i/w),"off shore");
            Check(s.Wood==wood&&s.Stone==stone,"charged on failure");
        }
        Check(s.Build(k,px,py),"build "+s.Notice);
        var a=s.Sites.Last();
        Check(a.K==k&&!a.Ready&&wood-s.Wood==60&&stone-s.Stone==20,"foundation");
        Check(!s.CanPlace(k,px,py),"overlap");
        for(int tick=0;tick<2000&&!a.Ready;tick++)s.Step();
        Check(a.Ready,"unreachable "+land);
        int berth=s.Sites.IndexOf(a);
        s.Gold=Settlement.BoatPrice-1;
        Check(!s.BuyBoat(berth)&&a.Boat==null,"insufficient coin");
        s.Gold=60;
        Check(s.BuyBoat(berth)&&s.Gold==40&&!s.BuyBoat(berth)&&s.Gold==40,"one paid boat");
        var boat=a.Boat;
        Console.WriteLine("route "+land+" "+boat.Route.Length);
        foreach(int cell in boat.Route)Check(Settlement.Water(cell%w,cell/w),"water only");
        Check(boat.Route.Length>=2,"moving");
        for(int t=0;t<50;t++)s.Step();
        Check(boat.Tick==50&&boat.Trips==0,"outbound");
        s.Paused=true;s.Step();s.Paused=false;Check(boat.Tick==50,"pause");
        int savedTick=s.Tick;s.Tick=3*Settlement.SeasonTicks+1;s.Step();s.Tick=savedTick;
        Check(boat.Tick==50,"frozen water");
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
        try{
            s.Save(path);s=Settlement.Load(path);
            int i=s.Sites.FindIndex(p=>p.K==k);
            Check(i>=0&&s.Sites[i].Ready&&Settlement.PortFacing(px,py)>=0,"restore");
            boat=s.Sites[i].Boat;
            Check(boat!=null&&boat.Tick==50&&boat.Route.Length>=2,"restore at sea");
            for(int t=50;t<Settlement.TripTime-1;t++)s.Step();
            Check(boat.Trips==0,"no early payout");
            s.Consumption=0;int food=s.Food;s.Step();
            Check(boat.Trips==1&&boat.Tick==0&&s.Food==food+5,"pay once at dock");
            for(int t=0;t<Settlement.TripTime;t++)s.Step();
            Check(boat.Trips==2,"repeat");
            Frigate(s,i,path);
            i=s.Sites.FindIndex(p=>p.K==k);
            Check(s.Demolish(i)&&s.Sites[i].Boat==null&&s.CanPlace(k,px,py),"demolition");
        }finally{File.Delete(path);}
        Console.WriteLine("ok "+land);
    }
 }
}
