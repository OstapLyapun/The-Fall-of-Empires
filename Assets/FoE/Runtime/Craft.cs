using System;
using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
namespace FoE {
 // Build an entire object into one indexed mesh, including the small joinery.
 sealed class Craft {
    readonly List<V> pts=new List<V>();
    readonly List<int> ix=new List<int>();
    readonly List<Color32> colors=new List<Color32>();
    readonly System.Random rng=new System.Random(102);
    static readonly V up=V.up,right=V.right,fwd=V.forward;
    const int wood=0x805431,bark=0x563822,oak=0xa77b4b,straw=0xcda05a,cloth=0x235889;
    float Noise(){return (float)rng.NextDouble();}
    void Face(V a,V b,V c,int rgb,V? d=null){
        var col=new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        int n=pts.Count;pts.Add(a);pts.Add(b);pts.Add(c);
        for(int i=0;i<3;i++){colors.Add(col);ix.Add(n+i);}
        if(d.HasValue){pts.Add(d.Value);colors.Add(col);ix.Add(n+2);ix.Add(n+3);ix.Add(n);}
    }
    public void Beam(V a,V b,float rad,int col,int sides=6,float tip=-1){
        V axis=(b-a).normalized;
        V x=V.Cross(axis,Mathf.Abs(axis.y)>.9f?fwd:up).normalized,z=V.Cross(axis,x);
        if(tip<0)tip=rad;
        for(int i=0;i<sides;i++){
            float t=i*2*Mathf.PI/sides,r=(i+1)*2*Mathf.PI/sides;
            V p=x*Mathf.Cos(t)+z*Mathf.Sin(t),q=x*Mathf.Cos(r)+z*Mathf.Sin(r);
            Face(a+p*rad,a+q*rad,b+q*tip,col,b+p*tip);
            Face(b,b+p*tip,b+q*tip,col);Face(a,a+q*rad,a+p*rad,col);
        }
    }
    void Box(V p,float w,float h,float d,int rgb){
        V x=right*w*.5f,z=fwd*d*.5f,y=up*h;
        for(int i=-1;i<=1;i+=2){
            V a=p+i*x-z,b=p+i*x+z;
            Face(a,b,b+y,rgb,a+y);
            a=p-x+i*z;b=p+x+i*z;
            Face(a,b,b+y,rgb,a+y);
        }
        Face(p-x-z+y,p+x-z+y,p+x+z+y,rgb,p-x+z+y);
    }
    public void Finish(Mesh m){
        m.Clear();m.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(pts);m.SetTriangles(ix,0);m.SetColors(colors);m.RecalculateNormals();
        pts.Clear();ix.Clear();colors.Clear();
    }
    public void Fortress(int level,int banner){
        House(0,true,banner);
        for(int i=-1;i<=1;i+=2){
            for(int j=-1;j<=1;j+=2){
                V basePoint=new V(2.98f*i,0,j*2.71f);
                float top=level==3?4:level==2?3.15f:2.4f;
                Box(basePoint-up*.45f,1.15f,top+.45f,1.15f,0xa2896b);
                Box(basePoint+up*(top-.23f),1.35f,.23f,1.35f,wood);
                Box(basePoint+up*(top-.86f),.16f,.48f,1.18f,0x302a29);
                Beam(basePoint+up*top,basePoint+up*(top+1.1f),1.01f,0x803b2a,4,.05f);
            }
            for(int n=-10;n<=10;n++){
                V p=new V(i*3.22f,-.49f,n*.21f);
                Beam(p,p+up*1.8f,.135f,bark,5);
                Beam(p+up*1.8f,p+up*2.17f,.135f,oak,5,.006f);
            }
        }
    }
    public void BuildingSite(int stage){
        // The foundation, posts and rafters appear as work is delivered.
        Box(-up*.22f,3.4f,.38f,3.6f,0x856F58);
        for(int sign=-1;sign<=1;sign+=2){
            Beam(new V(sign*1.55f,.12f,-1.7f),new V(sign*1.55f,.12f,1.7f),.16f,oak);
            Beam(new V(-1.55f,.12f,sign*1.7f),new V(1.55f,.12f,sign*1.7f),.16f,oak);
            if(stage==0)continue;
            for(int j=-1;j<=1;j++){
                V p=new V(sign*1.55f,0,j*1.7f);
                Beam(p,p+up*1.8f,.12f,bark);
                if(stage>=2)Beam(p+up*1.8f,new V(0,2.9f,p.z),.12f,oak);
            }
            Beam(new V(sign*1.55f,1.8f,-1.7f),new V(sign*1.55f,1.8f,1.7f),.14f,wood);
        }
    }
    public void House(int kind,bool ready,int banner=cloth){
        bool hall=kind==0,shed=kind==2;
        float x=hall?2.42f:1.47f,z=hall?2.97f:1.7f,e=hall?2.24f:1.65f,h=hall?4.12f:2.86f;
        Box(-up*.58f,2*x+.17f,.71f,2*z+.15f,0x766451);
        for(int sign=-1;sign<=1;sign+=2){
            for(int j=0;j<=4;j++){
                V p=new V(sign*x,0,-z+z*j/2);
                Beam(p,p+up*(e+.12f),.105f,bark);
                if(j<4)Beam(p+up*.17f,p+up*e+fwd*z*.5f,.065f,wood);
            }
            Beam(new V(sign*x,e,-z-.27f),new V(sign*x,e,z+.27f),.115f,wood);
            for(int j=0;j<=5;j++){
                float zz=-z+2*z*j/5;
                Beam(new V(0,h,zz),new V(sign*(x+.4f),e-.25f,zz),.085f,bark);
            }
        }
        if(!ready)return;
        if(!shed){
            Box(up*.1f,x*2-.06f,e-.1f,z*2-.04f,0xd6bb89);
            for(int i=-1;i<=1;i+=2){
                float front=z*i;
                Face(new V(-x,e,front),new V(x,e,front),new V(0,h,front),wood);
                for(int j=-6;j<=6;j++){
                    float xx=x*j/7;
                    Box(new V(xx,e,front),x*.128f,(h-e)*(1-Mathf.Abs(xx)/x),.075f,j%2==0?oak:wood);
                }
                Beam(new V(-x,e,front),new V(x,e,front),.107f,bark);
                for(int j=-1;j<=1;j+=2){
                    Beam(new V(j*.59f,0,front),new V(j*.59f,e,front),.092f,wood);
                    for(int a=-1;a<=1;a+=2){
                        V p=new V(x*i,e*.41f,z*a*.27f);
                        Box(p,.16f,.64f,.66f,0x34261b);
                        Box(p-up*.06f,.32f,.09f,.85f,oak);
                        for(int k=-1;k<=1;k++)Box(p+fwd*k*.2f,.19f,.65f,.035f,wood);
                    }
                }
                Box(new V(0,.1f,front),1.05f,e*.84f,.09f,0x342519);
                for(int j=0;j<5;j++)Box(new V(-.4f+j*.2f,.1f,front+i*.07f),.185f,e*.8f,.07f,wood);
                for(int j=0;j<2;j++)Box(new V(0,.37f+j*.8f,front+i*.11f),1.1f,.105f,.09f,bark);
                Box(new V(0,0,front+.24f*i),1.48f,.2f,.55f,oak);
            }
        }else{
            for(int j=0;j<6;j++)for(int a=0;a<6-j;a++){
                V p=new V(-1.1f+.28f*a+.14f*j,.27f+j*.22f,0);
                Beam(p-fwd*(z+Noise()*.2f),p+fwd*z,.139f,j%2==0?wood:oak,8);
            }
            for(int j=0;j<4;j++){
                V p=new V(.87f,.14f,j*.74f-1.15f);
                Beam(p,p+up*.92f,.36f,oak,12);
                for(int a=0;a<2;a++)Beam(p+up*(.16f+.56f*a),p+up*(.23f+.56f*a),.38f,0x434137,12);
            }
        }
        // Staggered bundles of thatch, ridge pole and crossed end rafters.
        for(int sign=-1;sign<=1;sign+=2){
            V edge=new V(sign*(x+.45f),e-.17f,0),ridge=up*(h+.14f);
            V half=fwd*(z+.4f);
            Face(edge-half,edge+half,ridge+half,straw,ridge-half);
            for(int j=0;j<64;j++){
                V offset=half*(j/31.5f-1);
                Beam(ridge+offset,edge+offset+right*sign*Noise()*.13f,.1f,(j%4==0?0xc28b43:j%3==0?0xe0b26a:straw),5,.12f);
            }
            for(int end=-1;end<=1;end+=2){
                V p=half*end;
                Beam(edge+p,p+ridge+(ridge-edge)*.14f,.115f,bark);
            }
        }
        Beam(new V(0,h+.25f,-z-.6f),new V(0,h+.25f,z+.6f),.13f,oak);
        if(hall){
            V mast=new V(2.65f,0,-3.1f);
            Beam(mast,mast+up*4.35f,.055f,bark);
            for(int j=0;j<8;j++){
                V a=mast+up*4.25f+right*j*.19f+fwd*Mathf.Sin(j)*.14f;
                V b=mast+up*4.25f+right*(j+1)*.19f+fwd*Mathf.Sin(j+1)*.14f;
                Face(a,b,b-up*.87f,banner,a-up*.87f);Face(a-up*.87f,b-up*.87f,b-up*.96f,0xe6b84c,a-up*.96f);
            }
            for(int j=-8;j<=8;j++)if(Math.Abs(j)>2){
                V p=new V(j*.37f,-.27f,-3.48f);
                Beam(p,p+up*1.31f,.16f,wood);Beam(p+up*1.31f,p+up*1.65f,.16f,oak,6,.01f);
            }
        }
    }
    // A timber headframe over the shaft, a winch wheel and a heap of ore of the deposit's colour.
    public void Mine(bool ready){
        Box(-up*.5f,4.2f,.62f,4.2f,0x6d5f50);
        Box(up*.1f,1.5f,.12f,1.5f,0x1c1814);
        for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)Beam(new V(i*.95f,.1f,j*.95f),new V(i*.22f,3.3f,j*.22f),.11f,bark);
        if(!ready)return;
        for(int i=-1;i<=1;i+=2){Box(new V(i*.8f,.1f,0),.16f,.3f,1.7f,wood);Box(new V(0,.1f,i*.8f),1.7f,.3f,.16f,wood);}
        Beam(new V(-.35f,3.25f,0),new V(.35f,3.25f,0),.07f,oak);
        for(int j=0;j<8;j++){
            float a=j*Mathf.PI/4,b=(j+1)*Mathf.PI/4;
            Beam(new V(0,3.25f+.55f*Mathf.Cos(a),.55f*Mathf.Sin(a)),new V(0,3.25f+.55f*Mathf.Cos(b),.55f*Mathf.Sin(b)),.05f,wood,5);
        }
        Beam(up*3.25f,up*.4f,.02f,0x3a3026,4);
        for(int j=0;j<14;j++){
            V p=new V(1.25f+Noise()*.7f,.12f+(j>9?.22f:0),-1.3f+Noise()*.9f);
            Beam(p,p+up*(.18f+Noise()*.12f),.22f+Noise()*.1f,j%3==0?0x9a5d34:0xb8733f,6,.06f);
        }
        Box(new V(-1.35f,.1f,1.25f),.95f,.42f,.62f,oak);
    }
    // A stone smelting furnace with a tall chimney, bellows and the glow of the hearth.
    public void Foundry(bool ready){
        Box(-up*.55f,4.7f,.66f,4.3f,0x6f6660);
        if(!ready){
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2)Beam(new V(i*1.6f,0,j*1.4f),new V(i*1.6f,2.6f,j*1.4f),.1f,bark);
            Box(new V(-.2f,.1f,0),1.9f,.9f,1.9f,0x8b8178);return;
        }
        Box(new V(-.3f,.1f,0),2.6f,1.9f,2.4f,0x8b8178);
        Box(new V(-.3f,2f,0),2.3f,.25f,2.1f,0x6b625b);
        Box(new V(-.3f,.35f,-1.21f),1f,.85f,.06f,0x241a14);
        Box(new V(-.3f,.42f,-1.25f),.7f,.5f,.06f,0xf08a2c);
        Box(new V(-.3f,.52f,-1.28f),.38f,.28f,.05f,0xffd27a);
        Box(new V(-.95f,2.2f,.4f),.8f,2.8f,.8f,0x7a716a);
        Box(new V(-.95f,4.9f,.4f),.95f,.2f,.95f,0x5a514b);
        for(int i=-1;i<=1;i+=2){
            V post=new V(1.65f,0,i*1.25f);Beam(post,post+up*2.4f,.1f,bark);
        }
        Beam(new V(1.65f,2.4f,-1.4f),new V(1.65f,2.4f,1.4f),.1f,wood);
        Box(new V(1.45f,.1f,.35f),.75f,.45f,.95f,0x5b3d24);
        Box(new V(1.45f,.55f,.35f),.6f,.1f,.8f,0x8a6a48);
        for(int j=0;j<6;j++)Box(new V(1.35f,.1f+j*.14f,-.75f),.5f,.13f,.3f,j%2==0?0xc88a3c:0xd89b4c);
    }
    public void Actor(V p,float angle,float stride,float swing,bool soldier,bool selected,bool loaded,int id,int era,bool steel,int tool,bool simple){
        Quaternion q=Quaternion.Euler(0,angle,0);
        V x=q*right,z=q*fwd;
        int tunic=soldier?cloth:id%2==0?0xcab796:0x98704c,skin=0xc58960;
        if(!soldier&&era>=4)tunic=id%2==0?0x465972:0x687066;
        int metal=steel?0x9faab4:0xc4914b;
        V hips=p+up*(.72f+Mathf.Abs(stride)*.04f),neck=hips+up*(.55f-swing*.11f)+z*swing*.22f;
        Beam(hips-up*.15f,hips+up*.15f,.236f,tunic,8,.167f);
        Beam(hips+up*.13f,neck,.16f,soldier&&steel?metal:tunic,8,.226f);
        Beam(hips+up*.09f,hips+up*.18f,.2f,soldier?bark:cloth,8);
        Beam(neck,neck+up*.315f,.114f,skin,8,.147f);
        Beam(neck+up*.235f,neck+up*.39f,.167f,soldier?metal:era>=4?0x31383c:0x563825,8,.097f);
        if(!simple){
            Beam(neck+up*.155f+z*.11f,neck+up*.14f+z*.177f,.037f,0xb0774f,5,.022f);
            Beam(neck-up*.035f,neck+up*.022f,.142f,soldier?0xa32f27:0x234e70,7);
            Beam(hips+up*.14f+z*.19f,hips+up*.14f+z*.215f,.042f,0xdab161,4);
            if(!soldier&&era<4){
                Beam(neck+up*.255f,neck+up*.293f,.238f,0xc49551,10);
                Beam(neck+up*.289f,neck+up*.4f,.156f,0xe5bb71,9,.12f);
            }
        }
        if(soldier&&steel)Beam(neck+up*.23f,neck+up*.29f,.212f,0x495159,10);
        if(!soldier&&era>=4)Beam(neck+up*.23f+z*.06f,neck+up*.27f+z*.06f,.181f,0x31383c,8);
        for(int i=-1;i<=1;i+=2){
            V foot=p+x*i*.106f+z*i*stride*.25f+up*(.09f+.125f*Mathf.Max(0,i*stride));
            V knee=(foot+hips)*.5f+z*.09f+x*i*.045f;
            Beam(hips+x*i*.1f,knee,.1f,0x553725,6,.079f);
            Beam(knee,foot,.081f,0x764b32,6,.06f);Beam(foot,foot+z*.16f,.08f,0x37251a);
            V shoulder=neck+x*i*.19f-up*.07f;
            V elbow=shoulder+x*i*.07f-up*.225f-z*i*.12f*stride;
            V hand=elbow+z*(soldier?.245f:.13f)-up*(soldier?.02f:.204f)+up*swing*.245f;
            if(tool!=0){
                float arc=Mathf.Lerp(tool==2?-.42f:-.15f,tool==2?2.2f:1.72f,swing);
                V axis=up*Mathf.Cos(arc)+z*Mathf.Sin(arc);
                V grip=neck+z*(.16f+.17f*swing)+up*(.1f-.42f*swing);
                hand=grip+axis*(i*.077f)+x*(i*.043f);
                elbow=(shoulder+hand)*.5f+x*i*.1f-up*.124f;
                if(i==1){
                    V head=grip+axis*.64f,edge=z*Mathf.Cos(arc)-up*Mathf.Sin(arc);
                    Beam(grip-axis*.26f,head+axis*.06f,.031f,oak,5);
                    if(tool==2){
                        for(int side=-1;side<=1;side+=2)
                            Beam(head,head+edge*side*.29f+axis*.065f,.068f,0x6b7175,5,.009f);
                    }else{
                        Beam(head-edge*.075f,head+edge*.14f,.068f,0x55575a,6,.12f);
                        Beam(head+edge*.14f,head+edge*.18f,.12f,0xb4bcc1,6,.11f);
                    }
                }
            }
            Beam(shoulder,elbow,.084f,tunic,6,.062f);Beam(elbow,hand,.061f,skin,6,.045f);
            if(!simple){
                Beam(hand,hand+z*.061f,.064f,skin,5,.045f);
                if(soldier)Beam(shoulder,shoulder-up*.115f,.113f,metal,7,.126f);
            }
            if(tool!=0)continue;
            if(i==1){
                V axis=up*(1-swing*.58f)+z*swing*.7f;
                V end=hand+axis*(soldier?1.36f:.45f);
                Beam(hand-axis*(soldier?.74f:.16f),end,.025f,wood,5);
                if(soldier)Beam(end,end+up*.26f,.07f,metal,5,.005f);
                else Beam(end,end+z*.16f,.055f,0x777471,5,.101f);
            }else if(soldier){
                Beam(hand,hand+z*.075f,.39f,steel?metal:oak,14);Beam(hand+z*.075f,hand+z*.1f,.342f,cloth,14);
                Beam(hand+z*.1f,hand+z*.16f,.104f,0xe2b35b,8);
                if(!simple){
                    Beam(hand+z*.105f-up*.29f,hand+z*.105f+up*.29f,.024f,0xffca66,4);
                    Beam(hand+z*.105f-x*.25f,hand+z*.105f+x*.25f,.024f,0xffca66,4);
                }
            }
        }
        if(loaded)Beam(hips-z*.27f,hips-z*.27f+up*.46f,.19f,oak,9,.24f);
        if(selected)Ring(p,angle);
    }
    // What a peasant model holds: the swinging axe or pick, the load on the back and the selection ring.
    // Where the hands hold a tool during its swing: the grip point, the haft direction from the grip
    // to the head, and the direction the striking edge faces, which is the way the head travels.
    // Tool 1 is the axe, chopped level from over the right shoulder into the trunk; 2 the pickaxe,
    // brought down overhead onto the rock; 3 the hammer, short strokes low in front of a crouch;
    // 4 the sickle, swept low from right to left through the wheat. swing 0 is wound up, 1 the blow.
    // Per tool: grip wound up and at the blow, the plane of the swing (up and forward axes) and
    // the arc in radians from the up axis toward the forward one.
    static readonly V[] grips={new V(.42f,1.45f,-.12f),new V(.02f,1f,.42f),new V(.18f,1.72f,.04f),new V(.05f,.8f,.46f),new V(.2f,.92f,.28f),new V(.15f,.6f,.48f),new V(.4f,.52f,.36f),new V(-.18f,.44f,.5f)};
    static readonly V[] planes={new V(.4f,.92f,0),new V(-.42f,0,.91f),new V(0,1,0),new V(0,0,1),new V(0,1,0),new V(0,0,1),new V(1,-.25f,0),new V(0,-.25f,1)};
    static readonly float[] arcs={-.55f,1.62f,-.6f,2.25f,-.35f,2.1f,.5f,2.4f};
    public static readonly float[] Reach={0,.64f,.64f,.34f,.15f};
    public static void Hold(V p,float angle,float swing,int tool,out V grip,out V axis,out V edge){
        var q=Quaternion.Euler(0,angle,0);int i=Mathf.Clamp(tool,1,4)-1;
        V u=planes[2*i].normalized,f=planes[2*i+1].normalized;
        float arc=Mathf.Lerp(arcs[2*i],arcs[2*i+1],swing);
        V g=V.Lerp(grips[2*i],grips[2*i+1],swing)+(f*.1f+u*.06f)*Mathf.Sin(swing*Mathf.PI);
        grip=p+q*g;axis=q*(u*Mathf.Cos(arc)+f*Mathf.Sin(arc));edge=q*(f*Mathf.Cos(arc)-u*Mathf.Sin(arc));
    }
    // What a peasant model holds: the axe, the hammer or the sickle (the pickaxe is its own textured
    // model), chips or straw flying from the blow for a moment after it lands, the load on the back and the ring.
    // since is the time in seconds since the last blow.
    public void Gear(V p,float angle,float swing,int tool,float since,bool loaded,bool selected){
        V z=Quaternion.Euler(0,angle,0)*fwd;
        if(tool==1||tool==3){
            V grip,axis,edge;Hold(p,angle,swing,tool,out grip,out axis,out edge);
            V head=grip+axis*Reach[tool];
            if(tool==1){
                Beam(grip-axis*.26f,head+axis*.06f,.031f,oak,5);
                Beam(head-edge*.075f,head+edge*.14f,.068f,0x55575a,6,.12f);
                Beam(head+edge*.14f,head+edge*.18f,.12f,0xb4bcc1,6,.11f);
            }else{
                Beam(grip-axis*.08f,head,.024f,oak,5);
                Beam(head-edge*.09f,head+edge*.09f,.055f,0x4d5154,6);
            }
        }else if(tool==4){
            // A short handle and a blade curving from it towards the stroke, its inner edge hooking the stalks.
            V grip,axis,edge;Hold(p,angle,swing,tool,out grip,out axis,out edge);
            V head=grip+axis*Reach[tool];
            Beam(grip-axis*.05f,head,.034f,oak,5);
            const float R=.12f;V last=head;
            for(int j=1;j<=6;j++){
                float t=j*Mathf.PI*.9f/6;
                V next=head+axis*(R*Mathf.Sin(t))+edge*(R*(1-Mathf.Cos(t)));
                Beam(last,next,.028f-.003f*j,0xb4bcc1,4);last=next;
            }
        }
        if(tool!=0&&since<.45f){
            V grip,axis,edge;Hold(p,angle,1,tool,out grip,out axis,out edge);
            V hit=grip+axis*Reach[tool];hit.y=Mathf.Max(hit.y,p.y+.08f);
            int col=tool==1?0xd9b27a:tool==2?0x8d8a84:tool==4?0xe3c46a:0xb59a72;
            for(int j=0;j<6;j++){
                float a=j*2.4f+p.x*3.1f+p.z*1.7f,speed=1.1f+.35f*(j%3);
                V dir=Quaternion.AngleAxis(a*57.3f,up)*(z*.35f+V.Cross(up,z)*.9f)+up*(1.2f+.3f*(j%2));
                V at=hit+dir*speed*since*.8f-up*4.9f*since*since;
                if(at.y<p.y)continue;
                Beam(at,at+dir.normalized*.05f,.022f,col,4);
            }
        }
        if(loaded){V back=p+up*.95f-z*.3f;Beam(back,back+up*.46f,.19f,oak,9,.24f);}
        if(selected)Ring(p,angle);
    }
    public void Ring(V p,float angle){
        Quaternion q=Quaternion.Euler(0,angle,0);
        V x=q*right,z=q*fwd;
        for(int i=0;i<24;i++){
            float a=i*Mathf.PI/12,b=(i+1)*Mathf.PI/12;
            V u=x*Mathf.Sin(a)+z*Mathf.Cos(a),v=x*Mathf.Sin(b)+z*Mathf.Cos(b),basePt=p+up*.065f;
            Face(basePt+u*.51f,basePt+v*.51f,basePt+v*.46f,0xffdc74,basePt+u*.46f);
        }
    }
 }
}

