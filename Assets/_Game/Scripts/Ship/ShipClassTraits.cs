using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using Game.Data;
using Game.Modules;

namespace Game.Ship
{
    /// <summary>
    /// 함급 고정 특성(2026-12-03 사용자 결정 — `Docs/BLOCK_SPEC_SHIP_CLASS_PLAN_2026-12-03.md` 2장).
    ///
    /// ① 고정 배율(S01): 시작 함정 에셋(<see cref="StartingShipConcept"/>)의 설계 배율을 <see cref="Strength"/>(절반) 강도로 적용한다.
    ///    선체 최대 · 받는 피해 · 최고 속력 · 선회 · 실탄 무장(피해 · 사거리 · 연사) · 미사일 무장(피해 · 사거리 · 장전) · 헬기(피해 · 출격 간격).
    ///    함교 패시브와 달리 **함교가 부서져도 그대로**다. 출항 확정(<see cref="ShipInitializer.TrySelect"/>) 때 정하고, 씬이 새로 열리면 1로 돌아간다.
    ///    WWII 함정은 이미 함종 실제 수치(HullProfile)를 쓰므로 배율 없음.
    /// ② 주력 · 비주력 무장(S02): 금지하지 않고 설치 카드가 나올 확률만 바꾼다(<see cref="CardWeight"/>). 대잠 보장 · 훈련 강제 카드는 그대로.
    ///
    /// 적용 자리: 선체 = ShipController.ApplyHull, 받는 피해 = DamageResolver, 속력 · 선회 = ShipController.BaseMaxSpeed · BaseTurnRate,
    /// 무장 · 헬기 출격 간격 = ModuleUpgrades.Compute(<see cref="ApplyToModule"/>), 헬기 피해 = HelicopterDeckModule.DamageScale.
    /// </summary>
    public static class ShipClassTraits
    {
        /// <summary>설계 배율에서 1을 뺀 만큼의 이 비율만 넣는다(사용자 결정: 절반).</summary>
        public const float Strength = 0.5f;

        /// <summary>카드 가중치: 주력 무장 · 비주력 무장.</summary>
        public const float MainWeaponWeight = 1.6f, OffWeaponWeight = 0.35f;

        public static bool Active { get; private set; }
        public static StartShipKind Kind { get; private set; }
        public static string Title { get; private set; } = "";

        public static float Hull { get; private set; } = 1f;
        /// <summary>받는 피해 배율(설계 방어 배율의 역수).</summary>
        public static float IncomingDamage { get; private set; } = 1f;
        public static float Speed { get; private set; } = 1f;
        public static float Turn { get; private set; } = 1f;
        public static float GunDamage { get; private set; } = 1f;
        public static float GunRange { get; private set; } = 1f;
        /// <summary>실탄 발사 횟수/초 배율(발사 간격은 이 값으로 나눈다).</summary>
        public static float GunFireRate { get; private set; } = 1f;
        public static float MissileDamage { get; private set; } = 1f;
        public static float MissileRange { get; private set; } = 1f;
        /// <summary>미사일 장전 시간 배율(1보다 크면 느려짐).</summary>
        public static float MissileReload { get; private set; } = 1f;
        public static float HeliDamage { get; private set; } = 1f;
        public static float HeliCooldown { get; private set; } = 1f;

        /// <summary>바뀌면(출항 확정 · 초기화) 알린다 — 블록 수치를 다시 계산해야 한다.</summary>
        public static event System.Action Changed;

        private static float Half(float design) => 1f + (Mathf.Max(0.01f, design) - 1f) * Strength;

        /// <summary>고른 함정의 특성을 정한다. null · WWII 함정(HullProfile 있음)이면 배율 없음.</summary>
        public static void Set(StartingShipConcept concept)
        {
            Clear(false);
            if (concept != null)
            {
                Kind = concept.Kind;
                Title = concept.Title ?? "";
            }
            if (concept != null && concept.HullProfile == null && !IsWw2(concept.Kind))
            {
                Active = true;
                Hull = Half(concept.HpMultiplier);
                IncomingDamage = 1f / Half(concept.ArmorMultiplier);
                Speed = Half(concept.SpeedMultiplier);
                Turn = Half(concept.TurnMultiplier);
                GunDamage = Half(concept.ProjectileDamageMultiplier);
                GunRange = Half(concept.ProjectileRangeMultiplier);
                GunFireRate = Half(concept.ProjectileFireRateMultiplier);
                MissileDamage = Half(concept.MissileDamageMultiplier);
                MissileRange = Half(concept.MissileRangeMultiplier);
                MissileReload = Half(concept.MissileReloadMultiplier);
                HeliDamage = Half(concept.HelicopterDamageMultiplier);
                HeliCooldown = Half(concept.HelicopterCooldownMultiplier);
            }
            Changed?.Invoke();
        }

        public static void Clear() => Clear(true);

        private static void Clear(bool notify)
        {
            Active = false;
            Kind = StartShipKind.Patrol;
            Title = "";
            Hull = IncomingDamage = Speed = Turn = 1f;
            GunDamage = GunRange = GunFireRate = 1f;
            MissileDamage = MissileRange = MissileReload = 1f;
            HeliDamage = HeliCooldown = 1f;
            if (notify) Changed?.Invoke();
        }

        private static bool IsWw2(StartShipKind k) => k is StartShipKind.Ww2Destroyer or StartShipKind.Ww2Cruiser or StartShipKind.Ww2Battleship;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Clear(false);
            Changed = null;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(Scene _, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) Clear(false);   // 새 판 — 출항 확정 때 다시 정한다
        }

        // ------------------------------------------------------------ 무장

        /// <summary>실탄 무장(탄약 계통 Gun — 기관포 · 76mm · 40mm · CIWS · 곡사포).</summary>
        public static bool IsGun(ModuleType t) => t is ModuleType.Autocannon or ModuleType.NavalGun or ModuleType.Nobong or ModuleType.Ciws or ModuleType.Howitzer;
        /// <summary>미사일 무장(VLS · 유도로켓 · 함대공).</summary>
        public static bool IsMissile(ModuleType t) => t is ModuleType.Vls or ModuleType.GuidedRocket or ModuleType.SamLauncher;

        /// <summary>블록 최종 수치 복사본에 함급 배율을 곱한다(ModuleUpgrades.Compute — 성장 카드 다음).</summary>
        public static void ApplyToModule(ModuleType t, ref ModuleStats s)
        {
            if (!Active) return;
            if (IsGun(t))
            {
                s.Damage *= GunDamage;
                s.Range *= GunRange;
                s.ReloadTime /= GunFireRate;
            }
            else if (IsMissile(t))
            {
                s.Damage *= MissileDamage;
                s.Range *= MissileRange;
                s.ReloadTime *= MissileReload;
                s.AmmoReloadTime *= MissileReload;
            }
            else if (t == ModuleType.HelicopterDeck)
                s.SortieCooldown *= HeliCooldown;
        }

        // ------------------------------------------------------------ 주력 · 비주력 무장(카드 확률)

        public enum Role { Neutral, Main, Off }

        /// <summary>이 함급에서 이 블록의 위치(현대 함정 4종만, 그 밖은 Neutral).</summary>
        public static Role RoleOf(StartShipKind kind, ModuleType t)
        {
            switch (kind)
            {
                case StartShipKind.Patrol:
                    return t is ModuleType.AswLauncher or ModuleType.TorpedoTube or ModuleType.Sonar ? Role.Main : Role.Neutral;
                case StartShipKind.Command:
                    if (t is ModuleType.HelicopterDeck or ModuleType.SamLauncher or ModuleType.Ciws
                        or ModuleType.FleetRelay or ModuleType.FireSupport or ModuleType.ReconDroneBay) return Role.Main;
                    if (t is ModuleType.Vls or ModuleType.Howitzer or ModuleType.RamBow) return Role.Off;
                    return Role.Neutral;
                case StartShipKind.Assault:
                    if (t is ModuleType.Autocannon or ModuleType.NavalGun or ModuleType.Nobong or ModuleType.RamBow or ModuleType.TorpedoTube) return Role.Main;
                    if (t is ModuleType.Vls or ModuleType.GuidedRocket or ModuleType.SamLauncher or ModuleType.HelicopterDeck) return Role.Off;
                    return Role.Neutral;
                case StartShipKind.MissileDestroyer:
                    if (t is ModuleType.Vls or ModuleType.GuidedRocket or ModuleType.SamLauncher or ModuleType.Ciws) return Role.Main;
                    if (t is ModuleType.RamBow or ModuleType.Howitzer or ModuleType.MineRail) return Role.Off;
                    return Role.Neutral;
                default:
                    return Role.Neutral;
            }
        }

        /// <summary>지금 고른 함정에서 이 블록의 위치(고른 함정이 없거나 WWII면 Neutral).</summary>
        public static Role CurrentRole(ModuleType t) => Active ? RoleOf(Kind, t) : Role.Neutral;

        /// <summary>설치 카드 뽑기 가중치에 곱할 값.</summary>
        public static float CardWeight(ModuleDefinition def)
        {
            if (def == null) return 1f;
            return CurrentRole(def.Type) switch { Role.Main => MainWeaponWeight, Role.Off => OffWeaponWeight, _ => 1f };
        }

        // ------------------------------------------------------------ 표시

        /// <summary>출항 화면 한 줄: "함급 특성: 선체 +25% · 받는 피해 −13% · 속력 −13% …". 배율이 없으면 "함급 특성: 기준 함(배율 없음)".</summary>
        public static string Describe(StartingShipConcept concept)
        {
            if (concept == null) return "";
            if (concept.HullProfile != null || IsWw2(concept.Kind)) return "";
            var sb = new StringBuilder();
            void Add(string name, float v, bool lowerIsBetter = false)
            {
                if (Mathf.Abs(v - 1f) < 0.005f) return;
                int pct = Mathf.RoundToInt((v - 1f) * 100f);
                bool good = lowerIsBetter ? pct < 0 : pct > 0;
                if (sb.Length > 0) sb.Append(" · ");
                sb.Append(good ? "<color=#7fe08a>" : "<color=#f08a7a>").Append(name).Append(' ').Append(pct > 0 ? "+" : "−").Append(Mathf.Abs(pct)).Append("%</color>");
            }
            Add("선체", Half(concept.HpMultiplier));
            Add("받는 피해", 1f / Half(concept.ArmorMultiplier), true);
            Add("속력", Half(concept.SpeedMultiplier));
            Add("선회", Half(concept.TurnMultiplier));
            Add("실탄 피해", Half(concept.ProjectileDamageMultiplier));
            Add("실탄 사거리", Half(concept.ProjectileRangeMultiplier));
            Add("실탄 연사", Half(concept.ProjectileFireRateMultiplier));
            Add("미사일 피해", Half(concept.MissileDamageMultiplier));
            Add("미사일 사거리", Half(concept.MissileRangeMultiplier));
            Add("미사일 장전", Half(concept.MissileReloadMultiplier), true);
            Add("헬기 피해", Half(concept.HelicopterDamageMultiplier));
            Add("헬기 출격 간격", Half(concept.HelicopterCooldownMultiplier), true);
            return "함급 특성: " + (sb.Length > 0 ? sb.ToString() : "기준 함(배율 없음)");
        }

        /// <summary>주력 · 비주력 무장 한 줄(출항 화면 · 사전).</summary>
        public static string DescribeRoles(StartShipKind kind)
        {
            var main = new StringBuilder();
            var off = new StringBuilder();
            foreach (ModuleType t in System.Enum.GetValues(typeof(ModuleType)))
            {
                var r = RoleOf(kind, t);
                if (r == Role.Neutral) continue;
                var sb = r == Role.Main ? main : off;
                if (sb.Length > 0) sb.Append(" · ");
                sb.Append(TypeName(t));
            }
            if (main.Length == 0 && off.Length == 0) return "";
            var line = new StringBuilder("주력(카드 자주): ").Append(main.Length > 0 ? main.ToString() : "없음");
            if (off.Length > 0) line.Append("   비주력(드물게): ").Append(off);
            return line.ToString();
        }

        private static string TypeName(ModuleType t) => t switch
        {
            ModuleType.Autocannon => "기관포",
            ModuleType.NavalGun => "76mm",
            ModuleType.Nobong => "40mm",
            ModuleType.Ciws => "CIWS",
            ModuleType.Vls => "VLS",
            ModuleType.GuidedRocket => "유도로켓",
            ModuleType.SamLauncher => "함대공",
            ModuleType.AswLauncher => "폭뢰",
            ModuleType.TorpedoTube => "경어뢰",
            ModuleType.Sonar => "소나",
            ModuleType.HelicopterDeck => "헬기데크",
            ModuleType.Howitzer => "곡사포",
            ModuleType.RamBow => "충각",
            ModuleType.MineRail => "기뢰",
            ModuleType.FleetRelay => "통신 중계",
            ModuleType.FireSupport => "포격 지원",
            ModuleType.ReconDroneBay => "정찰 드론",
            _ => t.ToString(),
        };
    }
}
