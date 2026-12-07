using System;
using System.Collections.Generic;
using UnityEngine;
using Game.Combat;
using Game.Data;
using Game.World;

namespace Game.Enemies
{
    /// <summary>적 기지 섬의 역할 상징물 종류(M1 = 레이더 · 연료, 2026-12-07 미사일 · 헬기 · 보급 · 잠수함 기지 추가).</summary>
    public enum BaseRole { Radar, Fuel, Missile, Heli, Supply, SubPen }

    /// <summary>
    /// 기지 역할 상징물(2026-12-05, `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 4-5 (가) · 9장 M1). 적 기지 섬 남쪽 물가의 고정 적(공격하지 않음).
    /// ObservationPost와 같은 틀: 런타임 틀 + 정의(EnemyDefinition.CreateRuntime) · 표적 등록 · 체력 · 잔해.
    /// 모델은 Codex C 묶음(`Resources/Environment/LowPoly/C/MIL_Role*`) — 본체 · `_Ruin`(붉은 표시 없음) · `_Debris`.
    ///   - 레이더: 살아 있는 동안 250m 안 해안포대 · 해안 미사일 포대 사거리 +20%(관측 지원 — 적 배에는 따로 탐지 수치가 없어 포대로 읽음).
    ///             부수면 이 스테이지 적 증원 간격 +15%(여러 개면 곱, 최대 ×1.6).
    ///   - 연료: 부수면 유폭 — 반경 15m 적 · 시설에 60 피해(정박한 적 배 포함), FirePoint 3곳 불길.
    ///   - 미사일(2026-12-07): 살아 있는 동안 그 섬 해안 미사일 포대 발사 간격 −20% · 덮개(Pivot_HatchL/R)는 기함 120m 안이면 열림.
    ///                         부수면 그 섬의 포대(해안포 · 미사일) 전부 이 스테이지 동안 정지.
    ///   - 헬기: 기함이 150m 안이면 40초마다 자폭 드론 2기(첫 출격 8초 뒤). 부수면 출격 끝.
    ///   - 보급: 살아 있는 동안 그 섬의 포대 · 시설 초당 최대 체력 1% 수리. 부수면 기함 선체 8% 수리(노획 보급품).
    ///   - 잠수함 기지: 살아 있는 동안 이 스테이지 잠수함 등장 비중 ×1.3, 하나라도 부수면 ×0.6(살아 있는 것보다 우선).
    /// 물가 2m 밖이 아니라 뒤 끝이 해안에 닿게 둔다(받침 10.4×8.4m가 물에 잠김). 배치는 BaseRoleField.
    /// </summary>
    public sealed class BaseRoleStructure : EnemyController
    {
        public const float RadarRange = 250f, RadarBoost = 1.2f, ReinforceStep = 1.15f, ReinforceMax = 1.6f;
        public const float FuelRadius = 15f, FuelDamage = 60f;
        public const float RadarHp = 120f, FuelHp = 80f, MissileHp = 110f, HeliHp = 90f, SupplyHp = 90f, SubPenHp = 130f;
        public const float MissileCooldown = 0.8f, HatchRange = 120f, HeliRange = 150f, HeliInterval = 40f, HeliFirst = 8f;
        public const int HeliDrones = 2;
        public const float SupplyRepairPerSecond = 0.01f, SupplyHullReward = 0.08f, SubPenAlive = 1.3f, SubPenDestroyed = 0.6f, IslandReach = 22f;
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
        /// <summary>검증용: 헬기 역할이 띄운 드론 수(누계) · 보급 역할이 고친 체력(누계).</summary>
        public static int DronesLaunched { get; private set; }
        public static float SupplyRepaired { get; private set; }
        /// <summary>미사일 역할을 부순 섬(가운데 · 반경) — 이 스테이지 동안 그 섬 포대 정지.</summary>
        private static readonly List<(Vector3 c, float r)> s_silenced = new();
        private static bool s_subPenDestroyed;

        private static readonly Dictionary<BaseRole, GameObject> s_templates = new();
        private static readonly Dictionary<BaseRole, EnemyDefinition> s_defs = new();

        [SerializeField] private BaseRole role;
        [SerializeField] private Transform model;
        [SerializeField] private Transform radarPivot;
        [SerializeField] private Transform[] firePoints;
        [SerializeField] private Transform[] hatches;

        private Quaternion[] _hatchRest;
        private float _hatchOpen, _launchTimer, _repairTimer;
        private static EnemyDefinition s_drone;

        public BaseRole Role => role;
        public IslandInfo Island { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Destroyed = null; s_live.Clear(); s_templates.Clear(); s_defs.Clear();
            ReinforceInterval = 1f; LastBlastHits = 0; DronesLaunched = 0; SupplyRepaired = 0f;
            s_silenced.Clear(); s_subPenDestroyed = false; s_drone = null;
        }

        /// <summary>새 스테이지(해역 전환 — BaseRoleField가 부른다) · 검증: 증원 간격 배수 · 포대 정지 · 잠수함 비중을 되돌린다.</summary>
        public static void ResetStage() { ReinforceInterval = 1f; s_silenced.Clear(); s_subPenDestroyed = false; }

        private static bool OnIsland(IslandInfo island, Vector3 p)
        {
            if (island == null) return false;
            var d = island.Center - p; d.y = 0f;
            return d.magnitude <= island.Radius + IslandReach;
        }

        /// <summary>그 자리 포대의 발사 간격 배수(같은 섬에 살아 있는 미사일 역할 → 0.8).</summary>
        public static float BatteryCooldownMultiplier(Vector3 p)
        {
            for (int i = 0; i < s_live.Count; i++)
            {
                var s = s_live[i];
                if (s != null && s.role == BaseRole.Missile && s.IsAlive && OnIsland(s.Island, p)) return MissileCooldown;
            }
            return 1f;
        }

        /// <summary>그 자리 포대가 멈췄는가(같은 섬의 미사일 역할을 부숨).</summary>
        public static bool BatterySilenced(Vector3 p)
        {
            foreach (var (c, r) in s_silenced)
            {
                var d = c - p; d.y = 0f;
                if (d.magnitude <= r) return true;
            }
            return false;
        }

        /// <summary>적 등장 비중 배수(잠수함 기지): 잠수함 종류만.</summary>
        public static float SpawnWeight(string enemyId)
        {
            if (string.IsNullOrEmpty(enemyId) || !enemyId.Contains("submarine")) return 1f;
            if (s_subPenDestroyed) return SubPenDestroyed;
            for (int i = 0; i < s_live.Count; i++)
                if (s_live[i] != null && s_live[i].role == BaseRole.SubPen && s_live[i].IsAlive) return SubPenAlive;
            return 1f;
        }

        public static string ModelName(BaseRole role) => role switch
        {
            BaseRole.Radar => "MIL_RoleRadar", BaseRole.Fuel => "MIL_RoleFuel", BaseRole.Missile => "MIL_RoleMissile",
            BaseRole.Heli => "MIL_RoleHeli", BaseRole.Supply => "MIL_RoleSupply", _ => "MIL_SubPen",
        };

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
            d = role switch
            {
                BaseRole.Radar => EnemyDefinition.CreateRuntime("ene_base_radar", "기지 레이더", template, RadarHp, Xp, TargetCategory.LargeSurface),
                BaseRole.Fuel => EnemyDefinition.CreateRuntime("ene_base_fuel", "기지 연료고", template, FuelHp, Xp, TargetCategory.LargeSurface),
                BaseRole.Missile => EnemyDefinition.CreateRuntime("ene_base_missile", "기지 미사일 지휘소", template, MissileHp, Xp, TargetCategory.LargeSurface),
                BaseRole.Heli => EnemyDefinition.CreateRuntime("ene_base_heli", "기지 드론 이착륙장", template, HeliHp, Xp, TargetCategory.LargeSurface),
                BaseRole.Supply => EnemyDefinition.CreateRuntime("ene_base_supply", "기지 보급고", template, SupplyHp, Xp, TargetCategory.LargeSurface),
                _ => EnemyDefinition.CreateRuntime("ene_base_subpen", "잠수함 기지", template, SubPenHp, Xp, TargetCategory.LargeSurface),
            };
            s_defs[role] = d;
            return d;
        }

        /// <summary>모델 높이(높이 예산 V2 — 요청서 manifest: 레이더 9.8m L3 · 연료 3.6m L2).</summary>
        public static float HeightOf(BaseRole role) => role switch
        {
            BaseRole.Radar => 9.83f, BaseRole.Fuel => 3.63f, BaseRole.Missile => 3.89f, BaseRole.Heli => 2.36f, BaseRole.Supply => 3.79f, _ => 3.78f,
        };

        protected override bool TargetsEscorts => false;
        protected override bool LeavesWreck => false;

        public override void Setup(EnemyDefinition def, Transform player)
        {
            base.Setup(def, player);
            AttackTimer = 99f;
            if (!s_live.Contains(this)) s_live.Add(this);
            _launchTimer = HeliFirst;
            _repairTimer = 1f;
            _hatchOpen = 0f;
            if (hatches != null && (_hatchRest == null || _hatchRest.Length != hatches.Length))
            {
                _hatchRest = new Quaternion[hatches.Length];
                for (int i = 0; i < hatches.Length; i++) _hatchRest[i] = hatches[i] != null ? hatches[i].localRotation : Quaternion.identity;
            }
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
            float dist = Player != null ? Vector3.Distance(Flat(Player.position), Flat(transform.position)) : float.MaxValue;
            switch (role)
            {
                case BaseRole.Missile:
                    // 덮개: 기함이 가까우면 연다(경보)
                    _hatchOpen = Mathf.MoveTowards(_hatchOpen, dist < HatchRange ? 1f : 0f, dt / 1.2f);
                    if (hatches != null && _hatchRest != null)
                        for (int i = 0; i < hatches.Length; i++)
                            if (hatches[i] != null) hatches[i].localRotation = _hatchRest[i] * Quaternion.Euler((i % 2 == 0 ? 70f : -70f) * _hatchOpen, 0f, 0f);
                    break;
                case BaseRole.Heli:
                    if (dist > HeliRange || PlayerConcealed) break;
                    _launchTimer -= dt;
                    if (_launchTimer > 0f) break;
                    _launchTimer = HeliInterval;
                    LaunchDrones();
                    break;
                case BaseRole.Supply:
                    _repairTimer -= dt;
                    if (_repairTimer > 0f) break;
                    _repairTimer = 1f;
                    RepairIsland();
                    break;
            }
        }

        private static Vector3 Flat(Vector3 v) => new(v.x, 0f, v.z);

        private void LaunchDrones()
        {
            if (s_drone == null)
                foreach (var d in Resources.FindObjectsOfTypeAll<EnemyDefinition>())
                    if (d != null && d.Id == "ene_drone") { s_drone = d; break; }
            if (s_drone == null || EnemySpawner.Instance == null) return;
            for (int i = 0; i < HeliDrones; i++)
            {
                var off = transform.rotation * new Vector3(i == 0 ? -2.5f : 2.5f, 3f, 0f);
                var toward = Player != null ? Flat(Player.position - transform.position) : transform.forward;
                if (toward.sqrMagnitude < 0.01f) toward = transform.forward;
                if (EnemySpawner.Instance.SpawnAt(s_drone, transform.position + off, Quaternion.LookRotation(toward.normalized, Vector3.up)) != null) DronesLaunched++;
            }
        }

        private void RepairIsland()
        {
            if (Island == null) return;
            foreach (var t in TargetRegistry.Of(CombatFaction.Hostile, TargetKind.Surface))
            {
                if (t is not EnemyController e || ReferenceEquals(e, this) || !e.IsAlive || e.Definition == null || !OnIsland(Island, e.transform.position)) continue;
                if (!(e is CoastalBattery || e is CoastalMissileBattery || e is BaseRoleStructure)) continue;
                float before = e.CurrentHp;
                e.Heal(e.Definition.MaxHp * SupplyRepairPerSecond);
                SupplyRepaired += e.CurrentHp - before;
            }
        }

        protected override void Die()
        {
            s_live.Remove(this);
            Vector3 at = transform.position + Vector3.up * 2f;
            if (role == BaseRole.Fuel) FuelBlast(at);
            else
            {
                if (role == BaseRole.Radar) ReinforceInterval = Mathf.Min(ReinforceMax, ReinforceInterval * ReinforceStep);
                else if (role == BaseRole.Missile && Island != null) s_silenced.Add((Island.Center, Island.Radius + IslandReach));
                else if (role == BaseRole.SubPen) s_subPenDestroyed = true;
                else if (role == BaseRole.Supply)
                {
                    var ship = Game.Core.GameManager.Instance != null ? Game.Core.GameManager.Instance.Player : null;
                    if (ship != null) ship.RepairHull(ship.HullMaxHp * SupplyHullReward);
                }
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
            string name = ModelName(role);
            var ruins = Game.View.RuinSmoke.LeaveRuins(ModelDir + name + "_Ruin", model, transform);
            if (ruins == null) return;
            if (role != BaseRole.SubPen) Game.View.RuinSmoke.AddPlinth(ruins, transform, new Vector3(10.4f, 1.7f, 8.4f), transform.position.y + 0.5f);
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
            string name = ModelName(role);
            var root = RuntimeFixedTemplate.Root($"ENE_{name} (template)", out var model);
            var theme = SeaTheme.Current ?? SeaTheme.For(SeaKind.Archipelago);

            // 콘크리트 받침(아래가 물에 잠긴다, 윗면 y 0.5)
            var concrete = LowPolyMaterials.Get(theme, "ENV_Concrete", false, solid: true) ?? Game.Ship.SignatureFx.Lit(new Color(0.6f, 0.6f, 0.57f), 0.15f);
            // 잠수함 기지는 물에 뜬 열린 도크(원점 = 수면) — 받침 없이 수면에. 나머지는 콘크리트 받침 위
            bool dock = role == BaseRole.SubPen;
            if (!dock) RuntimeFixedTemplate.Cube(model, "Concrete base", new Vector3(0f, -0.35f, 0f), new Vector3(10.4f, 1.7f, 8.4f), concrete);

            float top = dock ? IslandBuilder.SeaY : 0.5f;
            var go = RuntimeFixedTemplate.AddModel(model, ModelDir + name, new Vector3(0f, top, 0f));
            Transform pivot = null;
            var fires = new List<Transform>();
            var hatchList = new List<Transform>();
            if (go != null)
            {
                LowPolyMaterials.Apply(go, theme, solid: true);   // 표적 — 가림 투명화로 지우지 않는다
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Pivot_Radar") pivot = t;
                    else if (t.name.StartsWith("FirePoint")) fires.Add(t);
                    else if (t.name.StartsWith("Pivot_Hatch")) hatchList.Add(t);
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
            s.hatches = hatchList.ToArray();
            s_templates[role] = root;
            return root;
        }
    }
}
