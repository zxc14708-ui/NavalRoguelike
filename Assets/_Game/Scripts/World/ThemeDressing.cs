using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// 해역 테마 장식(2026-12-05, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 3장 · 4-3 · 9-2 B 묶음). 지금은 군도(M1)만.
    /// 섬이 생길 때(IslandField) 섬 자리 시드로 섬 둘레를 꾸민다 — 섬 루트 아래에 두므로 섬을 치우면 같이 사라지고,
    /// 되돌아오면 같은 시드로 같은 모습이다.
    ///   L0 물속: 산호 판(A/B/C) · 모래 물결 — 물속 층(<see cref="SeabedLayer"/>)이라 바다에 가려지고, SeabedProjection이 위에서 찍어 물빛에 섞는다.
    ///   L0 수면: 어망 부표 줄(섬 30%).
    ///   L1: 맹그로브(물가, 무인도마다 2~4) · 작은 어선(무인도 25%, 판정 없음).
    ///   L2: 야자수(무인도마다 1~3 — 예전 야자수 대신) · 수상 어촌(큰 무인도 18%, 남쪽 해안).
    /// L2는 높이 예산(PlacementRules — 북쪽 해안선까지 1.5h)을 지키는 자리만, 남쪽부터 찾는다.
    /// 물속 · 수면 장식은 다른 섬 위에 놓지 않는다(Islands.IsClear).
    /// </summary>
    public static class ThemeDressing
    {
        public const int SeabedLayer = 29;
        private const string B = "Environment/LowPoly/B/";
        private const float SeaY = IslandBuilder.SeaY;
        public const float PalmHeight = 5.25f, StiltHeight = 4.85f;

        /// <summary>검증용: 켜면 테마 장식을 하지 않는다.</summary>
        public static bool Disabled;

        /// <summary>지금 군도 테마 장식을 하는가(예전 야자수를 이 장식이 대신한다).</summary>
        public static bool Active => !Disabled && !IslandBuilder.ArtDisabled && SeaTheme.Current?.Kind == SeaKind.Archipelago;

        /// <summary>검증용: 놓은 수(종류별 누계).</summary>
        public static int Palms, Mangroves, Villages, Corals, Ripples, Traps, Skiffs;
        /// <summary>검증용: 수상 마을을 시도한 섬 수 · 물이 막혀 버린 자리 수.</summary>
        public static int VillageTries, VillageBlocked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Palms = Mangroves = Villages = Corals = Ripples = Traps = Skiffs = VillageTries = VillageBlocked = 0;

        public static void Dress(IslandInfo info)
        {
            if (!Active || info?.Root == null || info.Bank || info.Platform || info.SeaDecor) return;
            var root = info.Root.transform;
            var rng = new System.Random(unchecked(Mathf.RoundToInt(info.Center.x * 3.1f) * 83492791 ^ Mathf.RoundToInt(info.Center.z * 5.7f) * 2654435 ^ 0x1B5));
            Physics.SyncTransforms();
            bool green = !info.Rocky && !info.MilitaryBase;
            // 무늬 섬(Codex 모델 섬)은 자체 나무가 있다 — 모래섬 키트(NAT_IsletBase)와 절차형 섬만 야자수
            bool palmIsland = green && (info.Art == null || info.Art.StartsWith("NAT_IsletBase") || info.Art.StartsWith("NAT_AtollIsle"));

            if (palmIsland)
            {
                int palms = info.Radius < 10f ? 1 : 2 + (rng.NextDouble() < 0.4 ? 1 : 0);
                for (int i = 0; i < palms; i++) if (PlaceOnLand(info, rng, B + "NAT_Palm_LP", PalmHeight, 0.12f, 0.55f, 0.8f)) Palms++;
            }
            if (green)
            {
                int mangroves = 2 + rng.Next(0, 3);
                for (int i = 0; i < mangroves; i++) if (PlaceMangrove(info, rng)) Mangroves++;
                if (info.Radius >= 10f && rng.NextDouble() < 0.18 && PlaceVillage(info, rng)) Villages++;
                if (rng.NextDouble() < 0.25 && PlaceFloating(info, rng, B + "ENV_FishingSkiff_LP", 5f, 9f, 2.6f, tangent: true)) Skiffs++;
            }
            if (!info.MilitaryBase && rng.NextDouble() < 0.3 && PlaceFloating(info, rng, B + "ENV_FishTrap", 9f, 16f, 4.6f, tangent: false)) Traps++;

            // 물속 L0: 산호 · 모래 물결(얕은 물 띠)
            int corals = 3 + rng.Next(0, 4);
            for (int i = 0; i < corals; i++)
            {
                string model = (i % 3) switch { 0 => "NAT_CoralPatch_A", 1 => "NAT_CoralPatch_B", _ => "NAT_CoralPatch_C" };
                if (PlaceSeabed(info, rng, B + model, 2f, 12f, 3.2f, SeaY - 1.25f)) Corals++;
            }
            int ripples = 1 + rng.Next(0, 2);
            for (int i = 0; i < ripples; i++) if (PlaceSeabed(info, rng, B + "NAT_SandRipple", 6f, 18f, 5f, SeaY - 1.6f)) Ripples++;
        }

        // ------------------------------------------------------------ 자리

        /// <summary>섬 가운데에서 그 방향(월드 라디안, +X에서 반시계)으로 수면 윤곽까지 거리.</summary>
        public static float RimRadius(IslandInfo info, float angle)
        {
            var rim = info.Rim;
            if (rim == null || rim.Length < 3) return info.ShoreAt != null ? info.ShoreAt(angle) : info.Radius * 0.9f;
            var o = new Vector2(info.Center.x, info.Center.z);
            var d = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float best = 0f;
            for (int i = 0; i < rim.Length; i++)
            {
                Vector2 a = rim[i] - o, b = rim[(i + 1) % rim.Length] - o;
                Vector2 e = b - a;
                float den = d.x * e.y - d.y * e.x;
                if (Mathf.Abs(den) < 1e-5f) continue;
                float t = (a.x * e.y - a.y * e.x) / den;          // o + d·t
                float u = (a.x * d.y - a.y * d.x) / den;          // a + e·u
                if (t > 0f && u >= 0f && u <= 1f) best = Mathf.Max(best, t);
            }
            return best > 0f ? best : info.Radius * 0.9f;
        }

        private static Vector3 Dir(float a) => new(Mathf.Cos(a), 0f, Mathf.Sin(a));

        /// <summary>
        /// 수면 위로 섬 땅에 걸리지 않는가. Islands.IsClear는 수면 아래 2m부터 재서 섬의 물속 비탈에도 걸린다 —
        /// 얕은 물에 서는 것(수상 마을)은 물 위만 본다.
        /// </summary>
        internal static bool DryClear(Vector3 world, float radius)
        {
            var p = new Vector3(world.x, SeaY + 0.4f + radius, world.z);
            return !Physics.CheckCapsule(p, p + Vector3.up * 4f, radius, Islands.Mask, QueryTriggerInteraction.Ignore);
        }

        /// <summary>
        /// 모델 메시 경계에 맞춘 섬 층 상자 판정 하나(수면 1m 아래부터). 모델 루트에 축 변환 회전이 있을 수 있어
        /// 섬 루트 아래 · 수직 축만 돈 자리(facing 방향)에 둔다.
        /// </summary>
        private static void AddSolid(GameObject go, Vector3 facing)
        {
            var holder = new GameObject("Solid " + go.name);
            holder.layer = Islands.Layer;
            holder.transform.SetParent(go.transform.parent, false);
            holder.transform.SetPositionAndRotation(go.transform.position, Quaternion.LookRotation(new Vector3(facing.x, 0f, facing.z), Vector3.up));
            var inv = holder.transform.worldToLocalMatrix;
            var b = new Bounds(); bool any = false;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = inv * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var c = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var q = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(q, Vector3.zero); any = true; } else b.Encapsulate(q);
                }
            }
            if (!any) { Object.Destroy(holder); return; }
            float bottom = holder.transform.InverseTransformPoint(new Vector3(go.transform.position.x, SeaY - 1f, go.transform.position.z)).y;
            float lo = Mathf.Min(b.min.y, bottom);
            var box = holder.AddComponent<BoxCollider>();
            box.center = new Vector3(b.center.x, (lo + b.max.y) * 0.5f, b.center.z);
            box.size = new Vector3(b.size.x * 0.9f, b.max.y - lo, b.size.z * 0.9f);
            Physics.SyncTransforms();
        }

        /// <summary>남쪽(−Z)부터 번갈아 돌며 땅 위 자리를 찾는다(높이 예산 · 경사 · 높이).</summary>
        private static bool PlaceOnLand(IslandInfo info, System.Random rng, string path, float height, float minFrac, float maxFrac, float minNormal)
        {
            var root = info.Root.transform;
            float start = -Mathf.PI * 0.5f + ((float)rng.NextDouble() - 0.5f) * 1.2f;
            for (int k = 0; k < 10; k++)
            {
                float a = start + (k % 2 == 0 ? 1f : -1f) * (k / 2) * 0.45f;
                float frac = Mathf.Lerp(minFrac, maxFrac, (float)rng.NextDouble());
                var world = info.Center + Dir(a) * (RimRadius(info, a) * frac);
                var local = root.InverseTransformPoint(world);
                if (!IslandBuilder.Ground(root, local, out float y, out var normal) || normal.y < minNormal || y < SeaY + 0.45f) continue;
                world.y = root.position.y + y;
                float scale = Mathf.Lerp(0.88f, 1.06f, (float)rng.NextDouble());
                if (!PlacementRules.Allowed(world, height * scale, info)) continue;
                var go = IslandBuilder.PlaceKitModel(root, path, new Vector3(local.x, y - 0.08f, local.z), (float)rng.NextDouble() * 360f, scale);
                if (go == null) return false;
                PlacementRules.Record(info, go.transform, height * scale);
                return true;
            }
            return false;
        }

        private static bool PlaceMangrove(IslandInfo info, System.Random rng)
        {
            var root = info.Root.transform;
            float a0 = (float)rng.NextDouble() * Mathf.PI * 2f;
            for (int k = 0; k < 4; k++)
            {
                float a = a0 + k * 0.7f;
                float rim = RimRadius(info, a);
                foreach (float frac in new[] { 1.04f, 1.0f, 0.96f, 0.92f })
                {
                    var world = info.Center + Dir(a) * (rim * frac);
                    var local = root.InverseTransformPoint(world);
                    float y = SeaY - 0.15f;
                    if (IslandBuilder.Ground(root, local, out float g, out var normal))
                    {
                        if (g > SeaY + 0.7f || normal.y < 0.6f) continue;
                        y = Mathf.Max(y, g - 0.1f);
                    }
                    else if (!Islands.IsClear(new Vector3(world.x, SeaY, world.z), 1.2f)) continue;
                    var go = IslandBuilder.PlaceKitModel(root, B + "NAT_Mangrove", new Vector3(local.x, y, local.z), (float)rng.NextDouble() * 360f,
                        Mathf.Lerp(0.85f, 1.15f, (float)rng.NextDouble()));
                    return go != null;
                }
            }
            return false;
        }

        /// <summary>
        /// 수상 어촌: 남쪽 해안(북쪽에 섬이 있어 높이 예산을 지킴)에 ShoreConnection을 대고 바다 쪽으로.
        /// 자리 계산은 IslandBuilder.PlaceAnchored와 같다 — 소켓 위치를 프리팹 뿌리 회전(축 변환)이 들어간 공간에서 재고,
        /// 소켓 → 원점 방향을 바다 쪽으로 돌리는 수평 회전을 뿌리 회전 앞에 곱한다.
        /// </summary>
        private static bool PlaceVillage(IslandInfo info, System.Random rng)
        {
            VillageTries++;
            var prefab = Resources.Load<GameObject>(B + "NAT_StiltVillage");
            var socket = prefab != null ? FindChild(prefab.transform, "ShoreConnection") : null;
            if (socket == null) return false;
            Vector3 local = socket.position - prefab.transform.position;
            local.y = 0f;
            Vector3 axis = local.sqrMagnitude > 1e-4f ? -local.normalized : Vector3.forward;   // 소켓 → 원점

            var root = info.Root.transform;
            float start = -Mathf.PI * 0.5f + ((float)rng.NextDouble() - 0.5f) * 0.8f;
            for (int k = 0; k < 6; k++)
            {
                float a = start + (k % 2 == 0 ? 1f : -1f) * (k / 2) * 0.35f;
                var dir = Dir(a);
                float rim = RimRadius(info, a);
                var shore = info.Center + dir * (rim * 0.98f);
                var yaw = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(axis, Vector3.up));
                var pos = shore - yaw * local;
                pos.y = root.position.y + SeaY;
                // 마을 몸통 · 바다 쪽 끝이 물 위여야 한다(육지에 파묻히면 다른 자리)
                if (!DryClear(pos + dir * 1.5f, 2.4f) || !DryClear(pos + dir * 4.5f, 2f)) { VillageBlocked++; continue; }
                if (!PlacementRules.Allowed(pos, StiltHeight, info)) { VillageBlocked++; continue; }
                var go = Object.Instantiate(prefab, pos, yaw * prefab.transform.rotation, root);
                go.name = prefab.name;
                go.AddComponent<KeepSharedMeshes>();
                foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                PlacementRules.Record(info, go.transform, StiltHeight);
                AddSolid(go, dir);   // 요청서: collision solid — 함선이 마을을 뚫고 지나가지 않게(섬 층 상자)
                return true;
            }
            return false;
        }

        /// <summary>검증용: 이 섬에 수상 마을을 하나 놓아 본다(확률 없이).</summary>
        internal static GameObject DevPlaceVillage(IslandInfo info)
        {
            if (info?.Root == null || !PlaceVillage(info, new System.Random(5))) return null;
            var all = info.Root.GetComponentsInChildren<Transform>(true);
            for (int i = all.Length - 1; i >= 0; i--) if (all[i].name == "NAT_StiltVillage") return all[i].gameObject;
            return null;
        }

        private static Transform FindChild(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var f = FindChild(c, name); if (f != null) return f; }
            return null;
        }

        private static bool PlaceFloating(IslandInfo info, System.Random rng, string path, float minOff, float maxOff, float clear, bool tangent)
        {
            var root = info.Root.transform;
            float a0 = (float)rng.NextDouble() * Mathf.PI * 2f;
            for (int k = 0; k < 5; k++)
            {
                float a = a0 + k * 1.1f;
                var world = info.Center + Dir(a) * (RimRadius(info, a) + Mathf.Lerp(minOff, maxOff, (float)rng.NextDouble()));
                world.y = SeaY;
                if (!Islands.IsClear(world, clear)) continue;
                var local = root.InverseTransformPoint(world);
                float yaw = tangent ? (Quaternion.Inverse(root.rotation) * Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)))).eulerAngles.y
                                    : (float)rng.NextDouble() * 360f;
                return IslandBuilder.PlaceKitModel(root, path, local, yaw) != null;
            }
            return false;
        }

        private static bool PlaceSeabed(IslandInfo info, System.Random rng, string path, float minOff, float maxOff, float clear, float y)
        {
            var root = info.Root.transform;
            float a = (float)rng.NextDouble() * Mathf.PI * 2f;
            for (int k = 0; k < 3; k++, a += 2.1f)
            {
                var world = info.Center + Dir(a) * (RimRadius(info, a) + Mathf.Lerp(minOff, maxOff, (float)rng.NextDouble()));
                if (!Islands.IsClear(new Vector3(world.x, SeaY, world.z), clear)) continue;
                var local = root.InverseTransformPoint(new Vector3(world.x, y, world.z));
                var go = IslandBuilder.PlaceKitModel(root, path, local, (float)rng.NextDouble() * 360f, Mathf.Lerp(0.8f, 1.2f, (float)rng.NextDouble()));
                if (go == null) return false;
                go.name = "Seabed " + go.name;
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = SeabedLayer;
                foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return true;
            }
            return false;
        }
    }
}
