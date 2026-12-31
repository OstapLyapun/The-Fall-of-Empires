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
 return 0;
 }catch(Exception ex){Console.WriteLine(ex);return 1;}
 }
}
