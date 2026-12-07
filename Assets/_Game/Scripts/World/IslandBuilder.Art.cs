using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// Codex 섬·해안 소품(Resources/Environment, NavalEnvironmentArtBuilder가 만든다)으로 섬을 만든다.
    ///   - 섬: 바위섬 35%는 ENV_RockIslet, 무인도 65%는 소나무섬·등대섬·난파선 만·레이더 기지(시드 변형 4개를 한 종류로)·해안 초소·항구섬·환초 중 하나.
    ///     축척 0.9~1.1, 방향은 무작위. 판정은 프리팹의 볼록 조각.
    ///   - 해안 소품(자동 생성 섬에만): 어항 — 잔교·부잔교와 어선, 작업장, 해안에 붙인 방파제.
    ///     바위섬 — 해식 아치, 절차형 섬 — 항로 부표. 어선·부표는 물결에 출렁인다.
    /// 프리팹이 없거나 ArtDisabled면 절차형 섬만 만든다.
    /// </summary>
    public static partial class IslandBuilder
    {
        /// <summary>검증용: 켜면 Codex 섬·해안 소품을 쓰지 않는다(절차형만).</summary>
        public static bool ArtDisabled;

        private const double RockArtChance = 0.35, GreenArtChance = 0.65;

        private static List<EnvironmentArt> s_rockArt, s_greenArt;
        private static readonly Dictionary<string, GameObject> s_props = new();

        private static void LoadArt()
        {
            if (s_rockArt != null) return;
            s_rockArt = new List<EnvironmentArt>();
            s_greenArt = new List<EnvironmentArt>();
            foreach (var go in Resources.LoadAll<GameObject>("Environment/Islands"))
            {
                var art = go.GetComponent<EnvironmentArt>();
                if (art == null || !art.island || art.rimRadii == null || art.rimRadii.Length == 0) continue;
                (art.rocky ? s_rockArt : s_greenArt).Add(art);
            }
            s_rockArt.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            s_greenArt.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }

        /// <summary>모든 Codex 섬 프리팹(검증용).</summary>
        public static IEnumerable<EnvironmentArt> ArtIslands
        {
            get
            {
                LoadArt();
                foreach (var a in s_rockArt) yield return a;
                foreach (var a in s_greenArt) yield return a;
            }
        }

        public static EnvironmentArt FindArt(string name)
        {
            foreach (var a in ArtIslands) if (a.name == name) return a;
            return null;
        }

        /// <summary>
        /// 이 자리에 Codex 섬을 쓸지 정한다(쓰지 않으면 null). 난수는 늘 같은 수만큼 쓴다(배치 재현).
        /// </summary>
        /// <summary>
        /// 해역별 Codex 섬 목록(2026-12-07): 모델 이름 앞부분 → 비중(0 = 그 해역에 안 나옴). 표에 없는 해역(훈련 · 검사)은 모두 1.
        /// 전에는 모든 해역이 같은 목록에서 뽑아 군도에 소나무 섬이, 1 · 3 · 4스테이지에 같은 섬이 나왔다.
        ///   군도: 열대 — 환초 · 난파선 만 · 등대섬 · 어항 섬 위주, 군 시설은 줄이고 소나무 섬 없음.
        ///   개방해역: 숨을 곳 없는 먼바다 — 바위섬 · 외딴 등대 · 환초 · 난파선 만만. 항구 · 군 초소 없음.
        ///   내해: 공업 지대 — 바위섬 · 초소 · 레이더 · 항구 · 등대. 열대 환초 · 소나무 섬 없음.
        ///   수로: Codex 섬을 쓰지 않는다(물길 바위섬 · 바위 곶 · 소나무 섬 — IslandField).
        /// </summary>
        private static readonly Dictionary<SeaKind, (string prefix, float weight)[]> RegionArt = new()
        {
            [SeaKind.Archipelago] = new[] { ("ENV_Atoll", 1.5f), ("ENV_WreckCove", 1.3f), ("ENV_LighthouseIsland", 1.2f), ("ENV_HarborIsland", 1f),
                                            ("ENV_CoastalOutpost", 0.7f), ("ENV_RadarOutpost", 0.7f), ("ENV_RockIslet", 1f), ("ENV_PineIsland", 0f) },
            [SeaKind.Open] = new[] { ("ENV_RockIslet", 1f), ("ENV_LighthouseIsland", 0.8f), ("ENV_Atoll", 0.6f), ("ENV_WreckCove", 0.6f),
                                     ("ENV_HarborIsland", 0f), ("ENV_CoastalOutpost", 0f), ("ENV_RadarOutpost", 0f), ("ENV_PineIsland", 0f) },
            [SeaKind.InlandSea] = new[] { ("ENV_RockIslet", 1f), ("ENV_CoastalOutpost", 1f), ("ENV_RadarOutpost", 1f), ("ENV_HarborIsland", 1f),
                                          ("ENV_LighthouseIsland", 0.7f), ("ENV_WreckCove", 0.5f), ("ENV_Atoll", 0f), ("ENV_PineIsland", 0f) },
        };

        /// <summary>그 해역에서 이 Codex 섬의 비중(sea가 null이면 1).</summary>
        public static float RegionArtWeight(string artName, SeaKind? sea)
        {
            if (sea == null || !RegionArt.TryGetValue(sea.Value, out var table)) return 1f;
            foreach (var (prefix, w) in table) if (artName.StartsWith(prefix, System.StringComparison.Ordinal)) return w;
            return 1f;
        }

        /// <summary>그 해역에서 이 자연 키트 섬을 쓰는가(모래섬 키트 = 야자수 · 텐트 — 내해에는 안 맞는다).</summary>
        public static bool KitAllowedIn(Kit k, SeaKind? sea) => !(k == Kit.SandIslet && sea == SeaKind.InlandSea)
                                                             && !((k == Kit.AtollS || k == Kit.AtollM) && sea != null && sea != SeaKind.Archipelago)
                                                             && !(k == Kit.AtollRing && sea != null && sea != SeaKind.Open)
                                                             && !((k == Kit.ReclaimS || k == Kit.ReclaimM) && sea != null && sea != SeaKind.InlandSea);

        public static EnvironmentArt PickArt(bool rocky, System.Random rng, out float scale) => PickArt(rocky, rng, out scale, null);

        public static EnvironmentArt PickArt(bool rocky, System.Random rng, out float scale, SeaKind? sea)
        {
            // 구역 난수는 비슷한 시드에서 시작해 앞쪽 값끼리 닮는다 — 섞어서 쓴다(그대로 쓰면 한 종류로 몰림)
            double roll = Mix01(rng.Next()), pick = Mix01(rng.Next()), size = Mix01(rng.Next());
            scale = 1f;
            if (ArtDisabled) return null;
            LoadArt();
            var list = rocky ? s_rockArt : s_greenArt;
            if (list.Count == 0 || roll >= (rocky ? RockArtChance : GreenArtChance)) return null;

            // 레이더 기지는 같은 섬의 시드 변형이 여러 개 — 묶어서 한 종류만큼만 나오게
            int radar = 0;
            foreach (var a in list) if (a.name.StartsWith("ENV_RadarOutpost")) radar++;
            float Weight(EnvironmentArt a) => (a.name.StartsWith("ENV_RadarOutpost") ? 1f / radar : 1f) * RegionArtWeight(a.name, sea);
            float total = 0f;
            foreach (var a in list) total += Weight(a);
            if (total <= 0f) return null;   // 이 해역에 맞는 Codex 섬이 없다 → 절차형
            float x = (float)pick * total;
            EnvironmentArt chosen = null;
            foreach (var a in list)
            {
                float w = Weight(a);
                if (w <= 0f) continue;
                chosen = a;
                x -= w;
                if (x < 0f) break;
            }
            scale = Mathf.Lerp(0.9f, 1.1f, (float)size);
            return chosen;
        }

        /// <summary>Codex 섬 하나. 수면선(-0.9)은 축척과 상관없이 맞춘다.</summary>
        public static IslandInfo BuildArt(Vector3 center, EnvironmentArt art, float scale, System.Random rng, Transform parent)
        {
            LoadMaterials();
            LoadDecorMaterials();
            var root = new GameObject($"Island ({art.name})");
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(new Vector3(center.x, 0f, center.z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));

            var inst = Object.Instantiate(art.gameObject, root.transform, false);
            inst.name = "Art";
            inst.transform.localPosition = new Vector3(0f, SeaY * (1f - scale), 0f);
            inst.transform.localScale = Vector3.one * scale;
            var shape = inst.GetComponent<EnvironmentArt>();
            if (s_coastalTerrain != null && !shape.rocky && art.name != "ENV_Atoll")
                foreach (var mesh in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (!mesh.name.StartsWith("TerrainShell", System.StringComparison.Ordinal) || !mesh.TryGetComponent<MeshRenderer>(out var renderer)) continue;
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++) slots[i] = s_coastalTerrain;
                    renderer.sharedMaterials = slots;
                }

            AddFoamRing(root.transform, a => shape.RimAt(a) * scale, rng);

            // 등대 불빛(기존 등대와 같은 4초 회전등)
            if (s_glow != null && shape.lamps != null)
                foreach (var lamp in shape.lamps)
                {
                    if (lamp == null) continue;
                    var glow = new GameObject("Lamp glow", typeof(MeshFilter), typeof(MeshRenderer));
                    glow.transform.SetParent(root.transform, false);   // 모델 밖(섬을 치울 때 런타임 메시로 지워진다)
                    glow.transform.position = lamp.position;
                    glow.GetComponent<MeshFilter>().sharedMesh = GlowQuad(new Color(1f, 0.9f, 0.55f, 1f));
                    var r = glow.GetComponent<MeshRenderer>();
                    r.sharedMaterial = s_glow;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    r.receiveShadows = false;
                    if (!root.TryGetComponent<IslandLights>(out var lights)) lights = root.AddComponent<IslandLights>();
                    lights.Add(glow.transform, (float)rng.NextDouble() * 4f);
                }

            int n = shape.rimRadii.Length;
            var rim = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                float r = shape.rimRadii[i] * scale * 0.9f;
                var w = root.transform.TransformPoint(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                rim[i] = new Vector2(w.x, w.z);
            }

            SetLayer(root, Islands.Layer);
            var info = new IslandInfo
            {
                Center = root.transform.position, Radius = shape.shoreRadius * scale, Height = shape.height * scale, Rocky = shape.rocky,
                Rim = rim, Root = root, Lighthouse = shape.lighthouse, Wreck = shape.wreck, Seals = shape.seals, Art = art.name,
            };
            Islands.Register(info);
            return info;
        }

        // ------------------------------------------------------------ 해안 소품

        private static GameObject Prop(string name)
        {
            if (!s_props.TryGetValue(name, out var go))
            {
                go = Resources.Load<GameObject>($"Environment/Props/{name}");
                s_props[name] = go;
            }
            return go;
        }

        /// <summary>검증용: 흰색으로 바꾼 빨강 항로 부표 재질 수(D5).</summary>
        public static int WhitenedBuoyMaterials;

        /// <summary>D5(2026-12-06): 이름에 Red가 든 재질 · 팔레트 붉은 칸을 테마의 흰 칸으로(등불 렌즈 · 다른 칸은 그대로).</summary>
        internal static void WhitenRed(GameObject go, SeaTheme theme)
        {
            var white = LowPolyMaterials.Get(theme, "MAT_IslandWhite", false);
            if (white == null) return;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string slot = LowPolyMaterials.SlotOf(m);
                    if (slot == "Emergency Red" || slot == "MAT_IslandRed" || (slot == null && m.name.IndexOf("Red", System.StringComparison.OrdinalIgnoreCase) >= 0))
                    { mats[i] = white; changed = true; WhitenedBuoyMaterials++; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// 자동 생성 섬 둘레에 해안 소품을 놓는다(검증용 수동 배치 섬에는 놓지 않는다). 난수는 늘 같은 수만큼 쓴다.
        /// 놓은 소품까지 덮도록 섬 반경(간격 판정)을 넓힌다.
        /// </summary>
        public static void DressCoast(IslandInfo info, System.Random rng)
        {
            var r = new double[12];
            for (int i = 0; i < r.Length; i++) r[i] = Mix01(rng.Next());
            if (ArtDisabled || info == null || info.Root == null) return;

            var root = info.Root.transform;
            var art = root.GetComponentInChildren<EnvironmentArt>();
            float scale = art != null && art.island ? art.transform.localScale.x : 1f;
            bool hasArt = art != null && art.island;
            float Rim(float a) => hasArt ? art.RimAt(a) * scale : info.ShoreAt != null ? info.ShoreAt(a) * 0.92f : info.Radius * 0.92f;
            float Angle(double t) => (float)t * Mathf.PI * 2f;
            Physics.SyncTransforms();
            DressShoreline(info, Rim, Angle(r[9]), r[10] < 0.5);
            float reach = info.Radius;
            int placed = 0;

            void Count(Vector3 local, float extent)
            {
                placed++;
                reach = Mathf.Max(reach, new Vector2(local.x, local.z).magnitude + extent);
            }

            if (!info.Rocky)
            {
                // 항구섬과 일부 완만한 자연섬만 어항으로 꾸민다. 등대·초소 섬은 각자의 역할을 유지한다.
                bool harbor = info.Art == "ENV_HarborIsland";
                bool fishingCoast = harbor || ((info.Art == null || info.Art == "NAT_IsletBase") && r[4] < 0.30);
                if (fishingCoast)
                {
                    Vector3 pierOrigin = default, pierEnd = default;
                    bool dock = false;
                    if (harbor && art != null && art.jettyEnds != null)
                    {
                        foreach (var end in art.jettyEnds)
                        {
                            if (end == null) continue;
                            dock = GetJettyEnds(end.parent, info.Center, out pierOrigin, out pierEnd);
                            if (dock) break;
                        }
                    }
                    if (!dock)
                    {
                        for (int tryIndex = 0; tryIndex < 5; tryIndex++)
                        {
                            float angle = Angle(r[5]) + tryIndex * 1.26f;
                            var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                            if (!CoastalGround(root, dir, Rim(angle), SeaY + 0.83f, out var shore)) continue;
                            var pontoon = PlaceAnchored("ENV_FloatingPontoon", root, shore, root.TransformDirection(dir), "ShoreConnection");
                            if (pontoon == null) continue;
                            pierOrigin = shore;
                            pierEnd = shore + root.TransformDirection(dir) * 9f;
                            Count(root.InverseTransformPoint(pierEnd), 1.8f);
                            dock = true;
                            break;
                        }
                    }

                    if (dock)
                    {
                        var along = Vector3.ProjectOnPlane(pierEnd - pierOrigin, Vector3.up).normalized;
                        if (along.sqrMagnitude > 0f)
                        {
                            var berth = MoorFishingBoat(root, pierEnd, along, r[2] < 0.5, r[1] < 0.45);
                            if (berth != null) Count(berth.localPosition, 3f);

                            if (PlaceFishingWorkyard(root, pierOrigin, along)) placed++;

                            if (harbor && r[6] < 0.65)
                            {
                                var local = root.InverseTransformPoint(pierEnd);
                                float pierAngle = Mathf.Atan2(local.z, local.x);
                                float sign = r[7] < 0.5 ? -1f : 1f;
                                for (int attempt = 0; attempt < 4; attempt++)
                                {
                                    float angle = pierAngle + sign * (attempt % 2 == 0 ? 1f : -1f) * (0.67f + attempt / 2 * 0.30f);
                                    var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                                    if (!CoastalGround(root, dir, Rim(angle), SeaY + 0.56f, out var wallShore)) continue;
                                    var wall = PlaceAnchored("ENV_Breakwater", root, wallShore, root.TransformDirection(dir), "Snap_Start");
                                    if (wall == null) continue;
                                    Count(wall.transform.localPosition, 7f);
                                    break;
                                }
                            }
                        }
                    }
                }
            }
            else if (r[0] < 0.3)
            {
                // 해식 아치: 바위섬 앞바다
                float a = Angle(r[3]);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var local = dir * (Rim(a) + 6f);
                var yaw = Quaternion.Euler(0f, (float)r[2] * 360f, 0f) * Vector3.forward;
                if (PlaceProp("ENV_SeaRockArch", root, root.TransformPoint(local), yaw, null, 4.6f) != null) Count(local, 4.5f);
            }

            // 항로 부표(Codex 섬에는 이미 있다)
            if (!hasArt && r[11] < 0.25)
            {
                for (int i = 0; i < 2; i++)
                {
                    float a = Angle((r[11] * 7.3 + i * 0.13) % 1.0);
                    var local = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (Rim(a) + 7f + i * 2.5f);
                    // 2026-11-19 낮과 밤: 짝을 빨강 · 초록 항로 부표(Codex DayNight_v1)로, 밤에 4초에 한 번 점멸. 모델이 없으면 예전 부표 + 등불
                    // 2026-12-06 로우폴리 테마 해역(D5): 붉은색은 적 전용 — 빨강 부표를 흰색(몸통 · 등불)으로
                    var theme = SeaTheme.Current;
                    var color = i == 0 ? (theme != null ? new Color(1f, 0.97f, 0.9f) : Game.View.NavLights.Port) : Game.View.NavLights.Starboard;
                    var world = root.TransformPoint(local);
                    GameObject buoy = null;
                    if (Islands.IsClear(new Vector3(world.x, SeaY, world.z), 0.8f))
                        buoy = Game.View.DayNightProps.Place(root, i == 0 ? Game.View.DayNightProps.ChannelRed : Game.View.DayNightProps.ChannelGreen,
                            new Vector3(local.x, SeaY - root.position.y, local.z), (float)r[2] * 360f + i * 40f);
                    if (buoy != null) { buoy.name = "Coast channel buoy"; Physics.SyncTransforms(); if (i == 0 && theme != null) WhitenRed(buoy, theme); }
                    else buoy = PlaceProp("ENV_NavigationBuoy", root, world, Vector3.forward, null, 0.8f);
                    if (buoy != null)
                    {
                        Count(local, 1f);
                        Game.View.DayNightProps.Lamp(buoy, color, 0.45f, 4f, 0.25f, (float)r[11] + i * 0.5f);
                    }
                }
            }

            info.CoastProps += placed;
            if (placed > 0) SetLayer(info.Root, Islands.Layer);
            info.Radius = Mathf.Max(info.Radius, reach);
        }

        // 기존 지형에만 얹는다. 물가 암반, 그 위 퇴적물, 더 높은 곳의 풀 순으로 높이를 고른다.
        private static void DressShoreline(IslandInfo info, System.Func<float, float> rim, float start, bool ledges)
        {
            if (info.Bank) return;
            var root = info.Root.transform;
            int groups = info.Rocky ? 2 : info.Radius > 14f ? 3 : 2;
            for (int i = 0; i < groups; i++)
            {
                float a = start + i * 2.39996f;
                bool slab = i % 2 == 0 ? ledges : !ledges;
                float scale = Mathf.Lerp(0.62f, 1.22f, Mathf.InverseLerp(5f, 28f, rim(a)));
                string stone = slab ? "NAT_TidalLedges" : "NAT_WaveBoulders";
                TryPlace(stone, a, 0.93f, scale, 0.10f, 2.2f, 0.64f);
                if (info.Rocky || info.MilitaryBase) continue;
                TryPlace("NAT_DuneGrass", a + 0.10f, 0.75f, scale, 0.35f, 3.5f, 0.78f);
                if (i == 0 && ledges)
                    TryPlace("NAT_TangledDriftwood", a - 0.22f, 0.88f, scale, 0.16f, 1.7f, 0.78f);
            }

            void TryPlace(string model, float angle, float fraction, float scale, float minHeight, float maxHeight, float minNormal)
            {
                var dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var along = new Vector3(-dir.z, 0f, dir.x);
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    float radius = rim(angle) * (fraction - attempt * 0.07f);
                    if (radius < 1.3f * scale) return;
                    var p = dir * radius;
                    if (!Ground(root, p, out float y, out var normal)
                        || y < SeaY + minHeight || y > SeaY + maxHeight || normal.y < minNormal) continue;
                    // 발밑의 양 끝과 바다 쪽도 샘플링해 절벽 밖으로 걸치거나 한쪽만 뜨는 것을 줄인다.
                    if (!Ground(root, p + along * scale, out float left, out _)
                        || !Ground(root, p - along * scale, out float right, out _)
                        || !Ground(root, p + dir * (scale * 0.48f), out float foot, out _)
                        || Mathf.Abs(left - right) > 0.85f * scale || foot < SeaY + 0.04f) continue;
                    p.y = y - (model == "NAT_DuneGrass" ? 0.03f : 0.14f) * scale;
                    var go = PlaceKitModel(root, Nat + model, p, angle * -Mathf.Rad2Deg + 90f, scale);
                    if (go != null && model != "NAT_DuneGrass")
                        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, normal) * go.transform.rotation;
                    return;
                }
            }
        }

        // 모델의 FBX 축이 다를 수 있으므로 잔교 콜라이더의 수평 장축을 월드에서 읽는다.
        private static bool GetJettyEnds(Transform jetty, Vector3 islandCenter, out Vector3 shore, out Vector3 end)
        {
            shore = end = default;
            var box = jetty.GetComponentInChildren<BoxCollider>();
            if (box == null) return false;
            var t = box.transform;
            var longitudinal = Vector3.ProjectOnPlane(t.TransformVector(Vector3.right * box.size.x), Vector3.up);
            var y = Vector3.ProjectOnPlane(t.TransformVector(Vector3.up * box.size.y), Vector3.up);
            var z = Vector3.ProjectOnPlane(t.TransformVector(Vector3.forward * box.size.z), Vector3.up);
            if (y.sqrMagnitude > longitudinal.sqrMagnitude) longitudinal = y;
            if (z.sqrMagnitude > longitudinal.sqrMagnitude) longitudinal = z;
            if (longitudinal.sqrMagnitude < 1f) return false;
            var center = t.TransformPoint(box.center);
            if (Vector3.Dot(center - islandCenter, longitudinal) < 0f) longitudinal = -longitudinal;
            shore = center - longitudinal * 0.5f;
            end = center + longitudinal * 0.5f;
            return true;
        }

        // 빌린 해안 반경 근처를 훑어 접속 소켓과 지면의 높이가 가까운 지점을 고른다.
        private static bool CoastalGround(Transform root, Vector3 dir, float radius, float socketY, out Vector3 shore)
        {
            for (float offset = 1f; offset >= -3f; offset -= 0.5f)
            {
                var p = dir * (radius + offset);
                if (!Ground(root, p, out float y, out var normal) || normal.y < 0.73f || y < SeaY + 0.12f) continue;
                if (Mathf.Abs(y + root.position.y - socketY) > 0.36f) continue;
                shore = root.TransformPoint(new Vector3(p.x, y, p.z));
                return true;
            }
            shore = default;
            return false;
        }

        private static Transform MoorFishingBoat(Transform root, Vector3 end, Vector3 along, bool portFirst, bool skiff)
        {
            var side = Vector3.Cross(Vector3.up, along) * (portFirst ? -1f : 1f);
            for (int berthIndex = 0; berthIndex < 2; berthIndex++, side = -side)
            {
                var pos = end - along * 1.15f + side * 2.8f;
                // 수면 캡슐을 선수·중앙·선미에 대어 땅과 잔교를 피한다.
                float half = skiff ? 1.8f : 2.35f;
                if (!Islands.IsClear(pos, 0.95f) || !Islands.IsClear(pos - along * half, 0.8f)
                    || !Islands.IsClear(pos + along * half, 0.8f)) continue;
                if (!skiff)
                    return PlaceProp("ENV_FishingBoat", root, pos, along, "MooringPoint_01", 0.95f)?.transform;

                var local = root.InverseTransformPoint(new Vector3(pos.x, SeaY, pos.z));
                var direction = root.InverseTransformDirection(along);
                var boat = PlaceKitModel(root, "Environment/Props/ENV_CoastSkiff", local,
                    Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg);
                if (boat == null) return null;
                boat.name = "Coast ENV_CoastSkiff";
                var hull = new GameObject("Skiff hull collision");
                hull.transform.SetParent(root, false);
                hull.transform.SetPositionAndRotation(boat.transform.position, Quaternion.LookRotation(along, Vector3.up));
                hull.AddComponent<BoxCollider>().size = new Vector3(1.25f, 0.55f, 3.5f);
                hull.layer = Islands.Layer;
                return boat.transform;
            }
            return null;
        }

        private static bool PlaceFishingWorkyard(Transform root, Vector3 origin, Vector3 along)
        {
            var right = Vector3.Cross(Vector3.up, along);
            var yaw = root.InverseTransformDirection(along);
            float angle = Mathf.Atan2(yaw.x, yaw.z) * Mathf.Rad2Deg;
            var rotation = Quaternion.Euler(0f, angle, 0f);
            // 만 양쪽의 낮은 해안과 조금 더 안쪽 부지를 차례대로 본다.
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float inland = 2.6f + (attempt / 4) * 1.65f;
                float across = (3.3f + (attempt / 2 % 2) * 1.8f) * (attempt % 2 == 0 ? -1f : 1f);
                var local = root.InverseTransformPoint(origin - along * inland + right * across);
                if (!Ground(root, local, out float y, out var slope) || slope.y < 0.74f || y < SeaY + 0.35f) continue;
                float low = y, high = y;
                bool fits = true;
                for (int corner = 0; corner < 4; corner++)
                {
                    var p = local + rotation * new Vector3((corner & 1) == 0 ? -1.35f : 1.35f,
                        0f, (corner & 2) == 0 ? -0.85f : 0.85f);
                    if (!Ground(root, p, out float foot, out _) || foot < SeaY + 0.23f) { fits = false; break; }
                    low = Mathf.Min(low, foot);
                    high = Mathf.Max(high, foot);
                }
                if (!fits || high - low > 0.9f) continue;
                bool needsFooting = high - low > 0.24f;
                local.y = needsFooting ? high + 0.06f : low - 0.03f;
                var yard = PlaceKitModel(root, "Environment/Props/ENV_FishingWorkyard", local, angle);
                if (yard == null) return false;
                yard.name = "Coast ENV_FishingWorkyard";
                if (needsFooting && s_cliff != null)
                {
                    // 바닥을 수평으로 받쳐 해변에 발이 뜨거나 상자가 경사에 묻히는 일을 피한다.
                    var footing = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    footing.name = "Workyard footing";
                    footing.transform.SetParent(root, false);
                    footing.AddComponent<KeepSharedMeshes>();
                    float thickness = local.y - low + 0.13f;
                    footing.transform.localPosition = local + Vector3.down * (thickness * 0.5f);
                    footing.transform.localRotation = rotation;
                    footing.transform.localScale = new Vector3(3.05f, thickness, 2.05f);
                    footing.GetComponent<Renderer>().sharedMaterial = s_cliff;
                    footing.GetComponent<Collider>().enabled = false;
                }
                return true;
            }
            return false;
        }

        /// <summary>
        /// 물 위 소품: 수면(-0.9)에 원점을 두고 axisSocket(원점 → 소켓) 방향을 heading으로 돌린다. 자리에 땅·다른 판정이 있으면 놓지 않는다.
        /// </summary>
        private static GameObject PlaceProp(string name, Transform root, Vector3 world, Vector3 heading, string axisSocket, float clearRadius)
        {
            var prefab = Prop(name);
            if (prefab == null) return null;
            var pos = new Vector3(world.x, SeaY, world.z);
            if (!Islands.IsClear(pos, clearRadius)) return null;
            heading.y = 0f;
            if (heading.sqrMagnitude < 1e-4f) heading = Vector3.forward;
            var axis = SocketAxis(prefab.transform, axisSocket);
            var rot = Quaternion.LookRotation(heading.normalized, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(axis, Vector3.up));
            var go = Object.Instantiate(prefab, pos, rot, root);
            go.name = "Coast " + name;
            // 게임의 초기 군함과 비교한 연안 어선 축척(원본 길이 7.8m → 약 5.1m).
            if (name == "ENV_FishingBoat") go.transform.localScale = prefab.transform.localScale * 0.65f;
            Physics.SyncTransforms();
            return go;
        }

        /// <summary>육지에 붙는 물 위 소품(부잔교): 소켓(해안 연결점)을 shore에 대고, 소켓 → 원점 방향을 outward로.</summary>
        private static GameObject PlaceAnchored(string name, Transform root, Vector3 shore, Vector3 outward, string socket)
        {
            var prefab = Prop(name);
            if (prefab == null) return null;
            var s = Find(prefab.transform, socket);
            if (s == null) return null;   // 연결점 없는 모델을 육지와 떨어진 채 놓지 않는다
            // 2026-11-21 Codex 점검: FBX를 그대로 쓰는 소품(ENV_BaseMooringPier · ENV_BaseBreakwater — 축 변환을 굽지 않은 Blender +Z 상향)은
            // 뿌리에 눕히는 회전이 들어 있다. 예전에는 그 회전을 해안 방향 회전으로 덮어써 부두가 해안에 수직으로 섰다.
            // 소켓 위치를 뿌리 회전 · 축척이 들어간 공간(원본 그대로 놓았을 때의 월드 오프셋)에서 재고, 해안 방향 회전(수평)을 뿌리 회전 앞에 곱한다.
            Vector3 local = s.position - prefab.transform.position;
            local.y = 0f;
            Vector3 axis = local.sqrMagnitude > 1e-4f ? -local.normalized : Vector3.forward;   // 소켓 → 원점
            outward.y = 0f;
            var yaw = Quaternion.LookRotation(outward.normalized, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(axis, Vector3.up));
            var rot = yaw * prefab.transform.rotation;
            var pos = shore - yaw * local;
            pos.y = SeaY;
            // 바다 쪽 끝이 물 위여야 한다(육지에 파묻히면 놓지 않는다)
            Vector3 tip = pos + yaw * (axis * 3f);
            if (!Islands.IsClear(new Vector3(tip.x, 0f, tip.z), 1.2f)) return null;
            var go = Object.Instantiate(prefab, pos, rot, root);
            go.name = "Coast " + name;
            Physics.SyncTransforms();
            return go;
        }

        /// <summary>프리팹 로컬에서 원점 → 소켓의 수평 방향(소켓이 없으면 +Z).</summary>
        private static Vector3 SocketAxis(Transform root, string socket)
        {
            if (string.IsNullOrEmpty(socket)) return Vector3.forward;
            var s = Find(root, socket);
            if (s == null) return Vector3.forward;
            var local = root.InverseTransformPoint(s.position);
            local.y = 0f;
            return local.sqrMagnitude > 1e-4f ? local.normalized : Vector3.forward;
        }

        /// <summary>정수를 섞어 [0, 1) 값으로(SplitMix/Murmur 마무리 단계).</summary>
        private static double Mix01(int x)
        {
            uint z = unchecked((uint)x + 0x9E3779B9u);
            z = unchecked((z ^ (z >> 16)) * 0x85EBCA6Bu);
            z = unchecked((z ^ (z >> 13)) * 0xC2B2AE35u);
            z ^= z >> 16;
            return z / 4294967296.0;
        }

        private static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var f = Find(c, name); if (f != null) return f; }
            return null;
        }
    }
}
