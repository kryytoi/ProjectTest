Shader "ProjectTest/PressureGlass"
{
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V {float4 p:SV_POSITION; float3 wp:TEXCOORD0; half3 n:TEXCOORD1; half fog:TEXCOORD2;};
            V vert(float3 p:POSITION,float3 n:NORMAL)
            {
                V v;
                v.wp=TransformObjectToWorld(p);
                v.n=TransformObjectToWorldNormal(n);
                v.p=TransformWorldToHClip(v.wp);
                v.fog=ComputeFogFactor(v.p.z);
                return v;
            }
            half4 frag(V i):SV_Target
            {
                half3 dir=GetWorldSpaceNormalizeViewDir(i.wp);
                half grazing=pow(1-saturate(dot(dir,i.n)),3);
                half sky=pow(saturate(reflect(-dir,i.n).y),3);
                half3 color=lerp(half3(.021,.22,.28),half3(.39,.75,.9),sky);
                return half4(MixFog(color,i.fog),.14+.43*grazing);
            }
            ENDHLSL
        }
    }
}
