#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Game.Core;
using Game.World;

namespace Game.Dev
{
    /// <summary>
    /// 로우폴리 환경 D(좁은 수로) 검사(2026-12-06, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 9-2 D).
    ///   -straitThemeOnly: 물길을 동서로 열어(북쪽 기슭 = 앞면이 보이는 쪽, 남쪽 기슭 = 카메라 쪽) 시드 3개로 기슭을 만든 뒤
    ///     기슭 재질 교체 · 장식 수(침엽수 · 절벽 면 · 옛 요새 · 항로 표지 · 도로/철로 조각 · 바위 곶) · 카메라 쪽 기슭 물가 12m 안 높이(≤ 6m, D4) ·
    ///     절벽 면(앞면이 물 쪽 · 위 테두리가 땅속 · 땅 위로 보이는 몫) · 도로 이음 간격 · 항로 표지(번갈아 · 붉은색 없음 · 등불) ·
    ///     바위 곶(판정 · 방향) · 높이 예산 V2 위반 0 · 흰 항로 부표(D5) · 테마를 끄면 예전 그대로 · 캡처.
    /// </summary>
    public partial class CombatVerificationRunner
    {
        public bool StraitThemeOnly;

        private IEnumerator StraitThemeCheck()
        {
            _report.AppendLine("\n## 로우폴리 환경 D(좁은 수로)");
            var field = IslandField.Instance;
            var ship = GameManager.Instance.Player;
            if (field == null || ship == null) { Fail("수로 테마 검사: IslandField · 함선 없음"); yield break; }
            CombatDevTools.ClearBattlefield();
            var off = DisableWeapons(null);
            ship.DevRudderOverride = 0f;
            ship.SetEngineOrder(0f);
            CoastalBatteryFieldOff(true);
            IslandField.Disabled = true;
            field.ClearAll();
            SeaRegion.Enter(SeaKind.Strait, ship.transform.position, Vector3.right);   // 물길 동서 — 오른쪽(+1) 기슭이 남쪽 = 카메라 쪽
            yield return new WaitForSeconds(0.5f);
            var theme = SeaTheme.Current;
            bool camRight = IslandBuilder.CameraSideBank(1), camLeft = IslandBuilder.CameraSideBank(-1);
            _report.AppendLine($"- 테마: {(theme != null ? theme.Kind.ToString() : "없음")} · 카메라 쪽 기슭: 오른쪽(남) {(camRight ? "예" : "아니오")} · 왼쪽(북) {(camLeft ? "예" : "아니오")}");
            if (theme == null || theme.Kind != SeaKind.Strait) Fail("수로 해역인데 수로 테마가 아님");
            if (!camRight || camLeft) Fail("동서 물길에서 카메라 쪽 기슭 판정이 남쪽 하나가 아님");

            int pines0 = IslandBuilder.BankPines, cliffs0 = IslandBuilder.BankCliffFaces, forts0 = IslandBuilder.BankForts,
                markers0 = IslandBuilder.BankMarkers, roads0 = IslandBuilder.BankRoadPieces, spits0 = IslandBuilder.FjordSpits, white0 = IslandBuilder.WhitenedBuoyMaterials;
            int segments = 0, lp = 0, oldSlot = 0, capChecked = 0, capBad = 0;
            float camMax = 0f, frontMax = 0f, roadGapMax = 0f, roadLift = 0f, roadLiftMin = 99f;
            int faces = 0, faceAway = 0, rimVerts = 0, rimFloat = 0, faceVerts = 0, faceVisible = 0;
            int markersL = 0, markersR = 0, markersWrong = 0, markersRed = 0, markersLamp = 0, buoys = 0, buoysRed = 0;
            int spits = 0, spitsSolid = 0, spitsAligned = 0;
            Transform cliffShot = null, campShot = null;
            var faceDiag = new List<string>();
            var temp = new List<MeshCollider>();
            foreach (int seed in new[] { 12, 23, 34 })
            {
                field.ClearAll();
                IslandField.Disabled = false;
                field.Regenerate(seed, keepClearAroundPlayer: false);
                IslandField.Disabled = true;
                yield return null;
                Physics.SyncTransforms();
                // 땅 높이를 재려고 기슭 지형 메시에 잠시 메시 콜라이더(레이 판정용)
                temp.Clear();
                foreach (var (index, left, right) in field.Banks)
                    foreach (var info in new[] { left, right })
                    {
                        var land = info?.Root != null ? info.Root.transform.Find("Bank land") : null;
                        if (land == null) continue;
                        var mc = land.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = land.GetComponent<MeshFilter>().sharedMesh;
                        temp.Add(mc);
                    }
                Physics.SyncTransforms();
                float Ground(Vector3 p)
                {
                    float best = float.NegativeInfinity;
                    foreach (var hit in Physics.RaycastAll(new Vector3(p.x, 60f, p.z), Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
                        if (hit.collider is MeshCollider m && temp.Contains(m)) best = Mathf.Max(best, hit.point.y);
                    return best;
                }

                var routes = new Dictionary<int, List<(int index, Transform t)>> { [-1] = new(), [1] = new() };
                foreach (var (index, left, right) in field.Banks)
                {
                    segments++;
                    foreach (var (info, side) in new[] { (left, -1), (right, 1) })
                    {
                        if (info?.Root == null) continue;
                        var root = info.Root.transform;
                        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                        {
                            if (r is not MeshRenderer) continue;
                            bool isLp = false, isOld = false;
                            foreach (var m in r.sharedMaterials) { if (LowPolyMaterials.IsLowPoly(m)) isLp = true; else if (LowPolyMaterials.SlotOf(m) != null) isOld = true; }
                            if (isLp) lp++;
                            if (isOld) oldSlot++;
                        }
                        // D4: 물가 12m 안 꼭짓점 높이
                        var landT = root.Find("Bank land");
                        if (landT != null && IslandBuilder.BankThemeWeight(index * IslandBuilder.BankSegmentLength) >= 0.999f)
                        {
                            foreach (var v in landT.GetComponent<MeshFilter>().sharedMesh.vertices)
                            {
                                float along = index * IslandBuilder.BankSegmentLength + v.z;
                                float u = Mathf.Abs(v.x) - IslandBuilder.BankShore(along, side, seed);
                                if (u < 0.5f || u > IslandBuilder.CameraCapNear) continue;
                                if (IslandBuilder.CameraSideBank(side))
                                {
                                    capChecked++;
                                    camMax = Mathf.Max(camMax, v.y);
                                    if (v.y > IslandBuilder.CameraCapHeight + 0.05f) capBad++;
                                }
                                else frontMax = Mathf.Max(frontMax, v.y);
                            }
                        }
                        foreach (Transform c in root)
                        {
                            if (c.name == "Bank route") routes[side].Add((index, c));
                            else if (c.name == "Cliff face")
                            {
                                faces++;
                                if (cliffShot == null) cliffShot = c;
                                var fwd = c.rotation * Vector3.forward; fwd.y = 0f;
                                if (Vector3.Dot(fwd.normalized, IslandBuilder.BankWaterDir(side)) < 0.85f) faceAway++;
                                var pts = new List<Vector3>();
                                foreach (var mf in c.GetComponentsInChildren<MeshFilter>())
                                    if (mf.sharedMesh != null) foreach (var v in mf.sharedMesh.vertices) pts.Add(mf.transform.TransformPoint(v));
                                float top = float.MinValue, bot = float.MaxValue;
                                foreach (var p in pts) { top = Mathf.Max(top, p.y); bot = Mathf.Min(bot, p.y); }
                                if (faceDiag.Count < 4)
                                {
                                    // 진단: 위 · 아래 줄의 물가 거리(u) · 높이 · 그 자리 땅
                                    Vector3 rimC = Vector3.zero, botC = Vector3.zero; int nr = 0, nb = 0;
                                    foreach (var p in pts) { if (p.y >= top - 0.7f) { rimC += p; nr++; } if (p.y <= bot + 0.5f) { botC += p; nb++; } }
                                    rimC /= Mathf.Max(1, nr); botC /= Mathf.Max(1, nb);
                                    float U(Vector3 w) { float a = SeaRegion.Along(w); return Mathf.Abs(SeaRegion.Lateral(w)) - IslandBuilder.BankShore(a, side, seed); }
                                    float h = IslandBuilder.BankHeight(SeaRegion.Along(c.position), side, seed);
                                    faceDiag.Add($"h {h:0.0} · 아래 u {U(botC):0.0} y {botC.y:0.0}(땅 {Ground(botC):0.0}) · 위 u {U(rimC):0.0} y {rimC.y:0.0}(땅 {Ground(rimC):0.0}) · 축척 {c.localScale.y:0.00} · 기울기 {c.localEulerAngles.x:0}°");
                                }
                                foreach (var p in pts)
                                {
                                    float g = Ground(p);
                                    if (float.IsNegativeInfinity(g)) continue;
                                    faceVerts++;
                                    if (p.y > g + 0.05f) faceVisible++;
                                    if (p.y >= top - 0.7f) { rimVerts++; if (p.y > g + 0.3f) rimFloat++; }
                                }
                            }
                            else if (c.name.StartsWith("Channel marker"))
                            {
                                bool port = c.name.EndsWith("port");
                                if (side < 0) markersL++; else markersR++;
                                if (port != (side < 0)) markersWrong++;
                                foreach (var r in c.GetComponentsInChildren<Renderer>())
                                    foreach (var m in r.sharedMaterials) { var slot = LowPolyMaterials.SlotOf(m); if (slot == "Emergency Red" || slot == "MAT_IslandRed" || (m != null && m.name.Contains("Red"))) markersRed++; }
                                if (c.GetComponent<Game.View.NightLampSet>() != null) markersLamp++;
                            }
                        }
                        if (campShot == null && IslandBuilder.CameraSideBank(side)) campShot = root;
                    }
                }
                // 도로 · 철로: 한쪽 기슭의 조각을 구간 · 순서대로 이어 재기
                foreach (var side in new[] { -1, 1 })
                {
                    var list = routes[side];
                    list.Sort((a, b) => a.index != b.index ? a.index.CompareTo(b.index) : a.t.GetSiblingIndex().CompareTo(b.t.GetSiblingIndex()));
                    for (int i = 0; i < list.Count; i++)
                    {
                        var t = list[i].t;
                        float g = Ground(t.position);
                        if (!float.IsNegativeInfinity(g)) { float lift = t.position.y - g; roadLift = Mathf.Max(roadLift, lift); roadLiftMin = Mathf.Min(roadLiftMin, lift); }
                        if (i == 0) continue;
                        var prev = list[i - 1];
                        bool adjacent = prev.index == list[i].index || prev.index + 1 == list[i].index;
                        if (!adjacent) continue;
                        roadGapMax = Mathf.Max(roadGapMax, Vector3.Distance(prev.t.TransformPoint(0f, 0f, 5f), t.TransformPoint(0f, 0f, -5f)));
                    }
                }
                // 물길 안 바위 곶 · 해안 항로 부표
                foreach (var isl in Islands.All)
                {
                    if (isl == null || isl.Root == null || isl.Bank) continue;
                    if (isl.Art == "NAT_FjordSpit")
                    {
                        spits++;
                        bool solid = false;
                        foreach (var mc in isl.Root.GetComponentsInChildren<MeshCollider>()) if (mc.gameObject.layer == Islands.Layer && mc.convex) solid = true;
                        if (solid && !Islands.IsClear(isl.Center, 0.5f)) spitsSolid++;
                        var f = isl.Root.transform.forward; f.y = 0f;
                        if (Vector3.Angle(f, SeaRegion.ChannelAxis) <= 21f || Vector3.Angle(f, -SeaRegion.ChannelAxis) <= 21f) spitsAligned++;
                    }
                    foreach (Transform t in isl.Root.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name != "Coast channel buoy") continue;
                        buoys++;
                        foreach (var r in t.GetComponentsInChildren<Renderer>())
                            foreach (var m in r.sharedMaterials) { var slot = LowPolyMaterials.SlotOf(m); if (slot == "Emergency Red" || slot == "MAT_IslandRed" || (m != null && !LowPolyMaterials.IsLowPoly(m) && m.name.Contains("Red"))) buoysRed++; }
                    }
                }
                foreach (var mc in temp) if (mc != null) Destroy(mc);
                temp.Clear();
                if (seed == 12)
                {
                    Physics.SyncTransforms();
                    // 전투 화면은 함선 둘레 ±50m쯤만 보인다 → 기함을 각 기슭 20m 앞으로 옮겨 찍는다(북 = 앞면 기슭, 남 = 카메라 쪽 기슭)
                    var home = ship.transform.position;
                    foreach (var (lat, shotName) in new[] { (-42f, "strait_theme_battle_north"), (42f, "strait_theme_battle_south") })
                    {
                        var at = SeaRegion.ChannelPoint(SeaRegion.Along(home), lat);
                        ship.transform.position = new Vector3(at.x, home.y, at.z);
                        Physics.SyncTransforms();
                        yield return new WaitForSeconds(0.6f);
                        yield return Shot(shotName);
                    }
                    ship.transform.position = home;
                    Physics.SyncTransforms();
                    if (cliffShot != null) yield return ViewShot("strait_theme_cliff", cliffShot.position + Vector3.up * 3f, 42f);
                    if (campShot != null) yield return ViewShot("strait_theme_camera_bank", SeaRegion.ChannelPoint(SeaRegion.Along(home), 66f), 60f);
                }
            }
            int pines = IslandBuilder.BankPines - pines0, cliffs = IslandBuilder.BankCliffFaces - cliffs0, forts = IslandBuilder.BankForts - forts0,
                markers = IslandBuilder.BankMarkers - markers0, roads = IslandBuilder.BankRoadPieces - roads0;
            _report.AppendLine($"- 기슭 {segments}구간(시드 3개): 로우폴리 재질 렌더러 {lp} · 칸이 있는데 안 바뀐 렌더러 {oldSlot}");
            _report.AppendLine($"- 수로 장식: 침엽수 묶음 {pines} · 절벽 면 {cliffs} · 옛 요새 {forts} · 항로 표지 {markers} · 도로/철로 조각 {roads} · 바위 곶 {IslandBuilder.FjordSpits - spits0}");
            if (lp == 0) Fail("기슭에 로우폴리 재질이 없음");
            if (oldSlot > 0) Fail("기슭에 팔레트 칸 재질인데 안 바뀐 렌더러가 있음");
            if (pines == 0 || cliffs == 0 || markers == 0 || roads == 0) Fail("수로 장식(침엽수 · 절벽 면 · 항로 표지 · 도로) 중 하나가 0");
            _report.AppendLine($"- D4 물가 12m 안 높이: 카메라 쪽(남) 최고 {camMax:0.00}m(상한 {IslandBuilder.CameraCapHeight}, 꼭짓점 {capChecked} · 넘은 {capBad}) · 앞면 쪽(북) 최고 {frontMax:0.0}m");
            if (capChecked == 0 || capBad > 0) Fail("카메라 쪽 기슭 물가 12m 안이 6m를 넘음(D4)");
            float rimRatio = rimVerts > 0 ? rimFloat / (float)rimVerts : 1f, visRatio = faceVerts > 0 ? faceVisible / (float)faceVerts : 0f;
            _report.AppendLine($"- 절벽 면 {faces}개: 물 쪽을 안 보는 판 {faceAway} · 위 테두리 꼭짓점 {rimVerts}개 중 땅 위 0.3m 넘게 뜬 것 {rimFloat}({rimRatio * 100f:0}%) · 땅 위로 보이는 꼭짓점 {visRatio * 100f:0}%");
            foreach (var d in faceDiag) _report.AppendLine($"  - {d}");
            if (faces > 0 && faceAway > 0) Fail("절벽 면 앞면이 물 쪽을 보지 않음");
            if (faces > 0 && rimRatio > 0.25f) Fail("절벽 면 위 테두리가 땅에 묻히지 않고 뜸(25% 넘게)");
            if (faces > 0 && visRatio < 0.4f) Fail("절벽 면 대부분이 땅속에 묻혀 안 보임");
            _report.AppendLine($"- 도로/철로: 이음 간격 최대 {roadGapMax:0.000}m · 땅 위 높이 {roadLiftMin:0.00}~{roadLift:0.00}m");
            if (roadGapMax > 0.05f) Fail("도로/철로 조각 사이가 벌어짐");
            if (roadLiftMin < -0.02f || roadLift > 0.25f) Fail("도로/철로가 땅에 묻히거나 뜸");
            _report.AppendLine($"- 항로 표지: 왼쪽(좌현 녹) {markersL} · 오른쪽(우현 흰) {markersR} · 쪽이 틀린 것 {markersWrong} · 붉은 재질 {markersRed} · 밤 등불 {markersLamp}");
            if (markersL == 0 || markersR == 0 || markersWrong > 0) Fail("항로 표지가 양안 번갈아(좌현 녹 · 우현 흰) 놓이지 않음");
            if (markersRed > 0) Fail("항로 표지에 붉은 재질(적 전용색)");
            if (markersLamp < markersL + markersR) Fail("항로 표지에 밤 등불이 없음");
            _report.AppendLine($"- 바위 곶: {spits}개 · 판정(섬 층 볼록 콜라이더 · 함선 막음) {spitsSolid} · 물길 방향 ±21° 안 {spitsAligned}");
            if (spits == 0) Fail("수로 테마인데 바위 곶이 하나도 없음");
            if (spitsSolid < spits) Fail("바위 곶 판정이 없음(함선이 뚫고 지나감)");
            if (spitsAligned < spits) Fail("바위 곶이 물길을 가로질러 놓임");
            _report.AppendLine($"- 해안 항로 부표(D5): {buoys}개 · 흰색으로 바꾼 재질 {IslandBuilder.WhitenedBuoyMaterials - white0} · 남은 붉은 재질 {buoysRed}");
            if (buoysRed > 0) Fail("테마 해역 항로 부표에 붉은색이 남음(D5)");

            // 높이 예산 V2
            int checkedTall = 0, violations = 0;
            var bad = new List<string>();
            foreach (var p in PlacementRules.All)
            {
                if (p.Object == null || p.Island?.Root == null || !p.Island.Bank) continue;
                checkedTall++;
                float need = PlacementRules.NorthFactor * p.Height, have = PlacementRules.NorthClearance(p.Object.position, p.Island);
                if (have + 0.05f < need) { violations++; if (bad.Count < 5) bad.Add($"{p.Object.name} 높이 {p.Height:0.#} 북쪽 {have:0.#}m(필요 {need:0.#})"); }
            }
            _report.AppendLine($"- 높이 예산(기슭 L2): 놓인 것 {checkedTall} · 위반 {violations}" + (bad.Count > 0 ? $" ({string.Join(" / ", bad)})" : ""));
            if (violations > 0) Fail("수로 기슭 높이 예산 위반");
            var unmapped = new List<string>(LowPolyMaterials.Unmapped);
            unmapped.Sort();
            _report.AppendLine($"- 칸 없는 재질 이름(그대로 둠) {unmapped.Count}: {(unmapped.Count == 0 ? "없음" : string.Join(", ", unmapped))}");

            // 테마를 끄면 예전 기슭
            SeaTheme.Disabled = true;
            field.ClearAll();
            IslandField.Disabled = false;
            field.Regenerate(12, keepClearAroundPlayer: false);
            IslandField.Disabled = true;
            int lpOff = 0, decorOff = 0, spitsOff = 0;
            foreach (var isl in Islands.All)
            {
                if (isl?.Root == null) continue;
                if (isl.Art == "NAT_FjordSpit") spitsOff++;
                foreach (var r in isl.Root.GetComponentsInChildren<Renderer>(true)) foreach (var m in r.sharedMaterials) if (LowPolyMaterials.IsLowPoly(m)) lpOff++;
                foreach (Transform t in isl.Root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Bank route" || t.name == "Cliff face" || t.name.StartsWith("Channel marker") || t.name.StartsWith("NAT_PineCluster") || t.name.StartsWith("MIL_OldFort")) decorOff++;
            }
            SeaTheme.Disabled = false;
            _report.AppendLine($"- 테마를 끈 수로: 로우폴리 재질 {lpOff} · 수로 장식 {decorOff} · 바위 곶 {spitsOff}");
            if (lpOff > 0 || decorOff > 0 || spitsOff > 0) Fail("테마를 끈 수로에 로우폴리 재질 · 장식이 남음");

            field.ClearAll();
            SeaRegion.Leave();
            yield return null;
            field.ClearAll();
            IslandField.Disabled = false;
            CoastalBatteryFieldOff(false);
            ship.DevRudderOverride = null;
            ship.SetEngineOrder(0f);
            foreach (var d in off) if (d != null) d.enabled = true;
        }

        /// <summary>게임 카메라 각도(북쪽을 보고 52° 내려다봄)로 focus를 distance 거리에서 찍는다.</summary>
        private IEnumerator ViewShot(string name, Vector3 focus, float distance)
        {
            yield return new WaitForEndOfFrame();
            var main = Camera.main;
            var go = new GameObject("ViewShotCam");
            var cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.fieldOfView = 40f;
            float pitch = 52f * Mathf.Deg2Rad;
            cam.transform.position = focus + new Vector3(0f, Mathf.Sin(pitch), -Mathf.Cos(pitch)) * distance;
            cam.transform.LookAt(focus);
            const int w = 1280, h = 720;
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            cam.aspect = (float)w / h;
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            cam.targetTexture = null;
            RenderTexture.ReleaseTemporary(rt);
            Destroy(go);
            File.WriteAllBytes(Path.Combine(OutputDirectory, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
        }
    }
}
#endif
