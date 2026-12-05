#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Game.Core;
using Game.World;
using Game.View;

namespace Game.Dev
{
    /// <summary>
    /// 로우폴리 환경 연결 M1(군도) 검사(2026-12-05, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 9장).
    ///   -lowPolyOnly: 테마 재질 교체(칸 없는 이름 보고) · 군도 장식 수(야자 · 맹그로브 · 수상 마을 · 산호 · 모래 물결 · 통발 · 작은 배) ·
    ///                 야자 실제 높이(요청서 5.2m) · 높이 예산 V2(놓인 L2 · L3 다시 재기 = 위반 0) · 물속 투영(찍힌 칸 수) ·
    ///                 가림 투명화 대상 · 테마를 끈 해역은 그대로 · 캡처(가까이 · 전경 · 디더).
    /// </summary>
    public partial class CombatVerificationRunner
    {
        public bool LowPolyOnly;

        private IEnumerator LowPolyCheck()
        {
            _report.AppendLine("\n## 로우폴리 환경 M1(군도)");
            var field = IslandField.Instance;
            var ship = GameManager.Instance.Player;
            if (field == null || ship == null) { Fail("로우폴리 검사: IslandField · 함선 없음"); yield break; }
            CombatDevTools.ClearBattlefield();
            var off = DisableWeapons(null);
            ship.DevRudderOverride = 0f;
            ship.SetEngineOrder(0f);
            IslandField.Disabled = true;
            field.ClearAll();
            yield return new WaitForSeconds(1f);

            var theme = SeaTheme.Current;
            _report.AppendLine($"- 지금 테마: {(theme != null ? theme.Kind.ToString() : "없음")} · 재질 원본 {(Resources.Load<Material>("LowPoly/MAT_LowPolyBase") != null ? "O" : "X")}/{(Resources.Load<Material>("LowPoly/MAT_LowPolyTerrain") != null ? "O" : "X")} · 셰이더 {(Shader.Find("Naval/LowPoly") != null ? "O" : "X")}");
            if (theme == null || theme.Kind != SeaKind.Archipelago) Fail("해역 밖 기본 테마가 군도가 아님");

            // 1) 자동 생성(시드 4개): 장식 수 · 재질 교체
            int p0 = ThemeDressing.Palms, m0 = ThemeDressing.Mangroves, v0 = ThemeDressing.Villages, c0 = ThemeDressing.Corals,
                r0 = ThemeDressing.Ripples, t0 = ThemeDressing.Traps, s0 = ThemeDressing.Skiffs, vt0 = ThemeDressing.VillageTries, vb0 = ThemeDressing.VillageBlocked;
            int islands = 0, lpRenderers = 0, oldRenderers = 0;
            foreach (int seed in new[] { 11, 22, 33, 44 })
            {
                field.ClearAll();
                IslandField.Disabled = false;
                field.Regenerate(seed, keepClearAroundPlayer: false);
                IslandField.Disabled = true;
                foreach (var i in Islands.All)
                {
                    islands++;
                    if (i.Root == null) continue;
                    foreach (var r in i.Root.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r is not MeshRenderer && r is not SkinnedMeshRenderer) continue;
                        bool lp = false, slotOld = false;
                        foreach (var m in r.sharedMaterials)
                        {
                            if (LowPolyMaterials.IsLowPoly(m)) lp = true;
                            else if (LowPolyMaterials.SlotOf(m) != null) slotOld = true;
                        }
                        if (lp) lpRenderers++;
                        if (slotOld) oldRenderers++;
                    }
                }
            }
            int palms = ThemeDressing.Palms - p0, mangroves = ThemeDressing.Mangroves - m0, villages = ThemeDressing.Villages - v0,
                corals = ThemeDressing.Corals - c0, ripples = ThemeDressing.Ripples - r0, traps = ThemeDressing.Traps - t0, skiffs = ThemeDressing.Skiffs - s0;
            _report.AppendLine($"- 자동 생성 섬 {islands}개(시드 4개): 로우폴리 재질 렌더러 {lpRenderers} · 칸이 있는데 안 바뀐 렌더러 {oldRenderers}");
            _report.AppendLine($"- 군도 장식: 야자 {palms} · 맹그로브 {mangroves} · 수상 마을 {villages} · 산호 {corals} · 모래 물결 {ripples} · 통발 {traps} · 작은 배 {skiffs} (수상 마을 시도 {ThemeDressing.VillageTries - vt0} · 막힌 자리 {ThemeDressing.VillageBlocked - vb0})");
            var unmapped = new List<string>(LowPolyMaterials.Unmapped);
            unmapped.Sort();
            _report.AppendLine($"- 칸 없는 재질 이름(그대로 둠) {unmapped.Count}: {(unmapped.Count == 0 ? "없음" : string.Join(", ", unmapped))}");
            if (lpRenderers == 0) Fail("자동 생성 섬에 로우폴리 재질이 하나도 없음");
            if (oldRenderers > 0) Fail("팔레트 칸 재질인데 로우폴리로 안 바뀐 렌더러가 있음");
            if (palms == 0 || mangroves == 0 || corals == 0) Fail("군도 장식(야자 · 맹그로브 · 산호) 중 하나가 0");

            // 2) 높이 예산 V2: 놓인 L2 · L3를 다시 잰다
            int checkedTall = 0, violations = 0;
            var bad = new List<string>();
            foreach (var p in PlacementRules.All)
            {
                if (p.Object == null || p.Island?.Root == null) continue;
                checkedTall++;
                float need = PlacementRules.NorthFactor * p.Height;
                float have = PlacementRules.NorthClearance(p.Object.position, p.Island);
                if (have + 0.05f < need) { violations++; if (bad.Count < 5) bad.Add($"{p.Object.name} 높이 {p.Height:0.#} 북쪽 {have:0.#}m(필요 {need:0.#})"); }
            }
            _report.AppendLine($"- 높이 예산(L2 · L3 북쪽 여유 ≥ 1.5h): 놓인 것 {checkedTall} · 위반 {violations} · 규칙 때문에 버린 자리 {PlacementRules.Rejected}" + (bad.Count > 0 ? $" ({string.Join(" / ", bad)})" : ""));
            if (violations > 0) Fail("높이 예산 위반(북쪽 여유 부족)");

            // 3) 야자 실제 높이 · 바람 재질
            float palmH = -1f; bool palmWind = false;
            foreach (var i in Islands.All)
            {
                if (i.Root == null) continue;
                foreach (Transform t in i.Root.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("NAT_Palm_LP")) continue;
                    var b = new Bounds(); bool any = false;
                    foreach (var r in t.GetComponentsInChildren<Renderer>())
                    {
                        if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
                        foreach (var m in r.sharedMaterials) if (m != null && m.HasFloat("_WindAmount") && m.GetFloat("_WindAmount") > 0f) palmWind = true;
                    }
                    if (any) palmH = b.size.y;
                    break;
                }
                if (palmH > 0f) break;
            }
            _report.AppendLine($"- 야자 실제 높이 {palmH:0.0}m(요청서 5.2m) · 잎 바람 {(palmWind ? "예" : "아니오")}");
            if (palmH > 0f && (palmH < 3.5f || palmH > 7.5f)) Fail("야자 높이가 요청서 크기와 크게 다름(축 · 단위 문제)");

            // 4) 함선 바로 북쪽에 녹색 섬 하나 — 장식 · 물속 투영 · 가림 투명화 · 캡처
            field.ClearAll();
            yield return null;
            var spot = ship.transform.position + Vector3.forward * 34f;
            var isle = field.PlaceDressed(spot, 14f, false, 7);
            ThemeDressing.Dress(isle);
            LowPolyMaterials.Apply(isle.Root);
            // 수상 마을 하나를 확률 없이 놓아 본다: 연결점이 해안에 붙는가 · 몸통이 물 위인가 · 섬 층 판정 상자
            var village = ThemeDressing.DevPlaceVillage(isle);
            if (village != null)
            {
                LowPolyMaterials.Apply(isle.Root);
                Transform socket = null;
                foreach (var t in village.GetComponentsInChildren<Transform>(true)) if (t.name == "ShoreConnection") socket = t;
                var sp = socket != null ? socket.position : village.transform.position;
                float ang = Mathf.Atan2(sp.z - isle.Center.z, sp.x - isle.Center.x);
                float shoreGap = new Vector2(sp.x - isle.Center.x, sp.z - isle.Center.z).magnitude - ThemeDressing.RimRadius(isle, ang);
                var vb = new Bounds(village.transform.position, Vector3.zero);
                foreach (var r in village.GetComponentsInChildren<Renderer>()) vb.Encapsulate(r.bounds);
                Collider solid = null;
                foreach (Transform t in isle.Root.transform) if (t.name == "Solid NAT_StiltVillage") solid = t.GetComponent<BoxCollider>();
                bool blocks = solid != null && solid.gameObject.layer == Islands.Layer && !Islands.IsClear(new Vector3(vb.center.x, 0f, vb.center.z), 0.5f);
                _report.AppendLine($"- 수상 마을(확률 없이): 연결점-해안 {shoreGap:+0.0;-0.0}m · 원점이 섬에서 {(village.transform.position - isle.Center).magnitude - isle.Radius:+0.0;-0.0}m · 크기 {vb.size.x:0.#}×{vb.size.y:0.#}×{vb.size.z:0.#} · 판정 상자 {(solid != null ? "O" : "X")} · 함선 막음 {(blocks ? "예" : "아니오")}");
                if (Mathf.Abs(shoreGap) > 2f) Fail("수상 마을 연결점이 해안선에서 2m 넘게 벗어남");
                if (vb.size.y > 6f) Fail("수상 마을이 누워 있거나 너무 큼(축 문제)");
                if (!blocks) Fail("수상 마을 판정 상자가 없음(함선이 뚫고 지나감)");
            }
            else _report.AppendLine($"- 수상 마을(확률 없이): 놓지 못함(막힌 자리 누적 {ThemeDressing.VillageBlocked})");
            if (village == null) Fail("시험 섬 남쪽 해안에 수상 마을을 놓지 못함");
            int seabedHere = 0;
            foreach (Transform t in isle.Root.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Seabed ")) seabedHere++;
            var seabed = SeabedProjection.Instance;
            int bakes0 = seabed != null ? seabed.Bakes : 0;
            if (seabed != null) seabed.Bake(new Vector2(ship.transform.position.x, ship.transform.position.z));
            yield return null; yield return null; yield return null;
            int covered = 0;
            if (seabed != null && seabed.Texture != null)
            {
                var prev = RenderTexture.active;
                RenderTexture.active = seabed.Texture;
                var tex = new Texture2D(seabed.Texture.width, seabed.Texture.height, TextureFormat.RGBA32, false);
                tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                tex.Apply();
                RenderTexture.active = prev;
                var px = tex.GetPixels32();
                for (int i = 0; i < px.Length; i += 4) if (px[i].a > 8) covered++;
                Object.Destroy(tex);
            }
            _report.AppendLine($"- 물속 투영: 섬 물속 장식 {seabedHere} · 찍은 횟수 {(seabed != null ? seabed.Bakes - bakes0 : 0)} · 찍힌 칸(4칸마다 1) {covered} · 전역 켜짐 {Shader.GetGlobalFloat("_NavalSeabedOn"):0}");
            if (seabed == null) Fail("물속 투영 없음");
            else if (seabedHere > 0 && covered == 0) Fail("물속 장식이 있는데 투영 무늬가 비어 있음");
            int mainSees = Camera.main != null ? (Camera.main.cullingMask >> ThemeDressing.SeabedLayer) & 1 : -1;
            _report.AppendLine($"- 주 카메라가 물속 층을 그림: {(mainSees == 1 ? "예(잘못)" : "아니오")}");
            if (mainSees == 1) Fail("주 카메라가 물속 층을 그림");

            yield return null;
            _report.AppendLine($"- 가림 투명화 대상 {OcclusionReveal.Count}개 · 전역 수 {Shader.GetGlobalFloat("_NavalRevealCount"):0}" + (OcclusionReveal.Count > 0 ? $" · 첫 대상 반경 {OcclusionReveal.Targets[0].w:0.#}m" : ""));
            if (OcclusionReveal.Count < 1) Fail("가림 투명화 대상에 내 함선이 없음");

            yield return CloseShot("lowpoly_isle_close", isle.Root.transform, isle.Radius * 2.4f + 14f);
            yield return Shot("lowpoly_isle_battle");

            // 함선을 섬 북쪽 뒤(카메라에서 섬 너머)로 옮겨 디더 확인 캡처
            var behind = spot + Vector3.forward * (isle.Radius + 6f);
            ship.transform.position = new Vector3(behind.x, ship.transform.position.y, behind.z);
            Physics.SyncTransforms();
            yield return new WaitForSeconds(0.3f);
            // 섬 북쪽 기슭(카메라에서 섬 너머)에 적 고속정 하나 — 탐지되면 붉은 실루엣
            var def = CombatDevTools.FindEnemy("ene_fastboat");
            Game.Enemies.EnemyController foe = null;
            if (def != null && Game.Enemies.EnemySpawner.Instance != null)
            {
                var fp = spot + Vector3.forward * (isle.Radius + 2f) + Vector3.right * 9f;
                foe = Game.Enemies.EnemySpawner.Instance.SpawnAt(def, new Vector3(fp.x, 0f, fp.z), Quaternion.LookRotation(Vector3.right));
            }
            yield return new WaitForSeconds(1.2f);
            if (foe != null) { foe.transform.position = new Vector3(spot.x + 9f, foe.transform.position.y, spot.z + isle.Radius + 2f); Physics.SyncTransforms(); }
            yield return null;
            var targeting = ship.GetComponentInChildren<Game.Combat.TargetingSystem>();
            bool foeDetected = false;
            if (targeting != null && foe != null) foreach (var t in targeting.DetectedSurface) if (ReferenceEquals(t, foe)) foeDetected = true;
            _report.AppendLine($"- 실루엣: 대상 {UnitSilhouette.Units}(적 {UnitSilhouette.EnemyUnits}) · 렌더러 {UnitSilhouette.Renderers} · 섬 북쪽 적 고속정 탐지 {(foeDetected ? "예" : "아니오")} · 실루엣에 있음 {(foe != null && UnitSilhouette.Drawn.Contains(foe.transform) ? "예" : "아니오")}");
            if (UnitSilhouette.Units < 1) Fail("실루엣 대상에 기함이 없음");
            if (foe != null && foeDetected != UnitSilhouette.Drawn.Contains(foe.transform)) Fail("실루엣이 탐지 여부와 다름(미탐지 적이 그려지거나 탐지된 적이 빠짐)");
            yield return Shot("lowpoly_reveal_on");
            OcclusionReveal.Disabled = true;
            UnitSilhouette.Disabled = true;
            yield return null;
            yield return Shot("lowpoly_reveal_off");
            OcclusionReveal.Disabled = false;
            UnitSilhouette.Disabled = false;
            CombatDevTools.ClearBattlefield();

            // 4-2) 실루엣 화소: 기함 바로 남쪽(카메라 쪽)에 높은 바위 재질 벽(가림 투명화 대상 아님) → 켬/끔 화소 차이
            field.ClearAll();
            yield return null;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(wall.GetComponent<Collider>());
            wall.name = "Silhouette test wall";
            var sp0 = ship.transform.position;
            wall.transform.position = new Vector3(sp0.x, 7f, sp0.z - 7f);
            wall.transform.localScale = new Vector3(22f, 14f, 3f);
            wall.GetComponent<MeshRenderer>().sharedMaterial = LowPolyMaterials.Get(SeaTheme.Current, "MAT_IslandRock", false);
            yield return new WaitForSeconds(0.4f);
            yield return new WaitForEndOfFrame();
            int silPixels = 0, silWhite = 0;
            {
                var cam = Camera.main;
                const int w = 960, h = 540;
                var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
                var prevT = cam.targetTexture; var prevA = RenderTexture.active;
                var on = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var offTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                cam.targetTexture = rt;
                UnitSilhouette.Disabled = false; cam.Render();
                RenderTexture.active = rt; on.ReadPixels(new Rect(0, 0, w, h), 0, 0); on.Apply();
                UnitSilhouette.Disabled = true; cam.Render();
                RenderTexture.active = rt; offTex.ReadPixels(new Rect(0, 0, w, h), 0, 0); offTex.Apply();
                UnitSilhouette.Disabled = false;
                cam.targetTexture = prevT; RenderTexture.active = prevA;
                RenderTexture.ReleaseTemporary(rt);
                var a = on.GetPixels32(); var b = offTex.GetPixels32();
                for (int i = 0; i < a.Length; i++)
                {
                    int d = Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b);
                    if (d < 30) continue;
                    silPixels++;
                    if (a[i].r > b[i].r && a[i].g > b[i].g && a[i].b > b[i].b) silWhite++;
                }
                Object.Destroy(on); Object.Destroy(offTex);
            }
            _report.AppendLine($"- 실루엣 화소(기함 앞 높이 14m 바위 벽, 960×540): 켬/끔 차이 {silPixels} · 그중 밝아진(흰 실루엣) {silWhite}");
            if (silPixels < 150 || silWhite < silPixels / 2) Fail("가려진 기함 실루엣이 그려지지 않음");
            yield return Shot("lowpoly_silhouette");
            Object.Destroy(wall);

            // 4-3) 기지 역할 상징물(C · M1 레이더 · 연료)
            yield return BaseRoleCheck(field, ship);

            // 5) 테마를 끄면 예전 재질 그대로
            field.ClearAll();
            SeaTheme.Disabled = true;
            var plain = field.PlaceDressed(ship.transform.position + Vector3.right * 40f, 12f, false, 3);
            ThemeDressing.Dress(plain);
            int lpPlain = 0;
            foreach (var r in plain.Root.GetComponentsInChildren<Renderer>(true))
                foreach (var m in r.sharedMaterials) if (LowPolyMaterials.IsLowPoly(m)) lpPlain++;
            SeaTheme.Disabled = false;
            _report.AppendLine($"- 테마를 끈 해역 섬: 로우폴리 재질 {lpPlain}");
            if (lpPlain > 0) Fail("테마를 끈 해역인데 로우폴리 재질이 붙음");

            field.ClearAll();
            IslandField.Disabled = false;
            ship.DevRudderOverride = null;
            ship.SetEngineOrder(0f);
            foreach (var d in off) if (d != null) d.enabled = true;
        }

        private IEnumerator BaseRoleCheck(IslandField field, Game.Ship.ShipController ship)
        {
            field.ClearAll();
            CombatDevTools.ClearBattlefield();
            CoastalBatteryFieldOff(true);
            Game.Enemies.BaseRoleField.Disabled = true;
            Game.Enemies.BaseRoleStructure.ResetStage();
            yield return null;

            // 대형 기지 섬 하나(역할 둘) — 함선 북쪽 70m
            var at = ship.transform.position + Vector3.forward * 70f;
            var info = field.PlaceKit(at, IslandBuilder.Kit.BaseL, 7);
            yield return null;
            var spots = new List<Game.Enemies.BaseRoleField.Spot>();
            Game.Enemies.BaseRoleField.CollectSpots(info, spots);
            _report.AppendLine($"- 기지 역할 자리(대형 기지): {spots.Count}곳 [{string.Join(", ", spots.ConvertAll(x => $"{x.Role} {Mathf.Atan2(x.Position.z - info.Center.z, x.Position.x - info.Center.x) * Mathf.Rad2Deg:0}°"))}]");
            if (spots.Count < 2) Fail("대형 기지 섬에 레이더 · 연료 자리가 둘 다 나오지 않음");
            var fieldInst = Game.Enemies.BaseRoleField.Instance;
            if (fieldInst == null) { Fail("BaseRoleField 없음"); yield break; }
            Game.Enemies.BaseRoleStructure radar = null, fuel = null;
            foreach (var sp in spots)
            {
                var e = fieldInst.Place(sp);
                if (e == null) continue;
                if (e.Role == Game.Enemies.BaseRole.Radar) radar = e; else fuel = e;
            }
            yield return new WaitForSeconds(0.3f);
            int budgetBad = 0;
            foreach (var e in new[] { radar, fuel })
                if (e != null && PlacementRules.NorthClearance(e.transform.position, info) + 0.05f < PlacementRules.NorthFactor * Game.Enemies.BaseRoleStructure.HeightOf(e.Role)) budgetBad++;
            bool radarRot = false;
            if (radar != null)
            {
                Transform piv = null;
                foreach (var t in radar.GetComponentsInChildren<Transform>(true)) if (t.name == "Pivot_Radar") piv = t;
                if (piv != null) { var r0 = piv.rotation; yield return new WaitForSeconds(0.3f); radarRot = Quaternion.Angle(r0, piv.rotation) > 2f; }
            }
            bool targetable = radar != null && TargetRegistryHas(radar) && fuel != null && TargetRegistryHas(fuel);
            _report.AppendLine($"- 세움: 레이더 {(radar != null ? $"O(체력 {radar.CurrentHp:0})" : "X")} · 연료 {(fuel != null ? $"O(체력 {fuel.CurrentHp:0})" : "X")} · 표적 등록 {(targetable ? "O" : "X")} · 레이더 회전 {(radarRot ? "예" : "아니오")} · 높이 예산 위반 {budgetBad}");
            if (radar == null || fuel == null) { Fail("레이더 · 연료 상징물을 세우지 못함"); yield break; }
            if (!targetable) Fail("역할 상징물이 표적 등록되지 않음");
            if (budgetBad > 0) Fail("역할 상징물 높이 예산 위반");
            string Size(Game.Enemies.BaseRoleStructure e)
            {
                var b = new Bounds(e.transform.position, Vector3.zero);
                foreach (var r in e.GetComponentsInChildren<Renderer>()) if (r.name != "Concrete base") b.Encapsulate(r.bounds);
                return $"{b.size.x:0.#}×{b.size.y:0.#}×{b.size.z:0.#}(꼭대기 y {b.max.y:0.#})";
            }
            _report.AppendLine($"- 크기(받침 뺀 렌더러 경계): 레이더 {Size(radar)}(요청서 10×9.8×8) · 연료 {Size(fuel)}(10×3.6×8)");
            yield return CloseShot("lowpoly_base_roles", info.Root.transform, info.Radius * 2.2f + 16f);
            int revealable = 0;
            foreach (var e in new[] { radar, fuel })
                foreach (var r in e.GetComponentsInChildren<Renderer>())
                    foreach (var m in r.sharedMaterials) if (LowPolyMaterials.IsLowPoly(m) && m.GetFloat("_Revealable") > 0.5f) revealable++;
            _report.AppendLine($"- 역할 상징물 재질 중 가림 투명화 대상: {revealable}(0이어야 — 쏠 표적은 지우지 않는다)");
            if (revealable > 0) Fail("적 역할 상징물이 가림 투명화로 지워질 수 있음");

            // 레이더 관측: 250m 안 해안포대 사거리 +20%
            var batDef = Game.Enemies.CoastalBatteryField.Instance != null ? Game.Enemies.CoastalBatteryField.Instance.Definition : null;
            Game.Enemies.CoastalBattery bat = null;
            if (batDef != null && Game.Enemies.EnemySpawner.Instance != null)
                bat = Game.Enemies.EnemySpawner.Instance.SpawnFixed(batDef, radar.transform.position + Vector3.right * 40f + Vector3.back * 10f, Quaternion.identity) as Game.Enemies.CoastalBattery;
            float rangeOn = bat != null ? bat.EffectiveRange : 0f;

            // 레이더 격파 → 잔해 · 증원 간격 ×1.15 · 포대 사거리 원래대로
            int ruins0 = Game.View.RuinSmoke.Placed;
            float interval0 = Game.Enemies.BaseRoleStructure.ReinforceInterval;
            radar.TakeDamage(new Game.Combat.DamageInfo(Game.Enemies.BaseRoleStructure.RadarHp * 3f, radar.transform.position, Vector3.forward, Game.Combat.DamageSource.Gun));
            yield return null;
            float rangeOff = bat != null ? bat.EffectiveRange : 0f;
            float interval1 = Game.Enemies.BaseRoleStructure.ReinforceInterval;
            _report.AppendLine($"- 레이더: 포대 사거리 {rangeOn:0.#} → 격파 뒤 {rangeOff:0.#}(×{(rangeOff > 0f ? rangeOn / rangeOff : 0f):0.00}, 기대 1.20) · 증원 간격 ×{interval0:0.00} → ×{interval1:0.00}(기대 1.15) · 잔해 {Game.View.RuinSmoke.Placed - ruins0}");
            if (bat != null && Mathf.Abs(rangeOn / Mathf.Max(0.01f, rangeOff) - 1.2f) > 0.01f) Fail("레이더 관측 포대 사거리 +20%가 맞지 않음");
            if (Mathf.Abs(interval1 / Mathf.Max(0.01f, interval0) - 1.15f) > 0.01f) Fail("레이더 격파 증원 간격 +15%가 맞지 않음");
            if (Game.View.RuinSmoke.Placed - ruins0 < 1) Fail("레이더 잔해가 남지 않음");

            // 연료 유폭: 10m 안 적 고속정 60 피해
            var boatDef = CombatDevTools.FindEnemy("ene_fastboat");
            Game.Enemies.EnemyController boat = null;
            if (boatDef != null) boat = Game.Enemies.EnemySpawner.Instance.SpawnAt(boatDef, fuel.transform.position + fuel.transform.forward * 9f, Quaternion.identity);
            yield return null;
            if (boat != null) { boat.transform.position = fuel.transform.position + fuel.transform.forward * 9f; Physics.SyncTransforms(); }
            float hp0 = boat != null ? boat.CurrentHp : 0f;
            ruins0 = Game.View.RuinSmoke.Placed;
            fuel.TakeDamage(new Game.Combat.DamageInfo(Game.Enemies.BaseRoleStructure.FuelHp * 3f, fuel.transform.position, Vector3.forward, Game.Combat.DamageSource.Gun));
            yield return null;
            float hp1 = boat != null && boat.IsAlive ? boat.CurrentHp : 0f;
            _report.AppendLine($"- 연료 유폭: 맞은 대상 {Game.Enemies.BaseRoleStructure.LastBlastHits} · 9m 앞 고속정 체력 {hp0:0} → {hp1:0}(피해 {hp0 - hp1:0}, 기대 60 또는 격침) · 잔해 {Game.View.RuinSmoke.Placed - ruins0}");
            if (boat != null && hp0 - hp1 < Mathf.Min(hp0, Game.Enemies.BaseRoleStructure.FuelDamage) - 0.5f) Fail("연료 유폭 피해가 반경 안 적에게 들어가지 않음");
            yield return new WaitForSeconds(0.6f);
            yield return CloseShot("lowpoly_base_roles_ruined", info.Root.transform, info.Radius * 2.2f + 16f);

            CombatDevTools.ClearBattlefield();
            Game.Enemies.BaseRoleStructure.ResetStage();
            Game.Enemies.BaseRoleField.Disabled = false;
            CoastalBatteryFieldOff(false);
            field.ClearAll();
        }

        private static void CoastalBatteryFieldOff(bool off) => Game.Enemies.CoastalBatteryField.Disabled = off;

        private static bool TargetRegistryHas(Game.Combat.ITargetable t)
        {
            foreach (var x in Game.Combat.TargetRegistry.Get(Game.Combat.TargetKind.Surface)) if (ReferenceEquals(x, t)) return true;
            return false;
        }
    }
}
#endif
