Shader "FoE/Meadow" {
 Properties { _MainTex ("Meadow", 2D) = "white" {} }
 SubShader { Tags {"RenderType"="Opaque"}
 Pass { Tags {"LightMode"="ForwardBase"}
 Cull Off
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fwdbase
 #include "UnityCG.cginc"
 #include "AutoLight.cginc"
 sampler2D _Shade;
 sampler2D _MainTex;
 struct V {float4 pos:SV_POSITION; float2 p:TEXCOORD0;SHADOW_COORDS(1)};
 V vert(appdata_base v){V o;o.pos=UnityObjectToClipPos(v.vertex);o.p=float2(v.vertex.x,-v.vertex.z);TRANSFER_SHADOW(o) return o;}
 fixed4 frag(V i):SV_Target{
  float2 p=i.p;
  float2 uv=abs(frac(p/float2(80,54))*2-1);
  float3 meadow=tex2D(_MainTex,uv).rgb;
  float n=tex2D(_MainTex,uv.yx*2).g;
  float road=abs(p.y-35-1.4*sin(.43*p.x));
  float bank=abs(p.x-49-1.6*sin(p.y*.18)-.6*sin(p.y*.35));
  float ford=min(abs(p.y-35)-2.5,abs(p.y-61)-1.5);
  float3 water=lerp(float3(.14,.32,.36),float3(.38,.58,.52),smoothstep(1,3,bank));
  water+=.018*sin(25*p.y+3*sin(p.x*6+_Time.y*1.5));
  float3 trail=float3(.69,.56,.36);
  #ifndef UNITY_COLORSPACE_GAMMA
    trail=GammaToLinearSpace(trail);water=GammaToLinearSpace(water);
  #endif
  float3 earth=lerp(meadow,trail*(.87+n*.43),1-smoothstep(.3,1.5,min(road,bank-2.8)+n*.63));
  float occ=tex2D(_Shade,p/float2(96,76)).r;
  float sun=.65+.35*SHADOW_ATTENUATION(i);
  return float4(lerp(earth*occ*sun,water,(1-smoothstep(2.85,3.1,bank))*smoothstep(-.25,.15,ford)),1);
 }
 ENDCG
 }
 }
}

