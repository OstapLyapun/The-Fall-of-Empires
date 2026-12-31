using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using FoE;
class DiplomacyTests {
 static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("OK "+msg);}
 static bool Run(Settlement s,int ticks){bool ok=true;while(ticks-->0){s.Step();ok&=s.Towns.All(t=>t.Stock>=0&&t.Stock<=100&&t.Reserve>=0);}return ok;}
 static string Sign(Settlement s){
    return s.Tick+" "+s.Food+" "+s.Wood+" "+s.Stone+" "+s.People.Count+" "+s.Raiders.Count+" "+s.Hall+" "+s.Log.LastOrDefault()+" "+
        string.Join("|",s.Towns.Select(t=>t.Status+","+t.Stock+","+t.Level+","+t.Reserve+","+t.Walls+","+t.Losses+","+t.Next+","+t.Think+","+t.OfferUntil+","+t.Siege));
 }
 static Settlement Reload(Settlement s,bool legacy){
    string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
    s.Save(path);
    if(legacy)File.WriteAllText(path,Regex.Replace(File.ReadAllText(path),@"\s*<(Walls|Losses|Think|OfferUntil|Offer)>[^<]*</\1>",""));
    var b=Settlement.Load(path);File.Delete(path);File.Delete(path+".bak");return b;
 }
 static void Army(Settlement s,int n){for(int i=0;i<n;i++)s.People.Add(new Villager{X=8+i%3,Y=30+i/3,Soldier=true,Musket=true});}
 static string Purse(Settlement s,Town t){return s.Food+" "+s.Wood+" "+s.Stone+" "+t.Stock+" "+t.TradeAfter+" "+s.Notice+" "+s.Log.Count;}
 static void Refused(Settlement s,Town t,int offer,string reason,string name){
  string before=Purse(s,t);var q=s.QuoteExchange(t,offer);
  Check(!q.Ready&&q.Reason==reason&&Purse(s,t)==before,name+" quote");
  string money=s.Food+" "+s.Wood+" "+s.Stone+" "+t.Stock+" "+t.TradeAfter;
  Check(!s.Exchange(t,offer)&&s.Notice==reason&&s.Food+" "+s.Wood+" "+s.Stone+" "+t.Stock+" "+t.TradeAfter==money,name+" exchange matches");
 }
 static string Book(Town t){return string.Join(";",t.Trades.Select(x=>x.Tick+","+x.Offer+","+x.Gave+","+x.Paid+","+x.Got+","+x.Received));}
 static void History(){
  var s=Settlement.New();var a=s.Towns[0];var b=s.Towns[1];s.Food=s.Wood=1000;
  Check(a.Trades.Count==0&&b.Trades.Count==0,"empty history");
  var ticks=new System.Collections.Generic.List<int>();
  for(int i=0;i<12;i++){b.Stock=50;ticks.Add(s.Tick);Check(s.Exchange(b,i%3),"trade "+i);Run(s,Settlement.MarketDelay);}
  Check(b.Trades.Count==Settlement.TradeHistory&&b.Trades.Select(x=>x.Tick).SequenceEqual(ticks.Skip(2)),"keeps last 10 oldest first");
  var last=b.Trades.Last();
  Check(last.Offer==2&&last.Gave=="Їжа"&&last.Paid==15&&last.Got=="Камінь"&&last.Received==6,"stone trade recorded");
  Check(b.Trades[b.Trades.Count-2].Got=="Деревина"&&b.Trades[b.Trades.Count-2].Received==12&&b.Trades[b.Trades.Count-3].Gave=="Деревина"&&b.Trades[b.Trades.Count-3].Got=="Їжа","timber and food trades recorded");
  Check(a.Trades.Count==0,"other town untouched");
  a.Stock=50;Check(s.Exchange(a,1)&&a.Trades.Count==1&&b.Trades.Count==10&&a.Trades[0].Tick==s.Tick,"independent towns");
  string book=Book(b);
  b.Stock=50;b.TradeAfter=s.Tick+100;s.QuoteExchange(b,0);Check(!s.Exchange(b,0)&&Book(b)==book,"refused trade not recorded");
  Run(s,Settlement.MarketDelay);b.Stock=0;s.QuoteExchange(b,1);Check(!s.Exchange(b,1)&&Book(b)==book,"quote and empty stock not recorded");
  b.Stock=50;s.Wood=5;Check(!s.Exchange(b,0)&&Book(b)==book,"player shortage not recorded");
  s.Wood=1000;s.Negotiate(b,Treaty.Ally);Check(s.Exchange(b,0)&&b.Trades.Last().Paid==12&&b.Trades.Last().Received==12,"ally discount recorded");
  string allied=Book(b);s.Negotiate(b,Treaty.Peace);s.Negotiate(a,Treaty.War);
  Check(Book(b)==allied&&b.Trades.Take(9).All(x=>x.Paid==15)&&a.Trades.Count==1,"treaty changes keep history");
  var c=Reload(s,false);
  Check(Book(c.Towns[0])==Book(a)&&Book(c.Towns[1])==Book(b),"history saved");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  s.Save(path);File.WriteAllText(path,Regex.Replace(File.ReadAllText(path),@"\s*<Trades>.*?</Trades>|\s*<Trades\s*/>","",RegexOptions.Singleline));
  var old=Settlement.Load(path);File.Delete(path);if(File.Exists(path+".bak"))File.Delete(path+".bak");
  Check(old.Towns.All(x=>x.Trades.Count==0),"old save without history");
  var ob=old.Towns[1];Run(old,Settlement.MarketDelay);ob.Stock=50;
  Check(old.Exchange(ob,1)&&ob.Trades.Count==1,"old save records new trades");
  for(int i=0;i<5;i++)b.Trades.Add(new Trade{Tick=i,Offer=0,Gave="Деревина",Paid=15,Got="Їжа",Received=12});
  b.Trades.Insert(0,new Trade{Tick=-1,Offer=7});
  var trimmed=Reload(s,false).Towns[1];
  Check(trimmed.Trades.Count==10&&trimmed.Trades.All(x=>x.Offer>=0&&x.Offer<Settlement.Offers)&&trimmed.Trades.Last().Tick==4,"overlong history trimmed on load");
 }
 static void Quotes(){
  int[] gain={12,12,6};string[] get={"їжі","деревини","каменю"};
  foreach(bool ally in new[]{false,true})for(int offer=0;offer<3;offer++){
   var s=Settlement.New();var t=s.Towns[1];s.Wood=200;
   if(ally)s.Negotiate(t,Treaty.Ally);
   string before=Purse(s,t);var q=s.QuoteExchange(t,offer);
   string name=(ally?"ally ":"peace ")+offer;
   Check(q.Ready&&q.Reason==null&&q.Wait==0&&q.Cost==(ally?12:15)&&q.Gain==gain[offer]&&q.Get==get[offer]&&q.Pay==(offer==0?"деревини":"їжі"),name+" quote");
   Check(Purse(s,t)==before,name+" quote changes nothing");
   int food=s.Food,wood=s.Wood,stone=s.Stone,stock=t.Stock;
   Check(s.Exchange(t,offer),name+" exchange");
   Check(s.Food-food==(offer==0?q.Gain:-q.Cost)&&s.Wood-wood==(offer==0?-q.Cost:offer==1?q.Gain:0)&&s.Stone-stone==(offer==2?q.Gain:0)&&t.Stock==stock-Settlement.MarketStock,name+" forecast matches result");
   Check(s.Notice.EndsWith("Отримано "+q.Gain+" "+q.Get),name+" message");
  }
  var w=Settlement.New();var a=w.Towns[0];
  Check(w.QuoteExchange(a,0).Ready,"peace market open");
  w.Negotiate(a,Treaty.War);Refused(w,a,0,"Торгівля можлива в мирі або союзі","war");
  w.Negotiate(a,Treaty.Truce);Refused(w,a,1,"Торгівля можлива в мирі або союзі","truce");
  Refused(w,a,Settlement.Offers,"Невідомий вид обміну","unknown offer");
  var p=Settlement.New();var b=p.Towns[1];
  p.Wood=14;Refused(p,b,0,"Бракує деревини","player short of timber");
  p.Food=14;Refused(p,b,1,"Бракує їжі","player short of food for timber");Refused(p,b,2,"Бракує їжі","player short of food for stone");
  p.Wood=p.Food=200;b.Stock=Settlement.MarketStock-1;Refused(p,b,0,"Місту бракує запасів для обміну","town short of stock");
  b.Stock=50;Check(p.Exchange(b,0),"trade starts countdown");
  var q2=p.QuoteExchange(b,1);Check(q2.Wait==Settlement.MarketDelay&&q2.WaitSeconds==20&&q2.Cost==15&&q2.Gain==12,"countdown 20 s");
  Refused(p,b,1,"Дочекайтеся наступного обміну","waiting");
  Run(p,55);q2=p.QuoteExchange(b,1);Check(q2.Wait==145&&q2.WaitSeconds==15,"countdown runs");
  Run(p,144);Check(p.QuoteExchange(b,1).Wait==1&&!p.QuoteExchange(b,1).Ready,"one tick left");
  Run(p,1);q2=p.QuoteExchange(b,1);int pw=p.Wood;
  Check(q2.Ready&&q2.Wait==0&&p.Exchange(b,1)&&p.Wood==pw+q2.Gain,"exchange after countdown");
 }
 static void Calm(Town t){t.Level=3;t.Reserve=5;t.Walls=1;t.Stock=100;}
 static int Ticks(Settlement s,Town t,int n){int start=s.Tick;Run(s,n);return t.Trades.Count(x=>x.Tick>start);}
 static void Deals(){
  var s=Settlement.New();var a=s.Towns[0];var b=s.Towns[1];Calm(a);Calm(b);s.Food=s.Wood=500;Army(s,3);
  Check(a.DealOffer==-1&&b.DealOffer==-1,"no deals by default");
  Check(!s.SetDeal(b,Settlement.Offers,0)&&!s.SetDeal(b,0,-1)&&!s.CancelDeal(b)&&b.DealOffer==-1,"invalid deal refused");
  int logs=s.Log.Count;
  Check(s.SetDeal(b,0,100)&&b.DealOffer==0&&b.DealKeep==100&&b.DealNext==s.Tick+Settlement.MarketDelay&&s.Log.Count==logs+1,"deal set");
  Check(Ticks(s,b,Settlement.MarketDelay-1)==0,"first exchange waits MarketDelay");
  int wood=s.Wood,food=s.Food;
  Check(Ticks(s,b,1)==1&&s.Wood==wood-15&&s.Food==food+12&&b.Trades.Last().Tick==s.Tick,"first exchange through Exchange");
  Check(Ticks(s,b,Settlement.MarketDelay-1)==0&&Ticks(s,b,1)==1,"repeats every MarketDelay");
  Check(a.Trades.Count==0&&a.DealOffer==-1,"other town untouched");
  Check(s.SetDeal(a,2,50)&&a.DealOffer==2&&b.DealOffer==0,"independent deals");
  Run(s,Settlement.MarketDelay);Check(a.Trades.Count==1&&a.Trades[0].Got=="Камінь"&&a.Trades[0].Paid==15,"second town trades stone");
  s.Negotiate(b,Treaty.Ally);Run(s,Settlement.MarketDelay);Check(b.Trades.Last().Paid==12,"ally price");
  // Manual trade moves the timer; the deal waits for it.
  Run(s,Settlement.MarketDelay-1);Check(s.SetDeal(b,0,100)&&b.DealNext==s.Tick+Settlement.MarketDelay,"deal renewed");
  Run(s,1);Check(s.Exchange(b,1),"manual trade");int manual=s.Tick;
  Check(Ticks(s,b,Settlement.MarketDelay-1)==0&&Ticks(s,b,1)==1&&b.Trades.Last().Tick==manual+Settlement.MarketDelay&&b.Trades.Last().Offer==0,"deal waits after manual trade");
  // Keep the limit and stay silent while blocked.
  logs=s.Log.Count;Check(s.CancelDeal(a)&&a.DealOffer==-1&&s.Log.Count==logs+1&&!s.CancelDeal(a),"cancel deal");
  Check(Ticks(s,a,1000)==0,"cancelled deal stops");
  s.Negotiate(b,Treaty.Peace);Check(b.DealOffer==0,"leaving alliance keeps deal");
  s.Wood=114;b.DealKeep=100;s.Log.Clear();
  Check(Ticks(s,b,1000)==0&&s.Wood==114&&s.Log.All(l=>!l.Contains(b.Name))&&!s.Notice.Contains(b.Name),"limit blocks silently");
  s.Wood=115;Check(Ticks(s,b,Settlement.DealRetry)==1&&s.Wood==100,"trade down to the limit");
  Check(Ticks(s,b,1000)==0&&s.Wood==100,"never below the limit");
  s.Wood=500;b.Stock=0;Check(Ticks(s,b,Settlement.DealRetry)==0,"town stock blocks silently");b.Stock=100;
  Run(s,Settlement.DealRetry);
  s.Paused=true;int tick=s.Tick;int count=Ticks(s,b,1000);s.Paused=false;
  Check(s.SetDeal(a,2,50),"deal again");
  Check(s.Tick==tick&&count==0,"pause stops deals");
  // Save, reload and compare; then an old file without deals.
  var c=Reload(s,false);Check(c.Towns[1].DealOffer==0&&c.Towns[1].DealKeep==100&&c.Towns[1].DealNext==b.DealNext&&c.Towns[0].DealOffer==2,"deal saved");
  Run(s,700);Run(c,700);Check(Sign(s)==Sign(c)&&Book(s.Towns[1])==Book(c.Towns[1]),"same trades after load");
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  s.Save(path);File.WriteAllText(path,Regex.Replace(File.ReadAllText(path),@"\s*<Deal(Offer|Keep|Next)>[^<]*</Deal\1>",""));
  var old=Settlement.Load(path);File.Delete(path);if(File.Exists(path+".bak"))File.Delete(path+".bak");
  Check(old.Towns.All(x=>x.DealOffer==-1),"old save without deals");
  Check(Ticks(old,old.Towns[1],1000)==0,"old save trades nothing on its own");
  // Cancel, war and capture.
  s.Negotiate(b,Treaty.War);s.Step();
  Check(b.DealOffer==-1&&s.Log.Last().Contains("скасовано через війну")&&!s.SetDeal(b,0,0),"war cancels deal");
  s.Negotiate(b,Treaty.Truce);s.Negotiate(b,Treaty.Peace);
  Check(Ticks(s,b,1000)==0&&b.DealOffer==-1,"peace does not restore deal");
  Check(a.DealOffer==2,"other deal survives war");a.Status=Treaty.Owned;s.Step();
  Check(a.DealOffer==-1&&s.Log.Last().Contains("місто захоплено"),"capture cancels deal");
 }
 static int Main(){
 try{
 var s=Settlement.New();var a=s.Towns[0];var b=s.Towns[1];
 Check(Run(s,2500)&&s.Towns.All(t=>t.Status==Treaty.Peace&&t.Level==3)&&s.Raiders.Count==0,"peaceful growth");
 Check(s.Proposal(a)==null&&s.Proposal(b)==null,"no offers in calm peace");

 s=Settlement.New();a=s.Towns[0];b=s.Towns[1];
 a.Level=b.Level=3;a.Reserve=b.Reserve=5;s.Wood=200;s.Negotiate(b,Treaty.Ally);s.Tick=Settlement.Calm-50;
 Check(Run(s,100)&&a.Status==Treaty.War&&b.Status==Treaty.Ally,"strong neighbour declares war, ally stays");
 Check(Run(s,250)&&s.Raiders.Any(e=>e.Origin==1&&!e.Guard),"strong neighbour attacks");

 s=Settlement.New();a=s.Towns[0];b=s.Towns[1];Army(s,9);
 s.Negotiate(a,Treaty.War);
 Check(Run(s,1500)&&!s.Raiders.Any(e=>e.Origin==1),"weak neighbour holds back");
 Check(a.Walls>0&&a.Reserve>=s.Garrison(a)&&a.Reserve>0,"weak neighbour fortifies and keeps garrison");
 Check(s.Proposal(a)==null,"no truce without losses");
 a.Losses=2+a.Level;
 int tick=s.Tick;while(s.Proposal(a)==null&&s.Tick<tick+300)s.Step();
 Check(s.Proposal(a)==Treaty.Truce&&s.Tick%100==0,"truce offer after losses");
 Check(s.Accept(a)&&a.Status==Treaty.Truce&&s.Proposal(a)==null,"truce accepted");
 tick=s.Tick;while(s.Proposal(a)==null&&s.Tick<tick+450)s.Step();
 Check(s.Proposal(a)==Treaty.Peace&&s.Tick-tick>=200,"peace offer after pause");
 Check(s.Accept(a)&&a.Status==Treaty.Peace&&a.Losses==0,"peace accepted");

 s=Settlement.New();a=s.Towns[0];b=s.Towns[1];
 s.Negotiate(a,Treaty.War);Run(s,100);
 Check(s.Proposal(b)==Treaty.Ally&&s.Proposal(a)==null,"alliance offer against common enemy");
 Check(s.Reject(b)&&s.Proposal(b)==null&&!s.Reject(b),"alliance rejected");
 tick=s.Tick;while(s.Proposal(b)==null&&s.Tick<tick+1000)s.Step();
 Check(s.Tick-tick>=400&&s.Proposal(b)==Treaty.Ally,"pause before new offer");
 s.Wood=10;Check(!s.Accept(b)&&b.Status==Treaty.Peace&&s.Proposal(b)==Treaty.Ally,"alliance needs timber");
 s.Wood=100;Check(s.Accept(b)&&b.Status==Treaty.Ally&&s.Wood==75,"alliance accepted");
 Check(!s.Accept(b)&&s.Proposal(b)==null,"offer used");
 Run(s,Settlement.OfferTime+100);Check(s.Proposal(a)==null,"enemy offers nothing while strong");

 s=Settlement.New();a=s.Towns[0];b=s.Towns[1];Army(s,4);
 s.Negotiate(a,Treaty.War);Run(s,700);
 var c=Reload(s,false);Run(s,2500);Run(c,2500);
 Check(Sign(s)==Sign(c),"same result after load");
 var old=Reload(c,true);Check(old.Towns.All(t=>t.Walls==0&&t.Losses==0&&t.OfferUntil==0)&&old.Proposal(old.Towns[1])==null,"0.10 save without AI fields");
 Check(Run(old,500),"0.10 save keeps running");
 s=Settlement.New();Army(s,8);Run(s,100);a=s.Towns[0];b=s.Towns[1];
 Check(s.Proposal(a)==Treaty.Ally&&s.Proposal(b)==Treaty.Ally,"simultaneous offers");
 s.Paused=true;Run(s,400);Check(s.Tick==100&&s.Proposal(a)==Treaty.Ally,"paused offer");
 s.Paused=false;s=Reload(s,false);a=s.Towns[0];b=s.Towns[1];
 Check(s.Accept(a)&&s.Proposal(b)==null,"second alliance cancelled");
 s.Negotiate(a,Treaty.Peace);
 Check(!s.Accept(b),"old offer cannot return");
 s=Settlement.New();a=s.Towns[0];s.Negotiate(a,Treaty.War);s.Negotiate(a,Treaty.Truce);
 Run(s,200);Check(s.Proposal(a)==Treaty.Peace&&a.OfferUntil==a.Until,"peace cannot outlast truce");
 Run(s,250);Check(s.Proposal(a)==null&&!s.Accept(a)&&a.Status==Treaty.War,"expired peace");
 s=Settlement.New();a=s.Towns[0];b=s.Towns[1];s.Negotiate(a,Treaty.War);Run(s,400);
 Check(!s.Accept(b)&&!s.Reject(b)&&b.Status==Treaty.Peace,"expired alliance");
 Quotes();
 History();
 Deals();
 return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}
