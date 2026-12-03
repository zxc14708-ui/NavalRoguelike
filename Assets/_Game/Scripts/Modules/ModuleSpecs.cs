using Game.Combat;

namespace Game.Modules
{
    /// <summary>
    /// 무장 블록 Lv3 특화 갈래(2026-12-03 사용자 결정 — `Docs/BLOCK_SPEC_SHIP_CLASS_PLAN_2026-12-03.md` 1장 B안).
    /// 저장(RunSave)에 이름으로 남으므로 이름을 바꾸지 말 것. 값은 끝에만 덧붙인다.
    /// </summary>
    public enum ModuleSpec
    {
        None = 0,
        AutocannonAP = 1,    // 기관포 · 철갑탄
        AutocannonPD = 2,    // 기관포 · 근접 방어
        Gun76Rapid = 3,      // 76mm · 고속 연사
        Gun76Precision = 4,  // 76mm · 정밀 유도탄
        NobongAA = 5,        // 40mm · 대공 탄막
        NobongHE = 6,        // 40mm · 고폭 대수상
        VlsHeavy = 7,        // VLS · 대함 중탄두
        VlsCluster = 8,      // VLS · 분산 자탄
    }

    /// <summary>갈래 하나의 이름 · 설명 · 수치. 수치 배율은 기본값 대비(강화 단계 배율 위에 곱한다).</summary>
    public sealed class ModuleSpecInfo
    {
        public ModuleSpec Spec;
        public ModuleType Weapon;
        public string Name;
        /// <summary>역할 띠 색(카드 · 현황판 · 임시 외형): 노랑 = 수상 화력, 파랑 = 방공 · 요격, 흰색 = 대형 표적 · 정밀.</summary>
        public string ColorHex;
        public UnityEngine.Color Color;
        /// <summary>잘하는 적 · 하는 일(한 줄).</summary>
        public string Strength;
        /// <summary>약해지는 점(한 줄).</summary>
        public string Weakness;

        public float Damage = 1f, Range = 1f, Reload = 1f, Magazine = 1f, AmmoReload = 1f;

        // 표적 분류별 효율 배율(무장 데이터의 TargetEfficiency 위에 곱한다)
        public float SmallSurface = 1f, BigSurface = 1f, Submarine = 1f, Air = 1f, Missile = 1f;

        // 동작
        /// <summary>꿰뚫는 표적 수(기관포 철갑탄) · 꿰뚫은 뒤 피해 비율.</summary>
        public int Pierce; public float PierceDamage = 0.7f;
        /// <summary>날아오는 미사일 · 드론을 먼저 겨눈다.</summary>
        public bool MissileFirst;
        /// <summary>근접신관 반경 배율(40mm) · 미사일에도 공중 폭발.</summary>
        public float ProximityRadius = 1f; public bool ProximityMissiles;
        /// <summary>파편 반경 배율(76mm).</summary>
        public float Splash = 1f;
        /// <summary>항공기를 먼저 겨누지 않는다(40mm 고폭).</summary>
        public bool SurfaceFirst;
        /// <summary>열린 약점(금색 창 · 부위)을 어느 방향에서든 겨누고, 그곳이 열려 있으면 피해 ×값(76mm 정밀).</summary>
        public float WeakPointDamage = 1f;
        /// <summary>VLS 표적 규칙: 1 = 대형 · 보스만, 2 = 가치 상관없이, 0 = 원래대로.</summary>
        public int VlsRule;
        /// <summary>자탄 수 · 자탄 하나의 피해 비율(VLS 분산 자탄).</summary>
        public int Submunitions; public float SubmunitionDamage = 0.4f;
    }

    /// <summary>
    /// 갈래 데이터 표와 계산. 최종 수치 순서는 ModuleUpgrades.Compute — 기본값 → 강화 단계 → **특화** → 성장 카드 → 함급 → 정비창.
    /// </summary>
    public static class ModuleSpecs
    {
        public const string Yellow = "#f0c64a", Blue = "#5fa8f0", White = "#e8eef2";

        private static readonly ModuleSpecInfo[] s_all =
        {
            new() { Spec = ModuleSpec.AutocannonAP, Weapon = ModuleType.Autocannon, Name = "철갑탄", ColorHex = Yellow,
                    Strength = "한 발 피해 ×1.4 · 고속정 · 자폭 보트를 꿰뚫어 뒤의 한 척까지", Weakness = "조금 느리게 쏨 · 항공기 피해 ×0.6",
                    Damage = 1.4f, Reload = 1.15f, Air = 0.6f, Pierce = 1, PierceDamage = 0.7f },
            new() { Spec = ModuleSpec.AutocannonPD, Weapon = ModuleType.Autocannon, Name = "근접 방어", ColorHex = Blue,
                    Strength = "날아오는 미사일 · 드론을 먼저 쏴서 떨어뜨림", Weakness = "사거리 ×0.8 · 수상 피해 ×0.75",
                    Range = 0.8f, SmallSurface = 0.75f, BigSurface = 0.75f, Submarine = 0.75f, MissileFirst = true },
            new() { Spec = ModuleSpec.Gun76Rapid, Weapon = ModuleType.NavalGun, Name = "고속 연사", ColorHex = Yellow,
                    Strength = "발사 간격 ×0.65 · 장탄 +50% — 쉬지 않고 쏨", Weakness = "파편 반경 ×0.8",
                    Reload = 0.65f, Magazine = 1.5f, Splash = 0.8f },
            new() { Spec = ModuleSpec.Gun76Precision, Weapon = ModuleType.NavalGun, Name = "정밀 유도탄", ColorHex = White,
                    Strength = "사거리 ×1.3 · 보스의 열린 약점을 어느 쪽에서든 겨눔, 그곳 피해 ×1.5", Weakness = "발사 간격 ×1.2",
                    Range = 1.3f, Reload = 1.2f, WeakPointDamage = 1.5f },
            new() { Spec = ModuleSpec.NobongAA, Weapon = ModuleType.Nobong, Name = "대공 탄막", ColorHex = Blue,
                    Strength = "근접신관 반경 ×1.5 · 미사일도 겨눠 공중 폭발로 요격", Weakness = "수상 피해 ×0.7",
                    ProximityRadius = 1.5f, ProximityMissiles = true, MissileFirst = true, Missile = 2.5f,
                    SmallSurface = 0.7f, BigSurface = 0.7f, Submarine = 0.7f },
            new() { Spec = ModuleSpec.NobongHE, Weapon = ModuleType.Nobong, Name = "고폭 대수상", ColorHex = Yellow,
                    Strength = "소형 수상함 피해 ×1.4 · 사거리 ×1.15", Weakness = "항공기를 먼저 겨누지 않음",
                    Range = 1.15f, SmallSurface = 1.4f, SurfaceFirst = true },
            new() { Spec = ModuleSpec.VlsHeavy, Weapon = ModuleType.Vls, Name = "대함 중탄두", ColorHex = White,
                    Strength = "피해 ×1.6 · 대형함 · 보스만 노림", Weakness = "재보급 시간 ×1.25 · 소형 표적 피해 ×0.5",
                    Damage = 1.6f, AmmoReload = 1.25f, SmallSurface = 0.5f, VlsRule = 1 },
            new() { Spec = ModuleSpec.VlsCluster, Weapon = ModuleType.Vls, Name = "분산 자탄", ColorHex = Yellow,
                    Strength = "자탄 3발로 갈라져 근처 적 셋을 침(각 40%) · 고속정에도 쏨", Weakness = "한 척에만 맞으면 피해 ×0.8",
                    SmallSurface = 3f, VlsRule = 2, Submunitions = 3, SubmunitionDamage = 0.4f },
        };

        static ModuleSpecs()
        {
            foreach (var s in s_all) UnityEngine.ColorUtility.TryParseHtmlString(s.ColorHex, out s.Color);
        }

        public static System.Collections.Generic.IReadOnlyList<ModuleSpecInfo> All => s_all;

        public static ModuleSpecInfo Get(ModuleSpec spec)
        {
            if (spec == ModuleSpec.None) return null;
            foreach (var s in s_all) if (s.Spec == spec) return s;
            return null;
        }

        /// <summary>이 무장의 두 갈래(없으면 false). 현대 무장 4종만.</summary>
        public static bool TryGetPair(ModuleType weapon, out ModuleSpecInfo a, out ModuleSpecInfo b)
        {
            a = b = null;
            foreach (var s in s_all)
            {
                if (s.Weapon != weapon) continue;
                if (a == null) a = s; else { b = s; break; }
            }
            return a != null && b != null;
        }

        public static bool HasSpecs(ModuleDefinition def) => def != null && TryGetPair(def.Type, out _, out _);

        /// <summary>이 블록을 다음에 강화하면 특화를 고르는 단계인가(Lv2 → Lv3).</summary>
        public static bool NextUpgradeChoosesSpec(ModuleInstance m)
            => m != null && m.Spec == ModuleSpec.None && HasSpecs(m.Definition) && m.CanUpgrade && m.UpgradeLevel + 1 == m.MaxUpgradeLevel;

        /// <summary>갈래가 이 무장 것인가(저장 · 검증).</summary>
        public static bool Fits(ModuleSpec spec, ModuleDefinition def) => Get(spec) is { } s && def != null && s.Weapon == def.Type;

        /// <summary>수치 배율(강화 단계 다음, 성장 카드 전).</summary>
        public static void Apply(ModuleSpec spec, ref ModuleStats s)
        {
            var info = Get(spec);
            if (info == null) return;
            s.Damage *= info.Damage;
            s.Range *= info.Range;
            s.ReloadTime *= info.Reload;
            s.AmmoReloadTime *= info.AmmoReload;
            s.MagazineCapacity = ModuleUpgrades.ScaleCapacity(s.MagazineCapacity, info.Magazine, s.AmmoPerShot);
        }

        /// <summary>표적 분류별 효율 배율(ModuleRuntime.EfficiencyAgainst가 곱한다).</summary>
        public static float Efficiency(ModuleSpec spec, ITargetable target)
        {
            var info = Get(spec);
            if (info == null || target == null) return 1f;
            return TargetInfo.Category(target) switch
            {
                TargetCategory.SmallSurface => info.SmallSurface,
                TargetCategory.MediumSurface or TargetCategory.LargeSurface or TargetCategory.Boss => info.BigSurface,
                TargetCategory.Submarine => info.Submarine,
                TargetCategory.Drone or TargetCategory.Air => info.Air,
                TargetCategory.Missile => info.Missile,
                _ => 1f,
            };
        }

        /// <summary>"기관포 · 철갑탄"(갈래 없으면 블록 이름).</summary>
        public static string DisplayName(ModuleInstance m)
        {
            if (m?.Definition == null) return "";
            var info = Get(m.Spec);
            return info != null ? $"{m.Definition.DisplayName} · {info.Name}" : m.Definition.DisplayName;
        }

        /// <summary>색 입힌 갈래 이름(없으면 빈 문자열).</summary>
        public static string Tag(ModuleSpec spec)
            => Get(spec) is { } s ? $"<color={s.ColorHex}>{s.Name}</color>" : "";
    }
}
