using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Game.Core;
using Game.Data;
using Game.Modules;
using Game.Ship;

namespace Game.UI
{
    /// <summary>
    /// 사전 보강(2026-10-11 점검 C01~C04): 역할 필터 분류, 강화 단계 요약, 사거리 막대, 함께 쓰기·대응 무장 링크,
    /// "함정·용어" 탭(시작 함정 4종과 고유 스킬, 탐지·잠수함·사격각·탄약·손상 통제·교리·항로·다층 방어 용어).
    /// 링크는 본문의 &lt;link="항목 id"&gt; — 누르면 그 항목으로 이동한다(CodexUI).
    /// </summary>
    public static partial class CodexCatalog
    {
        private const string LinkColor = "#8fd8ff";

        /// <summary>본문 안 링크(누르면 그 항목으로).</summary>
        public static string Link(string id, string text) => $"<link=\"{id}\"><color={LinkColor}><u>{text}</u></color></link>";

        private static List<ModuleDefinition> s_modules;
        private static List<ModuleDefinition> Modules => s_modules ??= CollectModules();

        /// <summary>그 종류의 블록(사전에 있는 것) — 없으면 null.</summary>
        private static ModuleDefinition DefOf(ModuleType type)
        {
            foreach (var d in Modules) if (d.Type == type) return d;
            return null;
        }

        private static string LinkTo(ModuleType type)
        {
            var d = DefOf(type);
            return d != null ? Link(d.Id, d.DisplayName) : null;
        }

        // ------------------------------------------------------------ 역할 분류

        /// <summary>무장이 맡는 위협.</summary>
        public static CodexRole RolesOf(ModuleType t) => t switch
        {
            ModuleType.Autocannon or ModuleType.Nobong or ModuleType.NavalGun => CodexRole.Surface | CodexRole.Air,
            ModuleType.Howitzer or ModuleType.RamBow or ModuleType.MineRail or ModuleType.GuidedRocket => CodexRole.Surface,
            ModuleType.Vls => CodexRole.Surface | CodexRole.Air,
            ModuleType.SamLauncher or ModuleType.Ciws => CodexRole.Air,
            ModuleType.AswLauncher or ModuleType.TorpedoTube or ModuleType.Sonar => CodexRole.Sub,
            ModuleType.HelicopterDeck => CodexRole.Sub | CodexRole.Surface,
            ModuleType.Radar => CodexRole.Air | CodexRole.Surface | CodexRole.Support,
            ModuleType.DecoyLauncher or ModuleType.EwSuite => CodexRole.Air | CodexRole.Support,
            _ => CodexRole.Support,
        };

        /// <summary>적을 상대하는 데 필요한 역할(미사일을 쏘는 적은 대공도).</summary>
        /// <summary>무장 분류(겹치지 않음, 2026-11-22).</summary>
        public static string GroupOf(ModuleType t) => t switch
        {
            ModuleType.Autocannon or ModuleType.Nobong or ModuleType.NavalGun or ModuleType.Howitzer
                or ModuleType.Ww2DualPurposeGun or ModuleType.Ww2HeavyGun => "함포",
            ModuleType.Vls or ModuleType.GuidedRocket => "미사일",
            ModuleType.Ciws or ModuleType.SamLauncher or ModuleType.Ww2QuadAa => "방공",
            ModuleType.AswLauncher or ModuleType.TorpedoTube or ModuleType.Sonar or ModuleType.HelicopterDeck => "대잠",
            ModuleType.Radar or ModuleType.EwSuite or ModuleType.DecoyLauncher => "탐지·전자전",
            ModuleType.RamBow or ModuleType.MineRail or ModuleType.Ww2BroadsideTorpedo => "특수",
            _ => "지원",
        };

        /// <summary>쓰임새 배지(분류 줄 앞): 대공 · 대함 · 대잠.</summary>
        public static string RoleBadges(CodexRole r)
        {
            var parts = new List<string>();
            if ((r & CodexRole.Air) != 0) parts.Add("<color=#7fd4ff>대공</color>");
            if ((r & CodexRole.Surface) != 0) parts.Add("<color=#ffb36a>대함</color>");
            if ((r & CodexRole.Sub) != 0) parts.Add("<color=#9ae6c8>대잠</color>");
            return parts.Count > 0 ? $"[{string.Join("·", parts)}]  " : "";
        }

        private static CodexRole CounterRoles(EnemyDefinition def)
        {
            var r = def.Kind switch
            {
                Game.Combat.TargetKind.Submarine => CodexRole.Sub,
                Game.Combat.TargetKind.Aircraft => CodexRole.Air,
                _ => CodexRole.Surface,
            };
            if (def.MissilePrefab != null) r |= CodexRole.Air;
            return r;
        }

        // ------------------------------------------------------------ 사거리 막대

        private static void AddRanges(CodexEntry e, ModuleDefinition def)
        {
            var s = def.Stats;
            switch (def.Type)
            {
                case ModuleType.Autocannon:
                case ModuleType.NavalGun:
                case ModuleType.GuidedRocket:
                case ModuleType.Vls:
                case ModuleType.SamLauncher:
                case ModuleType.Howitzer:
                case ModuleType.TorpedoTube:
                    e.Ranges.Add(new CodexRange("교전", s.MinRange, s.Range));
                    break;
                case ModuleType.Nobong:
                    e.Ranges.Add(new CodexRange("수상", s.MinRange, s.Range));
                    e.Ranges.Add(new CodexRange("대공", 0f, s.Range * 0.7f));
                    break;
                case ModuleType.Ciws: e.Ranges.Add(new CodexRange("요격", 0f, s.Range)); break;
                case ModuleType.AswLauncher: e.Ranges.Add(new CodexRange("대잠", 0f, s.Range)); break;
                case ModuleType.MineRail: e.Ranges.Add(new CodexRange("뒤쪽", 0f, 30f)); break;
                case ModuleType.RamBow: e.Ranges.Add(new CodexRange("앞", 0f, 2.4f)); break;
                case ModuleType.EwSuite: e.Ranges.Add(new CodexRange("재밍", 0f, s.Range)); break;
                case ModuleType.Radar:
                case ModuleType.Bridge: e.Ranges.Add(new CodexRange("탐지", 0f, s.DetectionRange)); break;
                case ModuleType.Sonar: e.Ranges.Add(new CodexRange("잠수함", 0f, s.DetectionRange)); break;
            }
        }

        // ------------------------------------------------------------ 강화 단계 요약

        /// <summary>외형 visual(0 = 기본)을 고를 때 본문 위 요약: 기본이면 안내, 아니면 바로 앞 단계 대비 변화(마지막 외형이 남은 단계를 맡으면 그 단계들까지).</summary>
        private static string StageNote(ModuleDefinition def, int visual, int toLevel, string label)
        {
            if (visual <= 0)
                return $"<color={Key}><b>선택: 기본형</b></color>  <color={Muted}>아래 표가 기본 수치 · 같은 블록 카드를 그 위에 놓으면 단계가 오른다</color>";
            var sb = new StringBuilder($"<color={Good}><b>선택: {label}</b></color>  <color={Muted}>(바로 앞 단계 대비)</color>");
            int from = visual - 1;
            for (int l = from; l < Mathf.Max(toLevel, visual); l++)
            {
                if (toLevel - from > 1) sb.Append($"\n<b>{(l == 0 ? "기본" : ModuleUpgrades.Roman(l))} → {ModuleUpgrades.Roman(l + 1)}</b>");
                foreach (var line in ModuleCardText.UpgradeDiff(def, l, l + 1, 6).Split('\n'))
                    if (!string.IsNullOrWhiteSpace(line)) sb.Append("\n   " + line.Trim());
            }
            return sb.ToString();
        }

        // ------------------------------------------------------------ 함께 쓰기 · 대응 무장

        private static readonly Dictionary<ModuleType, (ModuleType with, string why)[]> Synergies = new()
        {
            [ModuleType.Autocannon] = new[] { (ModuleType.Magazine, "2칸 안이면 발사 간격 −25% · 탄 +50%"), (ModuleType.TurboIntake, "항해 중 포 피해 증가"), (ModuleType.Ciws, "근접 방어를 겹친다") },
            [ModuleType.NavalGun] = new[] { (ModuleType.Magazine, "2칸 안이면 발사 간격 −25% · 탄 +50%"), (ModuleType.Radar, "34 m 끝까지 일찍 잡는다"), (ModuleType.TurboIntake, "항해 중 포 피해 증가") },
            [ModuleType.Nobong] = new[] { (ModuleType.Radar, "자체 센서가 없어 레이더 표적만 쏜다"), (ModuleType.Ciws, "드론·항공기 근접 방어") },
            [ModuleType.Howitzer] = new[] { (ModuleType.Radar, "44 m 사거리는 전용 레이더(52 m)가 있어야 다 쓴다"), (ModuleType.NavalGun, "가까운 적은 함포로") },
            [ModuleType.GuidedRocket] = new[] { (ModuleType.Radar, "먼 표적을 먼저 잡는다"), (ModuleType.Magazine, "발사 간격만 지원"), (ModuleType.ReconDroneBay, "약점 표시한 큰 적에 집중") },
            [ModuleType.Vls] = new[] { (ModuleType.Radar, "48 m 끝까지 쓰려면 전용 레이더"), (ModuleType.ReconDroneBay, "약점 표시 · 숨은 적 드러냄"), (ModuleType.Bridge, "미사일 구축함 함교: 사거리 +15% · 발사 간격 −25%") },
            [ModuleType.SamLauncher] = new[] { (ModuleType.Radar, "멀리서 먼저 잡는다"), (ModuleType.Ciws, "뚫고 온 미사일 최종 방어"), (ModuleType.EmergencyShield, "뚫린 한 방 뒤 피해 감소") },
            [ModuleType.Ciws] = new[] { (ModuleType.SamLauncher, "바깥에서 먼저 요격"), (ModuleType.DecoyLauncher, "기만체로 들어오는 수를 줄인다"), (ModuleType.EwSuite, "재밍으로 빗나가게") },
            [ModuleType.AswLauncher] = new[] { (ModuleType.Sonar, "잠수함을 드러내야 쏜다"), (ModuleType.HelicopterDeck, "헬기가 접촉을 확정한다") },
            [ModuleType.TorpedoTube] = new[] { (ModuleType.Sonar, "소나 접촉 쪽으로 쏜다"), (ModuleType.HelicopterDeck, "헬기 접촉 확정") },
            [ModuleType.Sonar] = new[] { (ModuleType.AswLauncher, "드러난 잠수함 타격"), (ModuleType.TorpedoTube, "먼 잠수함 추적 어뢰"), (ModuleType.HelicopterDeck, "넓게 찾기") },
            [ModuleType.HelicopterDeck] = new[] { (ModuleType.Sonar, "함 주변 탐지"), (ModuleType.AswLauncher, "가까운 잠수함 마무리") },
            [ModuleType.Radar] = new[] { (ModuleType.Vls, "사거리 끝까지"), (ModuleType.SamLauncher, "먼 미사일 요격"), (ModuleType.NavalGun, "먼 수상함") },
            [ModuleType.DecoyLauncher] = new[] { (ModuleType.Ciws, "남은 미사일 최종 방어"), (ModuleType.EwSuite, "유인과 교란을 함께") },
            [ModuleType.EwSuite] = new[] { (ModuleType.DecoyLauncher, "유인과 교란을 함께"), (ModuleType.Ciws, "남은 미사일 최종 방어") },
            [ModuleType.Magazine] = new[] { (ModuleType.Autocannon, "붙이면 빠르지만 유폭 때 함께 잃는다"), (ModuleType.NavalGun, "붙이면 빠르지만 유폭 때 함께 잃는다"), (ModuleType.RepairBay, "옆 손상통제반이 유폭 피해를 줄인다") },
            [ModuleType.RepairBay] = new[] { (ModuleType.Magazine, "옆 탄약고 유폭 피해 감소"), (ModuleType.Bridge, "함교의 자동 회복·응급 수리를 키운다") },
            [ModuleType.TurboIntake] = new[] { (ModuleType.RamBow, "속력이 곧 충돌 피해"), (ModuleType.Autocannon, "항해 중 포 피해 증가"), (ModuleType.NavalGun, "항해 중 포 피해 증가") },
            [ModuleType.FleetRelay] = new[] { (ModuleType.Vls, "보급선이 탄약을 전량 채운다"), (ModuleType.RepairBay, "보급선이 부서진 블록을 되살린다"), (ModuleType.Autocannon, "고속정이 근접 적을 함께 쏜다") },
            [ModuleType.FireSupport] = new[] { (ModuleType.Radar, "멀리 몰린 적을 드러내야 포격한다"), (ModuleType.ReconDroneBay, "약점 표시한 적에 포격이 더 아프다") },
            [ModuleType.ReconDroneBay] = new[] { (ModuleType.AswLauncher, "드러난 잠수함에 폭뢰"), (ModuleType.Vls, "약점 표시한 큰 적 집중 타격"), (ModuleType.FireSupport, "몰린 적 포격") },
            [ModuleType.EmergencyShield] = new[] { (ModuleType.RepairBay, "버틴 뒤 수리로 회복"), (ModuleType.Ciws, "큰 한 방을 줄이고 남은 미사일 요격") },
            [ModuleType.RamBow] = new[] { (ModuleType.TurboIntake, "속력이 곧 충돌 피해") },
            [ModuleType.MineRail] = new[] { (ModuleType.TurboIntake, "빠르게 달리며 쫓는 적 앞에 뿌린다") },
            [ModuleType.Bridge] = new[] { (ModuleType.RepairBay, "손상통제반마다 회복 상한·속도·응급 수리 +1") },
        };

        private static void Synergy(StringBuilder sb, ModuleType type)
        {
            if (!Synergies.TryGetValue(type, out var list)) return;
            var lines = new List<string>();
            foreach (var (with, why) in list)
                if (LinkTo(with) is { } link) lines.Add(link);   // 사전 간략화(2026-10-27): 이유 설명 없이 링크만
            if (lines.Count == 0) return;
            sb.AppendLine().AppendLine($"<color={Key}><b>함께 쓰기</b></color>");
            sb.AppendLine(string.Join("  ·  ", lines));
        }

        /// <summary>적 본문 끝: 대응에 쓰는 무장(누르면 그 무장으로).</summary>
        private static void CounterLinks(StringBuilder sb, EnemyDefinition def)
        {
            var types = new List<ModuleType>();
            void Add(params ModuleType[] ts) { foreach (var t in ts) if (!types.Contains(t)) types.Add(t); }
            if (def.Kind == Game.Combat.TargetKind.Submarine) Add(ModuleType.Sonar, ModuleType.AswLauncher, ModuleType.TorpedoTube, ModuleType.HelicopterDeck);
            else if (def.Kind == Game.Combat.TargetKind.Aircraft) Add(ModuleType.Ciws, ModuleType.SamLauncher, ModuleType.Nobong, ModuleType.Autocannon);
            else if (def.Category is Game.Combat.TargetCategory.LargeSurface or Game.Combat.TargetCategory.Boss or Game.Combat.TargetCategory.MediumSurface)
                Add(ModuleType.Vls, ModuleType.NavalGun, ModuleType.Howitzer);
            else Add(ModuleType.Autocannon, ModuleType.NavalGun, ModuleType.GuidedRocket);
            if (def.MissilePrefab != null) Add(ModuleType.Ciws, ModuleType.SamLauncher, ModuleType.DecoyLauncher, ModuleType.EwSuite);
            var links = new List<string>();
            foreach (var t in types) if (LinkTo(t) is { } l) links.Add(l);
            if (links.Count > 0) sb.AppendLine().AppendLine($"<color={Key}><b>관련 무장</b></color>").AppendLine(string.Join("  ·  ", links));
        }

        // ------------------------------------------------------------ 함정·용어

        private static List<CodexEntry> Guide()
        {
            var entries = new List<CodexEntry>();
            if (Ruleset.Active != null)
            {
                // WWII 시험 전투(패치 B): 그 규칙 집합의 함정 + WWII 규칙 한 장(현대 용어 — 미사일·CIWS·VLS — 는 빼다)
                foreach (var concept in Ruleset.Active.Hulls)
                    if (concept != null) entries.Add(ShipEntry(concept));
                entries.Add(Ww2RulesEntry());
                return entries;
            }
            foreach (var concept in StartingShipCatalog.All)
                if (concept != null) entries.Add(ShipEntry(concept));
            entries.AddRange(Terms());
            return entries;
        }

        /// <summary>WWII 시험 전투 규칙 요약(패치 B).</summary>
        private static CodexEntry Ww2RulesEntry()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"<color={Muted}>2차 세계대전 기술을 바탕으로 한 가상 해군. 유도 미사일 · CIWS · 헬기 · 기만체 · 재밍이 없다.</color>").AppendLine();
            Row(sb, "함포 · 대공포", "자동으로 쏜다. 포탑이 돌아야 쏘고, 함교 · 붙은 블록 방향은 가려서 못 쏜다. 탄이 날아가는 시간이 있다.");
            Row(sb, $"어뢰 [{Ww2Controls.BindingLabel(Ww2Control.TorpedoPort)}]/[{Ww2Controls.BindingLabel(Ww2Control.TorpedoStarboard)}]",
                "직접 쏜다 — 누르고 있으면 현측 사격각(정횡 ±30°)과 예상 경로, 떼면 일제 발사. 곧게만 가므로 적의 앞을 노린다. 재장전이 길다.");
            Row(sb, "공습", "뇌격기 · 급강하폭격기는 공격 방향을 정하면 수면에 예고(주황 선 · 붉은 원)를 띄운다. 그 뒤로는 방향을 바꾸지 않는다 — 보고 피한다. 투하 전에 격추하면 공격이 취소된다.");
            Row(sb, "능력", "응급 수리 · 연막 · 전속은 그대로. 연막 속에서는 적이 조준 공격을 하지 못한다.");
            Row(sb, "저장", "시험 전투는 저장하지 않는다. 현대 이어하기 기록 · 출격 기록 · 사전 발견은 따로 남는다.");
            return new CodexEntry
            {
                Id = "ww2_rules",
                Title = "WWII 시험 전투 규칙",
                Tag = "규칙 집합 ww2_v1  ·  패치 B",
                Accent = new Color(1f, 0.78f, 0.42f),
                Roles = CodexRole.Surface | CodexRole.Air,
                Group = "규칙",
                Body = sb.ToString().TrimEnd(),
            };
        }

        private static CodexEntry ShipEntry(StartingShipConcept c)
        {
            var (skill, summary, cooldown) = SignatureSkill.Describe(c.Kind);
            string key = GameSettings.BindingLabel(NavalControl.Signature);
            var e = new CodexEntry
            {
                Id = $"ship_{c.Id}",
                Title = c.Title,
                Tag = $"시작 함정  ·  고유 스킬 [{key}] {skill}",
                Accent = c.Color,
                Group = "시작 함정",
                Roles = c.Kind switch
                {
                    StartShipKind.Command => CodexRole.Air | CodexRole.Support,
                    StartShipKind.MissileDestroyer => CodexRole.Surface | CodexRole.Air,
                    StartShipKind.Assault => CodexRole.Surface,
                    _ => CodexRole.Sub | CodexRole.Surface,
                },
            };
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(c.Description)) sb.AppendLine($"<color={Muted}>{c.Description}</color>").AppendLine();
            if (!string.IsNullOrEmpty(c.StartSummary)) Row(sb, "시작 배치", c.StartSummary);
            string traits = Game.Ship.ShipClassTraits.Describe(c), roles = Game.Ship.ShipClassTraits.DescribeRoles(c.Kind);
            if (!string.IsNullOrEmpty(traits)) Row(sb, "함급 특성", traits.Replace("함급 특성: ", "") + " <color=#9fc4cc>(함교가 부서져도 유지)</color>");
            if (!string.IsNullOrEmpty(roles)) Row(sb, "카드", roles);
            Row(sb, $"고유 스킬 [{key}]", $"<b>{skill}</b> — {summary} · 재사용 {cooldown:0}초");
            if (c.InitialEscortCount > 0) Row(sb, "시작 편대", $"고속정 {c.InitialEscortCount}척");
            if (c.StartLoadout != null)
            {
                var counts = new Dictionary<ModuleDefinition, int>();
                var order = new List<ModuleDefinition>();
                foreach (var entry in c.StartLoadout.Entries)
                {
                    if (entry.Module == null) continue;
                    if (!counts.ContainsKey(entry.Module)) { counts[entry.Module] = 0; order.Add(entry.Module); }
                    counts[entry.Module]++;
                }
                var parts = new List<string>();
                foreach (var m in order) parts.Add(Link(m.Id, m.DisplayName) + (counts[m] > 1 ? $" ×{counts[m]}" : ""));
                if (parts.Count > 0) Row(sb, "시작 블록", string.Join(" · ", parts));
            }
            Row(sb, "모든 함정 공통", "응급 수리 1회 · 기만체 · 전속");
            e.Body = sb.ToString().TrimEnd();
            if (c.StartPreviewPrefab != null) e.Models.Add(new CodexModel("시작 배치", c.StartPreviewPrefab));
            return e;
        }

        private static CodexEntry Term(string id, string title, string tag, CodexRole roles, string body) => new()
        {
            Id = id,
            Title = title,
            Tag = $"용어  ·  {tag}",
            Accent = new Color(0.66f, 1f, 0.75f),
            Roles = roles,
            Group = "용어",
            Body = body,
        };

        private static IEnumerable<CodexEntry> Terms()
        {
            string K(NavalControl c) => $"<color={Key}>[{GameSettings.BindingLabel(c)}]</color>";
            var sb = new StringBuilder();

            sb.Clear();
            Row(sb, "<b>탐지됨</b>", $"레이더(함교 32 m · 전용 {LinkTo(ModuleType.Radar) ?? "레이더"} 52 m)나 근접 센서(24 m, 항상)에 잡힌 적. 화면 표식·레이더 화면에 나온다.");
            Row(sb, "<b>추적 중</b>", "무장이 표적으로 고른 적. 한꺼번에 추적하는 수는 레이더·사격통제 블록이 늘린다(동시 추적 +N).");
            Row(sb, "<b>발사 가능</b>", "넷 다 맞아야 쏜다 — ① 사거리 안(최소~최대) ② 사격각 안(선체 구조물을 맞히는 방향 제외) ③ 포신이 표적을 향함(조준 허용 오차) ④ 탄약 있음.");
            Row(sb, "예외", "CIWS는 자체 센서로 접근 미사일·항공기를 직접 잡는다. VLS(48 m)는 전용 레이더가 있어야 사거리 끝까지 쓴다.");
            yield return Term("term_detect", "탐지 · 추적 · 발사 가능", "센서", CodexRole.Air | CodexRole.Surface | CodexRole.Support, sb.ToString().TrimEnd());

            sb.Clear();
            Row(sb, "<b>잠항</b>", "보이지 않고 일반 무장으로 조준할 수 없다. 어뢰를 준비할 때 물거품·경고음이 난다.");
            Row(sb, "<b>드러남</b>", $"소나 핑·폭뢰·조기경보기·레이더망·조명탄 등에 잡히면 잠시 수면 표식이 생기고 모든 무장이 조준할 수 있다.");
            Row(sb, "<b>접촉 확정</b>", $"{LinkTo(ModuleType.Sonar) ?? "소나"}·{LinkTo(ModuleType.HelicopterDeck) ?? "헬기"} 디핑 소나가 위치를 잡은 상태 — 폭뢰·경어뢰·헬기가 잠항 중에도 그 위치를 공격한다.");
            Row(sb, "대응", $"{LinkTo(ModuleType.AswLauncher) ?? "폭뢰"} · {LinkTo(ModuleType.TorpedoTube) ?? "경어뢰"} · {Link("escort_asw", "대잠 호위함")} · 교리 '대잠'");
            yield return Term("term_sub", "잠수함: 드러남 · 접촉 확정", "대잠", CodexRole.Sub, sb.ToString().TrimEnd());

            sb.Clear();
            Row(sb, "<b>사격각</b>", "무기는 선체 구조물(함교·다른 블록)을 맞히는 방향으로 쏘지 않는다. 정비 화면에서 부채꼴로 보인다(설치 초록, 들고 있는 것 노랑).");
            Row(sb, "<b>사격 금지 구역</b>", "붉게 보이는 방향. 낮은 블록(탄약고·손상통제반·소나·기만체·폭뢰)은 가리지 않는다. 곡사포는 높은 포물선이라 금지 구역이 없다.");
            Row(sb, "<b>승강 거치대</b>", "정비 화면에서 E — 기관포·76mm(유도로켓은 3면 이상 막혔을 때)를 1.2 m 올려 가리지 않게 한다. 대신 내구 −25%.");
            yield return Term("term_firearc", "사격각 · 사격 금지 구역", "배치", CodexRole.Surface | CodexRole.Air, sb.ToString().TrimEnd());

            sb.Clear();
            Row(sb, "<b>조금씩 보급</b>", "탄창이 가득 차지 않았으면 간격마다 몇 발씩 채운다 — 남은 탄으로 계속 쏜다.");
            Row(sb, "<b>전량 재장전</b>", "CIWS는 비면 8초 동안 쏘지 못한다(3초 교전이 없고 절반 아래면 미리 재장전).");
            Row(sb, "<b>정비</b>", "레벨업 정비 화면에 들어가면 모든 무장이 가득 보급된다.");
            Row(sb, "<b>탄약고</b>", $"{LinkTo(ModuleType.Magazine) ?? "탄약고"} 2칸 안 기관포·76mm 발사 간격 −25% · 탄 +50%. 부서지면 유폭 — 붙은 블록과 선체가 함께 다친다.");
            yield return Term("term_ammo", "탄약 · 재장전 · 보급", "운용", CodexRole.Support, sb.ToString().TrimEnd());

            sb.Clear();
            Row(sb, "<b>자동 회복</b>", "함교가 선체를 0.5/초씩 50%까지 고친다. 맞은 뒤 3초 동안은 25%로 줄어든다.");
            Row(sb, $"<b>응급 수리 {K(NavalControl.Repair)}</b>", "선체 +30(상한 무시) · 부서지지 않은 모든 블록 최대 내구 40% 수리. 1회 + 손상통제반 수. 모자라면 40초마다 1회씩 다시 차고(스킬 회복 속도 카드가 줄인다), 보스를 격침하면 가득.");
            Row(sb, "<b>손상통제반</b>", $"{LinkTo(ModuleType.RepairBay) ?? "손상통제반"} 하나마다 회복 상한 +17%p(3개면 100%) · 속도 +50% · 응급 수리 +1회.");
            Row(sb, "그 밖", "레벨업마다 선체 8, 보스 뒤 보급 항로를 고르면 선체 40을 고친다.");
            yield return Term("term_damage", "손상 통제 · 응급 수리", "생존", CodexRole.Support, sb.ToString().TrimEnd());

            sb.Clear();
            sb.AppendLine($"<color={Muted}>첫 스테이지 보스를 격침한 뒤 한 번 고르고 그 판 동안 유지된다.</color>").AppendLine();
            Row(sb, "<b>방공</b>", "SAM 재장전 −15% · CIWS 포착 −30%");
            Row(sb, "<b>대잠</b>", "소나 확정 시간 −30% · 자동 핑 간격 −25%");
            Row(sb, "<b>포격</b>", "76mm 파편 범위 +25% · 기관포 점사 간격 −20%");
            yield return Term("term_doctrine", "작전 교리", "진행", CodexRole.Air | CodexRole.Sub | CodexRole.Surface, sb.ToString().TrimEnd());

            sb.Clear();
            sb.AppendLine($"<color={Muted}>보스를 격침하면 보상 카드 → 다음 해역으로 갈 항로를 고른다.</color>").AppendLine();
            Row(sb, "<b>보급 항로</b>", "선체 40 수리 · 적 편성 기본");
            Row(sb, "<b>위험 항로</b>", "적 등장·동시 수 +25% · 격침 경험치 +25%");
            Row(sb, "<b>임무 항로</b>", $"앞쪽에서 기다리는 보급선과 합류해 도착지까지 약 {Game.TaskForce.SupplyEscortMission.RouteLength:0}m 호위(수면의 금색 항로) — 성공: 선체 완전 수리 · 다시 뽑기 +1 · 정비 1회 / 실패(보급선 격침, 또는 {Game.TaskForce.SupplyEscortMission.EscortRange:0}m 넘게 {Game.TaskForce.SupplyEscortMission.LeashTime:0}초 이탈): 보상 없음");
            yield return Term("term_route", "항로 선택", "진행", CodexRole.Support, sb.ToString().TrimEnd());

            // 해역 차별화(점검 K04): 스테이지마다 해역이 정해져 있다
            sb.Clear();
            sb.AppendLine($"<color={Muted}>스테이지마다 바다가 다르다 — 섬·레이더·적 구성·정비 카드가 해역에 따라 바뀐다.</color>").AppendLine();
            foreach (var kind in new[] { Game.World.SeaKind.Archipelago, Game.World.SeaKind.Strait, Game.World.SeaKind.Open, Game.World.SeaKind.InlandSea })
            {
                var sea = Game.World.SeaRegion.For(kind);
                Row(sb, $"<b>{sea.Title}</b>", sea.Tactics);
            }
            Row(sb, "<b>해안포대</b>", "섬·기슭 물가에 박힌 고정 포대. 45m 안에 곡사포 2발(떨어질 자리가 보인다), 체력 110. 곡사포·76mm로 먼저 부수거나 섬 뒤로 피한다. 격침한 자리에는 다시 서지 않는다.");
            Row(sb, "<b>적 기지 섬 · 해안 미사일 포대</b>", "군도 곳곳의 철조망 두른 적 기지 섬(소·중·대). 기지 안 해안 미사일 포대가 50m 안의 기함에 발사관을 들어 올린 뒤(예고 1.4초) 대함미사일 2발을 쏜다, 체력 100. 발사관이 올라가면 CIWS·기만체를 준비하고, 곡사포·76mm로 먼저 부순다.");
            Row(sb, "<b>좁은 수로</b>", $"물길 폭 {Game.World.SeaRegion.ChannelHalfWidth * 2f:0}m. 양안 너머로는 나갈 수 없다 — 회피 공간이 좁으니 대잠 수단과 곡사포를 챙긴다. 마지막 구간에는 수로 끝이 지름 약 {Game.World.SeaRegion.HarborRadius * 2f:0}m의 만으로 열리고, 그 안쪽 적 군항에서 보스와 싸운다.");
            yield return Term("term_sea", "해역 · 해안포대", "진행", CodexRole.Surface | CodexRole.Sub | CodexRole.Air, sb.ToString().TrimEnd());

            // 2스테이지 작전(2026-12-01)
            sb.Clear();
            sb.AppendLine($"<color={Muted}>좁은 수로(2스테이지)에서만 열리는 작전. 무전으로 안내된다.</color>").AppendLine();
            Row(sb, "<b>① 입구 보급대</b>", "수로 입구에 닻을 내린 보급선 2척 · 호위 고속정 1척. 적은 이들을 노리지 않는다.");
            Row(sb, "<b>② 기슭 관측소</b>", $"앞쪽 약 {Game.Missions.StraitOperation.PostAhead:0}m 기슭 물가의 고정 적(체력 {Game.Enemies.ObservationPost.MaxHp:0}). 붉은 점선 신호선이 군항 해안포대로 이어진다 — 부수면 군항 포대가 관측을 잃어 사격 간격 ×1.6 · 사거리 ×0.7 · 흩어짐 ×1.8.");
            Row(sb, "<b>③ 보급대 통과</b>", $"보스를 격침하면 보급대가 수로를 따라 올라와 지나가며(약 {Game.Missions.StraitOperation.PassageSeconds:0}초, [Enter]로 넘김) 선두 보급선이 호스로 탄약을 가득 채워 준다.");
            Row(sb, "<b>④ 보상</b>", "이어지는 정비 화면 보상은 무작위 2단계 블록 3장 중 하나.");
            yield return Term("term_strait_op", "2스테이지 작전 · 기슭 관측소", "진행", CodexRole.Surface | CodexRole.Support, sb.ToString().TrimEnd());

            // 블록 성장(2026-12-03): 같은 블록 강화 → Lv3 특화
            sb.Clear();
            sb.AppendLine($"<color={Muted}>들고 있는 블록 카드를 설치된 같은 블록 위에 놓으면 그 블록이 한 단계 오른다(Lv1 → Lv2 → Lv3).</color>").AppendLine();
            Row(sb, "<b>Lv3 특화</b>", "기관포 · 76mm · 40mm · VLS는 Lv2 → Lv3에서 두 갈래 중 하나를 고른다([1] · [2] 또는 클릭, Esc = 취소하고 카드는 그대로). 한 번 고르면 그 판 동안 바꿀 수 없고 모양도 바뀐다.");
            foreach (var spec in ModuleSpecs.All)
                Row(sb, $"<color={spec.ColorHex}><b>{spec.Name}</b></color>", $"{LinkTo(spec.Weapon) ?? spec.Weapon.ToString()} — {spec.Strength} <color={Muted}>(약점: {spec.Weakness})</color>");
            yield return Term("term_spec", "같은 블록 강화 · Lv3 특화", "성장", CodexRole.Surface | CodexRole.Air, sb.ToString().TrimEnd());

            // 함급 고정 특성(2026-12-03)
            sb.Clear();
            sb.AppendLine($"<color={Muted}>시작 함정마다 설계 성격이 수치로 붙는다 — 함교 패시브와 달리 함교가 부서져도 그대로다.</color>").AppendLine();
            Row(sb, "<b>고정 배율</b>", $"선체 · 받는 피해 · 속력 · 선회 · 실탄/미사일 무장 · 헬기에 함급 설계 배율의 {Game.Ship.ShipClassTraits.Strength * 100f:0}% 강도로 붙는다. 함정별 값은 각 함정 항목의 '함급 특성' 줄에 있다.");
            Row(sb, "<b>주력 · 비주력 무장</b>", $"금지는 없다 — 설치 카드가 나올 확률만 주력 ×{Game.Ship.ShipClassTraits.MainWeaponWeight:0.##} · 비주력 ×{Game.Ship.ShipClassTraits.OffWeaponWeight:0.##}. 대잠 보장 카드는 그대로 나온다.");
            Row(sb, "예외", "WWII 함정은 실제 함종 수치를 쓰므로 배율이 없다.");
            yield return Term("term_class", "함급 특성 · 카드 확률", "함정", CodexRole.Support, sb.ToString().TrimEnd());

            sb.Clear();
            sb.AppendLine($"<color={Muted}>바깥에서 안쪽으로 겹겹이 막는다. 한 가지로 모든 위협을 막을 수는 없다.</color>").AppendLine();
            Row(sb, "① 접근 경보", "화면 밖 미사일은 가장자리 괄호와 거리로 표시된다.");
            Row(sb, "② 바깥 요격", $"{LinkTo(ModuleType.SamLauncher) ?? "함대공"}(8~42 m) · {Link("escort_cap", "방공 호위함")}");
            Row(sb, "③ 유인 · 교란", $"기만체 {K(NavalControl.Decoy)} · 재밍 {K(NavalControl.Jam)} — 드론은 속지 않는다");
            Row(sb, "④ 최종 방어", $"{LinkTo(ModuleType.Ciws) ?? "CIWS"}(0~20 m)");
            Row(sb, "⑤ 피격 뒤", $"손상 통제 · 응급 수리 {K(NavalControl.Repair)} · 연막 {K(NavalControl.Smoke)}(적이 조준 사격을 멈춘다)");
            yield return Term("term_defense", "다층 방어 순서", "대공", CodexRole.Air, sb.ToString().TrimEnd());
        }
    }
}
