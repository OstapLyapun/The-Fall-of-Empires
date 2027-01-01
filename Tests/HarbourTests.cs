using System;
using System.IO;
using System.Linq;
using FoE;
class HarbourTests {
 static void Check(bool ok,string message){if(!ok){Console.WriteLine(message);Environment.Exit(1);}}
 static void Main(){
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
            Check(s.Demolish(i)&&s.Sites[i].Boat==null&&s.CanPlace(k,px,py),"demolition");
        }finally{File.Delete(path);}
        Console.WriteLine("ok "+land);
    }
 }
}
