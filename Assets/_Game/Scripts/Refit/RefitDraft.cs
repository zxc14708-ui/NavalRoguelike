using System.Collections.Generic;
using UnityEngine;
using Game.Data;
using Game.Modules;
using Game.Ship;
using Game.Core;
using Game.TaskForce;

namespace Game.Refit
{
    /// <summary>
    /// 정비 보상 카드를 뽑는다. 카드 종류는 둘이다(2026-11-22 사용자: "장비 강화" 카드 삭제 — 같은 블록 설치 카드로 강화).
    ///   설치(Install)        — 새 블록(놓을 자리가 있는 블록) 또는 이미 가진 같은 블록 강화(배치 화면에서 같은 블록 위에 놓으면 확인 창).
    ///                         지원 블록은 가진 것이 최고 단계가 아니면 강화만 된다(ModuleUpgrades.MustMaxBeforeAnother)
    ///   장비 강화(WeaponUpgrade) — 통합 카드 한 종류(2026-10-03, 예전 블록·단계별 "기관포 강화 I" 카드를 하나로).
    ///                         고르면 설치된 블록 중 강화 단계가 남은 것 하나를 골라 한 단계 올린다. 한 번 뽑을 때 한 장까지
    ///   성장(Growth)         — 공격력·연사력·스킬 회복 같은 함선 전체 능력. 희귀도(일반/희귀/에픽)가 있다
    ///
    /// 3장 규칙: 1번 = 설치, 2번 = 성장(무장 강화 또는 성장 카드), 3번 = 자유.
    /// 설치 카드가 한 장도 안 나오거나 성장이 막히는 일이 없게 자리를 나눠 보장한다.
    /// 진행(레벨)에 따라: 무장 강화 카드가 나올 확률이 올라가고(30% → 최대 65%), 성장 카드의 희귀·에픽 확률이 올라간다.
    /// 보스 격침 보상에서는 성장 슬롯이 에픽 성장 카드로 고정된다.
    ///
    /// 편대 카드(2026-10-02): 편대 배치(고속정 합류, 최대 4척)와 편대 강화(역할 지정 또는 개량)는 3번 자유 자리에만,
    /// 한 번에 한 장까지 나온다. 편대가 비어 있으면 레벨 <see cref="FirstFleetLevel"/>부터 3번 자리에 편대 배치가 보장된다.
    /// </summary>
    public class RefitDraft : MonoBehaviour
    {
        [SerializeField] private ProgressionConfig config;
        [SerializeField] private ShipGrid grid;

        private readonly List<ModuleDefinition> _installPool = new();

        /// <summary>편대가 비어 있을 때 편대 배치 카드가 보장되는 첫 레벨.</summary>
        public const int FirstFleetLevel = 3;
        /// <summary>3번 자유 자리에서 편대 배치·편대 강화 카드의 몫(설치 0.30 · 성장 0.40 · 강화와 함께 가중 추첨).</summary>
        public const float FleetDeployWeight = 0.22f, FleetUpgradeWeight = 0.30f;

        /// <summary>편대 카드의 대상. 편대를 쓰지 않는 규칙 집합(WWII 패치 B)이면 없음 — 편대 카드가 나오지 않는다.</summary>
        private static TaskForceEscortFormation Fleet
            => ContentRegistry.AllowsEscorts && GameManager.Instance != null && GameManager.Instance.Player != null
                ? GameManager.Instance.Player.GetComponent<TaskForceEscortFormation>() : null;

        /// <summary>무장 강화 카드가 나올 몫(성장 슬롯 안). 레벨 1 = 30%, 레벨당 +4%p, 최대 65%.</summary>
        public static float UpgradeShare(int level) => Mathf.Clamp(0.30f + 0.04f * Mathf.Max(0, level - 1), 0.30f, 0.65f);

        /// <summary>
        /// 카드 count장을 뽑는다. 같은 카드(같은 블록의 설치/강화, 같은 능력)는 한 번만 나온다.
        /// </summary>
        public List<RefitCard> DrawCards(int count, int level, bool bossReward = false)
        {
            var result = new List<RefitCard>(count);
            if (config == null) { Debug.LogError("[RefitDraft] ProgressionConfig 미할당.", this); return result; }

            var usedInstall = new HashSet<ModuleDefinition>();
            var usedUpgrade = new HashSet<ModuleDefinition>();
            var usedStats = new HashSet<RunStat>();
            bool usedFleet = false;
            var fleet = Fleet;
            bool fleetGuarantee = fleet != null && fleet.EscortCount == 0 && fleet.CanDeploy && level >= FirstFleetLevel;

            for (int i = 0; i < count; i++)
            {
                RefitCard card = i switch
                {
                    0 => DrawInstall(usedInstall) ?? DrawGrowth(level, false, usedUpgrade, usedStats),
                    1 => bossReward ? DrawEpicStat(usedStats) ?? DrawGrowth(level, false, usedUpgrade, usedStats)
                                    : DrawGrowth(level, false, usedUpgrade, usedStats),
                    _ => fleetGuarantee && !usedFleet ? RefitCard.FleetDeploy()
                         : DrawFree(level, usedInstall, usedUpgrade, usedStats, fleet, usedFleet),
                };
                if (card != null && card.Kind is RefitCardKind.FleetDeploy or RefitCardKind.FleetUpgrade) usedFleet = true;
                // 한 자리가 비면(풀이 모자람) 다른 종류로 채운다
                card ??= DrawInstall(usedInstall) ?? DrawGrowth(level, false, usedUpgrade, usedStats);
                if (card == null) break;

                Mark(card, usedInstall, usedUpgrade, usedStats);
                result.Add(card);
            }

            EnsureAntiSub(result);
            if (ForceAntiSubOnce && result.Count > 0)
            {
                // 첫 출격 훈련: 다음 정비에 대잠 블록 카드를 한 번 넣는다(이미 있으면 그대로)
                ForceAntiSubOnce = false;
                bool has = false;
                foreach (var c in result) if (c.Kind == RefitCardKind.Install && c.Module != null && IsAntiSub(c.Module.Type)) has = true;
                var def = has ? null : PickAntiSub();
                if (def != null) result[0] = RefitCard.Install(def);
            }
            return result;
        }

        /// <summary>
        /// 2스테이지 보급대 보상(2026-12-01 사용자): 강화 단계가 있는 블록 중 서로 다른 count개를 무작위로 골라 2단계(Lv2) 설치 카드로.
        /// 놓을 자리가 있거나 가진 같은 블록을 강화할 수 있는 블록만(일반 설치 카드와 같은 거르기). 모자라면 있는 만큼.
        /// </summary>
        public List<RefitCard> DrawConvoyCards(int count)
        {
            var result = new List<RefitCard>(count);
            var used = new HashSet<ModuleDefinition>();
            for (int i = 0; i < count; i++)
            {
                BuildInstallPool(used);
                _installPool.RemoveAll(d => d == null || ModuleUpgrades.MaxLevel(d) < 1);
                var def = PickWeighted(_installPool, d => Mathf.Max(0.01f, d.Weight * Game.World.SeaRegion.CardWeight(d.Id) * Game.Ship.ShipClassTraits.CardWeight(d)));   // 함급 주력 무장(2026-12-03)
                if (def == null) break;
                used.Add(def);
                result.Add(RefitCard.InstallAt(def, 1));
            }
            return result;
        }

        private static void Mark(RefitCard c, HashSet<ModuleDefinition> install, HashSet<ModuleDefinition> upgrade, HashSet<RunStat> stats)
        {
            if (c.Kind == RefitCardKind.Install) install.Add(c.Module);
            else if (c.Kind == RefitCardKind.WeaponUpgrade) upgrade.Add(UpgradeKey);
            else if (c.Kind == RefitCardKind.Growth) stats.Add(c.Stat);
        }

        // ------------------------------------------------------------ 종류별 추첨

        private RefitCard DrawFree(int level, HashSet<ModuleDefinition> usedInstall, HashSet<ModuleDefinition> usedUpgrade, HashSet<RunStat> usedStats,
                                   TaskForceEscortFormation fleet = null, bool usedFleet = true)
        {
            bool canInstall = HasInstallCandidate(usedInstall);
            bool canStat = HasStatCandidate(usedStats);
            int fleetTarget = !usedFleet && fleet != null ? fleet.PickUpgradeTarget() : -1;
            bool canDeploy = !usedFleet && fleet != null && fleet.CanDeploy;

            float wInstall = canInstall ? 0.30f : 0f;
            float wUpgrade = 0f;   // 장비 강화 카드 삭제(2026-11-22) — 설치 카드가 강화도 한다
            float wStat = canStat ? 0.40f : 0f;
            float wDeploy = canDeploy ? FleetDeployWeight : 0f;
            float wFleetUp = fleetTarget >= 0 ? FleetUpgradeWeight : 0f;
            float total = wInstall + wUpgrade + wStat + wDeploy + wFleetUp;
            if (total <= 0f) return null;

            float roll = Random.value * total;
            if ((roll -= wInstall) <= 0f) return DrawInstall(usedInstall);
            if ((roll -= wUpgrade) <= 0f) return DrawUpgrade(level, usedUpgrade);
            if ((roll -= wDeploy) <= 0f) return RefitCard.FleetDeploy();
            if ((roll -= wFleetUp) <= 0f) return RefitCard.FleetUpgrade(fleetTarget);
            return DrawStat(level, usedStats, false);
        }

        /// <summary>성장 슬롯: 무장 강화 카드(진행할수록 더 자주) 또는 성장 카드.</summary>
        private RefitCard DrawGrowth(int level, bool boss, HashSet<ModuleDefinition> usedUpgrade, HashSet<RunStat> usedStats)
        {
            // 장비 강화 카드 삭제(2026-11-22): 성장 슬롯은 성장 카드만
            return HasStatCandidate(usedStats) ? DrawStat(level, usedStats, boss) : null;
        }

        private RefitCard DrawEpicStat(HashSet<RunStat> usedStats)
        {
            var card = DrawStat(99, usedStats, true, CardTier.Epic);
            return card;
        }

        // ------------------------------------------------------------ 설치

        private bool HasInstallCandidate(HashSet<ModuleDefinition> used)
        {
            BuildInstallPool(used);
            return _installPool.Count > 0;
        }

        private RefitCard DrawInstall(HashSet<ModuleDefinition> used)
        {
            BuildInstallPool(used);
            var def = PickWeighted(_installPool, d => Mathf.Max(0.01f, d.Weight * Game.World.SeaRegion.CardWeight(d.Id) * NightCardWeight(d)
                * Game.Ship.ShipClassTraits.CardWeight(d)));   // 해역별 가중치(점검 K04) · 밤 대잠(2026-11-19) · 함급 주력 · 비주력 무장(2026-12-03)
            return def != null ? RefitCard.Install(def) : null;
        }

        /// <summary>지금 바로 놓을 자리가 있는 블록. 하나도 없으면 개수 제한에 걸리지 않은 블록(기존 모듈을 철거하고 자리를 만들라는 뜻).</summary>
        private void BuildInstallPool(HashSet<ModuleDefinition> used)
        {
            _installPool.Clear();
            var definitions = CollectInstallDefinitions(config);
            foreach (var def in definitions)
            {
                if (def == null || used.Contains(def)) continue;
                if (BridgeCovers(def, grid)) continue;               // 함교가 이미 같은 효과를 낸다(함급 패시브, 2026-10-23)
                // 놓을 자리가 있거나(지원 블록은 가진 것이 최고 단계일 때만) 가진 같은 블록을 강화할 수 있으면(2026-11-22)
                bool canPlace = grid == null || (grid.HasAnyValidPlacement(def) && !ModuleUpgrades.MustMaxBeforeAnother(grid, def));
                bool canUpgrade = grid != null && ModuleUpgrades.HasUpgradeTarget(grid, def);
                if (!canPlace && !canUpgrade) continue;
                _installPool.Add(def);
            }
            if (_installPool.Count > 0) return;

            foreach (var def in definitions)
            {
                if (def == null || used.Contains(def)) continue;
                if (def.MaxCount > 0 && grid != null && grid.CountOf(def) >= def.MaxCount) continue;
                if (grid != null && grid.NeverFits(def)) continue;   // 함종이 못 다는 블록(WWII 마운트 등급·탑재 예산, 패치 C2)
                if (BridgeCovers(def, grid)) continue;               // 함교가 이미 같은 효과를 낸다(함급 패시브, 2026-10-23)
                _installPool.Add(def);
            }
        }

        /// <summary>
        /// 설치 카드와 장비 사전이 함께 읽는 블록 목록.
        /// 새 지원 블록은 Resources/Modules에서 더하므로 기존 ProgressionConfig를 다시 만들지 않아도 된다.
        /// 가중치 0인 함교·전시 전용 블록은 설치 카드에 나오지 않는다.
        /// </summary>
        public static List<ModuleDefinition> CollectInstallDefinitions(ProgressionConfig progression)
        {
            var definitions = new List<ModuleDefinition>();
            void Add(ModuleDefinition def)
            {
                if (def != null && def.Weight > 0f && !definitions.Contains(def) && ContentRegistry.Allows(def)) definitions.Add(def);
            }

            // WWII(패치 B): 규칙 집합 목록의 블록만 — 현대 카드 풀·Resources/Modules는 보지 않는다
            var ruleset = Ruleset.Active;
            if (ruleset != null)
            {
                foreach (var def in ruleset.Modules) Add(def);
                return definitions;
            }

            if (progression != null)
                foreach (var def in progression.Pool) Add(def);
            foreach (var def in Resources.LoadAll<ModuleDefinition>("Modules"))
                if (def != null && IsConceptSupport(def.Type)) Add(def);
            return definitions;
        }

        /// <summary>
        /// Resources/Modules에서 더하는 블록. 다중 표적 사격통제 · 미사일 재장전 구획은 미사일 구축함 함교가 흡수해 뺐다(2026-11-22 —
        /// 데이터는 남겨 예전 저장 · 시작 배치가 그대로 작동). 포격 지원 요청 · 정찰 드론 격납고 · 응급 차폐 장갑을 새로 더한다.
        /// </summary>
        public static bool IsConceptSupport(ModuleType type)
            => type is ModuleType.FleetRelay or ModuleType.TurboIntake
                or ModuleType.FireSupport or ModuleType.ReconDroneBay or ModuleType.EmergencyShield
                or ModuleType.TorpedoTube or ModuleType.Howitzer or ModuleType.RamBow or ModuleType.MineRail
                or ModuleType.Nobong;   // 경어뢰 발사관·곡사포(2026-10-08)도 Resources/Modules에서 더한다

        // ------------------------------------------------------------ 장비 강화(통합 카드)

        /// <summary>뽑은 카드 기록용 열쇠: 통합 카드는 정의가 없으므로(null) 이 값 하나로 "이미 나왔음"을 센다.</summary>
        private static readonly ModuleDefinition UpgradeKey = null;

        /// <summary>강화 단계가 남은 블록이 하나라도 있고, 이번 뽑기에서 아직 장비 강화 카드가 나오지 않았다.</summary>
        private bool HasUpgradeCandidate(HashSet<ModuleDefinition> used)
        {
            if (grid == null || used.Contains(UpgradeKey)) return false;
            foreach (var m in grid.Modules)
                if (m != null && m.CanUpgrade) return true;
            return false;
        }

        private RefitCard DrawUpgrade(int level, HashSet<ModuleDefinition> used)
            => HasUpgradeCandidate(used) ? RefitCard.EquipmentUpgrade() : null;

        // ------------------------------------------------------------ 성장

        private bool HasStatCandidate(HashSet<RunStat> used)
        {
            foreach (var def in RunUpgrades.Catalog)
                if (!used.Contains(def.Stat) && StatEligible(def)) return true;
            return false;
        }

        private RefitCard DrawStat(int level, HashSet<RunStat> used, bool boss, CardTier? forceTier = null)
        {
            var pool = new List<RunStatDefinition>();
            foreach (var def in RunUpgrades.Catalog)
                if (!used.Contains(def.Stat) && StatEligible(def)) pool.Add(def);
            var pick = PickWeighted(pool, d => d.Weight);
            if (pick == null) return null;
            return RefitCard.Growth(pick.Stat, forceTier ?? RunUpgrades.RollTier(level), boss);
        }

        /// <summary>계열·수리 카드는 그 장비가 있을 때만, 장탄수는 탄약을 쓰는 무장이 있을 때만 나온다.</summary>
        private bool StatEligible(RunStatDefinition def)
        {
            if (!ContentRegistry.AllowsStat(def.Stat)) return false;   // 규칙 집합에 없는 능력(WWII: 미사일계·방공계 등)
            if (grid == null) return true;
            if (def.RequiresAny != null)
            {
                foreach (var m in grid.Modules)
                    if (m != null && m.IsOperational && System.Array.IndexOf(def.RequiresAny, m.Definition.Type) >= 0) return true;
                return false;
            }
            if (def.Stat is RunStat.Damage or RunStat.FireRate or RunStat.Range or RunStat.Magazine)
            {
                foreach (var m in grid.Modules)
                {
                    if (m == null || !m.IsOperational || !RunUpgrades.IsWeapon(m.Definition.Type)) continue;
                    if (def.Stat != RunStat.Magazine || m.EffectiveStats.MagazineCapacity > 0) return true;
                }
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------ 대잠 보장

        /// <summary>
        /// 첫 잠수함 구간(약 300초) 전에 대잠 수단을 최소 한 번은 선택지로 제시한다(설치 카드 자리에).
        /// 선택은 플레이어 몫이며, 이미 폭뢰·헬기 또는 소나+VLS가 있으면 끼어들지 않는다.
        /// </summary>
        private void EnsureAntiSub(List<RefitCard> cards)
        {
            if (cards.Count == 0 || GameManager.Instance == null || GameManager.Instance.ElapsedTime < 180f || HasAntiSubCapability()) return;
            if (ContentRegistry.Filtering) return;   // WWII 시험 전투에는 잠수함이 없다(대잠은 패치 C)
            if (cards[0].Kind != RefitCardKind.Install) return;
            foreach (var c in cards)
                if (c.Kind == RefitCardKind.Install && c.Module != null && IsAntiSub(c.Module.Type)) return;   // 이미 대잠 카드가 있다
            var def = PickAntiSub();
            if (def != null) cards[0] = RefitCard.Install(def);
        }

        /// <summary>다음 정비 카드에 대잠 블록을 한 번 넣는다(첫 출격 훈련).</summary>
        public static bool ForceAntiSubOnce;

        /// <summary>카드 다시 뽑기(2026-10-11 점검 K02): 한 판에 이만큼. 보스를 격침할 때마다 1회 더(최대 RerollsPerRun).</summary>
        public const int BaseRerolls = 3;
        /// <summary>한 판의 다시 뽑기: 기본 3 + 해군 기술연구소 "작전 기획"(2026-10-28, 최대 +2).</summary>
        public static int RerollsPerRun => BaseRerolls + Game.Modules.MetaResearch.ExtraRerolls;
        // 초기값에 RerollsPerRun(연구 → 프로필 파일)을 쓰면 안 된다: 정적 생성자가 MonoBehaviour 생성 중(씬 불러오기)에 돌면
        // Application.persistentDataPath가 예외를 던지고 이 형식 전체가 그 실행 동안 망가져, 첫 레벨업에서 정비 화면이 안 열리고
        // 게임이 정비 상태(시간 정지)로 멈췄다(2026-10-31). 한 판 몫은 씬을 연 뒤 OnSceneLoaded가 채운다.
        public static int RerollsLeft { get; private set; } = BaseRerolls;
        public static bool TryUseReroll() { if (RerollsLeft <= 0) return false; RerollsLeft--; return true; }
        public static void GrantReroll() => RerollsLeft = Mathf.Min(RerollsPerRun, RerollsLeft + 1);
        /// <summary>저장 불러오기용.</summary>
        public static void SetRerolls(int left) => RerollsLeft = Mathf.Clamp(left, 0, RerollsPerRun);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { ForceAntiSubOnce = false; RerollsLeft = BaseRerolls; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        private static void HookNewRun()
        {
            // 새 판(씬을 처음부터 다시 연다): 다시 뽑기를 한 판 몫(연구 포함)으로 — 이어하기는 그 뒤 RunSave가 저장된 값으로 덮는다
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            if (mode == UnityEngine.SceneManagement.LoadSceneMode.Single) RerollsLeft = RerollsPerRun;
        }

        private static readonly ModuleType[] AntiSubOrder = { ModuleType.AswLauncher, ModuleType.TorpedoTube, ModuleType.HelicopterDeck };
        private static bool IsAntiSub(ModuleType t) => System.Array.IndexOf(AntiSubOrder, t) >= 0;

        /// <summary>
        /// 함교가 이미 같은 효과를 내는 함급 블록인가(2026-10-23 함급 패시브 — 통신 중계·흡기·사격통제·재장전 구획).
        /// 효과는 겹치지 않고(큰 값 하나) 블록은 1개 한도라, 함교가 그만큼 내면 카드로 낼 까닭이 없다. 다른 함급은 그대로 얻는다.
        /// </summary>
        public static bool BridgeCovers(ModuleDefinition def, ShipGrid grid)
        {
            if (def == null || grid == null) return false;
            foreach (var m in grid.Modules)
            {
                if (m?.Definition == null || m.Definition.Type != ModuleType.Bridge) continue;
                var b = m.Definition.Stats; var d = def.Stats;
                return def.Type switch
                {
                    ModuleType.FleetRelay => b.EscortFireRateBonus > 0f && b.EscortFireRateBonus >= d.EscortFireRateBonus,
                    ModuleType.TurboIntake => b.SpeedBonus > 0f && b.SpeedBonus >= d.SpeedBonus && b.AccelerationBonus >= d.AccelerationBonus,
                    ModuleType.FireControlArray => b.GuidedRangeBonus > 0f && b.GuidedRangeBonus >= d.GuidedRangeBonus,
                    ModuleType.MissileLogistics => b.MissileReloadReduction > 0f && b.MissileReloadReduction >= d.MissileReloadReduction,
                    _ => false,
                };
            }
            return false;
        }

        /// <summary>
        /// 내밀 대잠 블록(2026-10-11 점검 B04): 지금 놓을 자리가 있는 것을 폭뢰 → 경어뢰 → 헬기갑판 순으로.
        /// 셋 다 자리가 없으면 개수 제한에 걸리지 않은 것(정비 화면에서 다른 블록을 옮기거나 철거해 자리를 만들면 놓인다).
        /// 개수 제한까지 다 찼으면(파괴된 대잠 블록이 자리를 차지 — 정비에서 수리된다) 억지로 바꾸지 않는다.
        /// </summary>
        private ModuleDefinition PickAntiSub()
        {
            var definitions = CollectInstallDefinitions(config);
            ModuleDefinition fallback = null;
            foreach (var type in AntiSubOrder)
                foreach (var def in definitions)
                {
                    if (def == null || def.Type != type) continue;
                    if (def.MaxCount > 0 && grid != null && grid.CountOf(def) >= def.MaxCount) continue;
                    if (grid == null || grid.HasAnyValidPlacement(def)) return def;
                    fallback ??= def;
                }
            return fallback;
        }

        private bool HasAntiSubCapability()
        {
            if (grid == null) return false;
            bool sonar = false, vls = false;
            foreach (var m in grid.Modules)
            {
                if (m == null || !m.IsOperational) continue;
                switch (m.Definition.Type)
                {
                    case ModuleType.AswLauncher:
                    case ModuleType.TorpedoTube:
                    case ModuleType.HelicopterDeck: return true;
                    case ModuleType.Sonar: sonar = true; break;
                    case ModuleType.Vls: vls = true; break;
                }
            }
            return sonar && vls;
        }

        // ------------------------------------------------------------ 공통

        /// <summary>밤이 가까우면(해질녘 앞 구간 ~ 밤) 대잠 블록 카드를 더 자주(2026-11-19).</summary>
        public static float NightCardWeight(ModuleDefinition d)
            => Game.World.DayNight.NightAhead && d != null && d.Type is ModuleType.Sonar or ModuleType.AswLauncher or ModuleType.TorpedoTube or ModuleType.HelicopterDeck
                ? Game.World.DayNight.AswCardWeight : 1f;

        private static T PickWeighted<T>(List<T> pool, System.Func<T, float> weight) where T : class
        {
            if (pool.Count == 0) return null;

            float total = 0f;
            foreach (var d in pool) total += weight(d);

            float roll = Random.value * total;
            foreach (var d in pool)
            {
                roll -= weight(d);
                if (roll <= 0f) return d;
            }
            return pool[^1];
        }
    }
}
