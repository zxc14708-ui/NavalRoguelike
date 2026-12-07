using System.Collections.Generic;
using UnityEngine;
using Game.Combat;
using Game.Core;

namespace Game.View
{
    /// <summary>
    /// 함교 저격 미사일 표식(2026-11-21): 미사일이 노리는 기함 블록 위에 붉은 조준 표식을 띄운다.
    /// 미사일이 떨어지거나 · 기만체로 돌거나 · 칸을 잃으면 사라진다. 다가올수록(남은 거리) 표식이 좁아지고 빠르게 맥박친다.
    /// 2026-12-07 다듬기:
    ///   - 함선 구조물에 가려 고리가 끊겨 보였다 → 표식 전용 셰이더(Naval/MarkerOverlay)로 가려진 부분도 옅게 그린다.
    ///   - 바깥 고리 = 천천히 도는 꺾쇠 4개(조준 중이라는 뜻), 안쪽 고리 = 가는 실선 + 가운데 점.
    ///   - 배를 가로지르던 긴 십자선 → 바깥 고리 밖의 짧은 방향 표시(미사일 쪽, 끝으로 갈수록 옅게).
    ///   - 깜박임: 거의 꺼졌다 켜지던 빠른 점멸(최대 16Hz) → 밝기 65~100% 맥박(2.5 → 7Hz). 번쩍임 줄이기 설정이면 맥박 없음.
    /// </summary>
    public sealed class SeekerMarker : MonoBehaviour
    {
        public static readonly Color MarkColor = new(1f, 0.18f, 0.12f);
        private const int Brackets = 4, BracketPoints = 10, InnerPoints = 32, DotPoints = 12;
        private const float BracketSpan = 0.62f;   // 꺾쇠 하나가 차지하는 비율(나머지는 틈)
        private static Material s_mat;
        private static readonly List<SeekerMarker> s_active = new();
        /// <summary>검증용: 지금 떠 있는 표식 수.</summary>
        public static int ActiveCount => s_active.Count;

        private Missile _missile;
        private readonly LineRenderer[] _brackets = new LineRenderer[Brackets];
        private LineRenderer _inner, _dot, _cross;
        private float _startDist = -1f;

        public static void Show(Missile missile)
        {
            if (missile == null) return;
            foreach (var m in s_active) if (m._missile == missile) return;
            var go = new GameObject("Seeker marker");
            var mk = go.AddComponent<SeekerMarker>();
            mk._missile = missile;
            for (int i = 0; i < Brackets; i++) mk._brackets[i] = mk.Line("Bracket " + i, BracketPoints, false);
            mk._inner = mk.Line("Inner", InnerPoints, true);
            mk._dot = mk.Line("Dot", DotPoints, true);
            mk._cross = mk.Line("Heading", 2, false);
            s_active.Add(mk);
        }

        private static Material Mat()
        {
            if (s_mat != null) return s_mat;
            s_mat = Resources.Load<Material>("Markers/MAT_MarkerOverlay");
            if (s_mat == null) s_mat = new Material(Shader.Find("Sprites/Default")) { name = "Seeker marker (Runtime)" };
            return s_mat;
        }

        private LineRenderer Line(string name, int count, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = Mat();
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.alignment = LineAlignment.TransformZ;
            lr.positionCount = count;
            lr.numCapVertices = loop ? 0 : 3;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private void OnDestroy() => s_active.Remove(this);

        private void LateUpdate()
        {
            if (_missile == null || !_missile.isActiveAndEnabled || !_missile.IsCommandSeeker ||
                !_missile.TryGetAimCell(out var grid, out var cell) || grid == null)
            {
                Destroy(gameObject);
                return;
            }
            Vector3 c = grid.CoordToWorld(cell) + Vector3.up * 0.35f;
            float dist = Vector3.Distance(_missile.transform.position, c);
            if (_startDist < 0f) _startDist = Mathf.Max(10f, dist);
            float close = 1f - Mathf.Clamp01(dist / _startDist);      // 0 = 막 쏨, 1 = 도달
            float rate = Mathf.Lerp(2.5f, 7f, close);
            float pulse = DisplaySettings.ReduceFlashes ? 0.9f : 0.65f + 0.35f * (0.5f + 0.5f * Mathf.Sin(Time.time * rate * Mathf.PI * 2f));
            float r = Mathf.Lerp(2.6f, 1.1f, close) * Mathf.Max(0.6f, grid.CellSize);
            var col = new Color(MarkColor.r, MarkColor.g, MarkColor.b, pulse);

            // 바깥 꺾쇠: 천천히 돌고, 다가올수록 빨리
            float spin = Time.time * Mathf.Lerp(0.6f, 2.2f, close);
            float span = Mathf.PI * 2f / Brackets;
            for (int i = 0; i < Brackets; i++)
                Arc(_brackets[i], c, r, spin + i * span, span * BracketSpan, 0.22f, col);
            Arc(_inner, c, r * 0.42f, 0f, Mathf.PI * 2f, 0.08f, col);
            Arc(_dot, c, r * 0.08f, 0f, Mathf.PI * 2f, r * 0.12f, col);

            // 방향 표시: 미사일이 오는 쪽, 바깥 고리 밖으로 짧게 — 끝으로 갈수록 옅게
            Vector3 toward = _missile.transform.position - c; toward.y = 0f;
            toward = toward.sqrMagnitude > 0.01f ? toward.normalized : Vector3.forward;
            _cross.startWidth = 0.2f;
            _cross.endWidth = 0.05f;
            _cross.startColor = col;
            _cross.endColor = new Color(col.r, col.g, col.b, 0f);
            _cross.SetPosition(0, c + toward * r * 1.12f);
            _cross.SetPosition(1, c + toward * r * 1.75f);
        }

        /// <summary>c 둘레 반지름 r, start(라디안)부터 sweep만큼 호. 고리면(loop) 끝점을 겹치지 않게 나눈다.</summary>
        private static void Arc(LineRenderer lr, Vector3 c, float r, float start, float sweep, float width, Color col)
        {
            lr.startColor = lr.endColor = col;
            lr.startWidth = lr.endWidth = width;
            int n = lr.positionCount;
            float div = lr.loop ? n : Mathf.Max(1, n - 1);
            for (int i = 0; i < n; i++)
            {
                float a = start + i / div * sweep;
                lr.SetPosition(i, new Vector3(c.x + Mathf.Cos(a) * r, c.y, c.z + Mathf.Sin(a) * r));
            }
        }
    }
}
