using UnityEngine;
using UnityEngine.Rendering.Universal;
using Game.World;

namespace Game.View
{
    /// <summary>
    /// 수중 투영(2026-12-05, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 4-1). 바다(Naval/Ocean)는 불투명(ZWrite)이라
    /// 물속 장식(산호 · 모래 물결 — ThemeDressing.SeabedLayer)은 그대로 두면 보이지 않는다.
    /// 함선 둘레 256m를 위에서 직교 카메라로 물속 층만 찍어(1024², 바탕 투명) 전역으로 넘기면, 바다 셰이더가 물빛에 흐리게 섞는다.
    /// 함선이 무늬 가운데에서 32m 넘게 벗어나거나 섬 수가 바뀌면 다시 찍는다(꺼 둔 카메라를 Render()로 한 번 — 매 프레임 그리지 않음).
    /// 주 카메라는 물속 층을 그리지 않는다(어차피 바다에 가려진다).
    /// 테마가 꺼진 해역이면 섞지 않는다(_NavalSeabedOn = 0).
    /// </summary>
    public sealed class SeabedProjection : MonoBehaviour
    {
        public const float Size = 256f;
        private const int Resolution = 1024;
        private const float Recenter = 32f, Snap = 4f;

        private static readonly int TexId = Shader.PropertyToID("_NavalSeabedTex");
        private static readonly int RectId = Shader.PropertyToID("_NavalSeabedRect");
        private static readonly int OnId = Shader.PropertyToID("_NavalSeabedOn");

        public static SeabedProjection Instance { get; private set; }
        /// <summary>검증용: 찍은 횟수 · 마지막 무늬 가운데.</summary>
        public int Bakes { get; private set; }
        public Vector2 Center => _center;
        public RenderTexture Texture => _rt;

        private Camera _cam;
        private RenderTexture _rt;
        private Vector2 _center = new(float.MaxValue, float.MaxValue);
        private int _islandCount = -1;
        private float _recheck;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("Seabed projection");
            DontDestroyOnLoad(go);
            go.AddComponent<SeabedProjection>();
        }

        private void Awake()
        {
            Instance = this;
            _rt = new RenderTexture(Resolution, Resolution, 16, RenderTextureFormat.ARGB32) { name = "Seabed projection", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _cam = gameObject.AddComponent<Camera>();
            _cam.orthographic = true;
            _cam.orthographicSize = Size * 0.5f;
            _cam.nearClipPlane = 0.3f;
            _cam.farClipPlane = 60f;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _cam.cullingMask = 1 << ThemeDressing.SeabedLayer;
            _cam.targetTexture = _rt;
            _cam.allowHDR = false;
            _cam.allowMSAA = false;
            _cam.depth = -50;
            _cam.enabled = false;
            var data = gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            transform.rotation = Quaternion.Euler(90f, 0f, 0f);   // 아래를 본다(화면 위 = +Z, 오른쪽 = +X)
            Shader.SetGlobalTexture(TexId, _rt);
            Shader.SetGlobalFloat(OnId, 0f);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Shader.SetGlobalFloat(OnId, 0f);
            if (_rt != null) _rt.Release();
        }

        private void LateUpdate()
        {
            var main = Camera.main;
            if (main != null && main != _cam) main.cullingMask &= ~(1 << ThemeDressing.SeabedLayer);

            bool on = SeaTheme.Current != null && !ThemeDressing.Disabled;
            Shader.SetGlobalFloat(OnId, on && Bakes > 0 ? 1f : 0f);
            if (!on) return;

            var focus = Focus();
            _recheck -= Time.unscaledDeltaTime;
            bool far = Vector2.Distance(focus, _center) > Recenter;
            bool changed = false;
            if (_recheck <= 0f)
            {
                _recheck = 0.5f;
                changed = Islands.All.Count != _islandCount;
            }
            if (far || changed) Bake(focus);
        }

        /// <summary>지금 자리에서 다시 찍는다(바로 그린다).</summary>
        public void Bake(Vector2 focus)
        {
            _center = new Vector2(Mathf.Round(focus.x / Snap) * Snap, Mathf.Round(focus.y / Snap) * Snap);
            _islandCount = Islands.All.Count;
            transform.position = new Vector3(_center.x, 20f, _center.y);
            Shader.SetGlobalVector(RectId, new Vector4(_center.x - Size * 0.5f, _center.y - Size * 0.5f, 1f / Size, 1f / Size));
            _cam.Render();   // 꺼 둔 카메라를 그 자리에서 한 번 그린다(사전 미리보기 · 군항 화면과 같은 방식)
            Bakes++;
        }

        private static Vector2 Focus()
        {
            var player = Game.Core.GameManager.Instance != null ? Game.Core.GameManager.Instance.Player : null;
            Vector3 p = player != null ? player.transform.position : Camera.main != null ? Camera.main.transform.position : Vector3.zero;
            return new Vector2(p.x, p.z);
        }
    }
}
