using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// 물에 뜬 장식의 출렁임(2026-12-07 — 표류물 · 기상 부표 · 모래톱 부표 · 오일 펜스). 판정 없는 장식에만 붙인다.
    /// 함선에서 170m 밖이면 멈춘다(LOWPOLY 계획 4-4).
    /// </summary>
    public sealed class FloatBob : MonoBehaviour
    {
        private const float StopDistance = 170f;
        private Vector3 _rest;
        private Quaternion _restRot;
        private float _phase, _amp = 0.1f, _tilt = 4f;

        public static FloatBob Add(GameObject go, float amplitude = 0.1f, float tiltDegrees = 4f)
        {
            if (go == null) return null;
            var b = go.AddComponent<FloatBob>();
            b._amp = amplitude;
            b._tilt = tiltDegrees;
            return b;
        }

        private void Start()
        {
            _rest = transform.localPosition;
            _restRot = transform.localRotation;
            var p = transform.position;
            _phase = Mathf.Repeat(p.x * 0.13f + p.z * 0.29f, Mathf.PI * 2f);
        }

        private void LateUpdate()
        {
            var gm = Game.Core.GameManager.Instance;
            if (gm != null && gm.Player != null && (gm.Player.transform.position - transform.position).sqrMagnitude > StopDistance * StopDistance) return;
            float s = Time.time * 1.2f + _phase;
            var up = transform.parent != null ? transform.parent.InverseTransformVector(Vector3.up) : Vector3.up;
            transform.localPosition = _rest + up * (Mathf.Sin(s) * _amp);
            transform.localRotation = Quaternion.Euler(Mathf.Sin(s * 0.8f) * _tilt, 0f, Mathf.Cos(s * 0.7f) * _tilt) * _restRot;
        }
    }
}
