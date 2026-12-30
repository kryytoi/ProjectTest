Shader "Coast/Understory" {
 Properties {
  _BaseMap ("Field", 2D) = "white" {}
  _GrassFade ("Grass Fade Distance", Float) = 56.0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
  Pass {
   Tags { "LightMode"="UniversalForward" }
   Cull Off
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #pragma multi_compile_instancing
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   CBUFFER_START(UnityPerMaterial)
    float _GrassFade;
   CBUFFER_END

   struct Input {
    float4 p : POSITION;
    float2 uv : TEXCOORD0;
    half4 tint : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };

   struct Out {
    float4 clipPos : SV_POSITION;
    float2 uv : TEXCOORD0;
    half4 tint : TEXCOORD1;
    float3 pos : TEXCOORD2;
    half2 fogTip : TEXCOORD3;
   };

   float2 ComputeWind(float3 w, half tip, half leaf) {
    float gust = 0.65 + 0.35 * sin(dot(w.xz, float2(0.075, 0.055)) - _Time.y * 0.65);
    float broad = sin(dot(w.xz, float2(0.19, 0.13)) + _Time.y * 1.45) * 0.048 * gust;
    float medium = sin(dot(w.xz, float2(0.64, 0.41)) + _Time.y * 2.15) * 0.026;
    float flutter = sin(w.x * 1.95 + w.z * 1.45 - _Time.y * 3.7) * 0.012;
    float amp = lerp(1.0, 0.55, leaf) * tip * tip;
    return float2(broad + medium + flutter, (broad * 0.45 - medium * 0.35 + flutter * 0.6)) * amp;
   }

   Out vert(Input i) {
    UNITY_SETUP_INSTANCE_ID(i);
    Out o;
    float3 w = TransformObjectToWorld(i.p.xyz);
    half leaf = step(0.49h, (half)i.uv.y);
    half tip = saturate((half)i.uv.y * 2.0h - leaf);
    float d = distance(w, _WorldSpaceCameraPos);
    w.xz += ComputeWind(w, tip, leaf);

    float fadeEnd = max(24.0, _GrassFade);
    float fadeStart = fadeEnd * 0.60;
    o.pos = w;
    o.clipPos = TransformWorldToHClip(w);
    o.uv = i.uv;
    o.tint = i.tint;
    o.tint.a = lerp(1.0h - (half)smoothstep(fadeStart, fadeEnd, d), 1.0h, leaf);
    o.fogTip = half2(ComputeFogFactor(o.clipPos.z), tip);
    return o;
   }

   half4 frag(Out i) : SV_Target {
    half4 s = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
    clip(s.a * i.tint.a - 0.33h);

    Light sun = GetMainLight(TransformWorldToShadowCoord(i.pos));
    half3 viewDir = normalize((half3)(_WorldSpaceCameraPos - i.pos));
    half tip = i.fogTip.y;
    half rootAO = lerp(0.51h, 1.11h, smoothstep(0.01h, 0.79h, tip));

    half directFactor = saturate(sun.direction.y * 0.85h + 0.25h) * sun.shadowAttenuation;
    half forward = saturate(dot(viewDir, -sun.direction));
    half backLight = forward * forward * forward * sun.shadowAttenuation;
    half3 translucency = sun.color * half3(1.12h, 1.24h, 0.62h) * (backLight * (0.20h + 0.32h * tip));

    half3 albedo = s.rgb * i.tint.rgb * lerp(half3(1.13h, 0.93h, 0.78h), half3(1.01h, 1.05h, 0.98h), tip);
    half3 ambient = SampleSH(half3(0.0h, 1.0h, 0.0h)) * rootAO;
    half3 col = albedo * (ambient + sun.color * directFactor * rootAO + translucency);
    col=lerp(col,dot(col,half3(.2126h,.7152h,.0722h)).xxx,.24h)*half3(.95h,.92h,.88h);
    return half4(MixFog(col, i.fogTip.x), 1.0h);
   }
   ENDHLSL
  }
  Pass {
   Tags { "LightMode"="ShadowCaster" }
   Cull Off
   ZWrite On
   ColorMask 0
   HLSLPROGRAM
   #pragma vertex castVert
   #pragma fragment castFrag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   struct CastInput {
    float4 p : POSITION;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };
   struct CastOutput {
    float4 clipPos : SV_POSITION;
    float2 uv : TEXCOORD0;
   };

   CastOutput castVert(CastInput i) {
    UNITY_SETUP_INSTANCE_ID(i);
    CastOutput o;
    o.clipPos = TransformObjectToHClip(i.p.xyz);
    o.uv = i.uv;
    return o;
   }

   half4 castFrag(CastOutput i) : SV_Target {
    clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - 0.44h);
    return 0;
   }
   ENDHLSL
  }
 }
}
