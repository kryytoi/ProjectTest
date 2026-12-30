Shader "ProjectTest/Interior surfaces" {
Properties {
    _WearLevel ("Structural wear", Range(0,1)) = 0
    [NoScaleOffset] _Workshop ("Timber stone metal oxide", 2D) = "gray" {}
 }
SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
  Tags {"LightMode"="UniversalForward"}
  HLSLPROGRAM
  #pragma vertex vert
  #pragma fragment frag
  #pragma multi_compile_instancing
  #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
  #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
  CBUFFER_START(UnityPerMaterial)
   float _WearLevel;
  CBUFFER_END
  TEXTURE2D(_Workshop);
  SAMPLER(sampler_Workshop);
  struct Input {float3 pos:POSITION; float3 norm:NORMAL;float2 uv:TEXCOORD0;half4 col:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
  struct Out {float4 pos:SV_POSITION;float3 world:TEXCOORD0;half3 norm:TEXCOORD1;float2 uv:TEXCOORD2;half4 col:COLOR;};
  Out vert(Input i){
   UNITY_SETUP_INSTANCE_ID(i);
   Out o;o.world=TransformObjectToWorld(i.pos);o.pos=TransformWorldToHClip(o.world);
   o.norm=TransformObjectToWorldNormal(i.norm);o.uv=i.uv;o.col=i.col;
   #ifndef UNITY_COLORSPACE_GAMMA
   o.col.rgb=SRGBToLinear(o.col.rgb);
   #endif
   return o;
  }
  half4 frag(Out i):SV_Target{
   half3 n=normalize(i.norm);
   Light l=GetMainLight(TransformWorldToShadowCoord(i.world));
   half3 light=max(SampleSH(n),half3(.19,.19,.2))+l.color*saturate(dot(n,l.direction))*(.2+.8*l.shadowAttenuation);
   float2 u=i.uv;
   half4 tile=SAMPLE_TEXTURE2D(_Workshop,sampler_Workshop,u);
   bool timber=i.col.a<.25h, stone=i.col.a>.65h && i.col.a<.69h;
   bool metal=i.col.a>.89h && i.col.a<.96h;
   half weave=sin(u.x*294)*sin(u.y*275)*.087*saturate(1-52*length(fwidth(u)));
   half detail=timber?(tile.r-.49h)*1.57h:stone?(tile.g-.49h)*1.65h:metal?(tile.b-.43h)*1.72h:
                     i.col.a<.65h?weave+(tile.b-.5h)*.59h:(tile.b-.47h)*.93h;
   if(i.col.a>.69 && i.col.a<.85)light+=1.6;
   half3 V=GetWorldSpaceNormalizeViewDir(i.world);
   half spec=metal?.24h*(1-tile.a):.025h;
   half shine=pow(saturate(dot(n,SafeNormalize(l.direction+V))),28)*l.shadowAttenuation;
   half3 albedo=i.col.rgb*max(.27h,1+detail);
   if(metal)albedo=lerp(albedo,half3(.145h,.054h,.021h),tile.a*.43h);
   if(timber)albedo=lerp(albedo,albedo*half3(.90h,.94h,1.05h),.74h);
   half patina=saturate(_WearLevel*(.9h+.45h*sin(u.x*17+2*sin(u.y*31))));
   albedo=lerp(albedo,albedo*half3(.57h,.37h,.25h),patina);
   return half4(albedo*light+l.color*shine*spec,1);
  }
  ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
}
}
