using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Combat;
using Game.Data;

namespace Game.Enemies
{
    /// <summary>
    /// 2스테이지 기슭 관측소(2026-12-01, 2스테이지 작전 — Missions.StraitOperation이 세운다). 수로 한쪽 기슭 물가에 박힌 고정 적:
    /// 콘크리트 받침 + Codex 군사시설 레이더(MIL_Radar, 안테나가 돈다) + 붉은 신호등. 공격하지 않는다.
    /// 출구 군항 해안포대와 신호선(StraitOperation이 그린다)으로 이어져 있고, 부수면 포대가 관측을 잃는다(CoastalBattery.SetBlinded).
    /// 에셋 없이 런타임 틀(Template)과 정의(EnemyDefinition.CreateRuntime)로 만든다 — 풀(PoolManager)이 틀을 복제한다.
    /// 해안포대처럼 물가에서 2m 남짓 바다 쪽에 둔다(섬 콜라이더 안이면 바다 쪽 사선도 막힌다).
    /// </summary>
    public sealed class ObservationPost : EnemyController
    {
        public const string Id = "ene_observation_post";
        public const float MaxHp = 90f;
        public const int Xp = 6;

        /// <summary>격침됐다(스테이지 정리로 치워진 것은 아님).</summary>
        public static event Action<ObservationPost> Destroyed;

        private static GameObject s_template;
        private static EnemyDefinition s_def;
        private static readonly Dictionary<string, Material> s_islandMats = new();

        [SerializeField] private Transform radarPivot;
        [SerializeField] private Transform lamp;
        [SerializeField] private Renderer lampRenderer;
        [SerializeField] private Transform signalPoint;

        /// <summary>신호선이 나가는 자리(레이더 위 신호등).</summary>
        public Vector3 SignalPoint => signalPoint != null ? signalPoint.position : transform.position + Vector3.up * 5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Destroyed = null; s_template = null; s_def = null; s_islandMats.Clear(); }

        protected override bool TargetsEscorts => false;
        protected override bool LeavesWreck => false;

        /// <summary>런타임 정의(처음 부를 때 틀과 함께 만든다).</summary>
        public static EnemyDefinition Definition
        {
            get
            {
                if (s_def != null && s_template != null) return s_def;
                s_def = EnemyDefinition.CreateRuntime(Id, "기슭 관측소", Template(), MaxHp, Xp, TargetCategory.LargeSurface);
                return s_def;
            }
        }

        public override void Setup(EnemyDefinition def, Transform player)
        {
            base.Setup(def, player);
            AttackTimer = 99f;
        }

        protected override void UpdateBehaviour(float dt)
        {
            if (radarPivot != null) radarPivot.Rotate(0f, 50f * dt, 0f, Space.Self);
            if (lampRenderer != null)
            {
                // 신호를 보내는 듯 짧게 두 번 깜빡
                float t = Mathf.Repeat(Time.time, 1.6f);
                bool on = t < 0.12f || (t > 0.3f && t < 0.42f);
                lamp.localScale = Vector3.one * (on ? 0.55f : 0.32f);
            }
        }

        protected override void Die()
        {
            Game.View.Explosions.Spawn(transform.position + Vector3.up * 2.2f, 2.2f, Game.View.Explosions.Kind.Impact);
            Game.View.Explosions.Spawn(SignalPoint, 1.4f, Game.View.Explosions.Kind.Impact);
            Destroyed?.Invoke(this);
            base.Die();
        }

        // ------------------------------------------------------------ 런타임 틀

        private static GameObject Template()
        {
            if (s_template != null) return s_template;
            var root = new GameObject("ENE_ObservationPost (template)");
            root.SetActive(false);
            root.layer = 7;   // 적 판정 층(해안포대 프리팹과 같다)

            var model = new GameObject("Post model").transform;   // ModelPivot 이름은 쓰지 않는다(수면선 맞추기가 모델을 내린다)
            model.SetParent(root.transform, false);

            // 콘크리트 받침: 아래가 물에 잠긴다(수면 y −0.9)
            var deck = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(deck.GetComponent<Collider>());
            deck.name = "Concrete base";
            deck.transform.SetParent(model, false);
            deck.transform.localPosition = new Vector3(0f, -0.35f, 0f);
            deck.transform.localScale = new Vector3(5.2f, 1.7f, 5.2f);
            deck.GetComponent<Renderer>().sharedMaterial = Game.Ship.SignatureFx.Lit(new Color(0.46f, 0.47f, 0.45f), 0.15f);
            var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(stripe.GetComponent<Collider>());
            stripe.name = "Warning stripe";
            stripe.transform.SetParent(model, false);
            stripe.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            stripe.transform.localScale = new Vector3(5.26f, 0.22f, 5.26f);
            stripe.GetComponent<Renderer>().sharedMaterial = Game.Ship.SignatureFx.Lit(new Color(0.72f, 0.16f, 0.12f), 0.2f);

            float top = 0.5f;
            Transform pivot = null;
            var radarPrefab = Resources.Load<GameObject>("Environment/Military/MIL_Radar");
            if (radarPrefab != null)
            {
                var radar = UnityEngine.Object.Instantiate(radarPrefab, model, false);
                radar.name = "MIL_Radar";
                radar.transform.localPosition = new Vector3(0f, top, 0f);
                radar.transform.localRotation = radarPrefab.transform.localRotation;
                foreach (var c in radar.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
                RemapIslandMaterials(radar);
                foreach (var t in radar.GetComponentsInChildren<Transform>(true)) if (t.name == "RadarPivot") { pivot = t; break; }
            }
            else
            {
                // 모델이 없을 때: 기둥 + 안테나
                var mast = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                UnityEngine.Object.DestroyImmediate(mast.GetComponent<Collider>());
                mast.transform.SetParent(model, false);
                mast.transform.localPosition = new Vector3(0f, top + 2f, 0f);
                mast.transform.localScale = new Vector3(0.4f, 2f, 0.4f);
                mast.GetComponent<Renderer>().sharedMaterial = Game.Ship.SignatureFx.Lit(new Color(0.3f, 0.32f, 0.3f));
                pivot = new GameObject("RadarPivot").transform;
                pivot.SetParent(model, false);
                pivot.localPosition = new Vector3(0f, top + 4.1f, 0f);
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                UnityEngine.Object.DestroyImmediate(bar.GetComponent<Collider>());
                bar.transform.SetParent(pivot, false);
                bar.transform.localScale = new Vector3(3f, 0.5f, 0.2f);
                bar.GetComponent<Renderer>().sharedMaterial = Game.Ship.SignatureFx.Lit(new Color(0.75f, 0.77f, 0.74f));
            }

            // 크기: 모델 높이를 재서 판정 상자 · 신호등 높이를 맞춘다
            // 꺼진 틀이라 Renderer.bounds가 비어 있다 — 메시 경계를 직접 옮겨 잰다
            float maxY = 4f;
            foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = root.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    maxY = Mathf.Max(maxY, m.MultiplyPoint3x4(corner).y);
                }
            }
            float height = Mathf.Clamp(maxY, 3f, 12f);

            var signal = new GameObject("SignalPoint").transform;
            signal.SetParent(model, false);
            signal.localPosition = new Vector3(0f, height + 0.6f, 0f);
            var lampGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(lampGo.GetComponent<Collider>());
            lampGo.name = "Signal lamp";
            lampGo.transform.SetParent(signal, false);
            lampGo.transform.localScale = Vector3.one * 0.4f;
            var lampRenderer = lampGo.GetComponent<Renderer>();
            lampRenderer.sharedMaterial = Game.Ship.SignatureFx.Lit(new Color(1f, 0.3f, 0.2f), 0.5f, new Color(3f, 0.7f, 0.4f));
            lampRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var box = root.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, height * 0.5f - 0.4f, 0f);
            box.size = new Vector3(5.2f, height + 0.8f, 5.2f);

            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 7;
            var post = root.AddComponent<ObservationPost>();
            post.radarPivot = pivot;
            post.lamp = lampGo.transform;
            post.lampRenderer = lampRenderer;
            post.signalPoint = signal;
            s_template = root;
            return root;
        }

        /// <summary>Codex 군사시설 모델의 섬 재질 이름(MAT_Island*)을 Resources/Islands 재질로(군항 · 기지 섬과 같은 규칙).</summary>
        private static void RemapIslandMaterials(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name.Replace(" (Instance)", "");
                    if (!n.StartsWith("MAT_Island", StringComparison.Ordinal)) continue;
                    if (!s_islandMats.TryGetValue(n, out var m)) s_islandMats[n] = m = Resources.Load<Material>("Islands/" + n);
                    if (m != null) { mats[i] = m; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }
    }
}
