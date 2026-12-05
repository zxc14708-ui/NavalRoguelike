using System.Collections.Generic;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// 배치 높이 예산(2026-12-05, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 3장 V2).
    /// 카메라가 늘 북쪽(+Z)을 보며 52° 내려다보므로 높이 h인 물체는 그 북쪽 수면을 가린다(화면 위쪽 끝에서 최대 1.77h).
    /// 규칙: L2 · L3(2.5m 넘는 것)는 "그 자리에서 북쪽(+Z)으로 섬을 벗어나는 곳까지 거리 d ≥ 1.5h"인 곳에만.
    /// 섬 밖(물 위)에 놓는 높은 물체는 북쪽에 그 섬이 있어야(남쪽 해안) 된다 — 북쪽이 바로 물이면 d = 0.
    /// 배치 코드가 어긴 자리를 버리고 다른 자리를 찾는다. 놓은 L2 · L3는 기록해 검사가 다시 잰다.
    /// </summary>
    public static class PlacementRules
    {
        public const float L1Max = 2.5f, NorthFactor = 1.5f;

        public readonly struct Placed
        {
            public readonly IslandInfo Island;
            public readonly Transform Object;
            public readonly float Height;
            public Placed(IslandInfo island, Transform obj, float height) { Island = island; Object = obj; Height = height; }
        }

        private static readonly List<Placed> s_placed = new();
        /// <summary>검증용: 규칙을 거쳐 놓은 L2 · L3(치운 섬의 것은 Object가 null).</summary>
        public static IReadOnlyList<Placed> All => s_placed;
        /// <summary>검증용: 규칙 때문에 버린 자리 수.</summary>
        public static int Rejected { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_placed.Clear(); Rejected = 0; }

        /// <summary>그 자리(월드)에 높이 height인 물체를 놓아도 되는가.</summary>
        public static bool Allowed(Vector3 world, float height, IslandInfo island)
        {
            if (height <= L1Max) return true;
            bool ok = island != null && NorthClearance(world, island) >= NorthFactor * height;
            if (!ok) Rejected++;
            return ok;
        }

        public static void Record(IslandInfo island, Transform obj, float height)
        {
            if (height <= L1Max || obj == null) return;
            if (s_placed.Count > 512) s_placed.RemoveAll(p => p.Object == null);
            s_placed.Add(new Placed(island, obj, height));
        }

        /// <summary>그 자리에서 +Z로 섬 수면 윤곽을 마지막으로 벗어나는 곳까지 거리(윤곽과 만나지 않으면 0).</summary>
        public static float NorthClearance(Vector3 world, IslandInfo island)
        {
            var rim = island?.Rim;
            if (rim == null || rim.Length < 3) return island != null ? Mathf.Max(0f, island.Center.z + island.Radius - world.z) : 0f;
            float best = 0f;
            float px = world.x, pz = world.z;
            for (int i = 0; i < rim.Length; i++)
            {
                var a = rim[i];
                var b = rim[(i + 1) % rim.Length];
                if ((a.x > px) == (b.x > px)) continue;            // 세로선 x = px와 만나지 않음
                float t = (px - a.x) / (b.x - a.x);
                float z = Mathf.Lerp(a.y, b.y, t);
                if (z > pz) best = Mathf.Max(best, z - pz);
            }
            return best;
        }
    }
}
