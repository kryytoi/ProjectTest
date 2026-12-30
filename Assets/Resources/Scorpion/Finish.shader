Shader "ProjectTest/Scorpion"
{
    Properties { _BaseMap ("Weave",2D)="gray"{} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "ForwardLit"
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
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            struct V {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 n:TEXCOORD1;
                float2 uv:TEXCOORD2;
                half4 dye:COLOR;
                half fog:TEXCOORD3;
            };
            V vert(float3 p:POSITION,float3 normal:NORMAL,float2 uv:TEXCOORD0,half4 tint:COLOR)
            {
                V o;
                o.world=TransformObjectToWorld(p);
                o.pos=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(normal);
                o.dye=tint;
                o.uv=uv;
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                half kind=round(i.dye.a*255);
                half3 base=i.dye.rgb;
                #ifndef UNITY_COLORSPACE_GAMMA
                base=SRGBToLinear(base);
                #endif
                half3 view=GetWorldSpaceNormalizeViewDir(i.world);
                half4 g=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv);
                half metal=kind==2 || kind==5;
                half fabric=kind<1;
                half3 n=normalize(i.n+half3(g.b-.5,g.a-.5,0)*lerp(.035,.25,fabric));
                Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
                half nl=saturate(dot(n,sun.direction));
                half side=saturate(dot(n,half3(-.64,.68,.34)));
                half rim=pow(1-saturate(dot(view,n)),3);
                half gloss=lerp(13,52,metal);
                half spec=pow(saturate(dot(n,SafeNormalize(view+sun.direction))),gloss);
                half3 diffuse=half3(.24,.25,.32)+SampleSH(n)*.45+side*.74+sun.color*(nl*sun.shadowAttenuation*.83);
                half noise=lerp(g.g,g.r,fabric)-.5;
                half3 rgb=base*diffuse*(1+noise*lerp(.43,1.05,fabric));
                rgb+=half3(.57,.64,.75)*(metal*.17+.018)*spec*sun.shadowAttenuation;
                half bounce=pow(saturate(dot(n,SafeNormalize(view+half3(-.64,.68,.34)))),gloss);
                rgb+=half3(.73,.77,1)*bounce*(metal*.062+.006);
                rgb+=half3(.45,.33,.72)*rim*(.047+.14*metal)*(.4+.6*side);
                if(kind==3)rgb=base*1.65;
                if(kind==5)rgb+=base*(.48+.34*sin(3.5*_Time.y+i.world.y*24+noise*9));
                return half4(MixFog(rgb,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
