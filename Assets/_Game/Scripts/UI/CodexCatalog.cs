using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Game.Core;
using Game.Data;
using Game.Modules;
using Game.Progression;
using Game.Ship;
using Game.TaskForce;
using Game.Refit;

namespace Game.UI
{
    public enum CodexSection { Weapons, Escorts, Enemies, Guide }

    /// <summary>사전 역할 필터(2026-10-11 점검 C01). 무장은 맡는 위협, 적은 대응에 필요한 역할, 호위함은 역할.</summary>
    [System.Flags]
    public enum CodexRole { None = 0, Air = 1, Surface = 2, Sub = 4, Support = 8 }

    /// <summary>사전 한 항목: 이름·분류 줄·본문(리치 텍스트)과 미리보기 모델(형태·단계별).</summary>
    public sealed class CodexEntry
    {
        public string Id;
        public string Title;
        public string Tag;
        public string Body;
        public Color Accent = Color.white;
        public readonly List<CodexModel> Models = new();
        /// <summary>쓰임새(대공 · 대함 · 대잠 — 겹칠 수 있다). 2026-11-22부터 필터가 아니라 분류 줄 배지로만 보여 준다.</summary>
        public CodexRole Roles;
        /// <summary>
        /// 분류(2026-11-22 사용자: 대공 · 대함 · 대잠 필터가 서로 겹친다 → 겹치지 않게). 한 항목은 분류 하나에만 든다.
        /// 무장: 함포 · 미사일 · 방공 · 대잠 · 탐지·전자전 · 지원 · 특수 / 편대: 방공 · 대잠 · 전자전 · 수상 타격 · 기본 /
        /// 적: 수상 · 항공 · 잠수 · 보스 / 안내: 시작 함정 · 용어 · 규칙.
        /// </summary>
        public string Group;
        /// <summary>형태·단계 버튼을 고르면 본문 맨 위에 붙는 그 단계 요약(이전 단계 대비, 점검 C02). 없으면 null.</summary>
        public System.Func<int, string> ModelNote;
        /// <summary>배치 도식: 설치할 수 있는 자리(무장만, 점검 C03). 없으면 도식을 그리지 않는다.</summary>
        public PlacementZone? Zone;
        /// <summary>사거리 막대(0~60 m 같은 눈금 — 항목끼리 비교된다).</summary>
        public readonly List<CodexRange> Ranges = new();
    }

    /// <summary>사거리 막대 한 줄: 최소~최대 거리.</summary>
    public readonly struct CodexRange
    {
        public readonly string Label;
        public readonly float Min, Max;
        public CodexRange(string label, float min, float max) { Label = label; Min = min; Max = max; }
    }

    /// <summary>미리보기 모델 하나. OnlyChild가 있으면 그 자식(Visual_LevelN)만 보인다.</summary>
    public readonly struct CodexModel
    {
        public readonly string Label;
        public readonly GameObject Prefab;
        public readonly string OnlyChild;
        /// <summary>Lv3 특화 외형을 얹어 보여 준다(없음 = None).</summary>
        public readonly Game.Modules.ModuleSpec Spec;

        public CodexModel(string label, GameObject prefab, string onlyChild = null, Game.Modules.ModuleSpec spec = Game.Modules.ModuleSpec.None)
        {
            Label = label;
            Prefab = prefab;
            OnlyChild = onlyChild;
            Spec = spec;
        }
    }

    /// <summary>
    /// 메인 화면 사전의 내용. 목록은 손으로 적지 않고 지금 게임에 연결된 데이터에서 모은다 —
    /// 무장 = 카드 풀(ExperienceSystem) + 시작 배치(ShipInitializer), 적 = 스테이지 웨이브(StageDirector)와 보스 함재기,
    /// 호위함 = 편대 역할. 수치도 데이터·편대 공식에서 읽으므로 밸런스를 바꾸면 사전이 따라 바뀐다.
    /// 적의 행동 설명·대응만 여기 글로 둔다(없으면 분류로 대신 설명).
    /// </summary>
    public static partial class CodexCatalog
    {
        private const string Muted = "#8fa4b8";
        private const string Key = "#e0c05a";
        private const string Good = "#7fd08a";
        private const string Warn = "#e0956a";
        private const string Elite = "#f2a33a";
        private const string Boss = "#ff6b5a";
        private const string Column = "<pos=34%>";
        private const float Knots = 1.944f;

        public static List<CodexEntry> Build(CodexSection section)
        {
            s_modules = null;   // 링크·함께 쓰기가 보는 블록 목록 — 지금 씬의 카드 풀·시작 배치로 다시 모은다
            return section switch
            {
                CodexSection.Weapons => Weapons(),
                CodexSection.Escorts => Escorts(),
                CodexSection.Guide => Guide(),
                _ => Enemies(),
            };
        }

        public static string SectionName(CodexSection section) => section switch
        {
            CodexSection.Weapons => "무장",
            CodexSection.Escorts => "호위함",
            CodexSection.Guide => "함정·용어",
            _ => "적",
        };

        // ------------------------------------------------------------ 무장

        /// <summary>카드 풀과 시작 배치에 있는 블록(중복 없이) — 분류 순, 같은 분류는 이름 순.</summary>
        public static List<ModuleDefinition> CollectModules()
        {
            var list = new List<ModuleDefinition>();
            var init = Object.FindFirstObjectByType<ShipInitializer>(FindObjectsInactive.Include);
            if (init != null && init.Loadout != null)
                foreach (var e in init.Loadout.Entries)
                    if (e.Module != null && !list.Contains(e.Module)) list.Add(e.Module);
            var xp = Object.FindFirstObjectByType<ExperienceSystem>(FindObjectsInactive.Include);
            foreach (var m in RefitDraft.CollectInstallDefinitions(xp != null ? xp.Config : null))
                if (!list.Contains(m)) list.Add(m);
            // 규칙 집합의 시작 함정(현대: 시작 함정 목록 · WWII: ww2_v1 정의의 함정)
            var hulls = Ruleset.Active != null ? Ruleset.Active.Hulls : StartingShipCatalog.All;
            foreach (var concept in hulls)
                if (concept != null && concept.StartLoadout != null)
                    foreach (var entry in concept.StartLoadout.Entries)
                        if (entry.Module != null && !list.Contains(entry.Module)) list.Add(entry.Module);
            list.RemoveAll(m => !ContentRegistry.Allows(m));   // 다른 규칙 집합의 블록(현대 ↔ WWII)은 빼다
            list.Sort((a, b) =>
            {
                int c = TypeOrder(a.Type).CompareTo(TypeOrder(b.Type));
                return c != 0 ? c : string.CompareOrdinal(a.DisplayName, b.DisplayName);
            });
            return list;
        }

        private static int TypeOrder(ModuleType t) => t switch
        {
            ModuleType.Bridge => 0,
            ModuleType.Autocannon => 1,
            ModuleType.NavalGun => 2,
            ModuleType.GuidedRocket => 3,
            ModuleType.Vls => 4,
            ModuleType.Ciws => 5,
            ModuleType.SamLauncher => 6,
            ModuleType.Sonar => 7,
            ModuleType.AswLauncher => 8,
            ModuleType.HelicopterDeck => 9,
            ModuleType.Radar => 10,
            ModuleType.DecoyLauncher => 11,
            ModuleType.EwSuite => 12,
            ModuleType.Magazine => 13,
            ModuleType.RepairBay => 14,
            ModuleType.FleetRelay => 15,
            ModuleType.TurboIntake => 16,
            ModuleType.FireSupport => 17,
            ModuleType.ReconDroneBay => 18,
            ModuleType.EmergencyShield => 19,
            ModuleType.FireControlArray => 17,
            ModuleType.MissileLogistics => 18,
            ModuleType.TorpedoTube => 8,   // 폭뢰 옆에
            ModuleType.Howitzer => 2,      // 76mm 옆에
            ModuleType.RamBow => 1,        // 근접
            ModuleType.Nobong => 1,        // 기관포와 76mm 사이
            ModuleType.MineRail => 8,      // 대잠·후방 장비 옆에
            ModuleType.Ww2DualPurposeGun => 2,    // WWII(패치 B)
            ModuleType.Ww2HeavyGun => 2,          // WWII(패치 C3a)
            ModuleType.Ww2QuadAa => 5,
            ModuleType.Ww2BroadsideTorpedo => 8,
            _ => 20,
        };

        private static List<CodexEntry> Weapons()
        {
            var entries = new List<CodexEntry>();
            foreach (var def in CollectModules())
            {
                var e = new CodexEntry
                {
                    Id = def.Id,
                    Title = def.DisplayName,
                    Tag = $"{RoleBadges(RolesOf(def.Type))}{ModuleCardText.BuildTag(def)}  ·  {RarityName(def.Rarity)}",
                    Accent = new Color(0.66f, 1f, 0.75f),
                    Roles = RolesOf(def.Type),
                    Group = GroupOf(def.Type),
                    Zone = def.Placement.Zone,
                };
                AddRanges(e, def);
                var sb = new StringBuilder();
                // 사전은 사양만(2026-10-27) — 설명 문단(def.Description)은 정비 카드에만 쓴다
                // 카드 표(<pos=44%>)는 값이 길면 왼쪽 끝으로 줄이 넘어간다 — 사전에서는 넘어간 줄도 값 칸에 맞춘다
                foreach (var raw in ModuleCardText.BuildStats(def).Split('\n'))
                    if (raw.TrimEnd('\r') is var line)
                        sb.AppendLine(line.Contains("<pos=44%>") ? line.Replace("<pos=44%>", "<pos=44%><indent=44%>") + "</indent>" : line);

                // 위치별 형태(소나·폭뢰)
                if (ModuleVariants.HasVariants(def.Type))
                {
                    sb.AppendLine().AppendLine($"<color={Key}><b>자리에 따른 형태</b></color>");
                    foreach (var v in VariantsOf(def.Type))
                        sb.AppendLine($"<b>{ModuleVariants.Name(v)}</b>  <color={Muted}>{ModuleVariants.Summary(v)}</color>");
                }

                // 강화 단계
                int max = ModuleUpgrades.MaxLevel(def);
                if (max > 0)
                {
                    sb.AppendLine().AppendLine($"<color={Good}><b>무장 강화</b></color>  <color={Muted}>(같은 블록 카드를 그 위에 · 최대 {ModuleUpgrades.Roman(max)})</color>");
                    for (int l = 0; l < max; l++)
                    {
                        sb.AppendLine($"<b>{(l == 0 ? "기본" : ModuleUpgrades.Roman(l))} → {ModuleUpgrades.Roman(l + 1)}</b>");
                        foreach (var line in ModuleCardText.UpgradeDiff(def, l, l + 1, 4).Split('\n'))
                            if (!string.IsNullOrWhiteSpace(line)) sb.AppendLine("   " + line.Trim());
                    }
                }
                // Lv3 특화(2026-12-03): Lv2 → Lv3에서 두 갈래 중 하나
                if (ModuleSpecs.TryGetPair(def.Type, out var specA, out var specB))
                {
                    sb.AppendLine().AppendLine($"<color={Good}><b>Lv3 특화</b></color>  <color={Muted}>(Lv2 블록 위에 같은 블록 카드 → 두 갈래 중 하나, 다시 바꿀 수 없음)</color>");
                    foreach (var s in new[] { specA, specB })
                        sb.AppendLine($"<b><color={s.ColorHex}>{s.Name}</color></b>  {s.Strength}  <color={Muted}>· 약점: {s.Weakness}</color>");
                }
                Synergy(sb, def.Type);
                e.Body = sb.ToString().TrimEnd();

                // 미리보기: 형태가 있으면 형태별 모델, 강화 외형이 있으면 단계별, 아니면 블록 모델
                if (ModuleVariants.HasVariants(def.Type))
                {
                    var forms = new List<ModuleVariant>(VariantsOf(def.Type));
                    foreach (var v in forms)
                    {
                        var prefab = Resources.Load<GameObject>($"Modules/Variants/{ModuleVariants.ModelName(v)}");
                        e.Models.Add(new CodexModel(ModuleVariants.Name(v), prefab != null ? prefab : def.Prefab));
                    }
                    e.ModelNote = i => i >= 0 && i < forms.Count
                        ? $"<color={Key}><b>선택: {ModuleVariants.Name(forms[i])}</b></color>\n<color={Muted}>{ModuleVariants.Summary(forms[i])}</color>" : null;
                }
                else if (def.Prefab != null && def.Prefab.GetComponent<ModuleUpgradeVisuals>() is { } visuals && visuals.VariantCount > 1)
                {
                    // 외형 단계: Visual_Level1 = 기본, Level2 = 강화 I, Level3 = 강화 II 이상(마지막 외형이 남은 단계를 함께 맡는다)
                    for (int i = 0; i < visuals.VariantCount; i++)
                    {
                        string label = i == 0 ? "기본"
                            : i == visuals.VariantCount - 1 && max > i ? $"강화 {ModuleUpgrades.Roman(i)}~{ModuleUpgrades.Roman(max)}"
                            : $"강화 {ModuleUpgrades.Roman(i)}";
                        e.Models.Add(new CodexModel(label, def.Prefab, $"Visual_Level{i + 1}"));
                    }
                    int variants = visuals.VariantCount;
                    var entry = e;
                    e.ModelNote = i => i >= 0 && i < entry.Models.Count ? StageNote(def, i, i == variants - 1 ? max : i, entry.Models[i].Label) : null;
                }
                else e.Models.Add(new CodexModel("모델", def.Prefab));

                // Lv3 특화 외형(2026-12-03): 마지막 외형 단계 위에 특화 모델을 얹어 두 갈래를 더 보여 준다
                if (ModuleSpecs.TryGetPair(def.Type, out var showA, out var showB) && def.Prefab != null)
                {
                    var lastVisual = def.Prefab.GetComponent<ModuleUpgradeVisuals>() is { } vis && vis.VariantCount > 1 ? $"Visual_Level{vis.VariantCount}" : null;
                    int baseCount = e.Models.Count;
                    var baseNote = e.ModelNote;
                    var pair = new[] { showA, showB };
                    foreach (var s in pair)
                        if (ModuleSpecVisual.Prefab(s.Spec) != null) e.Models.Add(new CodexModel($"특화: {s.Name}", def.Prefab, lastVisual, s.Spec));
                    var specEntry = e;
                    e.ModelNote = i =>
                    {
                        if (i < baseCount) return baseNote?.Invoke(i);
                        if (i >= specEntry.Models.Count) return null;
                        var info = ModuleSpecs.Get(specEntry.Models[i].Spec);
                        return info == null ? null
                            : $"<color={info.ColorHex}><b>선택: Lv3 특화 · {info.Name}</b></color>\n{info.Strength}\n<color={Muted}>약점: {info.Weakness}</color>";
                    };
                }
                entries.Add(e);
            }
            return entries;
        }

        private static IEnumerable<ModuleVariant> VariantsOf(ModuleType type)
        {
            if (type == ModuleType.Sonar)
            {
                yield return ModuleVariant.BowSonar;
                yield return ModuleVariant.TowedSonar;
                yield return ModuleVariant.HullSonar;
            }
            else if (type == ModuleType.AswLauncher)
            {
                yield return ModuleVariant.DepthChargeRack;
                yield return ModuleVariant.DepthChargeProjector;
            }
            else if (type == ModuleType.TorpedoTube)
                yield return ModuleVariant.TorpedoTubeSide;
        }

        private static string RarityName(Rarity r) => r switch
        {
            Rarity.Common => "일반",
            Rarity.Uncommon => $"<color={Good}>고급</color>",
            Rarity.Rare => "<color=#7fb8e0>희귀</color>",
            _ => "<color=#d09aff>영웅</color>",
        };

        // ------------------------------------------------------------ 호위함

        private static List<CodexEntry> Escorts()
        {
            var entries = new List<CodexEntry>();
            if (!ContentRegistry.AllowsEscorts) return entries;   // WWII 시험 전투는 호위함이 없다(패치 A 9.2)
            var roles = new List<EscortRole> { EscortRole.None };
            roles.AddRange(TaskForceEscortFormation.Roles);
            int maxTier = TaskForceEscortFormation.MaxUpgradeLevel;
            foreach (var role in roles)
            {
                string code = TaskForceEscortFormation.RoleCode(role);
                var e = new CodexEntry
                {
                    Id = $"escort_{code.ToLowerInvariant()}",
                    Title = TaskForceEscortFormation.RoleName(role),
                    Tag = $"<color=#{ColorUtility.ToHtmlStringRGB(TaskForceEscortFormation.RoleColor(role))}>{code}</color>  ·  {TaskForceEscortFormation.RoleShort(role)}  ·  아군 수상함",
                    Accent = TaskForceEscortFormation.RoleColor(role),
                    Roles = role switch
                    {
                        EscortRole.AirDefense => CodexRole.Air,
                        EscortRole.AntiSubmarine => CodexRole.Sub,
                        EscortRole.ElectronicWarfare => CodexRole.Air | CodexRole.Support,
                        _ => CodexRole.Surface,
                    },
                    Group = role switch
                    {
                        EscortRole.AirDefense => "방공",
                        EscortRole.AntiSubmarine => "대잠",
                        EscortRole.ElectronicWarfare => "전자전",
                        EscortRole.None => "기본",
                        _ => "수상 타격",
                    },
                };
                // 사양만(2026-10-27 사전 간략화)
                var sb = new StringBuilder();
                Row(sb, "획득", role == EscortRole.None
                    ? $"편대 배치 카드 · 최대 {TaskForceEscortFormation.MaxEscorts}척"
                    : "편대 강화 카드 · T0 → T3");
                Row(sb, "76mm", $"{EscortDefense.HeavyRange:0} m · {EscortDefense.HeavyInterval:0.0#}초");
                Row(sb, "기관포", $"{EscortDefense.LightRange:0} m · {EscortDefense.LightInterval:0.0#}초");
                string ability = role switch
                {
                    EscortRole.AirDefense => $"함대공 {EscortDefense.SamRange:0} m · CIWS {EscortDefense.CiwsRange:0} m(개량형)",
                    EscortRole.AntiSubmarine => "대잠 헬기 · 경어뢰 · 대잠 로켓(T3)",
                    EscortRole.ElectronicWarfare => $"교란 {EscortDefense.JamRange:0} m · 미사일 1발",
                    EscortRole.SurfaceStrike => $"대함 미사일(고정 발사관) {EscortDefense.StrikeRange:0} m · 발사관당 1발",
                    _ => null,
                };
                if (ability != null) Row(sb, "역할 무장", ability);
                e.Ranges.Add(new CodexRange("76mm", 0f, EscortDefense.HeavyRange));
                e.Ranges.Add(new CodexRange("기관포", 0f, EscortDefense.LightRange));
                switch (role)
                {
                    case EscortRole.AirDefense: e.Ranges.Add(new CodexRange("함대공", 0f, EscortDefense.SamRange)); break;
                    case EscortRole.AntiSubmarine: e.Ranges.Add(new CodexRange("헬기", 0f, EscortHelideck.SubRange)); break;
                    case EscortRole.ElectronicWarfare: e.Ranges.Add(new CodexRange("교란", 0f, EscortDefense.JamRange)); break;
                    case EscortRole.SurfaceStrike: e.Ranges.Add(new CodexRange("대함", 0f, EscortDefense.StrikeRange)); break;
                }
                var escortRole = role;
                e.ModelNote = t => t < 0 ? null
                    : $"<color={Good}><b>선택: T{t}</b></color>  {TaskForceEscortFormation.TierDescription(escortRole, t)} · 선체 {TaskForceEscortFormation.MaxHullFor(t):0}" +
                      (t > 0 ? $" <color={Muted}>(T{t - 1} 대비 +{TaskForceEscortFormation.MaxHullFor(t) - TaskForceEscortFormation.MaxHullFor(t - 1):0})</color>" : "");
                sb.AppendLine().AppendLine($"<color={Good}><b>개량 단계</b></color>");
                int tiers = role == EscortRole.None ? 0 : maxTier;
                for (int t = 0; t <= tiers; t++)
                    Row(sb, $"T{t}", $"{TaskForceEscortFormation.TierDescription(role, t)} · 선체 {TaskForceEscortFormation.MaxHullFor(t):0}");
                sb.AppendLine();
                Row(sb, "피격 우선도", $"{TaskForceEscortFormation.EscortTargetPriority:0.#} · 최대 {TaskForceEscortFormation.EscortMaxAttackers}척");
                Row(sb, "전투 불능", $"{TaskForceEscortFormation.RecoverSeconds:0}초 뒤 선체 {TaskForceEscortFormation.RecoverHull * 100f:0}% 복귀");
                e.Body = sb.ToString().TrimEnd();

                if (role == EscortRole.None)
                {
                    var prefab = Resources.Load<GameObject>("TaskForce/Escorts/ESC_PB_T0") ?? Resources.Load<GameObject>("TaskForce/Escorts/ESC_STK_T0");
                    e.Models.Add(new CodexModel("T0", prefab));
                }
                else
                    for (int t = 0; t <= maxTier; t++)
                        e.Models.Add(new CodexModel($"T{t}", Resources.Load<GameObject>($"TaskForce/Escorts/ESC_{code}_T{t}")));
                entries.Add(e);
            }
            return entries;
        }

        // ------------------------------------------------------------ 적

        /// <summary>스테이지 웨이브(등장 순서)와 보스 함재기에서 모은 적과, 적마다 등장한 스테이지.</summary>
        public static List<(EnemyDefinition def, string where)> CollectEnemies()
        {
            var order = new List<EnemyDefinition>();
            var where = new Dictionary<EnemyDefinition, SortedSet<int>>();
            var notes = new Dictionary<EnemyDefinition, string>();
            void Add(EnemyDefinition d, int stage, string note = null)
            {
                if (d == null) return;
                if (!where.TryGetValue(d, out var set)) { set = new SortedSet<int>(); where[d] = set; order.Add(d); }
                set.Add(stage);
                if (note != null && !notes.ContainsKey(d)) notes[d] = note;
            }
            var director = Object.FindFirstObjectByType<StageDirector>(FindObjectsInactive.Include);
            if (director != null && director.Stages != null)
                for (int s = 0; s < director.Stages.Count; s++)
                {
                    var set = director.Stages[s];
                    if (set == null) continue;
                    // 밤 구간 적(2026-11-19 낮과 밤)
                    foreach (var entry in set.NightEntries) Add(entry.Enemy, s + 1, "밤");
                    foreach (var round in set.Rounds)
                    {
                        if (round.Entries != null) foreach (var entry in round.Entries) Add(entry.Enemy, s + 1);
                        Add(round.Escort, s + 1, "보스 호위");
                        if (round.Boss == null) continue;
                        Add(round.Boss, s + 1, "보스");
                        Add(round.Boss.LaunchedDrone, s + 1, "보스 함재기");
                        Add(round.Boss.LaunchedRecon, s + 1, "보스 함재기");
                        Add(round.Boss.LaunchedFighter, s + 1, "보스 함재기");
                    }
                }
            var result = new List<(EnemyDefinition, string)>();
            foreach (var d in order)
            {
                if (!ContentRegistry.Allows(d)) continue;   // 다른 규칙 집합의 적
                string stages = "스테이지 " + string.Join(", ", where[d]);
                result.Add((d, notes.TryGetValue(d, out var n) ? $"{stages} ({n})" : stages));
            }
            return result;
        }

        private static List<CodexEntry> Enemies()
        {
            var entries = new List<CodexEntry>();
            foreach (var (def, where) in CollectEnemies())
            {
                string rank = def.Rank switch
                {
                    EnemyRank.Elite => $"<color={Elite}>엘리트</color>",
                    EnemyRank.Boss => $"<color={Boss}>보스</color>",
                    _ => "일반",
                };
                var e = new CodexEntry
                {
                    Id = def.Id,
                    Title = def.DisplayName,
                    Tag = $"{rank}  ·  {CategoryName(def)}  ·  {where}",
                    Accent = def.Rank == EnemyRank.Boss ? new Color(1f, 0.42f, 0.35f)
                        : def.Rank == EnemyRank.Elite ? new Color(0.95f, 0.64f, 0.23f) : new Color(0.85f, 0.9f, 0.92f),
                    Roles = CounterRoles(def),
                    Group = def.Rank == Game.Data.EnemyRank.Boss ? "보스"
                          : def.Kind == Game.Combat.TargetKind.Submarine ? "잠수"
                          : def.Kind == Game.Combat.TargetKind.Aircraft ? "항공" : "수상",
                };
                if (def.PreferredRange > 0f) e.Ranges.Add(new CodexRange("교전", 0f, def.PreferredRange));
                // 사양만(2026-10-27 사전 간략화) — 설명·대응 문단 없이 수치와 관련 무장 링크
                var sb = new StringBuilder();
                Row(sb, "체력", $"{def.MaxHp:0}");
                Row(sb, "속력", $"{def.MoveSpeed:0.#} m/s ({def.MoveSpeed * Knots:0}노트) · 선회 {def.TurnRateDegPerSec:0}°/초");
                if (def.PreferredRange > 0f) Row(sb, "교전 거리", $"{def.PreferredRange:0} m");
                if (def.AttackDamage > 0f)
                {
                    string salvo = def.SalvoSize > 1 ? $" × {def.SalvoSize}발" : "";
                    Row(sb, "공격", def.AttackCooldown > 0f
                        ? $"피해 {def.AttackDamage:0.#}{salvo} · {def.AttackCooldown:0.#}초마다"
                        : $"피해 {def.AttackDamage:0.#} (충돌)");
                }
                else Row(sb, "공격", "없음");
                if (def.MissilePrefab != null) Row(sb, "무장", "대함미사일");
                if (def.Kind == Game.Combat.TargetKind.Submarine) Row(sb, "잠항", $"탐지 뒤 {def.RevealDuration:0}초 노출");
                Row(sb, "경험치", def.XpReward > 0 ? $"{def.XpReward}" : "없음");
                if (def.MaxAlive > 0) Row(sb, "동시 최대", $"{def.MaxAlive}척");
                CounterLinks(sb, def);
                e.Body = sb.ToString().TrimEnd();
                e.Models.Add(new CodexModel("모델", def.Prefab));
                entries.Add(e);
            }
            return entries;
        }

        private static string CategoryName(EnemyDefinition def) => def.Category switch
        {
            Game.Combat.TargetCategory.SmallSurface => "소형 수상함",
            Game.Combat.TargetCategory.MediumSurface => "중형 수상함",
            Game.Combat.TargetCategory.LargeSurface => "대형 수상함",
            Game.Combat.TargetCategory.Boss => "대형함",
            Game.Combat.TargetCategory.Submarine => "잠수함",
            Game.Combat.TargetCategory.Drone => "드론",
            Game.Combat.TargetCategory.Air => "항공기",
            _ => def.Kind switch
            {
                Game.Combat.TargetKind.Submarine => "잠수함",
                Game.Combat.TargetKind.Aircraft => "항공기",
                _ => "수상함",
            },
        };

        /// <summary>적의 대응 글(보스 막대·결과 화면이 쓴다). 없으면 null.</summary>
        public static string CounterTip(EnemyDefinition def) => def != null ? Lore(def).counter : null;

        /// <summary>적 행동 설명과 대응(수치는 데이터에서 따로 보여 주므로 여기엔 행동만 적는다).</summary>
        private static (string about, string counter) Lore(EnemyDefinition def) => def.Id switch
        {
            "ene_fastboat" => ("가장 흔한 적. 무리 지어 다가와 선회하며 포탑으로 점사한다. 하나하나는 약하지만 수로 밀어붙인다.",
                "기관포 · 76mm · 호위함 함포로 다가오기 전에 정리한다."),
            "ene_suicide_boat" => ("폭약을 실은 작고 매우 빠른 무인 보트. 멀리서는 지그재그로, 가까워지면 만나는 점을 향해 돌진해 함체에 닿는 순간 폭발한다(맞은 칸 모듈·선체 피해). 스스로 터지면 경험치가 없다.",
                "기관포 · 76mm로 접근 전에 격침하거나, 전령기·타로 진로를 비틀어 빗나가게 한다."),
            "ene_armored_boat" => ("선수와 옆면을 장갑으로 두른 돌격정. 고속정처럼 다가와 선회하며 쌍열 기관포로 점사하지만 훨씬 단단하고 느리다.",
                "76mm 같은 한 방이 큰 무기로 잡고, 기관포만으로 상대하면 오래 붙어 있게 된다."),
            "ene_torpedo_boat" => ("양현에 고정식 어뢰관을 단 소형정. 거리를 두고 돌다가 사격 제원을 정하면(\"어뢰 준비\" · 경고음) 뱃머리를 만나는 점으로 돌려 어뢰를 쏜다. 너무 가까우면 쏘지 않는다.",
                "경고가 뜨면 전령기를 한 칸 바꾸거나 타를 써서 빗나가게 한다. 수면 위에 보이므로 경고 전에 격침하면 막을 수 있다. 연막은 제원을 취소시킨다."),
            "ene_artillery_boat" => ("큰 선수 함포를 단 지원정. 기관포 · 76mm 사거리 밖에서 천천히 돌며 곡사 포격을 한다. 포탄이 날아가는 동안 착탄점 수면에 붉은 경고 원이 차오른다.",
                "경고 원을 보고 침로·속력을 바꾸면 빗나간다. 유도로켓 · VLS로 먼 거리에서 잡거나, 다가가면 느려서 쉽게 따라잡힌다."),
            "ene_repair_boat" => ("크레인을 단 수리 지원정. 공격하지 않고 다친 아군 곁에 붙어 초록 빔으로 선체를 고친다(보스는 못 고친다). 가까이 오면 물러난다.",
                "놔두면 엘리트와 포격정이 계속 살아난다 — 초록 빔이 보이면 먼저 격침한다."),
            "ene_minelayer" => ("레일과 투하 슈트에 기뢰를 실은 부설정. 함선 진로 앞쪽 옆을 나란히 달리며 부유 기뢰를 뿌린다. 기뢰는 잠시 뒤 붉은 불이 빠르게 깜빡이며 작동하고, 함체가 닿으면 터진다.",
                "진로를 바꾸거나, 기관포 · 76mm로 기뢰를 쏘아 없앤다(기뢰는 경험치가 없다). 부설정을 먼저 잡으면 더 깔리지 않는다."),
            "ene_missileboat" => ("거리를 두고 선회하며 팝업 궤적 대함미사일을 연발로 쏜다. 엘리트라 단단하고 동시에 나오는 수가 제한된다.",
                "미사일은 CIWS · 함대공 · 기만체(Q) · 재밍(E)으로, 본체는 유도로켓 · VLS로 먼 거리에서."),
            "ene_submarine" => ("잠항한 채 선회하다 사격 제원을 정하면(물거품 · 경고음 · \"어뢰 준비\") 잠시 뒤 그 순간의 침로·속력으로 만나는 점에 직선 어뢰를 쏜다. 너무 가까우면 쏘지 않는다.",
                "경고가 뜨면 전령기를 한 칸 바꾸거나 타를 써서 빗나가게 한다. 연막은 제원을 취소시킨다. 소나로 찾고 폭뢰 · 헬기 · 대잠 호위함으로 잡는다."),
            "ene_cruise_submarine" => ("먼 거리에서 천천히 선회하며 주기적으로 잠망경을 올려 부상, 대함 순항미사일을 한 발 쏘고 잠시 드러난 뒤 다시 잠항한다. 어뢰는 없다.",
                "드러난 순간 VLS · 유도로켓으로 노린다. 미사일은 CIWS · 기만체 · 재밍으로 막는다."),
            "ene_pcc_corvette" => ("함포 4문(함수 2 · 함미 2)이 각자 선회해 넷 다 향할 때만 일제사격한다. 함수 · 함미 정면은 포가 돌지 못하는 사각. 체력이 절반이 되면 한 번 전속 회피한다.",
                "함수나 함미 쪽에서 교전하면 일제사격이 줄어든다. 연막 중에는 사격을 멈춘다."),
            "ene_drone" => ("낮게 날아와 가까워지면 급강하해 들이받는다(맞은 자리 모듈 피해). 기만체 · 재밍에 속지 않는다.",
                "기관포 · CIWS · 함대공. 편대로 오면 대공 무기를 나눠 맡게 배치한다."),
            "ene_fighter" => ("높이 접근한 뒤 낮게 내려와 기총 소사, 머리 위를 지나쳐 급상승 이탈했다가 다시 진입하기를 되풀이한다.",
                "저공 진입 때 기관포 · CIWS, 이탈해 멀어질 때 함대공 · 76mm."),
            "ene_recon" => ("공격하지 않고 기관포 사거리 밖을 높이 돈다. 살아 있는 동안 모든 적의 재장전이 빨라진다.",
                "76mm · 함대공으로 먼저 떨어뜨린다."),
            "ene_boss" => ("스테이지 1의 적 기함. 좌우 현측에 미사일 발사관이 한 묶음씩 있다. 살아 있는 발사관 쪽 뱃전을 기함 쪽으로 돌려 세운 뒤, 붉은 부채꼴로 1.5초 예고하고 그 현측에서만 4발을 일제사격한다. 쏜 직후 3초는 재장전 중 — 금색 부채꼴 안에서 쏘면 열린 발사관을 노린다(부위 피해 1.5배). 발사관을 다 잃으면 함포로 붙어 온다.",
                "예고 중 불 들어온 발사관을 부수면 사격이 취소된다. 한쪽 발사관을 부쉈다면 그 부서진 쪽 정횡에 붙어 따라가라 — 살아 있는 현측을 끝내 들이밀지 못한다. 제자리에서는 기만체 · CIWS로 일제사격을 막는다."),
            "ene_boss_corvette" => ("스테이지 2의 적 기함. 좁은 수로 끝 적 군항에 숨어 있다가 기함이 만에 들어서면 호위정과 함께 출항한다(안벽 양 끝에 해안포대). 선수·선미 76mm 함포, 중앙 경사 미사일 발사대, 좌우 어뢰 발사관을 갖춘 현대화 초계함. 거리를 오가며 공격이 바뀐다: 멀면 마주 보는 현측 발사대에서 대함미사일 2발이 두 방위로 돌아 들어오고, 중간 거리에서는 두 함포가 번갈아 예고 사격(수면의 붉은 경고 원), 가까우면 현측 발사관 붉은 등이 깜빡인 뒤 어뢰 2발. 체력 절반 아래부터 더 빨라지고 어뢰 뒤에 함포가 이어진다.",
                "미사일은 여러 방향을 덮는 CIWS · 기만체로. 경고 원은 조함으로 비키고, 어뢰는 등이 깜빡이는 동안 침로나 속력을 바꾸면 빗나간다 — 소나 없이도 수면 항적이 보인다. 현측 정면에 오래 머물지 않는다."),
            "ene_light_wig" => ("스테이지 4. 수면 몇 미터 위를 스치듯 나는 소형 위그선. 떼로 다가와 기관포를 소사하고 지나친 뒤 다시 돌아온다. 수면 비행 중이라 어뢰 · 기뢰 · 곡사포가 통하지 않고 레이더에 늦게 잡힌다.",
                "기관포 · CIWS · 함대공으로 떼를 끊는다. 대함 유도탄(VLS · 유도로켓)도 노린다."),
            "ene_assault_wig" => ("스테이지 4. 오를료노크를 닮은 강습 위그선. 기함 근처에 내려앉아 기수를 옆으로 열고 자폭 보트 2척을 내린 뒤 다시 떠난다.",
                "내려앉은 동안은 수상함이라 모든 대함 무기가 통한다 — 보트가 나오기 전에 집중 사격."),
            "ene_hovercraft" => ("스테이지 4. 느리고 단단한 공기부양 상륙정. 멀리서 돌며 로켓 6발을 한꺼번에 쏟는다(수면의 경고 원). 수면 위에 떠 있어 기뢰가 닿지 않는다.",
                "경고 원 밖으로 침로를 틀고, 함포 · 곡사포 · 미사일로 오래 두드린다."),
            "ene_hydrofoil" => ("스테이지 4. 달릴수록 선체가 수중익 위로 떠오르는 고속 미사일정. 모스킷 대함미사일 2발을 쏜다.",
                "CIWS · 기만체로 미사일을 막고 빠른 선체는 76mm · 기관포로."),
            "ene_missile_corvette" => ("스테이지 4 엘리트. 타란툴급을 닮은 미사일 초계함. 모스킷 2발과 선수포 점사, 함미 근접방어포가 아군 유도탄을 쏘아 떨어뜨린다.",
                "기만체 · 재밍으로 미사일을 흘리고 함포로 먼저 격침. 유도탄은 요격당하기 쉽다."),
            "ene_platform_battery" => ("스테이지 4. 유전 플랫폼 갑판 가장자리의 고정 포대. 발사관을 들어 올린 뒤 대함미사일 2발, 근접방어포가 아군 유도탄을 요격한다. 부서지면 플랫폼 아래 수면에 불타는 기름띠가 번진다.",
                "곡사포 · 76mm로 멀리서 부수고 기름띠 안으로 들어가지 않는다."),
            "ene_boss4" => ("1챕터 최종 보스. 소련 룬급 미사일 위그선 — 엔진 8기, 등 위 모스킷 발사관 6기, 꼬리 기관포탑. 기함 둘레를 돌지 않고 수면에 붉은 통과선을 띄운 뒤 고속으로 가로지른다 — 통과마다 모스킷 미사일 · 폭격(기함 위로 폭탄 줄) · 로켓 일제사격이 번갈아 오고, 멀리 돌 때는 원거리 대함 미사일을 쏜다. 기함 옆을 지나간 뒤 3초 동안은 기함 쪽 엔진이 금색으로 열린다(그 엔진에 맞은 피해 1.5배 · 우리 무장이 그쪽을 겨눔). 체력이 65%까지 줄면 보급 바지선(체력 240)이 나타나고 그 옆에 내려앉아 재장전한다(그동안 수상함 · 피해 1.5배). 끝내 엔진이 꺼지면 수면을 활주하며 들이받는다.",
                "통과선이 뜨면 화력을 모으고 미사일 요격 준비, 폭격 · 로켓은 붉은 선 · 원에서 옆으로 비킨다. 멀리 나가면 [Z] 추적으로 따라 본다. 통과 직후 금색 엔진을 노리고, 엔진 5기를 부수면 다시 뜨지 못한다. 바지선을 미리 부수면 더는 재장전하지 못한다(모스킷 통과 → 폭격 통과). 재장전 착수 때 어뢰 · 곡사포 · 함포를 몰아 쓴다."),
            "ene_usv" => ("스테이지 3. 사람이 타지 않는 공격정. 고속정보다 빠르고 조금 단단하며 떼로 몰려와 선수 기관포를 점사한다.",
                "기관포 · CIWS로 쓸어 낸다. 무리로 오므로 여러 방향을 덮는 배치가 유리하다."),
            "ene_ew_corvette" => ("스테이지 3 엘리트. 방해 안테나로 전파를 교란해, 60m 안에 있는 동안 레이더 탐지 거리를 25% 줄인다(육안 거리는 그대로). 선수포로 견제한다.",
                "가장 먼저 잡을 표적. 격침하면 바로 풀린다. 탐지가 줄면 멀리서 오는 미사일·잠수함 대응이 늦어진다."),
            "ene_aa_frigate" => ("스테이지 3 엘리트. 함미 근접방어포가 28m 안의 유도탄(VLS · 유도로켓 · 함대공)을 예광탄으로 쏘아 떨어뜨린다 — 근처 다른 적을 노린 유도탄도 막는다.",
                "미사일 위주라면 함포로 먼저 잡는다. 근접방어포는 점사 뒤 1.2초 쉬므로 여러 발을 몰아 쏘면 뚫린다."),
            "ene_attack_submarine" => ("스테이지 3 엘리트 잠수함. 어뢰 잠수함보다 단단하고 자주 쏜다(예고 뒤 직선 어뢰).",
                "소나 · 대잠 헬기로 찾고 폭뢰 · 대잠 호위함으로. 어뢰는 예고 동안 침로 · 속력을 바꿔 피한다."),
            // WWII 시험 전투(패치 B)
            "ww2_enemy_fast_gunboat" => ("무리 지어 다가와 선회하며 갑판 기관포로 점사하는 소형 포함. 하나하나는 약하다.",
                "양용포 · 4연장 대공포(가까운 경수상)로 정리한다. 어뢰를 쓰기엔 작고 빠르다."),
            "ww2_enemy_gunboat" => ("큰 선수포를 단 포격함. 멀리서 돌며 곡사로 쏘고, 포탄이 날아가는 동안 착탄점에 붉은 원이 차오른다.",
                "원을 보고 침로 · 속력을 바꾼다. 느리고 곧게 돌므로 현측 어뢰의 좋은 표적이다 — 앞을 내다보고 쏜다."),
            "ww2_enemy_torpedo_bomber" => ("현측으로 돌아 들어와 낮게 깔린 뒤 직진 어뢰 한 발을 떨어뜨리는 뇌격기. 방향을 정하면 수면에 떨어질 지점(원)과 어뢰 경로(주황 선)가 보이고 그 방향은 바뀌지 않는다.",
                "주황 선이 뜨면 전령기를 바꾸거나 선과 나란히 돈다. 투하 전에 격추하면 어뢰가 없다 — 4연장 대공포 · 양용포가 진입하는 기체를 먼저 노린다."),
            "ww2_enemy_dive_bomber" => ("높이 와서 기함 위에서 급강하해 폭탄 한 발을 떨어뜨린다. 강하를 시작하면 떨어질 자리에 붉은 원이 차오른다.",
                "원이 뜨면 원 밖으로 빠진다. 강하하는 동안 낮게 내려오므로 대공포가 잡을 기회다 — 투하 전에 격추하면 폭탄이 없다."),
            "ww2_boss_gunnery_cruiser" => ("임시 포격 보스(적 순양함, 회색 실루엣). 둘레를 돌며 주포 일제 사격 — 1단계는 침로를 따라 앞뒤로 늘어선 협차, 체력 절반부터 좌우 두 줄로 더 자주. 가까우면 부포가 점사한다.",
                "붉은 원은 속력(1단계) · 타(2단계)로 빠져나간다. 큰 선체라 현측 어뢰 일제 발사가 잘 맞는다 — 보스 침로 앞을 노린다."),
            "ene_boss2" => ("스테이지 3의 적 기함(항공전함). 앞은 2연장 주포 2기, 가운데 함교와 양현 기관포, 뒤는 비행갑판(가장자리 대공포 6기 · 드론 엘리베이터)과 함미 램프. 체력에 따라: 현측 기관포 점사와 가까이 오면 빠른 주포 직사 → 엘리베이터에서 자폭 드론 2기씩 3번 → 함미 램프를 열고 자폭 보트까지. 대공포가 내 미사일을 50% 확률로 떨어뜨린다(대공포가 부서질수록 낮아진다).",
                "주포 경고 원은 짧다 — 미리 침로를 틀어 둔다. 선미 ±45°는 주포 사각. 대공포를 먼저 부수면(현측에서 비행갑판 쪽을 쏜다) 미사일이 잘 들어간다. 내려간 엘리베이터는 현측이나 미사일로, 열린 함미는 뒤에서 노리면 드론·보트를 끊을 수 있다."),
            _ => (def.Kind switch
            {
                Game.Combat.TargetKind.Submarine => "잠항해 접근하는 잠수함.",
                Game.Combat.TargetKind.Aircraft => "하늘에서 접근하는 항공기.",
                _ => "적 수상함.",
            }, null),
        };

        /// <summary>표 한 줄: 항목 | 값(값이 길어 줄이 넘어가도 값 칸에 맞춘다).</summary>
        private static void Row(StringBuilder sb, string label, string value) => sb.AppendLine($"{label}{Column}<indent=34%>{value}</indent>");
    }
}
