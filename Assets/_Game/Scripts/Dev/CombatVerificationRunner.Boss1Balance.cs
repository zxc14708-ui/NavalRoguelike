#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using Game.Combat;
using Game.Core;
using Game.Enemies;
using Game.Ship;
using Game.World;

namespace Game.Dev
{
    /// <summary>
    /// 1스테이지 연안 경비정 밸런스 시뮬(2026-11-26, Codex 제안 1-4, -boss1BalanceOnly).
    /// 같은 기함 · 같은 시작 자리에서 두 조종 방식으로 실제 교전:
    ///   - 제자리: 기관 정지 · 타 중립(무장만 자동 사격).
    ///   - 파고들기: 평소엔 보스 함수·함미 쪽(정횡을 안 내줌) → 재장전 창이 열리면 그 현측 → 발사관 하나를 부수면 부서진 쪽 정횡에 붙어 따라감.
    /// 기함은 무적으로 두고 깎인 선체를 잰다(원래 선체만큼 깎이면 "격침"으로 셈). 목표: 파고들기 피해가 제자리보다 약 30% 적고, 제자리도 격침 전에 이긴다.
    /// 판정은 숫자 표만(수치 결정용) — 한 판도 못 돌면 실패.
    /// </summary>
    public partial class CombatVerificationRunner
    {
        public bool Boss1BalanceOnly;

        private IEnumerator Boss1BalanceCheck()
        {
            _report.AppendLine("\n## 1스테이지 연안 경비정 밸런스 — 제자리 vs 파고들기");
            var gm = GameManager.Instance;
            if (gm.State != GameState.Playing) gm.SetState(GameState.Playing);
            var ship = gm.Player;
            var rb = ship.GetComponent<Rigidbody>();
            var director = Object.FindFirstObjectByType<StageDirector>();
            if (director != null) director.enabled = false;
            EnemySpawner.Instance.enabled = false;
            var field = IslandField.Instance;
            if (field != null) { IslandField.Disabled = true; field.ClearAll(); }
            var def = CombatDevTools.FindEnemy("ene_boss");
            if (def == null) { Fail("ene_boss 정의 없음"); yield break; }
            float hullLimit = ship.Hull != null ? ship.Hull.HullHp : ship.Config != null ? ship.Config.HullMaxHp : 100f;
            const float Limit = 180f;
            Vector3 o = ship.transform.position;
            Quaternion o0 = ship.transform.rotation;
            _report.AppendLine($"- 손상 통제 켬 · 격침되면 그 판 끝 · 시작: 보스가 기함 앞 45m에서 옆을 보고 · 최대 {Limit:0}초 · 선체 {hullLimit:0}만큼 깎이면 \"격침\"");
            // 보스 직전 예시 무장: 출항 무장(기관포 2 · CIWS) + 76mm 함포 + 유도로켓(기관포 22m로는 33m에 머무는 보스에 닿지 않는다)
            var added = new List<Game.Modules.ModuleInstance>();
            foreach (var id in new[] { "mod_gun76", "mod_rocket" })
            {
                var m = CombatDevTools.InstallModuleNear(id, new GridCoord(0, 0), 8);
                if (m != null) added.Add(m);
            }
            ship.Systems?.Recalculate();
            var mods = new StringBuilder();
            foreach (var g in ship.Grid.Modules.Where(m => m != null && m.Definition != null).GroupBy(m => m.Definition.DisplayName)) mods.Append($"{g.Key}×{g.Count()} ");
            _report.AppendLine($"- 기함 블록: {mods}");
            _report.AppendLine("| 방식 | 판 | 격침까지(초) | 보스 격침(초) | 선체 손실 | 부서진 블록 | 일제사격 | 막아 냄 | 예고 중 파괴 | 열린 발사관 명중 | 부서진 쪽에 붙음 | 가장 큰 피해 |");
            _report.AppendLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
            var csv = new StringBuilder("mode,trial,virtual_death_s,boss_kill_s,hull_lost,blocks,salvos,blocked,cancelled,exposed_hits,dead_side_s\n");
            var rows = new List<(string mode, float lost, float kill, float death)>();
            s_pauseModuleHealing = true;
            var fire = ship.GetComponent<ShipFire>();
            var flood = ship.GetComponent<ShipFlooding>();

            // 지금 수치(2026-11-27 조정안 반영: 체력 750 · 미사일 17). 다른 안을 재 보려면 배율을 더한다(검증용 — 원본 데이터는 그대로)
            var configs = new (string name, float dmg, float hp)[] { ("지금", 1f, 1f) };
            foreach (var cfg in configs)
            foreach (string mode0 in new[] { "제자리", "파고들기" })
                for (int trial = 0; trial < 3; trial++)
                {
                    string mode = cfg.name == "지금" ? mode0 : $"{mode0}·{cfg.name}";
                    BossShip.DevMissileDamageScale = cfg.dmg;
                    CombatDevTools.ClearBattlefield();
                    RestoreAllBlocks(ship);
                    fire?.ExtinguishAll(); flood?.DrainAll();
                    MakeInvulnerable(ship);
                    ship.DevRudderOverride = 0f;
                    ship.SetEngineOrder(0f);
                    if (rb != null) { rb.position = o; rb.rotation = o0; rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
                    ship.transform.SetPositionAndRotation(o, o0);
                    Random.InitState(2000 + trial);
                    yield return new WaitForSeconds(0.5f);

                    Vector3 fwd = o0 * Vector3.forward; fwd.y = 0f; fwd.Normalize();
                    Vector3 right = Vector3.Cross(Vector3.up, fwd);
                    Quaternion bossRot = Quaternion.LookRotation(trial % 2 == 0 ? right : -right, Vector3.up);
                    var boss = EnemySpawner.Instance.SpawnAt(def, o + fwd * 45f, bossRot) as BossShip;
                    if (boss == null) { Fail("연안 경비정을 만들지 못함"); break; }
                    if (cfg.hp < 1f) boss.TakeDamage(new DamageInfo(def.MaxHp * (1f - cfg.hp), Vector3.zero, Vector3.down, DamageSource.Gun, "검증"));   // 맞은 자리 없는 피해 — 부위는 그대로
                    BossDuelLog.Begin("연안 경비정");
                    float hull0 = ship.HullHp, t0 = Time.time, death = -1f, kill = -1f;
                    var causes0 = new Dictionary<string, float>(ship.HullDamageByCause);
                    while (Time.time - t0 < Limit)
                    {
                        if (death < 0f && hull0 - ship.HullHp >= hullLimit) { death = Time.time - t0; break; }
                        if (boss == null || !boss.IsAlive || !boss.isActiveAndEnabled) { kill = Time.time - t0; break; }
                        if (mode0 == "파고들기") FlankPilot(ship, boss);
                        else { ship.DevRudderOverride = 0f; ship.SetEngineOrder(0f); }
                        yield return null;
                    }
                    float lost = hull0 - ship.HullHp;
                    float bossLeft = boss != null && boss.IsAlive ? boss.CurrentHp / Mathf.Max(1f, def.MaxHp) : 0f;
                    _report.AppendLine($"  - 보스 남은 체력 {bossLeft * 100f:0}% · 부위: {string.Join(" · ", boss != null ? boss.Parts.Parts.Select(x => $"{x.Name} {(x.Destroyed ? "파괴" : $"{x.Hp / Mathf.Max(1f, x.MaxHp) * 100f:0}%")}") : new string[0])}");
                    int blocks = ship.Grid.Modules.Count(m => m != null && m.IsDestroyed);
                    string top = "-"; float topV = 0f;
                    foreach (var kv in ship.HullDamageByCause)
                    {
                        float v = kv.Value - (causes0.TryGetValue(kv.Key, out var b) ? b : 0f);
                        if (v > topV) { topV = v; top = $"{kv.Key} {v:0}"; }
                    }
                    _report.AppendLine($"| {mode} | {trial + 1} | {(death < 0f ? "버팀" : $"{death:0}")} | {(kill < 0f ? "못 잡음" : $"{kill:0}")} | {lost:0} | {blocks} | " +
                                       $"{BossDuelLog.Salvos} | {BossDuelLog.Blocked} | {BossDuelLog.Cancelled} | {BossDuelLog.ExposedHits} | {BossDuelLog.DeadSideSeconds:0}초 | {top} |");
                    csv.AppendLine($"{mode},{trial + 1},{(death < 0f ? -1f : death):0.0},{(kill < 0f ? -1f : kill):0.0},{lost:0},{blocks},{BossDuelLog.Salvos},{BossDuelLog.Blocked},{BossDuelLog.Cancelled},{BossDuelLog.ExposedHits},{BossDuelLog.DeadSideSeconds:0.0}");
                    rows.Add((mode, lost, kill, death));
                    if (boss != null && boss.IsAlive) boss.RemoveWithoutReward();
                    BossDuelLog.Reset();
                    yield return null;
                }

            BossShip.DevMissileDamageScale = 1f;
            s_pauseModuleHealing = false;
            foreach (var m in added) CombatDevTools.RemoveModule(m);
            ship.Systems?.Recalculate();
            ship.DevRudderOverride = null;
            ship.SetEngineOrder(0f);
            CombatDevTools.ClearBattlefield();
            RestoreAllBlocks(ship);
            fire?.ExtinguishAll(); flood?.DrainAll();
            ship.RestoreHull(1f);
            File.WriteAllText(Path.Combine(OutputDirectory, "boss1_balance.csv"), csv.ToString(), new UTF8Encoding(false));
            if (rows.Count == 0) { Fail("밸런스 시뮬이 한 판도 돌지 않음"); yield break; }

            float Avg(string m, System.Func<(string mode, float lost, float kill, float death), float> f) { var s = rows.Where(r => r.mode == m).ToList(); return s.Count > 0 ? s.Average(f) : 0f; }
            foreach (var cfg in configs)
            {
                string S = cfg.name == "지금" ? "제자리" : $"제자리·{cfg.name}", F = cfg.name == "지금" ? "파고들기" : $"파고들기·{cfg.name}";
                // 초당 받은 피해로 비교(격침된 판은 버틴 시간이 짧다)
                float Rate(string m) { var s2 = rows.Where(r => r.mode == m).ToList(); return s2.Count == 0 ? 0f : s2.Average(r => r.lost / Mathf.Max(1f, r.kill >= 0f ? r.kill : r.death >= 0f ? r.death : Limit)); }
                float stayRate = Rate(S), flankRate = Rate(F);
                int stayWin = rows.Count(r => r.mode == S && r.kill >= 0f), flankWin = rows.Count(r => r.mode == F && r.kill >= 0f);
                float stayKill = Avg(S, r => r.kill < 0f ? Limit : r.kill), flankKill = Avg(F, r => r.kill < 0f ? Limit : r.kill);
                float saved = stayRate > 0f ? 1f - flankRate / stayRate : 0f;
                _report.AppendLine($"- [{cfg.name}: 미사일 ×{cfg.dmg:0.##} · 보스 체력 ×{cfg.hp:0.##}] 이긴 판 제자리 {stayWin}/{rows.Count(r => r.mode == S)} · 파고들기 {flankWin}/{rows.Count(r => r.mode == F)} · " +
                                   $"초당 받은 피해 제자리 {stayRate:0.00} · 파고들기 {flankRate:0.00} → 파고들기가 {saved * 100f:0}% 덜 맞음(목표 약 30%) · 보스 격침 평균 제자리 {stayKill:0}초 · 파고들기 {flankKill:0}초");
            }
            _report.AppendLine("- 원자료 boss1_balance.csv");

            if (director != null) director.enabled = true;
            EnemySpawner.Instance.enabled = true;
            if (field != null) { IslandField.Disabled = false; field.Regenerate(0); }
        }

        /// <summary>
        /// 파고들기 조종: 평소엔 보스 함수·함미 쪽 28m(정횡을 내주지 않는다) → 재장전 창이면 그 현측 → 발사관 하나가 부서졌으면 부서진 쪽 정횡.
        /// 25m 안(보스 함포 거리)에는 들어가지 않는다. 목표 자리는 보스 속도로 1초 앞을 본다.
        /// </summary>
        private static void FlankPilot(ShipController ship, BossShip boss)
        {
            Transform b = boss.transform;
            Vector3 bf = b.forward; bf.y = 0f; bf.Normalize();
            Vector3 br = Vector3.Cross(Vector3.up, bf);
            Vector3 me = ship.transform.position;
            Vector3 local = b.InverseTransformPoint(me);
            int side = local.x >= 0f ? 1 : -1;
            const float R = 30f;
            var star = boss.BankOnSide(1); var port = boss.BankOnSide(-1);
            bool starDead = star == null || star.Destroyed, portDead = port == null || port.Destroyed;
            Vector3 want;
            if (boss.GunsOnly)
                want = b.position - bf * R;                                  // 함포 돌격: 함미 쪽으로 거리를 둔다
            else if (starDead != portDead)
                want = b.position + br * (starDead ? 1f : -1f) * R;          // 부서진 쪽 정횡에 붙는다
            else if (boss.DevBroadside == BossShip.Broadside.Window && boss.ExposedBank != null)
                want = b.position + br * (boss.ExposedBank == star ? 1f : -1f) * R;   // 열린 발사관 쪽
            else
            {
                // 함수·함미 중 가까운 쪽, 내가 있는 현 쪽으로 20° 비킨 자리
                float ahead = local.z >= 0f ? 1f : -1f;
                Vector3 axis = bf * ahead;
                want = b.position + Quaternion.AngleAxis(20f * side * ahead, Vector3.up) * axis * R;
            }
            var bossRb = boss.GetComponent<Rigidbody>();
            if (bossRb != null) want += bossRb.linearVelocity * 1f;
            Vector3 to = want - me; to.y = 0f;
            float dist = to.magnitude;
            Vector3 heading = ship.transform.forward; heading.y = 0f;
            Vector3 goal = dist > 6f ? to : bf;   // 자리에 닿으면 보스와 나란히
            // 보스에게서 25m 안으로 들어가는 길이면 바깥으로 밀어낸다
            Vector3 away = me - b.position; away.y = 0f;
            if (away.magnitude < 27f) goal += away.normalized * 12f;
            float ang = Vector3.SignedAngle(heading, goal, Vector3.up);
            ship.DevRudderOverride = Mathf.Clamp(ang / 35f, -1f, 1f);
            ship.SetEngineOrder(dist > 12f ? 1f : dist > 6f ? 0.6f : 0.4f);
        }
    }
}
#endif
