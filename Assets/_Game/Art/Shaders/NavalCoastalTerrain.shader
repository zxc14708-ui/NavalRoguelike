Shader "Naval/Coastal Terrain"
{
    Properties
    {
        _SandColor ("Dry sand", Color) = (0.72, 0.64, 0.47, 1)
        _GrassColor ("Coastal grass", Color) = (0.22, 0.36, 0.17, 1)
        _WetColor ("Wet sand", Color) = (0.36, 0.32, 0.25, 1)
        _CliffColor ("Exposed rock", Color) = (0.42, 0.39, 0.34, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "CoastalSurface"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SandColor;
                half4 _GrassColor;
                half4 _WetColor;
                half4 _CliffColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half fog : TEXCOORD2;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fog = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            float Hash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 t = frac(p);
                t = t * t * (3.0 - 2.0 * t);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), t.x),
                            lerp(Hash(cell + float2(0, 1)), Hash(cell + float2(1, 1)), t.x), t.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = NormalizeNormalPerPixel(input.normalWS);
                float2 ground = input.positionWS.xz;
                float variation = Noise(ground * 0.37) - 0.5;
                float detail = Noise(ground * 1.6) - 0.5;
                float height = input.positionWS.y;
                half dry = smoothstep(-0.89, -0.39, height + variation * 0.16);
                half exposed = (1.0 - smoothstep(0.30, 0.66, normal.y)) * dry;
                half cover = smoothstep(0.24, 1.15, height + variation * 0.65 + detail * 0.18)
                             * smoothstep(0.40, 0.75, normal.y);
                half3 sand = lerp(_WetColor.rgb, _SandColor.rgb, dry);
                half3 albedo = lerp(lerp(sand, _CliffColor.rgb, exposed), _GrassColor.rgb, cover);
                albedo *= 1.0 + detail * 0.09 + variation * 0.07;

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 diffuse = sun.color * saturate(dot(normal, sun.direction)) * sun.shadowAttenuation;
                half3 light = max(SampleSH(normal), half3(0.10, 0.10, 0.10)) + diffuse;
                return half4(MixFog(albedo * light, input.fog), 1);
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
