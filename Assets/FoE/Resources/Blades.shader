Shader "FoE/Blades" {
 Properties { _MainTex ("Meadow", 2D) = "white" {} _Wind ("Wind", Float) = 1 }
 SubShader { Tags {"RenderType"="Opaque"} Cull Off
 Pass { Tags {"LightMode"="ForwardBase"}
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fwdbase
 #include "UnityCG.cginc"
 #include "AutoLight.cginc"
 sampler2D _MainTex,_Shade;
 float _Wind;
 // uv0: x = position along the blade, y = blade height. uv1: root in settlement cells.
 struct Inp {float4 vertex:POSITION;float4 color:COLOR;float2 t:TEXCOORD0;float2 root:TEXCOORD1;};
 struct Data {float4 pos:SV_POSITION;float3 col:TEXCOORD0;float t:TEXCOORD1;SHADOW_COORDS(2)};
 Data vert(Inp v){
  Data o;
  float2 p=v.root;
  // Buildings, trees and stones darken _Shade; grass under them folds down to the root.
  // The green channel holds their footprints alone, the red one their shadows as well.
  float occ=tex2Dlod(_Shade,float4(p/float2(96,76),0,0)).g;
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
  TRANSFER_SHADOW(o)
  return o;
 }
 fixed4 frag(Data i):SV_Target{
  float sun=.79+.21*SHADOW_ATTENUATION(i);
  return float4(i.col*sun,1);
 }
 ENDCG
 }
 }
}
