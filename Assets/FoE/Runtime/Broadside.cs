using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 // The frigates' gunfire on screen. A broadside ripples from bow to stern: every gun throws out a
 // tongue of flame, a spray of sparks and a bank of powder smoke that rolls out over the water and
 // drifts downwind for seconds; the hull heels away from the recoil and rocks back. The balls fly
 // in arcs to the target: on water they raise a column of spray and a ring of foam, on land a
 // fountain of earth and dust, on a building fire, debris and black smoke, on a ship splinters.
 // A sunk frigate rolls over and goes down in smoke and foam.
 // Everything is drawn as one mesh of camera-facing quads with the built-in sprite shader and a
 // texture painted here, so the effects need no shader of their own.
 public sealed partial class VillageScene {
    struct Mote {
        public V pos,vel;public float age,life,size,grow,drag,fall,spin,angle,stretch;
        public Color from,to;public int tile;public bool settle;
    }
    sealed class Volley {public float at;public Settlement.Frigate ship;public int gun,side;public V aim;public Settlement.Struck kind;public bool hit;}
    sealed class Ball {public V from,vel,aim;public float t,time,g,trail;public bool wet;public Settlement.Struck kind;}
    sealed class Wreck {public Transform root;public float t;public float side;}
    readonly List<Mote> motes=new List<Mote>();
    readonly List<Volley> volleys=new List<Volley>();
    readonly List<Ball> balls=new List<Ball>();
    readonly List<Wreck> wrecks=new List<Wreck>();
    Mesh smoke;Material smokeSkin;Texture2D smokeAtlas;
    float fxClock;
    const int MaxMotes=2600,GunsASide=8;
    const float GunDeck=.44f;
    static readonly V Wind=new V(.34f,0,.2f);
    // Hull half-width along the gun deck, bow at +X (SourceArt/frigate.py measured from Frigate.bytes).
    static float Beam(float x){return Mathf.Lerp(.86f,.97f,Mathf.Clamp01((x+2.4f)/2.4f))-Mathf.Clamp01(x/2f)*.27f;}

    // The atlas, four tiles of 64: a billowing puff, a soft glow, a four-pointed flash and a hard spark.
    Texture2D PaintAtlas(){
        const int n=128,half=64;
        var tex=new Texture2D(n,n,TextureFormat.RGBA32,true);
        var px=new Color32[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            int tile=(x/half)+(y/half)*2;float u=(x%half+.5f)/half*2-1,v=(y%half+.5f)/half*2-1;
            float r=Mathf.Sqrt(u*u+v*v),a;
            if(tile==0){
                float cloud=.5f*Rolling(u*2.6f+3,v*2.6f+5,21)+.3f*Rolling(u*5.3f,v*5.3f,22)+.2f*Rolling(u*10f,v*10f,23);
                a=Mathf.Clamp01((1-r)*1.6f)*Mathf.Clamp01(.35f+cloud*1.1f);a=a*a*(3-2*a);
                byte shade=(byte)(200+55*Mathf.Clamp01(.3f+cloud-.35f*v));
                px[x+y*n]=new Color32(shade,shade,shade,(byte)(255*a));continue;
            }
            if(tile==1)a=Mathf.Pow(Mathf.Clamp01(1-r),2.2f);
            else if(tile==2){float star=Mathf.Max(Mathf.Clamp01(1-Mathf.Abs(u)*7-Mathf.Abs(v)*.9f),Mathf.Clamp01(1-Mathf.Abs(v)*6-Mathf.Abs(u)*1.6f)*.7f);a=Mathf.Clamp01(star+Mathf.Pow(Mathf.Clamp01(1-r*1.6f),2));}
            else a=Mathf.Clamp01((1-r)*2.5f);
            px[x+y*n]=new Color32(255,255,255,(byte)(255*a));
        }
        tex.SetPixels32(px);tex.wrapMode=TextureWrapMode.Clamp;tex.Apply(true);return tex;
    }
    bool GunsReady(){
        if(smoke!=null)return true;
        var sprite=Shader.Find("Sprites/Default");if(sprite==null)return false;
        // Drawn after the water, the shores and the hillshade, which are see-through layers too.
        smokeAtlas=PaintAtlas();smokeSkin=new Material(sprite){mainTexture=smokeAtlas,renderQueue=3200};
        smoke=new Mesh{name="Gunsmoke"};smoke.MarkDynamic();
        var go=new GameObject("Пороховий дим");go.transform.SetParent(transform,false);
        go.AddComponent<MeshFilter>().sharedMesh=smoke;
        var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=smokeSkin;
        r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;r.receiveShadows=false;
        return true;
    }
    void ReleaseGuns(){
        foreach(var w in wrecks)if(w.root!=null)Destroy(w.root.gameObject);
        wrecks.Clear();motes.Clear();volleys.Clear();balls.Clear();
        if(smoke!=null){Destroy(smoke);Destroy(smokeSkin);Destroy(smokeAtlas);smoke=null;}
    }
    static float Rand(float a,float b){return Random.Range(a,b);}
    static V Jitter(float r){return Random.insideUnitSphere*r;}
    void Emit(int tile,V pos,V vel,float size,float grow,float life,Color from,Color to,float drag=0,float fall=0,float stretch=0,bool settle=false){
        if(motes.Count>=MaxMotes)return;
        motes.Add(new Mote{tile=tile,pos=pos,vel=vel,size=size,grow=grow,life=life,from=from,to=to,drag=drag,fall=fall,stretch=stretch,settle=settle,angle=Rand(0,360),spin=Rand(-40,40)});
    }
    float Ground(V p){return Settlement.Water(Mathf.RoundToInt(p.x),Mathf.RoundToInt(-p.z))?.04f:Height(p.x,-p.z);}

    // A new broadside from every frigate whose guns have just fired: the guns of the side facing
    // the target go off one after another, bow first, a little apart.
    void Broadsides(Settlement.Frigate f,Hull hull){
        if(f.Fired==hull.fired)return;
        bool fresh=hull.fired!=-100||s.Tick-f.Fired<3;hull.fired=f.Fired;
        if(!fresh||s.Tick-f.Fired>20)return;
        var aim=new V((float)f.AimX,0,-(float)f.AimY);
        aim.y=f.Target==Settlement.Struck.Ship?.55f:f.Target==Settlement.Struck.Building?Height(aim.x,-aim.z)+1.1f:Ground(aim)+.1f;
        var local=hull.root.InverseTransformPoint(transform.TransformPoint(aim));
        int side=local.z>=0?1:-1;
        float start=fxClock+Rand(0,.05f);
        for(int g=0;g<GunsASide;g++)volleys.Add(new Volley{at=start+g*Rand(.06f,.095f),ship=f,gun=g,side=side,aim=aim,kind=f.Target,hit=(f.Hits>>g&1)!=0});
    }
    void Fire(Volley v){
        Hull hull;
        if(!frigateViews.TryGetValue(v.ship,out hull)||hull.root==null)return;
        float x=Mathf.Lerp(1.75f,-2.15f,v.gun/(float)(GunsASide-1));
        var sway=hull.root.GetChild(0);
        var muzzle=transform.InverseTransformPoint(sway.TransformPoint(new V(x,GunDeck,v.side*(Beam(x)+.08f))));
        var outward=transform.InverseTransformDirection(sway.TransformDirection(new V(0,0,v.side)));
        var toAim=v.aim-muzzle;toAim.y=0;
        var dir=V.Lerp(outward,toAim.normalized,.35f).normalized;
        // The recoil heels the ship away from the guns.
        hull.heelSpeed-=v.side*5.5f;
        // Flash: a white-hot core, a tongue of flame along the bore, a ring of burning powder
        // and its glare on the water under the port.
        Emit(1,muzzle+dir*.3f,V.zero,1.8f,1.6f,.12f,new Color(1,.97f,.82f,1),new Color(1,.62f,.2f,0));
        Emit(2,muzzle+dir*1.2f,dir,1.8f,.6f,.1f,new Color(1,.88f,.5f,1),new Color(1,.42f,.1f,0),0,0,1.6f);
        Emit(1,muzzle+dir*.8f,dir*2.5f,1.2f,2.8f,.22f,new Color(1,.55f,.15f,.9f),new Color(.6f,.2f,.05f,0));
        Emit(1,new V(muzzle.x,.1f,muzzle.z)+dir*1.2f,dir*.5f,2.6f,.8f,.2f,new Color(1,.6f,.2f,.55f),new Color(1,.4f,.1f,0),0,0,0,true);
        for(int i=0;i<7;i++){
            var sv=(dir*Rand(4,9)+Jitter(2.2f)+V.up*Rand(.5f,2));
            Emit(3,muzzle+dir*.2f,sv,.09f,0,Rand(.25f,.6f),new Color(1,.8f,.35f,1),new Color(1,.3f,.05f,0),1.2f,5,.05f);
        }
        // Powder smoke: a fast jet that slows, swells into a bank wider than the sails and rolls
        // downwind for several seconds.
        for(int i=0;i<11;i++){
            float k=Rand(0,1);
            var sv=dir*Mathf.Lerp(12,2.5f,k)+Jitter(1)+V.up*Rand(.2f,1.2f);
            float gray=Rand(.8f,.94f);
            Emit(0,muzzle+dir*(.4f+k*.5f),sv,Rand(.8f,1.2f),Rand(2.4f,3.2f),Rand(4.5f,7),new Color(gray,gray*.98f,gray*.94f,.78f),new Color(.72f,.73f,.74f,0),2.5f,-.22f);
        }
        // Part of it climbs through the rigging, so the broadside shows from every side of the ship.
        for(int i=0;i<3;i++)Emit(0,muzzle+dir*Rand(.6f,1.6f),dir*Rand(1,2)+V.up*Rand(1.2f,2.4f)+Jitter(.4f),Rand(.9f,1.3f),Rand(2.2f,2.8f),Rand(5.5f,8),new Color(.88f,.88f,.86f,.65f),new Color(.74f,.75f,.77f,0),.55f,-.05f);
        Emit(0,muzzle+dir*.5f-V.up*.15f,dir*1.2f+V.up*.1f,1.1f,2,6.5f,new Color(.92f,.92f,.9f,.7f),new Color(.75f,.76f,.78f,0),1.2f,-.08f);
        // The blast whips the water under the port.
        for(int i=0;i<3;i++)Emit(0,new V(muzzle.x,.12f,muzzle.z)+dir*Rand(.3f,1.1f),dir*Rand(1,2.5f)+Jitter(.3f),.3f,.9f,Rand(1.2f,2),new Color(.86f,.92f,.95f,.6f),new Color(.8f,.88f,.92f,0),2.2f,-.05f);
        // The ball: a flight of about half a second to a spot near the aim, higher over longer range.
        var spot=v.aim+new V(Rand(-.9f,.9f),0,Rand(-.9f,.9f));
        // On a ship the balls strike along the side turned to the guns.
        if(v.kind==Settlement.Struck.Ship){var back=muzzle-v.aim;back.y=0;spot=v.aim+back.normalized*.8f+new V(Rand(-1.8f,1.8f),Rand(-.2f,.3f),Rand(-1.8f,1.8f))*.7f;}
        bool wet=v.kind!=Settlement.Struck.Ship&&Settlement.Water(Mathf.RoundToInt(spot.x),Mathf.RoundToInt(-spot.z));
        if(v.kind!=Settlement.Struck.Ship)spot.y=v.kind==Settlement.Struck.Building&&!wet?v.aim.y+Rand(-.6f,.4f):Ground(spot);
        // The guns the game counted as misses: the ball falls short of the mark or flies past it,
        // and lands in the water or on the open ground around.
        if(!v.hit){
            var line=v.aim-muzzle;line.y=0;line.Normalize();
            var across=new V(-line.z,0,line.x);
            spot=v.aim+line*(Random.value<.55f?-Rand(1.6f,3.4f):Rand(1.8f,3.6f))+across*Rand(-2.2f,2.2f);
            wet=Settlement.Water(Mathf.RoundToInt(spot.x),Mathf.RoundToInt(-spot.z));
            spot.y=Ground(spot);
            if(!wet&&v.kind==Settlement.Struck.Ship)v.kind=Settlement.Struck.Shore;
            if(!wet&&v.kind==Settlement.Struck.Building)v.kind=Settlement.Struck.Shore;
        }
        float range=V.Distance(muzzle,spot),time=.35f+range*.045f,apex=.4f+range*.09f;
        float g=8*apex/(time*time);
        var vel=(spot-muzzle)/time+V.up*(.5f*g*time);
        balls.Add(new Ball{from=muzzle,vel=vel,aim=spot,time=time,g=g,wet=wet,kind=wet?Settlement.Struck.Water:v.kind});
    }
    void Strike(Ball b){
        var p=b.aim;
        switch(b.kind){
        case Settlement.Struck.Water:
            // A column of spray, a crown of droplets, a ring of foam spreading on the water.
            for(int i=0;i<16;i++){var up=new V(Rand(-1.1f,1.1f),Rand(5.5f,9.5f),Rand(-1.1f,1.1f));Emit(3,p+Jitter(.15f),up,Rand(.1f,.18f),0,Rand(.7f,1.2f),new Color(.92f,.97f,1,.95f),new Color(.8f,.9f,.96f,0),.4f,14,.06f);}
            for(int i=0;i<10;i++){float a=i*36+Rand(-10,10);var d=new V(Mathf.Cos(a*Mathf.Deg2Rad),0,Mathf.Sin(a*Mathf.Deg2Rad));Emit(3,p+d*.2f,d*Rand(2,3.5f)+V.up*Rand(2.5f,4.5f),.12f,0,Rand(.6f,.9f),new Color(.95f,.98f,1,.9f),new Color(.85f,.92f,.96f,0),.5f,12,.05f);}
            for(int i=0;i<4;i++)Emit(0,p+V.up*Rand(.3f,1.6f),V.up*Rand(1.5f,3)+Jitter(.4f),Rand(.4f,.6f),Rand(.7f,1.1f),Rand(1.4f,2.2f),new Color(.93f,.97f,1,.8f),new Color(.88f,.94f,.98f,0),1.6f,1.5f);
            for(int i=0;i<12;i++){float a=i*30;var d=new V(Mathf.Cos(a*Mathf.Deg2Rad),0,Mathf.Sin(a*Mathf.Deg2Rad));Emit(0,new V(p.x,.08f,p.z)+d*.15f,d*Rand(1.4f,2.2f),.32f,.35f,Rand(2.2f,3.2f),new Color(.97f,.99f,1,.75f),new Color(.9f,.95f,.98f,0),1.1f,0,0,true);}
            break;
        case Settlement.Struck.Shore:
            Burst(p,new Color(.36f,.27f,.17f,1),new Color(.5f,.41f,.3f,.9f),1);
            break;
        case Settlement.Struck.Building:
            Burst(p,new Color(.5f,.4f,.3f,1),new Color(.33f,.31f,.3f,.9f),1.35f);
            // Fire and a column of black smoke over the stricken building.
            for(int i=0;i<5;i++)Emit(1,p+Jitter(.4f),V.up*Rand(.4f,1.2f),Rand(.7f,1.1f),.6f,Rand(.5f,1.1f),new Color(1,.58f,.16f,.95f),new Color(.9f,.2f,.03f,0),1);
            for(int i=0;i<7;i++)Emit(0,p+Jitter(.5f)+V.up*.4f,V.up*Rand(1.2f,2.4f)+Wind*Rand(.5f,1.5f),Rand(.5f,.8f),Rand(1.2f,1.8f),Rand(4,7),new Color(.22f,.2f,.19f,.9f),new Color(.45f,.44f,.43f,0),.5f,-.35f);
            for(int i=0;i<10;i++)Emit(3,p+Jitter(.4f),V.up*Rand(1.5f,4)+Jitter(1.2f),.07f,0,Rand(1.2f,2.6f),new Color(1,.62f,.2f,1),new Color(1,.3f,.05f,0),.8f,-.6f);
            break;
        default:
            // A ship: splinters of the hull, a burst of flame and dark smoke, and the target lurches.
            for(int i=0;i<18;i++)Emit(3,p+Jitter(.2f),Jitter(1)*5+V.up*Rand(1.5f,4.5f),Rand(.08f,.14f),0,Rand(.7f,1.3f),new Color(.66f,.5f,.32f,1),new Color(.45f,.33f,.2f,.9f),.3f,10,.1f);
            Emit(1,p,V.zero,1f,2.4f,.18f,new Color(1,.88f,.55f,1),new Color(1,.4f,.08f,0));
            for(int i=0;i<4;i++)Emit(1,p+Jitter(.3f),V.up*Rand(.2f,.9f),Rand(.5f,.8f),.8f,Rand(.4f,.8f),new Color(1,.55f,.14f,.9f),new Color(.8f,.2f,.03f,0),1);
            for(int i=0;i<5;i++)Emit(0,p+Jitter(.3f),V.up*Rand(.8f,1.8f)+Wind,Rand(.45f,.65f),Rand(1,1.5f),Rand(3,5),new Color(.27f,.25f,.24f,.9f),new Color(.5f,.5f,.5f,0),.7f,-.3f);
            foreach(var pair in frigateViews){
                var at=pair.Value.root.localPosition;
                if(Mathf.Abs(at.x-p.x)<3.5f&&Mathf.Abs(at.z-p.z)<3.5f){var side=pair.Value.root.InverseTransformPoint(transform.TransformPoint(b.from)).z;pair.Value.heelSpeed+=side>0?-4:4;}
            }
            break;
        }
    }
    // A fountain of earth: clods, a flash, a brown cloud that settles.
    void Burst(V p,Color clod,Color dust,float scale){
        Emit(1,p+V.up*.3f,V.zero,1.4f*scale,2,.16f,new Color(1,.86f,.5f,1),new Color(1,.45f,.1f,0));
        Emit(1,p+V.up*.5f,V.up,.9f*scale,1.5f,.3f,new Color(1,.55f,.15f,.9f),new Color(.6f,.2f,.05f,0));
        for(int i=0;i<(int)(20*scale);i++)Emit(3,p+Jitter(.25f),new V(Rand(-2.6f,2.6f),Rand(4,9),Rand(-2.6f,2.6f))*scale,Rand(.13f,.24f),0,Rand(.9f,1.5f),clod,clod*new Color(1,1,1,.8f),.3f,14,.03f);
        for(int i=0;i<(int)(8*scale);i++)Emit(0,p+Jitter(.3f)+V.up*.3f,new V(Rand(-1.4f,1.4f),Rand(1.5f,4),Rand(-1.4f,1.4f))*scale,Rand(.6f,.9f)*scale,Rand(1.1f,1.6f),Rand(2.6f,4.2f),dust,new Color(dust.r*1.1f,dust.g*1.1f,dust.b*1.1f,0),1.6f,1.5f);
        for(int i=0;i<(int)(8*scale);i++){float a=i*45;var d=new V(Mathf.Cos(a*Mathf.Deg2Rad),0,Mathf.Sin(a*Mathf.Deg2Rad));Emit(0,p+d*.2f+V.up*.15f,d*Rand(1.6f,3)*scale,.35f*scale,.9f,Rand(1.8f,2.8f),dust*new Color(1,1,1,.8f),new Color(dust.r,dust.g,dust.b,0),1.6f,0,0,true);}
    }
    // A sunk frigate: it rolls onto its beam, settles by the stern and goes under in smoke and foam.
    void Founder(Hull hull){
        var w=new Wreck{root=hull.root,t=0,side=Random.value<.5f?-1:1};wrecks.Add(w);
    }
    void Sinking(float dt){
        for(int i=wrecks.Count-1;i>=0;i--){
            var w=wrecks[i];w.t+=dt;
            if(w.root==null||w.t>9){if(w.root!=null)Destroy(w.root.gameObject);wrecks.RemoveAt(i);continue;}
            float k=Mathf.Clamp01(w.t/9);
            var sway=w.root.GetChild(0);
            sway.localRotation=Quaternion.Euler(w.side*48*Mathf.SmoothStep(0,1,k*1.3f),0,-14*k*k);
            sway.localPosition=new V(0,-3.4f*k*k,0);
            var at=w.root.localPosition;
            if(w.t<6&&Random.value<dt*22)Emit(0,at+new V(Rand(-2.5f,2.5f),Rand(.3f,1.5f),Rand(-.8f,.8f)),V.up*Rand(1,2)+Wind,Rand(.5f,.8f),1.3f,Rand(3,5),new Color(.2f,.19f,.18f,.9f),new Color(.45f,.45f,.45f,0),.6f,-.3f);
            if(w.t<4&&Random.value<dt*14)Emit(1,at+new V(Rand(-2,2),Rand(.3f,1),Rand(-.6f,.6f)),V.up*.6f,Rand(.5f,.9f),.5f,Rand(.4f,.8f),new Color(1,.6f,.18f,.95f),new Color(.9f,.2f,.03f,0),1);
            if(Random.value<dt*26){var p=at+new V(Rand(-3,3),0,Rand(-1.2f,1.2f));p.y=.07f;Emit(0,p,new V(Rand(-.6f,.6f),0,Rand(-.6f,.6f)),.3f,.6f,Rand(1.5f,2.5f),new Color(.96f,.98f,1,.7f),new Color(.9f,.95f,.98f,0),1,0,0,true);}
        }
    }
    // Volleys due, balls in flight, every mote aged and moved, then the mesh rebuilt back to front.
    void Gunfire(float dt){
        if(!GunsReady())return;
        if(s.Paused)dt=0;
        fxClock+=dt;
        for(int i=0;i<volleys.Count;i++)if(volleys[i].at<=fxClock){Fire(volleys[i]);volleys.RemoveAt(i--);}
        for(int i=balls.Count-1;i>=0;i--){
            var b=balls[i];b.t+=dt;
            var p=b.from+b.vel*b.t+V.down*(.5f*b.g*b.t*b.t);
            b.trail+=dt;
            while(b.trail>.018f){b.trail-=.018f;Emit(0,p,Jitter(.1f),.1f,.7f,Rand(.5f,.8f),new Color(.86f,.86f,.84f,.45f),new Color(.8f,.8f,.8f,0),1);}
            Emit(3,p,V.zero,.17f,0,dt*1.01f+.001f,new Color(.1f,.09f,.08f,1),new Color(.1f,.09f,.08f,1));
            if(b.t>=b.time){Strike(b);balls.RemoveAt(i);}
        }
        Sinking(dt);
        for(int i=motes.Count-1;i>=0;i--){
            var m=motes[i];m.age+=dt;
            if(m.age>=m.life){motes[i]=motes[motes.Count-1];motes.RemoveAt(motes.Count-1);continue;}
            m.vel*=Mathf.Exp(-m.drag*dt);
            m.vel+=V.down*(m.fall*dt);
            if(m.tile==0)m.vel+=Wind*(dt*.5f);
            m.pos+=m.vel*dt;
            if(m.settle)m.pos.y=Mathf.Max(m.pos.y,.06f);
            // A cloud grows out of the water, never into it: the quad leans back with the camera.
            else if(m.tile==0){float k=m.age/m.life;m.pos.y=Mathf.Max(m.pos.y,Ground(m.pos)+.4f*m.size*(1+m.grow*k*(2-k)));}
            else if(m.fall>0&&m.pos.y<Ground(m.pos)){m.pos.y=Ground(m.pos);m.vel=V.zero;m.fall=0;}
            m.angle+=m.spin*dt;
            motes[i]=m;
        }
        DrawMotes();
    }
    readonly List<V> fxPoints=new List<V>();readonly List<Vector2> fxUV=new List<Vector2>();
    readonly List<Color32> fxTint=new List<Color32>();readonly List<int> fxTris=new List<int>();
    readonly List<int> fxOrder=new List<int>();readonly List<float> fxDepth=new List<float>();
    void DrawMotes(){
        fxPoints.Clear();fxUV.Clear();fxTint.Clear();fxTris.Clear();fxOrder.Clear();fxDepth.Clear();
        var cam=eye.transform;
        V right=transform.InverseTransformDirection(cam.right),up=transform.InverseTransformDirection(cam.up),fwd=transform.InverseTransformDirection(cam.forward);
        var from=transform.InverseTransformPoint(cam.position);
        for(int i=0;i<motes.Count;i++){fxOrder.Add(i);fxDepth.Add(V.Dot(motes[i].pos-from,fwd));}
        fxOrder.Sort((a,b)=>fxDepth[b].CompareTo(fxDepth[a]));
        foreach(int i in fxOrder){
            var m=motes[i];float k=m.age/m.life;
            float size=m.size*(1+m.grow*k*(2-k));
            var c=Color.Lerp(m.from,m.to,k);
            if(m.tile==0)c.a*=Mathf.Clamp01(m.age*10);
            V a,b;
            var flat=m.vel-fwd*V.Dot(m.vel,fwd);
            if(m.stretch>0&&flat.sqrMagnitude>1e-4f){
                a=flat.normalized;b=V.Cross(fwd,a).normalized;
                a*=size*.5f+flat.magnitude*m.stretch;b*=size*.5f;
            }else{
                float r=m.angle*Mathf.Deg2Rad,cs=Mathf.Cos(r)*size*.5f,sn=Mathf.Sin(r)*size*.5f;
                a=right*cs+up*sn;b=up*cs-right*sn;
            }
            int n=fxPoints.Count;
            fxPoints.Add(m.pos-a-b);fxPoints.Add(m.pos+a-b);fxPoints.Add(m.pos+a+b);fxPoints.Add(m.pos-a+b);
            float u0=(m.tile%2)*.5f+.004f,v0=(m.tile/2)*.5f+.004f,u1=u0+.492f,v1=v0+.492f;
            fxUV.Add(new Vector2(u0,v0));fxUV.Add(new Vector2(u1,v0));fxUV.Add(new Vector2(u1,v1));fxUV.Add(new Vector2(u0,v1));
            Color32 t=c;fxTint.Add(t);fxTint.Add(t);fxTint.Add(t);fxTint.Add(t);
            fxTris.Add(n);fxTris.Add(n+2);fxTris.Add(n+1);fxTris.Add(n);fxTris.Add(n+3);fxTris.Add(n+2);
        }
        smoke.Clear();
        smoke.indexFormat=fxPoints.Count>65000?UnityEngine.Rendering.IndexFormat.UInt32:UnityEngine.Rendering.IndexFormat.UInt16;
        smoke.SetVertices(fxPoints);smoke.SetUVs(0,fxUV);smoke.SetColors(fxTint);smoke.SetTriangles(fxTris,0,false);
        smoke.bounds=new Bounds(new V(Settlement.W*.5f,0,-Settlement.H*.5f),new V(Settlement.W+200,200,Settlement.H+200));
    }
 }
}
