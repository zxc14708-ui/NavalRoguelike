using System.Collections.Generic;
using UnityEngine;
using Game.Combat;
using Game.World;

namespace Game.View
{
    /// <summary>
    /// 가림 투명화(2026-12-05, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 3장 V3).
    /// 카메라와 중요한 것(내 함선 · 추적 중인 적 · 탐지된 적 수상함 · 아군 · 가장 가까운 적 미사일) 사이에 있는 로우폴리 장식을
    /// 디더로 비춰 보이게 한다. 셰이더(Naval/LowPoly)가 `_NavalReveal[8]`(xyz = 위치, w = 반경)을 읽어
    /// 그 대상 쪽 카메라 광선 앞에 있는 조각만 체커 무늬로 뺀다. 바위 · 절벽 · 지형은 빼지 않는다(엄폐가 읽혀야 한다).
    /// 반경 = 대상 크기(렌더러 경계 반지름) + 2m. 매 프레임 다시 고른다(목록이 짧다).
    /// </summary>
    public sealed class OcclusionReveal : MonoBehaviour
    {
        public const int Max = 8;
        private const float Pad = 2f, EnemyRange = 110f, MissileRange = 80f;

        private static readonly int RevealId = Shader.PropertyToID("_NavalReveal");
        private static readonly int CountId = Shader.PropertyToID("_NavalRevealCount");

        public static OcclusionReveal Instance { get; private set; }
        /// <summary>검증용: 이번 프레임 대상 수 · 대상.</summary>
        public static int Count { get; private set; }
        public static IReadOnlyList<Vector4> Targets => s_targets;
        /// <summary>검증용: 켜면 아무것도 비추지 않는다.</summary>
        public static bool Disabled;

        private static readonly Vector4[] s_targets = new Vector4[Max];
        private static readonly Dictionary<Transform, float> s_size = new();
        private readonly List<(float d, ITargetable t)> _near = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("Occlusion reveal");
            DontDestroyOnLoad(go);
            go.AddComponent<OcclusionReveal>();
        }

        private void Awake() { Instance = this; Push(0); }
        private void OnDestroy() { if (Instance == this) { Instance = null; Shader.SetGlobalFloat(CountId, 0f); } }

        private void LateUpdate()
        {
            if (Disabled || SeaTheme.Current == null) { Push(0); return; }
            if (s_size.Count > 256) s_size.Clear();

            int n = 0;
            var gm = Game.Core.GameManager.Instance;
            var player = gm != null ? gm.Player : null;
            Vector3 origin = player != null ? player.transform.position : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            if (player != null) Add(ref n, player.transform);

            var tracked = EnemyTracker.TrackedTransform;
            if (tracked != null) Add(ref n, tracked);

            // 탐지 목록(기함 TargetingSystem) — 미탐지 적은 비추지 않는다(섬 뒤 기습이 남게)
            var targeting = Targeting(player);
            // 날아오는 미사일 중 가장 급한(가까운) 것 1
            ITargetable missile = Nearest(targeting != null ? targeting.IncomingMissiles : TargetRegistry.HostileTo(CombatFaction.Player, TargetKind.Missile), origin, MissileRange);
            if (missile != null) Add(ref n, missile.Transform, 1.5f);

            // 탐지된 적 수상함 · 아군 수상함 가까운 순(남은 칸)
            _near.Clear();
            if (targeting != null) Collect(targeting.DetectedSurface, origin, EnemyRange);
            Collect(TargetRegistry.Of(CombatFaction.Player, TargetKind.Surface), origin, EnemyRange * 0.6f);
            _near.Sort((a, b) => a.d.CompareTo(b.d));
            for (int i = 0; i < _near.Count && n < Max; i++) Add(ref n, _near[i].t.Transform);

            Push(n);
        }

        private Game.Ship.ShipController _targetingOwner;
        private TargetingSystem _targeting;

        private TargetingSystem Targeting(Game.Ship.ShipController player)
        {
            if (player == null) return null;
            if (player != _targetingOwner || _targeting == null)
            {
                _targetingOwner = player;
                _targeting = player.GetComponentInChildren<TargetingSystem>();
            }
            return _targeting;
        }

        private void Collect(IReadOnlyList<ITargetable> list, Vector3 origin, float range)
        {
            float r2 = range * range;
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i];
                if (t == null || !t.IsAlive || t.Transform == null) continue;
                float d = (t.Transform.position - origin).sqrMagnitude;
                if (d <= r2) _near.Add((d, t));
            }
        }

        private static ITargetable Nearest(IReadOnlyList<ITargetable> list, Vector3 origin, float range)
        {
            ITargetable best = null;
            float bd = range * range;
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i];
                if (t == null || !t.IsAlive || t.Transform == null) continue;
                float d = (t.Transform.position - origin).sqrMagnitude;
                if (d < bd) { bd = d; best = t; }
            }
            return best;
        }

        private static void Add(ref int n, Transform t, float size = -1f)
        {
            if (t == null || n >= Max) return;
            for (int i = 0; i < n; i++)
                if (s_owner[i] == t) return;   // 같은 대상 두 번(추적 적 = 가까운 적) 빼기
            if (size < 0f) size = SizeOf(t);
            var p = t.position;
            s_owner[n] = t;
            s_targets[n++] = new Vector4(p.x, p.y + 1f, p.z, size + Pad);
        }

        private static readonly Transform[] s_owner = new Transform[Max];

        /// <summary>렌더러 경계의 가로 반지름(처음 한 번 재서 둔다).</summary>
        public static float SizeOf(Transform t)
        {
            if (s_size.TryGetValue(t, out var s)) return s;
            var b = new Bounds(t.position, Vector3.zero);
            bool any = false;
            foreach (var r in t.GetComponentsInChildren<Renderer>())
            {
                if (r is not MeshRenderer && r is not SkinnedMeshRenderer) continue;
                if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
            }
            s = any ? Mathf.Clamp(Mathf.Max(b.extents.x, b.extents.z), 2f, 40f) : 4f;
            s_size[t] = s;
            return s;
        }

        private static void Push(int n)
        {
            Count = n;
            for (int i = n; i < Max; i++) { s_targets[i] = Vector4.zero; s_owner[i] = null; }
            Shader.SetGlobalVectorArray(RevealId, s_targets);
            Shader.SetGlobalFloat(CountId, n);
        }
    }
}
