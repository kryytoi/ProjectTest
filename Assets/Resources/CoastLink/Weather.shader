Shader "ProjectTest/Coastal salvage" {
 Properties {
  [NoScaleOffset]_Wear("Oxide / drip / timber / grain",2D)="gray"{}
 }
 SubShader {
  Tags {"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Pass {
   Tags {"LightMode"="UniversalForward"}
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_instancing
   #pragma multi_compile_fog
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURE2D(_Wear); SAMPLER(sampler_Wear);
   struct Attributes {float3 p:POSITION;half3 n:NORMAL;float2 uv:TEXCOORD0;half4 color:COLOR;UNITY_VERTEX_INPUT_INSTANCE_ID};
   struct Pixel {
    float4 p:SV_POSITION;
    float3 world:TEXCOORD0;
    half3 n:TEXCOORD1;
    float2 uv:TEXCOORD2;
    half4 color:COLOR;
    half4 ambient:TEXCOORD3;
   };
   Pixel vert(Attributes v) {
    UNITY_SETUP_INSTANCE_ID(v);
    Pixel o;
    o.world=TransformObjectToWorld(v.p);
    o.p=TransformWorldToHClip(o.world);
    o.n=TransformObjectToWorldNormal(v.n);
    o.uv=v.uv*.63+unity_ObjectToWorld._m03_m23*.117;
    o.color=v.color;
    #if !defined(UNITY_COLORSPACE_GAMMA)
    o.color.rgb=SRGBToLinear(o.color.rgb);
    #endif
    o.ambient=half4(SampleSHVertex(o.n),ComputeFogFactor(o.p.z));
    return o;
   }
   half4 frag(Pixel i):SV_Target {
    half3 N=NormalizeNormalPerPixel(i.n);
    half4 wear=SAMPLE_TEXTURE2D(_Wear,sampler_Wear,i.uv);
    half kind=i.color.a;
    half timber=1-step(.25,kind);
    half paint=step(.25,kind)-step(.46,kind);
    half oxide=step(.46,kind)-step(.58,kind);
    half window=step(.58,kind)-step(.72,kind);
    half metal=step(.72,kind)-step(.94,kind);
    half decay=smoothstep(.57,.74,wear.r*.72+wear.g*.28)*(paint+metal*.56);
    half3 stain=half3(.215,.081,.037)*(.67+.53*wear.a);
    #if defined(UNITY_COLORSPACE_GAMMA)
    stain=half3(.49,.29,.2)*(.72+.5*wear.a);
    #endif
    half3 albedo=lerp(i.color.rgb,stain,decay);
    half grain=1+(wear.a-.5)*.24+(wear.g-.5)*.4+(wear.r-.5)*(.57+oxide*.44);
    albedo*=lerp(grain,.58+wear.b*.73+wear.r*.12,timber);
    Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
    half3 V=GetWorldSpaceNormalizeViewDir(i.world);
    half3 H=SafeNormalize(sun.direction+V);
    half spec=pow(saturate(dot(N,H)),26)*(.027+.27*metal+.35*window)*(1-decay);
    half3 ambient=max(SampleSHPixel(i.ambient.rgb,N),half3(.13,.14,.15));
    half3 reflected=half3(.17,.24,.31)*(.52+.48*reflect(-V,N).y);
    half grazing=1-saturate(dot(N,V));
    half3 rgb=albedo*(ambient+sun.color*saturate(dot(N,sun.direction))*sun.shadowAttenuation);
    rgb+=sun.color*sun.shadowAttenuation*spec+window*reflected*(.26+grazing*grazing);
    return half4(MixFog(rgb,i.ambient.w),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 }
}