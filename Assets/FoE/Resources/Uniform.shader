Shader "FoE/Uniform" {
 Properties { _Uniform ("Uniform",Float)=0 _MainTex ("Palette",2D)="white" {} _Faction ("Tint",Color)=(1,1,1,1) }
 SubShader { Tags {"RenderType"="Opaque"} Cull Off
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex;float4 _Faction;float _Uniform;
 struct Data {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 n:TEXCOORD1;float3 view:TEXCOORD2;};
 Data vert(appdata_base v){Data o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;o.n=UnityObjectToWorldNormal(v.normal);o.view=WorldSpaceViewDir(v.vertex);return o;}
 fixed4 frag(Data i):SV_Target{
 float3 c=tex2D(_MainTex,i.uv).rgb;float3 n=normalize(i.n);float3 l=normalize(float3(-.5,1,-.45));
 if(_Faction.r>1.1 && c.b>c.r*1.25 && c.b>c.g*1.12)c=float3(c.b,c.g*.67,c.r*.85);
 if(_Uniform>.5 && c.b>c.r*1.25 && c.b>c.g*1.12)
     c=c.b*(_Uniform>1.5?float3(.61,.68,.43):float3(.22,.42,.62));
 float diffuse=.64+.14*n.y+.55*max(0,dot(n,l));
 float spec=pow(saturate(dot(n,normalize(l+normalize(i.view)))),20)*.18;
 return float4(c*diffuse*_Faction.rgb+spec,1);
 }
 ENDCG
 }
 UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
 }
}

