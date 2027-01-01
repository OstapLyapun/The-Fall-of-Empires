using UnityEngine;
using System.Collections.Generic;
using V=UnityEngine.Vector3;
namespace FoE {
 public sealed partial class VillageScene {
    // Procedural 3D meadow grass: tufts on a jittered grid, density from value noise,
    // each tuft a fan of folded, curved, lit blades. One static mesh, swayed by the Blades shader.
    // Buildings, trees and stones flatten it in the shader through the _Shade map, so the mesh is built once.
    Material blades; Mesh sward;
    const float Spacing=1f;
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
    // Same river, road and fords as the Meadow shader, in settlement coordinates.
    static bool Bare(float x,float y){
        float bank=Mathf.Abs(x-49-1.6f*Mathf.Sin(y*.18f)-.6f*Mathf.Sin(y*.35f));
        float road=Mathf.Abs(y-35-1.4f*Mathf.Sin(.43f*x));
        return bank<4.6f||road<1.7f||Mathf.Abs(y-61)<1.6f&&bank<6;
    }
    void BuildSward(){
        var g=new Growth();
        // The whole landscape mesh, margins included, so the map edge is grassy at full zoom-out.
        int nx=Mathf.CeilToInt(132/Spacing),ny=Mathf.CeilToInt(112/Spacing);
        for(int j=0;j<ny;j++)for(int i=0;i<nx;i++){
            float x=-18+(i+Hash(i,j,1))*Spacing,y=-18+(j+Hash(i,j,2))*Spacing;
            float dense=Patches(x,y,11);
            // Grass everywhere: thick in the patches, scattered single tufts between them.
            if(Hash(i,j,3)>.3f+dense*.9f||Bare(x,y))continue;
            Tuft(x,y,dense,Hash(i,j,4),g);
        }
        sward=new Mesh();sward.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        sward.SetVertices(g.pts);sward.SetNormals(g.normals);sward.SetColors(g.cols);
        sward.SetUVs(0,g.along);sward.SetUVs(1,g.roots);sward.SetTriangles(g.tris,0);
        sward.RecalculateBounds();var b=sward.bounds;b.Expand(new V(.6f,.2f,.6f));sward.bounds=b;
    }
    sealed class Growth {
        public readonly List<V> pts=new List<V>(),normals=new List<V>();
        public readonly List<Color32> cols=new List<Color32>();
        public readonly List<Vector2> along=new List<Vector2>(),roots=new List<Vector2>();
        public readonly List<int> tris=new List<int>();
        public Vector2 root;
        public int Add(V p,V n,Color32 c,float t,float h){
            pts.Add(p);normals.Add(n);cols.Add(c);along.Add(new Vector2(t,h));roots.Add(root);return pts.Count-1;
        }
        public void Tri(int a,int b,int c){tris.Add(a);tris.Add(b);tris.Add(c);}
        public void Quad(int a,int b,int c,int d){Tri(a,b,c);Tri(a,c,d);}
    }
    static V Unit(V v){float m=Mathf.Sqrt(v.x*v.x+v.y*v.y+v.z*v.z);return m>0?v*(1/m):V.up;}
    static V Cross(V a,V b){return new V(a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x);}
    void Tuft(float x,float y,float dense,float seed,Growth g){
        var rng=new System.Random((int)(seed*1e7f));
        g.root=new Vector2(x,y);
        int count=3+rng.Next(3);
        float tall=.32f+.42f*dense+.12f*(float)rng.NextDouble();
        // Drier, lighter grass along the patch edges; a few tufts go to seed.
        float dry=Mathf.Clamp01(1.15f-dense*1.5f+.25f*Noise(x*.5f,y*.5f,23));
        bool seeded=rng.NextDouble()<.07f;
        var root=new V(x,Height(x,y)-.03f,-y);
        for(int k=0;k<count;k++){
            float yaw=(k+(float)rng.NextDouble()*.7f)*Mathf.PI*2/count;
            var lean=new V(Mathf.Cos(yaw),0,Mathf.Sin(yaw));
            float h=tall*(.6f+.55f*(float)rng.NextDouble());
            float bend=.18f+.38f*(float)rng.NextDouble();
            float w=.05f+.035f*(float)rng.NextDouble();
            // A slight twist so neighbouring blades do not all face the same way.
            float twist=((float)rng.NextDouble()-.5f)*.9f;
            var baseAt=root+lean*(.05f+.1f*(float)rng.NextDouble());
            Blade(g,baseAt,lean,h,bend,w,twist,dry,(float)rng.NextDouble());
        }
        if(seeded)Stalk(g,root,tall*1.55f,(float)rng.NextDouble());
    }
    // A real 3D blade: a V-shaped leaf folded along its midrib, on a curved spine.
    // Each ring holds edge, midrib, edge; the midrib sits back, so the leaf has depth from any side.
    static void Blade(Growth g,V baseAt,V lean,float h,float bend,float w,float twist,float dry,float jitter){
        var ring=new int[3,3];int tip=0;
        for(int s=0;s<=3;s++){
            float t=s/3f;
            var c=baseAt+V.up*(h*t*(1-.25f*bend*t))+lean*(h*bend*t*t);
            var along=Unit(V.up*(h*(1-.5f*bend*t))+lean*(2*h*bend*t));
            float a=twist*t;
            var side=Unit(new V(-lean.z,0,lean.x)*Mathf.Cos(a)+lean*Mathf.Sin(a));
            var face=Unit(Cross(side,along));
            Color32 tint=Shade(t,dry,jitter);
            if(s==3){tip=g.Add(c,face,tint,1,h);break;}
            float half=w*(1-t*.8f),fold=half*.55f;
            ring[s,0]=g.Add(c-side*half,Unit(face-side*.7f),tint,t,h);
            ring[s,1]=g.Add(c-face*fold,face,tint,t,h);
            ring[s,2]=g.Add(c+side*half,Unit(face+side*.7f),tint,t,h);
        }
        for(int s=0;s<2;s++){
            g.Quad(ring[s,0],ring[s+1,0],ring[s+1,1],ring[s,1]);
            g.Quad(ring[s,1],ring[s+1,1],ring[s+1,2],ring[s,2]);
        }
        g.Tri(ring[2,0],tip,ring[2,1]);g.Tri(ring[2,1],tip,ring[2,2]);
    }
    // A thin three-sided stalk with a pale seed head above the tuft.
    static void Stalk(Growth g,V root,float h,float jitter){
        var lean=new V(.08f,0,.05f);var stalk=new Color32(150,140,88,255);var head=new Color32(196,180,120,255);
        var low=new int[3];var high=new int[3];var seed=new int[3];
        for(int i=0;i<3;i++){
            float a=i*Mathf.PI*2/3+jitter*6;var d=new V(Mathf.Cos(a),0,Mathf.Sin(a));
            low[i]=g.Add(root+d*.022f,d,stalk,0,h);
            high[i]=g.Add(root+lean+V.up*h+d*.014f,d,stalk,.9f,h);
            seed[i]=g.Add(root+lean+V.up*(h+.05f)+d*.045f,Unit(d+V.up*.3f),head,.95f,h);
        }
        int top=g.Add(root+lean*1.1f+V.up*(h+.22f),V.up,head,1,h);
        for(int i=0;i<3;i++){
            int j=(i+1)%3;
            g.Quad(low[i],high[i],high[j],low[j]);
            g.Tri(high[i],seed[i],seed[j]);g.Tri(high[i],seed[j],high[j]);
            g.Tri(seed[i],top,seed[j]);
        }
    }
    // Vertex colour multiplies the meadow texture in the shader: dark at the root, sunlit at the tip.
    static Color32 Shade(float t,float dry,float jitter){
        float light=.56f+.62f*t+.08f*jitter;
        float r=light*(1+.32f*dry*t),g=light*(1+.06f*dry*t),b=light*(1-.35f*dry*t);
        return new Color32((byte)Mathf.Clamp(r*128,0,255),(byte)Mathf.Clamp(g*128,0,255),(byte)Mathf.Clamp(b*128,0,255),255);
    }
    void CreateSward(){
        BuildSward();
        blades=new Material(Resources.Load<Shader>("Blades"));blades.mainTexture=ground.mainTexture;blades.SetTexture("_Shade",shade);
        Attach(transform,"Meadow grass",sward,blades).shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    void ReleaseSward(){Destroy(blades);Destroy(sward);}
 }
}
