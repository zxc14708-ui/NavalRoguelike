using UnityEngine;
using Game.Combat;
using Game.Data;

namespace Game.Enemies
{
    /// <summary>
    /// 4스테이지 룬급 보급 바지선(2026-12-01, Codex 11-26 제안 4단계 "재장전 바지선 미리 막기"). 예전에는 외형뿐이었다(재장전하러 갈 때 처음 세움).
    /// 이제 룬급이 재장전 단계(체력 65%)에 들어서면 바로 나타나는 고정 표적(Codex `ENV_RearmBarge` 모델, 체력 240 · 경험치 10):
    ///   - 미리 부수면 룬급이 더는 재장전하지 못한다(모스킷 통과가 폭격 통과로) — 대신 내려앉은 1.5배 기회도 사라진다.
    ///   - 재장전 중에 부수면 그 자리에서 이수한다(재장전 중단).
    /// 격침되면 가라앉는 잔해(수상함과 같은 침몰 연출). 런타임 틀(RuntimeFixedTemplate)과 정의(EnemyDefinition.CreateRuntime)로 만든다.
    /// </summary>
    public sealed class RearmBarge : EnemyController
    {
        public const string Id = "ene_rearm_barge";
        public const float MaxHp = 240f;
        public const int Xp = 10;
        private const float WaterY = -0.9f;

        private static GameObject s_template;
        private static EnemyDefinition s_def;

        /// <summary>격침됐다(스테이지 정리로 치워진 것은 false). 스폰마다 초기화.</summary>
        public bool Sunk { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_template = null; s_def = null; }

        protected override bool TargetsEscorts => false;

        public static EnemyDefinition Definition
        {
            get
            {
                if (s_def != null && s_template != null) return s_def;
                s_def = EnemyDefinition.CreateRuntime(Id, "룬급 보급 바지선", Template(), MaxHp, Xp, TargetCategory.LargeSurface);
                return s_def;
            }
        }

        public override void Setup(EnemyDefinition def, Transform player)
        {
            base.Setup(def, player);
            Sunk = false;
            AttackTimer = 99f;
        }

        protected override void UpdateBehaviour(float dt) { }   // 닻을 내리고 있다(공격 없음)

        protected override void Die()
        {
            Sunk = true;
            Game.View.Explosions.Spawn(transform.position + Vector3.up * 1.2f, 2.6f, Game.View.Explosions.Kind.Impact);
            Game.View.Explosions.Spawn(transform.position + transform.forward * 4f + Vector3.up, 1.6f, Game.View.Explosions.Kind.Impact);
            base.Die();
        }

        private static GameObject Template()
        {
            if (s_template != null) return s_template;
            var root = RuntimeFixedTemplate.Root("ENE_RearmBarge (template)", out var model);
            var art = RuntimeFixedTemplate.AddModel(model, "Environment/Stage4/ENV_RearmBarge", new Vector3(0f, WaterY, 0f));
            if (art == null)
            {
                // 모델이 없을 때: 납작한 바지선 + 크레인 기둥
                RuntimeFixedTemplate.Cube(model, "Hull", new Vector3(0f, WaterY + 0.6f, 0f), new Vector3(7f, 1.6f, 18f), Game.Ship.SignatureFx.Lit(new Color(0.32f, 0.34f, 0.33f)));
                RuntimeFixedTemplate.Cube(model, "Crane", new Vector3(1.8f, WaterY + 3.2f, -3f), new Vector3(0.5f, 4f, 0.5f), Game.Ship.SignatureFx.Lit(new Color(0.8f, 0.62f, 0.2f)));
            }
            var b = RuntimeFixedTemplate.MeshBounds(root, model);
            if (b.size.sqrMagnitude < 1f) b = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(7f, 3f, 18f));
            // 판정: 수면 위 부분(수면 아래는 맞을 일이 없다)
            float bottom = Mathf.Max(b.min.y, WaterY), top = Mathf.Max(b.max.y, bottom + 2f);
            RuntimeFixedTemplate.Finish(root, new Vector3(b.center.x, (bottom + top) * 0.5f, b.center.z), new Vector3(b.size.x, top - bottom, b.size.z));
            root.AddComponent<RearmBarge>();
            s_template = root;
            return root;
        }
    }
}
