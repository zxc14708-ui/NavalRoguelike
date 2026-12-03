using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Game.Core;
using Game.Combat;

namespace Game.Enemies
{
    /// <summary>
    /// 4스테이지(1챕터 최종) 보스: 룬급 미사일 위그선(2026-11-16, Codex Stage4Ekranoplan_v1 `ENE_Boss4_Lun`).
    /// 다른 보스처럼 기함 둘레를 돌지 않고 **지나가는 순간에만** 싸울 수 있다.
    ///
    ///   1 고속 통과(100~65%)  수면에 붉은 통과선 예고 → 가로지르며 공격 → 지나간 뒤 꼬리 기관포. 크게 돌아 다시 온다
    ///     통과마다 공격이 바뀐다(2026-11-20): 미사일 통과(모스킷) → 폭격 통과(기함 위를 지나며 진로를 따라 폭탄 투하, 착탄 경고 원)
    ///     → 로켓 통과(기함 둘레에 무유도 로켓 일제사격, 착탄 경고 원). 멀리 돌 때는 원거리 대함 미사일 일제사격(모스킷 탄수와 별도).
    ///   2 재장전 착수(65~35%) 6발을 다 쓰면 보급 바지선 옆에 내려앉아 재장전(rearmSeconds) — 그동안 수상 표적 · 피해 1.5배
    ///   3 최후의 돌격(35~12%) 더 자주 통과, 남은 발사관 전탄 일제사격, 스치면 제트 후류 피해
    ///   4 추락 활주(12~0% 또는 엔진 5기 이상 파괴) 더는 뜨지 못한다. 수면을 달리며 예고 뒤 들이받고, 남은 발사관을 연달아 쏜다
    ///
    /// 부위(BossParts): 엔진 8(좌4 · 우4 — 부술수록 느려지고 5기부터 못 뜬다) · 발사관 3쌍(쌍마다 2발) · 꼬리 기관포탑 · 기수 레이더(부서지면 통과가 멀리 빗나감).
    /// 날 때는 수면 비행체(WigEnemy) — 대공 무기와 대함 유도탄이 통하고, 내려앉으면 수상 표적이다.
    /// 소켓은 실행 중에 이름으로 찾는다(프리팹에는 탄 · 효과만).
    ///
    /// 2026-12-01 보완(Codex 11-26 제안 4단계 — 사용자: 둘 다):
    ///   - 통과 뒤 엔진 노출: 기함 옆을 지나는 순간부터 EngineWindowSeconds(3초) 동안 기함 쪽(선회 안쪽) 엔진이 금색으로 열린다 —
    ///     그 엔진에 맞은 피해 1.5배 · 그 반경 안이면 먼저 맞음 · 우리 무장이 그쪽을 겨눔(IAimPointProvider). 엔진 5기를 부수면 추락이라 통과마다 노릴 거리.
    ///   - 보급 바지선 미리 막기: 재장전 단계(65%)에 들어서면 바지선(RearmBarge, 체력 240)이 바로 나타난다. 미리 부수면 더는 재장전하지 못하고
    ///     (모스킷 통과 → 폭격 통과), 내려앉는 1.5배 기회도 사라진다. 재장전 중에 부수면 그 자리에서 이수.
    /// </summary>
    public class LunBoss : WigEnemy, IBossTelegraph, IBossParts, IAimPointProvider, IWeakPointWindow
    {
        public const float EngineWindowSeconds = 3f, ExposedEngineBonus = 1.5f;
        private enum State { Extend, Pass, ToBarge, Land, Rearm, TakeOff, Taxi, ChargeWarn, Charge }
        /// <summary>통과 공격 종류(2026-11-20).</summary>
        public enum PassKind { Missile, Bomb, Rocket }
        private static readonly PassKind[] NormalCycle = { PassKind.Missile, PassKind.Bomb, PassKind.Rocket };
        private static readonly PassKind[] AssaultCycle = { PassKind.Missile, PassKind.Bomb, PassKind.Missile, PassKind.Rocket };

        [Header("Phases (체력 비율)")]
        [SerializeField, Range(0f, 1f)] private float rearmPhaseAt = 0.65f;
        [SerializeField, Range(0f, 1f)] private float assaultPhaseAt = 0.35f;
        [SerializeField, Range(0f, 1f)] private float crashPhaseAt = 0.12f;

        [Header("Pass")]
        [SerializeField] private float passSpeed = 34f;
        [Tooltip("기함 옆을 이만큼 비켜 지난다")]
        [SerializeField] private float passOffset = 15f;
        [SerializeField] private float runIn = 95f;
        [SerializeField] private float runOut = 70f;
        [SerializeField] private float[] passInterval = { 6f, 5f, 3f };
        [SerializeField] private float warnSeconds = 1.6f;
        [SerializeField] private float fireRange = 62f;
        [SerializeField] private int[] missilesPerPass = { 2, 2, 6 };
        [SerializeField] private float missileSpacing = 0.3f;
        [SerializeField] private float jetWashRadius = 12f;
        [SerializeField] private float jetWashDamage = 5f;

        [Header("Tail gun")]
        [SerializeField] private GameObject gunProjectilePrefab;
        [SerializeField] private float tailRange = 42f;
        [SerializeField] private int tailBurst = 6;
        [SerializeField] private float tailShotInterval = 0.11f;
        [SerializeField] private float tailCooldown = 1.3f;
        [SerializeField] private float tailDamage = 2.5f;
        [SerializeField] private float tailSpeed = 55f;

        [Header("Rearm")]
        [SerializeField] private float bargeDistance = 60f;
        [SerializeField] private float landSeconds = 2.2f;
        [SerializeField] private float rearmSeconds = 10f;
        [SerializeField] private float landedDamageBonus = 1.5f;

        [Header("Crash run")]
        [SerializeField] private float taxiSpeed = 12f;
        [SerializeField] private float chargeSpeed = 30f;
        [SerializeField] private float chargeInterval = 7f;
        [SerializeField] private float chargeWarn = 1.4f;
        [SerializeField] private float chargeSeconds = 2.6f;
        [SerializeField] private float ramRadius = 6.5f;
        [SerializeField] private float ramDamage = 28f;
        [SerializeField] private float crashSalvoInterval = 5f;
        [SerializeField] private int enginesToGround = 5;

        [Header("Strike runs (2026-11-20)")]
        [Tooltip("폭탄(착탄 경고 원이 뜨는 포탄 — PRJ_LunBomb, 2026-11-21 Codex 모델)")]
        [SerializeField] private GameObject bombPrefab;
        [Tooltip("무유도 로켓(PRJ_LunRocket, 2026-11-21 Codex 모델). 비면 폭탄 프리팹")]
        [SerializeField] private GameObject rocketPrefab;
        [SerializeField] private float bombDamage = 9f;
        [SerializeField] private float bombRadius = 5f;
        [Tooltip("폭탄 사이 간격(초) — 통과 속도 34m/s면 약 7m 간격")]
        [SerializeField] private float bombInterval = 0.2f;
        [Tooltip("떨어지는 시간(초) — 그동안 앞으로 날아가므로 착탄은 기체보다 앞")]
        [SerializeField] private float bombFall = 0.85f;
        [SerializeField] private int[] bombsPerPass = { 8, 9, 12 };
        [SerializeField] private float rocketDamage = 5f;
        [SerializeField] private float rocketRadius = 3.2f;
        [SerializeField] private float rocketSpeed = 48f;
        [Tooltip("기함(예측 위치) 둘레 이 반경 안에 흩뿌린다")]
        [SerializeField] private float rocketSpread = 10f;
        [SerializeField] private float rocketSpacing = 0.09f;
        [SerializeField] private int[] rocketsPerPass = { 10, 12, 16 };
        [Tooltip("원거리 대함 미사일(MIS_EnemyAsm) — 비어 있으면 모스킷")]
        [SerializeField] private GameObject standoffMissilePrefab;
        [SerializeField] private float[] standoffInterval = { 18f, 15f, 11f };
        [SerializeField] private int[] standoffMissiles = { 2, 3, 4 };
        [SerializeField] private float standoffMinRange = 70f;
        [SerializeField] private float standoffDamageScale = 0.6f;

        [Header("Effects")]
        [SerializeField] private GameObject muzzleFlash;

        // ---- 모델 소켓(이름으로 찾음)
        private sealed class Engine { public Transform Node, Fire; public BossParts.Part Part; public bool Port; }
        private sealed class Launcher
        {
            public Transform Pair; public BossParts.Part Part; public float Open;
            public readonly List<Transform> Points = new(), Hatches = new();
            public readonly List<Quaternion> HatchRest = new();
        }
        private readonly List<Engine> _engines = new();
        private readonly List<Launcher> _launchers = new();
        private readonly WeaponController _tail = new();
        private Transform _tailTurret, _radome, _mooring;
        private BossParts.Part _tailPart, _radomePart;
        private readonly BossParts _parts = new();
        private bool _bound;

        private State _state;
        private int _phase;
        private float _timer, _speedNow, _tailTimer, _crashSalvoTimer, _chargeTimer, _smokeDebt;
        private int _ammo, _tailRounds;
        private bool _firedThisPass, _washedThisPass, _rammedThisCharge;
        private Vector3 _passDir, _chargeDir;
        private float _side = 1f;
        private Transform _barge;
        private LineRenderer _line;
        private Game.Ship.ShipController _playerShip;
        private Collider _playerHull;
        private static Material s_lineMat;
        private PassKind _passKind;
        private PassKind? _forcedPass;
        private int _passIndex, _bombsLeft;
        private float _bombTimer, _standoffTimer;
        // 2026-12-01 보완
        private float _engineWindow;
        /// <summary>통과 뒤 엔진 노출 창 — 76mm 정밀 유도탄(2026-12-03).</summary>
        public bool WeakPointOpen => IsAlive && _engineWindow > 0f;
        private bool _exposedPort, _passedThisPass;
        private int _windowBanners;
        private RearmBarge _bargeTarget;
        private bool _bargeLost;
        private BossBroadsideFx _fx;

        public BossParts Parts => _parts;
        public string PhaseName => _phase switch { 0 => "고속 통과", 1 => "재장전 착수", 2 => "최후의 돌격", _ => "추락 활주" };
        public float[] PhaseThresholds => new[] { rearmPhaseAt, assaultPhaseAt, crashPhaseAt };
        public (string name, float seconds) NextAttack => _state switch
        {
            State.Extend when _bargeLost && _ammo <= 0 && PeekPassKind() == PassKind.Bomb => ("폭격 통과(바지선 없음)", Mathf.Max(0f, _timer)),
            State.Extend => (PeekPassKind() switch { PassKind.Bomb => "폭격 통과", PassKind.Rocket => "로켓 통과", _ => "미사일 통과" }, Mathf.Max(0f, _timer)),
            State.Pass => (_passKind switch
            {
                PassKind.Bomb => _bombsLeft > 0 ? "폭격 통과" : "꼬리 기관포",
                PassKind.Rocket => _firedThisPass ? "꼬리 기관포" : "로켓 일제사격",
                _ => _firedThisPass ? "꼬리 기관포" : "모스킷 미사일",
            }, 0f),
            State.ToBarge or State.Land => ("재장전 착수", 0f),
            State.Rearm => ("재장전(공격 기회)", Mathf.Max(0f, _timer)),
            State.TakeOff => ("이수", 0f),
            State.ChargeWarn => ("돌진", Mathf.Max(0f, _timer)),
            State.Charge => ("돌진", 0f),
            _ => ("돌진 준비", Mathf.Max(0f, _chargeTimer)),
        };

        // ---- 검증용
        public int DevPasses { get; private set; }
        public int DevMissiles { get; private set; }
        public int DevTailShots { get; private set; }
        public int DevRearms { get; private set; }
        public int DevCharges { get; private set; }
        public int DevRams { get; private set; }
        public int DevBombs { get; private set; }
        public int DevRockets { get; private set; }
        public int DevStandoff { get; private set; }
        /// <summary>검증용: 이번 통과 공격 종류.</summary>
        public PassKind CurrentPass => _passKind;
        /// <summary>검증용: 다음 통과 공격을 정한다.</summary>
        public void DevForcePass(PassKind kind) => _forcedPass = kind;
        /// <summary>검증용: 원거리 대함 미사일을 곧 쏘게 한다.</summary>
        public void DevStandoffNow() => _standoffTimer = 0f;
        public int Phase => _phase;
        public int Ammo => _ammo;
        public int EnginesDown { get { int n = 0; foreach (var e in _engines) if (_parts.IsDestroyed(e.Part)) n++; return n; } }
        public int EngineCount => _engines.Count;
        public int LauncherCount => _launchers.Count;
        public string StateName => _state.ToString();
        public Transform Barge => _barge;
        /// <summary>보급 바지선 표적(재장전 단계부터).</summary>
        public RearmBarge BargeTarget => _bargeTarget;
        /// <summary>바지선이 격침돼 더는 재장전하지 못한다.</summary>
        public bool BargeLost => _bargeLost;
        /// <summary>통과 뒤 엔진 노출 창이 열려 있다 · 열린 쪽(true = 좌현).</summary>
        public bool EngineWindowOpen => _engineWindow > 0f;
        public bool ExposedSidePort => _exposedPort;
        public int DevEngineWindows { get; private set; }
        public int DevExposedEngineHits { get; private set; }
        /// <summary>검증용: 엔진 i가 좌현인가.</summary>
        public bool EngineIsPort(int i) => i >= 0 && i < _engines.Count && _engines[i].Port;
        /// <summary>검증용: 엔진 i의 위치.</summary>
        public Transform EngineNode(int i) => i >= 0 && i < _engines.Count ? _engines[i].Node : null;
        /// <summary>검증용: 엔진 i의 부위.</summary>
        public BossParts.Part EnginePart(int i) => i >= 0 && i < _engines.Count ? _engines[i].Part : null;
        /// <summary>검증용: 남은 미사일 수를 바꾼다(0이면 다음 통과 대신 재장전하러 간다).</summary>
        public void DevSetAmmo(int ammo) => _ammo = ammo;
        /// <summary>검증용: 곧바로 다음 통과를 시작하게 한다.</summary>
        public void DevSkipWait() { if (_state == State.Extend) _timer = 0f; }

        private bool Grounded => _phase >= 3;
        /// <summary>바지선 옆(우현 쪽 9m) — 바지선 위가 아니라 옆에 내려앉는다.</summary>
        private Vector3 BargeSlot => _barge != null ? _barge.position + _barge.right * 9f : transform.position;
        private int LaunchersAlive { get { int n = 0; foreach (var l in _launchers) if (!_parts.IsDestroyed(l.Part)) n++; return n; } }
        private float SpeedScale => Mathf.Clamp(1f - 0.05f * EnginesDown, 0.6f, 1f);

        public override void Setup(Game.Data.EnemyDefinition def, Transform player)
        {
            base.Setup(def, player);
            StopAllCoroutines();
            Bind();
            _playerShip = player != null ? player.GetComponent<Game.Ship.ShipController>() : null;
            _playerHull = player != null ? player.GetComponent<Collider>() : null;
            _passIndex = 0;
            _bombsLeft = 0;
            _standoffTimer = 9f;
            _forcedPass = null;
            _engineWindow = 0f;
            _passedThisPass = false;
            _windowBanners = 0;
            _bargeTarget = null;
            _bargeLost = false;
            DevEngineWindows = DevExposedEngineHits = 0;
            _phase = 0;
            _state = State.Extend;
            _timer = 1.5f;
            _speedNow = passSpeed;
            _ammo = 6;
            _tailTimer = 1f;
            _tailRounds = 0;
            _side = Random.value < 0.5f ? -1f : 1f;
            DevPasses = DevMissiles = DevTailShots = DevRearms = DevCharges = DevRams = DevBombs = DevRockets = DevStandoff = 0;
            foreach (var l in _launchers) l.Open = 0f;

            float maxHp = def != null ? def.MaxHp : 3600f;
            _parts.Clear();
            int p = 0, s = 0;
            foreach (var e in _engines)
            {
                e.Part = _parts.Add(e.Port ? $"엔진 좌{++p}" : $"엔진 우{++s}", "속력 감소", e.Node, 1.6f, maxHp * 0.025f, e.Node);
                if (e.Part != null) e.Part.Group = "엔진";
            }
            for (int i = 0; i < _launchers.Count; i++)
                _launchers[i].Part = _parts.Add($"발사관 {i + 1}", "일제사격 2발 감소", _launchers[i].Pair, 2.4f, maxHp * 0.06f, _launchers[i].Pair);
            _tailPart = _parts.Add("꼬리 기관포탑", "꼬리 사격 중지", _tailTurret, 2f, maxHp * 0.04f, _tailTurret);
            _radomePart = _parts.Add("기수 레이더", "통과가 멀리 빗나감", _radome, 2.2f, maxHp * 0.04f, _radome);
            HideLine();
            GameEvents.RaiseBossPhaseChanged("룬급 위그선 출현 — 수면에 붉은 통과선이 뜨면 화력을 모으십시오");
        }

        /// <summary>모델 소켓을 이름으로 찾는다. 좌 · 우는 이름이 아니라 실제 위치로 정한다.</summary>
        private void Bind()
        {
            if (_bound) { ResetPose(); return; }
            _bound = true;
            var all = GetComponentsInChildren<Transform>(true);
            Transform F(string n) { foreach (var t in all) if (t.name == n) return t; return null; }
            foreach (var side in new[] { "P", "S" })
                for (int i = 1; i <= 4; i++)
                {
                    var node = F($"Engine_{side}{i}");
                    if (node == null) continue;
                    _engines.Add(new Engine { Node = node, Fire = F($"EngineFire_{side}{i}") ?? node, Port = transform.InverseTransformPoint(node.position).x < 0f });
                }
            for (int i = 1; i <= 3; i++)
            {
                var pair = F($"LauncherPair_0{i}");
                if (pair == null) continue;
                var l = new Launcher { Pair = pair };
                foreach (var lr in new[] { "L", "R" })
                {
                    var point = F($"LaunchPoint_0{i}_{lr}");
                    if (point != null) l.Points.Add(point);
                    var hatch = F($"LauncherHatch_0{i}_{lr}");
                    if (hatch != null) { l.Hatches.Add(hatch); l.HatchRest.Add(hatch.localRotation); }
                }
                _launchers.Add(l);
            }
            _tailTurret = F("TailTurretPivot");
            _tail.BindArtTransforms(_tailTurret, F("TailTurretElevation"), F("TailTurretMuzzle"));
            _radome = F("NoseRadome");
            _mooring = F("BargeMooring");
            foreach (var t in all) t.gameObject.layer = gameObject.layer;
        }

        private void ResetPose()
        {
            foreach (var l in _launchers)
                for (int i = 0; i < l.Hatches.Count; i++) l.Hatches[i].localRotation = l.HatchRest[i];
        }

        // ------------------------------------------------------------ 진행

        protected override void UpdateBehaviour(float dt)
        {
            _parts.Tick(dt);
            UpdatePhase();
            TickBarge();
            TickEngineWindow(dt);
            _tail.Tick(dt);
            EmitEngineFire(dt);

            Vector3 toPlayer = Player.position - transform.position; toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            float speed = passSpeed * SpeedScale;
            float turn = Definition.TurnRateDegPerSec;

            switch (_state)
            {
                case State.Extend:
                {
                    // 멀어지며 다음 통과를 기다린다. 충분히 멀고 시간이 되면 돌아서 예고선을 띄운다
                    _timer -= dt;
                    Vector3 away = dist > 1f ? -toPlayer / dist : transform.forward;
                    Vector3 heading = dist < runIn ? away : Vector3.Cross(Vector3.up, away) * _side;   // 멀면 크게 원을 그린다
                    _speedNow = Mathf.MoveTowards(_speedNow, speed, speed * dt);
                    Glide(heading, _speedNow, cruiseAltitude, 3f, turn, dt);
                    // 멀리 도는 동안 원거리 대함 미사일(모스킷 탄수와 별도) — 화면 밖에서 날아오는 미사일
                    _standoffTimer -= dt;
                    if (_standoffTimer <= 0f && dist >= standoffMinRange && LaunchersAlive > 0 && !PlayerConcealed)
                    {
                        _standoffTimer = standoffInterval[Mathf.Min(_phase, standoffInterval.Length - 1)];
                        StartCoroutine(StandoffVolley(standoffMissiles[Mathf.Min(_phase, standoffMissiles.Length - 1)]));
                    }
                    if (_timer <= 0f && dist >= runIn * 0.8f)
                    {
                        if (_phase >= 1 && !_bargeLost && _ammo < Mathf.Min(2, LaunchersAlive * 2) && LaunchersAlive > 0) BeginRearm();
                        else BeginPass(toPlayer / Mathf.Max(dist, 1f));
                    }
                    break;
                }

                case State.Pass:
                {
                    _timer -= dt;
                    // 기함 옆(passOffset)을 겨눠 들어가고, 옆을 지나면 그대로 곧게 빠진다
                    Vector3 lateral = Vector3.Cross(Vector3.up, _passDir) * _side;
                    // 폭격은 기함 바로 위를 지난다(진로를 따라 폭탄), 나머지는 옆을 비켜 지난다
                    float miss = (_passKind == PassKind.Bomb ? 2f : passOffset) * (_parts.IsDestroyed(_radomePart) ? 2.2f : 1f);
                    Vector3 aim = Player.position + lateral * miss;
                    Vector3 toAim = aim - transform.position; toAim.y = 0f;
                    bool passed = Vector3.Dot(toAim, _passDir) <= 0f;
                    if (_timer > 0f)
                    {
                        // 예고 중: 선을 그리며 진입 방향으로 선회만 한다(천천히)
                        Glide(toAim, _speedNow * 0.55f, cruiseAltitude, 3f, turn * 1.5f, dt);
                        DrawLine(transform.position, aim + toAim.normalized * runOut, 2.4f);
                        break;
                    }
                    _speedNow = Mathf.MoveTowards(_speedNow, speed, speed * 1.5f * dt);
                    Glide(passed ? _passDir : toAim, _speedNow, cruiseAltitude, 3f, passed ? 0f : turn * 2f, dt);
                    if (!passed) { _passDir = toAim.normalized; DrawLine(transform.position, aim + _passDir * runOut, 2.4f); }
                    else HideLine();
                    if (passed && !_passedThisPass) { _passedThisPass = true; OpenEngineWindow(); }

                    if (_passKind == PassKind.Bomb) BombRun(toPlayer, dt);
                    else if (!_firedThisPass && !passed && dist <= fireRange * (_passKind == PassKind.Rocket ? 0.85f : 1f) && !PlayerConcealed)
                    {
                        _firedThisPass = true;
                        if (_passKind == PassKind.Rocket) StartCoroutine(RocketRipple(rocketsPerPass[Mathf.Min(_phase, rocketsPerPass.Length - 1)]));
                        else StartCoroutine(Salvo(Mathf.Min(missilesPerPass[Mathf.Min(_phase, missilesPerPass.Length - 1)], _ammo)));
                    }
                    if (_phase >= 2 && !_washedThisPass && dist <= jetWashRadius)
                    {
                        _washedThisPass = true;
                        JetWash();
                    }
                    if (passed) TailGun(dist, dt);
                    if (passed && dist >= runOut && _bombsLeft <= 0)
                    {
                        DevPasses++;
                        _state = State.Extend;
                        _timer = passInterval[Mathf.Min(_phase, passInterval.Length - 1)];
                        _side = -_side;
                    }
                    break;
                }

                case State.ToBarge:
                {
                    Vector3 to = BargeSlot - transform.position; to.y = 0f;
                    _speedNow = Mathf.MoveTowards(_speedNow, speed * 0.7f, speed * dt);
                    Glide(to, _speedNow, cruiseAltitude, 3f, turn * 1.6f, dt);
                    if (to.magnitude <= _speedNow * landSeconds * 0.55f + 8f) { _state = State.Land; _timer = landSeconds; }
                    break;
                }

                case State.Land:
                {
                    _timer -= dt;
                    Vector3 to = BargeSlot - transform.position; to.y = 0f;
                    _speedNow = Mathf.MoveTowards(_speedNow, 0f, passSpeed * 0.7f / Mathf.Max(0.3f, landSeconds) * dt);
                    Glide(to.magnitude > 9f ? to : transform.forward, _speedNow, WaterY, (cruiseAltitude - WaterY) / Mathf.Max(0.3f, landSeconds), turn, dt);
                    if (_timer <= 0f && transform.position.y <= WaterY + 0.05f)
                    {
                        SetLanded(true);
                        _state = State.Rearm;
                        _timer = rearmSeconds;
                        DevRearms++;
                        GameEvents.RaiseBossPhaseChanged($"룬급 위그선 착수 — 재장전 {rearmSeconds:0}초, 지금 모든 무기가 통합니다(피해 {landedDamageBonus:0.#}배)");
                    }
                    break;
                }

                case State.Rearm:
                {
                    _timer -= dt;
                    _speedNow = 0f;
                    Glide(transform.forward, 0f, WaterY, 5f, 0f, dt);
                    foreach (var l in _launchers) l.Open = Mathf.MoveTowards(l.Open, _parts.IsDestroyed(l.Part) ? 0f : 1f, dt / 0.8f);
                    TailGun(dist, dt);
                    if (_timer <= 0f)
                    {
                        _ammo = LaunchersAlive * 2;
                        _state = State.TakeOff;
                        GameEvents.RaiseBossPhaseChanged("룬급 위그선 재장전 완료 — 이수합니다");
                    }
                    break;
                }

                case State.TakeOff:
                {
                    foreach (var l in _launchers) l.Open = Mathf.MoveTowards(l.Open, 0f, dt / 0.6f);
                    _speedNow = Mathf.MoveTowards(_speedNow, speed, speed / 2.5f * dt);
                    bool lift = _speedNow >= speed * 0.5f;
                    if (lift && Landed) SetLanded(false);
                    Glide(transform.forward, _speedNow, lift ? cruiseAltitude : WaterY, 2f, 0f, dt);
                    if (_speedNow >= speed * 0.95f && transform.position.y >= cruiseAltitude - 0.2f) { _state = State.Extend; _timer = 2f; }
                    break;
                }

                case State.Taxi:
                {
                    // 추락 활주: 수면을 달리며 기함 둘레를 넓게 돈다. 주기적으로 돌진, 남은 발사관은 연달아
                    _chargeTimer -= dt;
                    _crashSalvoTimer -= dt;
                    float want = taxiSpeed * SpeedScale;
                    _speedNow = Mathf.MoveTowards(_speedNow, want, 10f * dt);
                    Vector3 tangent = Vector3.Cross(Vector3.up, toPlayer.normalized) * _side;
                    Vector3 heading = dist > 45f ? toPlayer : dist < 26f ? -toPlayer + tangent : tangent + toPlayer.normalized * 0.2f;
                    Glide(heading, _speedNow, WaterY, 4f, turn * 1.4f, dt);
                    TailGun(dist, dt);
                    if (_crashSalvoTimer <= 0f && LaunchersAlive > 0 && !PlayerConcealed)
                    {
                        _crashSalvoTimer = crashSalvoInterval;
                        _ammo = LaunchersAlive * 2;
                        StartCoroutine(Salvo(2));
                    }
                    if (_chargeTimer <= 0f && dist <= 70f)
                    {
                        _state = State.ChargeWarn;
                        _timer = chargeWarn;
                        GameEvents.RaiseBossPhaseChanged("룬급 위그선 돌진 — 붉은 선 밖으로 비키십시오");
                    }
                    break;
                }

                case State.ChargeWarn:
                {
                    _timer -= dt;
                    _speedNow = Mathf.MoveTowards(_speedNow, 3f, 14f * dt);
                    Glide(toPlayer, _speedNow, WaterY, 4f, turn * 2.5f, dt);
                    _chargeDir = transform.forward; _chargeDir.y = 0f; _chargeDir.Normalize();
                    DrawLine(transform.position, transform.position + _chargeDir * (chargeSpeed * chargeSeconds), 3.2f);
                    if (_timer <= 0f) { _state = State.Charge; _timer = chargeSeconds; _rammedThisCharge = false; DevCharges++; }
                    break;
                }

                case State.Charge:
                {
                    _timer -= dt;
                    _speedNow = Mathf.MoveTowards(_speedNow, chargeSpeed * SpeedScale, 60f * dt);
                    Glide(_chargeDir, _speedNow, WaterY, 4f, 0f, dt);
                    if (!_rammedThisCharge && dist <= ramRadius && Player.TryGetComponent<IDamageable>(out var hull))
                    {
                        _rammedThisCharge = true;
                        DevRams++;
                        hull.TakeDamage(new DamageInfo(ramDamage, Player.position, _chargeDir, DamageSource.Collision, "룬급 돌진"));
                    }
                    if (_timer <= 0f) { HideLine(); _state = State.Taxi; _chargeTimer = chargeInterval; _side = -_side; }
                    break;
                }
            }
            ApplyHatches();
        }

        private void UpdatePhase()
        {
            int next = HpFraction <= crashPhaseAt || EnginesDown >= enginesToGround ? 3
                     : HpFraction <= assaultPhaseAt ? 2 : HpFraction <= rearmPhaseAt ? 1 : 0;
            if (next <= _phase) return;
            _phase = next;
            if (_phase == 1 && _barge == null) PlaceBarge(true);   // 재장전 단계: 바지선이 미리 나타난다(미리 부술 수 있게)
            if (_phase == 3)
            {
                // 더는 뜨지 못한다: 어디에 있든 수면으로 내려가 활주
                CloseEngineWindow();
                StopAllCoroutines();
                HideLine();
                SetLanded(true);
                _state = State.Taxi;
                _chargeTimer = 3f;
                _crashSalvoTimer = 2f;
                foreach (var l in _launchers) l.Open = 0f;
                GameEvents.RaiseBossPhaseChanged("룬급 위그선 추락 — 더는 뜨지 못합니다. 돌진과 남은 미사일에 주의, 모든 무기가 통합니다");
            }
            else
                GameEvents.RaiseBossPhaseChanged(_phase == 1
                    ? "룬급 위그선 — 미사일을 다 쓰면 보급 바지선에 내려앉아 재장전합니다(공격 기회)"
                    : "룬급 위그선 최후의 돌격 — 전탄 일제사격 · 스치면 제트 후류");
        }

        private void BeginPass(Vector3 toward)
        {
            _state = State.Pass;
            _passDir = toward;
            _timer = warnSeconds;
            _firedThisPass = _washedThisPass = false;
            _passedThisPass = false;
            _tailRounds = 0;
            _passKind = NextPassKind();
            _bombsLeft = _passKind == PassKind.Bomb ? bombsPerPass[Mathf.Min(_phase, bombsPerPass.Length - 1)] : 0;
            _bombTimer = 0f;
            if (_passKind == PassKind.Bomb) GameEvents.RaiseBossPhaseChanged("룬급 폭격 통과 — 기함 위를 지나며 폭탄을 떨굽니다. 붉은 선에서 옆으로 비키십시오");
            else if (_passKind == PassKind.Rocket) GameEvents.RaiseBossPhaseChanged("룬급 로켓 통과 — 기함 둘레에 로켓을 퍼붓습니다. 붉은 원 밖으로");
            AudioManager.Play(Game.Data.SfxId.JetPass, transform.position, 1f, 0.7f);
        }

        /// <summary>
        /// 다음 통과 공격(2026-11-20): 미사일 → 폭격 → 로켓 차례(최후의 돌격은 미사일 · 폭격 · 미사일 · 로켓).
        /// 모스킷이 떨어졌거나 발사관이 모두 부서졌으면 미사일 대신 폭격, 폭탄 프리팹이 없으면 예전처럼 미사일만.
        /// </summary>
        /// <summary>다음 통과 공격을 미리 본다(보스 막대 "다음: …" — 순번은 넘기지 않는다).</summary>
        private PassKind PeekPassKind()
        {
            var cycle = _phase >= 2 ? AssaultCycle : NormalCycle;
            var kind = _forcedPass ?? cycle[_passIndex % cycle.Length];
            if (bombPrefab == null) return PassKind.Missile;
            if (kind == PassKind.Missile && (_ammo <= 0 || LaunchersAlive == 0 || Definition == null || Definition.MissilePrefab == null)) kind = PassKind.Bomb;
            return kind;
        }

        private PassKind NextPassKind()
        {
            var cycle = _phase >= 2 ? AssaultCycle : NormalCycle;
            var kind = _forcedPass ?? cycle[_passIndex++ % cycle.Length];
            _forcedPass = null;
            if (bombPrefab == null) return PassKind.Missile;
            if (kind == PassKind.Missile && (_ammo <= 0 || LaunchersAlive == 0 || Definition.MissilePrefab == null)) kind = PassKind.Bomb;
            return kind;
        }

        private void BeginRearm()
        {
            if (_barge == null) PlaceBarge(false);
            if (_bargeLost) return;
            CloseEngineWindow();
            _state = State.ToBarge;
            HideLine();
        }

        /// <summary>
        /// 보급 바지선을 기함에서 떨어진 곳(bargeDistance, 섬 · 플랫폼을 피해)에 한 번 세운다. 표적(RearmBarge)으로 — 부술 수 있다(2026-12-01).
        /// 스포너가 없으면(검사 등) 예전처럼 외형만.
        /// </summary>
        private void PlaceBarge(bool announce)
        {
            if (_barge != null || _bargeLost) return;
            Vector3 dir = transform.position - Player.position; dir.y = 0f;
            dir = dir.sqrMagnitude > 1f ? dir.normalized : Vector3.forward;
            Vector3 at = Player.position + dir * bargeDistance;
            for (int i = 0; i < 8 && !Game.World.Islands.IsClear(at, 22f); i++)
                at = Player.position + Quaternion.Euler(0f, 45f * (i + 1), 0f) * dir * bargeDistance;   // 섬 · 플랫폼을 피해 둔다
            at.y = 0f;
            var rot = Quaternion.Euler(0f, Random.value * 360f, 0f);
            _bargeTarget = EnemySpawner.Instance != null ? EnemySpawner.Instance.SpawnFixed(RearmBarge.Definition, at, rot) as RearmBarge : null;
            if (_bargeTarget != null)
            {
                _bargeTarget.transform.SetPositionAndRotation(at, rot);
                _barge = _bargeTarget.transform;
            }
            else
            {
                var go = Game.World.IslandBuilder.PlaceKitModel(null, "Environment/Stage4/ENV_RearmBarge", at + Vector3.up * WaterY, rot.eulerAngles.y);
                _barge = go != null ? go.transform : new GameObject("Rearm point").transform;
                if (go == null) _barge.position = at;
            }
            if (announce && _bargeTarget != null)
                GameEvents.RaiseBanner("룬급 보급 바지선 출현 — 미리 부수면 룬급이 재장전하지 못합니다(대신 내려앉는 공격 기회도 사라짐)");
        }

        /// <summary>바지선이 격침됐는지 본다. 재장전하러 가던 중이면 돌아서고, 재장전 중이면 그 자리에서 이수한다.</summary>
        private void TickBarge()
        {
            if (_bargeLost || _bargeTarget == null || !_bargeTarget.Sunk) return;
            _bargeLost = true;
            _bargeTarget = null;
            _barge = null;
            switch (_state)
            {
                case State.ToBarge: _state = State.Extend; _timer = 1.5f; break;
                case State.Land:
                case State.Rearm:
                    _ammo = 0;
                    foreach (var l in _launchers) l.Open = 0f;
                    _state = State.TakeOff;
                    break;
            }
            GameEvents.RaiseBossPhaseChanged("룬급 보급 바지선 격침 — 더는 재장전하지 못합니다(미사일 통과 → 폭격 통과)");
        }

        // ------------------------------------------------------------ 통과 뒤 엔진 노출(2026-12-01)

        private void OpenEngineWindow()
        {
            if (_phase >= 3 || Landed || _engines.Count == 0) return;
            _exposedPort = transform.InverseTransformPoint(Player.position).x < 0f;
            var sockets = new List<Transform>();
            foreach (var e in _engines)
            {
                if (e.Part == null) continue;
                bool open = e.Port == _exposedPort && !e.Part.Destroyed;
                e.Part.Priority = open;
                if (open) sockets.Add(e.Node);
            }
            if (sockets.Count == 0) return;
            _engineWindow = EngineWindowSeconds;
            DevEngineWindows++;
            if (_fx == null) { _fx = BossBroadsideFx.Ensure(transform); _fx.GlowScale = 2.6f; }
            _fx.Show(BossBroadsideFx.Mode.Open, _exposedPort ? -1f : 1f, EngineWindowSeconds, sockets.ToArray(), 22f, 60f);
            if (_windowBanners++ < 2)
                GameEvents.RaiseBossPhaseChanged($"룬급 통과 — {(_exposedPort ? "좌현" : "우현")} 엔진 노출 {EngineWindowSeconds:0}초(금색): 엔진 피해 {ExposedEngineBonus:0.#}배, 5기를 부수면 추락");
        }

        private void TickEngineWindow(float dt)
        {
            if (_engineWindow <= 0f) return;
            _engineWindow -= dt;
            if (_engineWindow <= 0f || _phase >= 3 || Landed) CloseEngineWindow();
        }

        private void CloseEngineWindow()
        {
            _engineWindow = 0f;
            foreach (var e in _engines) if (e.Part != null) e.Part.Priority = false;
            if (_fx != null) _fx.Hide();
        }

        /// <summary>열린 엔진(기함 쪽) 중 맞은 자리 반경 안의 것.</summary>
        private BossParts.Part ExposedEngineAt(Vector3 hit)
        {
            if (_engineWindow <= 0f || hit == Vector3.zero) return null;
            foreach (var e in _engines)
            {
                if (e.Part == null || e.Part.Destroyed || e.Port != _exposedPort || e.Part.Anchor == null) continue;
                if ((hit - e.Part.Anchor.position).sqrMagnitude <= e.Part.Radius * e.Part.Radius) return e.Part;
            }
            return null;
        }

        /// <summary>우리 무장이 겨눌 점: 엔진 노출 창이면 쏘는 쪽에서 가장 가까운 열린 엔진, 아니면 기체 중심(예전과 같음).</summary>
        public Vector3 AimPointFor(Vector3 shooter, bool topAttack)
        {
            if (!IsAlive || _engineWindow <= 0f) return transform.position;
            Transform best = null;
            float bd = float.MaxValue;
            foreach (var e in _engines)
            {
                if (e.Part == null || e.Part.Destroyed || e.Port != _exposedPort || e.Node == null) continue;
                float d = (e.Node.position - shooter).sqrMagnitude;
                if (d < bd) { bd = d; best = e.Node; }
            }
            return best != null ? best.position : transform.position;
        }


        // ------------------------------------------------------------ 공격

        private IEnumerator Salvo(int count)
        {
            if (count <= 0 || Definition.MissilePrefab == null) yield break;
            // 쏠 발사관 덮개를 먼저 연다
            var points = new List<(Launcher l, Transform p)>();
            foreach (var l in _launchers)
            {
                if (_parts.IsDestroyed(l.Part)) continue;
                foreach (var p in l.Points) if (points.Count < count) points.Add((l, p));
            }
            foreach (var (l, _) in points) l.Open = Mathf.Max(l.Open, 0.01f);
            float t = 0f;
            while (t < 0.35f) { t += Time.deltaTime; foreach (var (l, _) in points) l.Open = Mathf.MoveTowards(l.Open, 1f, Time.deltaTime / 0.35f); yield return null; }
            GameEvents.RaiseBossPhaseChanged($"룬급 모스킷 {points.Count}발 — 요격 준비");
            foreach (var (l, p) in points)
            {
                if (!IsAlive || Player == null) yield break;
                if (_parts.IsDestroyed(l.Part)) continue;
                var go = PoolManager.Instance?.Spawn(Definition.MissilePrefab, p.position, p.rotation);
                go?.GetComponent<Missile>()?.Launch(Player, Definition.AttackDamage);
                PooledEffect.Spawn(muzzleFlash, p.position);
                _ammo = Mathf.Max(0, _ammo - 1);
                DevMissiles++;
                yield return new WaitForSeconds(missileSpacing);
            }
            yield return new WaitForSeconds(0.5f);
            if (_state != State.Rearm) foreach (var (l, _) in points) l.Open = 0f;
        }

        /// <summary>
        /// 폭격 통과: 폭탄 줄이 기함 자리를 가운데로 지나가게, 앞쪽 거리가 (낙하 중 전진 거리 + 줄 길이의 절반)이 되면 떨구기 시작한다.
        /// 폭탄은 기체 아래에서 떨어져 bombFall초 뒤 앞쪽 수면에 터진다(착탄 경고 원). 스모크 속이어도 떨군다(선 공격).
        /// </summary>
        private void BombRun(Vector3 toPlayer, float dt)
        {
            if (_bombsLeft <= 0 || bombPrefab == null) return;
            Vector3 fwd = transform.forward; fwd.y = 0f; fwd.Normalize();
            bool started = _bombsLeft < bombsPerPass[Mathf.Min(_phase, bombsPerPass.Length - 1)];
            if (!started)
            {
                // 통과선(_passDir) 기준 앞쪽 거리로 잰다 — 기수 방향으로 재면 선회 중(옆을 볼 때) 너무 일찍 떨군다
                float along = Vector3.Dot(toPlayer, _passDir);
                float carpet = _bombsLeft * bombInterval * _speedNow;
                if (Vector3.Dot(fwd, _passDir) < 0.94f) return;                       // 아직 통과선에 올라서지 않음
                if (along > _speedNow * bombFall + carpet * 0.5f) return;            // 아직 멀다
            }
            _bombTimer -= dt;
            if (_bombTimer > 0f) return;
            _bombTimer = bombInterval;
            _bombsLeft--;
            Vector3 from = transform.position - transform.up * 0.8f;
            Vector3 impact = transform.position + fwd * (_speedNow * bombFall);
            impact.y = 0f;
            var go = PoolManager.Instance?.Spawn(bombPrefab, from, Quaternion.LookRotation(fwd));
            Game.View.LunOrdnanceArt.Dress(go, rocket: false);
            if (go != null && go.TryGetComponent<ArtilleryShell>(out var bomb))
            {
                bomb.Launch(from, impact, bombFall, bombDamage, bombRadius, _playerHull, "룬급 폭격");
                bomb.SetApex(0.35f);
            }
            DevBombs++;
        }

        /// <summary>로켓 통과: 양 날개에서 번갈아 무유도 로켓을 기함 예측 위치 둘레(rocketSpread)에 흩뿌린다(착탄 경고 원).</summary>
        private IEnumerator RocketRipple(int count)
        {
            if (bombPrefab == null || count <= 0) yield break;
            GameEvents.RaiseBossPhaseChanged($"룬급 로켓 {count}발 — 붉은 원 밖으로 비키십시오");
            for (int i = 0; i < count; i++)
            {
                if (!IsAlive || Player == null) yield break;
                Vector3 lead = _playerShip != null ? Player.forward * _playerShip.CurrentSpeed : Vector3.zero;
                Vector3 from = transform.position + transform.right * (i % 2 == 0 ? -5.5f : 5.5f) - transform.up * 0.3f;
                Vector2 r = Random.insideUnitCircle * rocketSpread;
                float flight = Mathf.Clamp(Vector3.Distance(from, Player.position) / rocketSpeed, 0.5f, 1.4f);
                Vector3 center = Player.position + lead * flight;
                Vector3 impact = new(center.x + r.x, 0f, center.z + r.y);
                var go = PoolManager.Instance?.Spawn(rocketPrefab != null ? rocketPrefab : bombPrefab, from, Quaternion.LookRotation(impact - from));
                Game.View.LunOrdnanceArt.Dress(go, rocket: true);
                if (go != null && go.TryGetComponent<ArtilleryShell>(out var rocket))
                {
                    rocket.Launch(from, impact, flight, rocketDamage, rocketRadius, _playerHull, "룬급 로켓");
                    rocket.SetApex(1.2f);
                }
                PooledEffect.Spawn(muzzleFlash, from);
                if (i % 3 == 0) AudioManager.Play(Game.Data.SfxId.MissileLaunch, from, 0.45f, 1.35f);
                DevRockets++;
                yield return new WaitForSeconds(rocketSpacing);
            }
        }

        /// <summary>원거리 대함 미사일: 멀리 도는 중 발사관 덮개를 열고 MIS_EnemyAsm을 차례로(모스킷 탄수 · 재장전과 별개).</summary>
        private IEnumerator StandoffVolley(int count)
        {
            var prefab = standoffMissilePrefab != null ? standoffMissilePrefab : Definition.MissilePrefab;
            if (prefab == null || count <= 0) yield break;
            var points = new List<(Launcher l, Transform p)>();
            foreach (var l in _launchers)
            {
                if (_parts.IsDestroyed(l.Part)) continue;
                foreach (var p in l.Points) if (points.Count < count) points.Add((l, p));
            }
            if (points.Count == 0) yield break;
            float t = 0f;
            while (t < 0.35f) { t += Time.deltaTime; foreach (var (l, _) in points) l.Open = Mathf.MoveTowards(l.Open, 1f, Time.deltaTime / 0.35f); yield return null; }
            GameEvents.RaiseBossPhaseChanged($"룬급 원거리 대함 미사일 {points.Count}발 — 화면 밖에서 날아옵니다, 요격 준비");
            foreach (var (l, p) in points)
            {
                if (!IsAlive || Player == null) yield break;
                if (_parts.IsDestroyed(l.Part)) continue;
                var go = PoolManager.Instance?.Spawn(prefab, p.position, p.rotation);
                go?.GetComponent<Missile>()?.Launch(Player, Definition.AttackDamage * standoffDamageScale);
                PooledEffect.Spawn(muzzleFlash, p.position);
                DevStandoff++;
                yield return new WaitForSeconds(missileSpacing * 1.5f);
            }
            yield return new WaitForSeconds(0.5f);
            if (_state != State.Rearm) foreach (var (l, _) in points) l.Open = 0f;
        }

        private void TailGun(float dist, float dt)
        {
            if (_parts.IsDestroyed(_tailPart) || gunProjectilePrefab == null || _tail.Muzzle == null) return;
            Vector3 aim = PlayerAimPoint(0.8f);   // 기함이면 이쪽을 향한 바깥 칸(2026-11-21)
            if (_playerShip != null) aim = Ballistics.PredictIntercept(_tail.Muzzle.position, aim, Player.forward * _playerShip.CurrentSpeed, tailSpeed);
            _tail.AimAt(aim, 160f, dt);
            _tailTimer -= dt;
            if (dist > tailRange || PlayerConcealed) return;
            if (_tailRounds <= 0)
            {
                if (_tailTimer > 0f || !_tail.IsAimedAt(aim)) return;
                _tailRounds = tailBurst;
                _tailTimer = 0f;
            }
            if (_tailTimer > 0f) return;
            _tailTimer = --_tailRounds > 0 ? tailShotInterval : tailCooldown;
            float spread = _parts.IsDestroyed(_radomePart) ? 4f : 1.6f;
            Vector3 dir = Quaternion.Euler(Random.Range(-spread, spread), Random.Range(-spread, spread), 0f) * _tail.FireDirection;
            var shot = PoolManager.Instance?.Spawn(gunProjectilePrefab, _tail.Muzzle.position, Quaternion.LookRotation(dir));
            shot?.GetComponent<Projectile>()?.Launch(dir, tailSpeed, tailDamage, DamageSource.Gun);
            AudioManager.Play(Game.Data.SfxId.EnemyAutocannonShot, _tail.Muzzle.position, 0.5f, 0.95f);
            DevTailShots++;
        }

        private void JetWash()
        {
            if (!Player.TryGetComponent<IDamageable>(out var hull)) return;
            hull.TakeDamage(new DamageInfo(jetWashDamage, Player.position, transform.forward, DamageSource.Collision, "룬급 제트 후류"));
            GameEvents.RaiseBossPhaseChanged("제트 후류 — 통과선에서 더 멀리 비키십시오");
        }

        // ------------------------------------------------------------ 연출

        private void ApplyHatches()
        {
            // 덮개: 기준 자세에서 기체 오른쪽 축 둘레 −70°(Codex 납품 메모) — 위로 들린다
            Vector3 right = transform.right;
            foreach (var l in _launchers)
                for (int i = 0; i < l.Hatches.Count; i++)
                {
                    l.Hatches[i].localRotation = l.HatchRest[i];
                    if (l.Open > 0.001f) l.Hatches[i].Rotate(right, -70f * l.Open, Space.World);
                }
        }

        private void EmitEngineFire(float dt)
        {
            int down = EnginesDown;
            if (down == 0) return;
            _smokeDebt += dt * 14f;
            while (_smokeDebt >= 1f)
            {
                _smokeDebt -= 1f;
                var e = _engines[Random.Range(0, _engines.Count)];
                if (!_parts.IsDestroyed(e.Part)) continue;
                Vector3 p = e.Fire.position + Random.insideUnitSphere * 0.3f;
                Game.View.DecorFx.Emit(Game.View.DecorFx.Fire, p, Vector3.up * Random.Range(0.6f, 1.2f) - transform.forward * _speedNow * 0.15f,
                    Random.Range(0.3f, 0.55f), Random.Range(0.6f, 1.1f), new Color(1f, Random.Range(0.3f, 0.6f), 0.08f, 0.85f));
                Game.View.DecorFx.Emit(Game.View.DecorFx.WreckSmoke, p, Vector3.up * Random.Range(1f, 1.8f) + Game.View.DecorFx.Wind * 0.4f,
                    Random.Range(1.6f, 2.4f), Random.Range(0.8f, 1.4f), new Color(0.1f, 0.11f, 0.12f, 0.65f));
            }
        }

        private void DrawLine(Vector3 from, Vector3 to, float width)
        {
            if (_line == null)
            {
                if (s_lineMat == null)
                {
                    var shader = Shader.Find("Sprites/Default");
                    s_lineMat = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit")) { name = "Lun pass line (Runtime)" };
                }
                var go = new GameObject("Lun pass line");
                go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                _line = go.AddComponent<LineRenderer>();
                _line.sharedMaterial = s_lineMat;
                _line.useWorldSpace = true;
                _line.alignment = LineAlignment.TransformZ;
                _line.positionCount = 2;
                _line.numCapVertices = 2;
                _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _line.receiveShadows = false;
            }
            _line.enabled = true;
            float pulse = 0.55f + 0.3f * Mathf.Sin(Time.time * 9f);
            _line.startColor = _line.endColor = new Color(1f, 0.25f, 0.18f, pulse);
            _line.startWidth = _line.endWidth = width;
            _line.SetPosition(0, new Vector3(from.x, 0.14f, from.z));
            _line.SetPosition(1, new Vector3(to.x, 0.14f, to.z));
        }

        private void HideLine() { if (_line != null) _line.enabled = false; }

        /// <summary>검증용: 통과 예고선이 보이는가.</summary>
        public bool LineVisible => _line != null && _line.enabled;

        // ------------------------------------------------------------ 피해 · 퇴장

        public override void TakeDamage(in DamageInfo info)
        {
            var use = _state == State.Rearm && Landed
                ? new DamageInfo(info.Amount * landedDamageBonus, info.HitPoint, info.Direction, info.Source, info.Tag)
                : info;
            base.TakeDamage(use);
            if (!IsAlive) return;
            if (ExposedEngineAt(info.HitPoint) != null)
            {
                DevExposedEngineHits++;
                _parts.Hit(new DamageInfo(use.Amount * ExposedEngineBonus, use.HitPoint, use.Direction, use.Source, use.Tag), this);
            }
            else _parts.Hit(use, this);
        }

        public override void OnDespawned()
        {
            StopAllCoroutines();
            ResetPose();
            _parts.Clear();
            if (_line != null) Destroy(_line.gameObject);
            _line = null;
            if (_bargeTarget != null) { if (_bargeTarget.IsAlive) _bargeTarget.RemoveWithoutReward(); }
            else if (_barge != null) Destroy(_barge.gameObject);
            _barge = null;
            _bargeTarget = null;
            CloseEngineWindow();
            base.OnDespawned();
        }

        protected override void Die()
        {
            StopAllCoroutines();
            base.Die();
            GameEvents.RaiseBossDefeated();
        }
    }
}
