using UnityEngine;
using System;
using System.Collections.Generic;
using System.Linq;
namespace FoE {
 public sealed partial class VillageScene:MonoBehaviour {
    static VillageScene active;
    public static void ReturnToVillage(TinFord test){
        test.gameObject.SetActive(false);Destroy(test.gameObject);
        active.gameObject.SetActive(true);
    }
    Camera eye;
    Settlement s;
    Material ground;
    Mesh landscape;
    Texture2D village,people,shadow;
    readonly Rect[] atlas={
        new Rect(10,10,451,383),new Rect(470,52,344,324),new Rect(824,60,424,337),
        new Rect(6,424,436,415),new Rect(477,411,309,430),new Rect(874,404,347,437),
        new Rect(7,889,402,301),new Rect(413,882,429,325),new Rect(844,890,405,317)
    };
    Vector3 center=new Vector3(30,0,-34);
    float zoom=11.7f,yaw=-18,clock;
    readonly HashSet<KeyCode> keys=new HashSet<KeyCode>();
    bool drag,science,journal,spearGuide;
    int build=-1;
    Vector2 anchor;
    class DrawItem {public int kind;public float depth;public Rect box;public Place place;public Villager person;}
    List<DrawItem> display=new List<DrawItem>();
    // The height map: one height per cell with a margin of 18 around the map, sampled bilinearly.
    const int ReliefX=-18,ReliefY=-18;int ReliefW=133,ReliefH=113;
    float[] relief;
    float Height(float x,float y){
        if(relief==null)BuildRelief();
        float fx=Mathf.Clamp(x-ReliefX,0,ReliefW-1.001f),fy=Mathf.Clamp(y-ReliefY,0,ReliefH-1.001f);
        int i=(int)fx,j=(int)fy;float u=fx-i,v=fy-j;int k=i+j*ReliefW;
        return Mathf.Lerp(Mathf.Lerp(relief[k],relief[k+1],u),Mathf.Lerp(relief[k+ReliefW],relief[k+ReliefW+1],u),v);
    }
    static float Lattice(int x,int y,int seed){
        uint h=(uint)(x*374761393+y*668265263+seed*1442695041);h=(h^(h>>13))*1274126177u;h^=h>>16;
        return (h&0xffff)/65535f;
    }
    static float Rolling(float x,float y,int seed){
        int i=Mathf.FloorToInt(x),j=Mathf.FloorToInt(y);float u=x-i,v=y-j;
        u=u*u*(3-2*u);v=v*v*(3-2*v);
        return Mathf.Lerp(Mathf.Lerp(Lattice(i,j,seed),Lattice(i+1,j,seed),u),Mathf.Lerp(Lattice(i,j+1,seed),Lattice(i+1,j+1,seed),u),v);
    }
    // Rolling hills on both banks, low where people live: the river valley, the road, the fords,
    // the settlers' camp and every town stay nearly flat; the land rises towards the edges of the map.
    void BuildRelief(){
        ReliefW=Settlement.W+37;ReliefH=Settlement.H+37;
        relief=new float[ReliefW*ReliefH];
        var hearths=new List<Vector2>{new Vector2(s.Sites[0].X+2,s.Sites[0].Y+4)};
        foreach(var t in s.Towns)hearths.Add(new Vector2(t.X,t.Y));
        for(int j=0;j<ReliefH;j++)for(int i=0;i<ReliefW;i++){
            float x=i+ReliefX,y=j+ReliefY;
            double px=Settlement.PX(x),py=Settlement.PY(y),k=Settlement.Scale;
            float valley=Settlement.Landform>=0?Mathf.Clamp01(((float)Settlement.Land(x,y)-1)/6):Mathf.Clamp01(((float)(Math.Abs(px-Settlement.Bank(py)-3)*k)-4)/6);
            float n=.55f*Rolling(x/21f,y/21f,7)+.3f*Rolling(x/10f,y/10f,11)+.15f*Rolling(x/5f,y/5f,13);
            float hills=5*Mathf.SmoothStep(0,1,Mathf.Clamp01((n-.3f)/.5f));
            float near=1e9f;foreach(var c in hearths)near=Mathf.Min(near,Vector2.Distance(c,new Vector2(x,y)));
            float open=Mathf.SmoothStep(0,1,Mathf.Clamp01((near-6)/13));
            float road=Settlement.Landform>=0?1:Mathf.SmoothStep(0,1,Mathf.Clamp01(((float)Settlement.Road(x,y)-1.5f)/8))*Mathf.SmoothStep(0,1,Mathf.Clamp01(((float)(Math.Abs(py-61)*k)-1.5f)/8));
            float outside=Mathf.Max(Mathf.Max(-x,x-Settlement.W),Mathf.Max(-y,y-Settlement.H));
            float rim=2.8f*Mathf.SmoothStep(0,1,Mathf.Clamp01(outside/12))*(.6f+.8f*n);
            relief[i+j*ReliefW]=valley*(.3f*Mathf.Sin(.27f*x)+.24f*Mathf.Cos(.31f*y)+hills*open*road+rim);
        }
    }
    // Sunlit and shaded slopes: the meadow shader has no lighting of its own, so a transparent
    // skin over the ground darkens slopes turned from the sun and lightens those facing it.
    Mesh hillshade;Material hillshadeSkin;GameObject hillshadeObject;
    void BuildHillshade(List<Vector3> points,List<int> faces){
        var sprite=Shader.Find("Sprites/Default");if(sprite==null)return;
        var sunward=new Vector3(-.55f,1,-.45f).normalized;float flat=sunward.y;
        var tint=new List<Color32>();var lifted=new List<Vector3>();
        foreach(var p in points){
            float x=p.x,y=-p.z;
            var n=new Vector3(-(Height(x+.5f,y)-Height(x-.5f,y)),1,Height(x,y+.5f)-Height(x,y-.5f)).normalized;
            float d=Vector3.Dot(n,sunward)-flat;
            tint.Add(d<0?new Color32(18,24,30,(byte)(255*Mathf.Min(.5f,-d*1.5f))):new Color32(255,246,214,(byte)(255*Mathf.Min(.16f,d*.7f))));
            lifted.Add(p+Vector3.up*.05f);
        }
        hillshade=new Mesh();hillshade.SetVertices(lifted);hillshade.SetColors(tint);hillshade.SetTriangles(faces,0);
        if(hillshadeSkin==null)hillshadeSkin=new Material(sprite);
        var go=hillshadeObject=new GameObject("Hillshade");go.transform.SetParent(transform,false);
        go.AddComponent<MeshFilter>().sharedMesh=hillshade;
        var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=hillshadeSkin;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
    }
    void Awake(){
        active=this;seedText=UnityEngine.Random.Range(1,1000000000).ToString();s=Settlement.Generate(worldSize,int.Parse(seedText),worldLand);InitHud();
        foreach(Camera c in Camera.allCameras)c.enabled=false;
        eye=new GameObject("Valley camera").AddComponent<Camera>();eye.transform.SetParent(transform);
        eye.orthographic=true;eye.clearFlags=CameraClearFlags.SolidColor;eye.backgroundColor=new Color32(39,63,49,255);
        village=Resources.Load<Texture2D>("Village");people=Resources.Load<Texture2D>("People");
        shadow=new Texture2D(64,64,TextureFormat.RGBA32,false);
        for(int x=0;x<64;x++)for(int y=0;y<64;y++)shadow.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(1-Vector2.Distance(new Vector2(31.5f,31.5f),new Vector2(x,y))/31)));
        shadow.Apply();
        ground=new Material(Resources.Load<Shader>("Meadow"));ground.mainTexture=Resources.Load<Texture2D>("Grass");
        CreateModels();Reshape();View();
    }
    // The ground of the world in play, rebuilt whenever another world is generated or loaded.
    // The meadow, its grass and the river ice are drawn in the meadow's own frame (Settlement.PX):
    // a child scaled, shifted and mirrored onto the map, so the shaders' river lands where the world has it.
    Transform frame;string shape;
    string Shape(){return Settlement.Landform+" "+s.WorldSeed+" "+Settlement.W+" "+Settlement.H+" "+Settlement.Scale+" "+Settlement.ShiftX+" "+Settlement.ShiftY+" "+Settlement.FlipX+" "+Settlement.FlipY+" "+s.Sites[0].X+" "+s.Sites[0].Y;}
    void Reshape(){
        shape=Shape();
        if(frame!=null)Destroy(frame.gameObject);
        if(landscape!=null)Destroy(landscape);
        if(hillshade!=null){Destroy(hillshade);Destroy(hillshadeObject);}
        BuildRelief();
        float k=(float)Settlement.Scale;
        frame=new GameObject("Meadow frame").transform;frame.SetParent(transform,false);
        frame.localScale=new Vector3(Settlement.FlipX?-k:k,1,Settlement.FlipY?-k:k);
        frame.localPosition=new Vector3((float)Settlement.MapX(0),0,-(float)Settlement.MapY(0));
        var points=new List<Vector3>();var local=new List<Vector3>();var faces=new List<int>();
        for(int j=ReliefY;j<ReliefY+ReliefH;j++)for(int i=ReliefX;i<ReliefX+ReliefW;i++){
            int n=points.Count;float y=Height(i,j);
            points.Add(new Vector3(i,y,-j));local.Add(new Vector3((float)Settlement.PX(i),y,-(float)Settlement.PY(j)));
            if(i>ReliefX&&j>ReliefY)faces.AddRange(new[]{n-ReliefW-1,n-ReliefW,n,n-ReliefW-1,n,n-1});
        }
        landscape=new Mesh();landscape.SetVertices(local);landscape.SetTriangles(faces,0);landscape.RecalculateNormals();landscape.RecalculateBounds();
        // The ground only takes shadows: cast onto itself it would lie in its own shade from end to end.
        Attach(frame,"Meadow",landscape,ground).shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        BuildHillshade(points,faces);BuildCoast();BuildClouds();
        ice=Attach(frame,"Ice",iceSheet,iceMat).gameObject;ice.SetActive(wintry&&Settlement.Landform<0);
        PlantSward();Chart();
        lastWorld=null;
    }
    // A generated world's water, shores and the shade of its buildings, drawn over the meadow. The meadow
    // shader knows only the classic river, so such a world sets its frame off that river and its road
    // (see Settlement.Generate), and this skin of coloured vertices, two to a cell, paints the rest.
    Mesh coast;Material coastSkin;GameObject coastObject;
    Color32[] coastTint;float[] coastAlpha,coastShade,coastTrail;bool[] coastWet;int coastW,coastH;
    const float CoastStep=.5f;
    void BuildCoast(){
        if(coast!=null){Destroy(coast);Destroy(coastObject);coast=null;}
        var sprite=Shader.Find("Sprites/Default");
        if(Settlement.Landform<0||sprite==null)return;
        int W=Settlement.W,H=Settlement.H;
        coastW=(int)((W-2*ReliefX)/CoastStep)+1;coastH=(int)((H-2*ReliefY)/CoastStep)+1;
        int n=coastW*coastH;
        var pts=new Vector3[n];var uv=new Vector2[n];coastTint=new Color32[n];coastAlpha=new float[n];coastShade=new float[n];coastTrail=new float[n];coastWet=new bool[n];
        var faces=new int[(coastW-1)*(coastH-1)*6];int f=0;
        Color deep=new Color(.105f,.27f,.33f),shallow=new Color(.36f,.57f,.49f),sand=new Color(.59f,.46f,.30f),dune=new Color(.77f,.635f,.425f);
        for(int j=0;j<coastH;j++)for(int i=0;i<coastW;i++){
            int v=i+j*coastW;float x=ReliefX+i*CoastStep,y=ReliefY+j*CoastStep;
            float land=(float)Settlement.Land(x,y),grain=Mathf.PerlinNoise(x*.61f,y*.61f);
            pts[v]=new Vector3(x,Height(x,y)+.045f,-y);uv[v]=new Vector2(x*.12f,y*.12f);coastShade[v]=1;
            if(land<0){
                float depth=Mathf.SmoothStep(0,1,Mathf.Clamp01(-land/2.2f));
                coastTint[v]=Color.Lerp(shallow,deep,depth)*(.94f+.12f*grain);coastAlpha[v]=Mathf.Lerp(.86f,.98f,depth);coastWet[v]=true;
            }else{
                coastTint[v]=Color.Lerp(sand,dune,grain);coastAlpha[v]=.82f*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01((land-.35f)/1.25f)));
            }
            if(i>0&&j>0){int a=v-coastW-1;faces[f++]=a;faces[f++]=a+1;faces[f++]=v;faces[f++]=a;faces[f++]=v;faces[f++]=v-1;}
        }
        coast=new Mesh();coast.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        coast.vertices=pts;coast.uv=uv;coast.triangles=faces;coast.RecalculateBounds();
        if(coastSkin==null){coastSkin=new Material(sprite);coastSkin.renderQueue=3001;}
        coastObject=new GameObject("Coast");coastObject.transform.SetParent(transform,false);
        coastObject.AddComponent<MeshFilter>().sharedMesh=coast;
        var r=coastObject.AddComponent<MeshRenderer>();r.sharedMaterial=coastSkin;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
        TintCoast();
    }
    // Shade under a building, like the meadow's shade map: radius in cells.
    void ShadeCoast(float cx,float cy,float radius){
        if(coast==null)return;
        int i0=Mathf.Max(0,(int)((cx-radius-ReliefX)/CoastStep)),i1=Mathf.Min(coastW-1,(int)((cx+radius-ReliefX)/CoastStep)+1);
        int j0=Mathf.Max(0,(int)((cy-radius-ReliefY)/CoastStep)),j1=Mathf.Min(coastH-1,(int)((cy+radius-ReliefY)/CoastStep)+1);
        for(int j=j0;j<=j1;j++)for(int i=i0;i<=i1;i++){
            float dx=ReliefX+i*CoastStep-cx,dy=ReliefY+j*CoastStep-cy,d=(dx*dx+dy*dy)/(radius*radius);
            int v=i+j*coastW;coastShade[v]=Mathf.Min(coastShade[v],1-132f/255*Mathf.Pow(Mathf.Max(0,1-d),2));
        }
    }
    static readonly Color Trodden=new Color(.43f,.34f,.22f);
    void ClearCoastShade(){if(coastShade!=null)for(int v=0;v<coastShade.Length;v++)coastShade[v]=1;}
    // Water or ice, sand, and the shade over them in one blend: colour c at alpha a over the meadow,
    // then the meadow and all darkened by shade s, is colour c·s·a/A at alpha A = 1 − (1 − a)·s.
    void TintCoast(){
        if(coast==null)return;
        var cols=new Color32[coastTint.Length];
        for(int v=0;v<cols.Length;v++){
            Color c=coastTint[v];float a=coastAlpha[v],shade=coastShade[v];
            // A trail: trodden earth over the grass.
            if(coastTrail[v]>0&&!coastWet[v]){float t=Mathf.SmoothStep(0,1,coastTrail[v]);c=Color.Lerp(c,Trodden*(.9f+.2f*((v*7)%5)/4f),t);a=Mathf.Max(a,.66f*t);}
            if(wintry){if(coastWet[v]){c=Color.white;a=.97f;}else a=0;}
            float total=1-(1-a)*shade;
            c=total>0?c*(shade*a/total):Color.black;c.a=total;cols[v]=c;
        }
        coast.colors32=cols;
        coastSkin.mainTexture=wintry?iceSkin:Texture2D.whiteTexture;
    }
    // The camera over the camp.
    void Home(){center=new Vector3(s.Sites[0].X+3,0,-(s.Sites[0].Y+2));zoom=12.5f;yaw=0;}
    void OnDestroy(){ReleaseAtmosphere();ReleasePointers();ReleasePhotos();ReleaseRoundels();Destroy(timber);Destroy(seal);Destroy(chart);if(rig!=null)rig.Free();if(spearRig!=null)spearRig.Free();if(swordRig!=null)swordRig.Free();ReleaseModels();Destroy(ground);Destroy(landscape);if(coast!=null)Destroy(coast);if(coastSkin!=null)Destroy(coastSkin);Destroy(shadow);if(hillshade!=null)Destroy(hillshade);if(hillshadeSkin!=null)Destroy(hillshadeSkin);}
    void OnDisable(){keys.Clear();drag=false;}
    void OnApplicationFocus(bool focus){if(!focus)keys.Clear();}
    int Held(KeyCode k){return keys.Contains(k)?1:0;}
    void Update(){
        float dt=Mathf.Min(.2f,Time.unscaledDeltaTime);
        if(shape!=Shape())Reshape();
        if(combat){BattleStep(dt);return;}
        if(menu){yaw+=4*dt;if(reseed>0&&Time.unscaledTime>reseed)Regenerate();}
        else if(!s.Paused){clock+=dt*s.Rate;while(clock>=.1f){s.Step();clock-=.1f;}}
        yaw+=65*dt*(Held(KeyCode.E)-Held(KeyCode.Q));
        center+=Quaternion.Euler(0,yaw,0)*new Vector3(Held(KeyCode.D)-Held(KeyCode.A),0,Held(KeyCode.W)-Held(KeyCode.S))*zoom*dt*1.6f;
        center.x=Mathf.Clamp(center.x,5,Settlement.W-5);center.z=Mathf.Clamp(center.z,-(Settlement.H-5),-5);
        eye.orthographicSize=zoom;eye.transform.rotation=Quaternion.Euler(41,yaw,0);eye.transform.position=center-eye.transform.forward*140;
        display.Clear();
        // A deposit under a mine is hidden by the mine itself.
        foreach(var a in s.Sites)if(s.Exists(a)&&!(Settlement.Ore(a.K)&&s.CoveredDeposit(a))){
            float w=Settlement.Ore(a.K)?2.3f:a.K==Settlement.Deer?2.6f:a.K==Settlement.Lodge||a.K==Settlement.Fishery||a.K==Settlement.Sawmill||a.K==Settlement.Market?5.7f:a.K==10?8.8f:a.K==Settlement.Academy?8f:a.K>=9?6.5f:a.K==0?8.6f:a.K==1||a.K==2||a.K==8?5.7f:a.K==6||a.K==7?2.3f:3.3f+(a.X*13+a.Y)%11*.12f;
            Add(a.X,a.Y,w,a.K,a,null);
        }
        foreach(var u in s.People)if(!u.Inside)Add((float)u.X,(float)u.Y,u.Soldier?1.55f:1.28f,u.Soldier?11:u.Kind==7||u.Kind==8?9:10,null,u);
        display.Sort((a,b)=>b.depth.CompareTo(a.depth));SyncModels(dt);
    }
    void Add(float x,float y,float w,int k,Place site,Villager u){
        var a=eye.WorldToScreenPoint(new Vector3(x,Height(x,y),-y));
        w*=Screen.height/(2*zoom);
        int art=Settlement.Ore(k)?6:k;
        float h=site!=null&&art>=9?w:art<9?w*atlas[art].height/atlas[art].width:w*724/543;
        float foot=Screen.height-a.y+w*(site==null?.04f:site.Radius>0?.24f:.12f);
        if(foot<0||foot-h>Screen.height||a.x+w<0||a.x-w>Screen.width)return;
        display.Add(new DrawItem{kind=k,person=u,place=site,depth=a.z,box=new Rect(a.x-w*.5f,foot-h,w,h)});
    }
    Vector2Int Cell(Vector2 m){
        var ray=eye.ScreenPointToRay(new Vector3(m.x,Screen.height-m.y,0));
        float d=0,h=0;Vector3 p=Vector3.zero;
        for(int i=0;i<8;i++){new Plane(Vector3.up,h*Vector3.up).Raycast(ray,out d);p=ray.GetPoint(d);h=Height(p.x,-p.z);}
        return new Vector2Int(Mathf.RoundToInt(p.x),Mathf.RoundToInt(-p.z));
    }
    int rallySite=-1;
    // The building whose panel is open: the hall, a town centre or a barracks; -1 for none.
    int opened=-1;
    void NextBarracks(){
        for(int n=1;n<=s.Sites.Count;n++){
            int i=(rallySite+n)%s.Sites.Count;var a=s.Sites[i];
            if(a.K!=9||!a.Ready)continue;
            rallySite=i;formation=FormationMode.Off;build=-1;drag=council=journal=false;armed=null;
            center=new Vector3(a.X,0,-a.Y);
            return;
        }
        s.Notice="Спочатку збудуйте казарму (6)";
    }
    Vector2 RallyScreen(int x,int y){
        var v=eye.WorldToScreenPoint(new Vector3(x,Height(x,y)+.15f,-y));
        return new Vector2(v.x,Screen.height-v.y);
    }
    void DrawRallies(Vector2 mouse,bool field){
        if(Event.current.type!=EventType.Repaint)return;
        for(int i=0;i<s.Sites.Count;i++){
            var a=s.Sites[i];if(a.K!=9||!a.Ready)continue;
            bool editing=i==rallySite;
            if(editing){
                var start=RallyScreen(a.X,a.Y);
                var tip=new Rect(start.x-122,start.y-69,244,27);
                Fill(tip,iron);Label(tip,"ЛКМ — прапор, ПКМ — скасувати",13,ivory,true,true);
                if(field)Line(start,mouse,2,brass);
            }
            if(a.Rally<0)continue;
            var p=RallyScreen(a.Rally%Settlement.W,a.Rally/Settlement.W);
            Color c=i==s.PreferredBarracks?mint:brass;
            if(editing)Line(RallyScreen(a.X,a.Y),p,2,c);
            Fill(new Rect(p.x-2,p.y-31,4,32),iron);Fill(new Rect(p.x-1,p.y-30,2,30),ivory);
            for(int j=0;j<6;j++)Fill(new Rect(p.x+1,p.y-30+j*2,18-2*j,2),c);
        }
    }
    enum FormationMode { Off, Line, Column }
    FormationMode formation;
    readonly List<int> previewCells=new List<int>();
    Vector2Int previewTarget;
    float refreshPreview;
    void ChooseFormation(FormationMode mode){
        if(!s.People.Any(u=>u.Soldier&&u.Selected)){s.Notice="G — вибрати військо";return;}
        rallySite=-1;build=-1;drag=false;council=false;armed=null;
        formation=formation==mode?FormationMode.Off:mode;
        refreshPreview=-1;
    }
    void DrawFormation(Vector2 mouse){
        if(Event.current.type!=EventType.Repaint)return;
        var point=Cell(mouse);
        if(point!=previewTarget||Time.unscaledTime>=refreshPreview){
            previewTarget=point;refreshPreview=Time.unscaledTime+.2f;
            s.PreviewFormation(point.x,point.y,formation==FormationMode.Column,previewCells);
        }
        if(previewCells.Count==0){Label(new Rect(mouse.x-12,mouse.y-16,24,32),"×",24,Color.red,true,true);return;}
        float size=Mathf.Clamp(Screen.height*.24f/zoom,5,16);
        foreach(int p in previewCells){
            int x=p%Settlement.W,y=p/Settlement.W;
            var pos=eye.WorldToScreenPoint(new Vector3(x,Height(x,y)+.08f,-y));
            var box=new Rect(pos.x-size*.5f,Screen.height-pos.y-size*.5f,size,size);
            Fill(box,iron);Fill(Inset(box,1),mint);
        }
    }
    void Act(int n){
        rallySite=-1;god=-1;
        formation=FormationMode.Off;
        council=false;
        build=-1;
        spearGuide=n==3&&!s.Known(2);
        if(n==4){science=!science;drag=false;journal=false;if(science&&!s.Learned)Academy();return;}
        science=false;
        if(n==5)build=9;
        else if(n==6)s.Hire();
        else if(n==7){if(s.Raiders.Count==0)s.Raid();if(s.Raiders.Count>0){center=new Vector3(Settlement.GateX-17,0,-Settlement.FordA);zoom=17;}}
        else if(n==3){
            if(!s.Known(2)){science=true;s.Notice=SpearRoad();}
            else s.Recruit();
        }
        else if(n==2&&!s.Known(0))science=true;
        else if(n==8){if(s.Known(12))build=Settlement.Mine;else{science=true;s.Notice="Наука → Гірництво";}}
        else if(n==9){if(s.Known(13))build=Settlement.Foundry;else{science=true;s.Notice="Наука → Гірництво → Лиття бронзи";}}
        else if(n==10)build=Settlement.Centre;
        else if(n==11)build=Settlement.Lodge;
        else if(n==12)build=Settlement.Fishery;
        else if(n==13)build=Settlement.Sawmill;
        else if(n==14)build=Settlement.Market;
        else if(n==15)build=Settlement.Port;
        else build=new[]{1,2,8}[n];
        // Without the academy every road to science leads to building it first.
        if(science&&!s.Learned)Academy();
    }
    void Academy(){
        science=false;build=Settlement.Academy;
        s.Notice=s.Sites.Any(a=>a.K==Settlement.Academy)?"Академія наук ще будується":"Наука відкривається в академії наук   •   120 деревини, 60 каменю";
        if(s.Sites.Any(a=>a.K==Settlement.Academy))build=-1;
    }
    void Key(KeyCode k){
        if(k==KeyCode.F6){
            GraphicsMode(!economy);
            PlayerPrefs.SetInt("FoE.LowDetail",economy?1:0);
            s.Notice=economy?"Економний режим • тіні вимкнено":"Повна деталізація • тіні ввімкнено";
            return;
        }
        if(k==KeyCode.F8){rallySite=-1;formation=FormationMode.Off;FightToggle();return;}
        if(combat){
            if(k==KeyCode.Space)Ready();
            if(k==KeyCode.R)NewFight();
            foreach(var f in line)if(f.hp>0&&f.team==0){
                if(k==KeyCode.F)f.chosen=true;
                if(k==KeyCode.X&&f.chosen){f.march=false;f.focus=null;}
            }
            return;
        }
        if(!science&&k==KeyCode.R){NextBarracks();return;}
        if(rallySite>=0&&k==KeyCode.Backspace){s.ClearRally(rallySite);rallySite=-1;return;}
        if(k==KeyCode.Escape||k==KeyCode.F||k==KeyCode.G||k==KeyCode.I||k==KeyCode.X||k==KeyCode.F9||k==KeyCode.F10)rallySite=-1;
        if(k==KeyCode.Escape||k==KeyCode.F||k==KeyCode.G||k==KeyCode.X||k==KeyCode.Delete||k==KeyCode.F9||k==KeyCode.P||k==KeyCode.F10)formation=FormationMode.Off;
        if(!science&&(k==KeyCode.L||k==KeyCode.C))ChooseFormation(k==KeyCode.L?FormationMode.Line:FormationMode.Column);
        if(k==KeyCode.F10){gameObject.SetActive(false);new GameObject("Tin Ford").AddComponent<TinFord>();return;}
        if(k==KeyCode.Space)s.Paused=!s.Paused;
        if(k==KeyCode.G)s.Muster();
        if(k==KeyCode.I)FocusWorkers(Settlement.Duty.Idle);
        if(k==KeyCode.F)s.All();if(k==KeyCode.X)s.Stop();
        if(k==KeyCode.Delete)s.Dismiss();
        if(k==KeyCode.J)journal=!journal;
        if(k==KeyCode.T&&s.Hardship)s.SetTaxes((s.TaxLevel+1)%3);
        if(k==KeyCode.P)CouncilToggle();
        if(k==KeyCode.V)s.Rate=s.Rate==4?1:s.Rate*2;
        if(k==KeyCode.U)Gather();
        if(k==KeyCode.Escape){build=-1;god=-1;science=false;journal=false;council=false;opened=-1;}
        if(k==KeyCode.Home)Home();
        if(k>=KeyCode.Alpha1&&k<=KeyCode.Alpha9)Act((int)k-(int)KeyCode.Alpha1);
        if(k==KeyCode.Alpha0)Act(9);
        if(k==KeyCode.Minus||k==KeyCode.KeypadMinus)Act(10);
        if(k==KeyCode.Equals||k==KeyCode.KeypadPlus)Act(11);
        if(k==KeyCode.LeftBracket)Act(12);
        if(k==KeyCode.RightBracket)Act(13);
        if(k==KeyCode.Quote)Act(14);
        if(k==KeyCode.B)Act(15);
        try{
            if(k==KeyCode.F5){if(s.Sandbox)s.Notice="Пісочниця не зберігається: вона не затре вашу гру";else{s.Save(Settlement.Slot);s.Notice="Збережено";}}
            if(k==KeyCode.F9){armed=null;
                try{s=Settlement.Load(Settlement.Slot);}catch{s=Settlement.Load(Settlement.Slot+".bak");}
                build=-1;clock=0;s.Notice="Поселення відновлено";
            }
        }catch(Exception ex){s.Notice=ex.Message;}
    }
    void Fill(Rect box,Color c){GUI.color=c;GUI.DrawTexture(box,Texture2D.whiteTexture);GUI.color=Color.white;}
    void OnGUI(){
        var e=Event.current;var m=e.mousePosition;float w=Screen.width,h=Screen.height;
        if(menu){Point(Pointer.Arrow);StartScreen(e,w,h);return;}
        if(e.type==EventType.KeyUp)keys.Remove(e.keyCode);
        if(e.type==EventType.KeyDown&&keys.Add(e.keyCode)){Key(e.keyCode);if(!isActiveAndEnabled)return;}
        if(combat){BattleGUI(e,m,w,h);return;}if(science){Point(Pointer.Arrow);Tree(w,h);return;}if(e.type==EventType.Repaint)Vignette(w,h);if(e.type==EventType.ScrollWheel){zoom=Mathf.Clamp(zoom*Mathf.Exp(.05f*e.delta.y),6,34);e.Use();}
        bool field=!(s.QueueSize>0&&HireBar.Contains(m))&&!GoalBox(w).Contains(m)&&!GodBox(h).Contains(m)&&!(opened>=0&&Inside(w,h).Contains(m))&&!(council&&CouncilBox(w).Contains(m))&&m.y>48&&m.y<h-BarH-31;
        if(formation!=FormationMode.Off&&!s.People.Any(u=>u.Selected&&u.Soldier))formation=FormationMode.Off;
        if(e.type==EventType.Repaint)Point(field&&!drag?Intent(m):Pointer.Arrow);
        if(field&&e.type==EventType.MouseDown&&rallySite>=0){
            if(e.button==0){
                var tile=Cell(m);
                if(s.AssignRally(rallySite,tile.x,tile.y))rallySite=-1;
            }else if(e.button==1)rallySite=-1;
            e.Use();
        }
        if(field&&e.type==EventType.MouseDown&&formation!=FormationMode.Off){
            if(e.button==0){
                var target=Cell(m);
                s.Form(target.x,target.y,formation==FormationMode.Column);
                formation=FormationMode.Off;
            }else if(e.button==1)formation=FormationMode.Off;
            e.Use();
        }
        if(field&&e.type==EventType.MouseDown){
            var point=Cell(m);
            if(e.button==1){
                if(build>=0)build=-1;
                else if(god>=0)god=-1;
                else{
                    var hit=display.LastOrDefault(a=>a.place!=null&&a.box.Contains(m));
                    var foe=s.Raiders.FirstOrDefault(u=>guards.ContainsKey(u)&&Vector2.Distance(m,GuardPoint(u,1))<22);
                    // Selected frigates sail there; people go on with their own orders.
                    bool ships=s.Fleet.Any(f=>f.Selected);
                    if(ships)s.Sail(point.x,point.y);
                    if(foe!=null)s.Focus(foe);else if(!ships||s.People.Any(u=>u.Selected))s.Command(point.x,point.y,hit==null?-1:s.Sites.IndexOf(hit.place));
                }
            }else if(e.button==0){
                // In the sandbox a building or a spawn stays chosen, to be placed again and again.
                if(build>=0){if(s.Build(build,point.x,point.y)&&!s.Sandbox)build=-1;}
                else if(god>=0)s.Spawn(god,point.x,point.y);
                else{drag=true;anchor=m;}
            }
        }
        Rect box=Rect.MinMaxRect(Mathf.Min(m.x,anchor.x),Mathf.Min(m.y,anchor.y),Mathf.Max(m.x,anchor.x),Mathf.Max(m.y,anchor.y));
        if(drag&&e.type==EventType.MouseUp){
            drag=false;if(!e.shift){foreach(var u in s.People)u.Selected=false;foreach(var f in s.Fleet)f.Selected=false;}
            foreach(var a in display)if(a.person!=null&&(box.width+box.height<7?a.box.Contains(m):box.Contains(a.box.center)))a.person.Selected=true;
            // A frigate is picked by its hull, a click from its middle or a box around it.
            foreach(var f in s.Fleet){var c=ShipPoint(f,1.5f);if(box.width+box.height<7?Vector2.Distance(m,c)<42:box.Contains(c))f.Selected=true;}
            // A click on the hall, a town centre or a barracks with nobody under it opens the building.
            opened=-1;
            if(box.width+box.height<7&&!s.People.Any(u=>u.Selected)&&!s.Fleet.Any(f=>f.Selected)){
                var hit=display.LastOrDefault(a=>a.place!=null&&a.box.Contains(m)&&Enterable(a.place));
                if(hit!=null)opened=s.Sites.IndexOf(hit.place);
            }
        }

        foreach(var a in display){
            var b=a.box;
            if(a.place!=null&&!a.place.Ready)Fill(new Rect(b.x,b.yMax-5,b.width*(1-a.place.Work/(float)Settlement.BuildWork(a.place.ModelKind)),5),Color.yellow);
            else if(a.place!=null&&a.kind==Settlement.Foundry&&a.place.Melt>0)Fill(new Rect(b.x,b.yMax-5,b.width*a.place.Melt/Settlement.MeltTime,5),Hex(0xe08a3c));
            else if(a.place!=null&&a.kind==Settlement.Sawmill&&a.place.Melt>0)Fill(new Rect(b.x,b.yMax-5,b.width*a.place.Melt/Settlement.SawTime,5),Hex(0xd9a66a));
            // A battered building: what is left of it, in red on black.
            if(a.place!=null&&a.place.Harm>0&&Settlement.Breakable(a.place)){
                Fill(new Rect(b.x,b.yMax-11,b.width,5),iron);
                Fill(new Rect(b.x,b.yMax-11,b.width*(1-a.place.Harm/(float)Settlement.BuildWork(a.place.K)),5),Hex(0xd9452f));
            }
        }
        // A green cross over the heads of the sick.
        foreach(var u in s.People){
            if(u.Sick<=0||u.Inside)continue;
            Pose pose;
            if(!poses.TryGetValue(u,out pose))continue;
            float x=pose.pos.x,y=-pose.pos.z;
            var tip=eye.WorldToScreenPoint(new Vector3(x,Height(x,y)+2.3f,-y));
            if(tip.z<=0)continue;
            float cx=tip.x,cy=h-tip.y;
            Fill(new Rect(cx-6,cy-2.5f,12,5),iron);Fill(new Rect(cx-2.5f,cy-6,5,12),iron);
            Fill(new Rect(cx-5,cy-1.5f,10,3),Hex(0x9fd65c));Fill(new Rect(cx-1.5f,cy-5,3,10),Hex(0x9fd65c));
        }
        foreach(var town in s.Towns)if(town.Village!=null)
            foreach(var worker in town.Village.People){
                if(worker.Inside||worker.Soldier)continue;
                Pose pose;
                if(!poses.TryGetValue(worker,out pose))continue;
                float x=pose.pos.x,y=-pose.pos.z;
                var tip=eye.WorldToScreenPoint(new Vector3(x,Height(x,y)+2.1f,-y));
                if(tip.z<=0)continue;
                Fill(new Rect(tip.x-4,h-tip.y-2,8,5),Color.black);
                Fill(new Rect(tip.x-3,h-tip.y-1,6,3),Ink(town));
            }
        Borders();MineSigns(h);GuardBars();FleetBars();DrawRallies(m,field);
        if(field&&formation!=FormationMode.Off)DrawFormation(m);
        if(drag)Fill(box,new Color(.86f,.79f,.42f,.3f));
        if(build>=0&&field){
            var p=Cell(m);float sz=Screen.height*2.5f/zoom;Vector2 at=m;
            // Over a deposit the mine snaps onto it, centred on the ore.
            int ore=build==Settlement.Mine?s.OreAt(p.x,p.y):-1;
            if(ore>=0){var d=s.Sites[ore];var q=eye.WorldToScreenPoint(new Vector3(d.X,Height(d.X,d.Y),-d.Y));at=new Vector2(q.x,h-q.y);}
            // The finished building follows the cursor, see-through, on a patch of trodden earth;
            // the rim is green where it can stand and red where it cannot.
            int px=p.x,py=p.y;if(ore>=0){px=s.Sites[ore].X;py=s.Sites[ore].Y;}
            previewOn=true;previewKind=build;previewX=px;previewY=py;previewOk=s.CanPlace(build,p.x,p.y);
            if(!PreviewReady)Fill(new Rect(at.x-sz/2,at.y-sz*.32f,sz,sz*.64f),previewOk?new Color(0,1,0,.26f):new Color(1,0,0,.3f));
        }else previewOn=false;
        if(s.BlastUntil>s.Tick){
            var p=eye.WorldToScreenPoint(new Vector3(s.BlastX,1,-s.BlastY));
            float life=(s.BlastUntil-s.Tick)/18f,r=(1.3f-life)*h*11/zoom;
            GUI.color=new Color(1,.67f,.24f,life);GUI.DrawTexture(new Rect(p.x-r,h-p.y-r,2*r,2*r),shadow);GUI.color=Color.white;
        }
        Hud(w,h);
    }
 }
}
