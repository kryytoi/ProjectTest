Shader "ProjectTest/Hoarfrost"
{
 Properties{[NoScaleOffset]_Surface("Crystal grain",2D)="gray"{}}
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass
  {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
   TEXTURE2D(_Surface); SAMPLER(sampler_Surface);
   struct V{float3 p:POSITION;half3 n:NORMAL;half4 c:COLOR;};
   struct F{float4 p:SV_POSITION;half3 base:TEXCOORD0;float3 uv:TEXCOORD1;};
   F vert(V i){
    F o;o.p=TransformObjectToHClip(i.p);
    float3 l=float3(.742,.33,-.3)-i.p;
    half light=rcp(1+dot(l,l)*5)*(.5+.5*saturate(dot(i.n,SafeNormalize(l))));
    half sky=saturate(dot(i.n,normalize(half3(-.6,.59,.56))));
    half3 a=lerp(half3(.127,.184,.259),half3(.51,.617,.729),sky)*(.46+.54*i.c.r);
    a+=light*half3(.85,.51,.21);
    half fade=smoothstep(3,24,i.p.z);
    o.base=lerp(a,half3(.107,.162,.237),fade*.81);
    o.uv=i.p;
    return o;
   }
   half4 frag(F i):SV_Target{
    half3 grit=SAMPLE_TEXTURE2D(_Surface,sampler_Surface,(i.uv.xz+i.uv.y*.43)*.84).rga;
    half3 c=i.base*(.87+.13*grit.x+.1*grit.z+.03*grit.y);
    c+=smoothstep(.88h,.994h,grit.z)*.061h;
    #if !defined(UNITY_COLORSPACE_GAMMA)
    c=SRGBToLinear(c);
    #endif
    return half4(c,1);
   }
   ENDHLSL
  }
 }
}