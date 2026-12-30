Shader "ProjectTest/Wildlife"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "Hide"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct V {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 n:TEXCOORD1;
                half3 tint:COLOR;
                half fog:TEXCOORD2;
            };
            V vert(float3 p:POSITION,float3 normal:NORMAL,half4 tint:COLOR)
            {
                V o;
                o.world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(normal);
                o.tint=tint.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                o.tint=SRGBToLinear(o.tint);
                #endif
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                half3 n=normalize(i.n);
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half rim=pow(1-saturate(dot(view,n)),3);
                half lit=saturate(dot(n,sun.direction)*.8+.2)*sun.shadowAttenuation;
                half3 indirect=max(half3(.12,.105,.10),SampleSH(n));
                half3 shade=i.tint*(indirect+sun.color*lit*.84);
                shade+=sun.color*rim*(.028+.04*lit);
                return half4(MixFog(shade,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
