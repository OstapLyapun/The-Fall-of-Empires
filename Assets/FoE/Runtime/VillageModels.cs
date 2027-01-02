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
    // Finished houses: the textured two-storey timber house.
    Material houseSkin;
    // The academy of sciences: a domed stone palace with a portico; without the model it is a large house.
    Material academySkin;
    // Hunting lodge, fishery and the deer of the woods: textured models, or nothing when they are missing.
    Material lodgeSkin,fisherySkin,deerSkin,sawmillSkin,marketSkin,foundrySkin,millSkin;Mesh deer,mill,millSails;
    // The mill's sails turn on the rotor's axis, tilted back, about the hub (from SourceArt/windmill_bake.py).
    static readonly V MillHub=new V(0,5.906f,-2.606f),MillAxis=new V(0,-.14f,.99f);
    readonly List<Transform> mills=new List<Transform>();
    // The wheat around a mill, one tile a cell (SourceArt/field.py): ripe, or stubble where it was reaped.
    Material fieldSkin;Mesh wheat,stubble;
    sealed class Crop {public Place site;public int cell;public MeshFilter tile;public bool cut;}
    readonly List<Crop> crops=new List<Crop>();
    // Winter: the meadow texture swapped for a snowy copy and a sheet of ice laid over the river;
    // in a generated world the coast skin turns all the water to ice.
    Texture grass;Texture2D snow,iceSkin;Mesh iceSheet;Material iceMat;GameObject ice;bool wintry;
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
        QualitySettings.antiAliasing=low?0:4;
        if(RenderSettings.sun!=null)RenderSettings.sun.shadows=low?LightShadows.None:LightShadows.Soft;
        ground.SetFloat("_Ripples",low?0:1);if(blades!=null)blades.SetFloat("_Wind",low?0:1);
    }
    void CreateModels(){
        QualitySettings.shadows=ShadowQuality.All;
        QualitySettings.shadowDistance=205;QualitySettings.shadowCascades=4;
        QualitySettings.anisotropicFiltering=AnisotropicFiltering.ForceEnable;
        var sun=new GameObject("Afternoon sun").AddComponent<Light>();
        sun.transform.SetParent(transform,false);sun.type=LightType.Directional;
        sun.transform.rotation=Quaternion.LookRotation(new V(.55f,-1,.45f));sun.shadows=LightShadows.Soft;
        sun.shadowBias=.14f;sun.shadowNormalBias=.32f;sun.shadowStrength=.83f;
        sun.shadowResolution=UnityEngine.Rendering.LightShadowResolution.VeryHigh;RenderSettings.sun=sun;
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
        var home=Resources.Load<Texture2D>("HouseSkin");
        if(home!=null&&Resources.Load<TextAsset>("House")!=null){
            home.filterMode=FilterMode.Trilinear;home.anisoLevel=4;
            houseSkin=new Material(Resources.Load<Shader>("Uniform"));houseSkin.mainTexture=home;houseSkin.SetColor("_Faction",Color.white);
        }
        var study=Resources.Load<Texture2D>("AcademySkin");
        if(study!=null&&Resources.Load<TextAsset>("Academy")!=null){
            study.filterMode=FilterMode.Trilinear;study.anisoLevel=4;
            academySkin=new Material(Resources.Load<Shader>("Uniform"));academySkin.mainTexture=study;academySkin.SetColor("_Faction",Color.white);
        }
        lodgeSkin=Skin("Lodge");fisherySkin=Skin("Fishery");deerSkin=Skin("Deer");sawmillSkin=Skin("Sawmill");marketSkin=Skin("Market");foundrySkin=Skin("Foundry");millSkin=Skin("Mill");
        if(millSkin!=null){mill=new Mesh();LoadTextured(mill,"Mill");millSails=new Mesh();LoadTextured(millSails,"MillSails");}
        fieldSkin=Skin("Field");
        if(fieldSkin!=null&&Resources.Load<TextAsset>("FieldStubble")!=null){wheat=new Mesh();LoadTextured(wheat,"Field");stubble=new Mesh();LoadTextured(stubble,"FieldStubble");}
        if(deerSkin!=null){deer=new Mesh();LoadTextured(deer,"Deer");}
        grass=ground.mainTexture;snow=Snowy(grass);
        iceSkin=IceTexture();iceMat=new Material(Resources.Load<Shader>("Uniform"));iceMat.mainTexture=iceSkin;iceMat.SetColor("_Faction",Color.white);
        iceSheet=IceSheet();wintry=false;
        leaves=new Material(Resources.Load<Shader>("Grove"));leaves.mainTexture=village;
        actors=new Mesh();actors.MarkDynamic();Attach(transform,"Residents",actors,craft);
        grove=new Mesh();Attach(transform,"Woodland",grove,leaves).shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        shade=new Texture2D(768,608,TextureFormat.RGBA32,false,true);shade.wrapMode=TextureWrapMode.Clamp;
        ground.SetTexture("_Shade",shade);CreateSward();
        GraphicsMode(PlayerPrefs.GetInt("FoE.LowDetail",0)==1);
    }
    void ReleaseModels(){
        ReleaseHarbour();ReleaseBoats();
        Destroy(craft);Destroy(fort);Destroy(centre);foreach(var m in trees)if(m!=null)Destroy(m);if(copper!=null){Destroy(copper);Destroy(copperSkin);}if(mine!=null){Destroy(mine);Destroy(mineSkin);}if(houseSkin!=null)Destroy(houseSkin);if(academySkin!=null)Destroy(academySkin);foreach(var m in new[]{lodgeSkin,fisherySkin,deerSkin,sawmillSkin,marketSkin,foundrySkin,millSkin,fieldSkin})if(m!=null)Destroy(m);if(mill!=null){Destroy(mill);Destroy(millSails);}if(wheat!=null){Destroy(wheat);Destroy(stubble);}if(deer!=null)Destroy(deer);Destroy(snow);Destroy(iceSkin);Destroy(iceSheet);Destroy(iceMat);foreach(var m in treeSkins)if(m!=null)Destroy(m);Destroy(leaves);Destroy(actors);Destroy(grove);Destroy(shade);ReleaseSward();if(preview!=null){Destroy(previewSkin);Destroy(earthSkin);Destroy(earth);}
        if(pickMesh!=null){Destroy(pickMesh);Destroy(pickMat);}
        ClearConformed();
        foreach(var m in library.Values)Destroy(m);
    }
    // A building stands at the mean height of its plot; Conform then fits its foot to the slope.
    float Seat(Place a){
        float sum=0;int r=a.Radius,n=0;
        for(int j=-r;j<=r;j+=Mathf.Max(1,r))for(int i=-r;i<=r;i+=Mathf.Max(1,r)){sum+=Height(a.X+i,a.Y+j);n++;}
        return sum/n;
    }
    // Buildings follow the height map: each vertex near the ground is raised or lowered onto the terrain
    // under it, less and less towards the roof, so the walls stand on the slope, stay upright and the
    // roof stays level. A building on flat ground keeps the shared mesh; a fitted copy is its own.
    readonly List<Mesh> conformed=new List<Mesh>();
    void Conform(GameObject obj){
        var filter=obj.GetComponent<MeshFilter>();
        if(filter==null||filter.sharedMesh==null)return;
        var t=obj.transform;var src=filter.sharedMesh;
        var place=Matrix4x4.TRS(t.localPosition,t.localRotation,t.localScale);
        var pts=src.vertices;var moved=new V[pts.Length];
        float bottom=src.bounds.min.y,rise=Mathf.Clamp(src.bounds.size.y*.5f,.8f,3),scale=t.localScale.y;
        bool flat=true;
        for(int i=0;i<pts.Length;i++){
            float w=Mathf.Clamp01(1-(pts[i].y-bottom)/rise);
            moved[i]=pts[i];if(w<=0)continue;
            V q=place.MultiplyPoint3x4(pts[i]);
            float lift=(Height(q.x,-q.z)-t.localPosition.y)*w;
            if(Mathf.Abs(lift)>.01f)flat=false;
            moved[i].y+=lift/scale;
        }
        if(flat)return;
        var mesh=Instantiate(src);mesh.name=src.name;mesh.vertices=moved;mesh.RecalculateBounds();
        filter.sharedMesh=mesh;conformed.Add(mesh);
    }
    void ClearConformed(){foreach(var m in conformed)Destroy(m);conformed.Clear();}
    Material Skin(string name){
        var look=Resources.Load<Texture2D>(name+"Skin");
        if(look==null||Resources.Load<TextAsset>(name)==null)return null;
        look.filterMode=FilterMode.Trilinear;look.anisoLevel=4;
        var m=new Material(Resources.Load<Shader>("Uniform"));m.mainTexture=look;m.SetColor("_Faction",Color.white);return m;
    }
    // Textured buildings from Meshy and the procedural PBR foundry, baked to one texture each;
    // null falls back to the building drawn in code.
    Material Hunting(int k){return k==Settlement.Lodge?lodgeSkin:k==Settlement.Fishery?fisherySkin:k==Settlement.Sawmill?sawmillSkin:k==Settlement.Market?marketSkin:k==Settlement.Foundry?foundrySkin:null;}
    static string Model(int k){return k==Settlement.Lodge?"Lodge":k==Settlement.Fishery?"Fishery":k==Settlement.Sawmill?"Sawmill":k==Settlement.Foundry?"Foundry":"Market";}
    static int WorkStage(Place a){
        if(a.Ready||a.Foreign==0&&a.K!=Settlement.Port)return -1;
        int total=Settlement.BuildWork(a.ModelKind);
        return (total-a.Work)*3/total;
    }
    void Scenery(){
        foreach(var g in houses.Values)Destroy(g);houses.Clear();ports.Clear();mills.Clear();crops.Clear();ClearBoats();ClearConformed();
        var pixels=new Color32[768*608];
        for(int n=0;n<pixels.Length;n++)pixels[n]=new Color32(255,255,255,255);
        var pts=new List<V>();var tex=new List<Vector2>();var off=new List<Vector2>();var tris=new List<int>();var tint=new List<Color>();
        bool masked=Settlement.Landform>=0;ClearCoastShade();
        foreach(var a in s.Sites)if(s.Exists(a)){
            if(combat && Mathf.Abs(a.X-Settlement.BattleX)<=14 && a.Y>=Settlement.BattleY-9 && a.Y<=Settlement.BattleY+13)continue;
            int k=a.ModelKind;
            bool ore=Settlement.Ore(k);
            if(ore&&s.CoveredDeposit(a))continue;
            float width=ore?2.3f:k==0||k==10||k==Settlement.Centre?8.6f:k==Settlement.Academy?8f:k==8?(mill==null?6:a.Foreign==0&&s.Fields?11:8):k<3?5.6f:k==6?2.3f:k==7?1.94f:3.2f+(a.X*13+a.Y)%11*.12f;
            V p=new V(a.X,Seat(a),-a.Y);
            // The shade map lies in the meadow's frame, 8 pixels to its cell.
            float r=width*5/(float)Settlement.Scale;
            int cx=Mathf.RoundToInt((float)Settlement.PX(a.X)*8),cy=Mathf.RoundToInt((float)Settlement.PY(a.Y)*8);
            if(masked){ShadeCoast(a.X,a.Y,width*.625f);r=-1;}
            for(int j=-(int)r;j<=r;j++)for(int i=-(int)r;i<=r;i++){
                int x=cx+i,y=cy+j;if(x<0||x>=768||y<0||y>=608)continue;
                float d=(i*i+j*j)/(r*r);
                int index=x+y*768;
                byte v=(byte)(255-132*Mathf.Pow(Mathf.Max(0,1-d),2));
                pixels[index]=new Color32((byte)Mathf.Min(pixels[index].r,v),(byte)Mathf.Min(pixels[index].g,v),(byte)Mathf.Min(pixels[index].b,v),255);
            }
            CastShade(a,k,width,masked?null:pixels);
            int stage=WorkStage(a);
            if(k==Settlement.Port&&a.Ready){
                houses.Add(a,PlaceHarbour(a.X,a.Y));
            }else if(stage>=0){
                int key=500+stage;
                if(!library.ContainsKey(key)){
                    var mesh=new Mesh();builder.BuildingSite(stage);builder.Finish(mesh);library.Add(key,mesh);
                }
                var frame=Attach(transform,"Будівництво",library[key],craft).gameObject;
                frame.transform.localPosition=p;houses.Add(a,frame);Conform(frame);
            }else if(k==Settlement.Deer){
                // One to three deer, as many as the herd still has, grazing about the spot.
                if(deer==null)continue;
                int head=Mathf.Clamp((a.Left+19)/20,1,3);
                for(int n=0;n<head;n++){
                    float turn=(a.X*71+a.Y*29+n*137)%360;
                    var spot=new V(a.X+Mathf.Cos(n*2.1f+a.Y)*(n==0?0:1.1f),0,-a.Y-Mathf.Sin(n*2.1f+a.X)*(n==0?0:1.1f));
                    spot.y=Height(spot.x,-spot.z);
                    var obj=Attach(transform,Settlement.Names[k],deer,deerSkin).gameObject;
                    obj.transform.localPosition=spot;obj.transform.localRotation=Quaternion.Euler(0,turn,0);
                    obj.transform.localScale=V.one*(.9f+.1f*((a.X+n)%3));
                    if(n==0)houses.Add(a,obj);else obj.transform.SetParent(houses[a].transform,true);
                }
            }else if(k==8&&a.Ready&&mill!=null){
                // The mill stands in the middle of its wheat, sails to the south.
                var obj=Attach(transform,Settlement.Names[k],mill,millSkin).gameObject;
                obj.transform.localPosition=p;houses.Add(a,obj);Conform(obj);
                var sails=Attach(obj.transform,"Крила",millSails,millSkin).transform;
                sails.localPosition=MillHub;mills.Add(sails);
                if(wheat!=null)Field(a,obj.transform,p);
            }else if(k==Settlement.Mine&&a.Ready&&mine!=null){
                var obj=Attach(transform,Settlement.Names[k],mine,mineSkin).gameObject;
                obj.transform.localPosition=p;houses.Add(a,obj);Conform(obj);
            }else if(!ore&&(k<3||k>=9)){
                Town town=k==10?s.Towns.Find(t=>t.X==a.X&&t.Y==a.Y):null;
                int key=town!=null?100+10*town.Level+(int)town.Status:k==0&&a.Ready?200+s.Era:k>=Settlement.Mine?300+2*k+(a.Ready?1:0):k+(a.Ready?0:3);
                if(!library.ContainsKey(key)){
                    var mesh=new Mesh();
                    if(k==0&&a.Ready)LoadBuilding(mesh,"Hall"+s.Era);
                    else if(a.Ready&&(k==1||k==11)){if(houseSkin!=null)LoadTextured(mesh,"House");else LoadBuilding(mesh,"Cottage");}
                    else if(a.Ready&&(k==2||k==12))LoadBuilding(mesh,"Storehouse");
                    else if((k==9||k==13)&&a.Ready)LoadTextured(mesh,"Barracks");
                    else if(k==Settlement.Centre&&a.Ready)LoadTextured(mesh,"TownCenter");
                    else if(k==Settlement.Academy&&a.Ready&&academySkin!=null)LoadTextured(mesh,"Academy");
                    else if(a.Ready&&Hunting(k)!=null)LoadTextured(mesh,Model(k));
                    else{
                        if(k==Settlement.Mine)builder.Mine(a.Ready);
                        else if(k==Settlement.Foundry)builder.Foundry(a.Ready);
                        else if(town!=null)builder.Fortress(town.Level,Banner(town));
                        else if(k==Settlement.Centre||k==Settlement.Academy)builder.House(9,false);
                        else builder.House(k>=11?k-10:k,a.Ready);
                        builder.Finish(mesh);
                    }
                    library.Add(key,mesh);
                }
                var obj=Attach(transform,Settlement.Names[k],library[key],(k==9||k==13)&&a.Ready&&town==null?fort:k==Settlement.Centre&&a.Ready?centre:k==Settlement.Academy&&a.Ready&&academySkin!=null?academySkin:a.Ready&&Hunting(k)!=null?Hunting(k):(k==1||k==11)&&a.Ready&&houseSkin!=null?houseSkin:craft).gameObject;
                obj.transform.localPosition=p;obj.transform.localRotation=Quaternion.Euler(0,k==0?15:k==9||k==Settlement.Centre||k==Settlement.Academy||Hunting(k)!=null?0:-23,0);houses.Add(a,obj);
                // Neighbouring garrisons stand in tighter towns, so their barracks is drawn smaller.
                if(k==13)obj.transform.localScale=V.one*.8f;
                Conform(obj);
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
        grove.bounds=new Bounds(new V(Settlement.W/2f,3,-Settlement.H/2f),new V(Settlement.W+14,22,Settlement.H+14));
        shadeBase=pixels;PaintTrails();
    }
    // Trails (Settlement.Trails) over the shade of the buildings: the grass on them lies flat and, in a
    // generated world, the coast skin paints them trodden earth. Repainted when a trail is added.
    // How tall a building or a tree stands for its shadow, in cells; 0 throws none.
    static float Stature(int k){
        switch(k){
        case 0:case 9:case 13:return 5.5f;case 10:case 18:case Settlement.Academy:return 6;
        case 1:case 11:return 4.2f;case 2:case 12:return 3.2f;case 3:return 5;case 4:return 6.5f;case 5:return 5.5f;
        case 6:return 1.2f;case 8:return 7;case Settlement.Mine:return 2.6f;case Settlement.Foundry:return 5;
        case Settlement.Razed:return 1.4f;case Settlement.Lodge:case Settlement.Fishery:return 3.4f;
        case Settlement.Sawmill:return 4.5f;case Settlement.Market:return 3;case Settlement.Port:return 3;
        default:return 0;
        }
    }
    // The shadow a building or a tree throws on the ground away from the afternoon sun: a soft band
    // from its foot to where the light past its top meets the ground, the longer the taller it is;
    // a tree throws a thin trunk and a round crown. It darkens the coast skin of a generated world,
    // or the red channel of the meadow's shade map; the green channel keeps the footprints alone,
    // where the grass folds down.
    void CastShade(Place a,int k,float width,Color32[] pixels){
        float h=Stature(k);if(h<=0)return;
        bool tree=k>=3&&k<=5;
        float r=tree?1.2f+(a.X*7+a.Y)%5*.08f:Mathf.Min(width*.36f,3.2f);
        int steps=Mathf.CeilToInt(h*.71f/.3f)+1;
        for(int n=0;n<=steps;n++){
            float t=n/(float)steps,x=a.X+.55f*h*t,y=a.Y-.45f*h*t;
            float rad=tree?(t<.4f?.3f:r*(1-.3f*Mathf.Abs(t-.72f)/.32f)):r*(1-.22f*t);
            Darken(x,y,rad,tree?.42f:.5f,pixels);
        }
    }
    void Darken(float x,float y,float radius,float strength,Color32[] pixels){
        if(pixels==null){
            if(coast==null)return;
            int i0=Mathf.Max(0,(int)((x-radius-ReliefX)/CoastStep)),i1=Mathf.Min(coastW-1,(int)((x+radius-ReliefX)/CoastStep)+1);
            int j0=Mathf.Max(0,(int)((y-radius-ReliefY)/CoastStep)),j1=Mathf.Min(coastH-1,(int)((y+radius-ReliefY)/CoastStep)+1);
            for(int j=j0;j<=j1;j++)for(int i=i0;i<=i1;i++){
                float dx=ReliefX+i*CoastStep-x,dy=ReliefY+j*CoastStep-y,f=Mathf.Clamp01((1-Mathf.Sqrt(dx*dx+dy*dy)/radius)*2.2f);
                int v=i+j*coastW;coastShade[v]=Mathf.Min(coastShade[v],1-strength*f);
            }
            return;
        }
        float r=radius*8/(float)Settlement.Scale;
        int cx=Mathf.RoundToInt((float)Settlement.PX(x)*8),cy=Mathf.RoundToInt((float)Settlement.PY(y)*8);
        for(int j=-(int)r;j<=r;j++)for(int i=-(int)r;i<=r;i++){
            int u=cx+i,v=cy+j;if(u<0||u>=768||v<0||v>=608)continue;
            float f=Mathf.Clamp01((1-Mathf.Sqrt(i*i+j*j)/r)*2.2f);
            int index=u+v*768;var c=pixels[index];
            c.r=(byte)Mathf.Min(c.r,255*(1-strength*f));pixels[index]=c;
        }
    }
    Color32[] shadeBase;int trailsShown=-1;float trailsAt;
    void PaintTrails(){
        var px=(Color32[])shadeBase.Clone();
        if(coastTrail!=null)System.Array.Clear(coastTrail,0,coastTrail.Length);
        if(s.Trails!=null)foreach(int c in s.Trails){
            int x=c%Settlement.W,y=c/Settlement.W;
            float r=.8f*8/(float)Settlement.Scale;
            int cx=Mathf.RoundToInt((float)Settlement.PX(x)*8),cy=Mathf.RoundToInt((float)Settlement.PY(y)*8);
            for(int j=-(int)r;j<=r;j++)for(int i=-(int)r;i<=r;i++){
                int u=cx+i,v=cy+j;if(u<0||u>=768||v<0||v>=608)continue;
                float d=(i*i+j*j)/(r*r);if(d>=1)continue;
                int index=u+v*768;byte tone=(byte)(255-40*Mathf.Min(1,1.6f*(1-d)));var was=px[index];
                px[index]=new Color32((byte)Mathf.Min(was.r,tone),(byte)Mathf.Min(was.g,tone),(byte)Mathf.Min(was.b,tone),255);
            }
            if(coastTrail==null)continue;
            int i0=Mathf.Max(0,(int)((x-1-ReliefX)/CoastStep)),i1=Mathf.Min(coastW-1,(int)((x+1-ReliefX)/CoastStep)+1);
            int j0=Mathf.Max(0,(int)((y-1-ReliefY)/CoastStep)),j1=Mathf.Min(coastH-1,(int)((y+1-ReliefY)/CoastStep)+1);
            for(int j=j0;j<=j1;j++)for(int i=i0;i<=i1;i++){
                float dx=ReliefX+i*CoastStep-x,dy=ReliefY+j*CoastStep-y;
                int v=i+j*coastW;coastTrail[v]=Mathf.Max(coastTrail[v],Mathf.Clamp01(1.4f*(1-Mathf.Sqrt(dx*dx+dy*dy)/.9f)));
            }
        }
        shade.SetPixels32(px);shade.Apply(false);TintCoast();
        trailsShown=s.Trails==null?0:s.Trails.Count;trailsAt=Time.unscaledTime+1;
    }
    void Winterize(){
        if(s.Winter==wintry)return;
        wintry=s.Winter;ground.mainTexture=wintry&&snow!=null?snow:grass;ice.SetActive(wintry&&Settlement.Landform<0);TintCoast();
    }
    // A snowy copy of the meadow: the texture is not readable, so it is copied through a render target.
    static Texture2D Snowy(Texture src){
        if(src==null)return null;
        int w=src.width,h=src.height;
        var rt=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
        Graphics.Blit(src,rt);var prev=RenderTexture.active;RenderTexture.active=rt;
        var t=new Texture2D(w,h,TextureFormat.RGBA32,true);t.ReadPixels(new Rect(0,0,w,h),0,0);
        RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);
        var px=t.GetPixels32();
        for(int i=0;i<px.Length;i++){
            var c=px[i];float lum=(c.r*.3f+c.g*.59f+c.b*.11f)/255f;
            // Snow lies thick; the darkest tufts of grass still show through.
            float cover=Mathf.Clamp(.35f+(lum-.25f)*4,.55f,.96f);
            float v=.86f+.24f*lum;
            px[i]=new Color32((byte)Mathf.Lerp(c.r,232*v,cover),(byte)Mathf.Lerp(c.g,238*v,cover),(byte)Mathf.Lerp(c.b,248*v,cover),255);
        }
        t.SetPixels32(px);t.wrapMode=src.wrapMode;t.filterMode=FilterMode.Trilinear;t.anisoLevel=4;t.Apply(true);return t;
    }
    // Pale blue ice with frost and a net of cracks.
    static Texture2D IceTexture(){
        const int n=256;var t=new Texture2D(n,n,TextureFormat.RGBA32,true);var px=new Color32[n*n];
        var rng=new System.Random(7);var crack=new float[n*n];
        for(int k=0;k<26;k++){
            float x=rng.Next(n),y=rng.Next(n),a=(float)rng.NextDouble()*6.28f;
            for(int step=0;step<200;step++){
                a+=((float)rng.NextDouble()-.5f)*.35f;x=(x+Mathf.Cos(a)*.7f+n)%n;y=(y+Mathf.Sin(a)*.7f+n)%n;
                crack[(int)x+(int)y*n]=1;
            }
        }
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            float f=Mathf.PerlinNoise(x*.035f,y*.035f)*.6f+Mathf.PerlinNoise(x*.13f,y*.13f)*.4f;
            float c=crack[x+y*n];
            float r=Mathf.Lerp(150,222,f),g=Mathf.Lerp(190,236,f),b=Mathf.Lerp(212,246,f);
            if(c>0){r*=.72f;g*=.8f;b*=.88f;}
            px[x+y*n]=new Color32((byte)r,(byte)g,(byte)b,255);
        }
        t.SetPixels32(px);t.wrapMode=TextureWrapMode.Repeat;t.filterMode=FilterMode.Trilinear;t.Apply(true);return t;
    }
    // A strip over the river bed, just above the water, following the banks.
    static Mesh IceSheet(){
        var pts=new List<V>();var uv=new List<Vector2>();var tris=new List<int>();var nor=new List<V>();
        for(int j=0;j<=160;j++){
            float y=-4+j*.53f,b=(float)Settlement.Bank(y);
            foreach(float x in new[]{b-.35f,b+6.35f}){pts.Add(new V(x,.035f,-y));uv.Add(new Vector2(x*.12f,y*.12f));nor.Add(V.up);}
            if(j>0){int k=pts.Count-4;tris.AddRange(new[]{k,k+2,k+1,k+1,k+2,k+3});}
        }
        var m=new Mesh();m.SetVertices(pts);m.SetNormals(nor);m.SetUVs(0,uv);m.SetTriangles(tris,0);m.RecalculateBounds();return m;
    }
    // Placement preview: the finished model, see-through, over a patch of trodden earth with a coloured rim.
    bool previewOn,previewOk;int previewKind=-1,previewX,previewY;
    GameObject preview,patch;MeshFilter previewShape;Material previewSkin,earthSkin;Mesh earth;
    int shownKind=-1,shownX=-999,shownY=-999;bool shownOk;
    bool PreviewReady {get{return Shader.Find("Sprites/Default")!=null;}}
    Mesh Finished(int k,out Texture look){
        look=Texture2D.whiteTexture;
        if(k==Settlement.Port){LoadHarbour();look=portSkin.mainTexture;return portPreview;}
        if(k==Settlement.Mine&&mine!=null){look=mineSkin.mainTexture;return mine;}
        if(k==8&&mill!=null){look=millSkin.mainTexture;return mill;}
        if((k==1)&&houseSkin!=null)look=houseSkin.mainTexture;
        else if(k==9)look=fort.mainTexture;
        else if(k==Settlement.Centre)look=centre.mainTexture;
        else if(k==Settlement.Academy&&academySkin!=null)look=academySkin.mainTexture;
        else if(Hunting(k)!=null)look=Hunting(k).mainTexture;
        int key=k>=Settlement.Mine?300+2*k+1:k;
        if(!library.ContainsKey(key)){
            var mesh=new Mesh();
            if(k==1){if(houseSkin!=null)LoadTextured(mesh,"House");else LoadBuilding(mesh,"Cottage");}
            else if(k==2)LoadBuilding(mesh,"Storehouse");
            else if(k==9)LoadTextured(mesh,"Barracks");
            else if(k==Settlement.Centre)LoadTextured(mesh,"TownCenter");
            else if(k==Settlement.Academy&&academySkin!=null)LoadTextured(mesh,"Academy");
            else if(Hunting(k)!=null)LoadTextured(mesh,Model(k));
            else{
                if(k==Settlement.Mine)builder.Mine(true);
                else if(k==Settlement.Foundry)builder.Foundry(true);
                else builder.House(k==Settlement.Academy?9:k,true);
                builder.Finish(mesh);
            }
            library.Add(key,mesh);
        }
        return library[key];
    }
    void SyncPreview(){
        if(!previewOn||previewKind<0||!PreviewReady){if(preview!=null){preview.SetActive(false);patch.SetActive(false);}shownKind=-1;return;}
        var sprite=Shader.Find("Sprites/Default");
        if(preview==null){
            previewSkin=new Material(sprite);earthSkin=new Material(sprite);earthSkin.mainTexture=Texture2D.whiteTexture;
            preview=new GameObject("Placement preview");preview.transform.SetParent(transform,false);
            previewShape=preview.AddComponent<MeshFilter>();
            var r=preview.AddComponent<MeshRenderer>();r.sharedMaterial=previewSkin;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
            earth=new Mesh();earth.MarkDynamic();
            patch=new GameObject("Placement ground");patch.transform.SetParent(transform,false);
            patch.AddComponent<MeshFilter>().sharedMesh=earth;
            var e=patch.AddComponent<MeshRenderer>();e.sharedMaterial=earthSkin;e.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;e.receiveShadows=false;
        }
        preview.SetActive(true);patch.SetActive(true);
        if(previewKind!=shownKind){Texture look;previewShape.sharedMesh=Finished(previewKind,out look);previewSkin.mainTexture=look;}
        if(previewKind==shownKind&&previewX==shownX&&previewY==shownY&&previewOk==shownOk)return;
        shownKind=previewKind;shownX=previewX;shownY=previewY;shownOk=previewOk;
        int k=previewKind;
        var spot=new Place{K=k,X=previewX,Y=previewY};
        preview.transform.localPosition=new V(previewX,Seat(spot),-previewY);
        preview.transform.localRotation=Quaternion.Euler(0,k==8||k==9||k==Settlement.Centre||k==Settlement.Academy||Hunting(k)!=null?0:-23,0);
        if(k==Settlement.Port)OrientHarbour(preview.transform,previewX,previewY);
        else preview.transform.localScale=V.one;
        previewSkin.color=previewOk?new Color(.82f,1,.82f,.62f):new Color(1,.5f,.45f,.58f);
        // Trodden earth: brown and soft-edged, with a thin rim at the edge of the plot.
        float reach=k==8?(s.Fields?Settlement.FieldReach+.5f:4f):k==Settlement.Centre||k==Settlement.Academy?4.6f:k==Settlement.Mine?3.2f:3.1f;
        var rim=previewOk?new Color32(110,235,120,200):new Color32(240,90,70,210);
        var pts=new List<V>();var tint=new List<Color32>();var tris=new List<int>();
        const int Around=40;float[] rings={0,.35f,.7f,.92f,.97f,1.03f};
        foreach(float f in rings)for(int i=0;i<Around;i++){
            float ang=i*Mathf.PI*2/Around,x=previewX+Mathf.Cos(ang)*reach*f,y=previewY+Mathf.Sin(ang)*reach*f;
            pts.Add(new V(x,Height(x,y)+.07f,-y));
            byte dust=(byte)(f<.7f?150:f<.92f?110:0);
            tint.Add(f<.95f?new Color32(92,72,46,dust):f<1?rim:new Color32(rim.r,rim.g,rim.b,0));
        }
        for(int r=0;r+1<rings.Length;r++)for(int i=0;i<Around;i++){
            int a=r*Around+i,b=r*Around+(i+1)%Around,c=a+Around,d=b+Around;
            tris.AddRange(new[]{a,c,b,b,c,d});
        }
        earth.Clear();earth.SetVertices(pts);earth.SetColors(tint);earth.SetTriangles(tris,0);earth.RecalculateBounds();
    }
    // Tiles of wheat on every dry cell of the field, each at the height of its own ground. A neighbour's
    // mill, which keeps to its plot, gets a single ring of wheat around it.
    void Field(Place a,Transform mill,V p){
        int reach=a.Foreign==0&&s.Fields?Settlement.FieldReach:a.Radius+1;
        for(int j=a.Y-reach;j<=a.Y+reach;j++)for(int i=a.X-reach;i<=a.X+reach;i++){
            if(Settlement.Distance(i,j,a)<=a.Radius||i<0||j<0||i>=Settlement.W||j>=Settlement.H||Settlement.Water(i,j))continue;
            int cell=i+j*Settlement.W;bool cut=Settlement.Reaped(a,cell);
            var tile=Attach(mill,"Поле",cut?stubble:wheat,fieldSkin);
            tile.transform.localPosition=new V(i-a.X,Height(i,j)-p.y,a.Y-j);
            tile.transform.localRotation=Quaternion.Euler(0,(i*7+j*3)%2*180,0);
            crops.Add(new Crop{site=a,cell=cell,tile=tile.GetComponent<MeshFilter>(),cut=cut});
        }
    }
    void SyncModels(float dt){
        Winterize();SyncPreview();
        if(shadeBase!=null&&(s.Trails==null?0:s.Trails.Count)!=trailsShown&&Time.unscaledTime>=trailsAt)PaintTrails();
        AnimateHarbour();
        // Ten turns a minute, as in the model's own animation.
        var turn=Quaternion.AngleAxis(-Time.time*60,MillAxis);
        foreach(var sails in mills)if(sails!=null)sails.localRotation=turn;
        foreach(var c in crops){
            bool cut=Settlement.Reaped(c.site,c.cell);
            if(cut!=c.cut&&c.tile!=null){c.cut=cut;c.tile.sharedMesh=cut?stubble:wheat;}
        }
        int era=s.Era;
        int key=s.Sites.Count*7+era;
        foreach(var t in s.Towns)key=unchecked(key*31+t.Level*5+(int)t.Status);
        foreach(var a in s.Sites)key=unchecked(key*31+4*WorkStage(a)+(a.Ready?1:0)+(s.Exists(a)?2:0)+(a.K==Settlement.Deer?64*((a.Left+19)/20):0));
        if(lastWorld!=s||key!=lastKey){if(lastWorld!=s){poses.Clear();ClearFallen();ClearPeasants();}lastWorld=s;lastKey=key;Scenery();}
        DrawBoats(dt);DrawFleet(dt);Weather(dt);
        int i=0;
        bool steel=s.Known(5);
        SyncGuards(dt);DropSpears();DropSwords();DropPeasants();SyncFallen(dt);
        // The raiders' spearmen walk and fight like the player's; musketeers are drawn by SyncGuards.
        foreach(var u in System.Linq.Enumerable.Concat(s.VisibleLocals(),s.Raiders.FindAll(e=>!e.Musket))){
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
                    var next=V.MoveTowards(pose.pos,dest,dt*(s.OnTrail(Mathf.RoundToInt(dest.x),Mathf.RoundToInt(-dest.z))?4.4f:3.3f)*s.Rate);
                    stride=V.Distance(next,pose.pos);pose.cycle+=stride*5.4f;pose.pos=next;
                }
            }
            int tool=0;
            float swing=0,since=1;
            var employer=s.Employer(u);
            if(!u.Soldier&&u.Job>=0&&u.Job<employer.Sites.Count&&!walking&&u.Path.Count==0&&u.Carry==0){
                var site=employer.Sites[u.Job];
                // The hammer builds, the pickaxe quarries stone and ore, the axe fells trees, the sickle reaps the field.
                bool reaping=site.Ready&&Settlement.InField(site,Mathf.RoundToInt(dest.x),Mathf.RoundToInt(-dest.z));
                tool=!site.Ready?3:site.K==6||Settlement.Ore(site.K)?2:site.K>=3&&site.K<=5?1:reaping?4:0;
                // One blow every 1.1 s with the axe, 1.5 s with the pick, 0.9 s with the sickle and 0.6 s
                // with the hammer: a slow wind-up, then a quick strike; the blow lands as the phase wraps.
                float period=tool==1?11:tool==2?15:tool==4?9:6,phase=Mathf.Repeat((s.Tick+i*3+clock*10f)/period,1);
                swing=Mathf.SmoothStep(0,1,phase<.68f?1-phase/.68f:(phase-.68f)/.32f);since=phase*period/10;
                // Reapers work along the rows, outward from the mill; everyone else faces the work.
                pose.angle=reaping?(dest.x>=site.X?90:270):Mathf.Atan2(site.X-dest.x,-site.Y-dest.z)*Mathf.Rad2Deg;
            }
            V p=pose.pos;p.y=Height(p.x,-p.z);
            if(u.Soldier){
                if(u.Sword)Sword(u,p,pose.angle,stride,walking,dt);else Spear(u,p,pose.angle,stride,walking,dt);
                if(u.Selected&&employer==s&&s.People.Contains(u))builder.Ring(p,pose.angle);
                i++;continue;
            }
            Peasant(u,p,pose.angle,pose.cycle,walking,swing,tool,dt);
            builder.Gear(p,pose.angle,swing,tool,since,u.Carry>0,employer==s&&u.Selected);i++;
        }
        builder.Finish(actors);
    }
 }
}




