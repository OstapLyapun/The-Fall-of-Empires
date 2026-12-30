Shader "FoE/Craft" {
 Properties { _MainTex ("Surface grain", 2D) = "white" {} }
 SubShader {
 Tags { "RenderType"="Opaque" }
 Cull Off
 Pass {
 Tags { "LightMode"="ForwardBase" }
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #pragma multi_compile_fwdbase
 #include "UnityCG.cginc"
 #include "AutoLight.cginc"
 sampler2D _MainTex;
 struct Inp {float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;};
 struct Data {float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 n:TEXCOORD1;float4 col:COLOR;SHADOW_COORDS(2)};
 Data vert(Inp v){
 Data o;o.pos=UnityObjectToClipPos(v.vertex);o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
 o.n=UnityObjectToWorldNormal(v.normal);o.col=v.color;
 TRANSFER_SHADOW(o)
 return o;
 }
 fixed4 frag(Data i):SV_Target{
 float3 n=normalize(i.n); n*=dot(n,_WorldSpaceCameraPos-i.world)<0?-1:1;
 float3 light=normalize(float3(-.55,1,-.45));
 float shade= .65+.13*n.y+.44*saturate(dot(n,light))*SHADOW_ATTENUATION(i);
 float2 uv=i.world.xz+float2(.38,.91)*i.world.y;
 float grain=tex2D(_MainTex,uv*.28).g;
 float3 rgb=i.col.rgb*shade*(.86+.42*grain);
 #ifndef UNITY_COLORSPACE_GAMMA
 rgb=GammaToLinearSpace(rgb);
 #endif
 return float4(rgb,1);
 }
 ENDCG
 }
 UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
 }
}
