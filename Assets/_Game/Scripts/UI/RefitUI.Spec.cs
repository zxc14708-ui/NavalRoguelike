using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using Game.Modules;

namespace Game.UI
{
    /// <summary>
    /// 블록 전직(Lv3 특화) 선택 창(2026-12-03 사용자 결정 — `Docs/BLOCK_SPEC_SHIP_CLASS_PLAN_2026-12-03.md` 1장 B안).
    ///   - 기관포 · 76mm · 40mm · VLS가 Lv2일 때 같은 블록 카드를 그 위에 놓으면 평소 강화 확인 창 대신 이 창이 뜬다.
    ///   - 두 갈래 카드(이름 · 잘하는 것 · 약해지는 것 · 바뀌는 수치). [1] · [2] 또는 클릭으로 고르면 Lv3 + 그 갈래.
    ///   - Esc · N · 우클릭 = 취소(카드를 쓰지 않음, 블록은 그대로 들고 있다).
    ///   - 강화 확인 창과 같은 대상(_confirmTarget)을 쓰므로 UpgradeConfirmOpen도 true — 검증의 DevAnswerUpgradeConfirm(true)는 첫 갈래를 고른다.
    /// </summary>
    public partial class RefitUI
    {
        private RectTransform _specPanel;
        private TMP_Text _specHead;
        private readonly RectTransform[] _specCards = new RectTransform[2];
        private readonly UnityEngine.UI.Image[] _specBands = new UnityEngine.UI.Image[2];
        private readonly TMP_Text[] _specTexts = new TMP_Text[2];
        private readonly ModuleSpecInfo[] _specOptions = new ModuleSpecInfo[2];
        private bool _specChoosing;

        /// <summary>검증용: 특화 선택 창이 떠 있는가 · 두 갈래.</summary>
        public bool SpecChoiceOpen => _specChoosing && _confirmTarget != null;
        public ModuleSpec SpecOption(int index) => index is >= 0 and < 2 && _specOptions[index] != null ? _specOptions[index].Spec : ModuleSpec.None;

        /// <summary>강화 확인 대신 특화 선택 창을 띄운다(true). 고를 갈래가 없으면 false.</summary>
        private bool TryOpenSpecChoice(ModuleInstance target)
        {
            if (!ModuleSpecs.NextUpgradeChoosesSpec(target)) return false;
            if (!ModuleSpecs.TryGetPair(target.Definition.Type, out var a, out var b)) return false;
            EnsureSpecPanel();
            _confirmTarget = target;
            _specOptions[0] = a; _specOptions[1] = b;
            _specChoosing = true;
            if (_specPanel == null) return true;   // 창을 못 만들면 DevAnswer · 키 입력으로만

            _specHead.text = $"<color=#e0c05a><b>{target.Definition.DisplayName} 특화</b></color>  <size=80%>Lv{target.Level} → <color=#5be37a>Lv{target.Level + 1}</color> · 두 갈래 중 하나를 고르세요(다시 바꿀 수 없음)</size>";
            var before = target.EffectiveStats;
            for (int i = 0; i < 2; i++)
            {
                var info = _specOptions[i];
                var after = ModuleUpgrades.Compute(target.Definition, target.UpgradeLevel + 1, info.Spec);
                _specBands[i].color = info.Color;
                _specTexts[i].text = $"<size=125%><b><color={info.ColorHex}>[{i + 1}] {info.Name}</color></b></size>\n" +
                                     $"<color=#d8e6ee>{info.Strength}</color>\n" +
                                     $"<color=#e08a7a>약점: {info.Weakness}</color>\n" +
                                     $"<size=85%>{StatDiff(before, after)}</size>";
            }
            _specPanel.gameObject.SetActive(true);
            _specPanel.SetAsLastSibling();
            Game.Core.UiSound.Play(Game.Core.UiSound.Cue.Confirm);
            return true;
        }

        /// <summary>바뀌는 수치만 "피해 12 → 17" 식으로.</summary>
        private static string StatDiff(ModuleStats a, ModuleStats b)
        {
            var sb = new System.Text.StringBuilder();
            void Line(string name, float x, float y, string fmt, bool lowerIsBetter = false)
            {
                if (Mathf.Abs(x - y) < 0.005f * Mathf.Max(1f, Mathf.Abs(x))) return;
                bool good = lowerIsBetter ? y < x : y > x;
                if (sb.Length > 0) sb.Append("   ");
                sb.Append($"{name} {x.ToString(fmt)} → <color={(good ? "#5be37a" : "#e08a7a")}>{y.ToString(fmt)}</color>");
            }
            Line("피해", a.Damage, b.Damage, "0.#");
            Line("사거리", a.Range, b.Range, "0");
            Line("발사 간격", a.ReloadTime, b.ReloadTime, "0.##초", true);
            if (a.MagazineCapacity > 0) Line("장탄", a.MagazineCapacity, b.MagazineCapacity, "0");
            if (a.AmmoReloadTime > 0f) Line("재보급", a.AmmoReloadTime, b.AmmoReloadTime, "0.#초", true);
            return sb.Length > 0 ? sb.ToString() : "<color=#9fb0bb>(수치는 강화 단계만큼 — 바뀌는 것은 행동)</color>";
        }

        private void CloseSpecChoice()
        {
            _specChoosing = false;
            _specOptions[0] = _specOptions[1] = null;
            if (_specPanel != null) _specPanel.gameObject.SetActive(false);
        }

        /// <summary>갈래를 고른다: Lv3 + 갈래, 카드를 쓴 것으로 치고 전투로(안내 띠).</summary>
        private void ChooseSpec(int index)
        {
            var target = _confirmTarget;
            var info = index is >= 0 and < 2 ? _specOptions[index] : null;
            CloseSpecChoice();
            CloseUpgradeConfirm();
            if (target == null || info == null || !target.ApplyUpgrade(info.Spec) || target.Spec != info.Spec)
            {
                Game.Core.UiSound.Play(Game.Core.UiSound.Cue.Fail);
                return;
            }
            _upgradeResult = $"특화: {target.Definition.DisplayName} · <color={info.ColorHex}>{info.Name}</color> Lv{target.Level} — {info.Strength}";
            _rewardUsed = true;
            ClearHeld();
            ResumeWithBanner(_upgradeResult);
        }

        private void CancelSpecChoice()
        {
            CloseSpecChoice();
            CloseUpgradeConfirm();
        }

        /// <summary>특화 선택 창이 떠 있는 동안의 입력. true = 처리함.</summary>
        private bool HandleSpecChoiceInput()
        {
            if (!SpecChoiceOpen) return false;
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) { ChooseSpec(0); return true; }
                if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) { ChooseSpec(1); return true; }
                if (kb.escapeKey.wasPressedThisFrame || kb.nKey.wasPressedThisFrame) { CancelSpecChoice(); return true; }
            }
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.wasPressedThisFrame) { CancelSpecChoice(); return true; }
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    Vector2 p = mouse.position.ReadValue();
                    if (Hit(_specCards[0], p)) ChooseSpec(0);
                    else if (Hit(_specCards[1], p)) ChooseSpec(1);
                }
            }
            return true;
        }

        /// <summary>검증용: 특화 선택 창에서 index(0 · 1)를 고른다. -1 = 취소.</summary>
        public void DevChooseSpec(int index) { if (index < 0) CancelSpecChoice(); else ChooseSpec(index); }

        private void EnsureSpecPanel()
        {
            if (_specPanel != null) return;
            var parent = cardPanel != null ? cardPanel.transform.parent : root != null ? root.transform : null;
            if (parent == null) return;
            var font = titleText != null ? titleText.font : null;
            _specPanel = UiRect("Spec choice", parent, new Vector2(0.5f, 0.5f), new Vector2(1000, 430), new Color(0.02f, 0.07f, 0.09f, 0.97f));
            _specHead = UiText(_specPanel, font, new Vector2(0, 180), new Vector2(960, 44), 22);
            for (int i = 0; i < 2; i++)
            {
                var card = UiRect($"Spec card {i + 1}", _specPanel, new Vector2(0.5f, 0.5f), new Vector2(470, 300), new Color(0.06f, 0.13f, 0.16f, 1f));
                card.anchoredPosition = new Vector2(i == 0 ? -242 : 242, -8);
                var band = UiRect("Band", card, new Vector2(0.5f, 1f), new Vector2(470, 8), Color.white);
                band.anchoredPosition = new Vector2(0, -4);
                var text = UiText(card, font, new Vector2(0, -6), new Vector2(440, 270), 19);
                text.enableAutoSizing = true;
                text.fontSizeMin = 12;
                text.fontSizeMax = 19;
                _specCards[i] = card;
                _specBands[i] = band.GetComponent<UnityEngine.UI.Image>();
                _specTexts[i] = text;
            }
            var foot = UiText(_specPanel, font, new Vector2(0, -190), new Vector2(960, 30), 16);
            foot.text = "<color=#9fb0bb>[1] · [2] 또는 클릭으로 선택 · Esc · 우클릭 = 취소(카드는 그대로)</color>";
            _specPanel.gameObject.SetActive(false);
        }
    }
}
