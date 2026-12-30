using System;
using System.IO;
using System.Linq;
using FoE;
class RealmTests {
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("OK "+msg);}
 static void Run(Settlement s,int ticks){while(ticks-->0)s.Step();}
 static int Main(){
 try{
 var s=Settlement.New();Check(s.Towns.Count==2,"two towns");
 var a=s.Towns[0];var b=s.Towns[1];
 foreach(var t in s.Towns)Console.WriteLine(t.Name+" "+t.X+","+t.Y);
 Check(!s.Fit(a.X-7,a.Y),"foreign land");
 s.Negotiate(a,Treaty.War);Run(s,215);Check(s.Raiders.Count>0,"attack");
 s.Negotiate(a,Treaty.Truce);Check(s.Raiders.Count==0,"ceasefire");
 s.Negotiate(a,Treaty.War);Check(a.Status==Treaty.Truce,"locked");
 s.Paused=true;Run(s,500);s.Paused=false;
 string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
 s.Save(path);s=Settlement.Load(path);File.Delete(path);
 a=s.Towns[0];b=s.Towns[1];Run(s,449);Check(a.Status==Treaty.Truce,"truce restore");
 Run(s,1);Check(a.Status==Treaty.War,"expires");
 s.Negotiate(a,Treaty.Truce);s.Negotiate(a,Treaty.Peace);
 Check(a.Status==Treaty.Peace,"peace");Run(s,600);Check(b.Level>1,"development");
 s.Negotiate(b,Treaty.Ally);s.Negotiate(a,Treaty.Ally);
 Check(a.Status==Treaty.Peace&&!s.Won,"one ally");
 int wood=s.Wood;Run(s,100);Check(s.Wood>wood,"aid");
 s=Settlement.New();a=s.Towns[0];b=s.Towns[1];
 Check(s.Build(9,38,34),"build");Run(s,180);
 foreach(int tech in new[]{1,2,5,7})s.Science[tech]=Settlement.Duration[tech];
 for(int i=0;i<6;i++)s.Hire();Run(s,360);
 s.Negotiate(b,Treaty.Ally);s.Negotiate(a,Treaty.War);s.March(a);
 Run(s,500);
 Console.WriteLine("Troops "+s.Troops+" enemies "+s.Raiders.Count+" siege "+a.Siege+" state "+a.State);
 Check(a.Status==Treaty.Owned&&s.Won,"allied victory");
 Check(s.CanOwn(a.X-7,a.Y),"territory");
 s.Save(path);s=Settlement.Load(path);File.Delete(path);
 Check(s.Won&&s.Towns.Count==2,"victory save");
 Check(s.Capacity>=20,"captured housing");
 s=Settlement.New();a=s.Towns[0];b=s.Towns[1];
 s.Negotiate(a,Treaty.War);s.Negotiate(b,Treaty.War);Run(s,210);
 Check(s.Raiders.Any(u=>u.Origin==1)&&s.Raiders.Any(u=>u.Origin==2),"two fronts");
 s.Negotiate(a,Treaty.Truce);
 Check(s.Raiders.Count>0&&s.Raiders.All(u=>u.Origin==2),"selective truce");
 s=Settlement.New();a=s.Towns[0];b=s.Towns[1];
 foreach(var t in s.Towns){
    s.Negotiate(t,Treaty.War);
    for(int i=0;i<7;i++)s.People.Add(new Villager{Musket=true,Soldier=true,X=t.X-6,Y=t.Y+i-3});
    Run(s,260);Check(t.Status==Treaty.Owned,"capture "+t.Name);
 }
 Check(s.Won,"solo victory");
 s=Settlement.New();a=s.Towns[0];b=s.Towns[1];
 Check(!s.Exchange(a,3)&&a.Stock==10,"invalid offer");
 s.Wood=14;Check(!s.Exchange(a,0)&&s.Wood==14&&a.Stock==10,"unaffordable");
 s.Wood=120;Check(s.Exchange(a,0)&&s.Food==112&&s.Wood==105&&a.Stock==0,"food exchange");
 a.Stock=20;Check(!s.Exchange(a,1)&&s.Exchange(b,2)&&s.Stone==46,"independent markets");
 s.Paused=true;Run(s,220);s.Paused=false;Check(!s.Exchange(a,1),"paused cooldown");
 s.Save(path);s=Settlement.Load(path);File.Delete(path);a=s.Towns[0];b=s.Towns[1];
 Run(s,199);Check(!s.Exchange(a,1),"cooldown saved");Run(s,1);
 Check(s.Exchange(a,1)&&s.Wood==117,"timber exchange");
 s.Negotiate(b,Treaty.Ally);int food=s.Food;
 Check(s.Exchange(b,2)&&s.Food==food-12,"alliance discount");
 Check(!s.CallAid(b),"no aid in peacetime");
 s.Negotiate(a,Treaty.War);Check(!s.MarketOpen(a),"wartime embargo");
 s.QueueSize=s.Capacity-s.People.Count-1;
 Check(!s.CallAid(b)&&b.Reserve==2&&!b.SentAid,"queued housing reserved");
 s.QueueSize=0;
 Check(s.CallAid(b)&&b.Reserve==0&&s.Troops==2&&s.Selected==2,"allied detachment");
 Check(s.People.Where(u=>u.Selected).All(u=>u.Soldier&&b.Dist(u)==4),"spawn at ally");
 s.Save(path);s=Settlement.Load(path);File.Delete(path);a=s.Towns[0];b=s.Towns[1];
 s.Negotiate(b,Treaty.Peace);s.Negotiate(b,Treaty.Ally);b.Reserve=3;
 Check(!s.CallAid(b)&&b.SentAid&&s.Troops==2,"aid persists through save and renewed alliance");
 s.March(a);Check(s.People.Any(u=>u.Soldier&&u.Path.Count>0),"allied troops can march");
 s.Negotiate(a,Treaty.Truce);Check(!s.MarketOpen(a),"truce not peace");
 return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}


