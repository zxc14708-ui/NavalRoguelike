Shader "Naval/MarkerOverlay"
{
    // 위험 표식 선(2026-12-07): 정점 색 그대로, 조명 · 그림자 · 안개 없음. 함선 구조물에 가려도 끊기지 않게 두 번 그린다.
    //   1 Hidden: 깊이 뒤(구조물에 가려진 곳) — _HiddenAlpha 배로 옅게.
    //   2 Visible: 보이는 곳 — 그대로.
    // LineRenderer(SeekerMarker 등)가 쓴다. Resources/Markers/MAT_MarkerOverlay가 빌드에 넣는다.
    Properties
    {
        _HiddenAlpha ("Alpha behind geometry", Range(0, 1)) = 0.55
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent+50" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half _HiddenAlpha;
        CBUFFER_END
        struct A { float4 positionOS : POSITION; half4 color : COLOR; };
        struct V { float4 positionCS : SV_POSITION; half4 color : COLOR; };
        V Vert(A i) { V o; o.positionCS = TransformObjectToHClip(i.positionOS.xyz); o.color = i.color; return o; }
        ENDHLSL

        Pass
        {
            Name "Hidden"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZTest Greater
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(V i) : SV_Target { return half4(i.color.rgb, i.color.a * _HiddenAlpha); }
            ENDHLSL
        }

        Pass
        {
            Name "Visible"
            Tags { "LightMode" = "UniversalForward" }
            ZTest LEqual
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            half4 Frag(V i) : SV_Target { return i.color; }
            ENDHLSL
        }
    }
}
