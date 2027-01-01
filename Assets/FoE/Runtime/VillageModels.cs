using UnityEngine;
using System.Collections.Generic;
using V=UnityEngine.Vector3;
namespace FoE {
 public sealed partial class VillageScene {
    readonly Dictionary<Place,GameObject> houses=new Dictionary<Place,GameObject>();
    readonly Dictionary<int,Mesh> library=new Dictionary<int,Mesh>();
    readonly Dictionary<Villager,Pose> poses=new Dictionary<Villager,Pose>();
    class Pose {public V pos;public float angle=165,cycle;}
    Material craft,leaves,fort,centre; Mesh actors,grove;
    // Textured tree models by kind (oak, pine, birch) and variant, with their materials;
    // each tree site picks a variant by its position.
    static readonly string[] treeNames={"Oak","Pine","Birch"};
    static readonly float[] treeHeights={.95f,1.45f,1.3f};
    readonly Mesh[,] trees=new Mesh[3,2];readonly Material[,] treeSkins=new Material[3,2];
    // The copper deposit: a cracked pit with veined rubble, about 1 unit across.
    Mesh copper;Material copperSkin;
    // The finished mine: a textured entrance dug into a rocky mound.
    Mesh mine;Material mineSkin;
    Craft builder=new Craft();
    Texture2D shade;
    Settlement lastWorld;
    int lastKey;
    MeshRenderer Attach(Transform parent,string label,Mesh m,Material material){
        var g=new GameObject(label);g.transform.SetParent(parent,false);
        g.AddComponent<MeshFilter>().sharedMesh=m;
        var renderer=g.AddComponent<MeshRenderer>();renderer.sharedMaterial=material;return renderer;
    }
    bool economy;
    void GraphicsMode(bool low){
        economy=low;
        QualitySettings.shadows=low?ShadowQuality.Disable:ShadowQuality.All;
        if(RenderSettings.sun!=null)RenderSettings.sun.shadows=low?LightShadows.None:LightShadows.Soft;
        ground.SetFloat("_Ripples",low?0:1);if(blades!=null)blades.SetFloat("_Wind",low?0:1);
    }
    void CreateModels(){
        QualitySettings.shadows=ShadowQuality.All;
        QualitySettings.shadowDistance=205;QualitySettings.shadowCascades=2;
        var sun=new GameObject("Afternoon sun").AddComponent<Light>();
        sun.transform.SetParent(transform,false);sun.type=LightType.Directional;
        sun.transform.rotation=Quaternion.LookRotation(new V(.55f,-1,.45f));sun.shadows=LightShadows.Soft;
        sun.shadowBias=.14f;sun.shadowNormalBias=.32f;sun.shadowStrength=.83f;
        sun.shadowResolution=UnityEngine.Rendering.LightShadowResolution.High;RenderSettings.sun=sun;
        craft=new Material(Resources.Load<Shader>("Craft"));craft.mainTexture=ground.mainTexture;
        // The barracks keeps its full texture: stonework, gate and banners are too fine for vertex colours.
        var skin=Resources.Load<Texture2D>("BarracksSkin");skin.filterMode=FilterMode.Trilinear;skin.anisoLevel=4;
        fort=new Material(Resources.Load<Shader>("Uniform"));fort.mainTexture=skin;fort.SetColor("_Faction",Color.white);
        var hall=Resources.Load<Texture2D>("TownCenterSkin");hall.filterMode=FilterMode.Trilinear;hall.anisoLevel=4;
        centre=new Material(Resources.Load<Shader>("Uniform"));centre.mainTexture=hall;centre.SetColor("_Faction",Color.white);
        // Each pine variant has its own texture, oaks and birches share one per kind.
        // A player built without a tree's model keeps drawing that kind as a sprite.
        for(int t=0;t<3;t++)for(int i=0;i<2;i++){
            string model=treeNames[t]+(i+1);
            var bark=Resources.Load<Texture2D>(t==1?model+"Skin":treeNames[t]+"Skin");
            if(bark==null||Resources.Load<TextAsset>(model)==null)continue;
            bark.filterMode=FilterMode.Trilinear;bark.anisoLevel=4;
            treeSkins[t,i]=new Material(Resources.Load<Shader>("Uniform"));treeSkins[t,i].mainTexture=bark;treeSkins[t,i].SetColor("_Faction",Color.white);
            trees[t,i]=new Mesh();LoadTextured(trees[t,i],model);
        }
        // A player built without the copper model keeps the tinted stone sprite.
        var ore=Resources.Load<Texture2D>("CopperSkin");
        if(ore!=null&&Resources.Load<TextAsset>("Copper")!=null){
            ore.filterMode=FilterMode.Trilinear;ore.anisoLevel=4;
            copperSkin=new Material(Resources.Load<Shader>("Uniform"));copperSkin.mainTexture=ore;copperSkin.SetColor("_Faction",Color.white);
            copper=new Mesh();LoadTextured(copper,"Copper");
        }
        var shaft=Resources.Load<Texture2D>("MineSkin");
        if(shaft!=null&&Resources.Load<TextAsset>("Mine")!=null){
            shaft.filterMode=FilterMode.Trilinear;shaft.anisoLevel=4;
            mineSkin=new Material(Resources.Load<Shader>("Uniform"));mineSkin.mainTexture=shaft;mineSkin.SetColor("_Faction",Color.white);
            mine=new Mesh();LoadTextured(mine,"Mine");
        }
        leaves=new Material(Resources.Load<Shader>("Grove"));leaves.mainTexture=village;
        actors=new Mesh();actors.MarkDynamic();Attach(transform,"Residents",actors,craft);
        grove=new Mesh();Attach(transform,"Woodland",grove,leaves).shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        shade=new Texture2D(768,608,TextureFormat.RGBA32,false,true);shade.wrapMode=TextureWrapMode.Clamp;
        ground.SetTexture("_Shade",shade);CreateSward();
        GraphicsMode(PlayerPrefs.GetInt("FoE.LowDetail",0)==1);
    }
    void ReleaseModels(){
        Destroy(craft);Destroy(fort);Destroy(centre);foreach(var m in trees)if(m!=null)Destroy(m);if(copper!=null){Destroy(copper);Destroy(copperSkin);}if(mine!=null){Destroy(mine);Destroy(mineSkin);}foreach(var m in treeSkins)if(m!=null)Destroy(m);Destroy(leaves);Destroy(actors);Destroy(grove);Destroy(shade);ReleaseSward();
        if(pickMesh!=null){Destroy(pickMesh);Destroy(pickMat);}
        foreach(var m in library.Values)Destroy(m);
    }
    void Scenery(){
        foreach(var g in houses.Values)Destroy(g);houses.Clear();
        var pixels=new Color32[768*608];
        for(int n=0;n<pixels.Length;n++)pixels[n]=new Color32(255,255,255,255);
        var pts=new List<V>();var tex=new List<Vector2>();var off=new List<Vector2>();var tris=new List<int>();var tint=new List<Color>();
        foreach(var a in s.Sites)if(s.Exists(a)){
            if(combat && a.X>=16 && a.X<=44 && a.Y>=48 && a.Y<=70)continue;
            int k=a.K;
            bool ore=Settlement.Ore(k);
            if(ore&&s.MineOver(a)>=0)continue;
            float width=ore?2.3f:k==0||k==10||k==Settlement.Centre?8.6f:k==8?6:k<3?5.6f:k==6?2.3f:k==7?1.94f:3.2f+(a.X*13+a.Y)%11*.12f;
            V p=new V(a.X,Height(a.X,a.Y),-a.Y);
            float r=width*5;
            for(int j=-(int)r;j<=r;j++)for(int i=-(int)r;i<=r;i++){
                int x=a.X*8+i,y=a.Y*8+j;if(x<0||x>=768||y<0||y>=608)continue;
                float d=(i*i+j*j)/(r*r);
                int index=x+y*768;
                byte v=(byte)Mathf.Min(pixels[index].r,255-132*Mathf.Pow(Mathf.Max(0,1-d),2));
                pixels[index]=new Color32(v,v,v,255);
            }
            if(k==Settlement.Mine&&a.Ready&&mine!=null){
                var obj=Attach(transform,Settlement.Names[k],mine,mineSkin).gameObject;
                obj.transform.localPosition=p;houses.Add(a,obj);
            }else if(!ore&&(k<3||k>=9)){
                Town town=k==10?s.Towns.Find(t=>t.X==a.X&&t.Y==a.Y):null;
                int key=town!=null?100+10*town.Level+(int)town.Status:k==0&&a.Ready?200+s.Era:k>=Settlement.Mine?300+2*k+(a.Ready?1:0):k+(a.Ready?0:3);
                if(!library.ContainsKey(key)){
                    var mesh=new Mesh();
                    if(k==0&&a.Ready)LoadBuilding(mesh,"Hall"+s.Era);
                    else if(a.Ready&&(k==1||k==11))LoadBuilding(mesh,"Cottage");
                    else if(a.Ready&&(k==2||k==12))LoadBuilding(mesh,"Storehouse");
                    else if((k==9||k==13)&&a.Ready)LoadTextured(mesh,"Barracks");
                    else if(k==Settlement.Centre&&a.Ready)LoadTextured(mesh,"TownCenter");
                    else{
                        if(k==Settlement.Mine)builder.Mine(a.Ready);
                        else if(k==Settlement.Foundry)builder.Foundry(a.Ready);
                        else if(town!=null)builder.Fortress(town.Level,Banner(town));
                        else if(k==Settlement.Centre)builder.House(9,false);
                        else builder.House(k>=11?k-10:k,a.Ready);
                        builder.Finish(mesh);
                    }
                    library.Add(key,mesh);
                }
                var obj=Attach(transform,Settlement.Names[k],library[key],(k==9||k==13)&&a.Ready&&town==null?fort:k==Settlement.Centre&&a.Ready?centre:craft).gameObject;
                obj.transform.localPosition=p;obj.transform.localRotation=Quaternion.Euler(0,k==0?15:k==9||k==Settlement.Centre?0:-23,0);houses.Add(a,obj);
                // Neighbouring garrisons stand in tighter towns, so their barracks is drawn smaller.
                if(k==13)obj.transform.localScale=V.one*.8f;
            }else if(k==14&&copper!=null){
                var obj=Attach(transform,Settlement.Names[k],copper,copperSkin).gameObject;
                obj.transform.localPosition=p;obj.transform.localRotation=Quaternion.Euler(0,(a.X*71+a.Y*29)%360,0);
                obj.transform.localScale=V.one*width;houses.Add(a,obj);
            }else if(k>=3&&k<=5&&trees[k-3,1]!=null){
                // Trees are textured models, 1 unit tall in the file, turned and sized by position.
                int pick=(a.X*7+a.Y*3)%2;
                var obj=Attach(transform,Settlement.Names[k],trees[k-3,pick],treeSkins[k-3,pick]).gameObject;
                obj.transform.localPosition=p;obj.transform.localRotation=Quaternion.Euler(0,(a.X*53+a.Y*97)%360,0);
                obj.transform.localScale=V.one*width*treeHeights[k-3];houses.Add(a,obj);
            }else{
                Rect uv=atlas[ore?6:k];float h=width*uv.height/uv.width;
                // Deposits reuse the stone sprite, tinted copper or tin.
                Color hue=k==14?new Color(1,.62f,.38f):k==15?new Color(.8f,.88f,.98f):Color.white;
                int n=pts.Count;
                for(int j=0;j<4;j++){
                    bool east=j==1||j==2,top=j>=2;
                    pts.Add(p+V.up*.03f);
                    tex.Add(new Vector2((east?uv.xMax:uv.xMin)/1254f,1-(top?uv.yMin:uv.yMax)/1254f));
                    float y=top?h:0;
                    off.Add(new Vector2(width*(east?.5f:-.5f),y-width*(k==8?.29f:.09f)));
                    tint.Add(hue*(.72f+.016f*((a.X+a.Y)%12)));
                }
                tris.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
        }
        grove.Clear();grove.SetVertices(pts);grove.SetColors(tint);grove.SetUVs(0,tex);grove.SetUVs(1,off);grove.SetTriangles(tris,0);
        grove.bounds=new Bounds(new V(48,3,-38),new V(110,22,90));
        shade.SetPixels32(pixels);shade.Apply(false);
    }
    void SyncModels(float dt){
        int era=s.Era;
        int key=s.Sites.Count*7+era;
        foreach(var t in s.Towns)key=unchecked(key*31+t.Level*5+(int)t.Status);
        foreach(var a in s.Sites)key=unchecked(key*31+(a.Ready?1:0)+(s.Exists(a)?2:0));
        if(lastWorld!=s||key!=lastKey){if(lastWorld!=s){poses.Clear();ClearFallen();ClearPeasants();}lastWorld=s;lastKey=key;Scenery();}
        int i=0;
        bool steel=s.Known(5);
        SyncGuards(dt);DropSpears();DropPeasants();SyncFallen(dt);
        foreach(var u in s.People){
            if(u.Musket)continue;
            // Miners at work are inside the mine, out of sight.
            if(u.Inside){PeasantView hid;if(peasants.TryGetValue(u,out hid))hid.root.gameObject.SetActive(false);poses.Remove(u);continue;}
            V dest=new V((float)u.X,0,-(float)u.Y);
            Pose pose;if(!poses.TryGetValue(u,out pose)){pose=new Pose{pos=dest};poses.Add(u,pose);}
            float stride=0;
            V delta=dest-pose.pos;
            bool walking=delta.sqrMagnitude>.0004f;
            if(!s.Paused){
                if(walking){
                    pose.angle=Mathf.MoveTowardsAngle(pose.angle,Mathf.Atan2(delta.x,delta.z)*Mathf.Rad2Deg,dt*640*s.Rate);
                    var next=V.MoveTowards(pose.pos,dest,dt*3.3f*s.Rate);
                    stride=V.Distance(next,pose.pos);pose.cycle+=stride*5.4f;pose.pos=next;
                }
            }
            int tool=0;
            float swing=0,since=1;
            if(!u.Soldier&&u.Job>=0&&u.Job<s.Sites.Count&&!walking&&u.Path.Count==0&&u.Carry==0){
                var site=s.Sites[u.Job];
                // The hammer builds, the pickaxe quarries stone and ore, the axe fells trees.
                tool=!site.Ready?3:site.K==6||Settlement.Ore(site.K)?2:site.K>=3&&site.K<=5?1:0;
                // One blow every 1.1 s with the axe, 1.5 s with the pick and 0.6 s with the hammer:
                // a slow wind-up, then a quick strike; the blow lands as the phase wraps.
                float period=tool==1?11:tool==2?15:6,phase=Mathf.Repeat((s.Tick+i*3+clock*10f)/period,1);
                swing=Mathf.SmoothStep(0,1,phase<.68f?1-phase/.68f:(phase-.68f)/.32f);since=phase*period/10;
                pose.angle=Mathf.Atan2(site.X-dest.x,-site.Y-dest.z)*Mathf.Rad2Deg;
            }
            V p=pose.pos;p.y=Height(p.x,-p.z);
            if(u.Soldier){
                Spear(u,p,pose.angle,stride,walking,dt);
                if(u.Selected)builder.Ring(p,pose.angle);
                i++;continue;
            }
            Peasant(u,p,pose.angle,pose.cycle,walking,swing,tool,dt);
            builder.Gear(p,pose.angle,swing,tool,since,u.Carry>0,u.Selected);i++;
        }
        builder.Finish(actors);
    }
 }
}




