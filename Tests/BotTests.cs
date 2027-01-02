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
    // A town attacks with the soldiers it trained, of the kind it knows, marching from its own ranks.
    static void Army(Settlement s){
        var t=s.Towns[1];var v=t.Village;
        var spear=v.People.Where(u=>u.Soldier&&!u.Inside).OrderBy(u=>t.Dist(u)).First();spear.Musket=false;
        // The others carry muskets, whatever the town trained before gunpowder.
        foreach(var u in v.People.Where(u=>u.Soldier&&u!=spear)){u.Musket=true;u.Sword=false;}
        var trained=v.People.Where(u=>u.Soldier).ToList();int troops=v.Troops;
        s.Negotiate(t,Treaty.War);t.Next=s.Tick+1;
        Until(s,s.Tick+5);
        var raid=s.Raiders.Where(e=>e.Origin==2).ToList();
        Check(raid.Count>=2&&raid.All(e=>trained.Contains(e)&&!e.Guard&&!v.People.Contains(e)&&e.Path.Count>0),"the town's own soldiers march");
        Check(v.Troops==troops-raid.Count&&t.Reserve==v.Troops,"the reserve is the soldiers left at home");
        Check(raid.Contains(spear)&&!spear.Musket&&raid.Any(e=>e.Musket),"spearmen and musketeers as trained");
        var foe=new Villager{X=spear.X+1,Y=spear.Y,Soldier=true,Musket=true};s.People.Add(foe);
        Until(s,s.Tick+10);
        Check(foe.HP<100||!s.People.Contains(foe),"the spearman stabs at arm's length");
        s.Negotiate(t,Treaty.Truce);
        Check(!s.Raiders.Any(e=>e.Origin==2)&&raid.Where(e=>e.HP>0).All(e=>v.People.Contains(e)&&e.Origin==0)&&t.Reserve==v.Troops,"a truce calls them home");
        // Before gunpowder the barracks trains bronze spearmen.
        var b=s.Towns[2].Village;
        b.Science[7]=0;b.Research=-1;b.Bronze=5;b.Food=b.Wood=100;b.QueueSize=0;b.TrainingOrder="";
        b.People.RemoveAll(u=>u.Soldier);s.Towns[2].Reserve=0;
        Until(s,s.Tick+21);
        Check(b.TrainingOrder.Contains("S")&&!b.TrainingOrder.Contains("M"),"spearmen before gunpowder");
    }
    // Each new game draws every town a temper of its own, an order of study and an army size;
    // older saves get the tempers the towns used to have. Every town now gets to bronze and studies on.
    static void Tempers(){
        var a=Settlement.Generate(1,1,Settlement.Rivers);
        Check(a.Towns.Select(t=>t.Temper).SequenceEqual(new[]{2,0,1})&&a.Towns.All(t=>t.Army==6&&t.Lore.Count==0),"old tempers by default");
        a.Temperament(new Random(5));
        Check(a.Towns.Select(t=>t.Temper).Distinct().Count()==3,"every town its own temper");
        var topics=a.Towns[0].Lore.OrderBy(x=>x).ToList();
        Check(topics.Count==15&&a.Towns.All(t=>t.Lore.OrderBy(x=>x).SequenceEqual(topics)),"every town studies every topic");
        Check(a.Towns.All(t=>t.Army>=4&&t.Army<=10)&&a.Towns.First(t=>t.Temper==1).Army>=a.Towns.Max(t=>t.Army),"warriors keep the largest army");
        var games=new System.Collections.Generic.HashSet<string>();
        for(int i=0;i<6;i++){a.Temperament(new Random(i));games.Add(string.Join("|",a.Towns.Select(t=>t.Temper+":"+t.Army+":"+string.Join(",",t.Lore))));}
        Check(games.Count==6,"no two games alike");
        var r=Reload(a);
        Check(r.Towns.Select(t=>t.Temper+":"+t.Army+":"+string.Join(",",t.Lore)).SequenceEqual(a.Towns.Select(t=>t.Temper+":"+t.Army+":"+string.Join(",",t.Lore))),"tempers saved");
        foreach(var t in a.Towns)t.Temper=-1;
        Check(Reload(a).Towns.Select(t=>t.Temper).SequenceEqual(new[]{2,0,1}),"an old save gets the old tempers");
        foreach(int seed in new[]{1,3,4}){
            var w=Settlement.Generate(1,seed,Settlement.Rivers);w.Temperament(new Random(seed));
            foreach(var t in w.Towns)t.Think=100000;
            // The towns pay for science, wages and upkeep as we do, so they need more than 20 minutes.
            Until(w,21000);
            string report=string.Join("; ",w.Towns.Select(t=>t.Name+" "+t.Character+" "+t.Village.TownReport()));
            Console.WriteLine(report);
            Check(w.Towns.All(t=>t.Village.Sites.Any(x=>x.K==Settlement.Foundry&&x.Ready)),"every town builds a foundry, seed "+seed);
            Check(w.Towns.All(t=>t.Village.Smelted)&&w.Towns.Count(t=>t.Village.HasBarracks)>=2,"bronze everywhere, barracks in most towns, seed "+seed);
            Check(w.Towns.All(t=>t.Village.Learnt>=6&&t.Village.TownReport().Contains("Наука "+t.Village.Learnt)),"the towns study, seed "+seed);
            var warrior=w.Towns.First(t=>t.Temper==1).Village;
            Check(warrior.Troops>0,"warriors have an army, seed "+seed);
        }
    }
    static void Main(){
        Tempers();
        var dry=Settlement.Founding();
        var poor=dry.Towns[0].Village;
        poor.Wood=poor.Stone=poor.Food=0;
        foreach(var a in poor.Sites)if(a.K>=3)a.Left=0;
        // Nothing wild left in the world either: a town gathers wherever it can, as we do.
        foreach(var a in dry.Sites)if(a.K>=3&&a.K<=7)a.Left=0;
        Until(dry,Settlement.StarveTime+1);
        Check(poor.People.Count==4&&poor.Sites.All(a=>a.Marker==null)&&dry.Towns[0].Stock==0,"no free supplies or workers");
        var s=Settlement.Founding();
        Check(s.Towns.Count==3&&!s.Sites.Any(a=>a.K>=10&&a.K<=13),"no free fortresses");
        foreach(var t in s.Towns){
            var v=t.Village;t.Think=100000;
            Check(!v.HasHall&&v.People.Count==5&&v.Food==Settlement.StartFood&&v.Wood==Settlement.StartWood&&v.Stone==Settlement.StartStone&&
                v.Gold==Settlement.StartGold&&v.Hardship&&v.NeedsAcademy&&t.Reserve+t.Era==0,"five settlers with the same goods as ours");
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
        var h=first.Sites.Last(a=>a.Marker!=null);
        Check(h.K==2&&h.Marker!=null&&h.Work>0&&!h.Ready&&h.Marker.Work==h.Work,"real foundation");
        Check(first.People.Any(u=>u.Job==first.Sites.IndexOf(h)&&Math.Max(Math.Abs(Math.Round(u.X)-h.X),Math.Abs(Math.Round(u.Y)-h.Y))==3),"builder reached plot");
        s.Command(h.X,h.Y,s.Sites.IndexOf(h.Marker));
        Check(s.People.All(u=>u.Job<0),"cannot finish a rival warehouse");
        var stalled=Reload(s);
        var cut=stalled.Towns[0].Village;
        cut.People.Clear();
        Until(stalled,stalled.Tick+80);
        Check(cut.Sites.Last().Work==h.Work,"no builders, no construction");
        Until(s,550);
        Check(s.Towns.All(t=>t.Village.Sites.Where(a=>a.K==6).All(a=>s.Sites.Contains(a))),"shared rock");
        Check(s.Towns.All(t=>t.Village.Sites.Any(a=>a.K==2&&a.Ready)&&t.Reserve==t.Village.Troops),"warehouse completed");
        Until(s,800);
        s=Reload(s);
        // Research, wages and upkeep are paid as ours are: a full town with musketeers takes some 17 minutes.
        Until(s,12000);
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
        Army(Reload(s));
        var trained=bot.People.Where(u=>u.Soldier).ToList();
        s.Negotiate(town,Treaty.War);
        s.People.Add(new Villager{X=town.X-4,Y=town.Y,Soldier=true});
        s.Step();
        Check(bot.Troops==town.Reserve&&s.Raiders.Count>0,"reserve deployed");
        Check(s.Raiders.All(e=>e.Guard&&trained.Contains(e)),"the garrison is the town's own soldiers");
        s.Raiders.Clear();
        s.People.Add(new Villager{X=town.X-4,Y=town.Y,Soldier=true});
        bot.QueueSize=0;bot.TrainingOrder="";town.DisabledUntil=s.Tick+300;
        Until(s,s.Tick+105);
        Check(town.Status==Treaty.Owned&&town.Village==null&&s.HasBarracks,"annexation");
        Check(Reload(s).Towns[0].Village==null,"no respawn");
        Console.WriteLine("PASS");
    }
}
