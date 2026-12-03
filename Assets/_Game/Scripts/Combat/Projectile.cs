using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Combat
{
    /// <summary>
    /// 직선으로 날아가는 포탄. 기관포·CIWS·76mm·적 포탄이 공용으로 사용한다.
    /// 반드시 PoolManager를 통해서만 생성/반납한다.
    ///
    /// 전투 피드백
    ///   - 예광탄: tracerTime > 0이면 짧은 발광 꼬리를 단다(기관포·CIWS).
    ///   - 명중: impactEffect를 impactEffectScale 크기로(기관포는 작은 불꽃, 76mm는 폭발).
    ///   - 빗나감: waterEffect가 있으면 수면에 닿을 때 물기둥(76mm).
    ///   - 근접신관(노봉 40mm 성형파편탄): proximityRadius > 0이면 적 항공기·드론 곁을 지날 때 직격하지 않아도 터진다.
    /// </summary>
    public class Projectile : MonoBehaviour, IPoolable
    {
        [SerializeField] private float lifeTime = 3f;
        [SerializeField] private float hitRadius = 0.4f;
        [SerializeField] private LayerMask hitMask;

        [Header("High Explosive (선택)")]
        [Tooltip("0보다 크면 명중 지점 반경 안의 다른 표적에게도 파편 피해를 준다")]
        [SerializeField] private float splashRadius;
        [SerializeField, Range(0f, 1f)] private float splashDamageRatio = 0.5f;
        [SerializeField] private GameObject impactEffect;
        [SerializeField] private float impactEffectScale = 1f;

        [Header("Proximity Fuze (선택)")]
        [Tooltip("0보다 크면 적 항공기·드론이 탄도에서 이 거리 안이면 공중에서 터진다(파편 반경 = splashRadius)")]
        [SerializeField] private float proximityRadius;
        [Tooltip("발사 뒤 이 거리까지는 근접신관이 작동하지 않는다(아군 함체 보호)")]
        [SerializeField] private float proximityArmDistance = 3f;

        [Header("Feedback (선택)")]
        [Tooltip("빗나가 수면에 닿으면 띄우는 물기둥")]
        [SerializeField] private GameObject waterEffect;
        [SerializeField] private float waterEffectScale = 0.35f;
        [Tooltip("예광탄 꼬리 길이(초). 0이면 없음")]
        [SerializeField] private float tracerTime;
        [SerializeField] private Color tracerColor = new(1f, 0.85f, 0.35f, 0.9f);
        [SerializeField] private float tracerWidth = 0.12f;

        private static readonly Collider[] SplashHits = new Collider[24];
        private static Material s_tracerMaterial;

        // 예광탄(2026-10-21): 기관포·CIWS가 몇 발에 한 발씩 쏜다(MakeTracerRound). 꼬리가 길고 굵고 진한 주황, 탄두가 빛난다(블룸).
        private const float TracerRoundTrailScale = 3.5f, TracerRoundWidthScale = 1.8f, TracerRoundHeadScale = 1.6f;
        private static readonly Color TracerRoundColor = new(1f, 0.5f, 0.12f, 1f);
        private static readonly Color TracerRoundGlow = new(3.2f, 1.3f, 0.3f, 1f);
        private static Material s_tracerHead;
        private static Gradient s_tracerRoundGradient;
        private Gradient _trailGradient;
        private AnimationCurve _trailWidth;
        private MeshRenderer _head;
        private Material _headMaterial;
        private Vector3 _baseScale;
        private bool _tracerRound;
        /// <summary>이 발이 예광탄인가(검증용).</summary>
        public bool IsTracerRound => _tracerRound;

        /// <summary>수면 높이. 바다 평면은 -0.9지만 함정 피벗·흘수선이 0이다.</summary>
        /// <summary>빗나간 탄의 수면 착탄음(2026-11-16): 작은 탄은 작고 높게, 큰 포탄은 크고 낮게.</summary>
        private void SplashSound(Vector3 at) =>
            AudioManager.Play(Game.Data.SfxId.ShellSplash, at, Mathf.Clamp(0.3f + _damage / 30f, 0.3f, 1f), _damage >= 6f ? 0.85f : 1.25f);

        private const float SeaLevel = 0f;

        private float _speed;
        private float _damage;
        private float _age;
        private DamageSource _source;
        private string _statsKey;

        /// <summary>결과 분석·통계에서 쓰는 무장 이름. 같은 탄을 쓰는 호위함·항공대는 발사 뒤 따로 이름을 붙인다(RunReport).</summary>
        public string StatsKey { get => _statsKey; set => _statsKey = value; }
        private TrailRenderer _trail;
        private float _maxTravel, _traveled;
        private float _splashMultiplier = 1f;

        // Lv3 특화(2026-12-03) — 발사마다 켜고 Launch가 되돌린다
        private int _pierceLeft;              // 기관포 철갑탄: 소형 · 중형 수상함을 꿰뚫고 이만큼 더
        private float _pierceDamage = 0.7f;
        private Collider _pierced;            // 방금 꿰뚫은 몸체(다시 맞지 않게)
        private float _proximityMultiplier = 1f;
        private bool _proximityMissiles;      // 40mm 대공 탄막: 적 미사일 곁에서도 터진다
        private static readonly RaycastHit[] s_castHits = new RaycastHit[8];

        /// <summary>꿰뚫은 횟수(검증용, 전체 합).</summary>
        public static int Pierces { get; private set; }

        public bool IsAlive => isActiveAndEnabled;

        /// <summary>근접신관으로 공중에서 터진 횟수(검증용, 전체 합).</summary>
        public static int ProximityBursts { get; private set; }

        /// <summary>쏜 쪽 진영(맞히는 레이어로 정한다). 같은 진영에는 피해를 주지 않는다. 알 수 없으면 Neutral(검사 안 함).</summary>
        public CombatFaction Owner { get; private set; }

        private void Awake()
        {
            Owner = Factions.OwnerFromHitMask(hitMask.value);
            _baseScale = transform.localScale;
            _head = GetComponent<MeshRenderer>();
            if (_head != null) _headMaterial = _head.sharedMaterial;
            if (tracerTime <= 0f) return;
            SetupTrail();
        }

        private void SetupTrail()
        {
            _trail = GetComponent<TrailRenderer>();
            if (_trail == null) _trail = gameObject.AddComponent<TrailRenderer>();
            if (s_tracerMaterial == null)
            {
                var shader = Shader.Find("Sprites/Default");
                if (shader != null) s_tracerMaterial = new Material(shader) { name = "Tracer (runtime)" };
            }

            _trail.sharedMaterial = s_tracerMaterial;
            _trail.time = tracerTime;
            _trail.minVertexDistance = 0.3f;
            _trail.widthCurve = AnimationCurve.Linear(0f, tracerWidth, 1f, 0f);
            _trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _trail.receiveShadows = false;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(tracerColor, 0f), new GradientColorKey(tracerColor, 1f) },
                      new[] { new GradientAlphaKey(tracerColor.a, 0f), new GradientAlphaKey(0f, 1f) });
            _trail.colorGradient = g;
            _trailGradient = g;
            _trailWidth = _trail.widthCurve;
        }

        /// <summary>
        /// 이 발을 예광탄으로 만든다(Launch 바로 뒤에 부른다). 꼬리를 길고 굵고 진한 주황으로, 탄두를 빛나게.
        /// 풀에서 다시 나오면 Launch가 보통 탄으로 되돌린다.
        /// </summary>
        public void MakeTracerRound()
        {
            if (_trail == null) SetupTrail();
            if (_trail == null) return;
            _tracerRound = true;
            _trail.enabled = true;
            _trail.time = Mathf.Max(tracerTime, 0.05f) * TracerRoundTrailScale;
            _trail.widthCurve = AnimationCurve.Linear(0f, tracerWidth * TracerRoundWidthScale, 1f, 0f);
            if (s_tracerRoundGradient == null)
            {
                s_tracerRoundGradient = new Gradient();
                s_tracerRoundGradient.SetKeys(new[] { new GradientColorKey(new Color(1f, 0.85f, 0.55f), 0f), new GradientColorKey(TracerRoundColor, 0.25f), new GradientColorKey(TracerRoundColor, 1f) },
                                              new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.85f, 0.4f), new GradientAlphaKey(0f, 1f) });
            }
            _trail.colorGradient = s_tracerRoundGradient;
            _trail.Clear();
            Game.View.CombatLights.RegisterTracer(transform, TracerRoundColor, 1f);   // 예광탄 불빛 — 진한 주황, 먼저 받는다
            if (_head != null)
            {
                if (s_tracerHead == null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Unlit");
                    if (shader != null) { s_tracerHead = new Material(shader) { name = "Tracer round head (runtime)" }; s_tracerHead.SetColor("_BaseColor", TracerRoundGlow); }
                }
                if (s_tracerHead != null) _head.sharedMaterial = s_tracerHead;
                transform.localScale = _baseScale * TracerRoundHeadScale;
            }
        }

        /// <summary>예광탄으로 바꿨던 것을 보통 탄으로 되돌린다(풀 재사용).</summary>
        private void ResetTracerRound()
        {
            if (!_tracerRound) return;
            _tracerRound = false;
            if (_trail != null)
            {
                if (tracerTime > 0f)
                {
                    _trail.time = tracerTime;
                    _trail.widthCurve = _trailWidth;
                    _trail.colorGradient = _trailGradient;
                }
                else _trail.enabled = false;
            }
            if (_head != null) _head.sharedMaterial = _headMaterial;
            transform.localScale = _baseScale;
        }

        /// <summary>발사 직후 1회 설정한다. 방향은 포신 방향이어야 한다(탄 생성 위치 = Muzzle).</summary>
        public void Launch(Vector3 direction, float speed, float damage, DamageSource source)
        {
            // 포구 불빛(2026-11-21 — 야간 전투가 보이게). 한 발 피해로 크기: 기관포 약 0.4 · 76mm 1.2 · 중포 2
            if (source == DamageSource.Gun) Game.View.CombatLights.Muzzle(transform.position, Mathf.Lerp(0.35f, 2f, Mathf.InverseLerp(1f, 30f, damage)));
            transform.forward = direction.normalized;
            _speed = speed;
            _damage = damage;
            _source = source;
            _age = 0f;
            _splashMultiplier = 1f;
            _pierceLeft = 0;
            _pierceDamage = 0.7f;
            _pierced = null;
            _proximityMultiplier = 1f;
            _proximityMissiles = false;

            ResetTracerRound();
            if (_trail != null) _trail.Clear();
            // 예광탄 불빛(2026-11-21): 꼬리가 빛나는 탄은 작은 점광원을 받는다(가까운 12발 — CombatLights)
            if (tracerTime > 0f) Game.View.CombatLights.RegisterTracer(transform, tracerColor, 0.6f);
            else Game.View.CombatLights.UnregisterTracer(transform);
            _maxTravel = 0f;
            _traveled = 0f;
            _statsKey = CombatStats.KeyFor(gameObject);
            CombatStats.RecordFire(_statsKey);
        }

        /// <summary>
        /// 조준점 거리를 알려 준다(76mm). 이만큼 날아가도 맞지 않으면 빗나간 것으로 보고 그 아래 수면에 물기둥을 띄운다.
        /// </summary>
        public void SetMaxTravel(float distance)
        {
            _maxTravel = Mathf.Max(0f, distance);
            _traveled = 0f;
        }

        /// <summary>발사된 포탄 한 발의 파편 범위만 조정한다. 풀 재사용 시 Launch가 기본값으로 되돌린다.</summary>
        public void SetSplashMultiplier(float multiplier) => _splashMultiplier = Mathf.Max(0f, multiplier);

        /// <summary>철갑탄(Lv3 특화): 소형 · 중형 적 수상함을 count척 꿰뚫고, 꿰뚫을 때마다 피해 × damageRatio. Launch 뒤에 부른다.</summary>
        public void SetPierce(int count, float damageRatio)
        {
            _pierceLeft = Mathf.Max(0, count);
            _pierceDamage = Mathf.Clamp01(damageRatio);
        }

        /// <summary>근접신관(Lv3 특화): 반경 배율 · 적 미사일에도 터지는가. 근접신관이 있는 탄(40mm)만 쓴다. Launch 뒤에 부른다.</summary>
        public void SetProximity(float radiusMultiplier, bool includeMissiles)
        {
            _proximityMultiplier = Mathf.Max(0.1f, radiusMultiplier);
            _proximityMissiles = includeMissiles;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            if (_age >= lifeTime) { Despawn(); return; }

            float step = _speed * dt;
            // 빠른 탄이 얇은 대상을 통과하지 않도록 스윕 판정을 쓴다
            // 섬(Terrain)에도 막힌다 — 섬 뒤에 숨으면 함포를 피할 수 있다(양쪽 모두)
            if (Cast(step, out var hit))
            {
                // 아군 몸체에 막히면 피해 없이 멈춘다(레이어로도 걸러지지만 진영으로 한 번 더 막는다)
                if (hit.collider.TryGetComponent<IDamageable>(out var target) && target.IsAlive && FactionAllows(target))
                {
                    target.TakeDamage(new DamageInfo(_damage, hit.point, transform.forward, _source, _statsKey));
                    if (_pierceLeft > 0 && CanPierce(target))
                    {
                        // 철갑탄: 꿰뚫고 계속 날아간다(파편 · 물기둥 없이, 피해만 줄여서)
                        CombatStats.RecordHit(_statsKey, hit.point);
                        Game.View.Explosions.ShellHit(hit.point, transform.forward, _damage);
                        _pierceLeft--;
                        _damage *= _pierceDamage;
                        _pierced = hit.collider;
                        Pierces++;
                        transform.position = hit.point;
                        return;
                    }
                    // 미사일 요격은 Missile이 따로 센다(요격 = 명중 포함)
                    if (target is not Missile) CombatStats.RecordHit(_statsKey, hit.point);
                    // 적 선체 명중음(2026-11-16): 작은 탄은 작고 높게, 큰 포탄은 크고 낮게. 기함이 맞는 소리는 ShipController가 낸다
                    if (target is Game.Enemies.EnemyController enemy && enemy.Kind != TargetKind.Aircraft)
                    {
                        AudioManager.Play(Game.Data.SfxId.ShellImpact, hit.point, Mathf.Clamp(0.35f + _damage / 30f, 0.35f, 1f), _damage >= 6f ? 1f : 1.3f);
                        // 구경에 비례한 명중 연출(2026-11-20 타격감): 작은 탄은 섬광 · 불똥, 큰 포탄은 불덩이 · 파편 · 연기까지
                        Game.View.Explosions.ShellHit(hit.point, transform.forward, _damage);
                    }
                }

                if (splashRadius > 0f) ApplySplash(hit.point, hit.collider);
                PooledEffect.Spawn(impactEffect, hit.point, impactEffectScale);
                Despawn();
                return;
            }

            if (proximityRadius > 0f && Owner == CombatFaction.Player && _traveled >= proximityArmDistance &&
                TryProximity(transform.position, step))
                return;

            Vector3 next = transform.position + transform.forward * step;
            _traveled += step;

            if (waterEffect != null && _maxTravel > 0f && _traveled >= _maxTravel)
            {
                PooledEffect.Spawn(waterEffect, new Vector3(next.x, SeaLevel, next.z), waterEffectScale);
                SplashSound(new Vector3(next.x, SeaLevel, next.z));
                Despawn();
                return;
            }

            // 빗나간 탄이 수면에 닿으면 물기둥을 띄우고 사라진다
            if (waterEffect != null && next.y <= SeaLevel && transform.forward.y < 0f)
            {
                float t = Mathf.InverseLerp(transform.position.y, next.y, SeaLevel);
                PooledEffect.Spawn(waterEffect, Vector3.Lerp(transform.position, next, t), waterEffectScale);
                SplashSound(Vector3.Lerp(transform.position, next, t));
                Despawn();
                return;
            }

            transform.position = next;
        }

        /// <summary>이번 이동 구간의 첫 충돌. 꿰뚫은 몸체는 건너뛴다(철갑탄).</summary>
        private bool Cast(float step, out RaycastHit hit)
        {
            int mask = hitMask | Game.World.Islands.Mask;
            if (_pierced == null)
                return Physics.SphereCast(transform.position, hitRadius, transform.forward, out hit, step, mask, QueryTriggerInteraction.Collide);
            int n = Physics.SphereCastNonAlloc(transform.position, hitRadius, transform.forward, s_castHits, step, mask, QueryTriggerInteraction.Collide);
            hit = default;
            float best = float.MaxValue;
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                var h = s_castHits[i];
                if (h.collider == null || h.collider == _pierced || h.distance >= best) continue;
                best = h.distance; hit = h; any = true;
            }
            if (!any && n == 0) _pierced = null;   // 몸체를 빠져나왔다
            if (any && hit.point == Vector3.zero) hit.point = transform.position + transform.forward * hit.distance;   // 처음부터 겹친 경우
            return any;
        }

        /// <summary>꿰뚫을 수 있는 표적: 적 수상함 중 소형 · 중형(대형 · 보스 · 항공 · 미사일은 막힌다).</summary>
        private static bool CanPierce(IDamageable target)
        {
            if (target is not ITargetable t || t.Kind != TargetKind.Surface) return false;
            var c = TargetInfo.Category(t);
            return c is TargetCategory.SmallSurface or TargetCategory.MediumSurface;
        }

        /// <summary>
        /// 이번 이동 구간에서 적 항공기·드론에 근접신관 반경 안까지 다가가면 가장 가까운 점에서 터진다.
        /// 가장 가까운 표적에 한 발 피해 전부, 파편 반경 안의 다른 항공기에 splashDamageRatio.
        /// </summary>
        private bool TryProximity(Vector3 from, float step)
        {
            var air = TargetRegistry.HostileTo(CombatFaction.Player, TargetKind.Aircraft);
            ITargetable best = null;
            float radius = proximityRadius * _proximityMultiplier;
            float bestSqr = radius * radius;
            Vector3 burst = from;
            Vector3 dir = transform.forward;
            Nearest(air, from, dir, step, ref best, ref bestSqr, ref burst);
            if (_proximityMissiles)   // 대공 탄막(Lv3 특화): 적 미사일 곁에서도
                Nearest(TargetRegistry.HostileTo(CombatFaction.Player, TargetKind.Missile), from, dir, step, ref best, ref bestSqr, ref burst);
            if (best == null) return false;

            if (best is IDamageable direct && direct.IsAlive)
            {
                direct.TakeDamage(new DamageInfo(_damage, burst, dir, _source, _statsKey));
                CombatStats.RecordHit(_statsKey, burst);
            }
            float r2 = splashRadius * splashRadius * _splashMultiplier * _splashMultiplier;
            for (int i = 0; i < air.Count; i++)
            {
                var t = air[i];
                if (t == null || t == best || !t.IsAlive || t.Transform == null) continue;
                if ((t.Transform.position - burst).sqrMagnitude > r2) continue;
                if (t is IDamageable d && d.IsAlive)
                    d.TakeDamage(new DamageInfo(_damage * splashDamageRatio, burst, dir, _source, _statsKey));
            }
            ProximityBursts++;
            transform.position = burst;
            PooledEffect.Spawn(impactEffect, burst, impactEffectScale);
            Despawn();
            return true;
        }

        private static void Nearest(IReadOnlyList<ITargetable> list, Vector3 from, Vector3 dir, float step,
                                    ref ITargetable best, ref float bestSqr, ref Vector3 burst)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i];
                if (t == null || !t.IsAlive || t.Transform == null) continue;
                Vector3 to = t.Transform.position - from;
                float along = Mathf.Clamp(Vector3.Dot(to, dir), 0f, step);
                Vector3 closest = from + dir * along;
                float sqr = (t.Transform.position - closest).sqrMagnitude;
                if (sqr >= bestSqr) continue;
                bestSqr = sqr;
                best = t;
                burst = closest;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { ProximityBursts = 0; Pierces = 0; }

        /// <summary>직격한 표적을 뺀 주변 표적에게 파편 피해.</summary>
        private void ApplySplash(Vector3 center, Collider direct)
        {
            int n = Physics.OverlapSphereNonAlloc(center, splashRadius * _splashMultiplier, SplashHits, hitMask, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var col = SplashHits[i];
                if (col == null || col == direct) continue;
                if (col.TryGetComponent<IDamageable>(out var t) && t.IsAlive && FactionAllows(t))
                    t.TakeDamage(new DamageInfo(_damage * splashDamageRatio, center, transform.forward, _source, _statsKey));
            }
        }

        private bool FactionAllows(IDamageable target)
            => Owner == CombatFaction.Neutral || Factions.CanDamage(Owner, target);

        private void Despawn()
        {
            if (PoolManager.Instance != null) PoolManager.Instance.Despawn(gameObject);
            else gameObject.SetActive(false);
        }

        public void OnSpawned()
        {
            _age = 0f;
            if (_trail != null) _trail.Clear();
        }

        public void OnDespawned() => Game.View.CombatLights.UnregisterTracer(transform);
    }
}
