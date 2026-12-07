using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// 재질 연결 한곳(2026-12-05, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 4-1 · 9-1).
    /// FBX · 절차형 메시의 재질 이름 → 팔레트 칸 → 해역 테마별 공유 재질(`Naval/LowPoly`).
    ///   - 지형 칸(MAT_IslandCoastalTerrain · MAT_IslandSand · MAT_IslandGrass) → 높이 · 경사 띠 재질(테마의 지형 띠 색).
    ///   - 나머지 칸 → 면 명암 단색 재질. 잎 · 천 칸은 메시에 정점 색이 있으면 바람 흔들림(R 칠).
    ///   - 바위 · 절벽 · 물속 · 지형은 가림 투명화(디더)에서 뺀다 — 섬이 통째로 사라지면 엄폐가 읽히지 않는다(계획 V3).
    ///   - 등불(ENV_Lamp)은 밤에만, 플레어(ENV_Flare)는 늘 빛난다.
    /// 칸에 없는 재질(물보라 · 불빛 판 · 함선 재질 등)은 그대로 둔다. 테마가 꺼진 해역이면 아무것도 바꾸지 않는다.
    /// 셰이더가 빌드에 들어가도록 `Resources/LowPoly/MAT_LowPolyBase · MAT_LowPolyTerrain`을 복제해 쓴다.
    /// </summary>
    public static class LowPolyMaterials
    {
        private static readonly HashSet<string> TerrainSlots = new() { "MAT_IslandCoastalTerrain", "MAT_IslandSand", "MAT_IslandGrass" };
        private static readonly HashSet<string> SolidSlots = new()
        {
            "MAT_IslandRock", "MAT_IslandCliff", "ENV_RockStrata", "ENV_WetRock", "ENV_Coral", "ENV_Seabed", "ENV_Kelp", "ENV_Asphalt",
        };
        private static readonly HashSet<string> WindSlots = new()
        {
            "MAT_IslandTree", "ENV_Moss", "ENV_PineHighlight", "ENV_Canvas", "ENV_Kelp", "LIV_Field", "LIV_Emblem", "LIV_Trim",
        };

        private static readonly Dictionary<(SeaKind, string, bool, bool), Material> s_cache = new();
        private static readonly Dictionary<string, string> s_slotOf = new();
        private static Material s_base, s_terrain;
        private static readonly Regex Suffix = new(@"(\.\d+)?( \(Instance\))*$", RegexOptions.Compiled);

        /// <summary>검증용: 지금까지 바꾼 렌더러 수 · 처음 보는 재질 이름(칸 없음).</summary>
        public static int Swapped { get; private set; }
        public static readonly HashSet<string> Unmapped = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_cache.Clear();
            s_slotOf.Clear();
            Unmapped.Clear();
            Swapped = 0;
            s_base = s_terrain = null;
        }

        /// <summary>재질 이름 → 팔레트 칸(없으면 null).</summary>
        public static string SlotOf(Material m)
        {
            if (m == null) return null;
            string raw = m.name;
            if (s_slotOf.TryGetValue(raw, out var slot)) return slot;
            string name = Suffix.Replace(raw, "");
            slot = TerrainSlots.Contains(name) || SeaTheme.Base.ContainsKey(name) ? name : null;
            s_slotOf[raw] = slot;
            return slot;
        }

        public static bool IsLowPoly(Material m) => m != null && m.shader != null && m.shader.name == "Naval/LowPoly";

        /// <summary>테마 · 칸 · 바람 여부의 공유 재질. solid = 가림 투명화에서 뺀다(적 시설 — 쏠 대상은 지우지 않는다).</summary>
        public static Material Get(SeaTheme theme, string slot, bool wind, bool solid = false)
        {
            if (theme == null || slot == null) return null;
            bool terrain = TerrainSlots.Contains(slot);
            if (terrain) wind = false;
            var key = (theme.Kind, terrain ? "<terrain>" : slot, wind, solid && !terrain);
            if (s_cache.TryGetValue(key, out var mat) && mat != null) return mat;
            if (s_base == null) s_base = Resources.Load<Material>("LowPoly/MAT_LowPolyBase");
            if (s_terrain == null) s_terrain = Resources.Load<Material>("LowPoly/MAT_LowPolyTerrain");
            var template = terrain ? s_terrain : s_base;
            if (template == null) return null;
            mat = new Material(template) { name = terrain ? $"LP Terrain ({theme.Kind})" : $"LP {slot} ({theme.Kind}){(wind ? " wind" : "")}{(solid ? " solid" : "")}" };
            if (terrain)
            {
                mat.SetColor("_WetColor", theme.Wet);
                mat.SetColor("_SandColor", theme.Sand);
                mat.SetColor("_GrassColor", theme.Grass);
                mat.SetColor("_Grass2Color", theme.Grass2);
                mat.SetColor("_CliffColor", theme.Cliff);
                mat.SetFloat("_FaceJitter", 0f);   // 지형은 면 흔들림 없음(촘촘한 메시에서 도트처럼 보였다 — 셰이더도 지형 모드에서 끈다)
                mat.SetFloat("_Revealable", 0f);
            }
            else
            {
                var c = theme.Slot(slot);
                mat.SetColor("_BaseColor", c);
                mat.SetFloat("_Revealable", solid || SolidSlots.Contains(slot) ? 0f : 1f);
                mat.SetFloat("_WindAmount", wind ? (slot == "ENV_Canvas" || slot.StartsWith("LIV_") ? 0.18f : 0.28f) : 0f);
                if (slot == "ENV_Lamp") { mat.SetColor("_EmissionColor", c * 2.2f); mat.SetFloat("_EmissionNight", 1f); }
                else if (slot == "ENV_Flare") { mat.SetColor("_EmissionColor", c * 3f); mat.SetFloat("_EmissionNight", 0f); }
            }
            LowPolyGlobals.Ensure();
            s_cache[key] = mat;
            return mat;
        }

        /// <summary>
        /// root 아래 메시 렌더러의 칸 재질을 지금 테마 재질로 바꾼다. 바꾼 렌더러 수(테마가 꺼져 있으면 0).
        /// 이미 LowPoly 재질이면 건너뛴다(같은 루트에 다시 불러도 된다).
        /// </summary>
        public static int Apply(GameObject root) => Apply(root, SeaTheme.Current);

        public static int Apply(GameObject root, SeaTheme theme, bool solid = false)
        {
            if (root == null || theme == null) return 0;
            int count = 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r is not MeshRenderer && r is not SkinnedMeshRenderer) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                bool? hasColors = null;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || IsLowPoly(m)) continue;
                    string slot = SlotOf(m);
                    if (slot == null) { Unmapped.Add(Suffix.Replace(m.name, "")); continue; }
                    bool wind = false;
                    if (WindSlots.Contains(slot))
                    {
                        hasColors ??= MeshHasColors(r);
                        wind = hasColors.Value;
                    }
                    var lp = Get(theme, slot, wind, solid);
                    if (lp == null) continue;
                    mats[i] = lp;
                    changed = true;
                }
                if (!changed) continue;
                r.sharedMaterials = mats;
                count++;
            }
            Swapped += count;
            return count;
        }

        private static bool MeshHasColors(Renderer r)
        {
            Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null;
            return mesh != null && mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color);
        }
    }

    /// <summary>로우폴리 셰이더 전역 값(바람 · 밤). 처음 재질을 만들 때 스스로 생긴다.</summary>
    public sealed class LowPolyGlobals : MonoBehaviour
    {
        private static readonly int WindId = Shader.PropertyToID("_NavalWind");
        private static readonly int NightId = Shader.PropertyToID("_NavalNight");
        private static LowPolyGlobals s_instance;

        public static void Ensure()
        {
            if (s_instance != null || !Application.isPlaying) return;
            var go = new GameObject("LowPoly globals") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            s_instance = go.AddComponent<LowPolyGlobals>();
        }

        private void Update()
        {
            var wind = Game.View.DecorFx.Wind;
            Shader.SetGlobalVector(WindId, new Vector4(wind.x, wind.z, 1f, 0f));
            Shader.SetGlobalFloat(NightId, DayNight.Darkness01);
        }

        private void OnDestroy() { if (s_instance == this) s_instance = null; }
    }
}
