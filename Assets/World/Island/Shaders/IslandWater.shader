Shader "Project Test/Island Water"
{
    Properties
    {
        _DeepColor ("Deep water", Color) = (0.035,0.17,0.22,1)
        _ShallowColor ("Shallow water", Color) = (0.10,0.34,0.33,1)
        _WaveScale ("Ripples", Float) = 0.4
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                float _WaveScale;
            CBUFFER_END
            struct Attributes { float4 positionOS:POSITION; half4 color:COLOR; };
            struct Varyings { float4 positionCS:SV_POSITION; float3 positionWS:TEXCOORD0; half depth:TEXCOORD1; half fog:TEXCOORD2; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p=TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS=TransformWorldToHClip(p); o.positionWS=p; o.depth=v.color.r;
                o.fog=ComputeFogFactor(o.positionCS.z); return o;
            }
            half4 frag(Varyings i):SV_Target
            {
                float2 p=i.positionWS.xz*_WaveScale;
                float a=p.x*1.35+p.y*0.47+_Time.y*0.72;
                float b=p.y*1.79-p.x*0.37-_Time.y*0.54;
                half3 normal=normalize(half3(cos(a)*0.025,1,cos(b)*0.027));
                half3 view=GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light sun=GetMainLight();
                half fresnel=pow(1-saturate(dot(normal,view)),4);
                half glint=pow(saturate(dot(normal,normalize(sun.direction+view))),160)*sqrt(saturate(1-view.y));
                half ripple=(sin(a)+sin(b))*0.0008;
                half3 col=lerp(_ShallowColor.rgb,_DeepColor.rgb,saturate(i.depth));
                col=lerp(col,half3(0.48,0.66,0.73),fresnel*0.65)+ripple+glint*sun.color*0.65;
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
    }
}
