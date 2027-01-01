using System;
using System.IO;
using System.Linq;
using FoE;
class BotTests {
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    static void Until(Settlement s,int tick){while(s.Tick<tick)s.Step();}
    static Settlement Reload(Settlement s){
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
        try{s.Save(path);return Settlement.Load(path);}finally{File.Delete(path);}
    }
    static void Main(){
        var dry=Settlement.Founding();
        var poor=dry.Towns[0].Village;
        poor.Wood=poor.Stone=poor.Food=0;
        foreach(var a in poor.Sites)if(a.K>=3)a.Left=0;
        Until(dry,Settlement.StarveTime+1);
        Check(poor.People.Count==4&&poor.Sites.All(a=>a.Marker==null)&&dry.Towns[0].Stock==0,"no free supplies or workers");
        var s=Settlement.Founding();
        Check(s.Towns.Count==3&&!s.Sites.Any(a=>a.K>=10&&a.K<=13),"no free fortresses");
        foreach(var t in s.Towns){
            var v=t.Village;t.Think=10000;
            Check(!v.HasHall&&v.People.Count==5&&v.Food==0&&v.Wood==0&&v.Stone==0&&t.Stock==0&&t.Reserve+t.Era==0,"five settlers without goods");
        }
        Check(s.VisibleLocals().Count()==20,"visible player and three civilian crews");
        Until(s,10);
        Check(s.Towns.All(t=>t.Village.People.Any(u=>u.Path.Count>0||u.Job>=0)),"walk to natural resources");
        while(s.Tick<400&&s.Towns[0].Village.PlanKind==0)s.Step();
        var first=s.Towns[0].Village;
        Check(first.PlanKind==2&&first.Wood>=35&&first.Stone>=5,"collect before building");
        Check(first.People.Any(u=>u.Pioneer&&u.Path.Count>0)&&!first.Sites.Any(a=>a.Marker!=null),"no remote foundation");
        s=Reload(s);
        first=s.Towns[0].Village;
        Check(first.PlanKind==2&&first.People.Any(u=>u.Pioneer),"save approach");
        while(s.Tick<500&&!first.Sites.Any(a=>a.Marker!=null))s.Step();
        var h=first.Sites.Last();
        Check(h.K==2&&h.Marker!=null&&h.Work>0&&!h.Ready&&h.Marker.Work==h.Work,"real foundation");
        Check(first.People.Any(u=>u.Job==first.Sites.IndexOf(h)&&Math.Max(Math.Abs(u.X-h.X),Math.Abs(u.Y-h.Y))==3),"builder reached plot");
        s.Command(h.X,h.Y,s.Sites.IndexOf(h.Marker));
        Check(s.People.All(u=>u.Job<0),"cannot finish a rival warehouse");
        var stalled=Reload(s);
        var cut=stalled.Towns[0].Village;
        cut.People.Clear();
        Until(stalled,stalled.Tick+80);
        Check(cut.Sites.Last().Work==h.Work,"no builders, no construction");
        Until(s,550);
        Check(s.Towns.All(t=>t.Village.Sites.Where(a=>a.K==6).All(a=>s.Sites.Contains(a))),"shared rock");
        Check(s.Towns.All(t=>t.Village.Sites.Any(a=>a.K==2&&a.Ready)&&t.Reserve==0),"warehouse completed");
        Until(s,800);
        s=Reload(s);
        Until(s,4000);
        foreach(var t in s.Towns){
            var v=t.Village;
            foreach(int k in new[]{1,2,8,9,16,17,18})
                Check(v.Sites.Any(a=>a.K==k&&a.Ready&&a.Marker!=null&&a.Marker.Ready),t.Name+" missing "+k);
            Check(v.Smelted&&v.Known(7)&&v.Troops==t.Reserve&&t.Reserve>0,"real army");
            Check(v.Sites.Any(a=>a.K==6&&a.Left<200)&&v.Sites.Any(a=>a.K==14&&a.Left<120),"resource depletion");
            Check(v.Sites.All(a=>a.Marker==null||s.Sites.Contains(a.Marker)),"map ownership");
        }
        Check(s.Capacity==10&&!s.HasBarracks&&s.Troops==0,"separate player economy");
        var town=s.Towns[0];var bot=town.Village;
        s.Wood=100;int food=bot.Food,wood=bot.Wood;
        Check(s.Exchange(town,0)&&bot.Food==food-12&&bot.Wood==wood+15,"balanced trade");
        bot.Tin=0;s.Science[14]=Settlement.Duration[14];town.TradeAfter=0;s.Food=100;
        Check(!s.Exchange(town,3),"cannot sell absent tin");
        s.Negotiate(town,Treaty.War);
        s.People.Add(new Villager{X=town.X-4,Y=town.Y,Soldier=true});
        s.Step();
        Check(bot.Troops==town.Reserve&&s.Raiders.Count>0,"reserve deployed");
        s.Raiders.Clear();
        s.People.Add(new Villager{X=town.X-4,Y=town.Y,Soldier=true});
        bot.QueueSize=0;bot.TrainingOrder="";town.DisabledUntil=s.Tick+300;
        Until(s,s.Tick+105);
        Check(town.Status==Treaty.Owned&&town.Village==null&&s.HasBarracks,"annexation");
        Check(Reload(s).Towns[0].Village==null,"no respawn");
        Console.WriteLine("PASS");
    }
}
