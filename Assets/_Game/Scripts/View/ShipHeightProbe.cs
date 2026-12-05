using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.View
{
    /// <summary>
    /// 배 높이 지도(2026-12-05, 항해등을 실제 표면 위에 세우려고). 모델 메시는 읽기 꺼짐(isReadable 0)이라 정점을 못 읽고,
    /// 부품 경계 상자는 한 덩어리 모델에서 쓸모가 없다 → 배 렌더러를 위에서 내려다본 높이(배 자기 좌표 y)로 작은 텍스처에 한 번 그려 읽는다.
    /// 셰이더 `Hidden/Naval/HeightProbe`(Max 섞기), 재질 `Resources/LowPoly/MAT_HeightProbe`. 칸 약 8cm, 한 변 최대 256칸.
    /// 같은 프리팹의 풀 복제본은 모양이 같으므로 이름(복제 표시를 뺀)으로 결과를 둔다 — 블록 선체(기함)는 매번 새로.
    /// 꺼진 렌더러(꺼진 채 만든 호위함)는 그려지지 않는다 → 빈 지도면 null(부르는 쪽이 예전 방식으로).
    /// </summary>
    public sealed class ShipHeightProbe
    {
        public const float Empty = -500f;
        private const float CellSize = 0.08f;
        private const int MaxCells = 256;

        private static readonly int W2LId = Shader.PropertyToID("_ProbeW2L");
        private static readonly int RectId = Shader.PropertyToID("_ProbeRect");
        private static readonly Dictionary<string, ShipHeightProbe> s_cache = new();
        private static Material s_mat;

        /// <summary>검증용: 지금까지 그린 횟수.</summary>
        public static int Captures { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_cache.Clear(); s_mat = null; Captures = 0; }

        private readonly float _minX, _minZ, _cellX, _cellZ;
        private readonly int _w, _h;
        private readonly float[] _height;

        private ShipHeightProbe(float minX, float minZ, float cellX, float cellZ, int w, int h, float[] height)
        { _minX = minX; _minZ = minZ; _cellX = cellX; _cellZ = cellZ; _w = w; _h = h; _height = height; }

        /// <summary>(x, z)에서 반경 r 안 가장 높은 표면(배 y). 아무것도 없으면 Empty.</summary>
        public float At(float x, float z, float r = 0f)
        {
            int cx0 = Mathf.FloorToInt((x - r - _minX) / _cellX), cx1 = Mathf.FloorToInt((x + r - _minX) / _cellX);
            int cz0 = Mathf.FloorToInt((z - r - _minZ) / _cellZ), cz1 = Mathf.FloorToInt((z + r - _minZ) / _cellZ);
            float best = Empty;
            for (int j = Mathf.Max(0, cz0); j <= Mathf.Min(_h - 1, cz1); j++)
                for (int i = Mathf.Max(0, cx0); i <= Mathf.Min(_w - 1, cx1); i++)
                    best = Mathf.Max(best, _height[j * _w + i]);
            return best;
        }

        /// <summary>z 줄에서 x0부터 dir(±1) 쪽으로, 높이가 floorY 이상인 동안 나아간 마지막 x(지붕 가장자리).</summary>
        public float Edge(float x0, float z, float floorY, int dir)
        {
            float last = x0;
            for (float x = x0; x >= _minX && x <= _minX + _w * _cellX; x += dir * _cellX)
            {
                if (At(x, z) < floorY) break;
                last = x;
            }
            return last;
        }

        /// <summary>
        /// 범위(x0~x1, z0~z1) 안에서 minY보다 높은 칸 중 가장 높은 넓은 평면(함교 지붕) — 0.1m 칸 두 개(0.2m) 폭에 그 칸들의 20% 넘게 모인
        /// 가장 높은 높이. 레이더 · 돛대처럼 좁은 것은 거른다. level = 그 평면 꼭대기, (cx, cz) = 평면 가운데.
        /// 재질별로 합친 함교(플레이어 MOD_Bridge_*)는 부품 이름이 없어 이걸로 지붕을 읽는다.
        /// </summary>
        public bool Plateau(float x0, float x1, float z0, float z1, float minY, out float level, out float cx, out float cz)
        {
            level = Empty; cx = cz = 0f;
            const float bin = 0.1f;
            var counts = new Dictionary<int, int>();
            int total = 0;
            ForCells(x0, x1, z0, z1, (i, j, h) => { if (h < minY) return; total++; int k = Mathf.FloorToInt(h / bin); counts[k] = counts.TryGetValue(k, out var c) ? c + 1 : 1; });
            if (total == 0) return false;
            int need = Mathf.Max(4, Mathf.CeilToInt(total * 0.2f));
            int best = int.MinValue;
            foreach (var k in counts.Keys)
            {
                int n = counts[k] + (counts.TryGetValue(k - 1, out var below) ? below : 0);
                if (n >= need && k > best) best = k;
            }
            if (best == int.MinValue) return false;
            float lo = (best - 1) * bin, hi = (best + 1) * bin, top = Empty, sx = 0f, sz = 0f;
            int m = 0;
            ForCells(x0, x1, z0, z1, (i, j, h) =>
            {
                if (h < lo || h >= hi) return;
                top = Mathf.Max(top, h); sx += _minX + (i + 0.5f) * _cellX; sz += _minZ + (j + 0.5f) * _cellZ; m++;
            });
            if (m == 0) return false;
            level = top; cx = sx / m; cz = sz / m;
            return true;
        }

        /// <summary>범위 안 가장 높은 칸(돛대 · 레이더 꼭대기). 없으면 false.</summary>
        public bool Peak(float x0, float x1, float z0, float z1, out Vector3 top)
        {
            float best = Empty; Vector3 at = default;
            ForCells(x0, x1, z0, z1, (i, j, h) => { if (h > best) { best = h; at = new Vector3(_minX + (i + 0.5f) * _cellX, h, _minZ + (j + 0.5f) * _cellZ); } });
            top = at;
            return best > Empty * 0.5f;
        }

        /// <summary>
        /// 범위 안 지붕(roofY)보다 minRise 넘게 솟은 가장 높은 것(돛대 · 레이더 기둥). 꼭대기 근처(위 40%) 칸들의 가운데를 기둥 자리로 —
        /// T자 레이더 막대 끝이 아니라 기둥 축. top.y = 가장 높은 칸.
        /// </summary>
        public bool Column(float x0, float x1, float z0, float z1, float roofY, float minRise, out Vector3 top)
        {
            top = default;
            if (!Peak(x0, x1, z0, z1, out var peak) || peak.y - roofY < minRise) return false;
            float cut = roofY + (peak.y - roofY) * 0.6f, sx = 0f, sz = 0f;
            int m = 0;
            ForCells(x0, x1, z0, z1, (i, j, h) => { if (h < cut) return; sx += _minX + (i + 0.5f) * _cellX; sz += _minZ + (j + 0.5f) * _cellZ; m++; });
            top = m > 0 ? new Vector3(sx / m, peak.y, sz / m) : peak;
            return true;
        }

        /// <summary>(x, z)에서 −z(선미) 쪽으로, 높이가 aboveY보다 높은 동안 나아간 마지막 z(기둥 뒷면).</summary>
        public float BackFace(float x, float z0, float aboveY)
        {
            float last = z0;
            for (float z = z0; z >= _minZ; z -= _cellZ)
            {
                if (At(x, z) <= aboveY) break;
                last = z;
            }
            return last - _cellZ * 0.5f;
        }

        public float Cell => Mathf.Max(_cellX, _cellZ);

        private void ForCells(float x0, float x1, float z0, float z1, System.Action<int, int, float> f)
        {
            int i0 = Mathf.Max(0, Mathf.FloorToInt((x0 - _minX) / _cellX)), i1 = Mathf.Min(_w - 1, Mathf.FloorToInt((x1 - _minX) / _cellX));
            int j0 = Mathf.Max(0, Mathf.FloorToInt((z0 - _minZ) / _cellZ)), j1 = Mathf.Min(_h - 1, Mathf.FloorToInt((z1 - _minZ) / _cellZ));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    float h = _height[j * _w + i];
                    if (h > Empty * 0.5f) f(i, j, h);
                }
        }

        /// <summary>배 렌더러를 위에서 그려 높이 지도를 만든다(배 자기 좌표 min~max 범위). 실패 · 빈 지도면 null.</summary>
        public static ShipHeightProbe Capture(GameObject ship, Vector3 min, Vector3 max, bool cacheByName)
        {
            if (ship == null || !Application.isPlaying) return null;
            string key = cacheByName ? ship.name.Replace("(Clone)", "").Trim() : null;
            if (key != null && s_cache.TryGetValue(key, out var hit)) return hit;
            if (s_mat == null) s_mat = Resources.Load<Material>("LowPoly/MAT_HeightProbe");
            if (s_mat == null) return null;

            const float pad = 0.3f;
            float minX = min.x - pad, minZ = min.z - pad, sx = max.x - min.x + pad * 2f, sz = max.z - min.z + pad * 2f;
            int w = Mathf.Clamp(Mathf.CeilToInt(sx / CellSize), 16, MaxCells), h = Mathf.Clamp(Mathf.CeilToInt(sz / CellSize), 16, MaxCells);
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGBHalf);
            var cmd = new CommandBuffer { name = "Ship height probe" };
            cmd.SetRenderTarget(rt);
            cmd.ClearRenderTarget(false, true, new Color(Empty, Empty, Empty, 0f));
            cmd.SetGlobalMatrix(W2LId, ship.transform.worldToLocalMatrix);
            cmd.SetGlobalVector(RectId, new Vector4(minX, minZ, 2f / sx, 2f / sz));
            int drawn = 0;
            foreach (var r in ship.GetComponentsInChildren<Renderer>())
            {
                if (r is not MeshRenderer && r is not SkinnedMeshRenderer) continue;
                if (!r.enabled || r.name == "Night lamp" || r.name.StartsWith("Elite")) continue;   // 엘리트 표식(떠 있는 마름모)은 표면이 아니다
                int subs = r is SkinnedMeshRenderer smr ? (smr.sharedMesh != null ? smr.sharedMesh.subMeshCount : 0)
                         : r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null ? mf.sharedMesh.subMeshCount : 0;
                for (int s = 0; s < subs; s++) { cmd.DrawRenderer(r, s_mat, s, 0); drawn++; }
            }
            if (drawn == 0) { cmd.Release(); RenderTexture.ReleaseTemporary(rt); return null; }
            Graphics.ExecuteCommandBuffer(cmd);
            cmd.Release();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBAHalf, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            var px = tex.GetPixels();
            Object.Destroy(tex);
            Captures++;

            // 행 방향 확인: G = 그 칸의 z. 아래 행 z가 위 행 z보다 크면 뒤집혀 읽힌 것
            float zLow = Empty, zHigh = Empty;
            for (int i = 0; i < w; i++) { zLow = Mathf.Max(zLow, px[i].g); zHigh = Mathf.Max(zHigh, px[(h - 1) * w + i].g); }
            bool flipRows = zLow > Empty * 0.5f && zHigh > Empty * 0.5f && zLow > zHigh;
            if (zLow <= Empty * 0.5f || zHigh <= Empty * 0.5f)
            {
                // 맨 위 · 아래 행이 비었으면 비어 있지 않은 행끼리 비교
                int a = -1, b = -1;
                for (int j = 0; j < h && a < 0; j++) for (int i = 0; i < w; i++) if (px[j * w + i].r > Empty * 0.5f) { a = j; break; }
                for (int j = h - 1; j >= 0 && b < 0; j--) for (int i = 0; i < w; i++) if (px[j * w + i].r > Empty * 0.5f) { b = j; break; }
                if (a < 0) return Remember(key, null);
                float za = Empty, zb = Empty;
                for (int i = 0; i < w; i++) { za = Mathf.Max(za, px[a * w + i].g); zb = Mathf.Max(zb, px[b * w + i].g); }
                flipRows = a != b && za > zb;
            }
            var height = new float[w * h];
            for (int j = 0; j < h; j++)
            {
                int src = flipRows ? h - 1 - j : j;
                for (int i = 0; i < w; i++) height[j * w + i] = px[src * w + i].r;
            }
            return Remember(key, new ShipHeightProbe(minX, minZ, sx / w, sz / h, w, h, height));
        }

        private static ShipHeightProbe Remember(string key, ShipHeightProbe p)
        {
            if (key != null && p != null) s_cache[key] = p;
            return p;
        }
    }
}
