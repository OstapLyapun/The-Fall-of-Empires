using System;
using System.IO;
using System.Linq;
using FoE;
// Both roads to bronze from the design document: own mines on copper and tin, or own copper and bought tin.
class BronzeTests {
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("OK "+msg);}
 static void Run(Settlement s,int ticks){while(ticks-->0)s.Step();}
 static void Learn(Settlement s,int tech){s.Study(tech);Run(s,s.Seconds(tech)*10+2);Check(s.Known(tech),Settlement.Tech[tech]);}
 static int Deposit(Settlement s,int k){return s.Sites.FindIndex(a=>a.K==k);}
 static void Pick(Settlement s,int n){for(int i=0;i<s.People.Count;i++)s.People[i].Selected=i<n;}
 // Closest free plot for a building of kind k to the given point.
 static int Plot(Settlement s,int k,int x,int y){
  return Enumerable.Range(0,Settlement.W*Settlement.H).Where(p=>s.CanPlace(k,p%96,p/96)).OrderBy(p=>Math.Abs(p%96-x)+Math.Abs(p/96-y)).First();
 }
 static void Raise(Settlement s,int k,int x,int y,int crew){
  int p=Plot(s,k,x,y);Pick(s,crew);
  Check(s.Build(k,p%96,p/96),Settlement.Names[k]+" order "+s.Notice);
  var site=s.Sites.Last();Run(s,Settlement.BuildWork(k)/crew+400);Check(site.Ready,Settlement.Names[k]+" built");
 }
 // Ore under a mine is worked from inside it: the order on the deposit sends the crew into the mine.
 static void Dig(Settlement s,int k,int crew){
  Pick(s,crew);s.Command(0,0,Deposit(s,k));int mine=s.MineOver(s.Sites[Deposit(s,k)]);
  Check(mine>=0&&s.People.Take(crew).All(u=>u.Job==mine),"miners on "+Settlement.Names[k]);
 }
 static void Mines(){
  var s=Settlement.New();
  Check(s.Sites.Count(a=>a.K==14)==3&&s.Sites.Count(a=>a.K==15)==2,"copper on the home bank, tin at the ford");
  var tin=s.Sites[Deposit(s,15)];Check(tin.X>Settlement.Bank(tin.Y)+6,"tin across the river");
  Pick(s,2);s.Command(0,0,Deposit(s,14));Check(s.People.All(u=>u.Job<0)&&s.Notice.Contains("гірництво"),"ore needs mining");
  int far=Plot(s,1,30,30);Check(!s.NearOre(far%96,far/96),"plot far from ore");
  s.Wood=500;s.Stone=200;s.Food=500;
  Check(!s.Build(Settlement.Mine,far%96,far/96)&&s.Notice.Contains("гірництво"),"mine needs mining");
  Learn(s,12);
  Check(!s.Build(Settlement.Mine,far%96,far/96)&&s.Notice.Contains("поклад"),"mine only on ore");
  Pick(s,2);s.Command(0,0,Deposit(s,14));Check(s.People.All(u=>u.Job<0)&&s.Notice.Contains("копальня"),"ore needs a mine");
  int wood=s.Wood,stone=s.Stone;
  var copperAt=s.Sites[Deposit(s,14)];
  Raise(s,Settlement.Mine,copperAt.X+1,copperAt.Y-1,4);Check(s.Wood==wood-30&&s.Stone==stone-10,"mine costs 30 timber and 10 stone");
  var shaft=s.Sites.Last();
  Check(shaft.X==copperAt.X&&shaft.Y==copperAt.Y,"mine centred on the deposit");
  Check(s.Sites.Where(a=>a.K==14).All(a=>s.MineOver(a)==s.Sites.Count-1),"one mine covers the copper seam");
  Check(!s.CanPlace(Settlement.Mine,copperAt.X,copperAt.Y),"a deposit takes one mine");
  Raise(s,Settlement.Mine,tin.X,tin.Y,4);
  Dig(s,14,3);
  var tinCrew=s.People.Skip(3).Take(3).ToList();foreach(var u in s.People)u.Selected=tinCrew.Contains(u);s.Command(0,0,Deposit(s,15));
  Check(tinCrew.All(u=>u.Job==s.MineOver(s.Sites[Deposit(s,15)])),"miners on tin");
  Run(s,200);
  int mineAt=s.Sites.IndexOf(shaft);
  Check(s.Miners(mineAt)==3&&s.People.Where(u=>u.Job==mineAt).All(u=>u.Inside),"the crew is inside the mine");
  Run(s,700);
  Check(s.Copper>=4&&s.Tin>=2,"ore delivered: copper "+s.Copper+", tin "+s.Tin);
  Check(!s.Smelted&&s.Era==0,"still the stone age");
  Check(!s.Build(Settlement.Foundry,10,10)&&s.Notice.Contains("лиття"),"foundry needs casting");
  Learn(s,13);
  foreach(var u in s.People)u.Selected=true;s.Stop();
  int copper=s.Copper,tins=s.Tin;s.Copper=s.Tin=0;
  Raise(s,Settlement.Foundry,24,28,2);var foundry=s.Sites.Last();
  Run(s,5);Check(foundry.Melt==0,"foundry waits for ore");
  foreach(var u in s.People)u.Selected=true;s.Stop();
  s.Copper=copper;s.Tin=tins;int timber=s.Wood;
  Run(s,1);
  Check(foundry.Melt==1&&s.Copper==copper-2&&s.Tin==tins-1&&s.Wood==timber-1,"smelt takes 2 copper, 1 tin, 1 timber");
  Run(s,Settlement.MeltTime-2);Check(s.Bronze==0,"bronze takes 30 seconds");
  Run(s,1);Check(s.Bronze==2&&s.Smelted&&s.Era==1,"first own bronze opens the bronze age");
  Learn(s,1);Check(s.Available(2),"bronze spears after the first smelt");
  Learn(s,2);s.Sites.Add(new Place{K=9,X=38,Y=34});
  // Settlers drawn by a content town may have filled the houses: one more house makes room for the recruit.
  s.Sites.Add(new Place{K=1,X=30,Y=20});
  int bronze=s.Bronze;s.Recruit();Check(s.QueueSize==1&&s.Bronze==bronze-1,"spearman costs 1 bronze");
  Check(s.CancelHire()&&s.Bronze==bronze,"bronze refunded");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  try{
   s.Save(path);var t=Settlement.Load(path);
   Check(t.Copper==s.Copper&&t.Tin==s.Tin&&t.Bronze==s.Bronze&&t.Smelted&&t.Sites.Last().Melt==s.Sites.Last().Melt&&t.Era==1,"ore, bronze and age saved");
  }finally{foreach(var f in new[]{path,path+".bak"})if(File.Exists(f))File.Delete(f);}
 }
 // The yield follows the crew: four miners dig four times as fast as one.
 static int Yield(int crew){
  var s=Settlement.New();s.Wood=500;s.Stone=200;s.Food=5000;
  while(s.People.Count<crew+4)s.People.Add(new Villager{X=s.People[0].X,Y=s.People[0].Y+1});
  Learn(s,12);var d=s.Sites[Deposit(s,14)];
  Raise(s,Settlement.Mine,d.X,d.Y,4);int mine=s.Sites.Count-1;
  Pick(s,crew);s.Command(0,0,mine);Run(s,300);
  Check(s.Miners(mine)==crew,crew+" inside");
  int start=s.Copper;Run(s,Settlement.DigTime*20);return s.Copper-start;
 }
 static void Crews(){
  int one=Yield(1),four=Yield(4);
  Check(one==20&&four==80,"yield by crew: 1 miner "+one+", 4 miners "+four);
  var s=Settlement.New();s.Wood=500;s.Stone=200;Learn(s,12);var d=s.Sites[Deposit(s,14)];
  Raise(s,Settlement.Mine,d.X,d.Y,4);int mine=s.Sites.Count-1;
  Pick(s,3);s.Command(0,0,mine);Run(s,300);
  foreach(var u in s.People)u.Selected=u.Inside;s.Stop();Run(s,1);
  Check(s.Miners(mine)==0&&s.People.All(u=>!u.Inside),"stopped miners come out");
  Pick(s,2);s.Command(0,0,mine);Run(s,300);Check(s.Miners(mine)==2,"back inside");
  Check(s.Release(mine)==2&&s.Miners(mine)==0,"released from the mine");
 }
 static void Trade(){
  var s=Settlement.New();s.Food=500;s.Wood=500;s.Stone=200;
  var town=s.Towns[0];
  Check(!s.QuoteExchange(town,3).Ready&&s.QuoteExchange(town,3).Reason.Contains("обмін"),"tin trade needs exchange");
  Check(!s.Available(14),"exchange needs agriculture or mining");
  Learn(s,12);Learn(s,14);
  town.Stock=50;var q=s.QuoteExchange(town,3);Check(q.Ready&&q.Cost==15&&q.Gain==4,"15 food for 4 tin");
  int food=s.Food;Check(s.Exchange(town,3)&&s.Tin==4&&s.Food==food-15&&town.Trades.Last().Got=="Олово","tin bought");
  Learn(s,13);
  var d=s.Sites[Deposit(s,14)];Raise(s,Settlement.Mine,d.X,d.Y,4);Dig(s,14,4);
  Raise(s,Settlement.Foundry,24,28,2);
  Run(s,900);
  Check(s.Smelted&&s.Bronze>=2&&s.Sites.All(a=>a.K!=15||a.Left==60),"bronze from own copper and bought tin");
 }
 static void Legacy(){
  var s=Settlement.New();s.Sites.RemoveAll(a=>Settlement.Ore(a.K));
  s.Science=s.Science.Take(12).ToArray();s.Science[3]=Settlement.Duration[3];s.Science[2]=Settlement.Duration[2];
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  try{
   s.Save(path);File.WriteAllText(path,File.ReadAllText(path).Replace("<Smelted>false</Smelted>",""));
   var t=Settlement.Load(path);
   Check(t.Sites.Count(a=>Settlement.Ore(a.K))==5,"older save gets the deposits");
   Check(t.Smelted&&t.Era==1&&t.Known(12)&&t.Known(13)&&t.Science.Length==Settlement.Tech.Length,"older save keeps its age and bronze spears");
  }finally{foreach(var f in new[]{path,path+".bak"})if(File.Exists(f))File.Delete(f);}
 }
 static int Main(){
  try{Mines();Crews();Trade();Legacy();return 0;}
  catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
 }
}
