Shader "Parkour/Portal Energy"
{
    Properties
    {
        _PrimaryColor ("Primary Color", Color) = (0.18, 1.0, 0.78, 1.0)
        _SecondaryColor ("Secondary Color", Color) = (0.05, 0.35, 0.65, 1.0)
        _Speed ("Flow Speed", Float) = 1.6
        _SwirlStrength ("Swirl Strength", Float) = 2.8
        _Intensity ("Emission Intensity", Float) = 1.8
        _ActiveAmount ("Active Amount", Range(0, 1)) = 0.25
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _PrimaryColor;
                half4 _SecondaryColor;
                float _Speed;
                float _SwirlStrength;
                float _Intensity;
                float _ActiveAmount;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half fogFactor : TEXCOORD1;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 centered = input.uv * 2.0 - 1.0;
                float dist = length(centered);
                float angle = atan2(centered.y, centered.x);

                float t = _Time.y * _Speed;
                float swirl = angle + dist * _SwirlStrength - t;
                float2 flowUV = float2(cos(swirl), sin(swirl)) * dist * 2.5 + float2(t * 0.3, -t * 0.2);

                float n1 = ValueNoise(flowUV * 2.2);
                float n2 = ValueNoise(flowUV * 4.7 - float2(t * 0.6, t * 0.4));
                float energy = smoothstep(0.25, 0.85, n1 * 0.65 + n2 * 0.35);

                float ring = smoothstep(0.95, 0.72, dist) * smoothstep(0.0, 0.55, dist);
                float pulse = 0.82 + 0.18 * sin(t * 2.4 - dist * 6.0);

                float edgeMask = saturate(1.0 - max(abs(centered.x), abs(centered.y)));
                edgeMask = smoothstep(0.0, 0.18, edgeMask);

                half3 color = lerp(_SecondaryColor.rgb, _PrimaryColor.rgb, energy);
                color *= (_Intensity * pulse * (0.35 + 0.65 * _ActiveAmount));
                color = MixFog(color, input.fogFactor);

                half alpha = saturate((energy * 0.65 + ring * 0.35) * edgeMask * (0.28 + 0.55 * _ActiveAmount));
                clip(alpha - 0.01h);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
}
