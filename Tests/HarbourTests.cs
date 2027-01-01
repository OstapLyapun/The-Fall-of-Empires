using System;
using System.IO;
using System.Linq;
using FoE;
class HarbourTests {
 static void Check(bool ok,string message){if(!ok){Console.WriteLine(message);Environment.Exit(1);}}
 static void Main(){
    for(int land=0;land<5;land++){
        var s=Settlement.Generate(0,42,land);
        s.All();
        const int k=Settlement.Port;
        int w=Settlement.W,h=Settlement.H;
        int found=-1,nearest=int.MaxValue;
        for(int y=3;y<h-3;y++)for(int x=3;x<w-3;x++){
            int d=Settlement.Distance(x,y,s.Sites[0]);
            if(d<nearest&&s.CanPlace(k,x,y)){found=x+y*w;nearest=d;}
        }
        Check(found>=0,"no coast on "+land);
        int px=found%w,py=found/w;
        int inland=Enumerable.Range(0,w*h).First(i=>s.Fit(i%w,i/w)&&!Settlement.Shore(i%w,i/w));
        int water=Enumerable.Range(0,w*h).First(i=>Settlement.Water(i%w,i/w));
        int wood=s.Wood,stone=s.Stone;
        foreach(int i in new[]{inland,water}){
            Check(!s.CanPlace(k,i%w,i/w)&&!s.Build(k,i%w,i/w),"off shore");
            Check(s.Wood==wood&&s.Stone==stone,"charged on failure");
        }
        Check(s.Build(k,px,py),"build "+s.Notice);
        var a=s.Sites.Last();
        Check(a.K==k&&!a.Ready&&wood-s.Wood==60&&stone-s.Stone==20,"foundation");
        Check(!s.CanPlace(k,px,py),"overlap");
        for(int tick=0;tick<2000&&!a.Ready;tick++)s.Step();
        Check(a.Ready,"unreachable "+land);
        string path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".xml");
        try{
            s.Save(path);s=Settlement.Load(path);
            int i=s.Sites.FindIndex(p=>p.K==k);
            Check(i>=0&&s.Sites[i].Ready&&Settlement.PortFacing(px,py)>=0,"restore");
            Check(s.Demolish(i)&&s.CanPlace(k,px,py),"demolition");
        }finally{File.Delete(path);}
        Console.WriteLine("ok "+land);
    }
 }
}
