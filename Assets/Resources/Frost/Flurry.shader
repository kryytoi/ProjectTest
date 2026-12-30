Shader "ProjectTest/Flurry" {
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct App {float3 p:POSITION; half2 uv:TEXCOORD0; half4 c:COLOR;};
            struct Pix {float4 p:SV_POSITION; half2 uv:TEXCOORD0; half4 c:COLOR;};
            Pix Vert(App v) { Pix f; f.p=TransformObjectToHClip(v.p);f.uv=2*v.uv-1;f.c=v.c;return f; }
            half4 Frag(Pix f):SV_Target {
                half a = 1-smoothstep(.04h,1.0h,dot(f.uv,f.uv));
                return half4(f.c.rgb, a*f.c.a);
            }
            ENDHLSL
        }
    }
}
