Shader "FoE/Forged" {
 // Metal/roughness PBR for the textured tools: base colour, ORM (occlusion, roughness, metallic) and a
 // tangent-space normal map. The project renders in gamma space with its own fixed sun, so colours are
 // linearised here and lit by GGX specular, Lambert diffuse and a sky/ground hemisphere for reflections.
 Properties { _MainTex ("Base colour",2D)="white" {} _Surface ("Occlusion Roughness Metallic",2D)="white" {} _BumpMap ("Normal",2D)="bump" {} }
 SubShader { Tags {"RenderType"="Opaque"}
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex,_Surface,_BumpMap;
 struct Data {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float3 n:TEXCOORD1;float4 t:TEXCOORD2;float3 view:TEXCOORD3;};
 Data vert(appdata_tan v){
     Data o;o.pos=UnityObjectToClipPos(v.vertex);o.uv=v.texcoord.xy;
     o.n=UnityObjectToWorldNormal(v.normal);
     o.t=float4(UnityObjectToWorldDir(v.tangent.xyz),v.tangent.w*unity_WorldTransformParams.w);
     o.view=WorldSpaceViewDir(v.vertex);return o;
 }
 float3 Sky(float3 d,float blur){
     float3 sky=float3(.62,.70,.78),ground=float3(.24,.21,.17);
     return lerp(ground,sky,smoothstep(-.35-blur*.6,.35+blur*.6,d.y));
 }
 fixed4 frag(Data i):SV_Target{
     float3 albedo=pow(tex2D(_MainTex,i.uv).rgb,2.2);
     float3 orm=tex2D(_Surface,i.uv).rgb;
     float3 tn=UnpackNormal(tex2D(_BumpMap,i.uv));
     float3 n0=normalize(i.n),t=normalize(i.t.xyz-n0*dot(i.t.xyz,n0)),b=cross(n0,t)*i.t.w;
     float3 n=normalize(tn.x*t+tn.y*b+tn.z*n0);
     float3 v=normalize(i.view),l=normalize(float3(-.55,1,-.45)),h=normalize(l+v);
     float rough=max(orm.g,.06),a=rough*rough,metal=orm.b,ao=orm.r;
     float nl=saturate(dot(n,l)),nv=max(dot(n,v),1e-3),nh=saturate(dot(n,h)),vh=saturate(dot(v,h));
     float3 f0=lerp(float3(.04,.04,.04),albedo,metal);
     float d=a*a/(UNITY_PI*pow(nh*nh*(a*a-1)+1,2));
     float k=(rough+1)*(rough+1)/8;
     float vis=1/((nl*(1-k)+k)*(nv*(1-k)+k)*4);
     float3 f=f0+(1-f0)*pow(1-vh,5);
     float3 sun=float3(1,.96,.9)*2.6;
     float3 fe=f0+(max(1-rough,f0)-f0)*pow(1-nv,5);
     float3 diffuse=albedo*(1-metal)*(1-fe);
     float3 c=(diffuse+UNITY_PI*d*vis*f)*sun*nl*.55;
     c+=(diffuse*Sky(n,1)*1.1+fe*Sky(reflect(-v,n),rough)*1.1)*ao;
     return float4(pow(saturate(c),1/2.2),1);
 }
 ENDCG
 }
 UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
 }
}
