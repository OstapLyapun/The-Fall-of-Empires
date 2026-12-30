using System;
namespace FoE {
 public static class TerrainPlan {
    public static void Create(Valley v,int[][] camps){
        foreach(var a in camps)for(int i=-2;i<=2;i++)for(int j=-2;j<=2;j++)
            v.Blocked[v.Index(a[0]+i,a[1]+j)]=true;
        // Gaps between clusters keep paths and spawn areas connected.
        for(int x=0;x<v.W;x++)for(int y=0;y<v.H;y++){
            if(x>=v.L-2&&x<=v.R+2||Math.Abs(y-48)<11||Math.Abs(y-80)<5)continue;
            if(x%7>=5||y%7>=5)continue;
            int dx=x%7-2,dy=y%7-2;
            int seed=((x/7)*37+(y/7)*67+(x/7)*(y/7)*11)%19;
            if(seed<9 && dx*dx+dy*dy<=3+seed%6)v.Blocked[v.Index(x,y)]=true;
        }
    }
 }
}
