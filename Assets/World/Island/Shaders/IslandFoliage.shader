Shader "Project Test/Island Foliage"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (0.45,0.58,0.25,1)
        _WindStrength ("Wind", Float) = 0.12
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                float _WindStrength;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half3 normalWS:TEXCOORD1; half4 color:COLOR; half fog:TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                float phase = p.x*0.13 + p.z*0.17 + _Time.y*1.7;
                p.xz += float2(sin(phase),cos(phase*0.73))*_WindStrength*v.color.a;
                o.positionCS=TransformWorldToHClip(p); o.positionWS=p;
                o.normalWS=TransformObjectToWorldNormal(v.normalOS);
                o.color=v.color; o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                Light light=GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl=abs(dot(normalize(i.normalWS),light.direction));
                half3 albedo=i.color.rgb*_BaseColor.rgb;
                half3 col=albedo*(SampleSH(half3(0,1,0))*0.9 + light.color*(0.25+0.75*ndl)*lerp(0.48,1.0,light.shadowAttenuation));
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
    }
}
