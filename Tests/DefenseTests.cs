using System;
using System.IO;
using System.Linq;
using FoE;
class DefenseTests {
 static void Check(bool result,string msg){if(!result)throw new Exception(msg);Console.WriteLine("OK "+msg);}
 static void Run(Settlement s,int ticks){while(ticks-->0)s.Step();}
 static bool Open(Settlement s,int x,int y){return x>=0&&x<Settlement.W&&y>=0&&y<Settlement.H&&!Settlement.Water(x,y)&&s.Sites.All(a=>!s.Exists(a)||Settlement.Distance(x,y,a)>a.Radius);}
 static Settlement Squad(int n,int x0,int y0,int cols){
  var s=Settlement.New();foreach(var u in s.People)u.Selected=false;
  for(int i=0;i<n;i++)s.People.Add(new Villager{X=x0+i%cols,Y=y0+i/cols,Soldier=true,Musket=i>=n/3,Selected=true});
  return s;
 }
 static string Spots(Settlement s){return string.Join(";",s.People.Select(u=>u.X+","+u.Y));}
 static void Shape(Settlement s,int fx,int fy,bool column,string name){
  var army=s.People.Where(u=>u.Soldier).ToList();
  var cells=army.Select(u=>(int)u.X+(int)u.Y*Settlement.W).ToList();
  Check(army.All(u=>u.Path.Count==0&&u.X==Math.Round(u.X)&&u.Y==Math.Round(u.Y)),name+" arrived");
  Check(cells.Distinct().Count()==army.Count&&army.All(u=>Open(s,(int)u.X,(int)u.Y)),name+" unique walkable cells");
  var spear=army.Where(u=>!u.Musket).Select(u=>fx*u.X+fy*u.Y).ToList();var gun=army.Where(u=>u.Musket).Select(u=>fx*u.X+fy*u.Y).ToList();
  if(spear.Count>0&&gun.Count>0)Check(spear.Min()>gun.Max(),name+" spears ahead");
  var side=army.Select(u=>fy*u.X-fx*u.Y).ToList();
  Check(side.Max()-side.Min()<(column?2:10),name+" width");
 }
 static void Formations(){
  var demo=Squad(8,56,0,9);var preview=new System.Collections.Generic.List<int>();
  demo.Notice="keep";
  demo.PreviewFormation(93,4,true,preview);
  Check(preview.Count==8&&demo.Notice=="keep"&&demo.People.All(v=>v.Path.Count==0&&v.Destination==-1),"preview gives no orders");
  demo.Form(93,4,true);
  Check(preview.OrderBy(p=>p).SequenceEqual(demo.People.Where(v=>v.Soldier).Select(v=>v.Path.Last()).OrderBy(p=>p)),"preview matches destination");
  string notice=demo.Notice;
  demo.PreviewFormation(50,10,false,preview);
  Check(preview.Count==0&&demo.Notice==notice&&demo.People.Where(v=>v.Soldier).All(v=>v.Path.Count>0),"invalid preview preserves orders");
  foreach(int n in new[]{1,8,36}){
   var s=Squad(n,66,0,18);var w=s.People[0];w.Selected=true;s.Command(0,0,s.Sites.FindIndex(a=>a.K==6));int job=w.Job;w.Selected=false;
   Check(s.Form(75,6,false)==n&&s.Notice.StartsWith("Лінія"),"line "+n);Run(s,400);Shape(s,0,1,false,"line "+n);
   Check(w.Job==job&&s.People.Take(8).All(u=>!u.Soldier),"workers keep orders "+n);
   s=Squad(n,56,0,9);Check(s.Form(93,4,true)==n,"column "+n);Run(s,500);Shape(s,1,0,true,"column "+n);
  }
  var b=Squad(36,26,0,18);Check(b.Form(46,4,false)==36,"bank line "+b.Notice);Run(b,500);
  Check(b.People.Where(u=>u.Soldier).All(u=>u.Path.Count==0&&u.X<Settlement.Bank(u.Y)&&Open(b,(int)u.X,(int)u.Y)),"bank stays on west shore");
  var f=Squad(36,2,32,12);Check(f.Form(49,35,true)==36,"ford column");Run(f,700);Shape(f,1,0,true,"ford column");
  f=Squad(36,2,32,12);Check(f.Form(49,35,false)==36,"ford line");Run(f,700);
  var army=f.People.Where(u=>u.Soldier).ToList();
  Check(army.All(u=>u.Path.Count==0&&Open(f,(int)u.X,(int)u.Y))&&army.Select(u=>u.X*100+u.Y).Distinct().Count()==36,"ford line fills nearest free cells");
  var e=Squad(36,6,0,9);Check(e.Form(0,1,false)==36,"edge line");Run(e,500);
  Check(e.People.Where(u=>u.Soldier).All(u=>u.Path.Count==0&&Open(e,(int)u.X,(int)u.Y))&&e.People.Where(u=>u.Soldier).Select(u=>u.X*100+u.Y).Distinct().Count()==36,"edge line inside map");
  var r=Squad(0,0,0,1);
  for(int dx=-2;dx<=2;dx++)for(int dy=-2;dy<=2;dy++)if(Math.Max(Math.Abs(dx),Math.Abs(dy))==2)r.Sites.Add(new Place{K=6,X=10+dx,Y=36+dy,Left=50});
  for(int i=0;i<8;i++)r.People.Add(new Villager{X=i<4?9+i%2:4+i%2,Y=i<4?35+i/2:33+i/2,Soldier=true,Musket=true,Selected=true});
  Check(r.Form(10,36,false)==4&&r.Notice.StartsWith("Неповне шикування — 4 з 8"),"incomplete formation reported");
  Check(Squad(3,6,0,3).Form(50,10,false)==0,"water target refused");
  var u0=Squad(8,6,0,4);var unselected=u0.People.Last();
  foreach(var u in u0.People)u.Selected=u==unselected;u0.Command(25,2,-1);var keep=string.Join(",",unselected.Path);
  foreach(var u in u0.People)u.Selected=u.Soldier&&u!=unselected;
  Check(keep.Length>0&&u0.Form(30,4,true)==7&&string.Join(",",unselected.Path)==keep,"unselected soldier keeps order");
  var m=Squad(36,56,0,9);m.Form(93,4,true);Run(m,30);
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  m.Save(path);var c=Settlement.Load(path);File.Delete(path);if(File.Exists(path+".bak"))File.Delete(path+".bak");
  Run(m,500);Run(c,500);Check(Spots(m)==Spots(c),"formation order restored after load");Shape(c,1,0,true,"restored column");
  m.Form(75,6,false);Run(m,5);m.Stop();Check(m.People.All(u=>u.Path.Count==0&&u.Destination==-1),"stop after formation");
  m.Command(60,4,-1);Check(m.People.Where(u=>u.Soldier).Any(u=>u.Path.Count>0),"plain move after formation");
  foreach(int tech in new[]{1,2,5,7})m.Science[tech]=Settlement.Duration[tech];
  m.Raid();m.Focus(m.Raiders[0]);Check(m.People.Where(u=>u.Soldier).All(u=>u.Target==0),"focus fire after formation");
 }
 static Settlement Barracks(){
  var s=Settlement.New();s.Sites.Add(new Place{K=9,X=38,Y=34});s.Science[7]=Settlement.Duration[7];s.Bronze=10;return s;
 }
 static void GateExit(){
  var s=Barracks();s.Science[2]=Settlement.Duration[2];
  int pop=s.People.Count;
  s.Recruit();s.Hire();s.Recruit();
  int food=s.Food,wood=s.Wood,bronze=s.Bronze;
  Check(s.CancelHire()&&s.Food==food+10&&s.Wood==wood+4&&s.Bronze==bronze+1&&s.TrainingOrder=="SM","mixed refund");
  Run(s,s.TrainTime-1);
  Check(s.People.Count==pop&&s.SpearFirst,"workers remain until training finishes");
  s.Step();var first=s.People.Last();
  Check(first.Soldier&&!first.Musket&&first.X==38&&first.Y>35&&first.Y<37&&first.Path.Peek()==38+37*Settlement.W,"spear exits at gate");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  try{s.Save(path);s=Settlement.Load(path);}finally{File.Delete(path);}
  Run(s,s.TrainTime+25);
  Check(s.Troops==2&&s.People.Last().Musket&&s.People.Where(v=>v.Soldier).All(v=>v.Path.Count==0)&&s.People.Where(v=>v.Soldier).Select(v=>v.X+96*v.Y).Distinct().Count()==2,"separate rally spots after load");
  s=Barracks();s.Hire();
  var gate=new Villager{X=38,Y=31};
  s.People.Add(gate);s.People.Add(new Villager{X=38,Y=37});Run(s,s.TrainTime+10);
  Check(s.QueueSize==1&&s.Troops==0,"blocked gates retain order");
  gate.X=34;s.Step();
  Check(s.QueueSize==0&&s.Troops==1&&s.People.Last().Y<33,"rear gate reopens");
 }
 static int Near(Villager u,int x,int y){return (int)Math.Max(Math.Abs(u.X-x),Math.Abs(u.Y-y));}
 static void RallyAndHistory(){
  var s=Barracks();int a=s.Sites.Count-1;
  s.Sites.Add(new Place{K=9,X=10,Y=36});int b=a+1;
  Check(s.AssignRally(a,40,45)&&s.AssignRally(b,8,25)&&!s.AssignRally(a,-1,0)&&s.PreferredBarracks==b,"last valid flag sets priority");
  var town=s.Towns[0];town.Stock=50;
  Check(s.Exchange(town,0),"trade before saving flags");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  try{s.Save(path);s=Settlement.Load(path);}finally{File.Delete(path);}
  Check(s.PreferredBarracks==b&&s.Towns[0].Trades.Count==1&&s.Towns[0].Trades[0].Received==12,"trade and preferred barracks restored together");
  s.Hire();Run(s,s.TrainTime+200);
  Check(s.Troops==1&&Near(s.People.Last(u=>u.Soldier),8,25)==0,"preferred barracks trains first");
  s.People.Add(new Villager{X=10,Y=33});s.People.Add(new Villager{X=10,Y=39});
  s.Hire();Run(s,s.TrainTime+200);
  Check(s.Troops==2&&Near(s.People.Last(u=>u.Soldier),40,45)==0,"blocked barracks uses other flag");
  Check(s.ClearRally(b)&&s.PreferredBarracks==-1&&s.Sites[a].Rally>=0,"clear only preferred flag");
 }
 static void RallyPoints(){
  var s=Barracks();s.Science[2]=Settlement.Duration[2];s.Sites.Add(new Place{K=9,X=10,Y=36});
  int a=s.Sites.Count-2,b=s.Sites.Count-1;
  Check(!s.SetRally(0,40,45)&&!s.SetRally(a,-1,5)&&!s.ClearRally(a),"rally needs barracks and map");
  s.Sites.Add(new Place{K=9,X=70,Y=10,Work=50});Check(!s.SetRally(s.Sites.Count-1,60,10),"unfinished barracks refused");s.Sites.RemoveAt(s.Sites.Count-1);
  Check(s.SetRally(a,40,45)&&s.SetRally(b,8,25)&&s.Sites[a].Rally==40+45*96&&s.Sites[b].Rally==8+25*96,"two flags");
  s.Recruit();Run(s,s.TrainTime);var spear=s.People.Last();
  Check(spear.Soldier&&!spear.Musket&&spear.Destination!=-1,"spear heads to flag");
  Run(s,200);Check(spear.Path.Count==0&&Near(spear,40,45)==0,"spear reaches flag A");
  s.People.Add(new Villager{X=38,Y=31});s.People.Add(new Villager{X=38,Y=37});
  s.Hire();Run(s,s.TrainTime+250);var gun=s.People.Last(u=>u.Soldier);
  Check(gun.Musket&&gun.Path.Count==0&&Near(gun,8,25)==0,"musket from barracks B reaches flag B");
  s.People.RemoveAll(u=>!u.Soldier&&(u.X==38&&(u.Y==31||u.Y==37)));
  for(int i=0;i<3;i++)s.Hire();Run(s,3*s.TrainTime+300);
  var crowd=s.People.Where(u=>u.Soldier).ToList();
  Check(s.QueueSize==0&&crowd.Count==5&&crowd.All(u=>u.Path.Count==0)&&crowd.Select(u=>u.X+96*u.Y).Distinct().Count()==5,"occupied flag uses free neighbours");
  Check(crowd.Skip(2).All(u=>Near(u,40,45)<=2),"recruits gather near flag");

  s=Barracks();int stone=Enumerable.Range(0,s.Sites.Count).First(i=>s.Sites[i].K==6);var rock=s.Sites[stone];
  s.SetRally(s.Sites.Count-1,rock.X,rock.Y);s.Hire();Run(s,s.TrainTime+250);var r1=s.People.Last(u=>u.Soldier);
  Check(s.QueueSize==0&&r1.Soldier&&r1.Path.Count==0&&Near(r1,rock.X,rock.Y)==1,"flag on stone picks adjacent cell");
  s=Barracks();s.SetRally(s.Sites.Count-1,10,24);
  for(int dx=-2;dx<=2;dx++)for(int dy=-2;dy<=2;dy++)if(Math.Max(Math.Abs(dx),Math.Abs(dy))==2)s.Sites.Add(new Place{K=6,X=10+dx,Y=24+dy,Left=50});s.Hire();s.Hire();Run(s,2*s.TrainTime+400);
  var cut=s.People.Where(u=>u.Soldier).ToList();
  Check(s.QueueSize==0&&cut.Count==2&&cut.All(u=>u.Path.Count==0&&Near(u,10,24)>2&&Near(u,10,24)<=Settlement.RallyReach),"cut-off flag does not stop training");
  s=Barracks();s.SetRally(s.Sites.Count-1,12,12);int fence=Settlement.RallyReach+1;
  for(int dx=-fence;dx<=fence;dx++)for(int dy=-fence;dy<=fence;dy++)if(Math.Max(Math.Abs(dx),Math.Abs(dy))==fence)s.Sites.Add(new Place{K=6,X=12+dx,Y=12+dy,Left=50});
  s.Hire();Run(s,s.TrainTime+5);var far=s.People.Last(u=>u.Soldier);
  Check(s.QueueSize==0&&far.Soldier&&s.Log.Any(l=>l.Contains("Прапор недосяжний")),"unreachable flag keeps 0.15 exit");
  Run(s,50);Check(far.Path.Count==0&&Near(far,38,37)<=4,"waits by gate");

  s=Barracks();s.SetRally(s.Sites.Count-1,40,45);Check(s.ClearRally(s.Sites.Count-1)&&s.Sites[s.Sites.Count-1].Rally==-1&&!s.ClearRally(s.Sites.Count-1),"clear flag");
  var plain=Barracks();s.Hire();plain.Hire();Run(s,s.TrainTime+40);Run(plain,plain.TrainTime+40);
  Check(Spots(s)==Spots(plain),"cleared flag behaves like 0.15");

  s=Barracks();s.SetRally(s.Sites.Count-1,40,45);s.Hire();Run(s,s.TrainTime+5);var m=s.People.Last(u=>u.Soldier);
  foreach(var u in s.People)u.Selected=u==m;s.Command(30,45,-1);Run(s,250);
  Check(m.Path.Count==0&&Near(m,30,45)<=1,"manual order overrides flag");

  s=Barracks();s.SetRally(s.Sites.Count-1,40,45);s.Hire();s.Hire();Run(s,20);
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  s.Save(path);
  string xml=File.ReadAllText(path);Check(xml.Split(new[]{"<Rally>"},StringSplitOptions.None).Length==2,"only flagged barracks stores rally");
  var c=Settlement.Load(path);
  Check(c.Sites[c.Sites.Count-1].Rally==40+45*96,"flag saved");
  Run(s,2*s.TrainTime+300);Run(c,2*c.TrainTime+300);
  Check(Spots(s)==Spots(c)&&s.People.Where(u=>u.Soldier).All(u=>Near(u,40,45)<=1),"flag restored after load");
  File.WriteAllText(path,System.Text.RegularExpressions.Regex.Replace(xml,@"\s*<Rally>[^<]*</Rally>",""));
  var old=Settlement.Load(path);File.Delete(path);if(File.Exists(path+".bak"))File.Delete(path+".bak");
  Check(old.Sites.All(x=>x.Rally==-1),"old save without flags");
  plain=Barracks();plain.Hire();plain.Hire();Run(plain,20);
  Run(old,2*old.TrainTime+40);Run(plain,2*plain.TrainTime+40);
  Check(Spots(old)==Spots(plain),"old save trains like 0.15");
 }
 static void CancelHire(){
  var s=Barracks();int food=s.Food,wood=s.Wood;
  Check(!s.CancelHire()&&s.Food==food&&s.Wood==wood&&s.QueueSize==0&&s.Notice=="Черга найму порожня","cancel empty queue");
  s.Hire();Check(s.QueueSize==1&&s.Food==food-12&&s.Wood==wood-5,"one order");
  Run(s,20);food=s.Food;wood=s.Wood;
  Check(s.CancelHire()&&s.QueueSize==0&&s.Training==0&&s.Food==food+12&&s.Wood==wood+5,"cancel single order");
  Check(!s.CancelHire()&&s.Food==food+12&&s.Wood==wood+5,"repeat cancel without refund");
  Run(s,200);Check(s.Troops==0,"cancelled musketeer never appears");
  s=Barracks();for(int i=0;i<3;i++)s.Hire();Run(s,25);food=s.Food;wood=s.Wood;
  Check(s.QueueSize==3&&s.Training==25,"three orders");
  Check(s.CancelHire()&&s.QueueSize==2&&s.Training==25&&s.Food==food+12&&s.Wood==wood+5,"cancel last of three keeps progress");
  Check(s.CancelHire()&&s.QueueSize==1&&s.Training==25&&s.Food==food+24&&s.Wood==wood+10,"second cancel keeps progress");
  Run(s,s.TrainTime-25);Check(s.Troops==1&&s.QueueSize==0,"first musketeer on time");
  Run(s,300);Check(s.Troops==1,"cancelled orders never appear");
  s=Barracks();s.Hire();s.Hire();Run(s,15);
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  s.Save(path);var r=Settlement.Load(path);File.Delete(path);if(File.Exists(path+".bak"))File.Delete(path+".bak");
  food=r.Food;wood=r.Wood;
  Check(r.QueueSize==2&&r.Training==15&&r.CancelHire()&&r.QueueSize==1&&r.Training==15&&r.Food==food+12&&r.Wood==wood+5,"cancel after load");
  Run(r,r.TrainTime-15);Check(r.Troops==1&&r.QueueSize==0,"restored order trains");
  Run(r,300);Check(r.Troops==1,"cancelled order stays cancelled after load");
 }
 static string Wallet(Settlement s){return s.Hall+" "+s.Wood+" "+s.Stone+" "+s.Notice+" "+s.Log.Count;}
 static void HallRepair(){
  var s=Settlement.New();
  string before=Wallet(s);var q=s.QuoteRepair();
  Check(!q.Ready&&q.Reason=="Зала ціла — ремонт не потрібен"&&!s.RepairHall()&&s.Wood==120&&s.Stone==40,"full hall");
  s.Hall=300;before=Wallet(s);q=s.QuoteRepair();
  Check(q.Ready&&q.Amount==100&&q.Wood==10&&q.Stone==5&&Wallet(s)==before,"quote spends nothing");
  Check(s.RepairHall()&&s.Hall==400&&s.Wood==110&&s.Stone==35,"full payment");
  s.Hall=450;q=s.QuoteRepair();
  Check(q.Amount==50&&q.Wood==6&&q.Stone==3&&s.RepairHall()&&s.Hall==Settlement.HallMax&&s.Wood==104&&s.Stone==32,"started blocks are paid");
  s.Hall=481;Check(s.QuoteRepair().Amount==19&&s.QuoteRepair().Wood==2&&s.QuoteRepair().Stone==1,"single block");
  s.Hall=300;s.Wood=5;s.Stone=10;q=s.QuoteRepair();
  Check(q.Amount==40&&q.Wood==4&&q.Stone==2&&s.RepairHall()&&s.Hall==340&&s.Wood==1&&s.Stone==8,"partial payment by timber");
  s.Wood=50;s.Stone=3;Check(s.RepairHall()&&s.Hall==400&&s.Wood==44&&s.Stone==0,"partial payment by stone");
  before=Wallet(s);q=s.QuoteRepair();
  Check(!q.Ready&&q.Reason=="Бракує каменю для ремонту"&&!s.RepairHall()&&s.Hall==400&&s.Wood==44&&s.Stone==0,"no stone");
  s.Stone=10;s.Wood=1;Check(!s.RepairHall()&&s.Notice=="Бракує деревини для ремонту"&&s.Hall==400&&s.Wood==1&&s.Stone==10,"no timber");
  s.Wood=100;var hall=s.Sites[0];var foe=new Villager{X=hall.X+5,Y=hall.Y+6,Musket=true,Soldier=true};s.Raiders.Add(foe);
  Check(!s.RepairHall()&&s.Notice=="Ворог біля зали — ремонт неможливий"&&s.Hall==400&&s.Wood==100,"enemy within 8 cells");
  foe.X=hall.X+8;foe.Y=hall.Y;Check(!s.QuoteRepair().Ready,"enemy on the edge");
  foe.X=hall.X+7;foe.Y=hall.Y+5;Check(s.QuoteRepair().Ready,"enemy beyond 8 cells");
  foe.X=hall.X+1;s.Raiders.Remove(foe);Check(s.RepairHall()&&s.Hall==500,"repair after enemy leaves");
  s.Hall=260;s.Wood=30;s.Stone=4;
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  s.Save(path);var r=Settlement.Load(path);File.Delete(path);if(File.Exists(path+".bak"))File.Delete(path+".bak");
  var a=s.QuoteRepair();var b=r.QuoteRepair();
  Check(r.Hall==260&&a.Amount==b.Amount&&a.Wood==b.Wood&&a.Stone==b.Stone&&b.Amount==80,"repair after load");
  Check(r.RepairHall()&&r.Hall==340&&r.Wood==22&&r.Stone==0,"loaded repair pays");
 }
 // The swordsman needs no research, costs little and is the weakest soldier.
 static void Swordsmen(){
  var s=Settlement.New();s.Sites.Add(new Place{K=9,X=38,Y=34});s.Food=s.Wood=100;
  s.Hire();s.Recruit();Check(!s.Known(2)&&!s.Known(7)&&s.QueueSize==0,"spear and musket need research");
  int food=s.Food,wood=s.Wood;s.Draft();
  Check(s.QueueSize==1&&s.TrainingOrder=="W"&&s.Food==food-Settlement.SwordFood&&s.Wood==wood-Settlement.SwordWood,"swordsman without research");
  Check(s.CancelHire()&&s.Food==food&&s.Wood==wood&&s.QueueSize==0,"swordsman refund");
  s.Draft();
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  try{s.Save(path);s=Settlement.Load(path);}finally{File.Delete(path);}
  Check(s.TrainingOrder=="W"&&s.UnitName(s.NextUnit)=="Мечник","saved swordsman queue");
  Run(s,s.TrainTime+5);var u=s.People.Last(a=>a.Soldier);
  Check(u.Sword&&!u.Musket&&u.HP==Settlement.SwordHP&&u.MaxHP<100,"the weakest in health");
  try{s.Save(path);s=Settlement.Load(path);}finally{File.Delete(path);}
  Check(s.People.Count(a=>a.Sword&&a.HP==Settlement.SwordHP)==1,"saved swordsman");
  // Against the same tough raider the swordsman deals the least damage of all.
  int[] dealt=new int[3];
  for(int k=0;k<3;k++){
   var d=Settlement.New();foreach(int tech in new[]{2,7})d.Science[tech]=Settlement.Duration[tech];
   var hall=d.Sites[0];var me=new Villager{X=hall.X+8,Y=hall.Y+8,Soldier=true,Musket=k==2,Sword=k==0,HP=10000,MaxHP=10000};d.People.Add(me);
   var foe=new Villager{X=me.X+1,Y=me.Y,Soldier=true,Musket=true,HP=10000,MaxHP=10000,Guard=true};d.Raiders.Add(foe);
   Run(d,90);dealt[k]=10000-foe.HP;
  }
  Check(dealt[0]>0&&dealt[0]<dealt[1]&&dealt[0]<dealt[2],"the weakest blow: "+string.Join(",",dealt));
 }
 // God mode: all is known and free, buildings stand at once, and soldiers of both sides can be put down and fight.
 static void Sandbox(){
  var s=Settlement.Generate(1,11,Settlement.Rivers);s.Godlike();
  Check(s.Sandbox&&s.Learned&&Enumerable.Range(0,Settlement.Tech.Length).All(s.Known)&&s.Food==Settlement.Plenty,"sandbox knows all");
  foreach(var u in s.People)u.Selected=false;
  var hall=s.Sites[0];int bx=-1,by=-1;
  for(int r=6;r<30&&bx<0;r++)for(int i=-r;i<=r&&bx<0;i++)if(s.CanPlace(9,hall.X+i,hall.Y+r)){bx=hall.X+i;by=hall.Y+r;}
  Check(bx>=0&&s.Build(9,bx,by)&&s.Sites.Last().Ready,"building at once, without builders");
  s.Step();Check(s.Wood==Settlement.Plenty&&s.Stone==Settlement.Plenty,"stores stay full");
  int people=s.People.Count;
  Check(s.Spawn(0,hall.X,hall.Y+5)&&s.People.Count==people+1&&!s.People.Last().Soldier,"spawn a villager");
  Check(s.Spawn(3,hall.X,hall.Y+5)&&s.People.Last().Musket,"spawn a musketeer");
  var gun=s.People.Last();
  // A foe fifteen cells off, out of reach of the gun: he walks up and the fight begins.
  int fx=-1,fy=-1;
  for(int i=15;i<25&&fx<0;i++)foreach(int d in new[]{1,-1})if(s.Spawn(4,(int)gun.X+d*i,(int)gun.Y)){fx=(int)gun.X+d*i;fy=(int)gun.Y;break;}
  Check(fx>=0&&s.Raiders.Count==1&&s.Raiders[0].Sword&&s.Raiders[0].Origin==Settlement.GodFoe,"spawn a foe");
  var foe=s.Raiders[0];double far=(foe.X-gun.X)*(foe.X-gun.X)+(foe.Y-gun.Y)*(foe.Y-gun.Y);
  Run(s,30);Check((foe.X-gun.X)*(foe.X-gun.X)+(foe.Y-gun.Y)*(foe.Y-gun.Y)<far,"the foe goes for the soldier");
  Run(s,600);Check(s.Raiders.Count==0&&s.People.Contains(gun)&&s.Waves==0,"they fight: the gun wins, no raid counted");
  int water=Enumerable.Range(0,Settlement.W*Settlement.H).First(c=>Settlement.Water(c%Settlement.W,c/Settlement.W)&&Settlement.Water(c%Settlement.W+1,c/Settlement.W));
  Check(s.Spawn(Settlement.SpawnFrigate,water%Settlement.W,water/Settlement.W)&&s.Fleet.Count==1,"spawn a frigate");
  Check(!s.Spawn(Settlement.SpawnFrigate,hall.X,hall.Y+5),"no frigate on land");
  int sites=s.Sites.Count,tx=-1;
  for(int i=5;i<20&&tx<0;i++)if(s.Spawn(Settlement.SpawnCorsair+1,hall.X-i,hall.Y-6))tx=hall.X-i;
  Check(tx>=0&&s.Sites.Count==sites+1&&s.Sites.Last().K==3,"spawn a tree");
  Check(s.Spawn(Settlement.SpawnRemove,tx,hall.Y-6)&&!s.Exists(s.Sites.Last()),"remove the tree");
  Check(s.Spawn(Settlement.SpawnRemove,water%Settlement.W,water/Settlement.W)&&s.Fleet.Count==0,"remove the frigate");
  Check(s.Spawn(Settlement.SpawnRemove,(int)Math.Round(gun.X),(int)Math.Round(gun.Y))&&!s.People.Contains(gun),"remove the soldier");
  int barracks=s.Sites.FindIndex(a=>a.K==9);
  Check(s.Spawn(Settlement.SpawnRemove,bx,by)&&s.Sites[barracks].K==Settlement.Razed,"remove the building: "+s.Notice);
  var plain=Settlement.Generate(1,11,Settlement.Rivers);Check(!plain.Spawn(0,hall.X,hall.Y+5),"no spawning outside the sandbox");
 }
 // The idle villagers are called to the camp, and they are selected for the next order.
 static void Gather(){
  var s=Settlement.New();var hall=s.Sites[0];
  foreach(var u in s.People)u.Selected=false;
  var busy=s.People[0];busy.Selected=true;s.Command(hall.X,hall.Y,s.Sites.FindIndex(a=>a.K==4));
  foreach(var u in s.People.Skip(1)){u.X=hall.X+12;u.Y=hall.Y+12;}
  s.People.Add(new Villager{X=hall.X+12,Y=hall.Y+12,Soldier=true});
  int idle=s.People.Count(u=>!u.Soldier&&s.WorkGroup(u)==Settlement.Duty.Idle);
  Check(idle>=2&&s.Gather()==idle,"idle villagers called");
  Check(s.People.All(u=>u.Selected==(!u.Soldier&&u!=busy)),"only they are selected");
  Run(s,200);
  Check(s.People.Where(u=>u.Selected).All(u=>Math.Abs(u.X-hall.X)<8&&Math.Abs(u.Y-hall.Y)<10),"they come to the camp");
  foreach(var u in s.People)if(!u.Soldier){u.Selected=true;}s.Command(hall.X,hall.Y,s.Sites.FindIndex(a=>a.K==4));
  Check(s.Gather()==0&&s.Notice.StartsWith("Вільних мирних немає"),"nobody idle");
 }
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
 int all=s.People.Count,folk=all-s.Troops,army=s.Troops;
 s.All();s.Dismiss();Check(army>1&&s.People.Count==all&&s.Troops==army,"workers selected, nobody dismissed");
 s.People.First(u=>u.Soldier).Selected=true;
 s.Dismiss();Check(s.People.Count==all-1&&s.Troops==army-1&&s.Selected==folk,"mixed selection keeps workers");
 s.Muster();s.Dismiss();Check(s.Troops==0&&s.People.Count==folk,"dismissed");
 GateExit();
 Swordsmen();
 Sandbox();
 Gather();
 RallyAndHistory();
 RallyPoints();
 Formations();
 CancelHire();
 HallRepair();
 return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}

