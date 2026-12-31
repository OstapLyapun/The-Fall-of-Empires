using System;
using System.IO;
using System.Linq;
using FoE;
class DefenseTests {
 static void Check(bool result,string msg){if(!result)throw new Exception(msg);Console.WriteLine("OK "+msg);}
 static void Run(Settlement s,int ticks){while(ticks-->0)s.Step();}
 static int Main(){
 try{
 var s=Settlement.New();s.Hire();Check(s.QueueSize==0,"locked");
 Check(s.Build(9,38,34)&&s.Wood==70&&s.Stone==30,"barracks");Run(s,180);
 Check(s.Sites.Last().Ready,"built");
 foreach(int tech in new[]{1,2,5,7})s.Science[tech]=Settlement.Duration[tech];
 for(int i=0;i<5;i++)s.Hire();
 Run(s,120);Check(s.Troops==2&&s.QueueSize==3,"queue");
 s.Raid();Run(s,20);Check(s.Raiders.Count==3,"raid");
 string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
 s.Save(path);var b=Settlement.Load(path);File.Delete(path);
 Check(b.Raiders.Count==3&&b.QueueSize==3,"saved raid");
 foreach(var v in new[]{s,b}){Run(v,600);Console.WriteLine(v.Notice+" "+v.Troops+" "+v.Waves+" "+v.Raiders.Count);Check(v.Waves==1&&v.Raiders.Count==0,"victory");}
 Check(b.Troops==s.Troops,"restore");
 b.Muster();b.Command(5,30,-1);Run(b,320);b.Raid();Run(b,800);
 Check(b.Waves==0&&b.Raiders.Count==0,"unprotected hall");
 int folk=s.People.Count-s.Troops,army=s.Troops;
 s.All();s.Dismiss();Check(army>1&&s.People.Count==folk+army&&s.Troops==army,"workers selected, nobody dismissed");
 s.People.First(u=>u.Soldier).Selected=true;
 s.Dismiss();Check(s.People.Count==folk+army-1&&s.Troops==army-1&&s.Selected==folk,"mixed selection keeps workers");
 s.Muster();s.Dismiss();Check(s.Troops==0&&s.People.Count==folk,"dismissed");
 return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}

