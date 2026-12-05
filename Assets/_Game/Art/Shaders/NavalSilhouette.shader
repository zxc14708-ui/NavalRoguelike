Shader "Naval/Silhouette"
{
    // 가려진 유닛 실루엣(2026-12-05, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 3장 V4). UnitSilhouette 패스가 렌더러마다 두 번 그린다.
    //   0 Mark: 유닛이 보이는 조각에 64 비트(그 자리에는 실루엣을 안 그림).
    //   1 Fill: 깊이 뒤(가려진 곳) + 맨 앞이 로우폴리 환경(128 비트, 바다가 앞이면 지워짐) + 64 비트 없음 → 단색. 그린 자리는 64를 세워 겹쳐 진해지지 않게.
    Properties
    {
        _SilColor ("Silhouette", Color) = (1, 1, 1, 0.6)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _SilColor;
        CBUFFER_END
        struct A { float4 positionOS : POSITION; };
        struct V { float4 positionCS : SV_POSITION; };
        V Vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); return o; }
        ENDHLSL

        Pass
        {
            Name "Mark"
            ZTest LEqual
            ZWrite Off
            ColorMask 0
            Cull Back
            Offset -1, -1
            Stencil { Ref 64 WriteMask 64 Comp Always Pass Replace }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "Fill"
            ZTest Greater
            ZWrite Off
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            Stencil { Ref 128 ReadMask 192 WriteMask 64 Comp Equal Pass Invert }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(V i) : SV_Target { return _SilColor; }
            ENDHLSL
        }
    }
}
