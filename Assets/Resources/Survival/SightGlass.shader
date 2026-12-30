Shader "ProjectTest/SightGlass"
{
    Properties
    {
        _BaseMap("Weapon finish",2D)="white"{}
        _Cross("Magnified reticle",Float)=1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _Cross;
            CBUFFER_END
            struct V {float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half3 n:TEXCOORD1; float4 screen:TEXCOORD2; float3 local:TEXCOORD3;};
            V vert(float3 p:POSITION,float3 normal:NORMAL,float2 uv:TEXCOORD0)
            {
                V o;
                o.pos=TransformObjectToHClip(p);
                o.screen=ComputeScreenPos(o.pos);
                o.local=p;
                o.uv=uv;
                o.n=normal;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                // Open the optical path through the otherwise solid FBX lenses.
                // Keep the actual steel eyepiece and engrave the reticle on its cap.
                float2 d=abs(i.screen.xy/i.screen.w-.5);
                d.x*=abs(UNITY_MATRIX_P._m11/UNITY_MATRIX_P._m00);
                float r=length(d);
                float pixel=1/_ScaledScreenParams.y;
                if(_Cross<-.5)
                {
                    float x=abs(i.local.x);
                    if(i.local.y>.118 && i.local.z<.025 && i.local.z>-.025)
                    {
                        if(x<.006)discard;
                        if(length(float2(x-.0095,i.local.y-.130))<.0016)return half4(.92,.89,.73,1);
                    }
                    if(i.local.z>.1 && i.local.y>.124)
                    {
                        if(x>.003)discard;
                        if(i.local.y>.129)return half4(.96,.24,.07,1);
                    }
                }
                else if(r<.403)
                {
                    if(r<max(.0035,1.35*pixel))return half4(1,.055,.018,1);
                    float thickness=max(.7*pixel,r>.27?.004:.001);
                    if(_Cross>.5 && r>.012 && min(d.x,d.y)<thickness)return half4(.009,.012,.012,1);
                    discard;
                }
                half3 steel=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                half shade=.32h+.36h*saturate(i.n.y-i.n.x*.5h);
                half rim=_Cross<-.5 ? 0 : saturate(1-abs(r-.41)*108);
                return half4(steel*shade+half3(.012,.018,.021)*rim,1);
            }
            ENDHLSL
        }
    }
}
