#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using UnityEngine;
using Game.Combat;
using Game.Core;
using Game.Enemies;

namespace Game.Dev
{
    /// <summary>
    /// 룬급 보완 검사(2026-12-01, Codex 제안 4단계, -lunCounterOnly).
    ///   1 통과 뒤 엔진 노출: 기함 옆을 지나면 3초 창 · 기함 쪽 현 엔진만 우선(4기) · 무장 겨냥점이 열린 엔진 · 열린 엔진 피해 1.5배(반대 현은 그대로) · 3초 뒤 닫힘.
    ///   2 보급 바지선: 65% 아래로 → 바지선 표적 출현(표적 등록).
    ///   3 재장전 중 바지선 격침 → 그 자리에서 이수 · 더는 재장전하러 가지 않음 · 다음 통과가 폭격.
    /// </summary>
    public partial class CombatVerificationRunner
    {
        public bool LunCounterOnly;

        private IEnumerator LunCounterCheck()
        {
            _report.AppendLine("\n## 룬급 보완 — 통과 뒤 엔진 노출 · 보급 바지선 미리 막기");
            var gm = GameManager.Instance;
            if (gm.State != GameState.Playing) gm.SetState(GameState.Playing);
            var ship = gm.Player;
            CoastalBatteryField.Disabled = true;
            CombatDevTools.ClearBattlefield();
            ship.DevRudderOverride = 0f;
            ship.SetEngineOrder(0f);
            // 기함 무장은 멈춘다(레이더만) — 보스 체력이 깎여 단계가 넘어가지 않게
            var modules = ship.GetComponentsInChildren<Game.Modules.ModuleRuntime>(true);
            var wasOn = new bool[modules.Length];
            for (int i = 0; i < modules.Length; i++) { wasOn[i] = modules[i].enabled; modules[i].enabled = modules[i] is Game.Modules.Runtime.IRadarSource; }
            yield return null;

            var list = CombatDevTools.SpawnRing("ene_boss4", 1, 60f, 0f);
            var lun = list.Count > 0 ? list[0] as LunBoss : null;
            if (lun == null) { Fail("룬급 보스를 만들지 못함"); yield break; }
            Vector3 f = ship.transform.forward; f.y = 0f; f.Normalize();

            // ---- 1 통과 뒤 엔진 노출
            lun.DevForcePass(LunBoss.PassKind.Missile);
            float t0 = Time.time;
            while (Time.time - t0 < 35f && lun.IsAlive && !lun.EngineWindowOpen) { lun.DevSkipWait(); ship.RepairHull(ship.HullMaxHp); yield return null; }
            bool opened = lun.EngineWindowOpen;
            float openedAt = Time.time;
            int prio = 0, prioWrongSide = 0;
            int exposedIdx = -1, otherIdx = -1;
            for (int i = 0; i < lun.EngineCount; i++)
            {
                var part = lun.EnginePart(i);
                if (part == null) continue;
                if (part.Priority) { prio++; if (lun.EngineIsPort(i) != lun.ExposedSidePort) prioWrongSide++; }
                if (lun.EngineIsPort(i) == lun.ExposedSidePort) { if (exposedIdx < 0) exposedIdx = i; }
                else if (otherIdx < 0) otherIdx = i;
            }
            Vector3 aim = lun.AimPointFor(ship.transform.position, false);
            bool aimOnEngine = false;
            for (int i = 0; i < lun.EngineCount; i++)
                if (lun.EngineIsPort(i) == lun.ExposedSidePort && lun.EngineNode(i) != null && (lun.EngineNode(i).position - aim).sqrMagnitude < 0.01f) aimOnEngine = true;
            if (opened) yield return CloseShot("lun_engine_window", lun.transform, 26f);
            if (lun.EngineWindowOpen) yield return AerialShot("lun_engine_window_top", lun.transform.position, f, 38f, 34f);
            // 열린 엔진 · 반대 현 엔진에 같은 피해 4 → 부위 피해 6 · 4
            float dExposed = 0f, dOther = 0f;
            if (opened && exposedIdx >= 0 && otherIdx >= 0)
            {
                var pe = lun.EnginePart(exposedIdx); var po = lun.EnginePart(otherIdx);
                float h0 = pe.Hp; lun.TakeDamage(new DamageInfo(4f, pe.Anchor.position, Vector3.down, DamageSource.Gun, "검증")); dExposed = h0 - pe.Hp;
                float h1 = po.Hp; lun.TakeDamage(new DamageInfo(4f, po.Anchor.position, Vector3.down, DamageSource.Gun, "검증")); dOther = h1 - po.Hp;
            }
            while (lun.EngineWindowOpen && Time.time - openedAt < 6f) { ship.RepairHull(ship.HullMaxHp); yield return null; }
            float lasted = Time.time - openedAt;
            int prioAfter = 0;
            for (int i = 0; i < lun.EngineCount; i++) if (lun.EnginePart(i) != null && lun.EnginePart(i).Priority) prioAfter++;
            _report.AppendLine($"- 통과 뒤 엔진 노출: 열림 {Yes(opened)} · 열린 쪽 {(lun.ExposedSidePort ? "좌현" : "우현")}(열릴 때 기함 쪽 = 같은 쪽 기대) · 우선 엔진 {prio}(기대 4, 반대 현 {prioWrongSide}) · 겨냥점 = 열린 엔진 {Yes(aimOnEngine)}");
            _report.AppendLine($"  - 같은 피해 4: 열린 엔진 −{dExposed:0.0}(기대 6) · 반대 현 엔진 −{dOther:0.0}(기대 4) · 창 {lasted:0.0}초(기대 {LunBoss.EngineWindowSeconds:0}) · 닫힌 뒤 우선 {prioAfter}(기대 0)");
            if (!opened) Fail("룬급이 지나가도 엔진 노출 창이 열리지 않음");
            if (prio != 4 || prioWrongSide != 0) Fail("엔진 노출 창이 한쪽 현 엔진 4기만 열지 않음");
            if (!aimOnEngine) Fail("엔진 노출 중 무장 겨냥점이 열린 엔진이 아님");
            if (Mathf.Abs(dExposed - 6f) > 0.05f || Mathf.Abs(dOther - 4f) > 0.05f) Fail("열린 엔진 피해 1.5배가 맞지 않음");
            if (Mathf.Abs(lasted - LunBoss.EngineWindowSeconds) > 0.6f || prioAfter != 0) Fail("엔진 노출 창이 3초 뒤 닫히지 않음");

            // ---- 2 재장전 단계 → 보급 바지선 표적
            lun.TakeDamage(new DamageInfo(lun.Definition.MaxHp * 0.4f, Vector3.zero, Vector3.down, DamageSource.Gun, "검증"));
            yield return null;
            var barge = lun.BargeTarget;
            bool registered = false;
            foreach (var t in TargetRegistry.HostileTo(CombatFaction.Player, TargetKind.Surface)) if (ReferenceEquals(t, barge)) registered = true;
            float bargeDist = barge != null ? Vector3.Distance(Flat(barge.transform.position), Flat(ship.transform.position)) : 0f;
            _report.AppendLine($"- 재장전 단계({lun.PhaseName}) → 보급 바지선 표적 {Yes(barge != null && barge.IsAlive)} · 표적 등록 {Yes(registered)} · 기함에서 {bargeDist:0}m · 체력 {RearmBarge.MaxHp:0}");
            if (barge == null || !barge.IsAlive || !registered) Fail("재장전 단계에 들어서도 보급 바지선이 표적으로 나타나지 않음");
            if (barge != null) yield return CloseShot("lun_rearm_barge", barge.transform, 30f);

            // ---- 3 재장전 중 바지선 격침 → 이수 · 다시 가지 않음 · 폭격 통과
            lun.DevSetAmmo(0);
            t0 = Time.time;
            while (Time.time - t0 < 45f && lun.IsAlive && lun.StateName != "Rearm") { lun.DevSkipWait(); ship.RepairHull(ship.HullMaxHp); yield return null; }
            bool wasRearm = lun.StateName == "Rearm";
            if (barge != null && barge.IsAlive) barge.TakeDamage(new DamageInfo(RearmBarge.MaxHp * 2f, barge.transform.position, Vector3.down, DamageSource.Missile, "검증"));
            yield return null;
            yield return null;
            string after = lun.StateName;
            bool lost = lun.BargeLost;
            int rearms = lun.DevRearms;
            bool wentBack = false;
            t0 = Time.time;
            int passesBefore = lun.DevPasses;
            bool bombPass = false;
            while (Time.time - t0 < 30f && lun.IsAlive && lun.DevPasses < passesBefore + 1)
            {
                lun.DevSkipWait();
                if (lun.StateName is "ToBarge" or "Land" or "Rearm") wentBack = true;
                if (lun.StateName == "Pass" && lun.CurrentPass == LunBoss.PassKind.Bomb) bombPass = true;
                ship.RepairHull(ship.HullMaxHp);
                yield return null;
            }
            _report.AppendLine($"- 재장전 중 바지선 격침: 재장전 중이었음 {Yes(wasRearm)} → {after}(기대 TakeOff) · 재장전 불가 {Yes(lost)} · 그 뒤 다시 재장전하러 감 {Yes(wentBack)}(기대 아니오) · 다음 통과 폭격 {Yes(bombPass)} · 재장전 {rearms}번");
            if (!wasRearm) Fail("룬급이 바지선에 내려앉아 재장전하지 않음");
            if (after != "TakeOff" || !lost) Fail("재장전 중 바지선을 부숴도 룬급이 이수하지 않음");
            if (wentBack) Fail("바지선이 없는데 룬급이 다시 재장전하러 감");
            if (!bombPass) Fail("바지선을 잃은 뒤 미사일 통과가 폭격 통과로 바뀌지 않음");

            for (int i = 0; i < modules.Length; i++) if (modules[i] != null) modules[i].enabled = wasOn[i];
            if (lun.IsAlive) lun.RemoveWithoutReward();
            CombatDevTools.ClearBattlefield();
        }

    }
}
#endif
