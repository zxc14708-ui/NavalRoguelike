using System.Collections.Generic;
using UnityEngine;

namespace Game.Modules
{
    /// <summary>
    /// Lv3 특화 갈래 외형(2026-12-03). Codex 정식 모델 `ArtSource/BlockSpec_v1` → `Resources/Modules/Specs/MOD_*_S_*.prefab`
    /// (만드는 곳 `Editor/NavalBlockSpecArtBuilder` — 임포트 축 · 재질 팔레트를 원본 강화 모델과 같게).
    ///   - 포탑 무장(기관포 · 76mm · 40mm): Lv3 외형 안의 강화 모델(TurretPivot의 부모) 자리에 같은 자세로 특화 모델을 놓고 원래 모델을 끈 뒤
    ///     조준 피벗 · 포구를 새 모델로 다시 연결(ModuleRuntime.BindUpgradeVisual). 근접 방어 = 총열 묶음(BarrelSpin)이 사격 중 회전,
    ///     대공 탄막 = 레이더 접시(RadarPivot)가 늘 회전.
    ///   - VLS: 원래 모델은 덮개 · 경고 띠 연출(VlsModule)이 움직이므로 그대로 두고 그림만 끈다. 특화 모델을 같은 자세로 놓고
    ///     같은 이름 부품(VLSHatch_NN · HatchWarning_NN)을 원래 부품 아래로 옮겨 열림 연출을 따르게 한다. 경첩(VLSHinge*)은 원래 것.
    /// 만든 것은 이름이 SpecPart_로 시작하고, 갈래가 없으면 모두 치우고 원래 모델을 다시 켠다.
    /// </summary>
    public static class ModuleSpecVisual
    {
        private const string PartPrefix = "SpecPart_";
        private const string ResourceDir = "Modules/Specs/";
        private static readonly Dictionary<ModuleSpec, GameObject> s_prefabs = new();
        private static readonly HashSet<ModuleSpec> s_warned = new();

        /// <summary>갈래 → 모델 이름(Resources/Modules/Specs).</summary>
        public static string ModelName(ModuleSpec spec) => spec switch
        {
            ModuleSpec.AutocannonAP => "MOD_Autocannon_S_AP",
            ModuleSpec.AutocannonPD => "MOD_Autocannon_S_PD",
            ModuleSpec.Gun76Rapid => "MOD_Gun76_S_Rapid",
            ModuleSpec.Gun76Precision => "MOD_Gun76_S_Precision",
            ModuleSpec.NobongAA => "MOD_Nobong_S_AA",
            ModuleSpec.NobongHE => "MOD_Nobong_S_HE",
            ModuleSpec.VlsHeavy => "MOD_Vls_S_Heavy",
            ModuleSpec.VlsCluster => "MOD_Vls_S_Cluster",
            _ => null,
        };

        public static GameObject Prefab(ModuleSpec spec)
        {
            if (s_prefabs.TryGetValue(spec, out var p) && p != null) return p;
            string name = ModelName(spec);
            p = name != null ? Resources.Load<GameObject>(ResourceDir + name) : null;
            if (p != null) s_prefabs[spec] = p;
            else if (name != null && s_warned.Add(spec)) Debug.LogWarning($"[Spec] 특화 모델 {ResourceDir}{name} 없음 — Lv3 외형 그대로");
            return p;
        }

        public static void Apply(ModuleRuntime runtime, ModuleSpec spec)
        {
            if (runtime == null) return;
            bool hadModel = Clear(runtime.transform);
            var info = ModuleSpecs.Get(spec);
            var visuals = runtime.GetComponent<ModuleUpgradeVisuals>();
            if (info == null)
            {
                if (hadModel && visuals != null && visuals.ActiveVisual != null) runtime.BindUpgradeVisual(visuals.ActiveVisual);
                return;
            }
            var prefab = Prefab(spec);
            if (prefab == null) return;

            if (info.Weapon == ModuleType.Vls) ApplyVls(runtime, prefab);
            else ApplyTurret(runtime, visuals, prefab, spec);
        }

        /// <summary>
        /// 사전 미리보기용: 스크립트가 돌지 않는 복제본(비활성 부모 아래)의 외형 단계 root에 특화 모델을 얹는다.
        /// 조준 연결 · 회전 연출 없이 그림만 — 원래 모델은 끄고(포탑) 또는 렌더러만 끈다(VLS).
        /// </summary>
        public static bool ApplyPreview(Transform root, ModuleSpec spec)
        {
            var info = ModuleSpecs.Get(spec);
            var prefab = info != null ? Prefab(spec) : null;
            if (root == null || prefab == null) return false;
            if (info.Weapon == ModuleType.Vls)
            {
                var hatch = Find(root, "VLSHatch_01");
                var original = hatch != null ? hatch.parent : null;
                if (original == null) return false;
                var model = Place(prefab, original, ModuleSpec.None);
                foreach (var r in original.GetComponentsInChildren<Renderer>(true))
                    if (!r.name.StartsWith("VLSHinge") && !r.name.StartsWith(PartPrefix)) r.enabled = false;
                var moving = new List<Transform>();
                foreach (Transform c in model) if (c.name.StartsWith("VLSHatch_") || c.name.StartsWith("HatchWarning_")) moving.Add(c);
                foreach (var c in moving)
                {
                    var target = Find(original, c.name);
                    if (target == null) continue;
                    c.SetParent(target, true);
                    c.name = PartPrefix + c.name;
                }
                return true;
            }
            var pivot = Find(root, "TurretPivot");
            var turret = pivot != null ? pivot.parent : null;
            if (turret == null || turret == root) return false;
            Place(prefab, turret, spec);
            turret.gameObject.SetActive(false);
            return true;
        }

        // ------------------------------------------------------------ 포탑 무장

        private static void ApplyTurret(ModuleRuntime runtime, ModuleUpgradeVisuals visuals, GameObject prefab, ModuleSpec spec)
        {
            Transform root = visuals != null && visuals.ActiveVisual != null ? visuals.ActiveVisual : runtime.transform;
            var pivot = FindActive(root, "TurretPivot");
            var original = pivot != null ? pivot.parent : null;
            if (original == null || original == root) { Debug.LogWarning($"[Spec] {runtime.name}: Lv3 외형에서 강화 모델(TurretPivot)을 찾지 못함", runtime); return; }

            var model = Place(prefab, original, spec);
            original.gameObject.SetActive(false);
            Hidden(runtime).Objects.Add(original.gameObject);
            runtime.BindUpgradeVisual(model);

            var spin = Find(model, "BarrelSpin");
            if (spin != null)
            {
                var s = spin.gameObject.AddComponent<SpecSpinner>();
                s.Mode = SpecSpinner.AxisMode.TowardMuzzle;
                s.Muzzle = Find(model, "Muzzle");
                s.DegreesPerSecond = 1440f;
                s.Engaged = runtime as IEngagementSource;
            }
            var radar = Find(model, "RadarPivot");
            if (radar != null)
            {
                var s = radar.gameObject.AddComponent<SpecSpinner>();
                s.Mode = SpecSpinner.AxisMode.ModuleUp;
                s.Module = runtime.transform;
                s.DegreesPerSecond = 120f;
            }
        }

        // ------------------------------------------------------------ VLS

        private static void ApplyVls(ModuleRuntime runtime, GameObject prefab)
        {
            var hatch = FindActive(runtime.transform, "VLSHatch_01");
            var original = hatch != null ? hatch.parent : null;
            if (original == null) { Debug.LogWarning($"[Spec] {runtime.name}: VLS 모델(VLSHatch_01)을 찾지 못함", runtime); return; }

            var model = Place(prefab, original, ModuleSpec.None);
            var hidden = Hidden(runtime);
            // 원래 모델의 그림만 끈다(덮개 · 경고 띠 노드는 연출이 움직이므로 남김). 경첩 부품(VLSHinge*)은 그대로 보인다.
            foreach (var r in original.GetComponentsInChildren<Renderer>(false))
            {
                if (r.name.StartsWith("VLSHinge") || r.name.StartsWith(PartPrefix) || !r.enabled) continue;
                r.enabled = false;
                hidden.Renderers.Add(r);
            }
            // 덮개 · 경고 띠는 원래 노드 아래로(같은 자세라 월드 위치 그대로) — 열리면 같이 들린다
            var moving = new List<Transform>();
            foreach (Transform c in model) if (c.name.StartsWith("VLSHatch_") || c.name.StartsWith("HatchWarning_")) moving.Add(c);
            foreach (var c in moving)
            {
                var target = Find(original, c.name);
                if (target == null) continue;
                c.SetParent(target, true);
                c.name = PartPrefix + c.name;
            }
        }

        // ------------------------------------------------------------ 공통

        /// <summary>original과 같은 부모 · 같은 자세 · 같은 층으로 특화 모델을 놓는다(조준 피벗 검색에서 먼저 찾히도록 앞 순서).</summary>
        private static Transform Place(GameObject prefab, Transform original, ModuleSpec spec)
        {
            var go = Object.Instantiate(prefab, original.parent, false);
            go.name = PartPrefix + prefab.name;
            var t = go.transform;
            t.SetLocalPositionAndRotation(original.localPosition, original.localRotation);
            t.localScale = original.localScale;
            t.SetSiblingIndex(original.GetSiblingIndex());
            int layer = original.gameObject.layer;
            foreach (var c in go.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = layer;
            foreach (var col in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(col);
            return t;
        }

        /// <summary>특화 외형을 치우고 꺼 둔 원래 모델을 다시 켠다. 치운 것이 있으면 true.</summary>
        public static bool Clear(Transform root)
        {
            if (root == null) return false;
            bool any = false;
            if (root.TryGetComponent<SpecVisualState>(out var state))
            {
                foreach (var go in state.Objects) if (go != null) { go.SetActive(true); any = true; }
                foreach (var r in state.Renderers) if (r != null) { r.enabled = true; any = true; }
                state.Objects.Clear();
                state.Renderers.Clear();
            }
            var doomed = new List<GameObject>();
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t != root && t.name.StartsWith(PartPrefix)) doomed.Add(t.gameObject);
            foreach (var go in doomed)
            {
                if (go == null) continue;
                go.SetActive(false);
                go.transform.SetParent(null, false);
                Object.Destroy(go);
                any = true;
            }
            return any;
        }

        /// <summary>검증용: 붙어 있는(켜진) 특화 부품 수 — 모델 하나 + VLS는 옮긴 덮개 · 띠.</summary>
        public static int PartCount(Transform root)
        {
            if (root == null) return 0;
            int n = 0;
            foreach (var t in root.GetComponentsInChildren<Transform>(false))
                if (t != root && t.name.StartsWith(PartPrefix)) n++;
            return n;
        }

        /// <summary>검증용: 지금 붙어 있는 특화 모델 이름(없으면 null).</summary>
        public static string ModelOn(Transform root)
        {
            if (root == null) return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(false))
                if (t.name.StartsWith(PartPrefix + "MOD_")) return t.name.Substring(PartPrefix.Length);
            return null;
        }

        private static SpecVisualState Hidden(ModuleRuntime runtime)
            => runtime.TryGetComponent<SpecVisualState>(out var s) ? s : runtime.gameObject.AddComponent<SpecVisualState>();

        private static Transform Find(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = Find(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        /// <summary>켜진 가지에서만 찾는다(꺼 둔 Lv1 · Lv2 외형 · 원래 모델은 건너뜀).</summary>
        private static Transform FindActive(Transform root, string name)
        {
            if (root == null || !root.gameObject.activeSelf) return null;
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var f = FindActive(root.GetChild(i), name);
                if (f != null) return f;
            }
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() { s_prefabs.Clear(); s_warned.Clear(); }
    }

    /// <summary>특화 외형이 꺼 둔 원래 모델 · 그림(갈래를 치울 때 되돌린다).</summary>
    public sealed class SpecVisualState : MonoBehaviour
    {
        public readonly List<GameObject> Objects = new();
        public readonly List<Renderer> Renderers = new();
    }

    /// <summary>사격 중인지 알려 주는 무장(근접 방어 총열 회전).</summary>
    public interface IEngagementSource { bool IsEngaged { get; } }

    /// <summary>특화 모델의 회전 부품: 근접 방어 총열 묶음(사격 중에만 빠르게) · 대공 탄막 레이더 접시(늘).</summary>
    public sealed class SpecSpinner : MonoBehaviour
    {
        public enum AxisMode { ModuleUp, TowardMuzzle }
        public AxisMode Mode;
        public float DegreesPerSecond = 90f;
        public Transform Module;
        public Transform Muzzle;
        public IEngagementSource Engaged;
        private float _speed;

        private void Update()
        {
            float target = Engaged == null || Engaged.IsEngaged ? DegreesPerSecond : 0f;
            _speed = Mathf.MoveTowards(_speed, target, DegreesPerSecond * 2f * Time.deltaTime);   // 돌기 시작 · 멈춤을 부드럽게
            if (_speed <= 0.01f) return;
            Vector3 axis = Mode == AxisMode.TowardMuzzle && Muzzle != null
                ? Muzzle.position - transform.position
                : Module != null ? Module.up : Vector3.up;
            if (axis.sqrMagnitude < 1e-8f) return;
            transform.Rotate(axis.normalized, _speed * Time.deltaTime, Space.World);
        }
    }
}
