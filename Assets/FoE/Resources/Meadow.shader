Shader "FoE/Meadow" {
 Properties { _Ripples ("Moving water", Float) = 1
 _MainTex ("Meadow", 2D) = "white" {} }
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
 float _Ripples;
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
  float grain=tex2D(_MainTex,p*.18).g;
  float edge=bank+.34*(grain-.45);
  float shallows=smoothstep(1.25,3.13,edge);
  float3 water=lerp(float3(.105,.27,.33),float3(.36,.57,.49),shallows);
  if(_Ripples>.5 && bank<3.35){
    float flow=_Time.y*.09;
    float a=tex2D(_MainTex,p*float2(.16,.6)+float2(flow*.3,-flow)).g;
    float b=tex2D(_MainTex,p.yx*float2(.45,.13)+float2(-flow*.75,.45)).g;
    float wave=sin(16*p.y+2.8*sin(3.6*p.x+flow*5)+a*7-flow*23);
    float light=smoothstep(.78,1.0,wave)*smoothstep(.12,.52,a+b*.6);
    water+=float3(.18,.21,.22)*light+.055*(a-b);
    water+=smoothstep(2.47,2.97,edge)*smoothstep(.38,.73,b)*.22;
  }
  float track=abs(road-.51+(grain-.46)*.23);
  float rut=1-smoothstep(.05,.21,track);
  float3 trail=lerp(float3(.59,.46,.30),float3(.77,.635,.425),grain);
  trail*=1-.13*rut;
  #ifndef UNITY_COLORSPACE_GAMMA
    trail=GammaToLinearSpace(trail);water=GammaToLinearSpace(water);
  #endif
  float worn=1-smoothstep(.62,1.46,min(road,edge-2.95)+(n-.5)*.86+(grain-.5)*.6);
  float3 earth=lerp(meadow,trail*(.86+n*.38),worn);
  float occ=tex2D(_Shade,p/float2(96,76)).r;
  float sun=.79+.21*SHADOW_ATTENUATION(i);
  return float4(lerp(earth*occ*sun,water*lerp(.78,1,sun),(1-smoothstep(2.77,3.14,edge))*smoothstep(-.23,.28,ford+(grain-.45)*.49)),1);
 }
 ENDCG
 }
 }
}

