using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// 해역 테마(2026-12-05, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 2장 · 4-1): 팔레트 칸 색 · 지형 띠 · 물 3색.
    /// 프로젝트 방식대로 코드 표(에셋 손작업 없음). 색은 시안 sRGB 그대로(Material.SetColor가 선형으로 바꾼다).
    /// 팔레트 칸 = FBX 재질 이름(`Docs/CODEX_MODEL_REQUESTS_LOWPOLY_ENV_2026-12-03.md` 0-3). 칸이 테마에 없으면 군도 값.
    /// 단계(9-3): 군도(M1) · 좁은 수로(D, 2026-12-06) · 개방해역(F) · 내해(E, 2026-12-07)를 켠다 — <see cref="Enabled"/>.
    /// 해역 밖(훈련 · 검사)은 군도 테마.
    /// </summary>
    public sealed class SeaTheme
    {
        public SeaKind Kind;
        /// <summary>지형 띠: 젖은 모래 · 모래 · 풀 · 풀2 · 절벽.</summary>
        public Color Wet, Sand, Grass, Grass2, Cliff;
        /// <summary>물(깊음 · 중간 · 얕음).</summary>
        public Color WaterDeep, WaterMid, WaterShallow;
        /// <summary>팔레트 칸 색(군도 기본에서 바뀌는 것만).</summary>
        public readonly Dictionary<string, Color> Slots = new();

        public Color Slot(string slot) => Slots.TryGetValue(slot, out var c) ? c : Base.TryGetValue(slot, out c) ? c : new Color(0.6f, 0.6f, 0.6f);

        /// <summary>단계별로 켜는 해역(M1 = 군도, D = 좁은 수로, 2026-12-07 F = 개방해역 · E = 내해 — 이제 전부).</summary>
        public static readonly HashSet<SeaKind> Enabled = new() { SeaKind.Archipelago, SeaKind.Strait, SeaKind.Open, SeaKind.InlandSea };

        /// <summary>검증용: 켜면 테마를 쓰지 않는다(예전 재질).</summary>
        public static bool Disabled;

        /// <summary>지금 해역의 테마(꺼져 있으면 null). 해역 밖이면 군도.</summary>
        public static SeaTheme Current
        {
            get
            {
                if (Disabled) return null;
                var kind = SeaRegion.Active ? SeaRegion.Current : SeaKind.Archipelago;
                return Enabled.Contains(kind) ? For(kind) : null;
            }
        }

        public static SeaTheme For(SeaKind kind) => kind switch
        {
            SeaKind.Strait => s_strait,
            SeaKind.Open => s_open,
            SeaKind.InlandSea => s_inland,
            _ => s_archipelago,
        };

        private static Color C(float r, float g, float b) => new(r, g, b, 1f);
        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        /// <summary>군도 팔레트(요청서 0-3 표의 비교 이미지 색) — 모든 테마의 기본.</summary>
        public static readonly Dictionary<string, Color> Base = new()
        {
            ["MAT_IslandSand"] = C(0.95f, 0.84f, 0.60f), ["MAT_IslandGrass"] = C(0.47f, 0.70f, 0.31f),
            ["MAT_IslandCliff"] = C(0.66f, 0.58f, 0.48f), ["MAT_IslandRock"] = C(0.55f, 0.53f, 0.50f),
            ["ENV_RockStrata"] = C(0.62f, 0.58f, 0.52f), ["ENV_WetRock"] = C(0.30f, 0.34f, 0.34f),
            ["MAT_IslandTree"] = C(0.22f, 0.56f, 0.30f), ["ENV_Moss"] = C(0.36f, 0.66f, 0.30f), ["ENV_PineHighlight"] = C(0.20f, 0.44f, 0.28f),
            ["ENV_Bark"] = C(0.42f, 0.30f, 0.20f), ["ENV_Wood"] = C(0.62f, 0.45f, 0.29f),
            ["ENV_Concrete"] = C(0.74f, 0.74f, 0.70f), ["Gunmetal"] = C(0.27f, 0.31f, 0.36f),
            ["MAT_IslandWhite"] = C(0.96f, 0.95f, 0.91f), ["MAT_IslandRust"] = C(0.66f, 0.36f, 0.20f),
            ["Radar Glass"] = C(0.20f, 0.34f, 0.44f), ["ENV_Lamp"] = C(1.0f, 0.80f, 0.35f),
            ["Emergency Red"] = C(0.84f, 0.20f, 0.14f), ["MAT_IslandRed"] = C(0.84f, 0.20f, 0.14f),
            ["Warning Yellow"] = C(0.97f, 0.76f, 0.20f),
            ["ENV_Roof"] = C(0.26f, 0.55f, 0.62f), ["ENV_Plaster"] = C(0.93f, 0.89f, 0.80f), ["ENV_Canvas"] = C(0.80f, 0.74f, 0.58f),
            ["ENV_Coral"] = C(0.98f, 0.70f, 0.62f), ["ENV_Seabed"] = C(0.85f, 0.80f, 0.62f), ["ENV_Kelp"] = C(0.42f, 0.62f, 0.36f),
            ["ENV_Asphalt"] = C(0.36f, 0.37f, 0.38f), ["ENV_PipeSteel"] = C(0.62f, 0.64f, 0.62f), ["ENV_Flare"] = C(1.0f, 0.62f, 0.20f),
            ["LIV_Field"] = Hex("#667347"), ["LIV_Emblem"] = Hex("#F2DBA8"), ["LIV_Trim"] = Hex("#576338"),
            // 예전 이름(기존 Codex 환경 모델)
            ["ENV_SandLight"] = C(0.97f, 0.89f, 0.70f), ["ENV_RustLight"] = C(0.74f, 0.47f, 0.30f),
            ["MAT_IslandSeal"] = C(0.36f, 0.33f, 0.31f), ["ENV_SealMuzzle"] = C(0.55f, 0.50f, 0.46f),
        };

        private static readonly SeaTheme s_archipelago = new()
        {
            Kind = SeaKind.Archipelago,
            Wet = C(0.80f, 0.66f, 0.45f), Sand = C(0.95f, 0.84f, 0.60f), Grass = C(0.47f, 0.70f, 0.31f), Grass2 = C(0.34f, 0.58f, 0.27f), Cliff = C(0.66f, 0.58f, 0.48f),
            WaterDeep = C(0.10f, 0.45f, 0.58f), WaterMid = C(0.16f, 0.60f, 0.66f), WaterShallow = C(0.38f, 0.82f, 0.76f),
        };

        private static readonly SeaTheme s_strait = new()
        {
            Kind = SeaKind.Strait,
            Wet = C(0.42f, 0.40f, 0.34f), Sand = C(0.66f, 0.62f, 0.52f), Grass = C(0.36f, 0.52f, 0.30f), Grass2 = C(0.27f, 0.42f, 0.26f), Cliff = C(0.50f, 0.50f, 0.48f),
            WaterDeep = C(0.12f, 0.30f, 0.34f), WaterMid = C(0.18f, 0.40f, 0.42f), WaterShallow = C(0.32f, 0.55f, 0.52f),
            // 시안 2번(`build_mockup.py` channel): 짙은 침엽수 잎 · 회색 층암. 지형 칸(모래 · 풀)은 지형 띠 재질이 쓴다
            Slots =
            {
                ["MAT_IslandTree"] = C(0.16f, 0.36f, 0.24f), ["ENV_Moss"] = C(0.22f, 0.44f, 0.28f), ["ENV_PineHighlight"] = C(0.22f, 0.44f, 0.28f),
                ["MAT_IslandCliff"] = C(0.50f, 0.50f, 0.48f), ["ENV_RockStrata"] = C(0.56f, 0.55f, 0.52f), ["MAT_IslandRock"] = C(0.45f, 0.46f, 0.47f),
                ["ENV_WetRock"] = C(0.24f, 0.27f, 0.27f), ["MAT_IslandSand"] = C(0.66f, 0.62f, 0.52f), ["MAT_IslandGrass"] = C(0.36f, 0.52f, 0.30f),
                ["LIV_Field"] = Hex("#383B38"), ["LIV_Trim"] = Hex("#292B2B"),   // 적 해역 깃발(H, 계획 4-6)
            },
        };

        private static readonly SeaTheme s_open = new()
        {
            Kind = SeaKind.Open,
            Wet = C(0.86f, 0.80f, 0.66f), Sand = C(0.99f, 0.95f, 0.82f), Grass = C(0.56f, 0.74f, 0.36f), Grass2 = C(0.45f, 0.66f, 0.32f), Cliff = C(0.80f, 0.74f, 0.62f),
            WaterDeep = C(0.05f, 0.28f, 0.55f), WaterMid = C(0.10f, 0.48f, 0.70f), WaterShallow = C(0.42f, 0.88f, 0.84f),
            Slots = { ["LIV_Field"] = Hex("#576375"), ["LIV_Trim"] = Hex("#475466") },
        };

        private static readonly SeaTheme s_inland = new()
        {
            Kind = SeaKind.InlandSea,
            Wet = C(0.34f, 0.32f, 0.30f), Sand = C(0.55f, 0.52f, 0.46f), Grass = C(0.42f, 0.45f, 0.30f), Grass2 = C(0.36f, 0.38f, 0.28f), Cliff = C(0.44f, 0.42f, 0.40f),
            WaterDeep = C(0.10f, 0.22f, 0.25f), WaterMid = C(0.15f, 0.30f, 0.31f), WaterShallow = C(0.26f, 0.40f, 0.38f),
            Slots = { ["LIV_Field"] = Hex("#6B6B66"), ["LIV_Trim"] = Hex("#804A2B") },
        };
    }
}
