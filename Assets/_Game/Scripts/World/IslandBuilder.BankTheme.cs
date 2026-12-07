using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// 로우폴리 수로 테마(2026-12-06, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 9-2 D · 3장 V2 · D4, 모델 `Resources/Environment/LowPoly/D`).
    /// 좁은 수로 기슭의 단면과 장식. 테마(SeaTheme.Current = 수로)가 켜져 있을 때만 — 꺼지면 예전 기슭 그대로.
    /// 단면(겉모습만 — 판정 상자 · 해안선 · 포대 자리는 그대로):
    ///   - 도로 단: 양쪽 기슭 모두 해변(2.5m) 뒤 6.5m 평지(높이 0.4m) — 한쪽은 도로, 다른 쪽은 철로(판 시드).
    ///   - 카메라 쪽 기슭(물이 북쪽 — 화면에서 물길을 가리는 쪽): 물가 12m 안 6m 상한, 그 뒤로 1m마다 0.8m씩(D4).
    ///   - 반대쪽(카메라가 앞면을 보는 기슭): 높은 기슭(8m 넘음)은 단 뒤에 오목한 절벽 띠 → 위 턱. 절벽 면 판(NAT_CliffFace)을
    ///     띠에 기대 세우고 아래 끝은 단에, 위 테두리는 턱 땅속에 묻는다(한 면짜리 판이라 카메라 쪽 기슭에는 안 씀).
    ///   - 군항 만 쪽(만 입구 38m 앞부터)은 서서히 예전 단면으로 — 군항이 열릴 때 다시 만드는 구간 안에서만 바뀐다.
    /// 장식(구간 40m · 한쪽 기슭마다, 시드 = 판 시드 · 구간 · 쪽 — 되돌아오면 같은 모습):
    ///   L0 도로 · 철로 10m 조각 4개(이음점 Snap_Next / ShoreConnection을 해안선을 따라 잇는다),
    ///   L1 항로 표지(구간마다 양안 번갈아 — 물길 왼쪽 = 좌현 녹색, 오른쪽 = 우현 흰색, 밤에 깜박임),
    ///   L2 침엽수 묶음 2~3(물가 12m 넘게 안쪽 · 경사 완만 · 높이 예산) · 절벽 면 1~2(높은 앞면 기슭) · 옛 요새(4구간마다 1, 35% 폐허).
    /// </summary>
    public static partial class IslandBuilder
    {
        private const string StraitKit = "Environment/LowPoly/D/";
        public const float BankTerraceWidth = 6.5f, BankTerraceY = 0.4f, BankRoadU = 5.75f;
        public const float CameraCapNear = 12f, CameraCapHeight = 6f, CameraCapSlope = 0.8f;
        public const float PineHeight = 5.84f, FortHeight = 4.6f;

        /// <summary>이 기슭을 짓는 동안 수로 테마가 켜져 있는가(BuildBank 시작에 정한다 — 단면 함수가 꼭짓점마다 다시 묻지 않게).</summary>
        private static bool s_bankThemed;

        /// <summary>검증용: 수로 테마 장식 누계.</summary>
        public static int BankPines, BankCliffFaces, BankForts, BankMarkers, BankRoadPieces, FjordSpits;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetBankThemeStatics() => BankPines = BankCliffFaces = BankForts = BankMarkers = BankRoadPieces = FjordSpits = 0;

        /// <summary>수로 테마 장식을 하는가(테마 단면은 장식을 꺼도 바뀐다 — 검사용 끄개는 장식만).</summary>
        public static bool StraitDecorOn => !ArtDisabled && !ThemeDressing.Disabled;

        /// <summary>side 기슭에서 물 쪽(월드). 기슭은 물길 오른쪽(+1)/왼쪽(−1)에 있고 물은 그 반대쪽.</summary>
        public static Vector3 BankWaterDir(int side) => -side * SeaRegion.ChannelRight;

        /// <summary>카메라 쪽 기슭: 물이 북쪽(카메라는 늘 북쪽을 본다) — 기슭 너머로 물길을 내려다보므로 물가가 낮아야 한다.</summary>
        public static bool CameraSideBank(int side) => BankWaterDir(side).z > 0.3f;

        /// <summary>도로를 놓는 쪽(다른 쪽은 철로).</summary>
        public static int RoadSide(int seed) => (seed & 1) == 0 ? -1 : 1;

        /// <summary>D4: 물가에서 u만큼 들어간 곳의 높이 상한.</summary>
        public static float CameraCapAt(float u) => CameraCapHeight + Mathf.Max(0f, u - CameraCapNear) * CameraCapSlope;

        /// <summary>테마 단면 세기(1 = 완전히). 군항 만 쪽에서 0으로 — 만 입구 38m 앞 → 22m 앞.</summary>
        public static float BankThemeWeight(float along)
        {
            if (!SeaRegion.HarborActive) return 1f;
            float t = SeaRegion.HarborT(along);
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SeaRegion.HarborEntranceT - 38f, SeaRegion.HarborEntranceT - 22f, t));
        }

        /// <summary>테마 단면(물가에서 안쪽 거리 u, 기슭 높이 h): 도로 단 → 절벽 띠(앞면 기슭) 또는 예전 비탈.</summary>
        private static float ThemedGround(float u, float h, int side)
        {
            if (u <= 2.5f) return BankGround(u, h);
            if (u < 2.5f + BankTerraceWidth) return BankTerraceY;
            float v = u - BankTerraceWidth;   // 도로 단 뒤 = 예전 단면을 그만큼 안쪽으로 민 것
            float plain = BankGround(v, h);
            if (CameraSideBank(side)) return plain;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6.5f, 9.5f, h));
            return k > 0f ? Mathf.Lerp(plain, CliffGround(v, h), k) : plain;
        }

        /// <summary>
        /// 절벽 단면(v = 도로 단을 뺀 거리): 해변 끝(2.5) → 아래 오목(4.5, 0.08h) → 절벽 위(6.5, 0.5h) → 턱(9, 0.56h) → 내륙(20, h).
        /// 아래가 오목해서 곧은 판을 아래 끝 · 위 끝을 땅에 묻어 세워도 가운데가 땅 위로 나온다.
        /// </summary>
        private static float CliffGround(float v, float h)
        {
            if (v <= 2.5f) return BankGround(v, h);
            if (v <= 4.5f) return Mathf.Lerp(BankTerraceY, Mathf.Max(BankTerraceY, h * 0.08f), (v - 2.5f) / 2f);
            if (v <= 6.5f) return Mathf.Lerp(Mathf.Max(BankTerraceY, h * 0.08f), h * 0.5f, (v - 4.5f) / 2f);
            if (v <= 9f) return Mathf.Lerp(h * 0.5f, h * 0.56f, (v - 6.5f) / 2.5f);
            if (v <= 20f) return Mathf.Lerp(h * 0.56f, h, (v - 9f) / 11f);
            return BankGround(v, h);
        }

        // ------------------------------------------------------------ 장식

        /// <summary>기슭 루트 좌표의 땅 위 한 점(구간 안 z, 물가에서 u).</summary>
        private static Vector3 BankPoint(float along0, float z, float u, int side, int seed)
        {
            float a = along0 + z;
            return BankSurface(a, z, u, side, seed, BankShore(a, side, seed), BankHeight(a, side, seed));
        }

        private static Vector3 BankNormal(float along0, float z, float u, int side, int seed)
        {
            var p = BankPoint(along0, z, u, side, seed);
            var n = Vector3.Cross(BankPoint(along0, z + 1f, u, side, seed) - p, BankPoint(along0, z, u + 1f, side, seed) - p);
            if (n.y < 0f) n = -n;
            return n.normalized;
        }

        private static void DressStraitBank(IslandInfo info, int index, int side, int seed, float along0)
        {
            if (BankThemeWeight(along0) < 0.999f || BankThemeWeight(along0 + BankSegmentLength) < 0.999f) return;   // 군항 만 쪽
            var root = info.Root.transform;
            var rng = new System.Random(unchecked(seed * 31337 ^ index * 7919 ^ side * 104729 ^ 0x5D));
            bool camera = CameraSideBank(side);
            float waterYaw = -90f * side;   // 루트 좌표에서 모델 +Z(바다 쪽)가 물(로컬 −side·X)을 보게

            // L0 도로 · 철로: 해안선을 따라 10m 조각 4개. 끝점끼리 이어 붙이고(곧은 조각이라 휘는 곳은 꺾임) 길이는 끝점 거리로 늘린다
            string route = StraitKit + (side == RoadSide(seed) ? "ENV_BankRoad" : "ENV_BankRail");
            for (int k = 0; k < 4; k++)
            {
                var p0 = BankPoint(along0, k * 10f, BankRoadU, side, seed);
                var p1 = BankPoint(along0, k * 10f + 10f, BankRoadU, side, seed);
                var holder = new GameObject("Bank route");
                holder.transform.SetParent(root, false);
                var d = p1 - p0;
                holder.transform.localPosition = (p0 + p1) * 0.5f + Vector3.up * 0.02f;
                holder.transform.localRotation = Quaternion.LookRotation(new Vector3(d.x, 0f, d.z), Vector3.up);
                holder.transform.localScale = new Vector3(1f, 1f, new Vector2(d.x, d.z).magnitude / 10f);
                if (PlaceKitModel(holder.transform, route, Vector3.zero, 0f) != null) BankRoadPieces++;
                else { Object.Destroy(holder); break; }
            }

            // L1 항로 표지: 구간마다 한쪽씩 번갈아(물길 왼쪽 = 좌현 녹색, 오른쪽 = 우현 흰색 — 붉은색은 적 전용, D5)
            int markerSide = (index & 1) == 0 ? -1 : 1;
            if (side == markerSide)
            {
                float z = 7f + (float)rng.NextDouble() * 4f;   // 해안포대(구간 가운데)와 떨어지게 구간 앞쪽
                float sh = BankShore(along0 + z, side, seed);
                bool port = side < 0;
                var go = PlaceKitModel(root, StraitKit + (port ? "ENV_ChannelMarker_Port" : "ENV_ChannelMarker_Starboard"),
                    new Vector3(side * (sh - 3.5f), SeaY, z), (float)rng.NextDouble() * 360f);
                if (go != null)
                {
                    go.name = port ? "Channel marker port" : "Channel marker starboard";
                    Game.View.DayNightProps.Lamp(go, port ? new Color(0.35f, 1f, 0.45f) : new Color(1f, 0.97f, 0.9f), 0.45f, 4f, 0.25f, (float)rng.NextDouble());
                    BankMarkers++;
                }
            }

            // L2 침엽수 묶음 2~3: 물가 12m(절벽 쪽은 절벽 띠 뒤 16m) 넘게 안쪽, 완만한 곳, 높이 예산
            int pines = 2 + rng.Next(0, 2);
            for (int n = 0; n < pines; n++)
            {
                for (int tries = 0; tries < 6; tries++)
                {
                    float z = Mathf.Lerp(3f, BankSegmentLength - 3f, (float)rng.NextDouble());
                    float u = Mathf.Lerp(camera ? 12f : 16.5f, 42f, (float)rng.NextDouble());
                    float scale = Mathf.Lerp(0.88f, 1.08f, (float)rng.NextDouble());
                    bool medium = rng.NextDouble() < 0.5;
                    if (BankNormal(along0, z, u, side, seed).y < 0.8f) continue;
                    var p = BankPoint(along0, z, u, side, seed);
                    if (!PlacementRules.Allowed(root.TransformPoint(p), PineHeight * scale, info)) continue;
                    var go = PlaceKitModel(root, StraitKit + (medium ? "NAT_PineCluster_M" : "NAT_PineCluster_S"), p + Vector3.down * 0.3f, (float)rng.NextDouble() * 360f, scale);
                    if (go == null) break;
                    PlacementRules.Record(info, go.transform, PineHeight * scale);
                    BankPines++;
                    break;
                }
            }

            // L2 절벽 면: 카메라가 앞면을 보는 높은 기슭에만
            if (!camera)
            {
                int faces = 1 + (rng.NextDouble() < 0.5 ? 1 : 0);
                float used0 = -99f, used1 = -99f;
                for (int n = 0; n < faces; n++)
                {
                    float zc = Mathf.Lerp(7f, BankSegmentLength - 7f, (float)rng.NextDouble());
                    // 판 높이(A 4.2 · B 4.9 · C 5.6m)는 절벽 높이에 맞춰 — 늘리는 배율이 1.1~1.3배쯤 되게(층 무늬 · 물결이 덜 늘어나게)
                    float bandH = BankHeight(along0 + zc, side, seed) * 0.505f;
                    int variant = bandH < 5.4f ? 0 : bandH < 6.3f ? 1 : 2;
                    float half = (8f + variant * 2f) * 0.6f;
                    if (zc + half > used0 && zc - half < used1) continue;   // 앞의 판과 겹침
                    if (PlaceCliffFace(info, root, along0, zc, side, seed, variant)) { used0 = zc - half; used1 = zc + half; BankCliffFaces++; }
                }
            }

            // L2 옛 요새: 4구간마다 1(쪽은 번갈아), 평평한 곳에 바다를 보고, 35%는 폐허
            int slot = ((seed % 4) + 4) % 4;
            if (((index % 4) + 4) % 4 == slot && side == ((Mathf.FloorToInt(index / 4f) & 1) == 0 ? 1 : -1))
            {
                bool ruin = rng.NextDouble() < 0.35;
                for (int tries = 0; tries < 10; tries++)
                {
                    float z = Mathf.Lerp(8f, BankSegmentLength - 8f, (float)rng.NextDouble());
                    float u = Mathf.Lerp(camera ? 16f : 22f, 46f, (float)rng.NextDouble());
                    float lo = float.MaxValue, hi = float.MinValue;
                    for (int i = -1; i <= 1; i++)
                        for (int j = -1; j <= 1; j++)
                        {
                            float y = BankPoint(along0, z + i * 4f, u + j * 4f, side, seed).y;
                            lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
                        }
                    if (hi - lo > 1.6f) continue;
                    var p = BankPoint(along0, z, u, side, seed);
                    p.y = lo - 0.05f;
                    if (!PlacementRules.Allowed(root.TransformPoint(p), FortHeight, info)) continue;
                    // 성가퀴(요청서 바다 = +Y)는 가져온 FBX에서 −Z 쪽 → 180° 더 돌려 바다를 보게
                    var go = PlaceKitModel(root, StraitKit + (ruin ? "MIL_OldFort_Ruin" : "MIL_OldFort"), p, waterYaw + 180f + ((float)rng.NextDouble() - 0.5f) * 30f);
                    if (go == null) break;
                    PlacementRules.Record(info, go.transform, FortHeight);
                    BankForts++;
                    break;
                }
            }
        }

        /// <summary>
        /// 판의 아래 줄 · 위 줄 가운데(받침 노드 공간의 (z, 높이)). 아래 줄이 위 줄보다 +Z(바다 쪽)에 있으면 true.
        /// 아래 줄 = 가장 낮은 높이 0.3m 안, 위 줄 = 가장 높은 높이 0.6m 안.
        /// </summary>
        private static bool MeasureSheet(Transform holder, GameObject model, out Vector2 bottom, out Vector2 top)
        {
            bottom = top = Vector2.zero;
            var pts = new System.Collections.Generic.List<Vector3>();
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null || !mf.sharedMesh.isReadable) continue;
                var m = holder.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                foreach (var v in mf.sharedMesh.vertices) pts.Add(m.MultiplyPoint3x4(v));
            }
            if (pts.Count < 4) return false;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var p in pts) { lo = Mathf.Min(lo, p.y); hi = Mathf.Max(hi, p.y); }
            float bz = 0f, tz = 0f, ty = 0f; int nb = 0, nt = 0;
            foreach (var p in pts)
            {
                if (p.y <= lo + 0.3f) { bz += p.z; nb++; }
                if (p.y >= hi - 0.6f) { tz += p.z; ty += p.y; nt++; }
            }
            if (nb == 0 || nt == 0) return false;
            bottom = new Vector2(bz / nb, lo);
            top = new Vector2(tz / nt, ty / nt);
            return bottom.x > top.x;
        }

        // ------------------------------------------------------------ 물길 바위 곶(NAT_FjordSpit)

        /// <summary>곶 모델의 반 길이 · 반 폭(1배, 수면 근처).</summary>
        public const float SpitHalfLength = 9f, SpitHalfWidth = 3.1f;

        /// <summary>
        /// 물길 안 길쭉한 바위 곶(수로 테마에서 작은 바위섬 일부 대신). 긴 쪽을 물길 방향(±20°)으로 눕혀 물길을 막지 않게 한다.
        /// 판정 = 모델 메시 볼록 콜라이더(섬 층), 수면 윤곽 = 수면 위 꼭짓점의 볼록 껍질. 해안 반경(ShoreAt)은 타원.
        /// </summary>
        public static IslandInfo BuildFjordSpit(Vector3 center, float scale, System.Random rng, Transform parent)
        {
            var prefab = Resources.Load<GameObject>(StraitKit + "NAT_FjordSpit");
            if (prefab == null) return null;
            LoadMaterials();
            var root = new GameObject("Island (NAT_FjordSpit)");
            root.transform.SetParent(parent, false);
            float yaw = Quaternion.LookRotation(SeaRegion.ChannelAxis, Vector3.up).eulerAngles.y + ((float)rng.NextDouble() - 0.5f) * 40f;
            root.transform.SetPositionAndRotation(new Vector3(center.x, 0f, center.z), Quaternion.Euler(0f, yaw, 0f));

            var terrain = Object.Instantiate(prefab, root.transform, false);
            terrain.name = "Kit terrain";
            terrain.transform.localScale = prefab.transform.localScale * scale;
            terrain.transform.localPosition = new Vector3(0f, SeaY, 0f);   // 로우폴리 모델 원점 = 수면(Codex 요청서 0장 — 2026-12-07 바로잡음: 전에는 0.9m 떠 있었다)
            terrain.AddComponent<KeepSharedMeshes>();
            foreach (var c in terrain.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            var hull = new System.Collections.Generic.List<Vector2>();
            float top = SeaY;
            foreach (var mf in terrain.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = true;
                var verts = mf.sharedMesh.vertices;
                foreach (var v in verts)
                {
                    var w = mf.transform.TransformPoint(v);
                    top = Mathf.Max(top, w.y);
                    if (w.y >= SeaY - 0.1f) hull.Add(new Vector2(w.x, w.z));
                }
            }
            SetLayer(terrain, Islands.Layer);
            float a = SpitHalfWidth * scale, b = SpitHalfLength * scale;
            if (hull.Count < 3)   // 메시를 못 읽으면(FBX Read/Write 꺼짐) 타원 윤곽
                for (int i = 0; i < 16; i++)
                {
                    float ang = i * Mathf.PI / 8f, r = Ellipse(ang, a, b) * 0.92f;
                    var w = root.transform.TransformPoint(new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r));
                    hull.Add(new Vector2(w.x, w.z));
                }
            AddFoamRing(root.transform, ang => Ellipse(ang, a, b), rng);
            var info = new IslandInfo
            {
                Center = root.transform.position, Radius = b, Height = top + 0.9f, Rocky = true, Root = root, Art = "NAT_FjordSpit",
                ShoreAt = ang => Ellipse(ang, a, b) * 0.92f, Rim = ConvexHull(hull),
            };
            SetLayer(root, Islands.Layer);
            Islands.Register(info);
            FjordSpits++;
            return info;
        }

        /// <summary>섬 로컬 방향(+X에서 반시계, 라디안)으로 반축 a(X) · b(Z) 타원의 반경.</summary>
        private static float Ellipse(float ang, float a, float b)
        {
            float c = Mathf.Cos(ang) / a, s = Mathf.Sin(ang) / b;
            return 1f / Mathf.Sqrt(c * c + s * s);
        }

        private static Vector2[] ConvexHull(System.Collections.Generic.List<Vector2> pts)
        {
            if (pts.Count < 3) return pts.ToArray();
            pts.Sort((p, q) => p.x != q.x ? p.x.CompareTo(q.x) : p.y.CompareTo(q.y));
            var h = new Vector2[pts.Count * 2];
            int k = 0;
            float Cross(Vector2 o, Vector2 p, Vector2 q) => (p.x - o.x) * (q.y - o.y) - (p.y - o.y) * (q.x - o.x);
            for (int i = 0; i < pts.Count; i++) { while (k >= 2 && Cross(h[k - 2], h[k - 1], pts[i]) <= 0f) k--; h[k++] = pts[i]; }
            for (int i = pts.Count - 2, t = k + 1; i >= 0; i--) { while (k >= t && Cross(h[k - 2], h[k - 1], pts[i]) <= 0f) k--; h[k++] = pts[i]; }
            System.Array.Resize(ref h, k - 1);
            return h;
        }

        /// <summary>
        /// 절벽 면 판 하나: 아래 앞 끝을 도로 단 끝(땅속 0.25m), 위 테두리를 턱 땅속 0.35m에 맞춘다 — 판을 X축으로 뒤로 눕히고(모델 70° → 띠 기울기)
        /// 높이 · 깊이를 같은 배율로 늘린다(폭은 0.9~1.25배까지만). 판 방향은 그 자리 해안선 접선에 맞춘다.
        /// </summary>
        private static bool PlaceCliffFace(IslandInfo info, Transform root, float along0, float zc, int side, int seed, int variant)
        {
            float h = BankHeight(along0 + zc, side, seed);
            if (h < 8f) return false;   // 낮은 기슭은 절벽 띠가 약하다
            string path = StraitKit + "NAT_CliffFace_" + (char)('A' + variant);
            // 단 끝(v 2.3) · 턱(v 7.2 — 절벽 위 0.7m 뒤: 판 위 테두리의 앞뒤 물결이 절벽 띠로 삐져나오지 않게)
            const float uBottom = 2.5f + BankTerraceWidth - 0.2f, uTop = 2.5f + BankTerraceWidth + 4.7f;
            // 판 폭 안에서 가장 낮은 위 땅 높이에 묻는다(구간 안에서 높이가 조금씩 바뀐다)
            float half = 4f + variant;
            float topY = float.MaxValue;
            for (int i = -1; i <= 1; i++) topY = Mathf.Min(topY, BankPoint(along0, zc + i * half, uTop, side, seed).y);
            topY -= 0.35f;
            float bottomY = BankTerraceY - 0.15f;
            if (topY - bottomY < 3f) return false;

            var holder = new GameObject("Cliff face");
            holder.transform.SetParent(root, false);
            var model = PlaceKitModel(holder.transform, path, Vector3.zero, 0f);
            if (model == null) { Object.Destroy(holder); return false; }
            // 판 아래 줄 · 위 줄을 꼭짓점에서 잰다(받침 노드 공간). 요청서는 "바다 = 모델 +Z"였지만 가져온 FBX는 아래 줄(바다 쪽)이 −Z에 있다
            // (2026-12-06 확인) → 아래 줄이 +Z 쪽이 되게 모델을 180° 돌린다. 꼭짓점을 못 읽으면 놓지 않는다(FBX Read/Write 켬).
            if (!MeasureSheet(holder.transform, model, out var mBottom, out var mTop))
            {
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;
                if (!MeasureSheet(holder.transform, model, out mBottom, out mTop)) { Object.Destroy(holder); return false; }
            }
            // 안쪽(−Z)을 +로 잰 모델 벡터 · 목표 벡터
            var mv = new Vector2(mBottom.x - mTop.x, mTop.y - mBottom.y);
            var tv = new Vector2(uTop - uBottom, topY - bottomY);
            // 유니티 X축 회전 +θ는 안쪽(−Z) 수평 벡터를 위로 든다 → 목표 각 − 모델 각(−면 뒤로 눕힘)
            float pitch = (Mathf.Atan2(tv.y, tv.x) - Mathf.Atan2(mv.y, mv.x)) * Mathf.Rad2Deg;
            float s = Mathf.Clamp(tv.magnitude / Mathf.Max(0.1f, mv.magnitude), 0.7f, 2f);
            float sx = Mathf.Clamp(s, 0.9f, 1.25f);
            var scale = new Vector3(sx, s, s);
            holder.transform.localScale = scale;   // 받침 노드 축 = 모델 공간 축(모델 뿌리 회전과 상관없이)

            // 물 쪽 법선: 해안선(루트 x = side·shore(z))의 접선 (side·dS, L)에 수직이고 x가 −side 쪽
            float shA = BankShore(along0 + zc - half, side, seed), shB = BankShore(along0 + zc + half, side, seed);
            float yaw = Mathf.Atan2(-side * 2f * half, shB - shA) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(0f, yaw, 0f) * Quaternion.AngleAxis(pitch, Vector3.right);
            holder.transform.localRotation = rot;
            // 아래 앞 끝을 목표 자리에
            float shC = BankShore(along0 + zc, side, seed);
            var target = new Vector3(side * (shC + uBottom), bottomY, zc);
            holder.transform.localPosition = target - rot * Vector3.Scale(new Vector3(0f, mBottom.y, mBottom.x), scale);

            float height = (topY - bottomY) + 0.4f;
            if (!PlacementRules.Allowed(root.TransformPoint(target), height, info)) { Object.Destroy(holder); return false; }
            PlacementRules.Record(info, holder.transform, height);
            return true;
        }
    }
}
