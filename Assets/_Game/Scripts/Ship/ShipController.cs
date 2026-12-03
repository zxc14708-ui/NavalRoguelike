using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Game.Core;
using Game.Data;
using Game.Combat;

namespace Game.Ship
{
    /// <summary>
    /// 플레이어 함선의 이동/선회와 Hull HP를 담당한다.
    /// 무기, 모듈, 탐지 로직은 전혀 알지 못한다.
    /// 함체가 자라면 콜라이더를 다시 만든다. 모듈 수로 느려지지 않으며 추진 지원만 속력·가속을 보강한다.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ShipController : MonoBehaviour, IDamageable, ITargetable
    {
        // --- 표적(아군 진영 수상함). 적이 등록소에서 플레이어 쪽(기함·아군 호위함)을 찾을 수 있게 등록한다.
        //     플레이어 무기·센서·UI는 TargetRegistry.HostileTo(Player, …)만 보므로 자기 함을 노리지 않는다.
        public Transform Transform => transform;
        public TargetKind Kind => TargetKind.Surface;
        public bool IsRevealed => true;
        public CombatFaction Faction => CombatFaction.Player;

        [Header("Config")]
        [SerializeField] private ShipConfig config;

        [Header("Refs")]
        [SerializeField] private ShipGrid grid;
        [SerializeField] private ShipSystems systems;
        [SerializeField] private DamageResolver damageResolver;

        private Rigidbody _rb;
        private BoxCollider _collider;
        private Vector2 _moveInput;
        private float _currentSpeed;

        // 조함 상태: 기관 전령기 단계, 타각(-1 좌 ~ 1 우), 실제 선회율(도/초)
        private int _engineOrder = -1;          // EngineOrders 인덱스. -1이면 아직 정하지 않음(정지로 시작)
        private float _rudder;
        private float _yawRate;
        private bool _gearUpHeld, _gearDownHeld;

        public float HullHp { get; private set; }
        public float HullMaxHp { get; private set; }
        public float CurrentSpeed => _currentSpeed;

        /// <summary>1 m/s = 1.943844노트. 게임 1단위 = 1m.</summary>
        public const float KnotsPerMetersPerSecond = 1.943844f;
        public static float ToKnots(float metersPerSecond) => metersPerSecond * KnotsPerMetersPerSecond;
        public ShipGrid Grid => grid;
        public ShipSystems Systems => systems;
        public bool IsAlive => HullHp > 0f;

        // --- HUD 표시용: 기관 전령기 출력(-1 후진 ~ 1 전진), 타각(-1 좌 ~ 1 우), 기준 최고속력
        public float ThrottleInput => OrderedThrottle;
        public float RudderInput => _rudder;
        /// <summary>현재 타각(도, 음수 = 좌현).</summary>
        public float RudderAngle => _rudder * (config != null ? config.MaxRudderAngle : 35f);
        public float MaxRudderAngle => config != null ? config.MaxRudderAngle : 35f;
        /// <summary>실제 선회율(도/초, 음수 = 좌현).</summary>
        public float YawRate => _yawRate;
        public int EngineOrderIndex => EnsureOrder();

        private float OrderedThrottle
        {
            get
            {
                if (config == null) return 0f;
                var orders = config.EngineOrders;
                return orders[Mathf.Clamp(EnsureOrder(), 0, orders.Length - 1)];
            }
        }

        /// <summary>처음에는 정지(0에 가장 가까운 단계)로 둔다.</summary>
        private int EnsureOrder()
        {
            if (_engineOrder >= 0 || config == null) return Mathf.Max(0, _engineOrder);
            var orders = config.EngineOrders;
            int best = 0;
            for (int i = 1; i < orders.Length; i++)
                if (Mathf.Abs(orders[i]) < Mathf.Abs(orders[best])) best = i;
            _engineOrder = best;
            return best;
        }

        /// <summary>기관 전령기를 한 칸 올리거나(+1) 내린다(-1).</summary>
        public void ShiftEngineOrder(int delta)
        {
            if (config == null) return;
            int max = config.EngineOrders.Length - 1;
            _engineOrder = Mathf.Clamp(EnsureOrder() + delta, 0, max);
        }

        /// <summary>개발·검증용: 전령기 단계를 출력 값으로 맞춘다(가장 가까운 단계).</summary>
        public void SetEngineOrder(float throttle)
        {
            if (config == null) return;
            var orders = config.EngineOrders;
            int best = 0;
            for (int i = 1; i < orders.Length; i++)
                if (Mathf.Abs(orders[i] - throttle) < Mathf.Abs(orders[best] - throttle)) best = i;
            _engineOrder = best;
        }

        /// <summary>개발·검증용: 타 입력을 대신 넣는다(null이면 해제).</summary>
        [System.NonSerialized] public float? DevRudderOverride;

        /// <summary>
        /// 자동 조함(우클릭 항로, <see cref="ShipAutopilot"/>)이 원하는 타각(-1 좌 ~ 1 우, null이면 해제).
        /// 손으로 조타할 때처럼 타각이 서서히 돌아가므로 배의 움직임은 수동 조함과 같다. 수동 조타 입력이 언제나 우선한다.
        /// </summary>
        [System.NonSerialized] public float? AutoRudder;

        /// <summary>플레이어가 조함 키(전령기·조타·타 중앙, 게임패드 스틱)를 눌렀다 — 자동 조함이 해제에 쓴다.</summary>
        public event System.Action ManualHelm;

        public ShipConfig Config => config;
        /// <summary>함종 수치(WWII 패치 C1). null이면 ShipConfig 그대로(현대).</summary>
        public HullProfile Hull => _hull;
        private HullProfile _hull;
        /// <summary>기준 최고속력(성장 카드와 추진 지원 반영, 일시 전속 배율 제외).</summary>
        public float BaseMaxSpeed => (_hull != null ? _hull.MaxSpeed : config != null ? config.BaseMaxSpeed : 1f) * Game.Modules.RunUpgrades.SpeedMultiplier
            * (systems != null ? systems.SpeedMultiplier : 1f) * ShipClassTraits.Speed;   // 함급 고정 배율(2026-12-03)
        /// <summary>최대 타각 선회율(°/초, 전속 배율 제외). 함급 고정 배율 포함.</summary>
        public float BaseTurnRate => (_hull != null ? _hull.TurnRate : config != null ? config.BaseTurnRateDegPerSec : 20f) * ShipClassTraits.Turn;
        /// <summary>함종 장갑: 받는 피해를 이 비율만큼 줄인다(DamageResolver).</summary>
        public float HullArmor => _hull != null ? _hull.Armor : 0f;
        private float Acceleration => _hull != null ? _hull.Acceleration : config.Acceleration;
        private float Deceleration => _hull != null ? _hull.Deceleration : config.Deceleration;
        private float TurnResponseTime => _hull != null ? _hull.TurnResponseTime : config.TurnResponseTime;

        /// <summary>
        /// 함종 수치를 적용한다(출항 전 시작 함정 선택 — ShipInitializer). 선체 최대치는 함종 기준 × 성장 배율, 선체는 가득.
        /// null이면 ShipConfig로 돌린다.
        /// </summary>
        public void ApplyHull(HullProfile hull)
        {
            _hull = hull;
            if (config == null) return;
            HullMaxHp = (hull != null ? hull.HullHp : config.HullMaxHp) * ShipClassTraits.Hull * _hullMultiplier;   // 함급 고정 배율(2026-12-03)
            HullHp = HullMaxHp;
            GameEvents.RaiseHullHpChanged(HullHp, HullMaxHp);
        }
        public float ReverseSpeedRatio => config != null ? config.ReverseSpeedRatio : 0.5f;

        /// <summary>마지막으로 선체가 피해를 받은 시각. 손상 통제가 교전 중 수리를 줄이는 데 쓴다.</summary>
        public float LastHullDamageTime { get; private set; } = -999f;

        /// <summary>이 속력(m/s)보다 빠르게 섬에 부딪히면 선체 피해.</summary>
        private const float GroundingDamageSpeed = 3f;
        private const float GroundingDamagePerSpeed = 1.5f;
        private float _lastGrounding = -999f;
        private float _lastBoundaryWarning = -999f;

        /// <summary>지금 섬에 닿아 있는가(좌초).</summary>
        public bool IsAground { get; private set; }

        private float _flankUntil;
        private float _flankMultiplier = 1f;

        /// <summary>전속 중인가.</summary>
        public bool IsFlanking => Time.time < _flankUntil;

        /// <summary>받는 피해 배율(1 = 그대로). 잠깐 줄이는 스킬이 쓴다(예전 강습함 돌격 기동 — 지금은 쓰는 곳 없음)(DamageResolver가 곱한다).</summary>
        public float IncomingDamageScale { get; set; } = 1f;

        /// <summary>
        /// 받는 피해를 한 번 더 거르는 장치(2026-11-22 응급 차폐 장갑). DamageResolver가 감쇠(손상 통제·장갑)를 적용한 뒤 부른다.
        /// 큰 한 방을 보고 스스로 켜지는 보호막처럼, 이번 한 방의 크기를 보고 줄인 값을 돌려준다.
        /// </summary>
        public interface IIncomingDamageFilter { float Filter(ShipController ship, in DamageInfo info, float amount); }
        private readonly List<IIncomingDamageFilter> _damageFilters = new();
        public void AddDamageFilter(IIncomingDamageFilter f) { if (f != null && !_damageFilters.Contains(f)) _damageFilters.Add(f); }
        public void RemoveDamageFilter(IIncomingDamageFilter f) => _damageFilters.Remove(f);
        public float FilterIncoming(in DamageInfo info, float amount)
        {
            for (int i = _damageFilters.Count - 1; i >= 0; i--)
            {
                var f = _damageFilters[i];
                if (f == null || (f is Object o && o == null)) { _damageFilters.RemoveAt(i); continue; }
                amount = f.Filter(this, info, amount);
            }
            return amount;
        }

        /// <summary>전속: 잠시 최고속력·가속·선회를 올린다. 스로틀은 여전히 플레이어가 잡는다.</summary>
        // 속력 강화(오버드라이브 등, 2026-11-20): 전속과 따로 — 둘이 겹치면 큰 쪽(곱하지 않음). 전속이 먼저 끝나도 남은 강화는 그대로.
        private float _boostUntil, _boostMultiplier = 1f;
        public bool IsSpeedBoosted => Time.time < _boostUntil;
        // 속력 저하(오버드라이브 뒤 과열 등): 강화 · 전속에 곱한다
        private float _slowUntil, _slowMultiplier = 1f;
        public bool IsSpeedPenalized => Time.time < _slowUntil;
        /// <summary>침수로 줄어든 최고속력 배율(1 = 그대로). ShipFlooding이 정한다.</summary>
        public float FloodSpeedMultiplier { get; set; } = 1f;
        public void BeginSpeedPenalty(float speedMultiplier, float duration)
        {
            _slowMultiplier = Mathf.Clamp(speedMultiplier, 0.1f, 1f);
            _slowUntil = Time.time + Mathf.Max(0f, duration);
        }
        public void BeginSpeedBoost(float speedMultiplier, float duration)
        {
            _boostMultiplier = Mathf.Max(1f, speedMultiplier);
            _boostUntil = Time.time + Mathf.Max(0f, duration);
        }

        public void BeginFlank(float speedMultiplier, float duration)
        {
            _flankMultiplier = Mathf.Max(1f, speedMultiplier);
            _flankUntil = Time.time + Mathf.Max(0f, duration);
        }

        private void Awake()
        {
            _rb = GetComponent<Rigidbody>();
            _rb.useGravity = false;

            // 함선 이동은 물리 시뮬레이션이 아니라 직접 제어다.
            // 동적 리지드바디로 두면 솔버가 끼어들거나 슬립 상태에 빠져 MovePosition이 무시될 수 있다.
            _rb.isKinematic = true;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.constraints = RigidbodyConstraints.FreezePositionY |
                              RigidbodyConstraints.FreezeRotationX |
                              RigidbodyConstraints.FreezeRotationZ;

            _collider = GetComponent<BoxCollider>();

            if (config == null) { Debug.LogError("[ShipController] ShipConfig 미할당.", this); return; }
            HullMaxHp = config.HullMaxHp;
            HullHp = HullMaxHp;
        }

        private void OnEnable()
        {
            GameEvents.ModuleInstalled += OnModuleChanged;
            GameEvents.ModuleRemoved += OnModuleChanged;
            TargetRegistry.Register(this);
            Game.Modules.RunUpgrades.Changed += ApplyHullBonus;
            ApplyHullBonus();
        }

        /// <summary>
        /// 성장 카드 "선체 강화": 최대치를 (1+보너스)배로 바꾸고 늘어난 만큼 선체도 채운다.
        /// 지금 값에서 상대적으로 바꾸므로(이전 배율로 나누고 새 배율을 곱함) 다른 곳에서 최대치를 바꿔 두었어도 덮어쓰지 않는다.
        /// </summary>
        private void ApplyHullBonus()
        {
            float want = Game.Modules.RunUpgrades.HullMultiplier;
            if (Mathf.Approximately(want, _hullMultiplier)) return;
            float oldMax = HullMaxHp;
            HullMaxHp *= want / _hullMultiplier;
            _hullMultiplier = want;
            if (IsAlive && HullMaxHp > oldMax) HullHp += HullMaxHp - oldMax;
            HullHp = Mathf.Min(HullHp, HullMaxHp);
            GameEvents.RaiseHullHpChanged(HullHp, HullMaxHp);
        }

        private float _hullMultiplier = 1f;

        private void OnDisable()
        {
            GameEvents.ModuleInstalled -= OnModuleChanged;
            GameEvents.ModuleRemoved -= OnModuleChanged;
            Game.Modules.RunUpgrades.Changed -= ApplyHullBonus;
            TargetRegistry.Unregister(this);
        }

        private void OnModuleChanged(Game.Modules.ModuleInstance _) => RebuildCollider();

        /// <summary>
        /// 함체가 자라면 피격 판정도 같이 커져야 한다.
        /// 커진 만큼 맞기 쉬워지는 것이 무게에 대한 또 하나의 대가다.
        /// </summary>
        private void RebuildCollider()
        {
            if (_collider == null || grid == null) return;

            grid.GetExtent(out var min, out var max);

            float cell = grid.CellSize;
            float length = (max.X - min.X + 1) * cell;
            float beam = (max.Z - min.Z + 1) * cell;

            _collider.size = new Vector3(beam, 2f, length);
            _collider.center = new Vector3((min.Z + max.Z) * 0.5f * cell, 0f,
                                           (min.X + max.X) * 0.5f * cell);
        }

        private void Start()
        {
            Game.View.ShipWake.Ensure(gameObject);   // 지나간 자리의 물살·뱃머리 물보라
            ShipAutopilot.Ensure(this);              // 우클릭 항로(자동 조함)
            SignatureSkill.Ensure(this);             // 함정 고유 스킬[T](2026-10-11)
            if (!Game.Core.Ruleset.IsWw2) FlareSkill.Ensure(this);   // 조명탄[B](2026-11-19 낮과 밤) — 현대 판만
            Game.View.NavLights.Ensure(gameObject);       // 밤 항해등(2026-11-19)
            Game.View.Searchlight.Ensure(gameObject);     // 밤 탐조등 — 반잠수정을 드러낸다
            Game.View.HelmGuide.Ensure(this);             // 타륜 표시(2026-11-22) — 타각 · 예상 항적, 설정 › 조함
            Game.View.FunnelSmoke.Ensure(gameObject, () => Mathf.Abs(ThrottleInput));   // 연돌 연기(기관 명령만큼)
            GameEvents.RaiseHullHpChanged(HullHp, HullMaxHp);
            RebuildCollider();
        }

        private void Update()
        {
            _moveInput = ReadMoveInput();
            if (Time.timeScale <= 0f || config == null) return;   // 정비·일시정지 중에는 조함 입력을 받지 않는다

            // W/S(또는 스틱 위아래)는 누를 때마다 전령기를 한 칸씩 옮긴다. 떼도 출력은 유지된다.
            bool up = _moveInput.y > 0.5f, down = _moveInput.y < -0.5f;
            if ((up && !_gearUpHeld) || (down && !_gearDownHeld) || Mathf.Abs(_moveInput.x) > 0.2f ||
                GameSettings.Pressed(NavalControl.CenterRudder))
                ManualHelm?.Invoke();
            if (up && !_gearUpHeld) ShiftEngineOrder(+1);
            if (down && !_gearDownHeld) ShiftEngineOrder(-1);
            _gearUpHeld = up;
            _gearDownHeld = down;

            // X: 타 중앙
            if (GameSettings.Pressed(NavalControl.CenterRudder) && DevRudderOverride == null) _rudder = 0f;
        }

        /// <summary>
        /// 이동 입력을 읽는다.
        /// 키보드는 사용자 지정 키, 게임패드는 왼쪽 스틱으로 읽는다.
        /// </summary>
        private Vector2 ReadMoveInput()
        {
            Vector2 k = Vector2.zero;
            if (GameSettings.Held(NavalControl.ThrottleUp)) k.y += 1f;
            if (GameSettings.Held(NavalControl.ThrottleDown)) k.y -= 1f;
            if (GameSettings.Held(NavalControl.RudderRight)) k.x += 1f;
            if (GameSettings.Held(NavalControl.RudderLeft)) k.x -= 1f;

            if (k.sqrMagnitude < 0.0001f)
            {
                var gp = Gamepad.current;
                if (gp != null) k = gp.leftStick.ReadValue();
            }

            return Vector2.ClampMagnitude(k, 1f);
        }

        private void FixedUpdate()
        {
            if (config == null || !IsAlive) return;

            float dt = Time.fixedDeltaTime;

            // 배는 입력 방향으로 곧장 가지 않는다.
            //   W/S = 기관 전령기(단계, 떼도 유지), A/D = 조타(타각이 서서히 돌아감), 이동은 언제나 선수 방향.
            //   선회율은 타각을 따라 늦게 붙고, 타를 풀어도 한동안 계속 돈다. 크게 돌면 속력을 잃는다.
            float throttle = OrderedThrottle;
            UpdateRudder(dt);
            StepHelm(throttle, _rudder, ref _currentSpeed, ref _yawRate, dt);
            if (Mathf.Abs(_yawRate) > 0.001f)
                _rb.MoveRotation(_rb.rotation * Quaternion.Euler(0f, _yawRate * dt, 0f));

            // 회전을 반영한 최신 선수 방향으로 전진/후진한다
            Vector3 forward = _rb.rotation * Vector3.forward;
            Vector3 next = _rb.position + forward * (_currentSpeed * dt);

            // 섬: 함체가 박히면 밖으로 밀어내고 속력을 잃는다. 빠르게 부딪히면 선체 피해(좌초).
            if (_collider != null && Game.World.Islands.ResolveOverlap(_collider, ref next, _rb.rotation, out Vector3 shore))
            {
                float into = Mathf.Max(0f, -Vector3.Dot(forward * _currentSpeed, shore));
                if (into > GroundingDamageSpeed && Time.time - _lastGrounding > 1f)
                {
                    _lastGrounding = Time.time;
                    float damage = (into - GroundingDamageSpeed) * GroundingDamagePerSpeed;
                    ApplyHullDamage(damage, "섬에 좌초", hostile: false);
                    AudioManager.Play(SfxId.HullHitCollision, next, Mathf.Clamp01(0.5f + into * 0.08f));   // 좌초: 충돌음(세게 박을수록 크게)
                    CombatLog.Add("좌초", $"섬에 충돌 {into:0.0} m/s → 선체 {damage:0.#}");
                }
                _currentSpeed *= 0.35f;
                IsAground = true;
            }
            else IsAground = false;

            // 모래톱(내해, 2026-11-16): 얕은 물에서는 최고 속력의 55%까지만
            if (Game.World.Islands.InSandbar(next))
            {
                float cap = BaseMaxSpeed * 0.55f;
                if (Mathf.Abs(_currentSpeed) > cap) _currentSpeed = Mathf.MoveTowards(_currentSpeed, Mathf.Sign(_currentSpeed) * cap, BaseMaxSpeed * 1.2f * dt);
                if (Time.time - _lastSandbarWarning > 8f)
                {
                    _lastSandbarWarning = Time.time;
                    GameEvents.RaiseBanner("모래톱 — 얕은 물에서는 속력이 줄어듭니다");
                }
            }

            // 좁은 수로(점검 K04): 양안 너머로는 나갈 수 없다(보이지 않는 경계 — 기슭 콜라이더 사이로 새어 나가도 막는다)
            if (Game.World.SeaRegion.ClampToChannel(ref next, -2f))
            {
                _currentSpeed *= 0.5f;
                if (Time.time - _lastBoundaryWarning > 6f)
                {
                    _lastBoundaryWarning = Time.time;
                    GameEvents.RaiseBanner("수로 경계 — 양안 너머로는 나갈 수 없습니다");
                }
            }

            _rb.MovePosition(next);
            GameEvents.RaiseSpeedChanged(_currentSpeed);
        }

        /// <summary>
        /// 한 스텝의 속력·선회율 변화. 실제 이동(FixedUpdate)과 자동 조함의 예상 항로 계산이 같은 식을 쓴다.
        /// </summary>
        public void StepHelm(float throttle, float rudder, ref float speed, ref float yawRate, float dt)
        {
            if (config == null) return;
            float maxSpeed = BaseMaxSpeed;
            float turnRate = BaseTurnRate;
            float accelBoost = 1f;
            float boost = Mathf.Max(IsFlanking ? _flankMultiplier : 1f, IsSpeedBoosted ? _boostMultiplier : 1f);
            if (boost > 1f)
            {
                maxSpeed *= boost;
                turnRate *= 1.25f;
                accelBoost = boost * 1.5f;
            }
            if (IsSpeedPenalized) maxSpeed *= _slowMultiplier;
            maxSpeed *= FloodSpeedMultiplier;   // 침수(2026-11-21 손상 통제 1단계, ShipFlooding)

            // --- 기관: 전령기 출력까지 가감속. 후진은 전진보다 느리다. 선회 중에는 속력을 조금 잃는다.
            float maxReverse = maxSpeed * config.ReverseSpeedRatio;
            float targetSpeed = throttle >= 0f ? throttle * maxSpeed : throttle * maxReverse;
            targetSpeed *= 1f - config.TurnSpeedLoss * Mathf.Clamp01(Mathf.Abs(yawRate) / Mathf.Max(1f, turnRate));
            bool speedingUp = Mathf.Abs(targetSpeed) > Mathf.Abs(speed) && Mathf.Sign(targetSpeed) == Mathf.Sign(speed == 0f ? targetSpeed : speed);
            float accel = speedingUp ? Acceleration * accelBoost * (systems != null ? systems.AccelerationMultiplier : 1f) : Deceleration;
            speed = Mathf.MoveTowards(speed, targetSpeed, accel * dt);

            // --- 타: 물이 흐를 때만 듣는다. 정지 상태에서는 제자리 선회가 되지 않는다.
            float fullEffectSpeed = maxSpeed * config.RudderFullEffectSpeedRatio;
            float effectiveness = fullEffectSpeed > 0.01f
                ? Mathf.Clamp01(Mathf.Abs(speed) / fullEffectSpeed)
                : 0f;
            effectiveness = Mathf.Max(effectiveness, config.MinRudderEffect);

            // 후진 중에는 선미가 먼저 돌아가므로 타 효과가 반대로 나타난다
            float direction = speed < -0.01f ? -1f : 1f;
            float targetYaw = rudder * turnRate * effectiveness * direction;

            // 선회율은 타각을 곧바로 따르지 않는다(선체 관성)
            float response = 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, TurnResponseTime));
            yawRate = Mathf.Lerp(yawRate, targetYaw, response);
        }

        /// <summary>타각이 이 시간(dt) 동안 움직일 수 있는 양(-1~1 기준).</summary>
        public float RudderStep(float dt) => config != null ? dt / Mathf.Max(0.05f, config.RudderShiftTime) : 0f;

        /// <summary>
        /// A/D를 누르는 동안 타각이 최대 타각 쪽으로 서서히 돌아간다(중앙 → 최대 rudderShiftTime초).
        /// 떼면 설정에 따라 그 자리에 남거나 중앙으로 돌아간다. X는 중앙.
        /// </summary>
        private void UpdateRudder(float dt)
        {
            float step = dt / Mathf.Max(0.05f, config.RudderShiftTime);
            if (DevRudderOverride.HasValue)
            {
                _rudder = Mathf.MoveTowards(_rudder, Mathf.Clamp(DevRudderOverride.Value, -1f, 1f), step);
                return;
            }

            float helm = _moveInput.x;
            if (Mathf.Abs(helm) > 0.2f)
                _rudder = Mathf.MoveTowards(_rudder, Mathf.Sign(helm), step * Mathf.Abs(helm));
            else if (AutoRudder.HasValue)
                _rudder = Mathf.MoveTowards(_rudder, Mathf.Clamp(AutoRudder.Value, -1f, 1f), step);
            else if (!config.RudderHoldsPosition)
                _rudder = Mathf.MoveTowards(_rudder, 0f, step);
        }

        /// <summary>
        /// 기함 피격음(2026-11-15): 무기 종류별로 다른 소리. 같은 "Gun"이라도 한 발 피해가 크면(76mm급 포탄 9~13) 포탄,
        /// 작으면(기관포·기총 1~3) 기관포탄. 유폭은 포탄 폭발과 같은 소리.
        /// </summary>
        public const float ShellHitDamage = 6f;
        public static SfxId HitSound(in DamageInfo info) => info.Source switch
        {
            DamageSource.Missile => SfxId.HullHitMissile,
            DamageSource.Torpedo => SfxId.HullHitTorpedo,
            DamageSource.Collision => SfxId.HullHitCollision,
            DamageSource.CookOff => SfxId.HullHitShell,
            _ => info.Amount >= ShellHitDamage ? SfxId.HullHitShell : SfxId.HullHitGun,
        };

        /// <summary>충돌 지점을 아는 피해. 실제 분배는 DamageResolver가 수행한다.</summary>
        public void TakeDamage(in DamageInfo info)
        {
            if (!IsAlive) return;

            AudioManager.Play(HitSound(info), info.HitPoint);

            // WWII 판은 적 공격이 단 이름(뇌격기 어뢰·급강하 폭탄·순양함 주포)을 원인으로 쓴다. 현대 판은 예전 그대로(종류별 이름)
            _cause = Game.Core.Ruleset.IsWw2 && !string.IsNullOrEmpty(info.Tag) ? info.Tag : CauseName(info.Source);
            if (damageResolver != null) damageResolver.Resolve(info);
            else ApplyHullDamage(info.Amount);   // 방어 코드: 리졸버가 없으면 선체가 전부 받는다
            _cause = null;
        }

        // ---- 패배 원인(결과 화면): 선체를 깎은 피해를 출처별로 모은다
        private string _cause;
        private readonly Dictionary<string, float> _hullDamageByCause = new();

        /// <summary>마지막으로 선체를 깎은 피해의 출처(격침 원인).</summary>
        public string LastHullDamageCause { get; private set; }

        /// <summary>출처별 선체 피해(검증·결과 분석).</summary>
        public IReadOnlyDictionary<string, float> HullDamageByCause => _hullDamageByCause;

        /// <summary>이번 판에 선체를 가장 많이 깎은 출처와 그 비율(0~1). 피해가 없으면 null.</summary>
        public (string cause, float share) TopHullDamageCause()
        {
            string best = null;
            float bestAmount = 0f, total = 0f;
            foreach (var kv in _hullDamageByCause)
            {
                total += kv.Value;
                if (kv.Value > bestAmount) { bestAmount = kv.Value; best = kv.Key; }
            }
            return (best, total > 0f ? bestAmount / total : 0f);
        }

        private static string CauseName(DamageSource source) => source switch
        {
            DamageSource.Gun => "적 함포·기총 사격",
            DamageSource.Missile => "미사일·자폭 공격",
            DamageSource.Torpedo => "어뢰·기뢰 수중 폭발",
            DamageSource.CookOff => "탄약고 유폭",
            _ => "충돌",
        };

        /// <summary>저장 불러오기: 선체를 최대치의 이 비율로 맞춘다(피해·수리 기록 없이).</summary>
        public void RestoreHull(float fraction)
        {
            HullHp = Mathf.Clamp(HullMaxHp * Mathf.Clamp01(fraction), 1f, HullMaxHp);
            GameEvents.RaiseHullHpChanged(HullHp, HullMaxHp);
        }

        /// <summary>수리반이 선체를 회복시킨다. 최대치를 넘지 않는다.</summary>
        public void RepairHull(float amount)
        {
            if (amount <= 0f || !IsAlive) return;
            if (HullHp >= HullMaxHp) return;

            HullHp = Mathf.Min(HullMaxHp, HullHp + amount);
            GameEvents.RaiseHullHpChanged(HullHp, HullMaxHp);
        }

        /// <summary>DamageResolver가 모듈 몫을 뗀 뒤 남은 선체 피해를 적용한다. cause가 없으면 지금 처리 중인 피해의 출처.</summary>
        private float _lastSandbarWarning = -99f;

        /// <param name="hostile">
        /// 적의 공격인가(2026-11-21 Codex 점검): 화재 · 침몰 진행 · 유폭 · 좌초 · 기름띠처럼 스스로 입는 피해는 false —
        /// "최근 피격 시각"(LastHullDamageTime — 손상 통제반이 교전 중 느려지는 기준)을 갱신하지 않는다. 예전에는 불의 선체 피해가 이 시각을
        /// 계속 갱신해, 적의 공격이 끊겨도 진화가 절반 속도로 묶였다.
        /// </param>
        public void ApplyHullDamage(float amount, string cause = null, bool hostile = true)
        {
            if (amount <= 0f || !IsAlive) return;

            cause ??= _cause ?? "기타 피해";
            LastHullDamageCause = cause;
            _hullDamageByCause.TryGetValue(cause, out float sum);
            _hullDamageByCause[cause] = sum + Mathf.Min(amount, HullHp);
            HullHp = Mathf.Max(0f, HullHp - amount);
            if (hostile) LastHullDamageTime = Time.time;
            GameEvents.RaiseHullHpChanged(HullHp, HullMaxHp);

            if (HullHp <= 0f && GameManager.Instance != null) GameManager.Instance.TriggerGameOver();
        }
    }
}
