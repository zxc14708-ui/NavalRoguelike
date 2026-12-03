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

        [SerializeField] private Transform radarPivot;
        [SerializeField] private Transform radarModel;
        [SerializeField] private Transform lamp;
        [SerializeField] private Renderer lampRenderer;
        [SerializeField] private Transform signalPoint;

        /// <summary>신호선이 나가는 자리(레이더 위 신호등).</summary>
        public Vector3 SignalPoint => signalPoint != null ? signalPoint.position : transform.position + Vector3.up * 5f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { Destroyed = null; s_template = null; s_def = null; }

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
            LeaveRuins();
            Destroyed?.Invoke(this);
            base.Die();
        }

        /// <summary>잔해(2026-12-01): 그을린 받침 위에 Codex 레이더 잔해(MIL_Ruins_Radar) · 40초 연기.</summary>
        private void LeaveRuins()
        {
            var ruins = Game.View.RuinSmoke.LeaveRuins("Environment/Military/MIL_Ruins_Radar", radarModel, transform);
            Game.View.RuinSmoke.AddPlinth(ruins, transform, new Vector3(5.2f, 1.7f, 5.2f), transform.position.y + 0.5f);
        }

        // ------------------------------------------------------------ 런타임 틀

        private static GameObject Template()
        {
            if (s_template != null) return s_template;
            var root = RuntimeFixedTemplate.Root("ENE_ObservationPost (template)", out var model);

            // 콘크리트 받침: 아래가 물에 잠긴다(수면 y −0.9)
            RuntimeFixedTemplate.Cube(model, "Concrete base", new Vector3(0f, -0.35f, 0f), new Vector3(5.2f, 1.7f, 5.2f), Game.Ship.SignatureFx.Lit(new Color(0.46f, 0.47f, 0.45f), 0.15f));
            RuntimeFixedTemplate.Cube(model, "Warning stripe", new Vector3(0f, 0.3f, 0f), new Vector3(5.26f, 0.22f, 5.26f), Game.Ship.SignatureFx.Lit(new Color(0.72f, 0.16f, 0.12f), 0.2f));

            const float top = 0.5f;
            Transform pivot = null;
            var radar = RuntimeFixedTemplate.AddModel(model, "Environment/Military/MIL_Radar", new Vector3(0f, top, 0f));
            if (radar != null)
            {
                foreach (var t in radar.GetComponentsInChildren<Transform>(true)) if (t.name == "RadarPivot") { pivot = t; break; }
            }
            else
            {
                // 모델이 없을 때: 기둥 + 안테나
                var grey = Game.Ship.SignatureFx.Lit(new Color(0.3f, 0.32f, 0.3f));
                var mast = RuntimeFixedTemplate.Cube(model, "Mast", new Vector3(0f, top + 2f, 0f), new Vector3(0.4f, 4f, 0.4f), grey);
                pivot = new GameObject("RadarPivot").transform;
                pivot.SetParent(model, false);
                pivot.localPosition = new Vector3(0f, top + 4.1f, 0f);
                RuntimeFixedTemplate.Cube(pivot, "Antenna", Vector3.zero, new Vector3(3f, 0.5f, 0.2f), Game.Ship.SignatureFx.Lit(new Color(0.75f, 0.77f, 0.74f)));
                radar = mast;
            }

            float height = Mathf.Clamp(RuntimeFixedTemplate.MeshBounds(root, model).max.y, 3f, 12f);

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

            RuntimeFixedTemplate.Finish(root, new Vector3(0f, height * 0.5f - 0.4f, 0f), new Vector3(5.2f, height + 0.8f, 5.2f));
            var post = root.AddComponent<ObservationPost>();
            post.radarPivot = pivot;
            post.radarModel = radar.transform;
            post.lamp = lampGo.transform;
            post.lampRenderer = lampRenderer;
            post.signalPoint = signal;
            s_template = root;
            return root;
        }
    }
}
