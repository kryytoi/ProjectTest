Shader "ProjectTest/Frost" {
SubShader {
Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
Pass {
HLSLPROGRAM
#pragma vertex Vert
#pragma fragment Frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
struct V {float4 p:POSITION;half3 n:NORMAL;half4 c:COLOR;};
struct F {float4 p:SV_POSITION;half3 n:TEXCOORD0;half4 c:COLOR;float3 w:TEXCOORD1;};
F Vert(V v){F f; f.w=TransformObjectToWorld(v.p.xyz);f.p=TransformWorldToHClip(f.w);f.n=TransformObjectToWorldNormal(v.n);f.c=v.c;return f;}
half4 Frag(F f):SV_Target{
 Light l=GetMainLight(); half3 n=normalize(f.n);half3 eye=GetWorldSpaceNormalizeViewDir(f.w);
 half3 albedo=f.c.rgb;
 #ifndef UNITY_COLORSPACE_GAMMA
 albedo*=albedo;
 #endif
 half glow=step(.85h,f.c.r)*step(.5h,f.c.g)*(1-step(.48h,f.c.b));
 return half4(albedo*(.26h+SampleSH(n)+.64h*l.color*saturate(dot(n,l.direction))+glow*.48h)+.28h*pow(saturate(dot(n,normalize(l.direction+eye))),24),1);
}
ENDHLSL
}
}
}