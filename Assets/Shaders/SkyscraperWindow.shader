Shader "Parkour/Skyscraper Windows"
{
    Properties
    {
        _WallColor ("Wall Color", Color) = (0.09, 0.14, 0.19, 1.0)
        _WindowLitColor ("Window Lit Color", Color) = (1.0, 0.84, 0.55, 1.0)
        _WindowCoolColor ("Window Cool Color", Color) = (0.35, 0.78, 0.88, 1.0)
        _GridScale ("Window Grid Scale", Vector) = (6.0, 14.0, 0, 0)
        _LitThreshold ("Lit Window Density", Range(0, 1)) = 0.38
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _WallColor;
                half4 _WindowLitColor;
                half4 _WindowCoolColor;
                float4 _GridScale;
                float _LitThreshold;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(234.34, 435.345));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 n = normalize(input.normalWS);
                Light mainLight = GetMainLight();
                float ndl = saturate(dot(n, mainLight.direction));
                half3 ambient = half3(0.32, 0.42, 0.52);
                half3 baseCol = _WallColor.rgb * (ambient + mainLight.color * ndl * 0.75);

                // Side facades only (ignore flat rooftops pointing mostly upward)
                float sideMask = 1.0 - smoothstep(0.6, 0.85, abs(n.y));
                float2 wallCoord = abs(n.x) > abs(n.z) ? input.positionWS.zy : input.positionWS.xy;
                float2 scaled = wallCoord * float2(_GridScale.x * 0.08, _GridScale.y * 0.08);
                float2 cell = floor(scaled);
                float2 cellUV = frac(scaled);

                float windowMask = step(0.18, cellUV.x) * step(cellUV.x, 0.82) *
                                   step(0.24, cellUV.y) * step(cellUV.y, 0.78) * sideMask;
                float rng = Hash21(cell);
                float lit = step(1.0 - _LitThreshold, rng);
                float coolPick = step(0.68, Hash21(cell + 17.3));

                half3 winCol = lerp(_WindowLitColor.rgb, _WindowCoolColor.rgb, coolPick) * (0.65 + 0.35 * rng);
                half3 finalCol = lerp(baseCol, winCol, windowMask * lit);
                finalCol = MixFog(finalCol, input.fogFactor);
                return half4(finalCol, 1.0);
            }
            ENDHLSL
        }
    }
}
