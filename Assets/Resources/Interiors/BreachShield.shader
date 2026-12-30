Shader "ProjectTest/Recovery membrane" {
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
  Pass {
   ZWrite Off
   Blend SrcAlpha OneMinusSrcAlpha
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Varying {float4 pos:SV_POSITION; half3 view:TEXCOORD0;half3 normal:TEXCOORD1;float3 local:TEXCOORD2;};
   Varying vert(float3 p:POSITION,float3 n:NORMAL){
     Varying o;
     o.pos=TransformObjectToHClip(p);
     o.view=GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(p));
     o.normal=TransformObjectToWorldNormal(n);
     o.local=p;
     return o;
   }
   half4 frag(Varying i):SV_Target {
     half rim=pow(1-saturate(dot(normalize(i.view),normalize(i.normal))),2.6);
     float y=frac(i.local.y-_Time.y*.46);
     half sweep=1-smoothstep(.002,.058,abs(y-.5));
     half grid=1-smoothstep(.015,.083,abs(frac(i.local.y*26)-.5));
     return half4(lerp(half3(.018,.47,.16),half3(.4,1,.71),rim+.32*sweep),
       saturate(.052+.81*rim+.034*grid+sweep*.208));
   }
   ENDHLSL
  }
 }
}
