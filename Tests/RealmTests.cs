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
 return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}


