using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Game.Modules;
using Game.Modules.Runtime;
using Game.Refit;
using Game.Ship;
using Game.TaskForce;

namespace Game.UI
{
    /// <summary>
    /// 정비 화면 — 보상 카드 3장 화면(카드 배치·꾸밈·선택, 성장 카드 적용).
    /// 2026-10-11 점검: 제목 아래 지금 함선의 역할 구성·빠진 역할, 카드마다 함선 변화 한 줄(K01, BuildGuide),
    /// 아래쪽 [다시 뽑기 R] — 한 판 3회, 보스 격침마다 1회 회복(K02, RefitDraft.RerollsLeft).
    /// </summary>
    public partial class RefitUI
    {
        private System.Func<List<RefitCard>> _reroll;
        private TMP_Text _rerollLabel, _summaryText;
        private Image _rerollImage;
        private RectTransform _rerollButton;

        /// <summary>카드를 다시 뽑는 방법(RefitController가 Open 전에 준다). 없으면 버튼을 숨긴다.</summary>
        public void SetReroll(System.Func<List<RefitCard>> reroll) => _reroll = reroll;

        /// <summary>다시 뽑기: 남은 횟수를 쓰고 카드 3장을 새로 뽑는다(지금과 똑같은 구성이면 두 번까지 다시).</summary>
        public bool TryReroll()
        {
            if (!_choosing || _reroll == null || RefitDraft.RerollsLeft <= 0) { Game.Core.UiSound.Play(Game.Core.UiSound.Cue.Fail); return false; }
            if (!RefitDraft.TryUseReroll()) return false;
            Game.Core.UiSound.Play(Game.Core.UiSound.Cue.Reroll);
            List<RefitCard> next = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                next = _reroll();
                if (!SameCards(next)) break;
            }
            _cards.Clear();
            if (next != null) _cards.AddRange(next);
            _deal++;
            ShowCards();
            return true;
        }

        private bool SameCards(List<RefitCard> other)
        {
            if (other == null || other.Count != _cards.Count) return false;
            for (int i = 0; i < other.Count; i++)
                if (other[i].Kind != _cards[i].Kind || other[i].Module != _cards[i].Module || other[i].Stat != _cards[i].Stat) return false;
            return true;
        }

        public int CardCount => _cards.Count;
        /// <summary>검증용: i번째 카드.</summary>
        public RefitCard CardAt(int i) => i >= 0 && i < _cards.Count ? _cards[i] : null;
        /// <summary>보급대 보상(2026-12-01): 2단계 블록 카드 묶음인가.</summary>
        public bool ConvoyReward { get { foreach (var c in _cards) if (c != null && c.StartUpgradeLevel > 0) return true; return false; } }
        public string CardSummary => _summaryText != null ? _summaryText.text : "";
        public string CardStatsText(int i) => cardStats != null && i < cardStats.Length && cardStats[i] != null ? cardStats[i].text : "";
        private static readonly Color CardColor = new(0.085f, 0.115f, 0.15f, 1f);
        private static readonly Color FrameColor = new(0.05f, 0.075f, 0.1f, 1f);

        // 카드 묶음 번호: 열기·다시 뽑기마다 올라가고, 새 묶음일 때만 등장 연출을 한다(UiJuice)
        private int _deal, _shownDeal = -1;

        private void ShowCards()
        {
            if (cardPanel != null) cardPanel.SetActive(_choosing);
            PrepareCardPanel();
            if (cardRects == null) return;
            bool freshDeal = _shownDeal != _deal && _choosing;
            _shownDeal = _deal;

            for (int i = 0; i < cardRects.Length; i++)
            {
                bool used = i < _cards.Count;
                if (cardRects[i] != null) cardRects[i].gameObject.SetActive(used);
                if (!used) continue;

                LayoutCard(i);
                if (freshDeal) UiJuice.PopIn(cardRects[i], i);
                var name = cardNames != null && i < cardNames.Length ? cardNames[i] : null;
                var icon = cardIcons != null && i < cardIcons.Length ? cardIcons[i] : null;
                var stats = cardStats != null && i < cardStats.Length ? cardStats[i] : null;

                var card = _cards[i];
                var def = card.Module;

                if (card.Kind is RefitCardKind.FleetDeploy or RefitCardKind.FleetUpgrade)
                {
                    ShowFleetCard(i, card, name, icon, stats);
                    continue;
                }

                if (card.Kind == RefitCardKind.Growth)
                {
                    var gdef = RunUpgrades.Definition(card.Stat);
                    var tc = RunUpgrades.TierColor(card.Tier);
                    string hex = ColorUtility.ToHtmlStringRGB(tc);
                    if (name != null)
                        name.text = $"<color=#e0c05a>[{i + 1}]</color> {gdef.Name}  <color=#{hex}><size=80%>{RunUpgrades.TierName(card.Tier)}</size></color>";
                    SetCardDecor(i, tc, ModuleCardText.BuildGrowthTag(gdef, card.Tier, card.BossReward), ModuleCardText.BuildGrowthIconLabel(gdef, card.Tier));
                    if (icon != null) { icon.sprite = null; icon.enabled = false; }
                    if (stats != null)
                    {
                        // 실제 수치 변화(2026-11-14): 무장·스킬·선체 등 지금 함선 값 → 고른 뒤 값
                        stats.text = ModuleCardText.BuildGrowthStats(gdef, card.Tier, Game.Core.GameManager.Instance != null ? Game.Core.GameManager.Instance.Player : null);
                    }
                    continue;
                }

                if (card.Kind == RefitCardKind.WeaponUpgrade)
                {
                    if (def == null) { ShowEquipmentUpgradeCard(i, name, icon, stats); continue; }
                    int from = LowestUpgradeLevel(def);
                    var stage = ModuleUpgrades.ProfileFor(def)?.GetStage(from + 1);
                    if (name != null)
                        name.text = $"<color=#e0c05a>[{i + 1}]</color> {def.DisplayName} 강화 {ModuleUpgrades.Roman(from + 1)}";
                    SetCardDecor(i, UpgradeAccent, ModuleCardText.BuildTag(def), null);
                    if (icon != null)
                    {
                        // 강화 후 외형(아이콘이 있으면)을 보여 준다
                        var sprite = stage != null && stage.Icon != null ? stage.Icon : def.Icon;
                        icon.sprite = sprite;
                        icon.preserveAspect = true;
                        icon.color = Color.white;
                        icon.enabled = sprite != null;
                    }
                    if (stats != null) stats.text = ModuleCardText.BuildUpgradeChoice(def, from);
                    continue;
                }

                // 설치 카드(보급대 보상은 2단계 — 이름 옆 Lv 표시)
                if (name != null) name.text = $"<color=#e0c05a>[{i + 1}]</color> {def.DisplayName}" +
                                              (card.StartUpgradeLevel > 0 ? $"  <color=#5be37a><size=80%>Lv{card.StartUpgradeLevel + 1}</size></color>" : "") +
                                              ClassRoleChip(def);
                bool simple = ModuleCardText.IsSimpleWeapon(def.Type);   // 무장은 간단한 카드(2026-11-17): 등급 · 공격력 · 탄약 · 사거리
                SetCardDecor(i, CategoryAccent(def.Type), simple ? ModuleCardText.BuildSimpleTag(def) : ModuleCardText.BuildTag(def), null);
                if (icon != null)
                {
                    icon.sprite = def.Icon;
                    icon.preserveAspect = true;
                    icon.color = Color.white;
                    icon.enabled = def.Icon != null;
                }
                if (stats != null)
                {
                    if (simple) stats.text = ModuleCardText.BuildWeaponCard(def);
                    else
                    {
                        stats.text = ModuleCardText.BuildStats(def);
                        string impact = BuildGuide.InstallImpact(def, grid);
                        if (impact != null) stats.text = impact + "\n" + stats.text;
                    }
                    if (card.StartUpgradeLevel > 0) stats.text = ConvoyLine(def, card.StartUpgradeLevel) + "\n" + stats.text;
                    // 이미 가진 블록(2026-11-22): 같은 블록 위에 놓으면 강화 · 지원 블록은 최고 단계 전까지 강화만
                    string owned = InstallOwnedLine(def);
                    if (owned != null) stats.text = owned + "\n" + stats.text;
                    // 지금은 놓을 자리가 없는 블록(대잠 보장 카드 등) — 고르기 전에 알린다(2026-10-11 점검 B04)
                    else if (grid != null && !grid.HasAnyValidPlacement(def))
                        stats.text += "\n<color=#e0956a>지금은 놓을 자리가 없음 — 배치 화면에서 다른 블록을 옮기거나 철거해 자리를 만드세요</color>";
                }
            }
        }

        /// <summary>보급대 보상 카드 첫 줄: 2단계로 설치 · 그 단계 효과(빈 칸에 놓을 때 — 같은 블록 위면 한 단계 강화).</summary>
        private static string ConvoyLine(ModuleDefinition def, int level)
        {
            int max = ModuleUpgrades.MaxLevel(def);
            var parts = new System.Text.StringBuilder();
            for (int k = 1; k <= Mathf.Min(level, max); k++)
            {
                var st = ModuleUpgrades.ProfileFor(def)?.GetStage(k);
                if (st != null && !string.IsNullOrEmpty(st.Description)) parts.Append(parts.Length > 0 ? " · " : "").Append(st.Description);
            }
            return $"<color=#5be37a>보급대 보상: Lv{Mathf.Min(level, max) + 1}로 설치</color>" + (parts.Length > 0 ? $" <size=85%><color=#c8d4dc>{parts}</color></size>" : "");
        }

        /// <summary>카드 화면은 불투명하게 덮고(뒤의 정비 문구가 비치지 않게) 제목에 레벨을 넣는다.</summary>
        private void PrepareCardPanel()
        {
            if (cardPanel == null) return;
            var bg = cardPanel.GetComponent<Image>();
            if (bg != null) bg.color = new Color(0.025f, 0.04f, 0.055f, 1f);
            var title = cardPanel.transform.Find("CardTitle")?.GetComponent<TMP_Text>();
            if (title != null)
            {
                title.text = ConvoyReward ? "보급대 보상 — 2단계 블록 하나를 고르십시오" : _bossReward ? "보스 격침 — 보상 선택" : _openLevel > 0 ? $"레벨 {_openLevel} — 보상 선택" : "보상 선택";
                title.rectTransform.anchoredPosition = new Vector2(0f, -56f);
            }
            var font = title != null ? title.font : null;

            // 지금 함선의 역할 구성(K01)
            if (_summaryText == null)
            {
                var holder = UiRect("Ship roles", cardPanel.transform, new Vector2(0.5f, 1f), new Vector2(1200f, 30f), Color.clear);
                holder.anchoredPosition = new Vector2(0f, -128f);   // 제목(-56) 아래, 카드 위
                _summaryText = UiText(holder, font, Vector2.zero, new Vector2(1200f, 30f), 20);
            }
            _summaryText.text = BuildGuide.Summary(grid);

            // 다시 뽑기(K02)
            if (_rerollButton == null)
            {
                _rerollButton = UiRect("Reroll", cardPanel.transform, new Vector2(0.5f, 0.07f), new Vector2(380f, 48f), new Color(0.08f, 0.2f, 0.26f, 1f));
                _rerollImage = _rerollButton.GetComponent<Image>();
                _rerollImage.raycastTarget = true;
                var button = _rerollButton.gameObject.AddComponent<Button>();
                button.targetGraphic = _rerollImage;
                button.onClick.AddListener(() => TryReroll());
                _rerollLabel = UiText(_rerollButton, font, Vector2.zero, new Vector2(380f, 48f), 20);
            }
            _rerollButton.gameObject.SetActive(_reroll != null);
            int left = RefitDraft.RerollsLeft;
            _rerollLabel.text = left > 0 ? $"<color=#e0c05a>[R]</color> 카드 다시 뽑기 · 남은 {left}회" : "다시 뽑기 없음 · 보스를 격침하면 1회 회복";
            _rerollImage.color = left > 0 ? new Color(0.08f, 0.2f, 0.26f, 1f) : new Color(0.06f, 0.08f, 0.1f, 1f);
        }

        private int _openLevel;

        private void SetCardDecor(int i, Color accent, string tag, string iconLabel)
        {
            if (_cardAccents != null && _cardAccents[i] != null) _cardAccents[i].color = accent;
            if (_cardTags != null && _cardTags[i] != null) _cardTags[i].text = tag;
            if (_iconFrames != null && _iconFrames[i] != null)
                _iconFrames[i].color = iconLabel != null ? new Color(accent.r * 0.25f, accent.g * 0.25f, accent.b * 0.25f, 1f) : FrameColor;
            if (_iconLabels != null && _iconLabels[i] != null)
            {
                _iconLabels[i].gameObject.SetActive(iconLabel != null);
                _iconLabels[i].text = iconLabel ?? "";
                _iconLabels[i].color = accent;
            }
        }

        private static Color CategoryAccent(ModuleType t) => t switch
        {
            ModuleType.Autocannon or ModuleType.RamBow or ModuleType.MineRail or ModuleType.Nobong => new Color(0.88f, 0.58f, 0.42f),
            ModuleType.NavalGun or ModuleType.GuidedRocket or ModuleType.Howitzer => new Color(0.88f, 0.75f, 0.35f),
            ModuleType.Vls => new Color(0.5f, 0.72f, 0.88f),
            ModuleType.Ciws or ModuleType.SamLauncher => new Color(0.56f, 0.82f, 1f),
            ModuleType.AswLauncher or ModuleType.TorpedoTube or ModuleType.Sonar or ModuleType.HelicopterDeck => new Color(0.41f, 0.72f, 1f),
            ModuleType.DecoyLauncher or ModuleType.EwSuite => new Color(0.82f, 0.6f, 1f),
            ModuleType.RepairBay => new Color(0.5f, 0.82f, 0.54f),
            ModuleType.FleetRelay => new Color(0.38f, 0.79f, 0.86f),
            ModuleType.FireSupport => new Color(0.88f, 0.58f, 0.42f),
            ModuleType.ReconDroneBay => new Color(0.62f, 0.85f, 0.42f),
            ModuleType.EmergencyShield => new Color(0.5f, 0.82f, 1f),
            ModuleType.TurboIntake => new Color(0.88f, 0.58f, 0.42f),
            ModuleType.FireControlArray => new Color(0.56f, 0.82f, 1f),
            ModuleType.MissileLogistics => new Color(0.5f, 0.72f, 0.88f),
            _ => new Color(0.78f, 0.83f, 0.86f),
        };

        /// <summary>통합 장비 강화 카드(2026-10-03): 강화할 수 있는 장비 목록. 대상은 고른 뒤 함선에서 고른다.</summary>
        private void ShowEquipmentUpgradeCard(int i, TMP_Text name, Image icon, TMP_Text stats)
        {
            int count = 0;
            foreach (var m in grid.Modules) if (m != null && m.CanUpgrade) count++;
            if (name != null) name.text = $"<color=#e0c05a>[{i + 1}]</color> 장비 강화";
            SetCardDecor(i, UpgradeAccent, $"<color=#7fd08a>장비 강화</color>  ·  설치된 장비 하나를 한 단계  ·  대상 {count}개",
                         "<size=170%><b>UP</b></size>\n<color=#c8d4dc>장비 +1단계</color>");
            if (icon != null) { icon.sprite = null; icon.enabled = false; }
            if (stats != null) stats.text = ModuleCardText.BuildEquipmentUpgradeChoice(grid);
        }

        private static readonly Color UpgradeAccent = new(0.35f, 0.9f, 0.45f);

        /// <summary>이 카드로 강화할 수 있는 블록 중 가장 낮은 단계(카드에 "다음 단계"로 보여 준다).</summary>
        private int LowestUpgradeLevel(ModuleDefinition def)
        {
            int lowest = int.MaxValue;
            foreach (var m in grid.Modules)
                if (ModuleUpgrades.CanUpgradeWith(m, def)) lowest = Mathf.Min(lowest, m.UpgradeLevel);
            return lowest == int.MaxValue ? 0 : lowest;
        }

        /// <summary>
        /// 카드 한 장의 구역(위→아래): 색 띠 · 이름 · 분류 줄 · 그림(틀 안) · 표(항목 | 값).
        /// 글자는 모두 왼쪽 정렬, 값은 표의 같은 지점(44%)에 맞춘다.
        /// </summary>
        private void LayoutCard(int index)
        {
            var rect = cardRects[index];
            if (rect == null) return;
            rect.anchorMin = new Vector2(0.07f + index * 0.30f, 0.14f);
            rect.anchorMax = new Vector2(0.33f + index * 0.30f, 0.86f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            if (rect.GetComponent<RectMask2D>() == null) rect.gameObject.AddComponent<RectMask2D>();
            var cardImage = rect.GetComponent<Image>();
            if (cardImage != null) cardImage.color = CardColor;
            EnsureCardDecor(index, rect);

            if (cardNames != null && index < cardNames.Length && cardNames[index] != null)
            {
                var n = cardNames[index];
                FitCardRegion(n.rectTransform, new Vector2(0, 0.905f), new Vector2(1, 0.985f), 22, 4);
                n.enableAutoSizing = true;
                n.fontSizeMin = 20;
                n.fontSizeMax = 30;
                n.fontStyle = FontStyles.Bold;
                n.alignment = TextAlignmentOptions.MidlineLeft;
                n.overflowMode = TextOverflowModes.Ellipsis;
                n.textWrappingMode = TextWrappingModes.NoWrap;
            }
            if (_cardTags[index] != null) FitCardRegion(_cardTags[index].rectTransform, new Vector2(0, 0.855f), new Vector2(1, 0.905f), 22, 2);
            if (_iconFrames[index] != null) FitCardRegion(_iconFrames[index].rectTransform, new Vector2(0, 0.53f), new Vector2(1, 0.85f), 22, 6);
            if (cardIcons != null && index < cardIcons.Length && cardIcons[index] != null)
            {
                FitCardRegion(cardIcons[index].rectTransform, new Vector2(0, 0.53f), new Vector2(1, 0.85f), 30, 12);
                cardIcons[index].transform.SetAsLastSibling();
            }
            if (_iconLabels[index] != null)
            {
                FitCardRegion(_iconLabels[index].rectTransform, new Vector2(0, 0.53f), new Vector2(1, 0.85f), 30, 12);
                _iconLabels[index].transform.SetAsLastSibling();
            }
            if (cardStats != null && index < cardStats.Length && cardStats[index] != null)
            {
                var s = cardStats[index];
                FitCardRegion(s.rectTransform, new Vector2(0, 0.02f), new Vector2(1, 0.51f), 24, 8);
                s.enableAutoSizing = true;
                s.fontSizeMin = 16;
                s.fontSizeMax = 24;
                s.lineSpacing = 22f;
                s.alignment = TextAlignmentOptions.TopLeft;
                s.overflowMode = TextOverflowModes.Ellipsis;
                s.textWrappingMode = TextWrappingModes.Normal;
                s.color = new Color(0.9f, 0.94f, 0.96f);
            }
        }

        private void EnsureCardDecor(int index, RectTransform card)
        {
            int n = cardRects.Length;
            _cardAccents ??= new Image[n];
            _iconFrames ??= new Image[n];
            _cardTags ??= new TMP_Text[n];
            _iconLabels ??= new TMP_Text[n];
            if (_cardAccents[index] != null) return;

            var font = cardNames != null && index < cardNames.Length && cardNames[index] != null ? cardNames[index].font : null;
            _cardAccents[index] = UiRect("Accent", card, Vector2.zero, Vector2.zero, Color.white).GetComponent<Image>();
            var ar = _cardAccents[index].rectTransform;
            ar.anchorMin = new Vector2(0, 1); ar.anchorMax = Vector2.one; ar.pivot = new Vector2(0.5f, 1f);
            ar.sizeDelta = new Vector2(0, 6); ar.anchoredPosition = Vector2.zero;

            _iconFrames[index] = UiRect("Icon frame", card, Vector2.zero, Vector2.zero, FrameColor).GetComponent<Image>();

            var tag = UiText((RectTransform)card, font, Vector2.zero, Vector2.zero, 17);
            tag.name = "Tag";
            tag.alignment = TextAlignmentOptions.MidlineLeft;
            tag.color = new Color(0.72f, 0.8f, 0.86f);
            tag.enableAutoSizing = true;
            tag.fontSizeMin = 13; tag.fontSizeMax = 17;
            tag.textWrappingMode = TextWrappingModes.NoWrap;
            tag.overflowMode = TextOverflowModes.Ellipsis;
            _cardTags[index] = tag;

            var label = UiText((RectTransform)card, font, Vector2.zero, Vector2.zero, 34);
            label.name = "Icon label";
            label.fontStyle = FontStyles.Bold;
            label.alignment = TextAlignmentOptions.Center;
            _iconLabels[index] = label;
            label.gameObject.SetActive(false);
        }

        private static void FitCardRegion(RectTransform rect, Vector2 min, Vector2 max, float padX = 18, float padY = 12)
        {
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(padX, padY);
            rect.offsetMax = new Vector2(-padX, -padY);
        }

        private void ChooseCard(int index)
        {
            if (!_choosing || index < 0 || index >= _cards.Count) return;

            var card = _cards[index];
            Game.Core.UiSound.Play(Game.Core.UiSound.Cue.Confirm);
            _upgradeResult = null;
            _growthResult = null;
            _fleetResult = null;
            if (cardPanel != null) cardPanel.SetActive(false);

            switch (card.Kind)
            {
                case RefitCardKind.Growth:
                    ApplyGrowth(card);
                    return;

                case RefitCardKind.WeaponUpgrade:
                    _reward = card.Module;
                    _rewardUsed = false;
                    _choosing = false;
                    BeginUpgradePick();
                    return;

                case RefitCardKind.FleetDeploy:   // 편대 슬롯 화면에서 빈 슬롯을 고른다
                    _choosing = false;
                    _reward = null;
                    OpenFleetPanel(true, -1);
                    return;

                case RefitCardKind.FleetUpgrade:  // 편대 슬롯 화면에서 강화할 호위함을 고른다
                    _choosing = false;
                    _reward = null;
                    OpenFleetPanel(false, card.EscortIndex);
                    return;

                default:   // 설치
                    _reward = card.Module;
                    _rewardStartLevel = card.StartUpgradeLevel;
                    _rewardUsed = false;
                    _choosing = false;
                    TakeReward();
                    return;
            }
        }

        /// <summary>
        /// 성장 카드: 즉시 적용하고(함선 전체 능력) 바로 전투로 돌아간다(2026-11-14 — 놓을 것이 없는데 배치 화면을 거치던 것을 뺐다).
        /// 무엇이 올랐는지는 전투 화면 위 안내 띠로.
        /// </summary>
        private void ApplyGrowth(RefitCard card)
        {
            var def = RunUpgrades.Definition(card.Stat);
            float add = def != null ? def.ValueOf(card.Tier) : 0f;
            RunUpgrades.Add(card.Stat, card.Tier);
            _choosing = false;
            _reward = null;
            _rewardUsed = true;
            _growthResult = def != null
                ? $"성장 완료: {def.Name} +{add * 100f:0.#}% ({RunUpgrades.TierName(card.Tier)}) — 누적 {RunUpgrades.Describe(card.Stat, RunUpgrades.Get(card.Stat))}"
                : "성장 카드를 적용하지 못했습니다.";
            ResumeWithBanner(_growthResult);
        }

        private void HandleCardInput()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) ChooseCard(0);
                if (kb.digit2Key.wasPressedThisFrame) ChooseCard(1);
                if (kb.digit3Key.wasPressedThisFrame) ChooseCard(2);
                if (kb.rKey.wasPressedThisFrame) { TryReroll(); return; }
            }

            var mouse = Mouse.current;
            if (mouse == null || !mouse.leftButton.wasPressedThisFrame || cardRects == null) return;

            Vector2 screenPos = mouse.position.ReadValue();
            for (int i = 0; i < cardRects.Length; i++)
            {
                if (cardRects[i] == null || !cardRects[i].gameObject.activeSelf) continue;
                if (!RectTransformUtility.RectangleContainsScreenPoint(cardRects[i], screenPos, null)) continue;

                ChooseCard(i);
                return;
            }
        }

        /// <summary>함급 주력 · 비주력 무장 표시(2026-12-03 `ShipClassTraits` — 카드가 나오는 확률만 다르다).</summary>
        private static string ClassRoleChip(ModuleDefinition def)
        {
            if (def == null) return "";
            return Game.Ship.ShipClassTraits.CurrentRole(def.Type) switch
            {
                Game.Ship.ShipClassTraits.Role.Main => "  <color=#7fe0d0><size=70%>주력</size></color>",
                Game.Ship.ShipClassTraits.Role.Off => "  <color=#8a96a0><size=70%>비주력</size></color>",
                _ => "",
            };
        }

        /// <summary>설치 카드 머리 줄: 이미 가진 같은 블록의 단계와 강화 가능 여부(없으면 null).</summary>
        private string InstallOwnedLine(ModuleDefinition def)
        {
            if (grid == null || def == null || grid.CountOf(def) == 0) return null;
            int max = ModuleUpgrades.MaxLevel(def) + 1, low = int.MaxValue;
            foreach (var m in grid.Modules) if (m != null && m.Definition == def && !m.IsDestroyed) low = Mathf.Min(low, m.Level);
            if (low == int.MaxValue) return null;
            if (ModuleUpgrades.MustMaxBeforeAnother(grid, def))
                return $"<color=#5be37a>보유 Lv{low} — 같은 블록 위에 놓아 Lv{low + 1}로 강화</color>  <color=#e0c05a>(지원 블록: Lv{max}이 되어야 하나 더)</color>";
            if (ModuleUpgrades.HasUpgradeTarget(grid, def))
            {
                // Lv2 무장이 있으면 Lv3 특화 안내(2026-12-03)
                foreach (var m in grid.Modules)
                    if (m != null && m.Definition == def && !m.IsDestroyed && ModuleSpecs.NextUpgradeChoosesSpec(m)
                        && ModuleSpecs.TryGetPair(def.Type, out var sa, out var sb))
                        return $"<color=#5be37a>보유 Lv{low} — Lv2 블록 위에 놓으면 <b>Lv3 특화</b>: {ModuleSpecs.Tag(sa.Spec)} / {ModuleSpecs.Tag(sb.Spec)} 중 선택 · 빈 칸이면 하나 더</color>";
                return $"<color=#5be37a>보유 Lv{low} — 같은 블록 위에 놓으면 강화(Lv{low + 1}) · 빈 칸이면 하나 더</color>";
            }
            return max > 1 ? $"<color=#c8d4dc>보유(모두 최고 단계 Lv{max}) — 빈 칸에 하나 더</color>" : null;
        }

        private static string RewardLabel(ModuleDefinition def, bool used)
        {
            if (def == null) return "이번 보상: —";
            if (used) return $"<color=#5a6570>이번 보상: {def.DisplayName} (배치 완료)</color>";

            return $"이번 보상 [1] <b>{def.DisplayName}</b>  {def.Width}x{def.Height}";
        }
    }
}
