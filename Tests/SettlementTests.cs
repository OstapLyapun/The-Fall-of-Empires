using System;
using System.IO;
using System.Linq;
using FoE;
class VillageTest {
 static void Check(bool result,string name){if(!result)throw new Exception("FAIL "+name);Console.WriteLine("OK "+name);}
 static void Run(Settlement s,int n){for(int i=0;i<n;i++)s.Step();}
 static int Main(){
 try{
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
  s.Study(1);Run(s,200);s.Study(2);Run(s,250);int pop=s.People.Count;s.Recruit();
  Check(s.Troops==1&&s.People.Count==pop,"recruitment");
  s.All();int free=Enumerable.Range(0,Settlement.W*Settlement.H).Where(p=>s.Fit(p%96,p/96)).OrderBy(p=>Math.Abs(p%96-29)+Math.Abs(p/96-35)).First();Console.WriteLine("closest plot "+free%96+","+free/96);Check(s.Build(2,free%96,free/96),"warehouse order "+s.Notice);Run(s,10);
  string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
  try{s.Save(path);var t=Settlement.Load(path);Check(t.Sites.Last().Work==s.Sites.Last().Work&&t.Troops==1&&t.Known(2),"restore");Run(t,250);Check(t.Sites.Last().Ready,"warehouse after restore");}finally{if(File.Exists(path))File.Delete(path);}
  return 0;
 }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}



