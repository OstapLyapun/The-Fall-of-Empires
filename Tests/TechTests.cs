using System;
using System.IO;
using FoE;
class TechTests {
 static void Test(bool b,string m){if(!b)throw new Exception(m);Console.WriteLine("OK "+m);}
 static void Run(Settlement s,int ticks){while(ticks-->0)s.Step();}
 static int Main(){
 try{
 var ages=Settlement.New();
 Test(ages.Era==0&&ages.GunDelay==32,"initial age and firearm timing");
 ages.Science[Settlement.Order[1]]=Settlement.Duration[Settlement.Order[1]];Test(ages.Era==0,"no bronze age before the first smelt");ages.Smelted=true;
 for(int level=1;level<6;level++){
    int tech=Settlement.Order[level];
    ages.Science[tech]=Settlement.Duration[tech];
    Test(ages.Era==level&&ages.GunDelay==32,Settlement.Ages[level]);
 }
 // Research costs food, timber and coin, dearer with every technology known; a paid topic stays paid.
 var p=Settlement.New();p.Hardship=true;p.Food=p.Wood=p.Gold=0;
 p.Study(0);Test(p.Research<0&&p.Notice.Contains("Бракує 30 їжі, 20 деревини"),"research is not free");
 p.Food=100;p.Wood=100;p.Gold=100;p.Study(0);
 Test(p.Research==0&&p.Food==70&&p.Wood==80&&p.Gold==100,"first research: 30 food, 20 timber");
 p.Study(12);Test(p.Research==12&&p.Food==40&&p.Wood==60,"second topic paid too");
 p.Study(0);Test(p.Research==0&&p.Food==40&&p.Wood==60,"coming back costs nothing");
 while(!p.Known(0))p.Step();
 Test(p.StudyFood==50&&p.StudyWood==40&&p.StudyGold==10,"dearer after the first");
 string saved=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
 p.Study(12);p.Save(saved);p=Settlement.Load(saved);File.Delete(saved);File.Delete(saved+".bak");
 Test(p.Paid(12)&&!p.Paid(1),"paid topics saved");
 var s=Settlement.New();s.Food=s.Wood=s.Gold=100000;s.Study(11);Test(s.Research<0,"locked bomb");
 s.Build(9,38,34);Run(s,150);s.Hire();Test(s.QueueSize==0,"powder required");
 s.Study(0);Run(s,35);s.Study(1);Run(s,200);Test(s.Science[0]==35&&s.Known(1),"switch");
 foreach(int i in new[]{12,13})s.Science[i]=Settlement.Duration[i];s.Smelted=true;
 foreach(int i in new[]{2,5,7,9}){s.Study(i);Run(s,Settlement.Duration[i]);}
 s.Study(11);Test(s.Research<0&&s.Era==4&&s.GunDelay==24,"two prerequisites");
 s.Hire();Run(s,60);Test(s.Troops==1,"musket");
 foreach(int i in new[]{0,3,4,6,8,10,11}){s.Study(i);Run(s,s.Seconds(i)*10);Test(s.Known(i),Settlement.Tech[i]);}
 var t=s.Towns[0];Test(!s.Strike(t),"protected town");
 s.Negotiate(t,Treaty.War);Test(s.Strike(t)&&!s.Strike(t)&&t.Reserve==0&&s.Era==5,"one strike");
 string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
 s.Save(path);s=Settlement.Load(path);File.Delete(path);Test(s.BombSpent&&s.Known(11),"save");
 s.Science=new int[3];s.RestoreTech();Test(s.Known(7)&&s.Science.Length==Settlement.Tech.Length,"legacy");return 0;
 }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
