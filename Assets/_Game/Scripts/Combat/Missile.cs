using UnityEngine;
using Game.Core;

namespace Game.Combat
{
    /// <summary>비행 궤적 종류.</summary>
    public enum MissileProfile
    {
        /// <summary>순항 고도로 날다가 가까워지면 급강하 (적 대함미사일, VLS).</summary>
        PopUp,
        /// <summary>일정 고도까지 솟은 뒤 표적 하나를 향해 직선으로 내리꽂는다 (유도로켓).</summary>
        ClimbDive,
        /// <summary>곧장 표적을 쫓는다 (함대공 요격미사일).</summary>
        Direct,
    }

    /// <summary>
    /// 유도 미사일. 방어 체계의 핵심 대상이므로 스스로 HP를 갖는다.
    /// 방어 순서: 레이더 탐지 -> 함대공 요격 -> 기만체 유인 / 재밍 -> CIWS 요격 -> 명중.
    /// 적/아군 양쪽이 같은 클래스를 쓰고 대상과 궤적만 다르게 준다.
    /// </summary>
    public class Missile : MonoBehaviour, IPoolable, ITargetable, IDamageable, IHasVelocity, IHasHealth
    {
        [Header("Flight")]
        [SerializeField] private MissileProfile profile = MissileProfile.PopUp;
        /// <summary>이번 비행만의 궤적(FlyDirect). Launch가 지운다 — 같은 프리팹을 다른 발사기와 풀에서 함께 쓴다.</summary>
        private MissileProfile? _profileOverride;
        [SerializeField] private float speed = 24f;
        [SerializeField] private float turnRateDegPerSec = 120f;
        [SerializeField] private float lifeTime = 12f;
        [SerializeField] private float hitRadius = 1.2f;

        [Header("Pop-up Profile")]
        [Tooltip("순항 고도. 수면에 붙어 날면 CIWS가 수평으로 누워서 쏘게 된다.")]
        [SerializeField] private float cruiseAltitude = 9f;
        [Tooltip("목표까지 수평거리가 이보다 가까워지면 급강하한다")]
        [SerializeField] private float diveDistance = 16f;

        [Header("Climb-Dive Profile")]
        [Tooltip("이 고도까지 솟은 뒤 급강하로 전환한다")]
        [SerializeField] private float climbAltitude = 7f;
        [Tooltip("급강하 중 선회 속도. 크게 잡아 표적 주위를 맴돌지 않고 곧게 꽂히게 한다")]
        [SerializeField] private float diveTurnRateDegPerSec = 720f;

        [Header("Common")]
        [Tooltip("이 고도 아래로는 내려가지 않는다. 바다 평면은 -0.9, 함선 피벗은 0.")]
        [SerializeField] private float minAltitude = 0.6f;
        [Tooltip("목표의 피벗(수면)이 아니라 선체 중앙 높이를 겨눈다")]
        [SerializeField] private float aimHeight = 0.8f;

        [Header("Warhead / Durability")]
        [SerializeField] private float damage = 25f;
        [SerializeField] private float maxHp = 3f;   // CIWS가 몇 발 맞혀야 떨어지는지

        [Tooltip("적이 쏜 미사일인가. 이것이 켜진 미사일만 위협으로 등록되어 " +
                 "CIWS/기만체/재밍의 대상이 된다. 아군 미사일은 꺼둔다.")]
        [SerializeField] private bool isThreat = true;

        [Header("Visual")]
        [Tooltip("추진 연기 꼬리")]
        [SerializeField] private TrailRenderer exhaustTrail;
        [Tooltip("추진 연기 뭉치")]
        [SerializeField] private ParticleSystem exhaustSmoke;
        [Tooltip("명중·요격 시 폭발")]
        [SerializeField] private GameObject blastEffect;
        [Tooltip("발사음 높낮이. 요격미사일은 높고 짧게, 대함미사일은 낮고 묵직하게")]
        [SerializeField] private float launchPitch = 1f;

        [Header("Jammed (전자전)")]
        [Tooltip("재밍 중 선회 속도 배수. 추적이 둔해져 크게 돌아 들어온다")]
        [SerializeField, Range(0.05f, 1f)] private float jammedTurnMultiplier = 0.3f;
        [Tooltip("재밍 중 표적 주변을 헤매는 반경")]
        [SerializeField] private float jammedWanderRadius = 10f;

        /// <summary>
        /// 종말 유도 여유 배율. 남은 거리를 가는 동안 필요한 각도를 이 배율만큼 빨리 돌 수 있게 선회 속도를 올린다.
        /// 선회 속도가 고정이면 표적이 선회 반경 안에 들어왔을 때 영원히 맴돈다.
        /// </summary>
        private const float TerminalGain = 2f;
        private const float MaxTurnRateDegPerSec = 1440f;

        private Transform _target;
        private ITargetable _targetable;
        private float _hp;
        private float _age;
        private bool _decoyed;
        private bool _threatEnded;
        private bool _diving;
        // 전탄 발사 수직 낙하(2026-11-21): 곧게 솟아 표적 위 하늘로 넘어간 뒤 바로 위에서 수직으로 내리꽂힌다
        private bool _topAttack;
        private int _topPhase;          // 0 상승 · 1 표적 위로 · 2 낙하
        private float _topApex;
        private Transform _salvoTarget; // 전탄 발사로 배정된 표적(마커가 남은 수를 센다)
        // 해안 미사일 포대 발사(2026-11-22): 처음 몇 초는 발사 방향으로 곧게(유도 없음) · 크게 · 굵은 발사 연기
        private float _boostLeft, _launchSmokeLeft, _smokeAccum;
        /// <summary>발사 연기 뭉치 수(초당). 프레임 수와 상관없이 같은 양(2026-11-22 — 예전엔 프레임마다 4개라 빠른 PC에서 수천 개).</summary>
        public const float LaunchSmokeRate = 150f;
        private Vector3 _baseScale;
        private bool _baseScaleSet, _scaled;
        // 접근 방향 바꾸기(2026-10-03, 현대화 초계함): 먼저 표적 둘레의 경유점으로 돌아 들어간 뒤 평소처럼 유도한다
        private bool _approachActive;
        private float _approachAngle, _approachRadius, _approachUntil;
        private Vector3 _approachFrom;
        private float _aimOffset;   // 함정은 선체 중앙 높이를, 미사일·기만체는 그 자체를 겨눈다
        private bool _aswDelivery;
        private Vector3 _aswPoint;
        private GameObject _aswTorpedo;

        private float _jamUntil;
        private float _jamWanderTimer;
        private Vector3 _jamOffset;

        // 표적 분배(아군 유도탄만)
        private int _claimId;
        private Transform _claimTarget;

        // 개발용 통계
        private string _statsKey;

        /// <summary>결과 분석·통계에서 쓰는 무장 이름. 같은 탄을 쓰는 호위함·항공대는 발사 뒤 따로 이름을 붙인다(RunReport).</summary>
        public string StatsKey { get => _statsKey; set => _statsKey = value; }
        private float _screenEnteredAt = -1f;

        // --- ITargetable
        public Transform Transform => transform;

        /// <summary>지금 날아가는 속도 벡터. 요격 무기의 예측 사격에 쓴다.</summary>
        public Vector3 Velocity => transform.forward * speed;
        public TargetKind Kind => TargetKind.Missile;
        /// <summary>적 미사일(위협)은 적대 진영, 아군 유도탄·요격탄은 아군 진영.</summary>
        public CombatFaction Faction => isThreat ? CombatFaction.Hostile : CombatFaction.Player;
        public bool IsAlive => isActiveAndEnabled && _hp > 0f;
        public bool IsRevealed => true;
        public bool IsThreat => isThreat;

        /// <summary>전투 기록 번호(적 미사일만).</summary>
        public int LogId { get; private set; }
        /// <summary>발사마다 새 번호(풀에서 다시 나온 미사일을 같은 미사일로 헷갈리지 않게 — 보스 대공 판정이 쓴다).</summary>
        public int LaunchSerial { get; private set; }
        private static int s_launchSerial;
        // 겨냥 칸(2026-11-21): 기함(블록 격자)을 노리는 적 미사일은 칸 하나를 골라 그 칸을 겨눈다 — 예전에는 늘 한가운데(함교)
        private Game.Ship.ShipGrid _cellGrid;
        private Game.Ship.GridCoord _cell;
        private bool _hasCell;
        private Game.Ship.HitArc _arc;
        /// <summary>함교 저격 미사일인가(레이더 전파 추적 — 작동 중인 함교 · 레이더 칸을 노린다). Launch 뒤 <see cref="TargetCommand"/>로 켠다.</summary>
        public bool IsCommandSeeker { get; private set; }
        /// <summary>지금 겨누는 칸(있으면). 함교 저격 표식 · 검사용.</summary>
        public bool TryGetAimCell(out Game.Ship.ShipGrid grid, out Game.Ship.GridCoord cell) { grid = _cellGrid; cell = _cell; return _hasCell && _cellGrid != null; }
        private IAimPointProvider _aimProvider;   // 보스: 열린 약점·가까운 부분을 겨눈다(2026-11-14)
        public string LogName => isThreat ? $"미사일 #{LogId}" : $"{name.Replace("(Clone)", "")}";
        public float CurrentHp => _hp;

        /// <summary>기만체에 이미 속았는지. 한 번 속으면 다시 판정하지 않는다.</summary>
        public bool IsDecoyed => _decoyed;

        /// <summary>재밍으로 추적이 흐트러진 상태인지(일정 시간 뒤 다시 추적한다).</summary>
        public bool IsJammed => Time.time < _jamUntil;

        /// <summary>발사 직후 1회 설정한다.</summary>
        public void Launch(Transform target, float damageOverride = -1f)
        {
            LaunchSerial = ++s_launchSerial;
            _aswDelivery = false;
            _aswTorpedo = null;
            SetTarget(target);

            // 함정은 선체 중앙 높이를, 공중에 떠 있는 것(미사일·기만체·항공기)은 그 자체를 겨눈다
            bool airborne = _targetable != null &&
                            (_targetable.Kind == TargetKind.Missile || _targetable.Kind == TargetKind.Decoy ||
                             _targetable.Kind == TargetKind.Aircraft);
            _aimOffset = airborne ? 0f : aimHeight;
            _hp = maxHp;
            _age = 0f;
            _decoyed = false;
            _threatEnded = false;
            _jamUntil = 0f;
            _diving = false;
            _approachActive = false;
            _profileOverride = null;
            _screenEnteredAt = -1f;
            _hasCell = false;
            IsCommandSeeker = false;
            _topAttack = false; _topPhase = 0; _salvoTarget = null;
            _boostLeft = 0f; _launchSmokeLeft = 0f; _smokeAccum = 0f;
            if (!_baseScaleSet) { _baseScale = transform.localScale; _baseScaleSet = true; }
            if (_scaled) { transform.localScale = _baseScale; _scaled = false; }
            _arc = profile == MissileProfile.ClimbDive ? Game.Ship.HitArc.Top : Game.Ship.HitArc.Side;
            if (damageOverride > 0f) damage = damageOverride;
            _subCount = 0; _subRatio = 0.4f;   // 분산 자탄(Lv3 특화)은 SetCluster로 켠다

            // 아군 유도탄은 표적에 예상 피해를 배정해 다른 발사기가 같은 표적에 몰리지 않게 한다
            ReleaseClaim();
            if (!isThreat && _targetable != null)
            {
                _claimId = TargetAllocator.ClaimTarget(_targetable, damage, lifeTime);
                _claimTarget = _target;
            }

            _statsKey = CombatStats.KeyFor(gameObject);
            if (!isThreat) CombatStats.RecordFire(_statsKey);

            RestartExhaust();
            Game.View.CombatLights.Muzzle(transform.position, 1.1f);   // 발사 불빛
            // 발사 화염(2026-11-21 화염 질감 통일): 꽁무니로 뿜어지는 디졸브 불덩이 몇 개 — 폭발 · 포구 화염과 같은 결
            var launchFire = Game.View.DecorFx.BlastFire;
            if (launchFire != null)
                for (int i = 0; i < 3; i++)
                    Game.View.DecorFx.Emit(launchFire, transform.position - transform.forward * (0.3f + 0.3f * i),
                        -transform.forward * Random.Range(2f, 4f) + Random.insideUnitSphere * 1.5f, Random.Range(0.2f, 0.32f), Random.Range(0.6f, 0.9f),
                        Color.Lerp(new Color(1f, 0.93f, 0.65f, 1f), new Color(1f, 0.5f, 0.18f, 1f), Random.value));
            AudioManager.Play(Game.Data.SfxId.MissileLaunch, transform.position, isThreat ? 1f : 0.7f, launchPitch);

            // 경고 표시는 적 미사일에만 띄운다
            if (isThreat)
            {
                LogId = CombatLog.NextMissileId();
                GameEvents.RaiseIncomingMissile(transform);
                CombatLog.Add("적 미사일", $"#{LogId} 발사 · 표적까지 {(target != null ? Vector3.Distance(transform.position, target.position) : 0f):0}m");
            }
            else if (_targetable != null)
            {
                CombatLog.Add("아군 유도탄", $"{LogName} 발사 → {CombatLog.Describe(_targetable)}");
            }
        }

        /// <summary>
        /// Launch 직후 부른다: 이번 비행은 솟구치거나 내리꽂지 않고 낮게 곧장 표적으로 날아간다(직사 — 호위함 고정 발사관 대함 미사일, 2026-10-27).
        /// </summary>
        public void FlyDirect() { _profileOverride = MissileProfile.Direct; if (!IsCommandSeeker) _arc = Game.Ship.HitArc.Side; }

        /// <summary>
        /// Launch 직후 부른다: 함교 저격(레이더 전파 추적, 2026-11-21). 기함의 작동 중인 함교 · 레이더 칸 하나를 골라 끝까지 그 칸을 노린다.
        /// 발사 때 칸이 정해지므로 화면에 노리는 블록 표식을 띄울 수 있다(MissileWarningUI). 기만체 · 재밍에는 보통 미사일처럼 걸린다.
        /// </summary>
        public void TargetCommand()
        {
            IsCommandSeeker = true;
            _arc = Game.Ship.HitArc.Command;
            _hasCell = false;
            if (_cellGrid != null) _hasCell = Game.Ship.ShipHitPoints.TryPick(_cellGrid, transform.position, _arc, out _cell);
            if (_hasCell) Game.View.SeekerMarker.Show(this);
            CombatLog.Add("함교 저격", $"{LogName} 발사 — {(_hasCell && _cellGrid.Get(_cell) != null ? _cellGrid.Get(_cell).Definition.DisplayName : "기함")}을 노림");
        }

        /// <summary>
        /// Launch 직후 부른다: 표적으로 곧장 오지 않고, 발사 위치→표적 선을 angleDeg만큼 돌린 방향의 표적 둘레 radius m 경유점으로
        /// 먼저 돌아 들어간 뒤(최대 maxSeconds초) 평소처럼 유도한다. 여러 발이 서로 다른 방향에서 들어오게 할 때 쓴다(현대화 초계함).
        /// </summary>
        public void SetApproach(float angleDeg, float radius, float maxSeconds = 5f)
        {
            if (_target == null || Mathf.Abs(angleDeg) < 1f) return;
            _approachActive = true;
            _approachAngle = angleDeg;
            _approachRadius = Mathf.Max(6f, radius);
            _approachUntil = _age + maxSeconds;
            _approachFrom = transform.position;
        }

        /// <summary>경유점: 표적에서 (발사 위치 쪽 방향을 _approachAngle만큼 돌린) 방향으로 _approachRadius m, 순항 고도.</summary>
        private bool SteerApproach(Vector3 hitPoint, float dt)
        {
            if (!_approachActive) return false;
            Vector3 back = _approachFrom - hitPoint; back.y = 0f;
            if (back.sqrMagnitude < 1f) back = -transform.forward;
            Vector3 dir = Quaternion.Euler(0f, _approachAngle, 0f) * back.normalized;
            Vector3 waypoint = hitPoint + dir * _approachRadius;
            waypoint.y = Mathf.Max(minAltitude + 1f, cruiseAltitude * 0.6f);
            Vector3 flat = waypoint - transform.position; flat.y = 0f;
            if (flat.magnitude < 5f || _age >= _approachUntil || IsJammed || _decoyed)
            {
                _approachActive = false;
                return false;
            }
            HomeOn(waypoint, turnRateDegPerSec, dt);
            return true;
        }

        /// <summary>마지막 소나 접촉 위치로 비행해 수중 폭뢰를 투하한다. 잠수함 현재 위치는 추적하지 않는다.</summary>
        public void LaunchAsw(Vector3 lastKnownPoint, GameObject torpedoPrefab, float damageOverride)
        {
            Launch(null, damageOverride);
            _aswPoint = new Vector3(lastKnownPoint.x, 0f, lastKnownPoint.z);
            _aswTorpedo = torpedoPrefab;
            _aswDelivery = true;
        }

        /// <summary>기만 성공. 목표를 기만체로 바꾼다.</summary>
        public void RedirectToDecoy(Transform decoy)
        {
            if (_decoyed || decoy == null) return;
            _decoyed = true;
            SetTarget(decoy);
            CombatLog.Add("기만체", $"{LogName} 유인 성공 → 기만체로 선회");
            _aimOffset = 0f;
        }

        private void SetTarget(Transform target)
        {
            if (target != _claimTarget) ReleaseClaim();
            _target = target;
            _targetable = target != null ? target.GetComponent<ITargetable>() : null;
            _hasCell = false;
            _cellGrid = isThreat ? Game.Ship.ShipHitPoints.GridOf(target) : null;
            _aimProvider = target != null ? target.GetComponent<IAimPointProvider>() : null;
        }

        private void ReleaseClaim()
        {
            if (_claimId != 0) TargetAllocator.Release(_claimTarget, _claimId);
            _claimId = 0;
            _claimTarget = null;
        }

        /// <summary>표적이 격침·요격돼 풀로 돌아갔는지. 풀에서 재사용된 엉뚱한 대상을 쫓지 않게 한다.</summary>
        private bool TargetLost()
        {
            if (_target == null) return true;
            if (!_target.gameObject.activeInHierarchy) return true;
            return _targetable != null && !_targetable.IsAlive;
        }

        /// <summary>
        /// 재밍. 표적은 그대로지만 duration 동안 추적 성능이 떨어진다: 표적 주변 엉뚱한 곳을 향해 둔하게 돌아
        /// 크게 빗나가며 돌아온다. 기만체처럼 즉시 목표를 바꾸지는 않는다 — 벌어진 시간에 CIWS·조함으로 대응한다.
        /// </summary>
        public bool Jam(float duration)
        {
            if (!isThreat || _decoyed || _target == null) return false;

            _jamUntil = Mathf.Max(_jamUntil, Time.time + Mathf.Max(0.1f, duration));
            CombatLog.Add("전자전", $"{LogName} 추적 교란 {duration:0.#}초");
            _jamWanderTimer = 0f;
            transform.rotation *= Quaternion.Euler(Random.Range(-8f, 8f), Random.Range(-30f, 30f), 0f);
            return true;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            if (_age >= lifeTime) { Kill(false); return; }

            if (_target != null && TargetLost()) SetTarget(null);
            if (isThreat && _screenEnteredAt < 0f && CombatStats.IsOnScreen(transform.position)) _screenEnteredAt = Time.time;

            if (_aswDelivery)
            {
                Vector3 release = _aswPoint + Vector3.up * 5f;
                HomeOn(release, turnRateDegPerSec, dt);
                Vector3 aswStep = transform.forward * (speed * dt);
                if (SegmentHits(transform.position, aswStep, release, out Vector3 dropPoint))
                {
                    transform.position = dropPoint;
                    var torpedo = PoolManager.Instance?.Spawn(_aswTorpedo, dropPoint, Quaternion.identity);
                    torpedo?.GetComponent<AswTorpedo>()?.Launch(dropPoint, _aswPoint, damage);
                    Kill(false);
                    return;
                }
                transform.position += aswStep;
                return;
            }

            Vector3 step;
            if (_target != null)
            {
                Vector3 hitPoint = AimPoint();
                if (_boostLeft > 0f) _boostLeft -= dt;   // 발사 구간: 곧게
                else if (!SteerApproach(hitPoint, dt)) Steer(hitPoint, dt);
                step = transform.forward * (speed * dt);

                if (_boostLeft <= 0f && HitsIsland(step)) return;   // 발사 구간(섬 위 포대에서 낮게 나간다)은 섬에 걸리지 않게

                // 이번 프레임 이동 구간 전체로 판정한다. 빠른 미사일이 한 프레임에 표적을 건너뛰면 되돌아와 맴돈다.
                if (SegmentHits(transform.position, step, hitPoint, out Vector3 impact))
                {
                    transform.position = impact;
                    if (_topAttack) LastTopDiveAngle = 90f - Vector3.Angle(Vector3.down, transform.forward);
                    Detonate(_target);
                    return;
                }
            }
            else
            {
                // 표적을 잃은 미사일(재밍·표적 격침)은 기수를 떨구고 바다에 떨어진다
                Vector3 fall = transform.forward;
                fall.y = 0f;
                TurnTowards((fall.sqrMagnitude > 0.0001f ? fall.normalized : Vector3.forward) + Vector3.down, turnRateDegPerSec * 0.5f, dt);
                step = transform.forward * (speed * dt);
                if (HitsIsland(step)) return;
            }

            transform.position += step;
            KeepAboveWater();
            if (_nozzle != null) Game.View.MissileTrail.Tick(ref _trail, _nozzle.position, transform.forward, isThreat, dt);
            if (_launchSmokeLeft > 0f)
            {
                // 발사 연기: 처음 2초 꽁무니에서 굵고 하얀 연기가 뭉게뭉게(실제 대함미사일 부스터처럼) — 발사대를 가릴 만큼
                _launchSmokeLeft -= dt;
                Vector3 n = _nozzle != null ? _nozzle.position : transform.position;
                _smokeAccum += dt * LaunchSmokeRate;
                int puffs = Mathf.Min(12, (int)_smokeAccum);
                _smokeAccum -= puffs;
                for (int k = 0; k < puffs; k++)
                {
                    float g = Random.Range(0.84f, 0.96f);
                    Game.View.DecorFx.Emit(Game.View.DecorFx.MissileSmoke, n - transform.forward * Random.Range(0f, 0.8f) + Random.insideUnitSphere * 0.5f,
                        -transform.forward * Random.Range(1f, 2.5f) + Random.insideUnitSphere * 1f + Game.View.DecorFx.Wind * 0.3f,
                        Random.Range(3.6f, 5f), Random.Range(1.5f, 2.3f), new Color(g, g, g, 0.72f));
                }
            }
        }

        /// <summary>이번 이동 구간에 섬이 있으면 거기서 터진다(아무도 맞지 않음).</summary>
        private bool HitsIsland(Vector3 step)
        {
            if (Game.World.Islands.All.Count == 0 || step.sqrMagnitude < 1e-8f) return false;
            if (!Physics.Raycast(transform.position, step.normalized, out var land, step.magnitude,
                                 Game.World.Islands.Mask, QueryTriggerInteraction.Ignore)) return false;
            transform.position = land.point;
            if (isThreat) CombatLog.Add("섬", $"{LogName} 섬에 충돌");
            Detonate(null);
            return true;
        }

        /// <summary>함정은 선체 중앙 높이를, 미사일·기만체는 그 자체를 겨눈다. 수면 아래는 겨누지 않는다.</summary>
        private Vector3 AimPoint()
        {
            Vector3 p = _target.position;
            if (_cellGrid != null)
            {
                // 옆에서 오는 미사일은 마지막으로 다가오는 방향이 정해진 뒤(45m 안)에 칸을 고른다 — 그 전에는 예전처럼 중심
                // 배가 돌아 겨냥 칸이 반대편으로 갔으면 다시 고른다(옆 공격, 아직 8m 밖일 때만)
                if (_hasCell && _arc == Game.Ship.HitArc.Side && !Game.Ship.ShipHitPoints.StillFacing(_cellGrid, _cell, transform.position))
                {
                    Vector3 gap = _target.position - transform.position; gap.y = 0f;
                    if (gap.sqrMagnitude > 64f) _hasCell = false;
                }
                if (!_hasCell)
                {
                    Vector3 flat = _target.position - transform.position; flat.y = 0f;
                    if (_arc != Game.Ship.HitArc.Side || flat.sqrMagnitude < 45f * 45f)
                        _hasCell = Game.Ship.ShipHitPoints.TryPick(_cellGrid, transform.position, _arc, out _cell);
                }
                if (_hasCell)
                {
                    Vector3 c = Game.Ship.ShipHitPoints.Point(_cellGrid, _cell);
                    p.x = c.x; p.z = c.z;
                }
                p.y = Mathf.Max(p.y + _aimOffset, minAltitude);
                return p;
            }
            if (_aimProvider != null)
            {
                Vector3 a = _aimProvider.AimPointFor(transform.position, true);   // 위에서 꽂히므로 열린 엘리베이터도 노린다
                p.x = a.x; p.z = a.z;
            }
            p.y = Mathf.Max(p.y + _aimOffset, minAltitude);
            return p;
        }

        private bool SegmentHits(Vector3 from, Vector3 step, Vector3 point, out Vector3 impact)
        {
            float len2 = step.sqrMagnitude;
            float t = len2 > 0.000001f ? Mathf.Clamp01(Vector3.Dot(point - from, step) / len2) : 0f;
            impact = from + step * t;
            return (point - impact).sqrMagnitude <= hitRadius * hitRadius;
        }

        /// <summary>
        /// 전탄 발사로 쏜 미사일(Launch 바로 뒤에 부른다). topAttack이면 곧게 솟아(정점 16~20m) 표적 위 하늘로 넘어간 뒤
        /// 바로 위에서 수직으로 내리꽂힌다 — 표적 위 마커(미사일이 꽂히는 그림)와 맞춘다. 항공기를 노리는 요격탄은 평소대로.
        /// </summary>
        public void MarkSalvo(bool topAttack)
        {
            _salvoTarget = _target;
            _topAttack = topAttack && _target != null;
            _topPhase = 0;
            _topApex = Random.Range(16f, 20f);
            if (_topAttack) _arc = Game.Ship.HitArc.Top;
            if (!s_salvo.Contains(this)) s_salvo.Add(this);
        }

        /// <summary>
        /// 해안 미사일 포대 발사(2026-11-22 사용자: 수직으로 솟았다 내리꽂히지 말고 곧게 나갔다가 접근, 크게, 발사 연기 많이).
        /// Launch 바로 뒤에 부른다. boostSeconds 동안은 발사 방향 그대로 곧게 날고(유도 없음), 그 뒤 평소처럼 순항 고도로 다가가 급강하한다.
        /// 모습은 visualScale배(풀로 돌아가면 원래대로), 처음 smokeSeconds 동안 꽁무니에서 굵은 연기를 뿜는다.
        /// </summary>
        public void BeginBoost(float boostSeconds, float visualScale, float smokeSeconds)
        {
            _boostLeft = Mathf.Max(0f, boostSeconds);
            _launchSmokeLeft = Mathf.Max(0f, smokeSeconds);
            if (!_baseScaleSet) { _baseScale = transform.localScale; _baseScaleSet = true; }
            if (!Mathf.Approximately(visualScale, 1f)) { transform.localScale = _baseScale * visualScale; _scaled = true; }
        }

        /// <summary>검증용: 곧게 나는 발사 구간이 남았는가.</summary>
        public bool Boosting => _boostLeft > 0f;

        /// <summary>전탄 발사 마커용: 지금 날아가는 전탄 발사 미사일 · 배정 표적 · 내리꽂히는 중인가.</summary>
        public Transform SalvoTarget => _salvoTarget;
        public bool IsTopDiving => _topAttack && _topPhase == 2;
        public static System.Collections.Generic.IReadOnlyList<Missile> ActiveSalvo => s_salvo;
        private static readonly System.Collections.Generic.List<Missile> s_salvo = new(32);
        /// <summary>전탄 발사 미사일이 끝났다(명중 · 격추 · 추락). 인자 = 배정 표적. 마커가 남은 수를 줄인다.</summary>
        public static event System.Action<Transform> SalvoEnded;
        /// <summary>검증용: 마지막으로 수직 낙하로 명중한 미사일이 수평에서 내려꽂힌 각도(°, 90 = 수직).</summary>
        public static float LastTopDiveAngle { get; private set; }

        private void SteerTopAttack(Vector3 hitPoint, float dt)
        {
            Vector3 flat = hitPoint - transform.position; flat.y = 0f;
            float d = flat.magnitude;
            switch (_topPhase)
            {
                case 0:   // 상승: 곧게 위로(표적 쪽으로 아주 조금 기운다)
                    TurnTowards(Vector3.up + (d > 0.1f ? flat / d : Vector3.zero) * 0.15f, 360f, dt);
                    if (transform.position.y >= _topApex * 0.85f) _topPhase = 1;
                    break;
                case 1:   // 표적 위 하늘로 — 정점 높이를 지키며 넘어간다
                    HomeOn(new Vector3(hitPoint.x, _topApex, hitPoint.z), 260f, dt);
                    if (d < 4.5f) _topPhase = 2;
                    break;
                default:  // 낙하: 바로 위에서 내리꽂힌다
                    HomeOn(hitPoint, MaxTurnRateDegPerSec, dt);
                    break;
            }
        }

        private void Steer(Vector3 hitPoint, float dt)
        {
            if (_topAttack && !IsJammed) { SteerTopAttack(hitPoint, dt); return; }
            if (IsJammed)
            {
                _jamWanderTimer -= dt;
                if (_jamWanderTimer <= 0f)
                {
                    _jamWanderTimer = 0.7f;
                    Vector2 r = Random.insideUnitCircle.normalized * jammedWanderRadius;
                    _jamOffset = new Vector3(r.x, Random.Range(1f, 4f), r.y);
                }
                TurnTowards(hitPoint + _jamOffset - transform.position, turnRateDegPerSec * jammedTurnMultiplier, dt);
                return;
            }

            switch (_profileOverride ?? profile)
            {
                case MissileProfile.ClimbDive:
                    SteerClimbDive(hitPoint, dt);
                    break;

                case MissileProfile.Direct:
                    HomeOn(LeadPoint(hitPoint), turnRateDegPerSec, dt);
                    break;

                default:
                    HomeOn(PopUpAimPoint(hitPoint), turnRateDegPerSec, dt);
                    break;
            }
        }

        /// <summary>
        /// 움직이는 미사일을 쫓을 때는 뒤꽁무니가 아니라 만날 지점을 겨눈다.
        /// 꽁무니를 쫓으면 옆으로 지나가는 표적 주위를 돌게 된다.
        /// </summary>
        private Vector3 LeadPoint(Vector3 hitPoint)
        {
            if (_targetable is not IHasVelocity moving) return hitPoint;
            return Ballistics.PredictIntercept(transform.position, hitPoint, moving.Velocity, speed);
        }

        /// <summary>
        /// 상승: 표적 쪽으로 기울어진 가파른 각으로 솟는다.
        /// 급강하: 표적 하나를 향해 곧게 내리꽂는다. 한번 내려가기 시작하면 다시 오르지 않는다.
        /// </summary>
        private void SteerClimbDive(Vector3 hitPoint, float dt)
        {
            Vector3 flat = hitPoint - transform.position;
            flat.y = 0f;

            if (!_diving && (transform.position.y >= climbAltitude || flat.magnitude < 2f))
                _diving = true;

            if (!_diving)
            {
                Vector3 climb = (flat.sqrMagnitude > 0.01f ? flat.normalized : transform.forward) * 0.6f + Vector3.up;
                TurnTowards(climb, turnRateDegPerSec, dt);
                return;
            }

            HomeOn(hitPoint, diveTurnRateDegPerSec, dt);
        }

        /// <summary>
        /// 표적(또는 경유점)으로 기수를 돌린다. 기본 선회 속도로 부족하면 남은 거리 안에 돌아설 수 있을 만큼 올린다.
        /// 멀리서는 완만하게 돌고, 가까울수록 날카롭게 꺾여 선회 반경 안에서 맴돌지 않는다.
        /// </summary>
        private void HomeOn(Vector3 point, float baseRate, float dt)
        {
            Vector3 to = point - transform.position;
            float dist = to.magnitude;
            if (dist < 0.001f) return;

            float angle = Vector3.Angle(transform.forward, to);
            float needed = angle * speed / Mathf.Max(dist, 0.5f) * TerminalGain;
            TurnTowards(to, Mathf.Min(Mathf.Max(baseRate, needed), MaxTurnRateDegPerSec), dt);
        }

        private void TurnTowards(Vector3 direction, float rate, float dt)
        {
            if (direction.sqrMagnitude < 0.0001f) return;
            var want = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, want, rate * dt);
        }

        /// <summary>
        /// 최저 고도에 닿으면 높이를 붙잡고 기수를 수평으로 편다(수면 아래로 파고들지 않게).
        /// 표적을 잃은 미사일은 그대로 바다에 떨어져 사라진다.
        /// </summary>
        private void KeepAboveWater()
        {
            var p = transform.position;
            if (p.y >= minAltitude) return;

            if (_target == null) { Kill(false); return; }

            transform.position = new Vector3(p.x, minAltitude, p.z);

            Vector3 f = transform.forward;
            if (f.y >= 0f) return;
            f.y = 0f;
            if (f.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(f.normalized, Vector3.up);
        }

        /// <summary>
        /// 팝업 공격: 멀리서는 순항 고도로 날다가 가까워지면 목표로 내리꽂는다.
        /// 날아오는 미사일이 머리 위에 보여야 CIWS가 올려다보며 요격하는 그림이 나온다.
        /// </summary>
        private Vector3 PopUpAimPoint(Vector3 hitPoint)
        {
            Vector3 flat = hitPoint - transform.position;
            flat.y = 0f;

            if (flat.sqrMagnitude <= diveDistance * diveDistance) return hitPoint;
            return new Vector3(hitPoint.x, hitPoint.y + cruiseAltitude, hitPoint.z);
        }

        /// <summary>CIWS·요격미사일에 맞는다. HP가 0이면 공중에서 폭발한다.</summary>
        public void TakeDamage(in DamageInfo info)
        {
            if (!IsAlive) return;
            _hp -= info.Amount;
            if (_hp > 0f) return;

            // 공중 요격은 명중 폭발보다 크게, 높은 음으로 — 수면 명중과 구별된다
            PooledEffect.Spawn(blastEffect, transform.position, 2.2f);
            Game.View.Explosions.Spawn(transform.position, 1.4f, Game.View.Explosions.Kind.Air);
            ShockRing(transform.position, 1.4f);
            AudioManager.Play(Game.Data.SfxId.MissileBurst, transform.position, 0.8f);   // 공중 폭파 전용 소리(2026-11-16)
            if (isThreat)
            {
                CombatStats.RecordIntercept(info.Tag, transform.position);
                EndThreat(ThreatOutcome.Intercepted);
                CombatLog.Add("요격", $"{LogName} 격추 ({(string.IsNullOrEmpty(info.Tag) ? info.Source.ToString() : info.Tag)})");
            }
            Kill(true);   // true = 요격 성공
        }

        private void Detonate(Transform hit)
        {
            bool damaged = false;
            if (hit != null && hit.TryGetComponent<IDamageable>(out var dmg) && dmg.IsAlive && Factions.CanDamage(Faction, dmg))
            {
                // 칸을 겨눈 미사일은 그 칸에 맞은 것으로(터진 자리는 칸 중심에서 hitRadius 안 — 반올림이 옆 칸으로 새지 않게)
                Vector3 at = _hasCell && _cellGrid != null && hit == _target ? Game.Ship.ShipHitPoints.Point(_cellGrid, _cell) : transform.position;
                float main = _subCount > 0 && !isThreat ? ScatterSubmunitions(dmg) : damage;   // 분산 자탄: 근처 적에게 나눠 준 나머지
                dmg.TakeDamage(new DamageInfo(main, at, transform.forward, DamageSource.Missile, _statsKey));
                damaged = true;
            }

            if (isThreat)
            {
                EndThreat(damaged ? ThreatOutcome.HitShip : ThreatOutcome.Lost);
                CombatLog.Add(damaged ? "명중" : "소멸", damaged
                    ? $"{LogName} 함선 명중 (피해 {damage:0.#})"
                    : $"{LogName} {(_decoyed ? "기만체에서 폭발" : "표적 없이 폭발")}");
            }
            // 요격(표적이 미사일)은 맞은 미사일이 요격으로 센다 — 여기서 또 세면 두 번 센다
            else if (damaged && !(hit.TryGetComponent<Missile>(out _))) CombatStats.RecordHit(_statsKey, transform.position);

            // 폭발 연출(2026-10-27 키움): 미사일끼리(요격)는 공중 폭발, 함체·표적은 명중 폭발, 표적 없이 떨어지면 물기둥
            float blast = Mathf.Clamp(1.0f + damage / 30f, 1.2f, 2.2f);
            var kind = hit != null && hit.TryGetComponent<Missile>(out _) ? Game.View.Explosions.Kind.Air
                     : hit == null && transform.position.y < 0.6f ? Game.View.Explosions.Kind.Water
                     : Game.View.Explosions.Kind.Impact;
            float size = kind == Game.View.Explosions.Kind.Air ? 1.2f : blast;
            PooledEffect.Spawn(blastEffect, transform.position, 1.2f + size * 0.6f);
            Game.View.Explosions.Spawn(transform.position, size, kind);
            if (kind == Game.View.Explosions.Kind.Impact)
            {
                // 명중: 잔불 한 번 더(0.15초 뒤 같은 자리 작은 2차 폭발처럼 보이게 살짝 위에) + 충격파
                Game.View.Explosions.Spawn(transform.position + Vector3.up * 0.6f, size * 0.55f, Game.View.Explosions.Kind.Air);
                ShockRing(transform.position, size);
            }
            else if (kind == Game.View.Explosions.Kind.Air) ShockRing(transform.position, size * 0.8f);
            // 소리(2026-11-16): 함체·표적 명중 = 미사일 명중음(기함이 맞으면 기함 피격음이 함께 나므로 줄인다) · 공중 = 공중 폭파 · 수면 = 예전 폭발음
            if (kind == Game.View.Explosions.Kind.Impact) AudioManager.Play(Game.Data.SfxId.MissileHit, transform.position, isThreat && damaged ? 0.5f : 1f);
            else if (kind == Game.View.Explosions.Kind.Air) AudioManager.Play(Game.Data.SfxId.MissileBurst, transform.position);
            else AudioManager.Play(Game.Data.SfxId.Explosion, transform.position, 0.75f);

            Kill(false);
        }

        // ------------------------------------------------------------ 분산 자탄(Lv3 특화 VLS, 2026-12-03)

        private int _subCount;
        private float _subRatio = 0.4f;
        public const float SubmunitionRadius = 12f;
        /// <summary>자탄이 주 표적 말고 다른 적에게 간 횟수(검증용, 전체 합).</summary>
        public static int SubmunitionSplits { get; private set; }

        /// <summary>Launch 직후 부른다: 표적 근처에서 자탄 count발로 갈라진다(각 피해 × ratio). 주 표적 말고 근처 적이 없으면 남은 자탄은 주 표적에 절반 효과.</summary>
        public void SetCluster(int count, float ratio)
        {
            _subCount = Mathf.Max(0, count);
            _subRatio = Mathf.Clamp01(ratio);
        }

        /// <summary>주 표적 둘레 SubmunitionRadius 안의 다른 적 수상함에 자탄을 하나씩 → 주 표적이 받을 피해를 돌려준다.</summary>
        private float ScatterSubmunitions(IDamageable main)
        {
            int left = _subCount - 1;   // 하나는 주 표적
            float each = damage * _subRatio;
            Vector3 c = transform.position;
            var others = new System.Collections.Generic.List<(ITargetable t, float d)>();
            foreach (var kind in new[] { TargetKind.Surface, TargetKind.Aircraft })
            {
                var list = TargetRegistry.HostileTo(CombatFaction.Player, kind);
                for (int i = 0; i < list.Count; i++)
                {
                    var t = list[i];
                    if (t == null || !t.IsAlive || t.Transform == null || ReferenceEquals(t, main)) continue;
                    if (kind == TargetKind.Aircraft && t is not ISkimmer { Skimming: true }) continue;   // 항공기는 수면 비행체만
                    float d = (t.Transform.position - c).sqrMagnitude;
                    if (d <= SubmunitionRadius * SubmunitionRadius) others.Add((t, d));
                }
            }
            others.Sort((a, b) => a.d.CompareTo(b.d));
            for (int i = 0; i < others.Count && left > 0; i++)
            {
                if (others[i].t is not IDamageable d || !d.IsAlive) continue;
                Vector3 p = others[i].t.Transform.position;
                d.TakeDamage(new DamageInfo(each, p, (p - c).normalized, DamageSource.Missile, _statsKey));
                Game.View.Explosions.Spawn(p + Vector3.up * 0.4f, 0.8f, Game.View.Explosions.Kind.Impact);
                SubmunitionSplits++;
                left--;
            }
            return each + left * each * 0.5f;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSubmunitionStats() => SubmunitionSplits = 0;

        /// <summary>폭발 자리에서 빠르게 퍼지는 밝은 충격파 고리 — 작은 화면에서도 명중이 확실히 읽히게.</summary>
        private static void ShockRing(Vector3 at, float size)
            => Game.Ship.SignatureFx.Ring(new Vector3(at.x, Mathf.Max(at.y, 0.2f), at.z), 3.2f * size, 0.35f, new Color(1f, 0.82f, 0.5f, 0.85f), 0.35f * size);

        /// <summary>소멸 공통 경로.</summary>
        private void EndThreat(ThreatOutcome outcome)
        {
            if (!isThreat || _threatEnded) return;
            _threatEnded = true;
            CombatStats.RecordThreatEnd(outcome, _screenEnteredAt);
        }

        private void Kill(bool intercepted)
        {
            EndThreat(ThreatOutcome.Lost);   // 수명 만료·바다 추락·기만체에 터짐
            ReleaseClaim();
            if (isThreat) GameEvents.RaiseIncomingMissileCleared(transform);
            if (PoolManager.Instance != null) PoolManager.Instance.Despawn(gameObject);
            else gameObject.SetActive(false);
        }

        /// <summary>
        /// 풀에서 꺼낼 때. 연기 꼬리(2026-11-21 사용자: 더 사실적으로): 예전 흰 띠(TrailRenderer)와 붙어 다니는 연기 입자는 끄고,
        /// 꼬리에서 연기 뭉치를 지나온 길에 남겨(Game.View.MissileTrail) 부풀며 바람에 흘러 사라지게 한다. 노즐에는 밝은 불꽃,
        /// 밤에는 추진 불빛(Game.View.CombatLights).
        /// </summary>
        private void RestartExhaust()
        {
            if (exhaustTrail != null) { exhaustTrail.Clear(); exhaustTrail.emitting = false; exhaustTrail.enabled = false; }
            if (exhaustSmoke != null) exhaustSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_nozzle == null)
            {
                foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == "Exhaust") { _nozzle = t; break; }
                if (_nozzle == null) _nozzle = transform;
            }
            _trail = new Game.View.MissileTrail.State { Last = _nozzle.position, Started = false };
            Game.View.CombatLights.Register(_nozzle);
        }

        private Transform _nozzle;
        private Game.View.MissileTrail.State _trail;

        public void OnSpawned()
        {
            _aswDelivery = false;
            _aswTorpedo = null;
            _hp = maxHp;
            _age = 0f;
            _decoyed = false;
            _threatEnded = false;
            _jamUntil = 0f;
            _diving = false;
            _screenEnteredAt = -1f;
            RestartExhaust();

            // 아군 미사일까지 등록하면 우리 CIWS가 우리 미사일을 쏜다. 아군 미사일은 적 대공포 전용 목록에 따로 둔다.
            if (isThreat) TargetRegistry.Register(this);
            else if (!s_friendly.Contains(this)) s_friendly.Add(this);
        }

        public void OnDespawned()
        {
            if (s_salvo.Remove(this)) SalvoEnded?.Invoke(_salvoTarget);
            _salvoTarget = null; _topAttack = false;
            _boostLeft = 0f; _launchSmokeLeft = 0f; _smokeAccum = 0f;
            if (_scaled) { transform.localScale = _baseScale; _scaled = false; }
            _aswDelivery = false;
            _aswTorpedo = null;
            SetTarget(null);
            ReleaseClaim();
            TargetAllocator.ReleaseTarget(transform);   // 이 미사일을 노리던 요격탄들의 배정도 지운다
            if (exhaustSmoke != null) exhaustSmoke.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_nozzle != null) Game.View.CombatLights.Unregister(_nozzle);
            if (isThreat) TargetRegistry.Unregister(this);
            else s_friendly.Remove(this);
        }

        private static readonly System.Collections.Generic.List<Missile> s_friendly = new(32);

        /// <summary>날아가는 중인 아군 미사일·로켓. 적 보스의 대공포가 요격 표적으로 쓴다.</summary>
        public static System.Collections.Generic.IReadOnlyList<Missile> ActiveFriendly => s_friendly;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { s_friendly.Clear(); s_salvo.Clear(); SalvoEnded = null; LastTopDiveAngle = 0f; }
    }
}
