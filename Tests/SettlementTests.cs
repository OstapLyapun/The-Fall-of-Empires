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
 // A new game: five settlers with starting supplies, no hall and no buildings.
 static void Founding(){
  var s=Settlement.Founding();
  Check(!s.HasHall&&s.People.Count==5&&s.Food==Settlement.StartFood&&s.Wood==Settlement.StartWood&&s.Stone==Settlement.StartStone,"five settlers with starting supplies");
  Check(!s.Sites.Any(a=>a.K==1||a.K==2)&&!s.Exists(s.Sites[0]),"no hall, no buildings");
  Check(s.Fit(s.Sites[0].X,s.Sites[0].Y),"the old hall plot is free ground");
  // With no storehouse the haul is carried to the camp.
  s.All();int berries=Pick(s,7);int food=s.Food;s.Command(0,0,berries);Run(s,300);
  Check(s.Food>food,"gathering works without a storehouse, hauled to the camp: "+food+" -> "+s.Food);
  s.All();int p=Plot(s,s.Fit,30,36);
  Check(s.Build(2,p%96,p/96)&&s.Wood==Settlement.StartWood-35&&s.Stone==Settlement.StartStone-5,"storehouse ordered from the starting supplies "+s.Notice);
  int store=s.Sites.Count-1;Run(s,Settlement.BuildWork(2)/5+300);
  Check(s.Sites[store].Ready,"storehouse built");
  s.All();int tree=Pick(s,3);s.Command(0,0,tree);Run(s,200);
  Check(s.People.Any(u=>u.Carry>0&&u.Destination==store)||s.Wood>Settlement.StartWood-35,"haul goes to the storehouse once it stands");
  s.Wood=25;int home=Plot(s,s.Fit,p%96+6,p/96);
  Check(s.Build(1,home%96,home/96)&&s.Wood==0,"houses can be built at once");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  var f=Settlement.Founding();f.Save(path);var g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
  Check(!g.HasHall&&g.People.Count==5&&!g.Exists(g.Sites[0])&&g.Wood==Settlement.StartWood,"hall-less start saved");
  var o=Settlement.New();o.Save(path);g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
  Check(g.HasHall&&g.Exists(g.Sites[0]),"a town with a hall keeps it");
  Check(o.Learned&&!g.NeedsAcademy,"the classic valley studies without an academy");
  Academy();
 }
 // Simplified logistics in a new game: trails where the peasants keep walking, quicker on them, kept in saves
 // and taken by buildings.
 static void Logistics(){
  int W=Settlement.W;
  var s=Settlement.Founding();s.All();s.Command(0,0,Pick(s,7));Run(s,1500);
  Check(s.Trails!=null&&s.Trails.Count>0&&s.Trails.All(c=>s.OnTrail(c%W,c/W)&&!Settlement.Water(c%W,c/W)),"peasants tread trails: "+(s.Trails==null?0:s.Trails.Count));
  Check(s.InTransit(0)==s.People.Where(u=>u.Carry>0&&u.Kind>=7).Sum(u=>u.Carry)&&s.InTransit(1)==0,"food in transit counted");
  var old=Settlement.New();old.All();old.Command(0,0,Pick(old,7));Run(old,1500);
  Check(old.Trails==null,"the classic valley treads no trails");
  // The same walk on trails and off them.
  int[] took=new int[2];
  for(int k=0;k<2;k++){
   var w=Settlement.Founding();var u=w.People[0];
   if(k==1)w.Trails=Enumerable.Range(0,W*Settlement.H).Where(c=>!Settlement.Water(c%W,c/W)).ToList();
   foreach(var v in w.People)v.Selected=v==u;
   w.Command((int)u.X+10,(int)u.Y,-1);
   while(u.Path.Count>0&&took[k]<400){w.Step();took[k]++;}
  }
  Check(took[1]<took[0]&&took[1]*4<=took[0]*3+4,"quicker on trails: "+took[0]+" -> "+took[1]+" ticks");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  var trails=s.Trails.ToList();s.Save(path);var g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
  Check(g.Trails!=null&&g.Trails.SequenceEqual(trails)&&g.OnTrail(trails[0]%W,trails[0]/W),"trails saved");
  int cell=trails.First(c=>s.Fit(c%W,c/W));s.Wood=s.Stone=200;s.All();
  Check(s.Build(1,cell%W,cell/W)&&!s.OnTrail(cell%W,cell/W),"a building takes the trail under it");
 }
 // A new game studies nothing until its academy of sciences stands.
 static void Academy(){
  var s=Settlement.Founding();
  s.Study(0);Check(!s.Learned&&s.Research==-1,"no science before the academy");
  s.Wood=500;s.Stone=500;s.All();int p=Plot(s,s.Fit,30,36);
  Check(s.Build(Settlement.Academy,p%96,p/96)&&s.Wood==380&&s.Stone==440,"academy ordered: 120 wood, 60 stone "+s.Notice);
  int q=Plot(s,s.Fit,p%96+8,p/96);
  Check(!s.Build(Settlement.Academy,q%96,q/96)&&s.Wood==380,"only one academy");
  s.Study(0);Check(s.Research==-1,"an unfinished academy teaches nothing");
  int site=s.Sites.Count-1;Run(s,Settlement.BuildWork(Settlement.Academy)/5+400);
  Check(s.Sites[site].Ready&&s.Learned,"academy built");
  s.Study(0);Check(s.Research==0,"science opens with the academy");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  s.Save(path);var g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
  Check(g.NeedsAcademy&&g.Learned&&g.Research==0,"academy saved");
  Check(s.Demolish(site)&&!s.Learned,"without the academy science stops");
  int before=s.Science[0];Run(s,50);Check(s.Science[0]==before,"research waits for a new academy");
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
 // How far one settler gets in 12 ticks, sick or well.
 static double Walk(bool sick){
  var w=Settlement.Founding();var u=w.People[0];u.Sick=sick?Settlement.SickTime:0;
  foreach(var v in w.People)v.Selected=v==u;double x=u.X,y=u.Y;
  w.Command((int)u.X+12,(int)u.Y,-1);Run(w,12);return Math.Abs(u.X-x)+Math.Abs(u.Y-y);
 }
 // A new game knows damage and repair, disease and the four needs; the classic valley does not.
 static void Hardship(){
  var s=Settlement.Founding();s.Wood=s.Stone=s.Food=2000;s.All();
  Check(s.Hardship&&!Settlement.New().Hardship,"hardship only in a new game");
  int p=Plot(s,s.Fit,s.Sites[0].X+2,s.Sites[0].Y);s.Build(2,p%96,p/96);int store=s.Sites.Count-1;
  Run(s,Settlement.BuildWork(2)/5+300);Check(s.Sites[store].Ready,"storehouse up");
  var raider=new Villager{X=s.Sites[0].X,Y=s.Sites[0].Y,Musket=true,Soldier=true};s.Raiders.Add(raider);
  Run(s,1);Check(s.Sites[store].Harm==Settlement.BuildWork(2)/6,"a raider batters the nearest building: "+s.Sites[store].Harm);
  Run(s,36*6);Check(s.Sites[store].K==Settlement.Razed&&s.Log.Any(l=>l.Contains("зруйнував")),"battered to ruin");
  s.Raiders.Clear();
  int h=Plot(s,s.Fit,s.Sites[0].X+2,s.Sites[0].Y);s.Build(1,h%96,h/96);int house=s.Sites.Count-1;s.All();
  Run(s,Settlement.BuildWork(1)/5+300);Check(s.Sites[house].Ready,"house up");
  s.Sites[house].Harm=40;int wood=s.Wood;s.All();s.Command(0,0,house);
  Check(s.People.Any(u=>u.Job==house),"workers sent to mend");
  Run(s,400);Check(s.Sites[house].Harm==0&&s.Wood==wood-4&&s.Log.Any(l=>l.Contains("Відремонтовано")),"mended for one timber per ten: "+(wood-s.Wood));
  Check(s.People.All(u=>u.Job!=house),"menders go free");
  s.Sites[house].Harm=20;s.Wood=0;s.All();s.Command(0,0,house);Run(s,300);
  Check(s.Sites[house].Harm==20&&s.Notice.Contains("деревини"),"no timber, no repair");
  var c=Settlement.New();c.Raiders.Add(new Villager{X=c.Sites[0].X,Y=c.Sites[0].Y,Musket=true,Soldier=true});Run(c,40);
  Check(c.Sites.All(a=>a.Harm==0),"the classic valley keeps its buildings whole");
  // Crowding brings illness; the sick are slow, recover with food and die without it.
  var d=Settlement.Founding();d.Food=2000;
  for(int i=0;i<8;i++)d.People.Add(new Villager{X=d.People[0].X,Y=d.People[0].Y});
  Check(!d.Wants()[1],"too many people for the room");
  Run(d,700);Check(d.Sick==1&&d.Log.Any(l=>l.Contains("тіснота"))&&!d.Wants()[2],"crowding makes someone ill");
  var ill=d.People.First(u=>u.Sick>0);
  Run(d,Settlement.SickTime);
  Check(ill.Sick==0&&d.People.Contains(ill)&&d.Log.Any(l=>l.Contains("одужав")),"recovery with food");
  double fit=Walk(false),slow=Walk(true);
  Check(slow>0&&slow<fit*.7,"the sick walk slower: "+slow+" vs "+fit);
  var e=Settlement.Founding();e.Food=0;e.People[1].Sick=20;int n=e.People.Count;Run(e,20);
  Check(e.People.Count==n-1&&e.Log.Any(l=>l.Contains("хвороби")),"without food the sick die");
  var f=Settlement.New();f.Food=2000;for(int i=0;i<8;i++)f.People.Add(new Villager{X=f.People[0].X,Y=f.People[0].Y});
  Run(f,1500);Check(f.Sick==0,"no illness in the classic valley");
  d.People[2].Sick=300;
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  s.Sites[house].Harm=30;s.Save(path);var g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
  Check(g.Hardship&&g.Sites[house].Harm==30,"damage saved");
  d.Save(path);g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
  Check(g.People[2].Sick==300&&g.Contagion==d.Contagion,"illness saved");
 }
 // A new game keeps a treasury: taxes in, wages and upkeep out, every minute; felled groves grow back.
 static void Economy(){
  var s=Settlement.Founding();
  Check(s.Gold==Settlement.StartGold&&s.TaxLevel==1&&Settlement.New().Gold==0,"a new game starts with coin");
  Run(s,Settlement.PayTime);Check(s.Gold==Settlement.StartGold+10,"five settlers pay 2 coins each: "+s.Gold);
  s.SetTaxes(2);Check(s.Taxes==15&&s.TaxMood<0,"high taxes: more coin, less content");
  s.SetTaxes(0);Check(s.Taxes==5&&s.TaxMood>0,"low taxes please");
  s.SetTaxes(1);
  s.Wood=s.Stone=2000;s.All();int p=Plot(s,s.Fit,30,36);s.Build(9,p%96,p/96);int barracks=s.Sites.Count-1;
  Run(s,Settlement.BuildWork(9)/5+300);Check(s.Sites[barracks].Ready&&s.Costs==2,"a barracks costs 2 a minute");
  s.People.Add(new Villager{X=s.People[0].X,Y=s.People[0].Y,Soldier=true});s.People.Add(new Villager{X=s.People[0].X,Y=s.People[0].Y,Soldier=true});
  int workers=s.People.Count(u=>!u.Soldier);
  Check(s.Wages==4&&s.Taxes==2*workers,"two soldiers draw 4 in wages");
  int gold=s.Gold,wait=Settlement.PayTime-s.Tick%Settlement.PayTime;Run(s,wait);
  Check(s.Gold==gold+s.Taxes-4-2,"payday: "+gold+" -> "+s.Gold);
  s.Gold=0;s.SetTaxes(0);s.People.RemoveAll(u=>!u.Soldier&&u!=s.People[0]);
  int troops=s.Troops;wait=Settlement.PayTime-s.Tick%Settlement.PayTime;Run(s,wait);
  Check(s.Troops==troops-1&&s.Log.Any(l=>l.Contains("дезертирував")),"unpaid soldiers desert");
  Check(s.Sites[barracks].Harm>0&&s.Log.Any(l=>l.Contains("утримання")),"unpaid upkeep lets a building decay");
  var c=Settlement.New();int g0=c.Gold;Run(c,Settlement.PayTime*2);Check(c.Gold==g0,"no treasury in the classic valley");
  // A felled grove grows back after five minutes, but not in winter and not under a building.
  var f=Settlement.Founding();int tree=Pick(f,3);f.Sites[tree].Left=0;
  Run(f,Settlement.RegrowTime+20);Check(f.Sites[tree].Left==Settlement.TreeWood&&f.Exists(f.Sites[tree]),"the grove grows back");
  var w=Settlement.Founding();int t2=Pick(w,3);w.Sites[t2].Left=0;w.Tick=Settlement.SeasonTicks*3;Run(w,Settlement.SeasonTicks-10);
  Check(w.Sites[t2].Left==0,"nothing grows in winter");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  s.SetTaxes(2);s.Gold=77;s.Save(path);var g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
  Check(g.Gold==77&&g.TaxLevel==2,"treasury saved");
 }
 static Settlement hunt;static Place herd;
 static bool NearHerd(int x,int y){return hunt.Fit(x,y)&&Settlement.Distance(x,y,herd)<=Settlement.LodgeReach-2;}
 static bool OnShore(int x,int y){return hunt.Fit(x,y)&&Settlement.Shore(x,y);}
 // Deer are hunted from a lodge and breed back; a fishery on the bank never runs dry.
 static void Hunting(){
  var s=Settlement.Founding();hunt=s;
  Check(s.Sites.Count(a=>a.K==Settlement.Deer)>=4&&Settlement.New().Sites.All(a=>a.K!=Settlement.Deer),"herds of deer roam a new game");
  Check(Settlement.Generate(1,5).Sites.Count(a=>a.K==Settlement.Deer)>=4,"and a generated world");
  int d=Pick(s,Settlement.Deer);herd=s.Sites[d];s.All();
  s.Command(herd.X,herd.Y,d);Check(s.People.All(u=>u.Job!=d)&&s.Notice.Contains("хижа"),"no hunting without a lodge");
  s.Wood=s.Stone=2000;
  int p=Plot(s,NearHerd,herd.X,herd.Y);
  Check(s.Build(Settlement.Lodge,p%96,p/96)&&s.Wood==2000-Settlement.Cost[Settlement.Lodge],"a lodge costs 30 timber");
  int lodge=s.Sites.Count-1;Run(s,Settlement.BuildWork(Settlement.Lodge)/5+300);
  Check(s.Sites[lodge].Ready&&s.Hunted(herd)&&s.Costs==Settlement.Upkeep(Settlement.Lodge),"the lodge stands and the herd is in reach");
  int food=s.Food;s.All();s.Command(herd.X,herd.Y,d);
  Check(s.People.Any(u=>u.Job==d),"hunters sent");
  Run(s,900);
  Check(herd.Left<Settlement.Herd&&s.Food>food,"venison brought home: herd "+herd.Left+", food "+food+" -> "+s.Food);
  s.Stop();herd.Left=30;int wait=Settlement.Calving-s.Tick%Settlement.Calving;Run(s,wait);
  Check(herd.Left==35,"the herd breeds back: "+herd.Left);
  herd.Left=0;Check(!s.Exists(herd),"a herd hunted out is gone");
  // The fishery: only on the bank.
  int dry=Plot(s,s.Fit,20,20);
  Check(Settlement.Shore(dry%96,dry/96)||!s.Build(Settlement.Fishery,dry%96,dry/96)&&s.Notice.Contains("берез"),"no fishery away from the river");
  int q=Plot(s,OnShore,40,36);s.All();
  Check(s.Build(Settlement.Fishery,q%96,q/96),"a fishery on the bank");int fish=s.Sites.Count-1;
  Run(s,Settlement.BuildWork(Settlement.Fishery)/5+300);
  Check(s.Sites[fish].Ready&&s.Sites[fish].Source,"the fishery is built and fished");
  food=s.Food;s.All();s.Command(q%96,q/96,fish);Run(s,900);
  Check(s.Food>food+20&&s.Sites[fish].Left>int.MaxValue/2,"fish never run out: food "+food+" -> "+s.Food);
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  s.Save(path);var g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
  Check(g.Sites.Count(a=>a.K==Settlement.Deer)==s.Sites.Count(a=>a.K==Settlement.Deer)&&g.Sites[fish].K==Settlement.Fishery&&g.Sites[lodge].Ready,"herds, lodge and fishery saved");
 }
 // The sawmill turns timber into planks; the market sells and buys goods for coin.
 static void Production(){
  var s=Settlement.Founding();
  Check(!s.Trade(1,true)&&s.Notice.Contains("ринку"),"no trade without a market");
  s.Wood=s.Stone=2000;s.All();int p=Plot(s,s.Fit,30,36);
  Check(s.Build(Settlement.Sawmill,p%96,p/96)&&s.Wood==2000-40&&s.Stone==2000-10,"a sawmill costs 40 timber and 10 stone");
  int mill=s.Sites.Count-1;Run(s,Settlement.BuildWork(Settlement.Sawmill)/5+300);
  Check(s.Sites[mill].Ready,"the sawmill stands");
  s.Stop();int wood=s.Wood,planks=s.Planks;Run(s,Settlement.SawTime*3+3);
  Check(s.Planks>=planks+2*Settlement.SawPlanks&&s.Wood<wood,"timber becomes planks: "+planks+" -> "+s.Planks);
  s.Wood=Settlement.SawReserve+2;s.Sites[mill].Melt=0;planks=s.Planks;Run(s,Settlement.SawTime*2);
  Check(s.Wood==Settlement.SawReserve+2&&s.Planks==planks,"the last timber is kept for building");
  s.Wood=s.Stone=2000;s.All();int q=Plot(s,s.Fit,40,30);
  Check(s.Build(Settlement.Market,q%96,q/96),"a market ordered");int market=s.Sites.Count-1;
  Run(s,Settlement.BuildWork(Settlement.Market)/5+300);
  Check(s.Sites[market].Ready&&s.HasMarket,"the market stands");
  s.Planks=10;int gold=s.Gold;
  Check(s.Trade(3,true)&&s.Planks==5&&s.Gold==gold+Settlement.SellPrices[3],"planks sold");
  s.Gold=Settlement.BuyPrice(0)-1;int food=s.Food;
  Check(!s.Trade(0,false)&&s.Food==food,"no buying without coin");
  s.Gold=100;Check(s.Trade(2,false)&&s.Gold==100-Settlement.BuyPrice(2),"stone bought for twice the price");
  Check(Settlement.Upkeep(Settlement.Sawmill)==1&&Settlement.Upkeep(Settlement.Market)==2,"upkeep of the new buildings");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  s.Planks=17;s.Save(path);var g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
  Check(g.Planks==17&&g.HasMarket&&g.Sites[mill].K==Settlement.Sawmill,"planks and buildings saved");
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
 // No two deposits of ore side by side: a town's own copper and tin lie six cells apart, all others further.
 static bool Apart(Settlement s){
  var ores=s.Sites.Where(a=>Settlement.Ore(a.K)).ToList();
  for(int i=0;i<ores.Count;i++)for(int j=i+1;j<ores.Count;j++)if(Settlement.Distance(ores[i].X,ores[i].Y,ores[j])<6)return false;
  return true;
 }
 // Random worlds of four sizes: the camp on the home bank, three towns on the far bank, everything reachable,
 // the same seed gives the same world, and a save keeps its world.
 static void Worlds(){
  for(int size=0;size<Settlement.Sizes.Length;size++)for(int seed=1;seed<=5;seed++){
   var s=Settlement.Generate(size,seed*7919);
   int W=Settlement.W,H=Settlement.H;string tag=" size "+size+" seed "+seed;
   Check(W==Settlement.Widths[size]&&H==Settlement.Heights[size],"map size"+tag);
   var camp=s.Sites[0];
   Check(!s.HasHall&&s.People.Count==5&&s.Food==Settlement.StartFood&&s.Wood==Settlement.StartWood,"settlers and supplies"+tag);
   Check(!Settlement.Water(camp.X,camp.Y)&&camp.X<Settlement.East-8&&s.People.All(u=>!Settlement.Water((int)u.X,(int)u.Y)),"camp on the home bank"+tag);
   Check(s.Towns.All(t=>s.Towns.All(o=>o==t||o.Dist(t.X,t.Y)>=16)),"towns keep their distance"+tag);
   Check(s.Towns.Count==3&&s.Towns.All(t=>t.X>=Settlement.East&&t.X<W-3&&t.Y>=3&&t.Y<H-3&&t.Village!=null),"three towns on the far bank"+tag);
   Check(s.Sites.Count(a=>a.K>=3&&a.K<=5)>=W*H/40&&s.Sites.Count(a=>a.K==6)>=3&&s.Sites.Count(a=>a.K==7)>=3&&s.Sites.Count(a=>a.K==14&&a.X<Settlement.East)>=3&&s.Sites.Count(a=>a.K==15)>=5,"resources"+tag);
   Check(Apart(s),"deposits apart"+tag);
   Check(s.Sites.All(a=>a.X>=0&&a.X<W&&a.Y>=0&&a.Y<H&&!Settlement.Water(a.X,a.Y)),"nothing in the water"+tag);
   Check(s.NeedsAcademy&&!s.Learned,"science needs an academy"+tag);
   Check(Enumerable.Range(0,W*H).All(p=>!s.Fit(p%W,p/W)||!Enumerable.Range(-2,5).Any(d=>Enumerable.Range(-2,5).Any(e=>Settlement.Water(p%W+d,p/W+e)))),"nothing is built on the water"+tag);
   // Every town and both ores can be walked to from the camp over dry land.
   var seen=new bool[W*H];var open=new System.Collections.Generic.Queue<int>();
   int start=camp.X+(camp.Y+3)*W;seen[start]=true;open.Enqueue(start);
   while(open.Count>0){int p=open.Dequeue();foreach(int q in new[]{p+1,p-1,p+W,p-W}){
    if(q<0||q>=W*H||Math.Abs(q%W-p%W)>1||seen[q]||Settlement.Water(q%W,q/W))continue;seen[q]=true;open.Enqueue(q);}}
   Check(s.Towns.All(t=>seen[t.X+t.Y*W])&&s.Sites.Where(a=>Settlement.Ore(a.K)).All(a=>seen[a.X+a.Y*W]),"towns and ores reachable"+tag);
   s.All();int berries=Enumerable.Range(0,s.Sites.Count).Where(j=>s.Sites[j].K==7).OrderBy(j=>Settlement.Distance(camp.X,camp.Y,s.Sites[j])).First();
   int food=s.Food;s.Command(0,0,berries);Run(s,400);
   Check(s.Food>food,"gathering"+tag+": "+food+" -> "+s.Food);
   Run(s,1500);Check(s.Towns.All(t=>t.Village!=null&&t.Village.People.Count>0),"towns live"+tag);
  }
  var x=Settlement.Generate(1,42);var y=Settlement.Generate(1,42);
  Check(x.Sites.Count==y.Sites.Count&&x.Sites.Zip(y.Sites,(a,b)=>a.K==b.K&&a.X==b.X&&a.Y==b.Y).All(v=>v),"same seed, same world");
  var z=Settlement.Generate(2,5);double scale=Settlement.Scale;bool fx=Settlement.FlipX;int ford=Settlement.FordA,east=Settlement.East;
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  z.Save(path);Settlement.New();Check(Settlement.W==96&&Settlement.FordA==35&&Settlement.East==57,"the classic valley comes back");
  var g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
  Check(Settlement.W==128&&Settlement.Scale==scale&&Settlement.FlipX==fx&&Settlement.FordA==ford&&Settlement.East==east&&g.WorldSeed==5&&g.Sites.Count==z.Sites.Count,"a saved world loads as it was");
  Settlement.New();
 }
 // The five kinds of world: the camp on dry land, three towns in the east, everything reachable over land
 // and fords, nothing in or on the water, the kind of world kept by a save.
 static void Landforms(){
  for(int land=0;land<Settlement.Landforms.Length;land++)for(int size=0;size<Settlement.Sizes.Length;size++)for(int seed=1;seed<=2;seed++){
   var s=Settlement.Generate(size,seed*7919,land);
   int W=Settlement.W,H=Settlement.H;string tag=" "+Settlement.Landforms[land]+" size "+size+" seed "+seed;
   Check(W==Settlement.Widths[size]&&H==Settlement.Heights[size]&&Settlement.Landform==land&&!Settlement.Pristine,"map"+tag);
   int wet=Enumerable.Range(0,W*H).Count(p=>Settlement.Water(p%W,p/W));
   double share=wet/(double)(W*H);
   Check(land==Settlement.Plains?share>.005&&share<.08:land==Settlement.Islands?share>.35:share>.05&&share<.45,"water "+share.ToString("0.00")+tag);
   var camp=s.Sites[0];
   Check(!s.HasHall&&s.People.Count==5&&camp.X<Settlement.East-8&&s.People.All(u=>!Settlement.Water((int)Math.Round(u.X),(int)Math.Round(u.Y))),"camp on dry land"+tag);
   Check(s.Towns.Count==3&&s.Towns.All(t=>t.X>=Settlement.East&&t.X<W-3&&t.Y>=3&&t.Y<H-3&&t.Village!=null),"three towns in the east"+tag);
   Check(s.Towns.All(t=>s.Towns.All(o=>o==t||o.Dist(t.X,t.Y)>=16)),"towns keep their distance"+tag);
   int dry=W*H-wet;
   Check(s.Sites.Count(a=>a.K>=3&&a.K<=5)>=dry/40&&s.Sites.Count(a=>a.K==6)>=3&&s.Sites.Count(a=>a.K==7)>=3&&s.Sites.Count(a=>a.K==14&&a.X<Settlement.East)>=3&&s.Sites.Count(a=>a.K==15)>=5,"resources"+tag);
   Check(Apart(s),"deposits apart"+tag);
   Check(s.Sites.All(a=>a.X>=0&&a.X<W&&a.Y>=0&&a.Y<H&&!Settlement.Water(a.X,a.Y)),"nothing in the water"+tag);
   Check(Enumerable.Range(0,W*H).All(p=>!s.Fit(p%W,p/W)||!Enumerable.Range(-2,5).Any(d=>Enumerable.Range(-2,5).Any(e=>Settlement.Water(p%W+d,p/W+e)))),"nothing is built on the water"+tag);
   Check(!Settlement.Water(Settlement.GateX,Settlement.FordA)&&!Settlement.Water(Settlement.BattleX,Settlement.BattleY),"gate and field on land"+tag);
   // Every dry cell, town and ore can be walked to from the camp.
   var seen=new bool[W*H];var open=new System.Collections.Generic.Queue<int>();
   int start=camp.X+(camp.Y+3)*W;seen[start]=true;open.Enqueue(start);
   while(open.Count>0){int p=open.Dequeue();foreach(int q in new[]{p+1,p-1,p+W,p-W}){
    if(q<0||q>=W*H||Math.Abs(q%W-p%W)>1||seen[q]||Settlement.Water(q%W,q/W))continue;seen[q]=true;open.Enqueue(q);}}
   Check(Enumerable.Range(0,W*H).All(p=>seen[p]||Settlement.Water(p%W,p/W)),"all land reachable"+tag);
   Check(s.Towns.All(t=>seen[t.X+t.Y*W])&&s.Sites.Where(a=>Settlement.Ore(a.K)).All(a=>seen[a.X+a.Y*W]),"towns and ores reachable"+tag);
   if(seed==1){
    s.All();int berries=Enumerable.Range(0,s.Sites.Count).Where(j=>s.Sites[j].K==7).OrderBy(j=>Settlement.Distance(camp.X,camp.Y,s.Sites[j])).First();
    int food=s.Food;s.Command(0,0,berries);Run(s,400);
    Check(s.Food>food,"gathering"+tag+": "+food+" -> "+s.Food);
    Run(s,1500);Check(s.Towns.All(t=>t.Village!=null&&t.Village.People.Count>0),"towns live"+tag);
    Check(s.Sites.All(a=>!Settlement.Water(a.X,a.Y)),"towns build on land"+tag);
    foreach(var t in s.Towns)t.Status=Treaty.Peace;
    s.People[0].Soldier=true;s.Raid();Check(s.Raiders.Count>=3,"raiders march from the east"+tag);
   }
   var x=Settlement.Generate(size,seed*7919,land);
   Check(x.Sites.Count==s.Sites.Count||seed==1,"same seed, same world"+tag);
   string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
   x.Save(path);var map=Enumerable.Range(0,W*H).Select(p=>Settlement.Water(p%W,p/W)).ToArray();int gate=Settlement.GateX;
   Settlement.New();Check(Settlement.Landform<0&&Settlement.Water(49,20)&&!Settlement.Water(49,35),"the classic valley comes back"+tag);
   var g=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");
   Check(Settlement.Landform==land&&g.WorldLand==land&&Settlement.GateX==gate&&Enumerable.Range(0,W*H).All(p=>Settlement.Water(p%W,p/W)==map[p]),"a saved world keeps its land"+tag);
  }
  // Winter freezes the water; in spring whoever stands on it steps ashore.
  var w=Settlement.Generate(1,3,Settlement.Islands);w.All();
  int lake=Enumerable.Range(0,Settlement.W*Settlement.H).First(p=>Settlement.Water(p%Settlement.W,p/Settlement.W)&&p%Settlement.W>5&&p/Settlement.W>5);
  w.Tick=Settlement.SeasonTicks*4-1;w.People[0].X=lake%Settlement.W;w.People[0].Y=lake/Settlement.W;Run(w,2);
  Check(!Settlement.Water((int)w.People[0].X,(int)w.People[0].Y),"ashore in spring");
  Settlement.New();
 }
 static int Main(){
 try{
  Landforms();Worlds();Founding();Logistics();Needs();Demolition();Hardship();Economy();Hunting();Production();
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
  // Reapers spread over the field around the mill, each on a cell of their own, and leave stubble behind.
  int mill=s.Sites.FindIndex(a=>a.K==8);var field=s.Sites[mill];int W=Settlement.W;
  Check(field.Stubble!=null&&field.Stubble.Count>0&&field.Stubble.All(c=>Settlement.InField(field,c%W,c/W)),"reaped cells turn to stubble");
  var spots=s.People.Where(u=>u.Job==mill&&u.Carry==0&&u.Path.Count==0).Select(u=>(int)Math.Round(u.X)+(int)Math.Round(u.Y)*W).ToList();
  Check(spots.Count>1&&spots.Distinct().Count()==spots.Count&&spots.All(c=>Settlement.InField(field,c%W,c/W)),"reapers spread over the field");
  Check(!s.Fit(field.X+6,field.Y)&&!s.CanPlace(8,field.X+9,field.Y),"nothing is built on the field");
  foreach(var u in s.People)u.Selected=false;
  var hand=s.People.First(u=>u.Job!=mill);hand.Selected=true;s.Command(field.X+4,field.Y-4,-1);
  Check(hand.Job==mill,"a click on the field sends to its mill");s.All();
  Check(s.Build(1,41,31),"house");Run(s,180);Check(s.Capacity==20,"housing");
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



