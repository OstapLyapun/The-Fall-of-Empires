Shader "FoE/Blades" {
 Properties { _MainTex ("Meadow", 2D) = "white" {} _Wind ("Wind", Float) = 1 }
 SubShader { Tags {"RenderType"="Opaque"} Cull Off
 Pass { Tags {"LightMode"="ForwardBase"}
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fwdbase
 #pragma target 3.0
 #include "UnityCG.cginc"
 #include "AutoLight.cginc"
 sampler2D _MainTex,_Shade;
 float _Wind;
 // uv0: x = position along the blade, y = blade height. uv1: root in settlement cells.
 struct Inp {float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;float2 t:TEXCOORD0;float2 root:TEXCOORD1;};
 struct Data {float4 pos:SV_POSITION;float3 col:TEXCOORD0;float t:TEXCOORD1;float3 n:TEXCOORD2;float3 world:TEXCOORD3;SHADOW_COORDS(4)};
 Data vert(Inp v){
  Data o;
  float2 p=v.root;
  // Buildings, trees and stones darken _Shade; grass under them folds down to the root.
  float occ=tex2Dlod(_Shade,float4(p/float2(96,76),0,0)).r;
  float stand=smoothstep(.93,.985,occ);
  float3 base=float3(p.x,v.vertex.y-v.t.y*v.t.x,-p.y);
  v.vertex.xyz=lerp(base,v.vertex.xyz,stand);
  // Slow swell plus a travelling gust, strongest at the tips.
  float phase=_Time.y*1.7+p.x*.35+p.y*.22;
  float gust=sin(_Time.y*.6-p.x*.08+p.y*.05);
  float sway=(.55*sin(phase)+.3*sin(phase*2.3+1.7)+.6*max(0,gust))*_Wind;
  float reach=v.t.x*v.t.x*v.t.y*.2*stand;
  v.vertex.xz+=float2(.93,.37)*sway*reach;
  v.vertex.y-=abs(sway)*reach*.25;
  o.pos=UnityObjectToClipPos(v.vertex);
  float2 uv=abs(frac(p/float2(80,54))*2-1);
  float3 meadow=tex2Dlod(_MainTex,float4(uv,0,0)).rgb;
  float3 tone=v.color.rgb*2;
  #ifndef UNITY_COLORSPACE_GAMMA
   tone=GammaToLinearSpace(tone);
  #endif
  o.col=meadow*tone*lerp(.82,1,occ);o.t=v.t.x;
  o.n=UnityObjectToWorldNormal(v.normal);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
  TRANSFER_SHADOW(o)
  return o;
 }
 fixed4 frag(Data i):SV_Target{
  // Two-sided leaf: light the face turned to the camera, let the sun glow through from behind.
  float3 n=normalize(i.n);n*=dot(n,_WorldSpaceCameraPos-i.world)<0?-1:1;
  float3 l=normalize(float3(-.55,1,-.45));
  float lit=SHADOW_ATTENUATION(i);
  float shade=.6+.12*n.y+.42*saturate(dot(n,l))*lit+.2*saturate(-dot(n,l))*lit*i.t;
  return float4(i.col*shade,1);
 }
 ENDCG
 }
 }
}
