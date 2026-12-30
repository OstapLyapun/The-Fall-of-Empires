Shader "FoE/Grove" {
 Properties { _MainTex ("Atlas",2D)="white" {} }
 SubShader { Tags {"Queue"="AlphaTest" "RenderType"="TransparentCutout"} Cull Off
 Pass {
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 sampler2D _MainTex;
 struct Outp {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float tint:TEXCOORD1;};
 Outp vert(appdata_full v){Outp o;
 float3 p=v.vertex.xyz;
 float2 off=v.texcoord1.xy;
 float3 across=UNITY_MATRIX_V[0].xyz;
 float3 tall=UNITY_MATRIX_V[1].xyz;
 float wave=sin(p.x*2.31+p.z+_Time.y*1.4)*.012*off.y;
 p+=(off.x+wave)*across+tall*off.y;
 o.pos=UnityObjectToClipPos(float4(p,1));o.uv=v.texcoord.xy;o.tint=v.color.r;return o;}
 fixed4 frag(Outp i):SV_Target{fixed4 c=tex2D(_MainTex,i.uv);clip(c.a-.45);return fixed4(c.rgb*(i.tint+.17),1);}
 ENDCG
 }
 }
}
