Shader "Naval/LowPoly"
{
    // 로우폴리 환경 셰이더(2026-12-05, Docs/LOWPOLY_ENV_PLAN_2026-12-03.md 4-1 · C안 "면 단위 명암 + 팔레트").
    //   - 면 법선은 화면 미분으로 다시 구한다(FBX · 절차형 메시의 법선과 상관없이 면마다 평평한 명암).
    //   - 면마다 ±_FaceJitter 명암 흔들림(면 법선 · 물체 위치 해시 — 같은 면은 같은 값).
    //   - 정점 색 R = 바람 세기(밑동 0 → 끝 1). 전역 _NavalWind(xy = 바람 방향 · 세기, z = 시간 배율).
    //   - _NAVAL_TERRAIN: 높이 · 경사로 딱 끊기는 지형 띠(젖은 모래 / 모래 / 풀 / 풀2 / 절벽) + 노이즈로 경계 흔들기.
    //   - 발광: _EmissionColor × (_EmissionNight 이면 전역 _NavalNight, 아니면 1) — 등불은 밤에만, 플레어는 늘.
    //   - 가림 투명화(_Revealable = 1): 전역 _NavalReveal[8](xyz 위치, w 반경)을 카메라에서 본 광선 둘레에서 카메라 쪽 조각을 지운다.
    //     (2026-12-07) 4×4 망점은 화면에 도트 무늬로 보여 단면 컷으로 바꿨다 — 반경 안은 깨끗이 지우고 잘린 가장자리만 어둡게 테를 두른다.
    //   - (2026-12-07) 지형 모드는 정점 법선(부드러운 명암)을 쓰고 면 흔들림을 끈다 — 촘촘한 지형 메시(환초 · 모래톱 등)에서
    //     작은 면마다 명암 · 밝기가 달라 모자이크(도트)처럼 보였다. 띠 경계 · 절벽 판정도 같은 법선으로 매끈하게.
    Properties
    {
        _BaseColor ("Color", Color) = (0.7, 0.7, 0.7, 1)
        _FaceJitter ("Face brightness jitter", Range(0, 0.2)) = 0.05
        _WindAmount ("Wind sway (m at R = 1)", Range(0, 0.6)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        [Toggle] _EmissionNight ("Emission only at night", Float) = 0
        [Toggle] _Revealable ("Dither when covering units", Float) = 0
        [Toggle(_NAVAL_TERRAIN)] _Terrain ("Terrain bands", Float) = 0
        _WetColor ("Band wet sand", Color) = (0.80, 0.66, 0.45, 1)
        _SandColor ("Band sand", Color) = (0.95, 0.84, 0.60, 1)
        _GrassColor ("Band grass", Color) = (0.47, 0.70, 0.31, 1)
        _Grass2Color ("Band grass 2", Color) = (0.34, 0.58, 0.27, 1)
        _CliffColor ("Band cliff", Color) = (0.66, 0.58, 0.48, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _FaceJitter;
            half _WindAmount;
            half4 _EmissionColor;
            half _EmissionNight;
            half _Revealable;
            half4 _WetColor;
            half4 _SandColor;
            half4 _GrassColor;
            half4 _Grass2Color;
            half4 _CliffColor;
        CBUFFER_END

        float4 _NavalWind;          // xy 방향 · 세기, z 시간 배율
        half _NavalNight;           // 0 낮 ~ 1 밤
        float4 _NavalReveal[8];     // xyz 위치, w 반경(m)
        float _NavalRevealCount;   // SetGlobalFloat(정수 값)

        float3 WindOffset(float3 positionWS, half sway)
        {
            if (_WindAmount <= 0 || sway <= 0) return 0;
            float2 dir = _NavalWind.xy;
            float len = max(length(dir), 1e-3);
            float t = _Time.y * max(_NavalWind.z, 0.1);
            float phase = dot(positionWS.xz, float2(0.37, 0.29));
            float wave = sin(t * 1.7 + phase) * 0.65 + sin(t * 3.1 + phase * 1.9) * 0.35;
            float2 push = dir / len * (wave * 0.6 + 0.4);
            return float3(push.x, -0.15 * abs(wave), push.y) * (_WindAmount * sway * saturate(len / 2.5));
        }
        ENDHLSL

        Pass
        {
            Name "LowPolyForward"
            Tags { "LightMode" = "UniversalForward" }
            // 실루엣(V4): 맨 앞에 보이는 조각이 로우폴리 환경이면 128 비트를 세운다(바다가 덮으면 지운다)
            Stencil { Ref 128 WriteMask 128 Comp Always Pass Replace }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma shader_feature_local _NAVAL_TERRAIN

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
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
                Varyings o;
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                ws += WindOffset(ws, input.color.r);
                o.positionWS = ws;
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Hash31(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise2(float2 p)
            {
                float2 c = floor(p), t = frac(p);
                t = t * t * (3.0 - 2.0 * t);
                float a = Hash31(float3(c, 1)), b = Hash31(float3(c + float2(1, 0), 1));
                float d = Hash31(float3(c + float2(0, 1), 1)), e = Hash31(float3(c + float2(1, 1), 1));
                return lerp(lerp(a, b, t.x), lerp(d, e, t.x), t.y);
            }

            // 반환: 잘린 가장자리 테 세기(0 = 테 없음 ~ 1 = 잘린 선 바로 옆)
            half Reveal(float3 positionWS)
            {
                if (_Revealable < 0.5 || _NavalRevealCount <= 0) return 0;
                float3 cam = GetCameraPositionWS();
                float3 toFrag = positionWS - cam;
                float keep = 1;
                [loop] for (int i = 0; i < min((int)_NavalRevealCount, 8); i++)
                {
                    float4 r = _NavalReveal[i];
                    float3 toTarget = r.xyz - cam;
                    float dist = length(toTarget);
                    float3 dir = toTarget / max(dist, 1e-3);
                    float along = dot(toFrag, dir);
                    if (along <= 0 || along > dist - 0.4) continue;   // 대상보다 앞(카메라 쪽) 조각만
                    float side = length(toFrag - dir * along);
                    float edge = 1.5;
                    keep = min(keep, saturate((side - r.w) / edge));
                }
                if (keep >= 1) return 0;
                clip(keep - 0.5);                         // 가장자리 띠 가운데에서 딱 자른다(망점 없음)
                return saturate(1 - (keep - 0.5) / 0.22); // 잘린 선에서 약 0.33m 안쪽까지 어두운 테
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half rim = Reveal(input.positionWS);

            #if defined(_NAVAL_TERRAIN)
                // 지형: 정점 법선(부드러운 명암) — 촘촘한 메시에서 면마다 명암이 튀어 도트처럼 보이지 않게
                float3 n = normalize(input.normalWS);
            #else
                // 화면 미분 면 법선(정점 법선 쪽으로 방향만 맞춘다)
                float3 dx = ddx(input.positionWS), dy = ddy(input.positionWS);
                float3 n = normalize(cross(dy, dx));
                if (dot(n, input.normalWS) < 0) n = -n;
            #endif

                half3 albedo = _BaseColor.rgb;
            #if defined(_NAVAL_TERRAIN)
                float2 g = input.positionWS.xz;
                float wobble = Noise2(g * 0.21) - 0.5;
                float h = input.positionWS.y + 0.9 + wobble * 0.45;          // 수면(-0.9) 위 높이
                half3 band = h < 0.35 ? _WetColor.rgb : h < 1.2 ? _SandColor.rgb
                           : (Noise2(g * 0.09 + 7.3) > 0.5 ? _GrassColor.rgb : _Grass2Color.rgb);
                if (n.y < 0.62 + wobble * 0.08 && h > 0.2) band = _CliffColor.rgb;
                albedo = band;
            #endif

            #if !defined(_NAVAL_TERRAIN)
                float3 objectPos = GetObjectToWorldMatrix()._m03_m13_m23;
                float jitter = (Hash31(floor(n * 31.0) + floor(objectPos * 0.37) * 1.7) - 0.5) * 2.0 * _FaceJitter;
                albedo *= 1.0 + jitter;
            #endif
                albedo *= 1.0 - 0.45 * rim;   // 가림 투명화 단면 테

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lit = sun.color * saturate(dot(n, sun.direction)) * sun.shadowAttenuation;
                half3 ambient = max(SampleSH(n), half3(0.10, 0.10, 0.10));
            #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint li = 0u; li < count; ++li)
                {
                    Light l = GetAdditionalLight(li, input.positionWS);
                    lit += l.color * saturate(dot(n, l.direction)) * l.distanceAttenuation;
                }
            #endif
                half3 color = albedo * (ambient + lit);
                half glow = _EmissionNight > 0.5 ? _NavalNight : 1.0;
                color += _EmissionColor.rgb * glow;
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; };

            V ShadowVert(A input)
            {
                V o;
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                ws += WindOffset(ws, input.color.r);
                float3 nws = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - ws);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, lightDir));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                return o;
            }

            half4 ShadowFrag(V input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag

            struct A { float4 positionOS : POSITION; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; };

            V DepthVert(A input)
            {
                V o;
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                ws += WindOffset(ws, input.color.r);
                o.positionCS = TransformWorldToHClip(ws);
                return o;
            }

            half DepthFrag(V input) : SV_Target { return input.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };

            V DNVert(A input)
            {
                V o;
                float3 ws = TransformObjectToWorld(input.positionOS.xyz);
                ws += WindOffset(ws, input.color.r);
                o.positionCS = TransformWorldToHClip(ws);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 DNFrag(V input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
}
