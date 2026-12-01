#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Game.Combat;
using Game.Core;
using Game.Enemies;
using Game.World;

namespace Game.Dev
{
    /// <summary>
    /// 항공전함 엘리베이터 "이번 출격" 검사(2026-11-27, Codex 제안 3단계, -carrierSortieOnly).
    ///   1 안 때리면: 2기 × 3판 = 6기, 보스 막대 다음 공격에 "드론 출격 6기".
    ///   2 판마다 열린 엘리베이터를 때리면: 1단계(한 칸)만큼 → 그 판 1기, 2단계 → 0기, 안 때린 판 → 2기 = 3/6.
    ///     실린 사본이 맞는 순간 사라지고, 다음 공격 줄의 남은 수가 준다 · 끝나면 한 번 알림 · 보스전 요약 "드론 출격 3/6기".
    ///   3 닫혀 있을 때(다 올라온 뒤) 때린 피해는 세지 않는다.
    /// </summary>
    public partial class CombatVerificationRunner
    {
        public bool CarrierSortieOnly;

        private IEnumerator CarrierSortieCheck()
        {
            _report.AppendLine("\n## 항공전함 엘리베이터 — 이번 출격 줄이기");
            var gm = GameManager.Instance;
            if (gm.State != GameState.Playing) gm.SetState(GameState.Playing);
            var ship = gm.Player;
            var field = IslandField.Instance;
            if (field != null) { IslandField.Disabled = true; field.ClearAll(); }
            CombatDevTools.ClearBattlefield();
            var off = DisableWeapons(null);
            var escorts = new List<Behaviour>();
            foreach (var e in Object.FindObjectsByType<Game.TaskForce.EscortDefense>(FindObjectsSortMode.None)) if (e.enabled) { e.enabled = false; escorts.Add(e); }
            ship.DevRudderOverride = 0f;
            ship.SetEngineOrder(0f);
            yield return new WaitForSeconds(0.5f);

            var def = CombatDevTools.FindEnemy("ene_boss2");
            if (def == null) { Fail("ene_boss2 정의 없음"); yield break; }
            var banners = new List<string>();
            void OnBanner(string m) => banners.Add(m);
            GameEvents.BossPhaseChanged += OnBanner;

            Vector3 o = ship.transform.position;
            Vector3 at = o + Vector3.forward * 45f;
            var boss = EnemySpawner.Instance.SpawnAt(def, at, Quaternion.LookRotation(Vector3.right)) as HybridBattleshipBoss;
            if (boss == null) { Fail("항공전함 생성 실패"); GameEvents.BossPhaseChanged -= OnBanner; yield break; }
            boss.DevStationary = true;
            boss.transform.SetPositionAndRotation(at, Quaternion.LookRotation(Vector3.right));
            yield return new WaitForSeconds(0.3f);
            BossDuelLog.Begin(def.DisplayName);   // 검증용 보스는 보상 진영이 아닐 수 있어 직접 연다
            BossParts.Part elev = null; foreach (var p in boss.Parts.Parts) if (p.Name == "엘리베이터") elev = p;
            float step = boss.LiftDamageStep;
            _report.AppendLine($"- 엘리베이터 체력 {elev?.MaxHp:0} · 한 칸 {step:0.0}(엘리베이터 체력의 {step / Mathf.Max(1f, elev != null ? elev.MaxHp : 1f) * 100f:0}%) · 판 {2}기 × 3판");

            IEnumerator RunCycle(System.Func<int, float> damagePerLift, System.Action<string> line)
            {
                int launched0 = boss.DevDronesLaunched, stopped0 = boss.DevDronesStopped;
                var it = typeof(HybridBattleshipBoss).GetMethod("ElevatorCycle", Inst).Invoke(boss, null) as IEnumerator;
                boss.StartCoroutine(it);
                yield return null;
                string firstNext = boss.NextAttack.name;
                int lift = -1; bool hitThisLift = false, closedHit = false;
                var seenAfterHit = new List<string>();
                float prev = 0f, t0 = Time.time;
                int onPlateAfterHit = -1;
                while (Time.time - t0 < 20f && (boss.SortieRemaining > 0 || boss.Elevator01 > 0.01f))
                {
                    ship.RestoreHull(1f);
                    float e = boss.Elevator01;
                    if (e > 0.02f && prev <= 0.02f) { lift++; hitThisLift = false; }
                    // 판이 바닥에서 드론을 실은 뒤(사본이 보일 때) · 올라오기 전에 때린다
                    if (lift >= 0 && !hitThisLift && e > 0.99f && boss.DronesOnElevator > 0 && boss.ElevatorExposed)
                    {
                        hitThisLift = true;
                        float dmg = damagePerLift(lift);
                        if (dmg > 0f)
                        {
                            boss.TakeDamage(new DamageInfo(dmg, boss.ElevatorAnchor.position + Vector3.up * 0.1f, Vector3.down, DamageSource.Gun, "검증"));
                            yield return null;
                            onPlateAfterHit = boss.DronesOnElevator;
                            seenAfterHit.Add($"{lift + 1}판 피해 {dmg:0} → 실린 {boss.DronesOnElevator}기 · \"{boss.NextAttack.name}\"");
                        }
                    }
                    // 다 올라와 닫힌 뒤(발진 직전)에 때린 것은 세지 않는다 — 마지막 판에서 한 번
                    if (lift == 2 && !closedHit && prev > 0.05f && e <= 0.02f && !boss.ElevatorExposed)
                    {
                        closedHit = true;
                        boss.TakeDamage(new DamageInfo(step * 3f, boss.ElevatorAnchor.position + Vector3.up * 0.1f, Vector3.down, DamageSource.Gun, "검증"));
                    }
                    prev = e;
                    yield return null;
                }
                yield return new WaitForSeconds(0.6f);
                line($"처음 다음 공격 \"{firstNext}\" · 띄움 {boss.DevDronesLaunched - launched0} · 막음 {boss.DevDronesStopped - stopped0}" +
                     (seenAfterHit.Count > 0 ? " · " + string.Join(" / ", seenAfterHit) : ""));
                foreach (var d in Object.FindObjectsByType<KamikazeDrone>(FindObjectsSortMode.None)) if (d.IsAlive) d.RemoveWithoutReward();
            }

            // 1) 안 때림
            int l1 = boss.DevDronesLaunched;
            string r1 = "";
            yield return RunCycle(_ => 0f, s => r1 = s);
            int launchedA = boss.DevDronesLaunched - l1;
            _report.AppendLine($"- 안 때림: {r1}");
            if (launchedA != 6) Fail($"안 때렸는데 드론이 6기가 아님({launchedA})");
            if (!r1.Contains("드론 출격 6기")) Fail("엘리베이터가 돌 때 보스 막대에 \"드론 출격 6기\"가 안 나옴");
            int bannersA = banners.FindAll(b => b.Contains("엘리베이터 타격")).Count;

            // 2) 1판 한 칸 · 2판 두 칸 · 3판 안 때림(+ 닫힌 뒤 피해는 무시)
            int l2 = boss.DevDronesLaunched, s2 = boss.DevDronesStopped;
            string r2 = "";
            float[] plan = { step * 1.05f, step * 2.1f, 0f };
            yield return RunCycle(i => i < plan.Length ? plan[i] : 0f, s => r2 = s);
            int launchedB = boss.DevDronesLaunched - l2, stoppedB = boss.DevDronesStopped - s2;
            _report.AppendLine($"- 판마다 때림(1판 1칸 · 2판 2칸 · 3판 없음 · 3판 닫힌 뒤 3칸): {r2}");
            bool countsOk = launchedB == 3 && stoppedB == 3;
            if (!countsOk) Fail($"엘리베이터 피해만큼 드론이 줄지 않음(띄움 {launchedB} · 막음 {stoppedB}, 기대 3 · 3)");
            if (!r2.Contains("실린 1기") || !r2.Contains("실린 0기")) Fail("맞은 만큼 실린 드론 사본이 사라지지 않음");
            if (!r2.Contains("드론 출격 5기") ) Fail("1판 피해 뒤 다음 공격 줄의 남은 수가 6 → 5로 줄지 않음");
            var banner = banners.FindLast(b => b.Contains("엘리베이터 타격"));
            _report.AppendLine($"  - 알림: \"{banner}\" · 안 때린 출격에서는 알림 없음 {Yes(bannersA == 0)}");
            if (banner == null || !banner.Contains("6기 중 3기")) Fail("줄인 출격이 끝나도 알림이 없음(또는 수가 틀림)");
            string duel = BossDuelLog.Line();
            _report.AppendLine($"  - 보스전 요약: \"{duel.Split('\n')[0]}\"");
            if (!duel.Contains("드론 출격 9/12기")) Fail("보스전 요약의 드론 출격 수가 틀림(기대 9/12 — 두 번 출격 중 3기 막음)");
            yield return CloseShot("carrier_sortie_elevator", boss.ElevatorAnchor, 12f);

            GameEvents.BossPhaseChanged -= OnBanner;
            BossDuelLog.Reset();
            if (boss.IsAlive) boss.RemoveWithoutReward();
            ship.DevRudderOverride = null;
            foreach (var w in off) if (w != null) w.enabled = true;
            foreach (var e in escorts) if (e != null) e.enabled = true;
            CombatDevTools.ClearBattlefield();
            if (field != null) { IslandField.Disabled = false; field.Regenerate(0); }
        }
    }
}
#endif
