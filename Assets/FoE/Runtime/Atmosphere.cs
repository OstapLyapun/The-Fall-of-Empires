using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 // The air over the world: shadows of clouds drifting slowly with the wind over land and water,
 // the sun glinting on the waves in view, and a soft darkening of the corners of the screen that
 // draws the eye to the middle. All of it goes off in the economy mode (F6).
 public sealed partial class VillageScene {
    const float CloudStep=2;
    Mesh clouds;Material cloudSkin;Texture2D cloudTex,vignette;GameObject cloudObject;
    readonly List<Vector2> cloudUV=new List<Vector2>();
    V[] cloudAt;float cloudClock;
    // Tiling soft blotches: four octaves of wrapped value noise, thresholded into clouds and their gaps.
    static Texture2D CloudTexture(){
        const int n=256;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true);
        var px=new Color32[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            float v=0,amp=.55f,sum=0;
            for(int o=0;o<4;o++){int period=4<<o;v+=amp*Wrapped(x*period/(float)n,y*period/(float)n,period,31+o);sum+=amp;amp*=.5f;}
            v/=sum;
            float a=Mathf.SmoothStep(0,1,Mathf.Clamp01((v-.5f)/.2f));
            px[x+y*n]=new Color32(14,20,30,(byte)(255*.3f*a));
        }
        tex.SetPixels32(px);tex.wrapMode=TextureWrapMode.Repeat;tex.Apply(true);return tex;
    }
    static float Wrapped(float x,float y,int period,int seed){
        int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(y);float u=x-i,v=y-j;
        u=u*u*(3-2*u);v=v*v*(3-2*v);
        int i0=((i%period)+period)%period,j0=((j%period)+period)%period,i1=(i0+1)%period,j1=(j0+1)%period;
        return Mathf.Lerp(Mathf.Lerp(Lattice(i0,j0,seed),Lattice(i1,j0,seed),u),Mathf.Lerp(Lattice(i0,j1,seed),Lattice(i1,j1,seed),u),v);
    }
    // A sheet over the relief, two cells to a vertex, rebuilt with the ground; its texture slides with the wind.
    void BuildClouds(){
        if(cloudObject!=null){Destroy(cloudObject);Destroy(clouds);clouds=null;}
        var sprite=Shader.Find("Sprites/Default");if(sprite==null)return;
        if(cloudTex==null){cloudTex=CloudTexture();cloudSkin=new Material(sprite){mainTexture=cloudTex,renderQueue=3002};}
        int w=(int)(ReliefW/CloudStep)+1,h=(int)(ReliefH/CloudStep)+1;
        cloudAt=new V[w*h];var faces=new List<int>();
        for(int j=0;j<h;j++)for(int i=0;i<w;i++){
            float x=ReliefX+i*CloudStep,y=ReliefY+j*CloudStep;
            cloudAt[i+j*w]=new V(x,Height(x,y)+.08f,-y);
            if(i>0&&j>0){int v=i+j*w,a=v-w-1;faces.AddRange(new[]{a,a+1,v,a,v,v-1});}
        }
        clouds=new Mesh{name="Clouds"};clouds.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        clouds.SetVertices(new List<V>(cloudAt));clouds.SetTriangles(faces,0);clouds.RecalculateBounds();
        cloudObject=new GameObject("Тіні хмар");cloudObject.transform.SetParent(transform,false);
        cloudObject.AddComponent<MeshFilter>().sharedMesh=clouds;
        var r=cloudObject.AddComponent<MeshRenderer>();r.sharedMaterial=cloudSkin;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
        cloudClock=-1;
    }
    void Weather(float dt){
        if(clouds==null||relief==null)return;
        cloudObject.SetActive(!economy&&!wintry);
        if(economy||wintry)return;
        // Ten times a second is enough for a drift of a cell in four seconds.
        cloudClock+=dt;if(cloudClock>=0&&cloudClock<.1f)return;cloudClock=0;
        float t=Time.time*.004f;
        cloudUV.Clear();
        foreach(var p in cloudAt)cloudUV.Add(new Vector2(p.x/70f-t,-p.z/70f-t*.6f));
        clouds.SetUVs(0,cloudUV);
        Glints();
    }
    // Sparks of sunlight on the water in view, a few dozen a second.
    void Glints(){
        if(smoke==null||s.Winter)return;
        float reach=zoom*1.7f;
        for(int n=0;n<5;n++){
            var p=center+Quaternion.Euler(0,yaw,0)*new V(Random.Range(-reach,reach),0,Random.Range(-reach,reach)*1.3f);
            int x=Mathf.RoundToInt(p.x),y=Mathf.RoundToInt(-p.z);
            if(x<1||y<1||x>=Settlement.W-1||y>=Settlement.H-1||!Settlement.Water(x,y)||!Settlement.Water(x+1,y)||!Settlement.Water(x,y+1))continue;
            Emit(2,new V(p.x,.08f,p.z),V.zero,Random.Range(.25f,.5f),.4f,Random.Range(.35f,.7f),new Color(1,.97f,.86f,.9f),new Color(1,1,1,0),0,0,0,true);
        }
    }
    // Corners of the screen in soft shade, under the panels.
    void Vignette(float w,float h){
        if(economy)return;
        if(vignette==null){
            const int n=64;vignette=new Texture2D(n,n,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            for(int y=0;y<n;y++)for(int x=0;x<n;x++){
                float u=(x+.5f)/n*2-1,v=(y+.5f)/n*2-1,r=Mathf.Sqrt(u*u*.8f+v*v*.8f);
                vignette.SetPixel(x,y,new Color(.03f,.04f,.06f,.42f*Mathf.SmoothStep(0,1,Mathf.Clamp01((r-.55f)/.75f))));
            }
            vignette.Apply();
        }
        GUI.DrawTexture(new Rect(0,0,w,h),vignette);
    }
    void ReleaseAtmosphere(){
        if(cloudObject!=null){Destroy(cloudObject);Destroy(clouds);}
        if(cloudTex!=null){Destroy(cloudTex);Destroy(cloudSkin);}
        if(vignette!=null)Destroy(vignette);
    }
 }
}
