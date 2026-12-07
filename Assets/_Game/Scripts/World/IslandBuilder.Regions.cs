using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// 개방해역(F) · 내해(E) 로우폴리 모델 연결(2026-12-07, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 9-2).
    ///   F: 고리 환초(NAT_AtollRing_L — 키트 AtollRing, 석호까지 막힘) · 사주(NAT_Sandbank_Open, 물속) · 표류물(ENV_DebrisField) · 기상 부표(ENV_DriftingBuoy_Weather).
    ///   E: 매립 정유섬(IND_ReclaimPad_S/M + IND_RefineryShore, 플레어 = FirePoint) · 정박 유조선(IND_MooredTanker, 판정 상자) ·
    ///      해저 파이프(IND_SeabedPipe, Snap_Next로 잇기) · 오일 펜스(IND_OilBoom) · 모래톱 표면(IND_Sandbar_LP) · 모래톱 경고 부표(IND_SandbarBuoy).
    /// 장식(판정 없음)은 물 위면 FloatBob으로 출렁이고, 물속이면 물속 층(수중 투영이 찍는다).
    /// </summary>
    public static partial class IslandBuilder
    {
        public const string OpenKit = "Environment/LowPoly/F/", InlandKit = "Environment/LowPoly/E/";
        public const float RefineryHeight = 12f, TankerHeight = 6.4f;

        /// <summary>검증용: 놓은 수(누계).</summary>
        public static int AtollRings, Refineries, Tankers, PipeRuns, OilBooms, Debris, WeatherBuoys, Sandbanks, SandbarSurfaces;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetRegionStatics() => BaseDecor = AtollRings = Refineries = Tankers = PipeRuns = OilBooms = Debris = WeatherBuoys = Sandbanks = SandbarSurfaces = 0;

        // ------------------------------------------------------------ 섬

        /// <summary>개방해역 고리 환초(지름 약 91m). 판정은 바깥 고리 볼록 메시 — 석호 안으로 못 들어간다.</summary>
        public static IslandInfo BuildAtollRing(Vector3 center, System.Random rng, Transform parent)
        {
            var info = BuildKit(center, Kit.AtollRing, rng, parent);
            if (info != null) AtollRings++;
            return info;
        }

        /// <summary>
        /// 내해 매립 정유섬: 매립지(대) 위 남쪽에 정유 시설(L3 12m — 섬의 상징물). 매립지 긴 변을 남북으로 세워
        /// 시설 북쪽에 매립지가 남게 한다(높이 예산 V2를 섬 안에서 최대한). 플레어 = FirePoint에 FlareFlame. 소형은 시설 없이 매립지 + 저장 탱크.
        /// </summary>
        public static IslandInfo BuildRefinery(Vector3 center, bool large, System.Random rng, Transform parent)
        {
            var kind = large ? Kit.ReclaimM : Kit.ReclaimS;
            float yaw = rng.NextDouble() < 0.5 ? 90f : 270f;
            var info = BuildKit(center, kind, rng, parent, 1f, -1, yaw);
            if (info == null) return null;
            var root = info.Root.transform;
            float top = KitTopY(kind);
            if (large)
            {
                // 남쪽(월드 −Z)으로 6m — 루트가 90/270° 돌아 있으니 월드 방향을 로컬로 바꿔 둔다
                var local = root.InverseTransformDirection(Vector3.back) * 6f;
                var plant = PlaceKitModel(root, InlandKit + "IND_RefineryShore", new Vector3(local.x, top - 0.05f, local.z), (float)rng.NextDouble() < 0.5 ? 0f : 180f);
                if (plant != null)
                {
                    var tip = FindDeep(plant.transform, "FirePoint");
                    if (tip != null) plant.AddComponent<FlareFlame>().Init(tip, 0.85f);
                    info.Height = Mathf.Max(info.Height, top + RefineryHeight + 0.9f);
                    Refineries++;
                }
            }
            else
            {
                PlaceKitModel(root, "Environment/LowPoly/C/MIL_FuelTank_LP", new Vector3(2.5f, top - 0.05f, 0f), (float)rng.NextDouble() * 360f);
                PlaceKitModel(root, "Environment/LowPoly/C/MIL_FuelTank_LP", new Vector3(-2.5f, top - 0.05f, 1f), (float)rng.NextDouble() * 360f, 0.85f);
            }
            SetLayer(info.Root, Islands.Layer);
            return info;
        }

        /// <summary>내해 정박 유조선(길이 60m): 판정 상자 하나(섬 층) — 포탄 · 어뢰 · 함선을 막는다. 움직이지 않는다.</summary>
        public static IslandInfo BuildMooredTanker(Vector3 center, System.Random rng, Transform parent)
        {
            var root = new GameObject("Moored tanker");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(center.x, 0f, center.z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
            var ship = PlaceKitModel(root.transform, InlandKit + "IND_MooredTanker", new Vector3(0f, SeaY, 0f), 0f);   // 원점 = 수면
            if (ship == null) { Object.Destroy(root); return null; }
            RemapIslandMaterials(ship);

            // 메시 범위 → 루트 축 상자(수면 1m 아래부터)
            var inv = root.transform.worldToLocalMatrix;
            var b = new Bounds(); bool any = false;
            foreach (var mf in ship.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = inv * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var q = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(q, Vector3.zero); any = true; } else b.Encapsulate(q);
                }
            }
            if (!any) { Object.Destroy(root); return null; }
            float lo = Mathf.Min(b.min.y, SeaY - 1f);
            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(b.center.x, (lo + b.max.y) * 0.5f, b.center.z);
            box.size = new Vector3(b.size.x, b.max.y - lo, b.size.z);

            var rim = new Vector2[8];
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                var c = new Vector3(Mathf.Cos(a) * b.extents.x, 0f, Mathf.Sin(a) * b.extents.z) + new Vector3(b.center.x, 0f, b.center.z);
                var w = root.transform.TransformPoint(c);
                rim[i] = new Vector2(w.x, w.z);
            }
            SetLayer(root, Islands.Layer);
            var info = new IslandInfo
            {
                Center = root.transform.position, Radius = Mathf.Max(b.extents.x, b.extents.z), Height = b.max.y + 0.9f, Rocky = false,
                Rim = rim, Root = root, Art = "IND_MooredTanker",
            };
            Islands.Register(info);
            Tankers++;
            return info;
        }

        // ------------------------------------------------------------ 장식

        /// <summary>판정 없는 장식 묶음(구역과 함께 치움 — 등록하지 않는다).</summary>
        public static IslandInfo SeaDecorGroup(Vector3 center, Transform parent, string name)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(center.x, 0f, center.z);
            return new IslandInfo { Center = root.transform.position, Radius = 0f, Root = root, SeaDecor = true };
        }

        /// <summary>물에 뜬 장식(수면) — 출렁인다.</summary>
        public static GameObject PlaceFloatingDecor(Transform parent, string path, Vector3 world, float yaw, float scale = 1f, float bob = 0.1f, float tilt = 4f)
        {
            var local = parent.InverseTransformPoint(new Vector3(world.x, SeaY, world.z));
            var go = PlaceKitModel(parent, path, local, yaw, scale);
            if (go == null) return null;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            FloatBob.Add(go, bob, tilt);
            return go;
        }

        /// <summary>물속 장식 — 물속 층(바다에 가려지고 수중 투영이 물빛에 섞는다).</summary>
        public static GameObject PlaceSeabedDecor(Transform parent, string path, Vector3 world, float y, float yaw, float scale = 1f)
        {
            var local = parent.InverseTransformPoint(new Vector3(world.x, y, world.z));
            var go = PlaceKitModel(parent, path, local, yaw, scale);
            if (go == null) return null;
            go.name = "Seabed " + go.name;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ThemeDressing.SeabedLayer;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        /// <summary>해저 파이프 줄: 조각(12m)의 Snap_Next에 다음 조각을 이어 count개. 놓은 조각 수.</summary>
        public static int PlacePipeRun(Transform parent, Vector3 startWorld, float yaw, int count)
        {
            Vector3 world = new(startWorld.x, SeaY - 1.5f, startWorld.z);
            int placed = 0;
            for (int i = 0; i < count; i++)
            {
                if (!Islands.IsClear(world, 1.5f)) break;
                var go = PlaceSeabedDecor(parent, InlandKit + "IND_SeabedPipe", world, world.y, yaw);
                if (go == null) break;
                placed++;
                var snap = FindDeep(go.transform, "Snap_Next");
                if (snap == null) break;
                world = snap.position;
            }
            if (placed > 0) PipeRuns++;
            return placed;
        }

        /// <summary>모래톱 꾸미기(내해 테마): 모래 표면 1~2장 + 노란 경고 부표(LampPoint 등불 깜박임).</summary>
        internal static void DressSandbarInland(Transform root, float radius, Vector3[] buoySpots, float[] yaws, float[] blinks)
        {
            var rng = new System.Random(unchecked(Mathf.RoundToInt(root.position.x * 7f) * 73856093 ^ Mathf.RoundToInt(root.position.z * 7f) * 19349663));
            int sheets = radius > 14f ? 2 : 1;
            for (int i = 0; i < sheets; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                var off = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (sheets > 1 ? radius * 0.3f : 0f);
                float scale = radius * 2f / 13f * (sheets > 1 ? 0.75f : 0.95f);
                var go = PlaceKitModel(root, InlandKit + "IND_Sandbar_LP", new Vector3(off.x, SeaY + 0.02f, off.z), (float)rng.NextDouble() * 360f, scale);
                if (go == null) continue;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                SandbarSurfaces++;
            }
            for (int i = 0; i < buoySpots.Length; i++)
            {
                var p = buoySpots[i];
                var buoy = PlaceKitModel(root, InlandKit + "IND_SandbarBuoy", new Vector3(p.x, SeaY, p.z), yaws[i]);
                if (buoy == null) continue;
                FloatBob.Add(buoy, 0.08f, 5f);
                Game.View.DayNightProps.Lamp(buoy, new Color(1f, 0.8f, 0.15f), 0.45f, 3f, 0.3f, blinks[i]);
            }
        }

        /// <summary>
        /// 적 기지 섬 장식(C 묶음, 판정 없음): 모래주머니 2 · 위장망 1 · 경보 기둥 1(SignalPoint 붉은 점멸) · 중/대형은 연료 탱크 1.
        /// 평평한 부지 안 빈자리(이미 놓인 시설 렌더러 범위와 겹치지 않는 곳)만, 경보 기둥 · 탱크(L2)는 높이 예산(V2)을 지킨다.
        /// 난수는 섬 자리에서 따로 — 기지 조립 난수를 건드리지 않는다.
        /// </summary>
        private static void DressBaseLowPoly(Transform root, KitShape s, Kit kind, IslandInfo info, Vector3 center)
        {
            var rng = new System.Random(unchecked(Mathf.RoundToInt(center.x) * 486187739 ^ Mathf.RoundToInt(center.z) * 15485863 ^ 0xC0C));
            var taken = new List<Rect>();
            var terrain = root.Find("Kit terrain");
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (terrain != null && r.transform.IsChildOf(terrain)) continue;   // 지형 자체는 빼고 시설 · 도로 · 철조망만
                var b = r.bounds;
                taken.Add(new Rect(b.min.x, b.min.z, b.size.x, b.size.z));
            }
            const string C = "Environment/LowPoly/C/";
            var items = new List<(string path, float w, float d, float h)>
            {
                (C + "MIL_Sandbags", 4.1f, 0.7f, 0f), (C + "MIL_Sandbags", 4.1f, 0.7f, 0f), (C + "MIL_CamoNet", 4.2f, 3.2f, 0f), (C + "MIL_AlarmPole", 0.5f, 0.5f, 3f),
            };
            if (kind != Kit.BaseS) items.Add((C + "MIL_FuelTank_LP", 3.2f, 3.2f, 3.5f));
            float y = s.PlateauY;
            foreach (var (path, w, d, h) in items)
            {
                for (int tries = 0; tries < 10; tries++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    float reach = Sample(s.Plateau, a) * Mathf.Lerp(0.35f, 0.85f, (float)rng.NextDouble());
                    var local = new Vector3(Mathf.Cos(a) * reach, y, Mathf.Sin(a) * reach);
                    float yaw = (float)rng.NextDouble() * 360f;
                    if (!FitsPlateau(s, local, w, d, yaw, 0.8f)) continue;
                    var world = root.TransformPoint(local);
                    float half = Mathf.Max(w, d) * 0.5f + 0.6f;
                    var rect = new Rect(world.x - half, world.z - half, half * 2f, half * 2f);
                    bool clash = false;
                    foreach (var t in taken) if (t.Overlaps(rect)) { clash = true; break; }
                    if (clash) continue;
                    if (h > 0f && !PlacementRules.Allowed(world, h, info)) continue;
                    var go = PlaceKitModel(root, path, local - new Vector3(0f, 0.03f, 0f), yaw);
                    if (go == null) break;
                    taken.Add(rect);
                    if (h > 0f) PlacementRules.Record(info, go.transform, h);
                    if (path.EndsWith("MIL_AlarmPole"))
                    {
                        var set = Game.View.NightLampSet.On(go);
                        set.Add(Game.View.DayNightProps.Socket(go, "SignalPoint", Vector3.up * 2.8f), new Color(1f, 0.15f, 0.1f), 0.35f, 1.2f, 0.4f, (float)rng.NextDouble());
                    }
                    BaseDecor++;
                    break;
                }
            }
        }

        /// <summary>검증용: 기지 섬 장식 수(누계).</summary>
        public static int BaseDecor;

        internal static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var f = FindDeep(c, name); if (f != null) return f; }
            return null;
        }
    }
}
