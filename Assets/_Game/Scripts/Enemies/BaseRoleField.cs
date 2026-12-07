using System.Collections.Generic;
using UnityEngine;
using Game.Core;
using Game.World;

namespace Game.Enemies
{
    /// <summary>
    /// 기지 역할 상징물 배치(2026-12-05, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 4-5 · 9장 M1). CoastalBatteryField와 같은 방식:
    /// 자리를 정해 두고 함선이 다가가면(160m 안) 세우고, 260m 넘게 멀어지면 치운다. 부순 자리는 그 스테이지 동안 다시 서지 않는다.
    ///   - 군도 테마가 켜진 해역의 적 기지 섬(유전 플랫폼 제외)만. 섬마다 역할 6종 중 하나(섬 자리 해시), 대형 기지(3)는 서로 다른 둘(2026-12-07 — 전에는 레이더 · 연료만).
    ///   - 자리: 남쪽 반원 물가(카메라 쪽 — 높이 예산 V2: 북쪽에 섬이 1.5h 넘게 있어야 함), 해안포대 자리에서 9m 넘게,
    ///           받침 뒤 끝이 해안에 닿게(원점 = 해안 + 바깥 4.4m). 물 위가 비어 있어야(섬 땅에 안 박힘).
    /// 해역이 바뀌면 처음부터(증원 간격 배수도 1로).
    /// </summary>
    public sealed class BaseRoleField : MonoBehaviour
    {
        public const int MaxActive = 3;
        public const float SpawnRange = 160f, DespawnRange = 260f;
        private const float HalfDepth = 4.4f, BatteryGap = 9f;

        public static bool Disabled;
        public static BaseRoleField Instance { get; private set; }

        public readonly struct Spot
        {
            public readonly long Key; public readonly IslandInfo Island; public readonly BaseRole Role; public readonly Vector3 Position; public readonly Quaternion Rotation;
            public Spot(long key, IslandInfo island, BaseRole role, Vector3 pos, Quaternion rot) { Key = key; Island = island; Role = role; Position = pos; Rotation = rot; }
        }

        private readonly Dictionary<long, BaseRoleStructure> _placed = new();
        private readonly HashSet<long> _destroyed = new();
        private readonly List<Spot> _spots = new();
        private readonly List<long> _remove = new();
        private float _timer;

        public IEnumerable<BaseRoleStructure> Placed => _placed.Values;
        public int DestroyedCount => _destroyed.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Disabled = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindFirstObjectByType<BaseRoleField>() != null) return;
            if (GameObject.Find("Ocean") == null) return;   // 전투 씬에서만
            new GameObject("Base role structures").AddComponent<BaseRoleField>();
        }

        private void Awake() { Instance = this; SeaRegion.Changed += OnSeaChanged; }
        private void OnDestroy() { SeaRegion.Changed -= OnSeaChanged; if (Instance == this) Instance = null; }
        private void OnSeaChanged(SeaKind kind) { Reset(); BaseRoleStructure.ResetStage(); }

        /// <summary>세운 상징물을 모두 치우고 격침 기록을 지운다.</summary>
        public void Reset()
        {
            foreach (var e in _placed.Values) if (e != null && e.IsAlive) e.RemoveWithoutReward();
            _placed.Clear();
            _destroyed.Clear();
        }

        private void Update()
        {
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = 0.5f;
            Prune();
            var gm = GameManager.Instance;
            var ship = gm != null ? gm.Player : null;
            if (Disabled || ship == null || gm.State != GameState.Playing || EnemySpawner.Instance == null) return;
            Vector3 me = ship.transform.position;

            _remove.Clear();
            foreach (var kv in _placed) if (Flat(kv.Value.transform.position - me) > DespawnRange) _remove.Add(kv.Key);
            foreach (var key in _remove) { _placed[key].RemoveWithoutReward(); _placed.Remove(key); }

            if (_placed.Count >= MaxActive || !ThemeOn) return;
            _spots.Clear();
            foreach (var island in Islands.All) CollectSpots(island, _spots);
            _spots.Sort((a, b) => Flat(a.Position - me).CompareTo(Flat(b.Position - me)));
            foreach (var s in _spots)
            {
                if (_placed.Count >= MaxActive) break;
                if (Flat(s.Position - me) > SpawnRange) break;
                if (_placed.ContainsKey(s.Key) || _destroyed.Contains(s.Key)) continue;
                Place(s);
            }
        }

        /// <summary>M1: 군도 테마가 켜진 곳(수로 · 내해 · 개방해역은 다음 단계).</summary>
        public static bool ThemeOn => SeaTheme.Current?.Kind == SeaKind.Archipelago && !SeaRegion.IsStrait;

        /// <summary>그 자리에 세운다(검증도 쓴다).</summary>
        public BaseRoleStructure Place(Spot s)
        {
            var e = EnemySpawner.Instance != null ? EnemySpawner.Instance.SpawnFixed(BaseRoleStructure.Definition(s.Role), s.Position, s.Rotation) as BaseRoleStructure : null;
            if (e == null) return null;
            e.Island = s.Island;
            _placed[s.Key] = e;
            PlacementRules.Record(s.Island, e.transform, BaseRoleStructure.HeightOf(s.Role));
            return e;
        }

        private void Prune()
        {
            _remove.Clear();
            foreach (var kv in _placed) if (kv.Value == null || !kv.Value.IsAlive) _remove.Add(kv.Key);
            foreach (var key in _remove) { _placed.Remove(key); _destroyed.Add(key); }
        }

        public static readonly BaseRole[] Roles = { BaseRole.Radar, BaseRole.Fuel, BaseRole.Missile, BaseRole.Heli, BaseRole.Supply, BaseRole.SubPen };

        /// <summary>그 섬의 역할 상징물 자리(결정적 — 섬 자리 해시).</summary>
        public static void CollectSpots(IslandInfo island, List<Spot> into)
        {
            if (island == null || !island.MilitaryBase || island.Platform || island.Root == null) return;
            int cx = Mathf.RoundToInt(island.Center.x), cz = Mathf.RoundToInt(island.Center.z);
            // 2026-12-07: 역할 6종(레이더 · 연료 · 미사일 · 헬기 · 보급 · 잠수함 기지) 중 섬 자리 해시로. 대형 기지는 서로 다른 둘
            int firstIdx = Mathf.Min(Roles.Length - 1, (int)(Hash01(cx, cz, 53) * Roles.Length));
            int secondIdx = (firstIdx + 1 + Mathf.Min(Roles.Length - 2, (int)(Hash01(cx, cz, 59) * (Roles.Length - 1)))) % Roles.Length;
            int count = island.BaseSize >= 3 ? 2 : 1;
            float used = float.NaN;
            for (int n = 0; n < count; n++)
            {
                var role = Roles[n == 0 ? firstIdx : secondIdx];
                // 남쪽(−Z)에서 시작해 좌우로 25°씩 번갈아 — 둘째는 첫째와 50° 넘게 떨어진 곳
                float start = -90f + ((float)Hash01(cx, cz, 71 + n) - 0.5f) * 40f;
                for (int k = 0; k < 7; k++)
                {
                    float deg = start + (k % 2 == 0 ? 1f : -1f) * ((k + 1) / 2) * 25f;
                    if (!float.IsNaN(used) && Mathf.Abs(Mathf.DeltaAngle(deg, used)) < 50f) continue;
                    var dir = new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), 0f, Mathf.Sin(deg * Mathf.Deg2Rad));
                    if (!SpotAt(island, dir, role, out var pos)) continue;
                    into.Add(new Spot(Key(cx, cz, n), island, role, pos, Quaternion.LookRotation(dir, Vector3.up)));
                    used = deg;
                    break;
                }
            }
        }

        private static bool SpotAt(IslandInfo island, Vector3 dir, BaseRole role, out Vector3 pos)
        {
            pos = default;
            float reach = island.Radius + 25f;
            var origin = new Vector3(island.Center.x, 0.5f, island.Center.z) + dir * reach;
            if (!Physics.Raycast(origin, -dir, out var hit, reach, Islands.Mask, QueryTriggerInteraction.Ignore)) return false;
            pos = new Vector3(hit.point.x, 0f, hit.point.z) + dir * HalfDepth;
            // 받침(10.4×8.4) 위가 섬 땅에 박히지 않는가(수면 위만 — 물속 비탈은 괜찮다)
            var right = Vector3.Cross(Vector3.up, dir);
            foreach (var p in new[] { pos, pos + right * 3.2f, pos - right * 3.2f })
            {
                var c = new Vector3(p.x, 2.9f, p.z);
                if (Physics.CheckCapsule(c, c + Vector3.up * 4f, 2.2f, Islands.Mask, QueryTriggerInteraction.Ignore)) return false;
            }
            if (island.BatterySpots != null)
                foreach (var b in island.BatterySpots) if (Flat(b - pos) < BatteryGap) return false;
            return PlacementRules.Allowed(pos, BaseRoleStructure.HeightOf(role), island);
        }

        private static long Key(int a, int b, int n) => ((long)(3 + n) << 60) ^ ((long)(a & 0x3FFFFFFF) << 30) ^ (b & 0x3FFFFFFF);

        private static double Hash01(int x, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(z * 19349663) ^ (uint)(salt * 83492791);
                h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
                return (h & 0xFFFFFF) / (double)0x1000000;
            }
        }

        private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;
    }
}
