#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Game.Combat;
using Game.Core;
using Game.Enemies;
using Game.Modules;
using Game.Ship;

namespace Game.Dev
{
    /// <summary>
    /// 블록 전직(Lv3 특화) · 함급 고정 배율 검사(2026-12-03, `Docs/BLOCK_SPEC_SHIP_CLASS_PLAN_2026-12-03.md`).
    ///   -classTraitsOnly: 현대 함정 4척 — 선체 · 속력 · 선회 · 받는 피해 · 함포/미사일 수치가 설계 배율의 절반 강도로 붙는가,
    ///                     함교가 부서져도 그대로인가, 주력 · 비주력 카드 가중치.
    ///   -blockSpecOnly:   갈래 8종 수치 · 정비 화면 선택 창(취소 · 선택) · 외형 부품 · 저장/불러오기 ·
    ///                     철갑탄 관통 · 대공 탄막 미사일 공중 폭발 · 분산 자탄 · 약점 창 인터페이스 · 실전 10초(예외 없음).
    /// </summary>
    public partial class CombatVerificationRunner
    {
        public bool ClassTraitsOnly;
        public bool BlockSpecOnly;
        private int _blockSpecErrors;

        private void CountBlockSpecErrors(string msg, string stack, LogType type)
        {
            if (type == LogType.Exception || (type == LogType.Error && msg.Contains("MissingReference"))) _blockSpecErrors++;
        }

        private static float HalfOf(float design) => 1f + (Mathf.Max(0.01f, design) - 1f) * ShipClassTraits.Strength;
        private static bool NearRel(float a, float b, float tol = 0.01f) => Mathf.Abs(a - b) <= tol * Mathf.Max(1f, Mathf.Abs(b));

        // ================================================================ 함급 고정 배율
        private IEnumerator ClassTraitsCheck()
        {
            _report.AppendLine("\n## 함급 고정 배율(절반 강도) · 주력/비주력 카드");
            var gm = GameManager.Instance;
            if (gm.State != GameState.Playing) gm.SetState(GameState.Playing);
            var ship = gm.Player;
            var init = Object.FindFirstObjectByType<ShipInitializer>();
            if (init == null || ship == null) { Fail("함급 검사: 시작 함정 설치기 없음"); yield break; }
            CombatDevTools.ClearBattlefield();
            bool wasLocked = init.SelectionLocked;
            init.DevSetSelectionLocked(false);
            var original = init.SelectedConcept;
            var gun = CombatDevTools.FindModule("mod_autocannon");
            var vls = CombatDevTools.FindModule("mod_vls");

            int ships = 0;
            foreach (var concept in Game.Data.StartingShipCatalog.All)
            {
                if (concept == null) continue;
                if (!init.TrySelect(concept, out string why)) { Fail($"함급 검사: {concept.Title} 선택 실패 {why}"); continue; }
                yield return null; yield return null;
                ships++;

                // 배율 켠 값(검증 실행이 늘려 둔 시험 선체를 원래 선체로 되돌린 뒤 잰다)
                ship.ApplyHull(null);
                float hp1 = ship.HullMaxHp, spd1 = ship.BaseMaxSpeed, turn1 = ship.BaseTurnRate;
                var g1 = ModuleUpgrades.Compute(gun, 0); var m1 = ModuleUpgrades.Compute(vls, 0);
                float inc = ShipClassTraits.IncomingDamage;
                // 같은 상태에서 배율만 끈 값
                ShipClassTraits.Clear();
                ship.ApplyHull(null);
                float hp0 = ship.HullMaxHp, spd0 = ship.BaseMaxSpeed, turn0 = ship.BaseTurnRate;
                var g0 = ModuleUpgrades.Compute(gun, 0); var m0 = ModuleUpgrades.Compute(vls, 0);
                ShipClassTraits.Set(concept);
                ship.ApplyHull(null);

                float eHp = HalfOf(concept.HpMultiplier), eSpd = HalfOf(concept.SpeedMultiplier), eTurn = HalfOf(concept.TurnMultiplier);
                float eInc = 1f / HalfOf(concept.ArmorMultiplier);
                float eGd = HalfOf(concept.ProjectileDamageMultiplier), eGr = HalfOf(concept.ProjectileRangeMultiplier), eGf = HalfOf(concept.ProjectileFireRateMultiplier);
                float eMd = HalfOf(concept.MissileDamageMultiplier), eMr = HalfOf(concept.MissileRangeMultiplier), eMl = HalfOf(concept.MissileReloadMultiplier);
                float rHp = hp1 / Mathf.Max(0.01f, hp0), rSpd = spd1 / Mathf.Max(0.01f, spd0), rTurn = turn1 / Mathf.Max(0.01f, turn0);
                float rGd = g1.Damage / Mathf.Max(0.001f, g0.Damage), rGr = g1.Range / Mathf.Max(0.001f, g0.Range), rGf = g0.ReloadTime / Mathf.Max(0.0001f, g1.ReloadTime);
                float rMd = m1.Damage / Mathf.Max(0.001f, m0.Damage), rMr = m1.Range / Mathf.Max(0.001f, m0.Range), rMl = m1.AmmoReloadTime / Mathf.Max(0.0001f, m0.AmmoReloadTime);
                _report.AppendLine($"- {concept.Title}: 선체 ×{rHp:0.00}(기대 {eHp:0.00}) · 속력 ×{rSpd:0.00}({eSpd:0.00}) · 선회 ×{rTurn:0.00}({eTurn:0.00}) · 받는 피해 ×{inc:0.00}({eInc:0.00})");
                _report.AppendLine($"  - 함포 피해 ×{rGd:0.00}({eGd:0.00}) · 사거리 ×{rGr:0.00}({eGr:0.00}) · 연사 ×{rGf:0.00}({eGf:0.00}) · 미사일 피해 ×{rMd:0.00}({eMd:0.00}) · 사거리 ×{rMr:0.00}({eMr:0.00}) · 재보급 ×{rMl:0.00}({eMl:0.00})");
                if (!NearRel(rHp, eHp) || !NearRel(rSpd, eSpd) || !NearRel(rTurn, eTurn) || !NearRel(inc, eInc))
                    Fail($"{concept.Title}: 선체 · 속력 · 선회 · 받는 피해 함급 배율이 절반 강도와 다름");
                if (!NearRel(rGd, eGd) || !NearRel(rGr, eGr) || !NearRel(rGf, eGf) || !NearRel(rMd, eMd) || !NearRel(rMr, eMr) || (m0.AmmoReloadTime > 0f && !NearRel(rMl, eMl)))
                    Fail($"{concept.Title}: 무장 함급 배율이 절반 강도와 다름");

                // 함교가 부서져도 유지
                ModuleInstance bridge = null;
                foreach (var m in ship.Grid.Modules) if (m != null && m.Definition.Type == ModuleType.Bridge) { bridge = m; break; }
                if (bridge != null)
                {
                    ship.RepairHull(ship.HullMaxHp);
                    bridge.TakeDamage(bridge.MaxHp * 10f);
                    yield return null;
                    bool kept = ShipClassTraits.Active && ShipClassTraits.Kind == concept.Kind && NearRel(ShipClassTraits.Hull, eHp)
                                && NearRel(ModuleUpgrades.Compute(gun, 0).Damage, g1.Damage);
                    _report.AppendLine($"  - 함교 파괴({Yes(bridge.IsDestroyed)}) 뒤 함급 배율 유지 {Yes(kept)}");
                    if (!kept) Fail($"{concept.Title}: 함교가 부서지자 함급 배율이 사라짐");
                }

                // 주력 · 비주력 카드
                var main = new List<string>(); var off = new List<string>();
                foreach (var def in Game.UI.CodexCatalog.CollectModules())
                {
                    if (def == null) continue;
                    float w = ShipClassTraits.CardWeight(def);
                    if (w > 1.01f) main.Add(def.DisplayName); else if (w < 0.99f) off.Add(def.DisplayName);
                }
                _report.AppendLine($"  - 카드 가중치 주력 ×{ShipClassTraits.MainWeaponWeight}: {string.Join(", ", main)} · 비주력 ×{ShipClassTraits.OffWeaponWeight}: {(off.Count > 0 ? string.Join(", ", off) : "없음")}");
                if (main.Count == 0) Fail($"{concept.Title}: 주력 무장 카드가 하나도 없음");
                if (concept.Kind == Game.Data.StartShipKind.Assault && ShipClassTraits.CardWeight(gun) <= 1f) Fail("고속 강습함에서 기관포가 주력 카드가 아님");
                if (concept.Kind == Game.Data.StartShipKind.MissileDestroyer && ShipClassTraits.CardWeight(vls) <= 1f) Fail("미사일 구축함에서 VLS가 주력 카드가 아님");
            }
            if (ships < 4) Fail($"함급 검사: 현대 함정이 4척이 아님({ships})");

            // WWII 함정은 배율 없음
            var ww2 = Ruleset.Ww2Definition;
            if (ww2 != null && ww2.Hulls.Count > 0 && ww2.Hulls[0] != null)
            {
                ShipClassTraits.Set(ww2.Hulls[0]);
                bool none = !ShipClassTraits.Active && ShipClassTraits.Hull == 1f && ShipClassTraits.CardWeight(gun) == 1f;
                _report.AppendLine($"- WWII 함정({ww2.Hulls[0].Title}) 배율 없음 {Yes(none)}");
                if (!none) Fail("WWII 함정에 현대 함급 배율이 붙음");
            }

            if (original != null) { init.TrySelect(original, out _); yield return null; yield return null; }
            init.DevSetSelectionLocked(wasLocked);
        }

        // ================================================================ 블록 전직(Lv3 특화)
        private IEnumerator BlockSpecCheck()
        {
            _report.AppendLine("\n## 블록 전직(Lv3 특화)");
            _blockSpecErrors = 0;
            Application.logMessageReceived += CountBlockSpecErrors;
            var gm = GameManager.Instance;
            if (gm.State != GameState.Playing) gm.SetState(GameState.Playing);
            var ship = gm.Player;
            var grid = ship.Grid;
            var refit = Object.FindFirstObjectByType<Game.UI.RefitUI>(FindObjectsInactive.Include);
            CoastalBatteryField.Disabled = true;
            CombatDevTools.ClearBattlefield();
            ship.DevRudderOverride = 0f;
            ship.SetEngineOrder(0f);
            yield return null;

            // ---- 1 데이터: 갈래 8종 · 무장마다 두 갈래 · 수치 배율
            var sbData = new System.Text.StringBuilder();
            int pairs = 0;
            foreach (var id in new[] { "mod_autocannon", "mod_gun76", "mod_nobong", "mod_vls" })
            {
                var def = CombatDevTools.FindModule(id);
                if (def == null || !ModuleSpecs.TryGetPair(def.Type, out var a, out var b)) { Fail($"{id}: 특화 두 갈래가 없음"); continue; }
                pairs++;
                int top = ModuleUpgrades.MaxLevel(def);
                var plain = ModuleUpgrades.Compute(def, top);
                foreach (var s in new[] { a, b })
                {
                    var st = ModuleUpgrades.Compute(def, top, s.Spec);
                    float rd = st.Damage / Mathf.Max(0.001f, plain.Damage), rr = st.Range / Mathf.Max(0.001f, plain.Range), rl = st.ReloadTime / Mathf.Max(0.0001f, plain.ReloadTime);
                    sbData.Append($"{def.DisplayName}·{s.Name} 피해×{rd:0.00} 사거리×{rr:0.00} 간격×{rl:0.00} · ");
                    if (!NearRel(rd, s.Damage) || !NearRel(rr, s.Range) || !NearRel(rl, s.Reload)) Fail($"{def.DisplayName} · {s.Name}: 수치 배율이 표와 다름");
                }
            }
            _report.AppendLine($"- 갈래 {ModuleSpecs.All.Count}종 · 두 갈래 무장 {pairs}/4 · {sbData}");
            if (ModuleSpecs.All.Count != 8 || pairs != 4) Fail("특화 갈래가 8종(무장 4 × 2)이 아님");
            if (ModuleSpecs.HasSpecs(CombatDevTools.FindModule("mod_ciws"))) Fail("특화 대상이 아닌 CIWS에 갈래가 있음");

            // ---- 2 정비 화면: Lv2 기관포 위에 같은 카드 → 선택 창 → 취소(그대로) → 2번(근접 방어)
            var ac = CombatDevTools.FindModule("mod_autocannon");
            var unit = CombatDevTools.InstallModuleNear("mod_autocannon", new GridCoord(0, 0), 8);
            if (unit == null || refit == null) { Fail("특화 검사 준비 실패(기관포 설치 또는 정비 화면 없음)"); Application.logMessageReceived -= CountBlockSpecErrors; yield break; }
            unit.ApplyUpgrade();   // Lv2
            bool choosesAt2 = ModuleSpecs.NextUpgradeChoosesSpec(unit);
            int resumes = 0; string banner = null;
            System.Action<string> onBanner = m => banner = m;
            GameEvents.BannerRequested += onBanner;
            refit.Open(99, new List<Game.Refit.RefitCard> { Game.Refit.RefitCard.Install(ac), Game.Refit.RefitCard.Install(CombatDevTools.FindModule("mod_radar")), Game.Refit.RefitCard.Install(CombatDevTools.FindModule("mod_sonar")) }, () => resumes++);
            yield return null;
            Call(refit, "ChooseCard", 0);
            refit.DevTryPlaceHeldAt(unit.Origin);
            bool open = refit.SpecChoiceOpen;
            var o0 = refit.SpecOption(0); var o1 = refit.SpecOption(1);
            yield return null;
            yield return RefitShot(refit, "blockspec_choice");
            refit.DevChooseSpec(-1);
            bool cancelled = !refit.SpecChoiceOpen && !refit.UpgradeConfirmOpen && unit.Level == 2 && unit.Spec == ModuleSpec.None
                             && Get<ModuleDefinition>(refit, "_held") == ac && resumes == 0;
            refit.DevTryPlaceHeldAt(unit.Origin);
            refit.DevChooseSpec(1);
            GameEvents.BannerRequested -= onBanner;
            bool chosen = unit.Level == 3 && unit.Spec == ModuleSpec.AutocannonPD && resumes == 1 && banner != null && banner.Contains("특화");
            int parts = unit.Runtime != null ? ModuleSpecVisual.PartCount(unit.Runtime.transform) : 0;
            float pdRange = unit.EffectiveStats.Range, apRange = ModuleUpgrades.Compute(ac, unit.UpgradeLevel, ModuleSpec.AutocannonAP).Range;
            _report.AppendLine($"- Lv2에서 특화 단계 {Yes(choosesAt2)} · 같은 블록 위 → 선택 창 {Yes(open)}({o0} / {o1}) · 취소 → Lv2 그대로 · 카드 들고 있음 {Yes(cancelled)}");
            _report.AppendLine($"  - [2] 선택 → Lv{unit.Level} {ModuleSpecs.DisplayName(unit)} · 바로 재개 {Yes(chosen)}(\"{banner}\") · 외형 부품 {parts}개 · 사거리 {pdRange:0}(철갑탄이면 {apRange:0})");
            if (!choosesAt2 || !open || o0 != ModuleSpec.AutocannonAP || o1 != ModuleSpec.AutocannonPD) Fail("Lv2 기관포 위에 같은 카드를 놓아도 특화 선택 창이 뜨지 않음");
            if (!cancelled) Fail("특화 선택 창 취소가 블록 · 카드를 그대로 두지 않음");
            if (!chosen) Fail("특화를 골라도 Lv3 + 갈래 + 전투 재개가 되지 않음");
            if (parts <= 0) Fail("특화 블록에 특화 외형이 붙지 않음");
            if (!(pdRange < apRange)) Fail("근접 방어 사거리 ×0.8이 반영되지 않음");
            bool noMore = !unit.ApplyUpgrade() && unit.Spec == ModuleSpec.AutocannonPD;
            if (!noMore) Fail("Lv3 특화 블록이 더 강화되거나 갈래가 바뀜");

            // ---- 2b 정식 모델(Codex BlockSpec_v1): 갈래마다 맞는 모델 · 조준 피벗 다시 연결 · VLS 덮개 연출 연결
            var sbModel = new System.Text.StringBuilder();
            foreach (var (id, a1, b1) in new[] { ("mod_autocannon", ModuleSpec.AutocannonAP, ModuleSpec.AutocannonPD), ("mod_gun76", ModuleSpec.Gun76Rapid, ModuleSpec.Gun76Precision),
                                                 ("mod_nobong", ModuleSpec.NobongAA, ModuleSpec.NobongHE), ("mod_vls", ModuleSpec.VlsHeavy, ModuleSpec.VlsCluster) })
            {
                var pair = new List<ModuleInstance>();
                foreach (var sp in new[] { a1, b1 })
                {
                    var m = CombatDevTools.InstallModuleNear(id, new GridCoord(0, 0), 8);
                    if (m == null) { Fail($"{id}: 특화 모델 검사용 블록을 놓을 자리가 없음"); continue; }
                    pair.Add(m);
                    m.ApplyUpgrade(); m.ApplyUpgrade(sp);
                    var rt = m.Runtime != null ? m.Runtime.transform : null;
                    string on = ModuleSpecVisual.ModelOn(rt);
                    bool rightModel = on == ModuleSpecVisual.ModelName(sp);
                    Transform modelT = null;
                    if (rt != null) foreach (var t in rt.GetComponentsInChildren<Transform>(false)) if (t.name == "SpecPart_" + on) { modelT = t; break; }
                    string detail;
                    bool ok;
                    if (sp is ModuleSpec.VlsHeavy or ModuleSpec.VlsCluster)
                    {
                        int moved = 0, hiddenR = 0;
                        foreach (var t in rt.GetComponentsInChildren<Transform>(false)) if (t.name.StartsWith("SpecPart_VLSHatch_") || t.name.StartsWith("SpecPart_HatchWarning_")) moved++;
                        if (rt.TryGetComponent<SpecVisualState>(out var st)) hiddenR = st.Renderers.Count;
                        // 1번 셀을 열어 특화 덮개가 같이 들리는지
                        Transform lid = null;
                        foreach (var t in rt.GetComponentsInChildren<Transform>(false)) if (t.name == "SpecPart_VLSHatch_01") { lid = t; break; }
                        Vector3 lid0 = lid != null ? lid.position : Vector3.zero;
                        Call(m.Runtime, "OpenHatch", 0);
                        float tOpen = Time.time;
                        while (Time.time - tOpen < 0.5f) yield return null;
                        float lift = lid != null ? (lid.position - lid0).magnitude : 0f;
                        ok = rightModel && moved == 16 && hiddenR > 0 && lift > 0.05f;
                        detail = $"덮개 · 띠 {moved}/16 · 원래 그림 끔 {hiddenR} · 셀 열면 특화 덮개 {lift:0.00}m 움직임";
                    }
                    else
                    {
                        var wc = Get<Game.Combat.WeaponController>(m.Runtime, "weapon");
                        bool bound = wc != null && wc.Muzzle != null && modelT != null && wc.Muzzle.IsChildOf(modelT);
                        int spinners = modelT != null ? modelT.GetComponentsInChildren<SpecSpinner>(true).Length : 0;
                        bool wantSpin = sp is ModuleSpec.AutocannonPD or ModuleSpec.NobongAA;
                        ok = rightModel && bound && (spinners > 0) == wantSpin;
                        detail = $"포구 연결 {Yes(bound)} · 회전 부품 {spinners}";
                    }
                    sbModel.Append($"{ModuleSpecs.DisplayName(m)} → {on ?? "없음"}({detail}) · ");
                    if (!ok) Fail($"{ModuleSpecs.DisplayName(m)}: 정식 특화 모델이 맞게 붙지 않음({detail})");
                }
                yield return null;
                if (pair.Count > 0 && pair[0].Runtime != null) yield return CloseShot($"blockspec_model_{id}", pair[0].Runtime.transform, 7f);
                foreach (var m in pair) CombatDevTools.RemoveModule(m);
            }
            _report.AppendLine($"- 정식 모델: {sbModel}");

            // ---- 2c 사전 미리보기: 스크립트가 돌지 않는 복제본(비활성 부모)의 마지막 외형 단계에 특화 모델이 얹히고 원래 모델이 가려지는가
            var sbPreview = new System.Text.StringBuilder();
            foreach (var info in ModuleSpecs.All)
            {
                var def = CombatDevTools.FindModule(info.Weapon switch
                {
                    ModuleType.Autocannon => "mod_autocannon",
                    ModuleType.NavalGun => "mod_gun76",
                    ModuleType.Nobong => "mod_nobong",
                    _ => "mod_vls",
                });
                if (def == null || def.Prefab == null) { Fail($"사전 특화 미리보기: {info.Name} 블록 데이터 없음"); continue; }
                var holder = new GameObject("Spec preview check");
                holder.SetActive(false);
                var copy = Object.Instantiate(def.Prefab, holder.transform);
                var visuals = def.Prefab.GetComponent<ModuleUpgradeVisuals>();
                Transform only = null;
                if (visuals != null && visuals.VariantCount > 1)
                    foreach (var t in copy.GetComponentsInChildren<Transform>(true)) if (t.name == $"Visual_Level{visuals.VariantCount}") { only = t; break; }
                bool applied = ModuleSpecVisual.ApplyPreview(only != null ? only : copy.transform, info.Spec);
                bool part = false, originalHidden = true;
                foreach (var t in copy.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "SpecPart_" + ModuleSpecVisual.ModelName(info.Spec)) part = true;
                    // 포탑: 특화 모델 밖의 TurretPivot은 모두 꺼진 가지에 있어야 한다
                    if (info.Weapon != ModuleType.Vls && t.name == "TurretPivot")
                    {
                        bool underSpec = false;
                        for (var c = t; c != null; c = c.parent) if (c.name.StartsWith("SpecPart_")) { underSpec = true; break; }
                        bool off = false;
                        for (var c = t; c != null && c != copy.transform; c = c.parent) if (!c.gameObject.activeSelf && (only == null || c != only)) { off = true; break; }
                        if (!underSpec && !off && (only == null || t.IsChildOf(only))) originalHidden = false;
                    }
                }
                Object.Destroy(holder);
                sbPreview.Append($"{info.Name} {(applied && part && originalHidden ? "OK" : $"실패(얹힘 {Yes(applied)} · 모델 {Yes(part)} · 원래 가림 {Yes(originalHidden)})")} · ");
                if (!applied || !part || !originalHidden) Fail($"사전 특화 미리보기: {info.Name} 모델이 얹히지 않음");
            }
            _report.AppendLine($"- 사전 미리보기: {sbPreview}");

            // ---- 3 저장 → 불러오기: 갈래가 남는가
            var director = Object.FindFirstObjectByType<StageDirector>();
            if (director != null)
            {
                bool saved = RunSave.Save(director);
                bool loaded = RunSave.TryLoad(out var data) && data != null;
                string savedSpec = null;
                if (loaded) foreach (var md in data.modules) if (md.id == ac.Id && md.x == unit.Origin.X && md.z == unit.Origin.Z) savedSpec = md.spec;
                var origin = unit.Origin;
                if (loaded) RunSave.Apply(data, director);
                yield return null; yield return null;
                var back = grid.Get(origin);
                bool restored = back != null && back.Definition == ac && back.Spec == ModuleSpec.AutocannonPD && back.Level == 3
                                && back.Runtime != null && ModuleSpecVisual.PartCount(back.Runtime.transform) > 0;
                _report.AppendLine($"- 저장 {Yes(saved)} · 저장된 갈래 \"{savedSpec}\" · 불러온 뒤 {(back != null ? ModuleSpecs.DisplayName(back) + " Lv" + back.Level : "없음")} · 외형 {Yes(restored)}");
                if (!saved || savedSpec != nameof(ModuleSpec.AutocannonPD) || !restored) Fail("특화 갈래가 저장 · 불러오기 뒤 남지 않음");
                if (back != null) unit = back;
                ship = gm.Player; grid = ship.Grid;
            }
            else Fail("특화 저장 검사: StageDirector 없음");

            // ---- 4 행동
            CombatDevTools.ClearBattlefield();
            yield return null;
            Vector3 fwd = ship.transform.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 c0 = ship.transform.position;

            var boatDef = CombatDevTools.FindEnemy("ene_fastboat");
            List<EnemyController> Frozen(params Vector3[] at)
            {
                var list = new List<EnemyController>();
                foreach (var p in at)
                {
                    var e = boatDef != null ? EnemySpawner.Instance.SpawnAt(boatDef, p, Quaternion.LookRotation(right)) : null;
                    if (e != null) { e.DevFrozen = true; e.transform.position = p; list.Add(e); }
                }
                return list;
            }

            // 4-1 철갑탄: 일렬로 선 고속정 두 척을 한 발이 꿰뚫는다
            var acPrefab = unit.Runtime != null ? Get<GameObject>(unit.Runtime, "projectilePrefab") : null;
            var boats = Frozen(c0 + fwd * 34f, c0 + fwd * 44f);
            int pierce0 = Projectile.Pierces;
            float h1a = 0f, h2a = 0f, h1b = 0f, h2b = 0f;
            bool shotMade = false;
            if (acPrefab != null && boats.Count == 2)
            {
                yield return null; yield return new WaitForFixedUpdate();
                h1a = boats[0].CurrentHp; h2a = boats[1].CurrentHp;
                Vector3 from = c0 + fwd * 20f + Vector3.up * 1.0f;
                Vector3 aimAt = boats[0].transform.position + Vector3.up * 0.6f;
                Vector3 dir = (aimAt - from).normalized;
                var go = PoolManager.Instance.Spawn(acPrefab, from, Quaternion.LookRotation(dir));
                var shot = go != null ? go.GetComponent<Projectile>() : null;
                if (shot != null) { shot.Launch(dir, 120f, 10f, DamageSource.Gun); shot.SetPierce(1, 0.7f); shotMade = true; }
                yield return new WaitForSeconds(0.6f);
                h1b = boats[0] != null && boats[0].IsAlive ? boats[0].CurrentHp : 0f;
                h2b = boats[1] != null && boats[1].IsAlive ? boats[1].CurrentHp : 0f;
            }
            int pierced = Projectile.Pierces - pierce0;
            _report.AppendLine($"- 철갑탄 관통: 탄 {Yes(shotMade)}(탄 원형 {Yes(acPrefab != null)} · 고속정 {boats.Count}) · 꿰뚫음 {pierced}회 · 앞 고속정 −{h1a - h1b:0.0}(기대 10) · 뒤 고속정 −{h2a - h2b:0.0}(기대 7)");
            if (pierced < 1 || h1a - h1b < 5f || h2a - h2b < 3f) Fail("철갑탄이 앞의 소형정을 꿰뚫어 뒤 표적까지 맞히지 않음");
            CombatDevTools.ClearBattlefield();
            yield return null;

            // 4-2 대공 탄막: 적 미사일 옆 2 m를 나란히 지나 앞지르는 40mm 탄이 공중 폭발(특화가 없으면 안 터짐)
            var nob = CombatDevTools.InstallModuleNear("mod_nobong", new GridCoord(0, 0), 8);
            var nobPrefab = nob != null && nob.Runtime != null ? Get<GameObject>(nob.Runtime, "projectilePrefab") : null;
            int burstOn = -1, burstOff = -1;
            float missileHit = 0f;
            if (nobPrefab != null)
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    CombatDevTools.ClearBattlefield();
                    yield return null;
                    CombatDevTools.MissileVolley(1, 260f, 0f, 1f);
                    yield return null;
                    var ms = TargetRegistry.HostileTo(CombatFaction.Player, TargetKind.Missile);
                    if (ms.Count == 0 || ms[0]?.Transform == null) continue;
                    var mt = ms[0].Transform;
                    Vector3 mv = mt.forward;
                    Vector3 side = Vector3.Cross(Vector3.up, mv).normalized;
                    Vector3 from = mt.position - mv * 12f + side * 2f;
                    int b0 = Projectile.ProximityBursts;
                    float mh = ms[0] is IHasHealth hh ? hh.CurrentHp : 0f;
                    var go = PoolManager.Instance.Spawn(nobPrefab, from, Quaternion.LookRotation(mv));
                    var shot = go != null ? go.GetComponent<Projectile>() : null;
                    if (shot != null) { shot.Launch(mv, 160f, 5f, DamageSource.Gun); if (pass == 0) shot.SetProximity(1.5f, true); }
                    yield return new WaitForSeconds(0.4f);
                    if (pass == 0) { burstOn = Projectile.ProximityBursts - b0; missileHit = mh - (ms.Count > 0 && ms[0] != null && ms[0].IsAlive && ms[0] is IHasHealth h2 ? h2.CurrentHp : 0f); }
                    else burstOff = Projectile.ProximityBursts - b0;
                }
            }
            _report.AppendLine($"- 대공 탄막: 미사일 옆을 지나는 탄 공중 폭발 — 특화 {burstOn}회(기대 ≥1, 미사일 피해 {missileHit:0.#}) · 특화 없음 {burstOff}회(기대 0)");
            if (burstOn < 1) Fail("대공 탄막 근접신관이 적 미사일 곁에서 터지지 않음");
            if (burstOff > 0) Fail("근접신관이 특화 없이도 미사일에 터짐(기본 40mm가 바뀜)");
            if (nob != null) CombatDevTools.RemoveModule(nob);
            CombatDevTools.ClearBattlefield();
            yield return null;

            // 4-3 분산 자탄: 고속정 셋이 모인 곳에 한 발 → 자탄 2발이 다른 두 척에
            var vlsUnit = CombatDevTools.InstallModuleNear("mod_vls", new GridCoord(0, 0), 8);
            var mPrefab = vlsUnit != null && vlsUnit.Runtime != null ? Get<GameObject>(vlsUnit.Runtime, "missilePrefab") : null;
            int split0 = Missile.SubmunitionSplits;
            float dmgOthers = 0f, dmgMain = 0f;
            bool mainDead = false;
            if (mPrefab != null)
            {
                Vector3 p = c0 + fwd * 70f;
                var pack = Frozen(p - right * 6f, p, p + right * 6f);
                yield return null; yield return new WaitForFixedUpdate();
                var hp0 = new float[pack.Count];
                for (int i = 0; i < pack.Count; i++) hp0[i] = pack[i].CurrentHp;
                var go = PoolManager.Instance.Spawn(mPrefab, c0 + Vector3.up * 4f, Quaternion.LookRotation(Vector3.up));
                var msl = go != null ? go.GetComponent<Missile>() : null;
                if (msl != null && pack.Count == 3) { msl.Launch(pack[1].transform, 10f); msl.SetCluster(3, 0.4f); }
                float t0 = Time.time;
                while (Time.time - t0 < 12f && Missile.SubmunitionSplits == split0 && pack.Count == 3 && pack[1] != null && pack[1].IsAlive && Mathf.Approximately(pack[1].CurrentHp, hp0[1])) yield return null;
                yield return null;
                for (int i = 0; i < pack.Count; i++)
                {
                    float lost = hp0[i] - (pack[i] != null && pack[i].IsAlive ? pack[i].CurrentHp : 0f);
                    if (i == 1) { dmgMain = lost; mainDead = pack[i] == null || !pack[i].IsAlive; } else dmgOthers += lost;
                }
            }
            int splits = Missile.SubmunitionSplits - split0;
            _report.AppendLine($"- 분산 자탄: 미사일 원형 {Yes(mPrefab != null)} · 자탄 {splits}발(기대 2) · 가운데 고속정 −{dmgMain:0.0}{(mainDead ? "(격침)" : "")}(기대 4) · 옆 두 척 피해 합 {dmgOthers:0.0}(기대 8)");
            if (splits < 2 || dmgOthers < 4f) Fail("분산 자탄이 근처 적 둘에게 갈라지지 않음");
            if (vlsUnit != null) CombatDevTools.RemoveModule(vlsUnit);
            CombatDevTools.ClearBattlefield();
            yield return null;

            // 4-4 정밀 유도탄: 보스 3종이 약점 창을 알린다
            bool weak = typeof(IWeakPointWindow).IsAssignableFrom(typeof(BossShip)) && typeof(IWeakPointWindow).IsAssignableFrom(typeof(HybridBattleshipBoss))
                        && typeof(IWeakPointWindow).IsAssignableFrom(typeof(LunBoss));
            _report.AppendLine($"- 정밀 유도탄: 보스 3종 약점 창 알림 {Yes(weak)}(열린 동안 76mm 피해 ×1.5 · 어느 방향에서든 약점 겨냥)");
            if (!weak) Fail("보스가 약점 창(IWeakPointWindow)을 알리지 않음");

            // ---- 5 실전 10초: 갈래 4종을 단 채 고속정 · 미사일 · 드론 상대(예외 없음)
            var live = new List<ModuleInstance>();
            foreach (var (id, spec) in new[] { ("mod_gun76", ModuleSpec.Gun76Precision), ("mod_nobong", ModuleSpec.NobongAA), ("mod_vls", ModuleSpec.VlsCluster) })
            {
                var m = CombatDevTools.InstallModuleNear(id, new GridCoord(0, 0), 8);
                if (m == null) continue;
                m.ApplyUpgrade(); m.ApplyUpgrade(spec);
                live.Add(m);
                if (m.Spec != spec) Fail($"{m.Definition.DisplayName}: ApplyUpgrade(갈래)로 {spec}가 붙지 않음");
            }
            int p0 = Projectile.ProximityBursts, s0 = Missile.SubmunitionSplits;
            CombatDevTools.SpawnRing("ene_fastboat", 4, 90f, 20f);
            CombatDevTools.SpawnRing("ene_drone", 3, 70f, 60f);
            CombatDevTools.MissileVolley(3, 180f, 30f, 1f);
            float tLive = Time.time;
            while (Time.time - tLive < 10f) { ship.RepairHull(ship.HullMaxHp); yield return null; }
            _report.AppendLine($"- 실전 10초({string.Join(", ", live.ConvertAll(ModuleSpecs.DisplayName))} + {ModuleSpecs.DisplayName(unit)}): 공중 폭발 {Projectile.ProximityBursts - p0} · 자탄 {Missile.SubmunitionSplits - s0} · 예외 {_blockSpecErrors}건");
            yield return CloseShot("blockspec_live", ship.transform, 30f);
            foreach (var m in live) CombatDevTools.RemoveModule(m);
            CombatDevTools.ClearBattlefield();

            Application.logMessageReceived -= CountBlockSpecErrors;
            if (_blockSpecErrors > 0) Fail($"특화 검사 중 예외 {_blockSpecErrors}건");
            CoastalBatteryField.Disabled = false;
        }
    }
}
#endif
