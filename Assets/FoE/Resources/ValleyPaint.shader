Shader "FoE/ValleyPaint" {
 SubShader {
 Tags { "RenderType"="Opaque" }
 Pass {
 Cull Off
 CGPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "UnityCG.cginc"
 struct app { float4 vertex:POSITION; float4 color:COLOR; };
 struct varyingData { float4 vertex:SV_POSITION; float4 color:COLOR; };
 varyingData vert(app v){
   varyingData o; o.vertex=UnityObjectToClipPos(v.vertex); o.color=v.color;
   #ifndef UNITY_COLORSPACE_GAMMA
     o.color.rgb=GammaToLinearSpace(o.color.rgb);
   #endif
   return o;
 }
 fixed4 frag(varyingData v):SV_Target {return v.color;}
 ENDCG
 }
 }
}
