using System;
using System.IO;
using System.Linq;
using FoE;
class RealmTests {
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("OK "+msg);}
 static void Run(Settlement s,int ticks){while(ticks-->0)s.Step();}
 // Stage 5: two states beat a third. The ally sends its own detachments against the common enemy.
 static void Joint(){
  var s=Settlement.New();var a=s.Towns[0];var b=s.Towns[1];var c=s.Towns[2];
  s.Negotiate(b,Treaty.Ally);Check(b.Status==Treaty.Ally,"alliance with "+b.Name);
  s.Negotiate(c,Treaty.War);b.Reserve=5;
  for(int i=0;i<100&&!s.People.Any(u=>u.Origin==2);i++)s.Step();
  var guests=s.People.Where(u=>u.Origin==2).ToList();
  Check(guests.Count==2&&guests.All(u=>u.Soldier&&u.Path.Count>0)&&b.Reserve==3,"ally marches on "+c.Name);
  Check(s.Waiting==s.People.Count-2,"allied soldiers take no housing");
  s.Step();Check(!s.People.Any(u=>u.Origin==2&&u!=guests[0]&&u!=guests[1]),"one detachment at a time");
  for(int i=0;i<900&&guests.Any(u=>u.Path.Count>0);i++)s.Step();
  Check(guests.Where(u=>s.People.Contains(u)).All(u=>c.Dist(u)<=7),"allied detachment at "+c.Name);
  for(int i=0;i<7;i++)s.People.Add(new Villager{Musket=true,Soldier=true,X=c.X-6,Y=c.Y+i-3});
  for(int i=0;i<600&&c.Status!=Treaty.Owned;i++)s.Step();
  Check(c.Status==Treaty.Owned,"two states take "+c.Name);
  Check(s.Sites.Where(x=>c.Dist(x.X,x.Y)<=9).All(x=>x.K<11||x.K>13),"its buildings are ours");
 }
 // Winter freezes the river: marches cross the ice, and at the thaw nobody is left on it.
 static void Winter(){
  var s=Settlement.New();s.Sites.RemoveAll(x=>x.K>=3&&x.K<=7);
  Check(!s.Winter&&Settlement.Seasons[s.Season]=="Весна","spring at the start");
  var u=s.People[0];int y=20;u.X=Math.Floor(Settlement.Bank(y))-3;u.Y=y;
  foreach(var v in s.People)v.Selected=v==u;
  int far=(int)Settlement.Bank(y)+9;
  s.Command(far,y,-1);int summer=u.Path.Count;
  Check(summer>0&&u.Path.All(p=>!Settlement.Water(p%Settlement.W,p/Settlement.W)),"summer march goes round by a ford");
  s.Tick=3*Settlement.SeasonTicks-1;s.Step();
  Check(s.Winter&&s.Notice.Contains("замерзла"),"winter freezes the river");
  s.Command(far,y,-1);
  Check(u.Path.Count<summer&&u.Path.Any(p=>Settlement.Water(p%Settlement.W,p/Settlement.W)),"winter march crosses the ice: "+u.Path.Count+" < "+summer);
  while(!Settlement.Water((int)Math.Round(u.X),(int)Math.Round(u.Y)))s.Step();
  s.Tick=4*Settlement.SeasonTicks-1;s.Step();
  Check(!s.Winter&&s.Notice.Contains("скресає"),"spring thaw");
  Check(s.People.All(v=>!Settlement.Water((int)Math.Round(v.X),(int)Math.Round(v.Y))),"nobody left on the ice");
  Check(u.Path.Count>0&&u.Path.All(p=>!Settlement.Water(p%Settlement.W,p/Settlement.W)),"the march is planned again round the ford");
 }
 static int Main(){
 try{
 var s=Settlement.New();Check(s.Towns.Count==3,"three states");
 var a=s.Towns[0];var b=s.Towns[1];var c=s.Towns[2];
 Check(a.Era==0&&b.Era==0&&c.Era==1&&c.Name=="Галич","Halych is in the bronze age");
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
 Check(a.Status==Treaty.Owned&&!s.Won&&a.Counter>s.Tick,"captured, counterattack ahead");
 Run(s,Settlement.CounterDelay);Check(a.Counter==-1&&s.Raiders.Count>0&&s.Raiders.All(e=>e.Origin==1&&e.Job==s.Stronghold(a)),"counterattack on the stronghold");
 // The army goes round to meet the counterattack at the stronghold.
 var g=s.Sites[s.Stronghold(a)];foreach(var u in s.People)u.Selected=u.Soldier;s.Command(g.X+g.Radius+3,g.Y,-1);
 for(int i=0;i<2000&&a.Counter!=0;i++)s.Step();
 Console.WriteLine("Troops "+s.Troops+" enemies "+s.Raiders.Count+" state "+a.State);
 Check(a.Status==Treaty.Owned&&a.Counter==0&&s.Raiders.Count==0&&!s.Won,"counterattack beaten, Halych still free");
 Check(s.CanOwn(a.X-7,a.Y),"territory");
 c=s.Towns[2];c.Status=Treaty.Owned;s.Negotiate(b,Treaty.Peace);s.Negotiate(b,Treaty.Ally);
 Check(s.Won,"allied victory once every other state is taken");
 s.Save(path);s=Settlement.Load(path);File.Delete(path);
 Check(s.Won&&s.Towns.Count==3,"victory save");
 Check(s.Capacity>=20,"captured housing");
 s=Settlement.New();a=s.Towns[0];b=s.Towns[1];c=s.Towns[2];
 s.Negotiate(c,Treaty.War);Run(s,210);
 Check(s.Raiders.Count>0&&s.Raiders.All(u=>u.Origin==3&&u.HP==100&&u.MaxHP==100),"bronze-age raiders are no tougher than ours");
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
    Run(s,Settlement.CounterDelay+1);var h=s.Sites[s.Stronghold(t)];foreach(var u in s.People)u.Selected=u.Soldier;s.Command(h.X+h.Radius+3,h.Y,-1);
    for(int i=0;i<3000&&t.Counter!=0;i++)s.Step();Check(t.Status==Treaty.Owned&&t.Counter==0,"held "+t.Name);
 }
 Check(s.Won,"solo victory over three states");
 Joint();Winter();
 // Left unguarded, the captured town is retaken and the war goes on.
 s=Settlement.New();a=s.Towns[0];b=s.Towns[1];
 s.Negotiate(a,Treaty.War);
 for(int i=0;i<7;i++)s.People.Add(new Villager{Musket=true,Soldier=true,X=a.X-6,Y=a.Y+i-3});
 Run(s,260);Check(a.Status==Treaty.Owned,"capture for retake");
 s.Save(path);s=Settlement.Load(path);File.Delete(path);a=s.Towns[0];
 Check(a.Counter>s.Tick,"counterattack saved");
 s.People.RemoveAll(u=>u.Soldier);
 for(int i=0;i<2000&&a.Status==Treaty.Owned;i++)s.Step();
 Check(a.Status==Treaty.War&&a.Reserve>0&&!s.Raiders.Any(e=>e.Origin==1)&&!s.CanOwn(a.X-7,a.Y),"unguarded town retaken");
 Check(s.Sites.Where(x=>a.Dist(x.X,x.Y)<=9).All(x=>x.K!=1&&x.K!=2&&x.K!=9),"buildings back to the enemy");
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


