using System;
using System.Collections.Generic;
using System.Linq;
namespace FoE {
 // Five kinds of world. Each is one continuous field, Land(x, y): how far a point in map cells lies
 // inside dry land, negative under water. The cells, the painted coast, the grass and the hills
 // all read it, so the logic and the picture agree. Fords are sand bars raised across the water wherever
 // some land could not be walked to from the camp, so every shore can be reached outside winter too.
 // Worlds of the classic river frame (old saves, tests) keep Landform -1.
 public partial class Settlement {
    public static readonly string[] Landforms={"Середземномор’я","Суша","Острови","Ріки","Континент"};
    public const int Mediterranean=0,Plains=1,Islands=2,Rivers=3,Continent=4;
    [System.ComponentModel.DefaultValue(-1)] public int WorldLand=-1;
    public static int Landform=-1;
    // Where raiders gather before a march: the far bank of the central ford in the classic valley.
    public static int GateX=57;
    // The camp's spot in a generated world of this kind.
    public static int HomeX,HomeY;
    static int landSeed;
    static bool[] wet;
    // Ellipses of sea (Mediterranean, bays), of lakes or of islands: centre, radii.
    static readonly List<double[]> basins=new List<double[]>(),isles=new List<double[]>();
    static readonly List<double[]> fords=new List<double[]>();
    // A river winding from north to south, and branches from the west and east edges into it.
    static double riverX,riverP,riverQ,westY,eastY,branchP,springY;static bool fromSouth;
    static double Hash(int x,int y,int salt){
        uint h=(uint)(x*374761393+y*668265263+(landSeed*31+salt)*1442695041);h=(h^(h>>13))*1274126177u;h^=h>>16;
        return (h&0xffff)/65535.0;
    }
    static double Smooth(double x,double y,int salt){
        int i=(int)Math.Floor(x),j=(int)Math.Floor(y);double u=x-i,v=y-j;
        u=u*u*(3-2*u);v=v*v*(3-2*v);
        double a=Hash(i,j,salt)+(Hash(i+1,j,salt)-Hash(i,j,salt))*u,b=Hash(i,j+1,salt)+(Hash(i+1,j+1,salt)-Hash(i,j+1,salt))*u;
        return a+(b-a)*v;
    }
    // Rough noise in -1..1.
    static double Fbm(double x,double y,int salt){return 2*(.55*Smooth(x,y,salt)+.3*Smooth(2*x,2*y,salt+1)+.15*Smooth(4*x,4*y,salt+2))-1;}
    // Distance into an ellipse, in cells of its smaller radius: positive inside.
    static double Inside(double x,double y,double[] e){
        double dx=(x-e[0])/e[2],dy=(y-e[1])/e[3];return (1-Math.Sqrt(dx*dx+dy*dy))*Math.Min(e[2],e[3]);
    }
    static double Segment(double x,double y,double[] f){
        double ax=f[2]-f[0],ay=f[3]-f[1],t=Math.Max(0,Math.Min(1,((x-f[0])*ax+(y-f[1])*ay)/Math.Max(1e-9,ax*ax+ay*ay)));
        double dx=x-f[0]-ax*t,dy=y-f[1]-ay*t;return Math.Sqrt(dx*dx+dy*dy);
    }
    public static double RiverAt(double y){return riverX+2.5*Math.Sin(y*.11+riverP)+1.2*Math.Sin(y*.27+riverQ);}
    static double Branch(double x,double y0){return y0+2*Math.Sin(x*.15+branchP);}
    public static double Land(double x,double y){
        double n=Fbm(x/9,y/9,1);
        // The coast wanders: shapes are drawn in slightly warped coordinates.
        double wx=x+3.5*Fbm(x/13,y/13,3),wy=y+3.5*Fbm(x/13,y/13,4),v;
        switch(Landform){
        case Mediterranean:
            v=-Math.Max(Inside(wx,wy,basins[0]),Inside(wx,wy,basins[1]))+3*n;
            foreach(var e in isles)v=Math.Max(v,Inside(wx,wy,e)+n);
            break;
        case Plains:
            v=7+2*n;
            foreach(var e in basins)v=Math.Min(v,-Inside(wx,wy,e)+n);
            break;
        case Islands:
            v=-6;
            foreach(var e in isles)v=Math.Max(v,Inside(wx,wy,e)+2.2*n);
            break;
        case Rivers:{
            double c=RiverAt(y);
            v=Math.Abs(x-c)-2.6;
            v=Math.Min(v,Math.Abs(y-Branch(x,westY))-1.8+Math.Max(0,x-RiverAt(westY)));
            v=Math.Min(v,Math.Abs(y-Branch(x,eastY))-1.8+Math.Max(0,RiverAt(eastY)-x));
            v+=.5*n;break;}
        default:{
            // A rounded coast that wanders in long capes and bights.
            double ex=Math.Min(wx,W-wx),ey=Math.Min(wy,H-wy),round=Math.Min(W,H)*.34;
            double edge=ex<round&&ey<round?round-Math.Sqrt((round-ex)*(round-ex)+(round-ey)*(round-ey)):Math.Min(ex,ey);
            v=edge-Math.Min(W,H)*.08+2.5*n+5*Fbm(x/20,y/20,7);
            foreach(var e in basins)v=Math.Min(v,-Inside(wx,wy,e)+n);
            // A river from a lake inland out to the northern or the southern sea.
            double c=RiverAt(y);
            v=Math.Min(v,Math.Abs(x-c)-2+Math.Max(0,fromSouth?springY-y:y-springY)*2+.4*n);
            double lx=x-RiverAt(springY),ly=y-springY;v=Math.Min(v,Math.Sqrt(lx*lx+ly*ly)-3.6+n);
            break;}
        }
        foreach(var f in fords)v=Math.Max(v,1.3-Segment(x,y,f));
        return v;
    }
    static bool WetAt(int x,int y){return x<0||y<0||x>=W||y>=H?Land(x,y)<0:wet[x+y*W];}
    // Lays out a world of the current kind and size from its seed: the shapes, the fords that join every
    // piece of land to the camp, the camp itself, the raiders' gate and the training field.
    static void Shape(int seed){
        landSeed=seed;basins.Clear();isles.Clear();fords.Clear();
        // Nearby seeds give System.Random nearly the same first numbers, so the seed is mixed first.
        uint mix=(uint)seed*2654435761u^(uint)(Landform+1)*40503u;mix^=mix>>15;mix*=2246822519u;mix^=mix>>13;
        var rng=new Random((int)(mix&0x7fffffff));
        Func<double,double,double> r=(a,b)=>a+rng.NextDouble()*(b-a);
        riverX=W*r(.44,.48);riverP=r(0,6.3);riverQ=r(0,6.3);branchP=r(0,6.3);
        westY=H*r(.74,.82);eastY=H*r(.18,.26);
        if(rng.Next(2)==0){double t=westY;westY=H-eastY;eastY=H-t;}
        fromSouth=rng.Next(2)==0;springY=H*(fromSouth?r(.4,.5):r(.5,.6));
        double tx=W*.2,ty=H*r(.38,.5);
        switch(Landform){
        case Mediterranean:
            basins.Add(new[]{W*r(.45,.5),H*r(.46,.54),W*r(.15,.18),H*r(.24,.28)});
            // A second arm of the sea off the first, like a gulf.
            {double a=r(0,6.3);basins.Add(new[]{basins[0][0]+Math.Cos(a)*basins[0][2]*.75,basins[0][1]+Math.Sin(a)*basins[0][3]*.75,W*r(.07,.1),H*r(.1,.14)});}
            isles.Add(new[]{basins[0][0]+r(-3,3),basins[0][1]+H*r(.08,.14)*(rng.Next(2)*2-1),3.2,2.6});
            tx=basins[0][0]-basins[0][2]-9;ty=basins[0][1]+r(-5,5);break;
        case Plains:
            for(int i=0,tries=0;i<3+W*H/4000&&tries<200;tries++){
                double cx=r(8,W-8),cy=r(8,H-8),rx=r(3,5.5),ry=r(2.6,4.5);
                // Lakes lie between the camp and the towns, leaving the towns' country dry.
                if(cx+rx>W*.64||Math.Abs(cx-tx)<rx+12&&Math.Abs(cy-ty)<ry+12||basins.Any(b=>Math.Abs(b[0]-cx)<b[2]+rx+6&&Math.Abs(b[1]-cy)<b[3]+ry+6))continue;
                basins.Add(new[]{cx,cy,rx,ry});i++;
            }
            break;
        case Islands:
            isles.Add(new[]{W*.2,H*r(.46,.54),W*r(.15,.17),H*r(.3,.34)});
            isles.Add(new[]{W*r(.75,.77),H*r(.48,.52),W*r(.22,.24),H*r(.42,.45)});
            isles.Add(new[]{W*r(.44,.47),H*r(.42,.58),W*r(.05,.07),H*r(.07,.09)});
            isles.Add(new[]{W*r(.45,.55),H*r(.12,.18),W*r(.05,.07),H*r(.05,.07)});
            isles.Add(new[]{W*r(.45,.55),H*r(.82,.88),W*r(.05,.07),H*r(.05,.07)});
            tx=isles[0][0];ty=isles[0][1];break;
        case Rivers:
            // Two crossings of the main river and one over each branch.
            foreach(double y in new[]{ty+r(-2,2),H*r(.62,.7)})fords.Add(new[]{RiverAt(y)-4.5,y,RiverAt(y)+4.5,y});
            {double x=W*r(.16,.24),y=Branch(x,westY);fords.Add(new[]{x,y-4,x,y+4});}
            {double x=W*r(.76,.84),y=Branch(x,eastY);fords.Add(new[]{x,y-4,x,y+4});}
            break;
        case Continent:
            for(int i=0;i<2;i++){
                bool side=rng.Next(2)==0;double along=r(.3,.7);
                basins.Add(side?new[]{along*W,i==0?-1:H+1,r(7,11),r(8,12)}:new[]{i==0?-1:W+1,along*H,r(8,12),r(7,11)});
            }
            break;
        }
        int hx=0,hy=0;var reached=new bool[W*H];
        for(int pass=0;pass<24;pass++){
            wet=new bool[W*H];
            for(int y=0;y<H;y++)for(int x=0;x<W;x++)wet[x+y*W]=Land(x,y)<0;
            // The camp wants dry ground for eight cells around.
            int best=-1;double bestD=1e9;
            for(int y=10;y<H-10;y++)for(int x=10;x<W-10;x++){
                double d=(x-tx)*(x-tx)+(y-ty)*(y-ty);if(d>=bestD)continue;
                bool dry=true;for(int j=-8;j<=8&&dry;j++)for(int i=-8;i<=8;i++)if(wet[x+i+(y+j)*W]){dry=false;break;}
                if(dry){best=x+y*W;bestD=d;}
            }
            if(best<0)for(int p=0;p<W*H;p++){double d=(p%W-tx)*(p%W-tx)+(p/W-ty)*(p/W-ty);if(!wet[p]&&d<bestD){best=p;bestD=d;}}
            hx=best%W;hy=best/W;
            reached=Flood(best);
            // Land of four cells or more still cut off gets a ford from the nearest reached shore.
            var piece=new int[W*H];int pieces=0;var size=new List<int>{0};
            for(int p=0;p<W*H;p++)if(!wet[p]&&!reached[p]&&piece[p]==0){
                pieces++;int count=0;var q=new Queue<int>();q.Enqueue(p);piece[p]=pieces;
                while(q.Count>0){int c=q.Dequeue();count++;foreach(int o in Around(c))if(!wet[o]&&piece[o]==0){piece[o]=pieces;q.Enqueue(o);}}
                size.Add(count);
            }
            if(!Enumerable.Range(1,pieces).Any(k=>size[k]>=4))break;
            var from=new int[W*H];for(int p=0;p<W*H;p++)from[p]=-1;
            var open=new Queue<int>();
            for(int p=0;p<W*H;p++)if(reached[p]){from[p]=p;open.Enqueue(p);}
            int shore=-1,target=-1;
            while(open.Count>0&&target<0){
                int c=open.Dequeue();
                foreach(int o in Around(c)){
                    if(from[o]>=0)continue;
                    if(!wet[o]){if(size[piece[o]]>=4){shore=from[c];target=o;break;}continue;}
                    from[o]=from[c];open.Enqueue(o);
                }
            }
            if(target<0)break;
            double ax=shore%W,ay=shore/W,bx=target%W,by=target/W,len=Math.Max(1,Math.Sqrt((bx-ax)*(bx-ax)+(by-ay)*(by-ay)));
            fords.Add(new[]{ax-(bx-ax)/len,ay-(by-ay)/len,bx+(bx-ax)/len,by+(by-ay)/len});
        }
        // Specks of land no one can reach count as water.
        for(int p=0;p<W*H;p++)if(!reached[p])wet[p]=true;
        HomeX=hx;HomeY=hy;
        East=(int)(W*(Landform==Islands?.53:.6));
        // The gate: the reached ground nearest the camp's row at the far side, with room for a war band.
        int gate=-1;double gd=1e9;
        for(int y=5;y<H-5;y++)for(int x=Math.Max(5,East-3);x<W-5;x++){
            double d=(x-East-2)*(x-East-2)+(y-hy)*(y-hy)*.5;if(d>=gd||!Open(x,y,2))continue;
            gate=x+y*W;gd=d;
        }
        if(gate<0)gate=hx+hy*W;
        GateX=gate%W;FordA=gate/W;
        FordB=Math.Max(9,Math.Min(H-10,FordA+(FordA<H/2?1:-1)*H/3));
        // The training field: the driest open ground away from the camp.
        double score=-1e9;BattleX=Math.Max(16,hx);BattleY=Math.Min(H-14,hy+20);
        for(int y=10;y<H-13;y+=2)for(int x=15;x<W-15;x+=2){
            if(Math.Abs(x-hx)<=22&&y-9<=hy+8&&y+13>=hy-8)continue;
            int dry=0;for(int j=-9;j<=13;j+=2)for(int i=-14;i<=14;i+=2)if(!wet[x+i+(y+j)*W])dry++;
            double sc=dry-.04*Math.Sqrt((x-hx)*(x-hx)+(y-hy)*(y-hy));
            if(sc>score){score=sc;BattleX=x;BattleY=y;}
        }
    }
    static IEnumerable<int> Around(int p){
        int x=p%W;
        if(x>0)yield return p-1;if(x<W-1)yield return p+1;if(p>=W)yield return p-W;if(p+W<W*H)yield return p+W;
    }
    static bool[] Flood(int start){
        var seen=new bool[W*H];var q=new Queue<int>();seen[start]=true;q.Enqueue(start);
        while(q.Count>0){int c=q.Dequeue();foreach(int o in Around(c))if(!wet[o]&&!seen[o]){seen[o]=true;q.Enqueue(o);}}
        return seen;
    }
    // Dry ground for r cells around.
    static bool Open(int x,int y,int r){
        if(x-r<0||y-r<0||x+r>=W||y+r>=H)return false;
        for(int j=-r;j<=r;j++)for(int i=-r;i<=r;i++)if(WetAt(x+i,y+j))return false;
        return true;
    }
    // Ground for a town: its buildings and the wild it keeps around it all stand on dry land.
    static bool TownGround(int x,int y){
        if(Landform<0)return true;
        if(x-7<0||x+7>=W||y-7<0||y+3>=H)return false;
        for(int j=-7;j<=3;j++)for(int i=-7;i<=7;i++)if(WetAt(x+i,y+j))return false;
        return true;
    }
    // In a generated world the three towns are placed together: the dry spots nearest their planned
    // places that keep all three sixteen cells apart, rather than one by one, which a coast can corner.
    static void PlanTowns(Town[] plan,int west,int top){
        var near=plan.Select(t=>{
            var spots=new List<int>();
            for(int y=top;y<=H-10;y+=2)for(int x=west;x<=W-8;x+=2)if(TownGround(x,y))spots.Add(x+y*W);
            return spots.OrderBy(p=>Math.Abs(p%W-t.X)+Math.Abs(p/W-t.Y)).Take(60).ToArray();
        }).ToArray();
        Func<int,int,bool> apart=(p,q)=>Math.Max(Math.Abs(p%W-q%W),Math.Abs(p/W-q/W))>=16;
        Func<int,int,int> cost=(i,p)=>Math.Abs(p%W-plan[i].X)+Math.Abs(p/W-plan[i].Y);
        int best=int.MaxValue,a=-1,b=-1,c=-1;
        foreach(int p in near[0])foreach(int q in near[1]){
            if(!apart(p,q)||cost(0,p)+cost(1,q)>=best)continue;
            foreach(int r in near[2])if(apart(p,r)&&apart(q,r)&&cost(0,p)+cost(1,q)+cost(2,r)<best){best=cost(0,p)+cost(1,q)+cost(2,r);a=p;b=q;c=r;}
        }
        if(a<0)return;
        plan[0].X=a%W;plan[0].Y=a/W;plan[1].X=b%W;plan[1].Y=b/W;plan[2].X=c%W;plan[2].Y=c/W;
    }
    // Water within r cells in a generated world; the classic valley keeps its towns well off the river.
    static bool Coast(int x,int y,int r){
        if(Landform<0)return false;
        for(int j=y-r;j<=y+r;j++)for(int i=x-r;i<=x+r;i++)if(WetAt(i,j))return true;
        return false;
    }
    // The nearest dry cell, where someone standing on melting ice steps ashore.
    static int Ashore(int x,int y){
        for(int r=1;r<Math.Max(W,H);r++)for(int j=y-r;j<=y+r;j++)for(int i=x-r;i<=x+r;i++)
            if(Math.Max(Math.Abs(i-x),Math.Abs(j-y))==r&&i>=0&&i<W&&j>=0&&j<H&&!wet[i+j*W])return i+j*W;
        return x+y*W;
    }
    // A world of one of the five kinds. The frame keeps the meadow's scale but is shifted past the classic
    // river and road, which the meadow shader always draws: the map starts east of the river and south of
    // the road, margin included, and its own water is painted over the meadow (VillageScene.BuildCoast).
    public static Settlement Generate(int size,int seed,int land){
        if(land<0)return Generate(size,seed);
        size=Math.Max(0,Math.Min(Sizes.Length-1,size));land=Math.Min(Landforms.Length-1,land);
        var rng=new Random(seed);
        var s=new Settlement{WorldW=Widths[size],WorldH=Heights[size],WorldSeed=seed,WorldLand=land};
        s.WorldScale=Math.Round(s.WorldW/88.0,4);
        s.WorldShiftX=Math.Round(58+19/s.WorldScale,3);s.WorldShiftY=Math.Round(40+19/s.WorldScale,3);
        s.Adopt();
        return s.Settle(rng,HomeX,HomeY);
    }
 }
}
