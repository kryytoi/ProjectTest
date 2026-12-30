Shader "ProjectTest/Trail wear"
{
    Properties
    {
        _KnitMap ("Winter knit", 2D) = "white" {}
        [MainTexture] _BaseMap ("Weave, hide and grain", 2D) = "gray" {}
        [MainColor] _BaseColor ("Dye", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "UniversalMaterialType"="Lit" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
        CBUFFER_END
        TEXTURE2D(_KnitMap); SAMPLER(sampler_KnitMap);
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local_fragment _ _WINTER
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            struct Input
            {
                float4 positionOS : POSITION;
                half3 normalOS : NORMAL;
                half4 tangentOS : TANGENT;
                half4 tint : COLOR;
                float2 uv : TEXCOORD0;
                half2 finish : TEXCOORD1;
                float2 knit : TEXCOORD2;
            };
            struct Output
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                float4 uvFinish : TEXCOORD3;
                half4 fogLight : TEXCOORD4;
                float2 knit : TEXCOORD5;
                half3 tint : COLOR;
            };
            Output Vert(Input v)
            {
                Output o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
                o.knit=v.knit;
                o.uvFinish = float4(v.uv, v.finish);
                o.tint = v.tint.rgb * lerp(half3(1,1,1), _BaseColor.rgb, v.tint.a);
                o.fogLight = half4(ComputeFogFactor(p.positionCS.z), VertexLighting(p.positionWS, o.normalWS));
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                half4 grain = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uvFinish.xy);
                half gloss = abs(i.uvFinish.w);
                half textured = 1 - step(.5h, gloss);
                half pattern = i.uvFinish.w < 0 ? grain.g : grain.r;
                half relief = (pattern - .5h) * textured;
                half3 b = cross(i.normalWS, i.tangentWS.xyz) * i.tangentWS.w;
                half2 slope = (grain.ba - .5h) * (.45h * textured);
                InputData light = (InputData)0;
                light.positionWS = i.positionWS;
                light.positionCS = i.positionCS;
                light.normalWS = NormalizeNormalPerPixel(i.normalWS + i.tangentWS.xyz * slope.x + b * slope.y);
                light.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    light.shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    light.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                light.fogCoord = i.fogLight.x;
                light.vertexLighting = i.fogLight.yzw;
                light.bakedGI = SampleSH(light.normalWS);
                light.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                light.shadowMask = half4(1,1,1,1);
                SurfaceData material = (SurfaceData)0;
                material.albedo = i.tint * (1 + 1.45h * relief);
                #if defined(_WINTER)
                material.albedo *= SAMPLE_TEXTURE2D(_KnitMap,sampler_KnitMap,i.knit).rgb;
                #endif
                material.smoothness = saturate(gloss + relief * .34h);
                material.metallic = i.uvFinish.z;
                material.occlusion = 1;
                material.alpha = 1;
                material.normalTS = half3(0,0,1);
                // A faint sky reflection keeps the curved smoked lenses readable in shadow.
                half sky = saturate(reflect(-light.viewDirectionWS,light.normalWS).y * 3 + .34h);
                material.emission = half3(.035h,.064h,.09h) * sky * step(.9h,gloss);
                half4 result = UniversalFragmentPBR(light,material);
                return half4(MixFog(result.rgb, light.fogCoord),1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitDepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
}
