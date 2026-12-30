Shader "Coast/Field surface" {
 Properties {
  _BaseMap ("Coast biome", 2D) = "white" {}
  _Leaf ("Sod", 2D) = "white" {}
  _NormalGL ("Surface relief", 2D) = "bump" {}
  _Habitat ("Regional exposure", 2D) = "gray" {}
  _Earth ("Bare ground", 2D) = "white" {}
  _SurfaceMode ("Surface Mode", Float) = 0
  _TintColor ("Tint Color", Color) = (1, 1, 1, 1)
 }
 SubShader {
  Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
  Pass {
   Tags { "LightMode"="UniversalForward" }
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile_fog
   #pragma multi_compile_instancing
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

   TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
   TEXTURE2D(_Leaf); SAMPLER(sampler_Leaf);
   TEXTURE2D(_NormalGL); SAMPLER(sampler_NormalGL);
   TEXTURE2D(_Habitat); SAMPLER(sampler_Habitat);
   TEXTURE2D(_Earth); SAMPLER(sampler_Earth);

   CBUFFER_START(UnityPerMaterial)
    half _SurfaceMode;
    half4 _TintColor;
   CBUFFER_END

   struct Attributes {
    float4 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    half3 normalOS : NORMAL;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };

   struct Varyings {
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    float2 uv : TEXCOORD1;
    half3 normalWS : TEXCOORD2;
    half fogFactor : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
   };

   Varyings vert(Attributes i) {
    UNITY_SETUP_INSTANCE_ID(i);
    Varyings o;
    UNITY_TRANSFER_INSTANCE_ID(i, o);
    o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
    o.positionCS = TransformWorldToHClip(o.positionWS);
    o.normalWS = TransformObjectToWorldNormal(i.normalOS);
    o.uv = i.uv;
    o.fogFactor = ComputeFogFactor(o.positionCS.z);
    return o;
   }

   half4 frag(Varyings i) : SV_Target {
    UNITY_SETUP_INSTANCE_ID(i);
    half3 geomN = normalize(i.normalWS);
    half3 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _TintColor.rgb;

    float2 xz = i.positionWS.xz;
    float dist = distance(i.positionWS, _WorldSpaceCameraPos);
    half nearFade = 1.0h - smoothstep(45.0h, 175.0h, (half)dist);
    half microFade = 1.0h - smoothstep(8.0h, 38.0h, (half)dist);

    // Two packed samples replace five layers of four-corner procedural noise.
    // The alpha channel holds grit. Keep all coordinates full precision across the island.
    half4 canopy = SAMPLE_TEXTURE2D(_Habitat, sampler_Habitat, xz * 0.0095);
    float2 diagonal = float2(xz.x + xz.y, xz.y - xz.x);
    half4 pore = SAMPLE_TEXTURE2D(_Habitat, sampler_Habitat, diagonal * 0.063);
    half macroA = saturate((canopy.r - 0.5h) * 1.65h + 0.5h);
    half macroB = saturate((pore.r - 0.5h) * 1.43h + 0.5h);
    half microGrain = saturate((pore.a - pore.r * 0.43h - 0.285h) * 1.72h + 0.5h);
    half pebbleNoise = saturate((pore.g + pore.b - 1.0h) * 0.96h + 0.5h);
    half macro = macroA * 0.62h + macroB * 0.38h;

    // World-space rotated UVs so stretched mesh UVs never blur or smear the ground.
    float2 uvNear = xz * 0.28 + (canopy.rg - 0.5h) * 0.035h;
    float2 uvFar = float2(xz.x * 0.105 + xz.y * 0.078, xz.y * 0.105 - xz.x * 0.078);
    float2 uvMicro = float2(xz.x * 1.18 - xz.y * 0.42, xz.y * 1.18 + xz.x * 0.42);

    half3 earthNear = SAMPLE_TEXTURE2D(_Earth, sampler_Earth, uvNear).rgb;
    half3 earthFar = SAMPLE_TEXTURE2D(_Earth, sampler_Earth, uvFar * 1.2).rgb;
    half3 earthTex = lerp(earthNear, earthFar, 0.35h + (1.0h - macroA) * 0.25h);
    earthTex *= 1.0h + (microGrain - 0.5h) * (0.25h * microFade);

    half slope = 1.0h - saturate(geomN.y);
    half steepSoil = smoothstep(0.14h, 0.36h, slope);

    half3 detailAlbedo;
    half grassMask = 0.0h;
    half normStrength;
    half specMul;
    half specPow;

    if (_SurfaceMode < 0.5h) {
     // Mode 0: Meadow / Field surface — crisp multi-scale soil, humus, pebbles & turf micro-detail
     half3 leafNear = SAMPLE_TEXTURE2D(_Leaf, sampler_Leaf, uvNear * 1.15).rgb;
     half3 leafFar = SAMPLE_TEXTURE2D(_Leaf, sampler_Leaf, uvFar).rgb;
     half3 leafTex = lerp(leafNear, leafFar, 0.30h + macroA * 0.24h);
     leafTex *= 1.0h + (microGrain - 0.5h) * (0.32h * microFade);

     half fineClump = saturate((canopy.a - canopy.r * 0.52h - 0.24h) * 1.48h + 0.5h);
     half biomeGrass = smoothstep(0.004h, 0.040h, baseCol.g - max(baseCol.r, baseCol.b));
     grassMask = saturate(biomeGrass * (1.0h - steepSoil * 0.88h) + (macroB - 0.5h) * 0.18h + (fineClump - 0.5h) * 0.12h * microFade);

     half3 turfTint = lerp(half3(0.80h, 0.88h, 0.74h), half3(1.06h, 1.02h, 0.88h), macro);
     half3 turfDetail = lerp(0.74h, 1.24h, fineClump * 0.55h + microGrain * 0.45h);
     half3 turfBase = lerp(baseCol * (0.35h + leafTex * 1.32h),
                         leafTex * half3(0.42h, 0.72h, 0.47h), 0.56h);
     half3 turf = turfBase * turfTint * lerp(1.0h, turfDetail, 0.65h * microFade);

     half soilPebbles = smoothstep(0.60h, 0.88h, pebbleNoise) * microFade;
     half3 soilTint = lerp(half3(0.76h, 0.73h, 0.68h), half3(1.08h, 1.04h, 0.96h), macro);
     half3 soilDetail = lerp(0.72h, 1.22h, microGrain * 0.60h + fineClump * 0.40h);
     half3 soilBase = lerp(baseCol * (0.29h + earthTex * 1.78h),
                         earthTex * half3(0.82h, 0.92h, 0.84h), 0.63h);
     half3 soil = soilBase * soilTint * lerp(1.0h, soilDetail, 0.75h * microFade);
     soil = lerp(soil, soil * 1.22h + half3(0.035h, 0.032h, 0.028h), soilPebbles * 0.50h);
     soil = lerp(soil, soil * half3(0.90h, 0.90h, 0.92h), steepSoil * 0.65h);

     // Exposed areas grade into moss rather than following the biome texture alone.
     grassMask *= 0.56h + 0.44h * smoothstep(0.22h, 0.64h, macro + (fineClump - 0.5h) * 0.38h);
     detailAlbedo = lerp(soil, turf, grassMask) * (0.84h + 0.31h * macro);
     normStrength = lerp(0.96h, 0.68h, grassMask) * nearFade;
     specMul = lerp(0.072h, 0.036h, grassMask);
     specPow = lerp(20.0h, 12.0h, grassMask);
    } else if (_SurfaceMode < 1.5h) {
     // Mode 1: Dirt / Chalk village lane (replaces stretched FBX road UVs with crisp world-space compacted earth + gravel)
     half3 roadTone = lerp(half3(0.46h, 0.42h, 0.36h), baseCol, 0.35h);
     half pebbles = smoothstep(0.62h, 0.88h, pebbleNoise) * microFade;
     half dustPatch = smoothstep(0.32h, 0.75h, macro);
     half3 compacted = roadTone * (0.51h + earthTex * 1.68h);
     compacted *= lerp(half3(0.84h, 0.82h, 0.78h), half3(1.08h, 1.05h, 0.99h), dustPatch);
     compacted = lerp(compacted, compacted * 1.18h + half3(0.05h, 0.048h, 0.042h), pebbles * 0.55h);
     compacted *= lerp(0.90h, 1.08h, microGrain * microFade + 0.5h * (1.0h - microFade));
     detailAlbedo = compacted;
     normStrength = 0.88h * nearFade;
     specMul = 0.075h;
     specPow = 22.0h;
    } else if (_SurfaceMode < 2.5h) {
     // Mode 2: Crushed gravel / Track ballast / Mineral earth
     half3 gravelTone = lerp(half3(0.42h, 0.40h, 0.37h), baseCol, 0.42h);
     half pebbles = smoothstep(0.50h, 0.85h, pebbleNoise) * microFade;
     half grit = lerp(0.82h, 1.16h, microGrain);
     half3 gravel = gravelTone * (0.58h + earthTex * 0.88h) * grit;
     gravel = lerp(gravel, gravel * 1.24h + half3(0.04h, 0.04h, 0.038h), pebbles * 0.65h);
     detailAlbedo = gravel * lerp(0.88h, 1.06h, macro);
     normStrength = 0.95h * nearFade;
     specMul = 0.085h;
     specPow = 24.0h;
    } else {
     // Mode 3: Weathered tarmac / Hardtop pad
     half3 asphaltTone = lerp(half3(0.24h, 0.25h, 0.26h), baseCol, 0.45h);
     half aggregate = lerp(0.88h, 1.12h, pebbleNoise * microFade + 0.5h * (1.0h - microFade));
     half dust = smoothstep(0.52h, 0.85h, macroB);
     half3 tarmac = asphaltTone * (0.76h + earthTex * 0.48h) * aggregate;
     tarmac = lerp(tarmac, tarmac + half3(0.05h, 0.046h, 0.038h), dust * 0.45h);
     detailAlbedo = tarmac;
     normStrength = 0.55h * nearFade;
     specMul = 0.11h;
     specPow = 30.0h;
    }

    half3 farAlbedo = lerp(detailAlbedo, baseCol * lerp(0.90h, 1.08h, macroA), _SurfaceMode < 0.5h ? 1.0h : 0.35h);
    half3 albedo = lerp(farAlbedo, detailAlbedo, nearFade);

    // Dual-scale world-space normal mapping (coarse + micro pebble relief).
    half3 tsNear = SAMPLE_TEXTURE2D(_NormalGL, sampler_NormalGL, uvNear).rgb * 2.0h - 1.0h;
    half3 tsMicro = SAMPLE_TEXTURE2D(_NormalGL, sampler_NormalGL, uvMicro).rgb * 2.0h - 1.0h;
    half3 tsN = normalize(tsNear + tsMicro * (0.40h * microFade));
    half3 upRef = abs(geomN.z) < 0.99h ? half3(0.0h, 0.0h, 1.0h) : half3(1.0h, 0.0h, 0.0h);
    half3 tangentWS = normalize(cross(geomN, upRef));
    half3 bitangentWS = cross(geomN, tangentWS);
    half3 n = normalize(geomN + (tangentWS * tsN.x + bitangentWS * (-tsN.y)) * normStrength);

    // PBR-like mobile lighting: main sun + soft shadows + trilight SH + micro-AO + subtle roughness.
    Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
    half3 viewDir = normalize((half3)(_WorldSpaceCameraPos - i.positionWS));
    half ndotlRaw = dot(n, sun.direction);
    half ndotlSoil = saturate(ndotlRaw);
    half ndotlGrass = saturate((ndotlRaw + 0.14h) / 1.14h);
    half ndotl = lerp(ndotlSoil, ndotlGrass, grassMask);

    half lum = dot(detailAlbedo, half3(0.299h, 0.587h, 0.114h));
    half microAO = lerp(0.76h, 1.0h, saturate(lum * 1.65h));
    half3 ambient = SampleSH(n) * microAO;

    half3 halfVec = normalize(sun.direction + viewDir);
    half ndoth = saturate(dot(n, halfVec));
    half spec = pow(ndoth, specPow) * specMul * ndotlSoil;
    half fresnel = pow(1.0h - saturate(dot(n, viewDir)), 4.0h) * 0.042h * (1.0h - steepSoil);

    half shadow = sun.shadowAttenuation;
    half3 direct = sun.color * (albedo * ndotl + spec) * shadow;
    half3 col = albedo * ambient + direct + sun.color * albedo * fresnel * (0.35h + 0.65h * shadow);

    col=lerp(col,dot(col,half3(.2126h,.7152h,.0722h)).xxx,.24h)*half3(.95h,.92h,.88h);
    return half4(MixFog(col, i.fogFactor), 1.0h);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
  UsePass "Universal Render Pipeline/Lit/DepthOnly"
 }
}
