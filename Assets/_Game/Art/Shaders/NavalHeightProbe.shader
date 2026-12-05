Shader "Hidden/Naval/HeightProbe"
{
    // 배 높이 지도(2026-12-05, View/ShipHeightProbe): 배 자기 좌표로 위에서 내려다본 칸마다 가장 높은 표면.
    // R = 높이(배 y), G = 그 칸의 z, B = x(행 · 열 방향 확인용). 깊이 대신 Max 섞기 — API별 깊이 방향과 무관.
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZTest Always
            ZWrite Off
            Cull Off
            BlendOp Max
            Blend One One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4x4 _ProbeW2L;
            float4 _ProbeRect;   // xy = 배 좌표 최소 x · z, zw = 2 / 크기
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; float3 local : TEXCOORD0; };
            V Vert(A i)
            {
                V o;
                float3 w = TransformObjectToWorld(i.positionOS.xyz);
                float3 l = mul(_ProbeW2L, float4(w, 1)).xyz;
                o.local = l;
                o.positionCS = float4((l.x - _ProbeRect.x) * _ProbeRect.z - 1, (l.z - _ProbeRect.y) * _ProbeRect.w - 1, 0.5, 1);
                return o;
            }
            half4 Frag(V i) : SV_Target { return half4(i.local.y, i.local.z, i.local.x, 1); }
            ENDHLSL
        }
    }
}
