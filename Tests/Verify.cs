using System;
using System.Linq;
using FoE;
class Verify {
 static void Check(bool b){if(!b)throw new Exception("failed");}
 static Valley New(int n){var v=new Valley(128,96,61,66,new[]{46,49,80,81},n);TerrainPlan.Create(v,new[]{new[]{16,48},new[]{111,48}});v.Spawn(19,48);return v;}
 static void Run(Valley v,int steps){
  for(int i=0;i<steps && v.Orders.Any();i++){
   v.Step();
   for(int u=0;u<v.Units.Length;u++){
    int p=v.Units[u],b=v.Previous[u];
    Check(v.Walk(p)&&v.At[p]==u&&Math.Abs(p%v.W-b%v.W)+Math.Abs(p/v.W-b/v.W)<=1);
   }
  }
 }
 static int Main(){try{Tests();return 0;}catch(Exception ex){Console.WriteLine(ex);return 1;}} static void Tests(){
  foreach(int n in new[]{1,8,36,100,1000}){
   var v=New(n);Check(v.Move(95,48,(int)Math.Ceiling(Math.Sqrt(n))));Run(v,900);
   Console.WriteLine("n={0} ticks={1} on east={2} pending={3}",n,v.Steps,v.Units.Count(p=>p%128>66),v.Orders.Count());
   Check(!v.Orders.Any()&&v.Units.All(p=>p%128>66));
  }
  var a=New(100);Check(a.Toggle(0)&&a.Toggle(1));Check(a.Move(95,48,10));Run(a,10);Check(a.Stalled);
  Check(a.Toggle(1));Run(a,500);Check(!a.Orders.Any()&&a.Units.All(p=>p%128>66));Console.WriteLine("block + detour OK");
  Check(a.Move(25,48,10));Run(a,40);Check(a.Move(103,21,10));Run(a,500);Check(!a.Orders.Any()&&a.Units.All(p=>p%128>=95));Console.WriteLine("retarget OK");
  var b=New(36);Check(b.Move(88,50,6));Run(b,10);
  for(int i=0;i<18;i++)b.Selected[i]=false;
  Check(b.Move(20,20,6));Run(b,400);Check(!b.Orders.Any());Console.WriteLine("split OK");
 }
}





