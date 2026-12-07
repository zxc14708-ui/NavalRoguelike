using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Game.Combat;
using Game.World;

namespace Game.View
{
    /// <summary>
    /// 가려진 유닛 실루엣(2026-12-05, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 3장 V4).
    /// 섬 · 로우폴리 장식에 가려진 기함(흰색) · 아군 수상함(청록) · <b>탐지된</b> 적 수상함(붉은색)을 단색으로 그린다.
    /// 미탐지 적은 그리지 않는다 → 군도의 "섬 뒤 기습"이 남는다.
    /// 렌더러 자산(PC_Renderer · Mobile_Renderer)을 고치지 않고, 주 카메라를 그리기 직전에 코드로 패스를 넣는다(불투명 다음).
    /// 셰이더 `Naval/Silhouette`: 보이는 조각 표시(64) → 깊이 뒤 + 맨 앞이 로우폴리 환경(128, 바다가 앞이면 지워짐)인 곳만 칠한다.
    /// 레이어를 바꾸지 않으므로 판정 · 조준에 영향이 없다.
    /// </summary>
    public sealed class UnitSilhouette : MonoBehaviour
    {
        public static readonly Color Flagship = new(1f, 1f, 1f, 0.6f);
        public static readonly Color Ally = new(0.30f, 0.88f, 0.82f, 0.6f);
        public static readonly Color Enemy = new(0.84f, 0.20f, 0.14f, 0.65f);
        private const float Range = 140f, Recache = 1.5f;

        public static UnitSilhouette Instance { get; private set; }
        /// <summary>검증용: 이번 프레임 실루엣 대상 수(기함 · 아군 · 적) · 그린 렌더러 수.</summary>
        public static int Units { get; private set; }
        public static int EnemyUnits { get; private set; }
        public static int Renderers => s_items.Count;
        /// <summary>검증용: 실루엣으로 그리는 유닛(이번 프레임).</summary>
        public static readonly HashSet<Transform> Drawn = new();
        /// <summary>검증용: 켜면 그리지 않는다.</summary>
        public static bool Disabled;

        private static readonly List<(Renderer r, int group, int subs)> s_items = new(256);
        private static readonly Dictionary<Transform, (float at, (Renderer r, int subs)[] list)> s_cache = new();
        private static Material[] s_mats;
        private SilhouettePass _pass;
        private Game.Ship.ShipController _owner;
        private TargetingSystem _targeting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("Unit silhouette");
            DontDestroyOnLoad(go);
            go.AddComponent<UnitSilhouette>();
        }

        private void Awake()
        {
            Instance = this;
            _pass = new SilhouettePass { renderPassEvent = RenderPassEvent.AfterRenderingOpaques };
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
        }

        private void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            if (Instance == this) Instance = null;
        }

        private static Material[] Mats()
        {
            if (s_mats != null && s_mats[0] != null) return s_mats;
            var src = Resources.Load<Material>("LowPoly/MAT_Silhouette");
            if (src == null) return null;
            s_mats = new Material[3];
            Color[] colors = { Flagship, Ally, Enemy };
            for (int i = 0; i < 3; i++) { s_mats[i] = new Material(src) { name = "Silhouette " + i }; s_mats[i].SetColor("_SilColor", colors[i]); }
            return s_mats;
        }

        private void LateUpdate()
        {
            s_items.Clear();
            Drawn.Clear();
            Units = EnemyUnits = 0;
            if (Disabled || SeaTheme.Current == null) return;
            var gm = Game.Core.GameManager.Instance;
            var player = gm != null ? gm.Player : null;
            if (player == null || !player.isActiveAndEnabled) return;
            if (s_cache.Count > 128) s_cache.Clear();
            Vector3 origin = player.transform.position;
            float r2 = Range * Range;

            AddUnit(player.transform, 0);
            var allies = TargetRegistry.Of(CombatFaction.Player, TargetKind.Surface);
            for (int i = 0; i < allies.Count; i++)
            {
                var t = allies[i];
                if (t == null || !t.IsAlive || t.Transform == null || t.Transform == player.transform) continue;
                if ((t.Transform.position - origin).sqrMagnitude > r2) continue;
                AddUnit(t.Transform, 1);
            }
            if (player != _owner || _targeting == null) { _owner = player; _targeting = player.GetComponentInChildren<TargetingSystem>(); }
            if (_targeting != null)
            {
                var detected = _targeting.DetectedSurface;
                for (int i = 0; i < detected.Count; i++)
                {
                    var t = detected[i];
                    if (t == null || !t.IsAlive || t.Transform == null) continue;
                    if (t is ILowObservable low && low.Stealthy) continue;
                    if ((t.Transform.position - origin).sqrMagnitude > r2) continue;
                    if (AddUnit(t.Transform, 2)) EnemyUnits++;
                }
            }
        }

        private static bool AddUnit(Transform t, int group)
        {
            if (!Drawn.Add(t)) return false;
            float now = Time.unscaledTime;
            if (!s_cache.TryGetValue(t, out var c) || now - c.at > Recache)
            {
                var found = new List<(Renderer, int)>();
                foreach (var r in t.GetComponentsInChildren<Renderer>())
                    if ((r is MeshRenderer || r is SkinnedMeshRenderer) && r.GetComponentInParent<RegionLivery>() == null)   // 해역 깃발 · 문장은 실루엣에서 뺀다
                        found.Add((r, r.sharedMaterials.Length));
                c = (now, found.ToArray());
                s_cache[t] = c;
            }
            foreach (var (r, subs) in c.list) if (r != null) s_items.Add((r, group, subs));
            Units++;
            return true;
        }

        private void OnBeginCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (Disabled || s_items.Count == 0 || cam != Camera.main) return;   // 캡처(주 카메라를 텍스처로)에도 그린다
            var mats = Mats();
            if (mats == null) return;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data == null || data.scriptableRenderer == null) return;
            _pass.Items = s_items;
            _pass.Materials = mats;
            data.scriptableRenderer.EnqueuePass(_pass);
        }

        private sealed class SilhouettePass : ScriptableRenderPass
        {
            public List<(Renderer r, int group, int subs)> Items;
            public Material[] Materials;

            private sealed class PassData
            {
                public readonly List<(Renderer r, int group, int subs)> Items = new(256);
                public Material[] Materials;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (Items == null || Items.Count == 0 || Materials == null) return;
                var res = frameData.Get<UniversalResourceData>();
                using var builder = renderGraph.AddRasterRenderPass<PassData>("Naval unit silhouette", out var data);
                data.Items.Clear();
                data.Items.AddRange(Items);
                data.Materials = Materials;
                builder.SetRenderAttachment(res.activeColorTexture, 0, AccessFlags.ReadWrite);
                builder.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.ReadWrite);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc((PassData d, RasterGraphContext ctx) =>
                {
                    // 0) 모든 유닛의 보이는 조각 표시 → 1) 가려진 조각 칠하기
                    for (int pass = 0; pass < 2; pass++)
                        foreach (var (r, group, subs) in d.Items)
                        {
                            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                            for (int s = 0; s < subs; s++) ctx.cmd.DrawRenderer(r, d.Materials[group], s, pass);
                        }
                });
            }
        }
    }
}
