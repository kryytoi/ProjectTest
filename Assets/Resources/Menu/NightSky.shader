Shader "Project Test/Moonlit sky"
{
    Properties { _MoonDirection ("Moon direction", Vector) = (0,0.13,1,0) }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _MoonDirection;
            CBUFFER_END

            struct Varyings { float4 positionCS : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings vert(float4 position : POSITION)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(position.xyz);
                o.ray = position.xyz;
                return o;
            }

            float hash(float2 p)
            {
                float3 v = frac(p.xyx * float3(.1031, .11369, .13787));
                v += dot(v, v.yzx + 19.19);
                return frac((v.x + v.y) * v.z);
            }

            half noise(float2 p)
            {
                float2 i = floor(p), t = frac(p);
                t = t*t*(3-2*t);
                return lerp(lerp(hash(i), hash(i + float2(1,0)), t.x),
                            lerp(hash(i + float2(0,1)), hash(i+1), t.x), t.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 ray = normalize(i.ray);
                float3 moon = normalize(_MoonDirection.xyz);
                float2 uv = float2(dot(ray.xz, float2(moon.z, -moon.x)), ray.y);
                half horizon = exp2(-max(0.0, ray.y)*13);
                half3 sky = lerp(half3(.003,.009,.029), half3(.025,.062,.118), horizon);
                float2 cell = uv * 93;
                float2 star = frac(cell) - .5;
                float seed = hash(floor(cell));
                star -= (frac(seed * float2(93,173)) - .5)*.68;
                float pixel = max(.035, fwidth(cell.y));
                half glint = saturate(1.0 - length(star) / (pixel + .045)) * saturate((seed-.979)*48);
                sky += half3(.69,.81,1) * glint * (1-horizon);

                float2 wind = uv * float2(6,24) + float2(_Time.y*.009,7.2);
                half cloud = noise(wind)*.59h + noise(wind*2.35)*.28h + noise(wind*5.25)*.13h;
                half veil = smoothstep(.38h,.79h,cloud) * (1-horizon);
                float r = length(ray - moon);
                half halo = .17h*exp2(-r*r*128) + .55h*exp2(-r*63);
                sky = lerp(sky, half3(.036,.067,.119), veil*.8h);
                sky += half3(.47,.73,1) * halo * (.77h + cloud*.53h);
                float edge = max(.0004, fwidth(r)*.65);
                half disc = 1-smoothstep(.021-edge,.021+edge,r);
                half maria = .68h + .5h*noise(uv*145);
                sky = lerp(sky, half3(1.10,1.25,1.42)*maria*(1-veil*.53h), disc);
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
