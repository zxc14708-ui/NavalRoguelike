#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Game.Combat;
using Game.Core;
using Game.Data;
using Game.Enemies;
using Game.Missions;
using Game.Modules;
using Game.World;

namespace Game.Dev
{
    /// <summary>
    /// 2스테이지 작전 검사(2026-12-01, Codex 제안 2단계, -straitOpOnly).
    ///   1 입구 보급대: 3척이 기함 뒤에 닻을 내림 · 표적 · 판정 상자 없음 · 가까이 낸 적이 보급대를 노리지 않음.
    ///   2 기슭 관측소: 앞쪽 약 200m 기슭 물가 · 신호선 1줄(출구 쪽).
    ///   3 군항이 열리면 관측소가 만 바깥에 있고 신호선이 안벽 포대 자리 2곳으로 · 출항 뒤 포대 2기로, 포대는 평소 수치.
    ///   4 관측소 격침 → 신호선 끊김 · 포대 관측 상실(사격 간격 ×1.6 · 사거리 ×0.7).
    ///   5 보급대 통과 넘기기: [Enter](Skip)로 바로 끝나고 탄약은 채운다.
    ///   6 보스 격침 → 통과 장면 9초 동안 정비가 열리지 않음 · 선두가 기함 옆에 붙어 호스 · 탄약 보급 → 정비: 2단계 블록 3장(서로 다름) → 고른 블록이 Lv2로 놓임.
    /// </summary>
    public partial class CombatVerificationRunner
    {
        public bool StraitOpOnly;

        private static Transform FindRuin(string name, Vector3 near)
        {
            Transform best = null;
            float bd = 16f;
            foreach (var r in Object.FindObjectsByType<Game.View.RuinSmoke>(FindObjectsSortMode.None))
            {
                if (r.name != name) continue;
                float d = Vector3.Distance(new Vector3(r.transform.position.x, 0f, r.transform.position.z), new Vector3(near.x, 0f, near.z));
                if (d < bd) { bd = d; best = r.transform; }
            }
            return best;
        }

        private IEnumerator StraitOpCheck()
        {
            _report.AppendLine("\n## 2스테이지 작전 — 입구 보급대 · 기슭 관측소 · 보급대 통과 · 2단계 블록 보상");
            var gm = GameManager.Instance;
            if (gm.State != GameState.Playing) gm.SetState(GameState.Playing);
            CombatDevTools.ClearBattlefield();
            var ship = gm.Player;
            var rb = ship.GetComponent<Rigidbody>();
            void Warp(Vector3 p, Vector3 fwd)
            {
                p.y = ship.transform.position.y;
                var rot = Quaternion.LookRotation(fwd, Vector3.up);
                if (rb != null) { rb.position = p; rb.rotation = rot; }
                ship.transform.SetPositionAndRotation(p, rot);
            }
            ship.DevRudderOverride = 0f;
            ship.SetEngineOrder(0f);

            var director = Object.FindFirstObjectByType<StageDirector>();
            if (director == null || director.Stages == null || director.Stages.Count < 2 || director.Stages[1] == null) { Fail("2스테이지 구성 없음"); yield break; }
            var stage2 = director.Stages[1];
            var firstRound = stage2.Get(0);
            RoundSet.Round bossRound = default;
            bool found = false;
            for (int i = 0; i < stage2.Count; i++) { var r = stage2.Get(i); if (r.Boss != null) { bossRound = r; found = true; } }
            if (!found) { Fail("2스테이지 보스 구간 없음"); yield break; }

            SeaRegion.Enter(SeaKind.Strait, ship.transform.position, ship.transform.forward);
            yield return new WaitForSecondsRealtime(1.5f);
            EnemySpawner.Instance.SetPhase(firstRound, ship.transform);
            EnemySpawner.Instance.HoldSpawns = true;
            CombatDevTools.ClearBattlefield();
            StraitOperation.BeginStage(ship, 2, false);
            yield return new WaitForSeconds(0.4f);
            var op = StraitOperation.Instance;
            if (op == null || !StraitOperation.Active) { Fail("좁은 수로 2스테이지에서 작전이 열리지 않음"); yield break; }

            // ---- 1 입구 보급대
            int targetables = 0, colliders = 0;
            float behind = 0f;
            foreach (var t in op.ConvoyShips)
            {
                if (t == null) continue;
                targetables += t.GetComponentsInChildren<ITargetable>(true).Length;
                colliders += t.GetComponentsInChildren<Collider>(true).Length;
                behind = Mathf.Min(behind, SeaRegion.Along(t.position) - SeaRegion.Along(ship.transform.position));
            }
            // 보급대 바로 옆에 적을 내고 4초 — 보급대를 노리면 안 된다
            var boatDef = CombatDevTools.FindEnemy("ene_fastboat");
            var spawned = new List<EnemyController>();
            if (boatDef != null && op.ConvoyCount > 0)
                for (int i = 0; i < 3; i++)
                {
                    Vector3 p = op.ConvoyShips[i % op.ConvoyCount].position + SeaRegion.ChannelRight * (6f + i * 3f);
                    var e = EnemySpawner.Instance.SpawnAt(boatDef, p, Quaternion.identity);
                    if (e != null) { e.DevFrozen = true; spawned.Add(e); }
                }
            int convoyEngaged = 0;
            float t0 = Time.time;
            while (Time.time - t0 < 4f)
            {
                foreach (var e in spawned)
                    if (e != null && e.IsAlive && e.EngagedTarget != null)
                        foreach (var c in op.ConvoyShips) if (c != null && e.EngagedTarget.IsChildOf(c)) convoyEngaged++;
                ship.RepairHull(ship.HullMaxHp);
                yield return null;
            }
            foreach (var e in spawned) if (e != null && e.IsAlive) e.RemoveWithoutReward();
            _report.AppendLine($"- 입구 보급대 {op.ConvoyCount}척(기대 3) · 기함 뒤 최대 {-behind:0}m · 표적 등록 {targetables}(기대 0) · 판정 상자 {colliders}(기대 0) · 옆에 낸 적이 보급대를 노린 프레임 {convoyEngaged}(기대 0)");
            if (op.ConvoyCount != 3) Fail("입구 보급대가 3척이 아님");
            if (targetables > 0 || colliders > 0) Fail("보급대에 표적 · 판정 상자가 남아 적이 노릴 수 있음");
            if (convoyEngaged > 0) Fail("적이 입구 보급대를 노림");
            if (op.ConvoyCount > 0) yield return AerialShot("straitop_convoy", op.ConvoyShips[0].position, SeaRegion.ChannelAxis, 45f, 32f);

            // ---- 2 기슭 관측소 · 신호선
            var post = op.Post;
            if (post == null || !post.IsAlive) { Fail("기슭 관측소가 서지 않음"); yield break; }
            float ahead = SeaRegion.Along(post.transform.position) - SeaRegion.Along(ship.transform.position);
            float ShoreGap(Vector3 p)
            {
                var f = IslandField.Instance;
                float a = SeaRegion.Along(p), lat = SeaRegion.Lateral(p);
                float shore = f != null ? IslandBuilder.BankShore(a, lat >= 0f ? 1 : -1, f.Seed) : SeaRegion.ChannelHalfWidth;
                return shore - Mathf.Abs(lat);   // 보이는 기슭 선까지(바다 쪽 +)
            }
            float room = ShoreGap(post.transform.position);
            bool registered = false;
            foreach (var t in TargetRegistry.HostileTo(CombatFaction.Player, TargetKind.Surface)) if (ReferenceEquals(t, post)) registered = true;
            yield return null;
            _report.AppendLine($"- 기슭 관측소: 앞쪽 {ahead:0}m(기대 {StraitOperation.PostAhead:0}) · 기슭까지 {room:0.0}m(물가 — 기대 0~4) · 표적 등록 {Yes(registered)} · 신호선 {op.SignalLineCount}줄(기대 1)");
            if (Mathf.Abs(ahead - StraitOperation.PostAhead) > 3f) Fail("관측소 자리가 앞쪽 200m가 아님");
            if (room < -0.5f || room > 4.5f) Fail("관측소가 기슭 물가에 있지 않음");
            if (!registered) Fail("관측소가 적 표적으로 등록되지 않음(무장이 겨누지 못함)");
            if (op.SignalLineCount != 1) Fail("관측소 신호선이 출구 쪽으로 그려지지 않음");
            yield return AerialShot("straitop_post", post.transform.position, SeaRegion.ChannelAxis, 34f, 22f);

            // ---- 3 군항이 열림 → 신호선이 포대 자리로 · 출항 뒤 포대로
            EnemySpawner.Instance.SetPhase(bossRound, ship.transform);
            yield return new WaitForSeconds(0.6f);
            var assault = EnemySpawner.Instance.GetComponent<HarborAssault>();
            bool postOutside = post.IsAlive && SeaRegion.HarborT(post.transform.position) < SeaRegion.HarborEntranceT - 40f;
            float room2 = ShoreGap(post.transform.position);
            int linesHarbor = op.SignalLineCount;
            _report.AppendLine($"- 군항 열림 → 관측소 옮김 {op.PostMoves}회 · 만 바깥 {Yes(postOutside)} · 기슭까지 {room2:0.0}m · 신호선 {linesHarbor}줄(기대 2 — 안벽 포대 자리)");
            if (!postOutside) Fail("군항이 열린 뒤 관측소가 만 안(바뀐 기슭)에 남음");
            if (room2 < -0.5f || room2 > 4.5f) Fail("옮긴 관측소가 기슭 물가에 있지 않음");
            if (linesHarbor != 2) Fail("군항이 열려도 신호선이 안벽 포대 자리로 이어지지 않음");
            Warp(HarborAssault.ArrivePoint + SeaRegion.HarborForward * 6f, SeaRegion.HarborForward);
            yield return new WaitForSeconds(0.6f);
            var batteries = new List<CoastalBattery>();
            if (assault != null) foreach (var b in assault.Batteries) if (b is CoastalBattery cb && cb.IsAlive) batteries.Add(cb);
            // 보스 · 호위는 치운다(포대 · 관측소만 본다)
            foreach (var t in new List<ITargetable>(TargetRegistry.HostileTo(CombatFaction.Player, TargetKind.Surface)))
                if (t is EnemyController e && e.IsAlive && e is not CoastalBattery && e != post) e.RemoveWithoutReward();
            EnemySpawner.Instance.HoldSpawns = true;
            yield return null;
            bool normal = batteries.Count > 0;
            foreach (var b in batteries) normal &= !b.Blinded && Mathf.Approximately(b.EffectiveCooldown, b.Definition.AttackCooldown);
            _report.AppendLine($"- 출항 → 해안포대 {batteries.Count}기 · 신호선 {op.SignalLineCount}줄(기대 {batteries.Count}) · 관측 정상(간격 {(batteries.Count > 0 ? batteries[0].EffectiveCooldown : 0f):0.0}초 · 사거리 {(batteries.Count > 0 ? batteries[0].EffectiveRange : 0f):0}m) {Yes(normal)}");
            if (batteries.Count != 2 || op.SignalLineCount != batteries.Count) Fail("신호선이 안벽 해안포대로 이어지지 않음");
            if (!normal) Fail("관측소가 살아 있는데 해안포대가 약해짐");
            if (batteries.Count > 0)
            {
                Vector3 mid = (post.transform.position + batteries[0].transform.position) * 0.5f;
                yield return AerialShot("straitop_signal", mid, SeaRegion.HarborForward, 150f, 120f);
            }

            // ---- 4 관측소 격침 → 신호선 끊김 · 포대 관측 상실
            post.TakeDamage(new DamageInfo(ObservationPost.MaxHp * 2f, post.transform.position, Vector3.forward, DamageSource.Gun));
            yield return null;
            bool blind = batteries.Count > 0;
            foreach (var b in batteries)
                blind &= b.IsAlive && b.Blinded && Mathf.Abs(b.EffectiveCooldown - b.Definition.AttackCooldown * CoastalBattery.BlindCooldown) < 0.01f
                         && Mathf.Abs(b.EffectiveRange - b.Definition.PreferredRange * CoastalBattery.BlindRange) < 0.01f;
            _report.AppendLine($"- 관측소 격침 → 신호선 끊김 {Yes(StraitOperation.SignalCut)} · 남은 신호선 {op.SignalLineCount}줄 · 포대 관측 상실 {Yes(blind)}(간격 {(batteries.Count > 0 ? batteries[0].EffectiveCooldown : 0f):0.0}초 · 사거리 {(batteries.Count > 0 ? batteries[0].EffectiveRange : 0f):0.0}m)");
            if (!StraitOperation.SignalCut || op.SignalLineCount != 0) Fail("관측소를 부숴도 신호선이 끊기지 않음");
            if (!blind) Fail("관측소를 부숴도 군항 포대 수치가 그대로");

            // 잔해(2026-12-01): 관측소 · 해안포대를 부수면 Codex 잔해(레이더 · 포대)가 남는다
            {
                Vector3 postAt = post.transform.position;
                GameObject postRuin = null;
                foreach (var r in Object.FindObjectsByType<Game.View.RuinSmoke>(FindObjectsSortMode.None))
                    if (r.name == "MIL_Ruins_Radar" && Vector3.Distance(Flat(r.transform.position), Flat(postAt)) < 4f) postRuin = r.gameObject;
                int battRuin = 0;
                if (batteries.Count > 0)
                {
                    var bat0 = batteries[0];
                    Vector3 at = bat0.transform.position;
                    int ruinsBefore = Game.View.RuinSmoke.Placed;
                    bat0.TakeDamage(new DamageInfo(bat0.Definition.MaxHp * 3f, at, Vector3.forward, DamageSource.Gun));
                    yield return null;
                    battRuin = Game.View.RuinSmoke.Placed - ruinsBefore;
                    yield return new WaitForSeconds(1.2f);   // 폭발이 걷힌 뒤 찍는다
                    var br = FindRuin("MIL_Ruins_Battery", at);
                    if (br != null) yield return CloseShot("straitop_battery_ruins", br, 18f);
                    if (br != null)
                    {
                        var rb2 = new Bounds(br.position, Vector3.zero); bool anyR = false; int rn = 0;
                        foreach (var r in br.GetComponentsInChildren<Renderer>(true)) { rn++; if (!anyR) { rb2 = r.bounds; anyR = true; } else rb2.Encapsulate(r.bounds); }
                        _report.AppendLine($"  - 포대 잔해 자리: 포대 y {at.y:0.00} · 잔해 원점 y {br.position.y:0.00} · 배율 {br.lossyScale.x:0.00} · 부모 {(br.parent != null ? br.parent.name : "없음")} · 렌더러 {rn} · 경계 {rb2.min.y:0.00}~{rb2.max.y:0.00} · 크기 {rb2.size.x:0.0}×{rb2.size.z:0.0}");
                    }
                }
                if (postRuin != null) yield return CloseShot("straitop_post_ruins", postRuin.transform, 18f);
                _report.AppendLine($"- 잔해: 관측소 → 레이더 잔해 {Yes(postRuin != null)} · 해안포대 격침 → 포대 잔해 {battRuin}개(기대 1)");
                if (postRuin == null) Fail("관측소를 부숴도 잔해가 남지 않음");
                if (batteries.Count > 0 && battRuin != 1) Fail("해안포대를 부숴도 잔해가 남지 않음");
                batteries.RemoveAt(0);
            }

            // ---- 5 통과 장면 넘기기(직접 틀기)
            Warp(SeaRegion.HarborPoint(-20f, 0f), SeaRegion.ChannelRight);
            bool skipDone = false;
            float skipAt = 0f;
            StraitOperation.PlayPassage(() => skipDone = true);
            yield return new WaitForSeconds(1.5f);
            bool playing = op.PassagePlaying;
            skipAt = Time.time;
            op.Skip();
            while (!skipDone && Time.time - skipAt < 2f) yield return null;
            _report.AppendLine($"- 통과 장면 넘기기: 틀어짐 {Yes(playing)} · [Enter] 뒤 {Time.time - skipAt:0.00}초에 끝남 {Yes(skipDone)} · 넘김 {Yes(op.PassageSkipped)} · 탄약 보급 {op.LastRefilled}기(0 이상)");
            if (!playing || !skipDone || !op.PassageSkipped || op.LastRefilled < 0) Fail("보급대 통과 장면을 넘기지 못함 · 넘겨도 보급이 빠짐");

            // ---- 6 보스 격침 → 통과 장면이 끝나야 정비 → 2단계 블록 3장
            StraitOperation.BeginStage(ship, 2, false);   // 작전을 새로(검사 — 군항은 열린 채)
            yield return new WaitForSeconds(0.3f);
            op = StraitOperation.Instance;
            int drained = 0;
            foreach (var m in ship.Grid.Modules)
                if (m?.Runtime is IAmmoUser user && user.Ammo != null && !user.Ammo.Infinite)
                {
                    while (user.Ammo.Current > 0 && user.Ammo.Consume()) { }
                    drained++;
                }
            var refitUi = Object.FindFirstObjectByType<Game.UI.RefitUI>(FindObjectsInactive.Include);
            var refit = Object.FindFirstObjectByType<Game.Refit.RefitController>();
            bool wanted = StraitOperation.WantsPassage;
            float b0 = Time.time;
            // 검사 환경은 StageDirector가 꺼져 있어(PrepareSandbox) 이벤트를 듣지 않는다 — 격침 처리를 직접 부른다(같은 길)
            Call(director, "OnBossDefeated");
            yield return null;
            bool refitDuring = false;
            bool shot = false;
            while (op.PassagePlaying && Time.time - b0 < 12f)
            {
                if (gm.State == GameState.Refit) refitDuring = true;
                if (!shot && Time.time - b0 > 4.6f)
                {
                    shot = true;
                    yield return AerialShot("straitop_passage", ship.transform.position, SeaRegion.ChannelRight, 46f, 36f);
                    continue;
                }
                yield return null;
            }
            float passage = Time.time - b0;
            float wait0 = Time.realtimeSinceStartup;
            while (gm.State != GameState.Refit && Time.realtimeSinceStartup - wait0 < 3f) yield return null;
            bool refitAfter = gm.State == GameState.Refit;
            _report.AppendLine($"- 보스 격침 → 통과 장면 원함 {Yes(wanted)} · {passage:0.0}초(기대 {StraitOperation.PassageSeconds:0}) · 그동안 정비 열림 {Yes(refitDuring)}(기대 아니오) · 끝난 뒤 정비 {Yes(refitAfter)}");
            _report.AppendLine($"  - 선두 보급선이 기함에 가장 가까이 {op.LeadClosest:0.0}m(기대 8~14) · 호스 {Yes(op.HoseShown)} · 탄약 보급 {op.LastRefilled}기(비운 무장 {drained})");
            if (!wanted || refitDuring || !refitAfter || passage < StraitOperation.PassageSeconds - 0.3f || passage > StraitOperation.PassageSeconds + 1.5f) Fail("보급대 통과 장면이 끝나기 전에 정비가 열리거나 장면이 9초가 아님");
            if (op.LeadClosest > 14f || op.LeadClosest < 8f || !op.HoseShown) Fail("선두 보급선이 기함 옆에 붙어 호스를 잇지 않음");
            if (drained > 0 && op.LastRefilled < drained) Fail("보급대 통과 뒤 비운 무장이 다 채워지지 않음");

            if (refitUi == null || !refitAfter) yield break;
            yield return new WaitForSecondsRealtime(0.2f);
            int cards = refitUi.CardCount, lv2 = 0;
            var defs = new HashSet<ModuleDefinition>();
            var names = new List<string>();
            for (int i = 0; i < cards; i++)
            {
                var c = refitUi.CardAt(i);
                if (c == null) continue;
                if (c.Kind == Game.Refit.RefitCardKind.Install && c.StartUpgradeLevel == 1 && c.Module != null && ModuleUpgrades.MaxLevel(c.Module) >= 1) lv2++;
                if (c.Module != null) defs.Add(c.Module);
                names.Add(c.Label);
            }
            yield return RefitShot(refitUi, "straitop_cards");
            _report.AppendLine($"- 정비 보상: 카드 {cards}장 · 2단계 블록 {lv2}장 · 서로 다른 블록 {defs.Count} · {string.Join(" / ", names)}");
            if (cards != 3 || lv2 != 3 || defs.Count != 3) Fail("보급대 보상이 서로 다른 2단계 블록 3장이 아님");

            // 첫 카드를 골라 놓는다 → Lv2로 설치(같은 블록 위면 한 단계 강화)
            var pick = refitUi.CardAt(0)?.Module;
            int before = 0, beforeMaxLv = 0;
            foreach (var m in ship.Grid.Modules) if (m != null && m.Definition == pick) { before++; beforeMaxLv = Mathf.Max(beforeMaxLv, m.Level); }
            Call(refitUi, "ChooseCard", 0);
            yield return null;
            var cursor = (Game.Ship.GridCoord)refitUi.GetType().GetField("_cursor", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(refitUi);
            refitUi.DevTryPlaceHeldAt(cursor);
            if (refitUi.UpgradeConfirmOpen) refitUi.DevAnswerUpgradeConfirm(true);
            yield return null;
            int after = 0, lvNew = 0;
            foreach (var m in ship.Grid.Modules) if (m != null && m.Definition == pick) { after++; lvNew = Mathf.Max(lvNew, m.Level); }
            bool placedLv2 = after > before ? lvNew >= 2 : lvNew > beforeMaxLv;
            _report.AppendLine($"- 고른 블록 {pick?.DisplayName}: {before} → {after}개 · 최고 Lv{beforeMaxLv} → Lv{lvNew} · 2단계로 들어감 {Yes(placedLv2)}");
            if (!placedLv2) Fail("보급대 보상 블록이 2단계로 놓이지 않음");
            StraitOperation.EndStage();
        }
    }
}
#endif
