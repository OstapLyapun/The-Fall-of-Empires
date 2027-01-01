using UnityEngine;
using System.Collections.Generic;
using V=UnityEngine.Vector3;
namespace FoE {
 public sealed partial class VillageScene {
    // Procedural meadow grass: tufts on a jittered grid, density from value noise,
    // each tuft a fan of tapered, curved blades. One static mesh, swayed by the Blades shader.
    // Buildings, trees and stones flatten it in the shader through the _Shade map, so the mesh is built once.
    Material blades; Mesh sward;
    const float Spacing=.82f;
    static float Hash(int x,int y,int salt){
        unchecked{
            uint h=(uint)(x*374761393+y*668265263+salt*144665);
            h=(h^(h>>13))*1274126177u;h^=h>>16;
            return (h&0xffffff)/16777216f;
        }
    }
    static float Noise(float x,float y,int salt){
        int ix=Mathf.FloorToInt(x),iy=Mathf.FloorToInt(y);
        float fx=x-ix,fy=y-iy;fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);
        float a=Mathf.Lerp(Hash(ix,iy,salt),Hash(ix+1,iy,salt),fx);
        float b=Mathf.Lerp(Hash(ix,iy+1,salt),Hash(ix+1,iy+1,salt),fx);
        return Mathf.Lerp(a,b,fy);
    }
    static float Patches(float x,float y,int salt){return .62f*Noise(x*.11f,y*.11f,salt)+.38f*Noise(x*.29f,y*.29f,salt+7);}
    // Same river, road and fords as the Meadow shader, in the meadow's frame; a generated world's shores.
    static bool Bare(float x,float y){
        if(Settlement.Landform>=0)return Settlement.Land(Settlement.MapX(x),Settlement.MapY(y))<1.2;
        float bank=Mathf.Abs(x-49-1.6f*Mathf.Sin(y*.18f)-.6f*Mathf.Sin(y*.35f));
        float road=Mathf.Abs(y-35-1.4f*Mathf.Sin(.43f*x));
        return bank<4.6f||road<1.7f||Mathf.Abs(y-61)<1.6f&&bank<6;
    }
    // The grass is planted in the meadow's frame, over the map and 7 cells beyond; a scaled frame gets
    // closer tufts and narrower blades, so on the map they keep their size and spacing.
    void BuildSward(){
        var pts=new List<V>();var cols=new List<Color32>();var along=new List<Vector2>();var roots=new List<Vector2>();var tris=new List<int>();
        float k=(float)Settlement.Scale,gap=Spacing/k;
        float x0=Mathf.Min((float)Settlement.PX(-7),(float)Settlement.PX(Settlement.W+7)),x1=Mathf.Max((float)Settlement.PX(-7),(float)Settlement.PX(Settlement.W+7));
        float y0=Mathf.Min((float)Settlement.PY(-7),(float)Settlement.PY(Settlement.H+7)),y1=Mathf.Max((float)Settlement.PY(-7),(float)Settlement.PY(Settlement.H+7));
        int nx=Mathf.CeilToInt((x1-x0)/gap),ny=Mathf.CeilToInt((y1-y0)/gap);
        for(int j=0;j<ny;j++)for(int i=0;i<nx;i++){
            float x=x0+(i+Hash(i,j,1))*gap,y=y0+(j+Hash(i,j,2))*gap;
            float dense=Patches(x,y,11);
            if(Hash(i,j,3)>dense*1.35f-.12f||Bare(x,y))continue;
            Tuft(x,y,dense,Hash(i,j,4),1/k,pts,cols,along,roots,tris);
        }
        sward=new Mesh();sward.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        sward.SetVertices(pts);sward.SetColors(cols);sward.SetUVs(0,along);sward.SetUVs(1,roots);sward.SetTriangles(tris,0);
        // Normals point up so blades light like the ground they grow from.
        var up=new V[pts.Count];for(int n=0;n<up.Length;n++)up[n]=V.up;sward.normals=up;
        sward.RecalculateBounds();var b=sward.bounds;b.Expand(new V(.6f,.2f,.6f));sward.bounds=b;
    }
    void Tuft(float x,float y,float dense,float seed,float narrow,List<V> pts,List<Color32> cols,List<Vector2> along,List<Vector2> roots,List<int> tris){
        var rng=new System.Random((int)(seed*1e7f));
        int count=4+rng.Next(4);
        float tall=.32f+.42f*dense+.12f*(float)rng.NextDouble();
        // Drier, lighter grass along the patch edges; a few tufts go to seed.
        float dry=Mathf.Clamp01(1.15f-dense*1.5f+.25f*Noise(x*.5f,y*.5f,23));
        bool seeded=rng.NextDouble()<.07f;
        float ground=Height((float)Settlement.MapX(x),(float)Settlement.MapY(y))-.03f;
        var root=new V(x,ground,-y);
        for(int k=0;k<count;k++){
            float yaw=(k+(float)rng.NextDouble()*.7f)*Mathf.PI*2/count;
            var lean=new V(Mathf.Cos(yaw),0,Mathf.Sin(yaw))*narrow;
            var side=new V(-lean.z,0,lean.x);
            float h=tall*(.6f+.55f*(float)rng.NextDouble());
            float bend=.18f+.38f*(float)rng.NextDouble();
            float w=.045f+.03f*(float)rng.NextDouble();
            var baseAt=root+lean*(.05f+.08f*(float)rng.NextDouble());
            int start=pts.Count;
            // Three segments: quadratic arc, width narrowing to a point.
            for(int s=0;s<=3;s++){
                float t=s/3f;
                var c=baseAt+V.up*(h*t*(1-.25f*bend*t))+lean*(h*bend*t*t);
                float half=w*(1-t*.92f)*(s==3?0:1);
                Color32 tint=Shade(t,dry,(float)rng.NextDouble());
                if(s<3){
                    pts.Add(c-side*half);pts.Add(c+side*half);
                    cols.Add(tint);cols.Add(tint);along.Add(new Vector2(t,h));along.Add(new Vector2(t,h));
                    roots.Add(new Vector2(x,y));roots.Add(new Vector2(x,y));
                }else{
                    pts.Add(c);cols.Add(tint);along.Add(new Vector2(1,h));roots.Add(new Vector2(x,y));
                }
            }
            for(int s=0;s<2;s++){int a=start+2*s;tris.AddRange(new[]{a,a+2,a+1,a+1,a+2,a+3});}
            tris.AddRange(new[]{start+4,start+6,start+5});
        }
        if(seeded){
            // A thin stalk with a pale seed head above the tuft.
            float h=tall*1.55f;var side=new V(.03f,0,.03f)*narrow;int a=pts.Count;
            var top=root+new V(.08f*narrow,h,.05f*narrow);
            pts.Add(root-side);pts.Add(root+side);pts.Add(top-side*.5f);pts.Add(top+side*.5f);pts.Add(top+V.up*.16f);
            var stalk=new Color32(150,140,88,255);var head=new Color32(196,180,120,255);
            cols.AddRange(new[]{stalk,stalk,head,head,head});
            along.AddRange(new[]{new Vector2(0,h),new Vector2(0,h),new Vector2(.9f,h),new Vector2(.9f,h),new Vector2(1,h)});
            for(int n=0;n<5;n++)roots.Add(new Vector2(x,y));
            tris.AddRange(new[]{a,a+2,a+1,a+1,a+2,a+3,a+2,a+4,a+3});
        }
    }
    // Vertex colour multiplies the meadow texture in the shader: dark at the root, sunlit at the tip.
    static Color32 Shade(float t,float dry,float jitter){
        float light=.56f+.62f*t+.08f*jitter;
        float r=light*(1+.32f*dry*t),g=light*(1+.06f*dry*t),b=light*(1-.35f*dry*t);
        return new Color32((byte)Mathf.Clamp(r*128,0,255),(byte)Mathf.Clamp(g*128,0,255),(byte)Mathf.Clamp(b*128,0,255),255);
    }
    void CreateSward(){
        // A player built without the Blades shader goes without the grass rather than failing to start.
        var shader=Resources.Load<Shader>("Blades");if(shader==null)return;
        blades=new Material(shader);blades.mainTexture=ground.mainTexture;blades.SetTexture("_Shade",shade);
    }
    void PlantSward(){
        if(blades==null)return;
        if(sward!=null)Destroy(sward);
        BuildSward();
        Attach(frame,"Meadow grass",sward,blades).shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    void ReleaseSward(){if(blades!=null)Destroy(blades);if(sward!=null)Destroy(sward);}
 }
}
