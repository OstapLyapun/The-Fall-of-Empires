using System;
using System.IO;
using System.Linq;
using FoE;
class VillageTest {
 static void Check(bool result,string name){if(!result)throw new Exception("FAIL "+name);Console.WriteLine("OK "+name);}
 static void Run(Settlement s,int n){for(int i=0;i<n;i++)s.Step();}
 static int Left(Settlement s,int group){return s.Sites.Where(a=>(group==3?a.K>=3&&a.K<=5:a.K==group)).Sum(a=>Math.Max(0,a.Left));}
 static int Pick(Settlement s,int k){return Enumerable.Range(0,s.Sites.Count).Where(j=>s.Sites[j].K==k&&s.Sites[j].Left>0).OrderBy(j=>Settlement.Distance(29,38,s.Sites[j])).First();}
 static Settlement Crew(int k,int left,int n){
  var s=Settlement.New();int i=Pick(s,k);s.Sites[i].Left=left;
  for(int j=0;j<s.People.Count;j++)s.People[j].Selected=j<n;
  s.Command(0,0,i);return s;
 }
 // A built town centre adds housing; the hall and the centre train peasants on order.
 static void Centre(){
  var s=Settlement.New();s.Wood=s.Stone=s.Food=500;s.All();
  int free=Enumerable.Range(0,Settlement.W*Settlement.H).Where(p=>s.Fit(p%96,p/96)).OrderBy(p=>Math.Abs(p%96-29)+Math.Abs(p/96-35)).First();
  int cap=s.Capacity;
  Check(s.Build(Settlement.Centre,free%96,free/96)&&s.Wood==420&&s.Stone==460,"town centre order "+s.Notice);
  int site=s.Sites.Count-1;var c=s.Sites[site];
  Check(!s.Train(site),"no peasants from an unfinished centre");
  for(int i=0;i<3000&&!c.Ready;i++)s.Step();
  Check(c.Ready&&s.Capacity==cap+5,"town centre built");
  int pop=s.People.Count;
  Run(s,Settlement.PeasantTime*2);
  Check(s.People.Count==pop,"no peasant without an order");
  int food=s.Food;
  Check(s.Train(site)&&s.Train(site)&&s.Food==food-2*Settlement.PeasantFood&&c.Queue==2,"two peasants ordered");
  Check(s.CancelTrain(site)&&s.Food==food-Settlement.PeasantFood&&c.Queue==1,"order cancelled and refunded");
  Run(s,Settlement.PeasantTime);
  var born=s.People.Skip(pop).ToList();
  Check(born.Count==1&&c.Queue==0&&Settlement.Distance((int)born[0].X,(int)born[0].Y,c)<=c.Radius+1,"peasant from town centre");
  Check(s.Train(0),"peasant ordered at the hall");
  for(int i=0;i<6;i++)s.Train(0);
  Check(s.Sites[0].Queue==Settlement.PeasantQueue,"queue capped at five");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  try{s.Save(path);var t=Settlement.Load(path);Check(t.Sites[0].Queue==Settlement.PeasantQueue&&t.Sites[0].Birth==s.Sites[0].Birth,"queue restored");}finally{if(File.Exists(path))File.Delete(path);}
  s.Food=0;Check(!s.Train(site),"no peasant without food");
 }
 static void Workforce(){
  var s=new Settlement();
  s.Sites.Add(new Place{K=0,X=9,Y=10});
  s.Sites.Add(new Place{K=3,X=19,Y=20});
  var u=new Villager{X=18,Y=20,Job=1,Destination=1};
  s.People.Add(u);
  for(int x=21;x<=29;x+=4){
   s.Sites.Add(new Place{K=3,X=x,Y=20,Left=50});
   for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)
    if(dx!=0||dy!=0)s.Sites.Add(new Place{K=6,X=x+dx,Y=20+dy,Left=30});
  }
  s.Sites.Add(new Place{K=5,X=33,Y=20,Left=50});
  s.Step();
  Check(u.Job==s.Sites.Count-1&&u.Destination==u.Job&&u.Path.Count>0,"fourth tree reachable");
  var free=new Villager();var guard=new Villager{Soldier=true,Selected=true};
  var carrier=new Villager{Kind=8,Carry=5,Destination=0};
  s.People.AddRange(new[]{free,guard,carrier,new Villager{Destination=-45}});
  int steps=u.Path.Count;
  Check(s.SelectWorkers(Settlement.Duty.Idle)&&free.Selected&&s.Selected==1,"idle only");
  Check(!s.SelectWorkers(Settlement.Duty.Stone)&&free.Selected,"empty group preserves selection");
  Check(s.SelectWorkers(Settlement.Duty.Food)&&carrier.Selected&&s.Selected==1,"food delivery");
  Check(s.SelectWorkers(Settlement.Duty.Wood)&&u.Selected&&u.Path.Count==steps&&u.Job==u.Destination,"preserve route");
 }
 static void Retarget(){
  var s=Crew(3,4,1);var u=s.People[0];int first=u.Job,wood=s.Wood,left=Left(s,3);
  Run(s,400);
  Check(s.Sites[first].Left==0&&u.Job>=0&&u.Job!=first&&s.Sites[u.Job].K>=3&&s.Sites[u.Job].K<=5,"next tree after last portion");
  Check(s.Wood+u.Carry-wood==left-Left(s,3)&&s.Wood>=wood+4,"last portion delivered once");
  s=Crew(3,6,3);wood=s.Wood;left=Left(s,3);first=s.People[0].Job;Run(s,500);
  Check(s.Wood+s.People.Take(3).Sum(v=>v.Carry)-wood==left-Left(s,3),"shared depletion without duplicates");
  Check(s.People.Take(3).All(v=>v.Job>=0&&v.Job!=first&&s.Sites[v.Job].Source),"crew retargets");
  Check(s.People.Skip(3).All(v=>v.Job<0&&v.Destination==-1),"other workers untouched");
  s=Crew(6,3,1);u=s.People[0];Run(s,400);Check(u.Job>=0&&s.Sites[u.Job].K==6,"stone stays stone");
  s=Settlement.New();s.Science[0]=Settlement.Duration[0];
  int f=Enumerable.Range(0,Settlement.W*Settlement.H).Where(p=>s.Fit(p%96,p/96)).OrderBy(p=>Math.Abs(p%96-26)+Math.Abs(p/96-44)).First();
  s.Sites.Add(new Place{K=8,X=f%96,Y=f/96,Left=int.MaxValue});
  int bush=Pick(s,7);foreach(var a in s.Sites)if(a.K==7)a.Left=0;s.Sites[bush].Left=2;
  for(int j=0;j<s.People.Count;j++)s.People[j].Selected=j==0;
  s.Command(0,0,bush);u=s.People[0];Run(s,400);
  Check(u.Job==-1&&u.Destination==-1&&u.Carry==0&&u.Path.Count==0,"berries never switch to a field");
  s=Crew(3,3,1);u=s.People[0];int tree=Pick(s,3);
  foreach(var a in s.Sites)if(a.K>=3&&a.K<=5&&a!=s.Sites[u.Job])a.Left=0;
  int c=Enumerable.Range(0,Settlement.W*Settlement.H).Where(p=>s.Fit(p%96,p/96)).OrderBy(p=>Math.Abs(p%96-31)+Math.Abs(p/96-46)).First();
  s.Sites.Add(new Place{K=4,X=c%96,Y=c/96,Left=50});
  for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)if(dx!=0||dy!=0)s.Sites.Add(new Place{K=6,X=c%96+dx,Y=c/96+dy,Left=50});
  Run(s,400);Check(u.Job==-1&&u.Destination==-1&&s.Sites[s.Sites.Count-9].Left==50,"walled tree leaves worker free "+s.Notice);
  s=Crew(3,4,1);u=s.People[0];Run(s,40);s.Stop();Run(s,400);
  Check(u.Job==-1&&u.Destination==-1&&u.Path.Count==0,"stop cancels work");
  s=Crew(3,4,1);u=s.People[0];Run(s,150);s.Command(10,10,-1);Run(s,400);
  Check(u.Job==-1&&Math.Abs(u.X-10)+Math.Abs(u.Y-10)<4,"manual order wins");
  s=Crew(3,4,1);u=s.People[0];first=u.Job;
  while(u.Job==first&&s.Tick<600)s.Step();
  Check(u.Job!=first&&u.Path.Count>0,"heading to new tree");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  try{
   s.Save(path);var r=Settlement.Load(path);var w=r.People[0];
   Check(w.Job==u.Job&&w.Path.Count>0,"retarget saved");
   int next=w.Job,before=r.Wood;Run(r,300);Run(s,300);
   Check(r.Wood>before&&r.Wood==s.Wood&&w.Job==u.Job,"restored worker keeps gathering");
  }finally{if(File.Exists(path))File.Delete(path);if(File.Exists(path+".bak"))File.Delete(path+".bak");}
 }
 static int Plot(Settlement s,Func<int,int,bool> ok,int x,int y){
  return Enumerable.Range(0,Settlement.W*Settlement.H).Where(p=>ok(p%96,p/96)).OrderBy(p=>Math.Abs(p%96-x)+Math.Abs(p/96-y)).First();
 }
 // Stage 3: the first settlers start from nothing, lay their hall and build the town up.
 static void Founding(){
  var s=Settlement.Founding();
  Check(!s.Settled&&s.People.Count==5&&s.Food==0&&s.Wood==0&&s.Stone==0,"five settlers and nothing else");
  Check(!s.Sites.Any(a=>a.K==1||a.K==2)&&!s.Exists(s.Sites[0])&&!s.Sites[0].Ready,"no buildings, hall not laid");
  int tree=Pick(s,3);s.All();s.Command(0,0,tree);
  Check(s.People.All(u=>u.Job<0)&&s.Notice.Contains("залу"),"nothing to do before the hall");
  Check(!s.Build(1,20,20)&&s.Notice.Contains("залу"),"no houses before the hall");
  int river=(int)Settlement.Bank(20)+2;
  Check(!s.CanFound(river,20)&&!s.Found(river,20),"no hall on the river");
  int spot=Plot(s,s.CanFound,20,30);
  Check(s.CanPlace(0,spot%96,spot/96)&&s.Build(0,spot%96,spot/96),"hall laid "+s.Notice);
  var hall=s.Sites[0];
  Check(s.Settled&&hall.X==spot%96&&hall.Y==spot/96&&s.Exists(hall)&&s.Wood==0&&s.People.All(u=>u.Job==0),"settlers build the hall where it was laid");
  Check(!s.Found(spot%96,spot/96),"one hall");
  // One settler keeps building; the other four fell trees meanwhile.
  s.People[0].Selected=false;
  tree=Pick(s,3);s.Command(0,0,tree);
  Run(s,250);
  Check(s.Wood>0&&!hall.Ready,"haul piled at the unfinished hall: "+s.Wood+" wood");
  s.All();s.Command(hall.X,hall.Y,0);Run(s,Settlement.BuildWork(0)/5+300);
  Check(hall.Ready,"hall built");
  s.Wood=25;int home=Plot(s,s.Fit,hall.X+6,hall.Y);
  Check(s.Build(1,home%96,home/96)&&s.Wood==0,"houses open once the hall stands");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  var f=Settlement.Founding();f.Save(path);var g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
  Check(!g.Settled&&g.People.Count==5&&!g.Exists(g.Sites[0]),"founding start saved");
  s.Save(path);g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
  Check(g.Settled&&g.Sites[0].Ready&&g.Mood==s.Mood,"settled town saved");
 }
 // Hunger kills, contentment drives settlers away or draws them in.
 static void Needs(){
  var s=Settlement.New();s.Food=0;int n=s.People.Count;
  Run(s,Settlement.StarveTime);
  Check(s.People.Count==n-1&&s.Notice.Contains("голоду"),"a villager starves after a minute without food");
  s=Settlement.New();s.Food=0;s.People.RemoveRange(1,s.People.Count-1);Run(s,Settlement.StarveTime*2);
  Check(s.People.Count==1,"the last settler is spared");
  s=Settlement.New();s.Food=0;s.Mood=30;Run(s,400);
  Check(s.Mood<=25,"mood falls without food: "+s.Mood);
  int before=s.People.Count;s.Food=0;Run(s,Settlement.MigrateTime);
  Check(s.Log.Any(l=>l.Contains("покинув")),"unhappy villagers leave");
  s=Settlement.New();s.Food=2000;s.Mood=70;before=s.People.Count;Run(s,Settlement.MigrateTime+400);
  Check(s.Mood>=80&&s.Log.Any(l=>l.Contains("переселенець")),"a content town draws settlers: mood "+s.Mood);
 }
 // Buildings can be pulled down: half back when finished, everything back when still going up.
 static void Demolition(){
  var s=Settlement.New();s.Wood=500;s.Stone=200;s.All();
  int cottage=s.Sites.FindIndex(a=>a.K==1);int cap=s.Capacity;int wood=s.Wood;
  Check(!s.Demolish(0)&&s.Sites[0].K==0,"the hall stays");
  Check(s.Demolish(cottage)&&s.Wood==wood+12&&s.Capacity==cap-5&&!s.Exists(s.Sites[cottage]),"finished house pulled down: half the timber back");
  int p=Plot(s,s.Fit,40,30);wood=s.Wood;
  Check(s.Build(9,p%96,p/96),"barracks ordered");int b=s.Sites.Count-1;
  Check(s.Demolish(b)&&s.Wood==wood&&s.Stone==200&&s.People.All(u=>u.Job!=b),"unfinished barracks: everything back, builders released");
  Check(s.Fit(p%96,p/96),"the plot is free again");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  s.Save(path);var g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
  Check(g.Sites[cottage].K==Settlement.Razed&&!g.Exists(g.Sites[cottage]),"ruins saved");
 }
 static int Main(){
 try{
  Founding();Needs();Demolition();
  Settlement s=Settlement.New();s.Paused=true;Run(s,10);Check(s.Tick==0,"pause");s.Paused=false;
  Check(!s.Build(8,33,43)&&!s.Build(1,27,32)&&s.Wood==120,"locked field and occupied plot");
  foreach(int k in new[]{3,6,7}){
   int i=Enumerable.Range(0,s.Sites.Count).Where(j=>s.Sites[j].K==k).OrderBy(j=>Settlement.Distance(26,37,s.Sites[j])).First();
   int before=k==3?s.Wood:k==6?s.Stone:s.Food;
   s.Command(0,0,i);Run(s,310);int after=k==3?s.Wood:k==6?s.Stone:s.Food;
   Check(after>before,"harvest type "+k+" "+before+" -> "+after);
  }
  Check(s.People.Count==9,"birth");
  s.All();s.Study(0);Run(s,150);Check(s.Known(0),"agriculture");
  Check(s.Build(8,33,43),"field order");Run(s,160);Check(s.Sites.Last().Ready,"field complete");
  int food=s.Food;Run(s,300);Check(s.Food>food,"field produces");
  Check(s.Build(1,38,34),"house");Run(s,180);Check(s.Capacity==20,"housing");
  s.Study(2);Check(s.Research==-1,"prerequisite");
  s.Study(1);Run(s,200);s.Study(2);Check(s.Research==-1,"bronze spears need casting and the bronze age");
  foreach(int i in new[]{12,13})s.Science[i]=Settlement.Duration[i];s.Smelted=true;s.Bronze=1;
  s.Study(2);Run(s,250);int pop=s.People.Count;s.Recruit();
  Check(s.Troops==0&&s.QueueSize==0&&s.People.Count==pop,"barracks required");
  s.Sites.Add(new Place{K=9,X=10,Y=10});
  s.Recruit();Check(s.QueueSize==1&&s.Troops==0,"spear training");
  Run(s,s.TrainTime);Check(s.Troops==1&&s.People.Count==pop+1,"recruitment");
  s.All();int free=Enumerable.Range(0,Settlement.W*Settlement.H).Where(p=>s.Fit(p%96,p/96)).OrderBy(p=>Math.Abs(p%96-29)+Math.Abs(p/96-35)).First();Console.WriteLine("closest plot "+free%96+","+free/96);Check(s.Build(2,free%96,free/96),"warehouse order "+s.Notice);Run(s,10);
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  try{s.Save(path);var t=Settlement.Load(path);Check(t.Sites.Last().Work==s.Sites.Last().Work&&t.Troops==1&&t.Known(2),"restore");Run(t,250);Check(t.Sites.Last().Ready,"warehouse after restore");}finally{if(File.Exists(path))File.Delete(path);}
  Workforce();
  Retarget();
  Centre();
  return 0;
 }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}



