using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Combat;
using Game.Data;
using Game.World;

namespace Game.Enemies
{
    /// <summary>적 기지 섬의 역할 상징물 종류(M1 = 레이더 · 연료).</summary>
    public enum BaseRole { Radar, Fuel }

    /// <summary>
    /// 기지 역할 상징물(2026-12-05, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 4-5 (가) · 9장 M1). 적 기지 섬 남쪽 물가의 고정 적(공격하지 않음).
    /// ObservationPost와 같은 틀: 런타임 틀 + 정의(EnemyDefinition.CreateRuntime) · 표적 등록 · 체력 · 잔해.
    /// 모델은 Codex C 묶음(`Resources/Environment/LowPoly/C/MIL_Role*`) — 본체 · `_Ruin`(붉은 표시 없음) · `_Debris`.
    ///   - 레이더: 살아 있는 동안 250m 안 해안포대 · 해안 미사일 포대 사거리 +20%(관측 지원 — 적 배에는 따로 탐지 수치가 없어 포대로 읽음).
    ///             부수면 이 스테이지 적 증원 간격 +15%(여러 개면 곱, 최대 ×1.6).
    ///   - 연료: 부수면 유폭 — 반경 15m 적 · 시설에 60 피해(정박한 적 배 포함), FirePoint 3곳 불길.
    /// 물가 2m 밖이 아니라 뒤 끝이 해안에 닿게 둔다(받침 10.4×8.4m가 물에 잠김). 배치는 BaseRoleField.
    /// </summary>
    public sealed class BaseRoleStructure : EnemyController
    {
        public const float RadarRange = 250f, RadarBoost = 1.2f, ReinforceStep = 1.15f, ReinforceMax = 1.6f;
        public const float FuelRadius = 15f, FuelDamage = 60f;
        public const float RadarHp = 120f, FuelHp = 80f;
        public const int Xp = 8;
        private const string ModelDir = "Environment/LowPoly/C/";

        /// <summary>격침됐다(스테이지 정리로 치워진 것은 아님).</summary>
        public static event Action<BaseRoleStructure> Destroyed;

        private static readonly List<BaseRoleStructure> s_live = new();
        public static IReadOnlyList<BaseRoleStructure> Live => s_live;
        /// <summary>이 스테이지 적 증원 간격 배수(레이더를 부술 때마다 ×1.15). 해역이 바뀌면 1.</summary>
        public static float ReinforceInterval { get; private set; } = 1f;
        /// <summary>검증용: 연료 유폭이 피해를 준 대상 수(마지막 한 번).</summary>
        public static int LastBlastHits { get; private set; }

        private static readonly Dictionary<BaseRole, GameObject> s_templates = new();
        private static readonly Dictionary<BaseRole, EnemyDefinition> s_defs = new();

        [SerializeField] private BaseRole role;
        [SerializeField] private Transform model;
        [SerializeField] private Transform radarPivot;
        [SerializeField] private Transform[] firePoints;

        public BaseRole Role => role;
        public IslandInfo Island { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Destroyed = null; s_live.Clear(); s_templates.Clear(); s_defs.Clear();
            ReinforceInterval = 1f; LastBlastHits = 0;
        }

        /// <summary>새 스테이지(해역 전환 — BaseRoleField가 부른다) · 검증: 증원 간격 배수를 되돌린다.</summary>
        public static void ResetStage() => ReinforceInterval = 1f;

        /// <summary>그 자리가 살아 있는 레이더 250m 안인가(포대 사거리 +20%).</summary>
        public static bool RadarCovers(Vector3 p)
        {
            float r2 = RadarRange * RadarRange;
            for (int i = 0; i < s_live.Count; i++)
            {
                var s = s_live[i];
                if (s == null || s.role != BaseRole.Radar || !s.IsAlive) continue;
                var d = s.transform.position - p; d.y = 0f;
                if (d.sqrMagnitude <= r2) return true;
            }
            return false;
        }

        /// <summary>포대 사거리 배수(레이더 관측 지원).</summary>
        public static float BatteryRangeMultiplier(Vector3 p) => RadarCovers(p) ? RadarBoost : 1f;

        public static EnemyDefinition Definition(BaseRole role)
        {
            if (s_defs.TryGetValue(role, out var d) && d != null && s_templates.TryGetValue(role, out var t) && t != null) return d;
            var template = Template(role);
            d = role == BaseRole.Radar
                ? EnemyDefinition.CreateRuntime("ene_base_radar", "기지 레이더", template, RadarHp, Xp, TargetCategory.LargeSurface)
                : EnemyDefinition.CreateRuntime("ene_base_fuel", "기지 연료고", template, FuelHp, Xp, TargetCategory.LargeSurface);
            s_defs[role] = d;
            return d;
        }

        /// <summary>모델 높이(높이 예산 V2 — 요청서 manifest: 레이더 9.8m L3 · 연료 3.6m L2).</summary>
        public static float HeightOf(BaseRole role) => role == BaseRole.Radar ? 9.83f : 3.63f;

        protected override bool TargetsEscorts => false;
        protected override bool LeavesWreck => false;

        public override void Setup(EnemyDefinition def, Transform player)
        {
            base.Setup(def, player);
            AttackTimer = 99f;
            if (!s_live.Contains(this)) s_live.Add(this);
        }

        public override void OnDespawned()
        {
            s_live.Remove(this);
            Island = null;
            base.OnDespawned();
        }

        protected override void UpdateBehaviour(float dt)
        {
            if (radarPivot != null) radarPivot.Rotate(Vector3.up, 40f * dt, Space.World);
        }

        protected override void Die()
        {
            s_live.Remove(this);
            Vector3 at = transform.position + Vector3.up * 2f;
            if (role == BaseRole.Fuel) FuelBlast(at);
            else
            {
                ReinforceInterval = Mathf.Min(ReinforceMax, ReinforceInterval * ReinforceStep);
                Game.View.Explosions.Spawn(at + Vector3.up * 2f, 2.6f, Game.View.Explosions.Kind.Impact);
            }
            LeaveRuins();
            Destroyed?.Invoke(this);
            base.Die();
        }

        /// <summary>연료 유폭: 반경 15m 적 진영 표적에게 60 피해(자기는 이미 죽음) · 불길 3곳.</summary>
        private void FuelBlast(Vector3 at)
        {
            Game.View.Explosions.Spawn(at, 5f, Game.View.Explosions.Kind.Charge);
            if (firePoints != null) foreach (var f in firePoints) if (f != null) Game.View.Explosions.Spawn(f.position, 2.4f, Game.View.Explosions.Kind.Impact);
            int hits = 0;
            float r2 = FuelRadius * FuelRadius;
            var list = new List<ITargetable>(TargetRegistry.Of(CombatFaction.Hostile, TargetKind.Surface));
            foreach (var t in list)
            {
                if (t == null || ReferenceEquals(t, this) || !t.IsAlive || t.Transform == null) continue;
                var d = t.Transform.position - transform.position; d.y = 0f;
                if (d.sqrMagnitude > r2) continue;
                if (t is IDamageable dmg) { dmg.TakeDamage(new DamageInfo(FuelDamage, transform.position, d.normalized, DamageSource.CookOff)); hits++; }
            }
            LastBlastHits = hits;
        }

        /// <summary>잔해: 본체 자리에 `_Ruin`(붉은 표시 없음) · 받침 그을림 · `_Debris` 2~3개 흩기. 모두 지금 테마 재질.</summary>
        private void LeaveRuins()
        {
            string name = role == BaseRole.Radar ? "MIL_RoleRadar" : "MIL_RoleFuel";
            var ruins = Game.View.RuinSmoke.LeaveRuins(ModelDir + name + "_Ruin", model, transform);
            if (ruins == null) return;
            Game.View.RuinSmoke.AddPlinth(ruins, transform, new Vector3(10.4f, 1.7f, 8.4f), transform.position.y + 0.5f);
            var debris = Resources.Load<GameObject>(ModelDir + name + "_Debris");
            if (debris != null)
            {
                var rng = new System.Random(unchecked(Mathf.RoundToInt(transform.position.x * 7f) ^ Mathf.RoundToInt(transform.position.z * 13f)));
                int n = 2 + rng.Next(0, 2);
                for (int i = 0; i < n; i++)
                {
                    float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                    var off = new Vector3(Mathf.Cos(a) * 3.6f, 0f, Mathf.Sin(a) * 2.8f);
                    var go = Instantiate(debris, ruins.transform.parent);
                    go.name = debris.name;
                    go.transform.SetPositionAndRotation(transform.position + transform.rotation * off + Vector3.up * 0.5f,
                        Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * debris.transform.rotation);
                    go.transform.localScale = debris.transform.localScale;
                    foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
                    go.transform.SetParent(ruins.transform, true);
                }
            }
            LowPolyMaterials.Apply(ruins);
        }

        // ------------------------------------------------------------ 런타임 틀

        private static GameObject Template(BaseRole role)
        {
            if (s_templates.TryGetValue(role, out var cached) && cached != null) return cached;
            string name = role == BaseRole.Radar ? "MIL_RoleRadar" : "MIL_RoleFuel";
            var root = RuntimeFixedTemplate.Root($"ENE_{name} (template)", out var model);
            var theme = SeaTheme.Current ?? SeaTheme.For(SeaKind.Archipelago);

            // 콘크리트 받침(아래가 물에 잠긴다, 윗면 y 0.5)
            var concrete = LowPolyMaterials.Get(theme, "ENV_Concrete", false, solid: true) ?? Game.Ship.SignatureFx.Lit(new Color(0.6f, 0.6f, 0.57f), 0.15f);
            RuntimeFixedTemplate.Cube(model, "Concrete base", new Vector3(0f, -0.35f, 0f), new Vector3(10.4f, 1.7f, 8.4f), concrete);

            const float top = 0.5f;
            var go = RuntimeFixedTemplate.AddModel(model, ModelDir + name, new Vector3(0f, top, 0f));
            Transform pivot = null;
            var fires = new List<Transform>();
            if (go != null)
            {
                LowPolyMaterials.Apply(go, theme, solid: true);   // 표적 — 가림 투명화로 지우지 않는다
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Pivot_Radar") pivot = t;
                    else if (t.name.StartsWith("FirePoint")) fires.Add(t);
                }
            }
            else RuntimeFixedTemplate.Cube(model, "Placeholder", new Vector3(0f, top + 1.5f, 0f), new Vector3(6f, 3f, 5f), concrete);

            float height = Mathf.Clamp(RuntimeFixedTemplate.MeshBounds(root, model).max.y, 3f, 12f);
            RuntimeFixedTemplate.Finish(root, new Vector3(0f, height * 0.5f - 0.4f, 0f), new Vector3(10f, height + 0.8f, 8f));
            var s = root.AddComponent<BaseRoleStructure>();
            s.role = role;
            s.model = go != null ? go.transform : model;
            s.radarPivot = pivot;
            s.firePoints = fires.ToArray();
            s_templates[role] = root;
            return root;
        }
    }
}
