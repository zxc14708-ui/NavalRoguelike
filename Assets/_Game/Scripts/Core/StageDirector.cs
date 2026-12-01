using UnityEngine;
using Game.Data;
using Game.Enemies;
using Game.Progression;
using Game.Refit;

namespace Game.Core
{
    /// <summary>
    /// 스테이지 진행. 스테이지마다 RoundSet 하나이고, 그 구간들을 쉬지 않고 이어서 흘려보낸다.
    ///
    /// 구간이 바뀌면 적 구성만 바뀌고 전투는 끊기지 않는다. 성장은 시간이 아니라
    /// ExperienceSystem의 레벨업으로 들어온다. 마지막 구간은 시간이 지나도 끝나지 않고,
    /// 보스를 격침해야 스테이지가 끝난다(BossShip → GameEvents.BossDefeated).
    /// 다음 스테이지가 있으면 남은 적을 치우고 선체를 조금 고친 뒤 이어서 시작하고, 없으면 승리.
    /// 함선·모듈·레벨은 스테이지를 넘어 그대로 이어진다.
    /// </summary>
    public class StageDirector : MonoBehaviour
    {
        [Tooltip("스테이지 순서. 1번이 첫 스테이지")]
        [SerializeField] private RoundSet[] stages;
        [SerializeField] private EnemySpawner spawner;
        [SerializeField] private ExperienceSystem experience;
        [SerializeField] private RefitController refit;
        [SerializeField] private Transform player;

        [Tooltip("스테이지를 클리어하면 선체를 이만큼 고친다")]
        [SerializeField] private float hullRepairOnStageClear = 40f;

        private int _stageIndex;
        private int _index = -1;
        private float _elapsed;
        private float _phaseEndsAt;
        private float _phaseStartedAt;
        private float _totalDuration;
        private bool _dangerRoute;
        private bool _stageTransitioning;
        private bool _training;
        private bool _ww2;

        /// <summary>첫 출격 훈련 중: 구간·웨이브를 돌리지 않는다(TrainingDirector가 적을 낸다).</summary>
        public bool Training => _training;
        /// <summary>
        /// WWII 시험 전투 중(패치 B): 스테이지 목록을 규칙 집합(ww2_v1)의 것으로 바꿔 돌린다. 저장·도전 과제·해역·항로·교리는 쓰지 않는다
        /// (현대 이어하기 기록 naval_run.json을 지우거나 덮어쓰지 않는다). 보스를 격침하면 승리.
        /// </summary>
        public bool Ww2Test => _ww2;
        /// <summary>지금 스테이지 순번(0부터)과 위험 항로 여부 — 저장이 읽는다.</summary>
        public int StageIndex => _stageIndex;
        public bool DangerRoute => _dangerRoute;
        /// <summary>고난도 출항(점검 K06)으로 시작한 판인지 — 첫 스테이지부터 위험 항로. 기록·도전 과제가 읽고 저장에 남는다.</summary>
        public bool DangerStartRun { get; set; }
        /// <summary>이번 스테이지를 임무 항로(보급선 호위, 점검 K03)로 왔는지 — 스테이지 시작에 임무를 열고 저장에 남는다.</summary>
        public bool MissionRoute { get; set; }
        public int StageCount => stages != null ? stages.Length : 0;

        /// <summary>저장 불러오기(점검 O01): 그 스테이지 처음부터, 저장된 항로로 시작한다.</summary>
        public void ResumeAt(int stageIndex, bool danger)
        {
            _training = false;
            _stageTransitioning = false;
            _dangerRoute = danger;
            if (experience != null) experience.RewardMultiplier = danger ? 1.25f : 1f;
            GameManager.Instance.SetState(GameState.Playing);
            BeginStage(Mathf.Clamp(stageIndex, 0, Mathf.Max(0, StageCount - 1)));
            if (MissionRoute) StartMission();   // 임무 항로로 저장된 스테이지: 처음부터 다시 임무
        }

        /// <summary>보급선 호위 임무를 연다(점검 K03).</summary>
        private void StartMission()
        {
            var ship = player != null ? player.GetComponent<Game.Ship.ShipController>() : null;
            if (ship != null) Game.TaskForce.SupplyEscortMission.Begin(ship, experience);
        }

        public int StageNumber => _stageIndex + 1;
        private static bool RunOver => GameManager.Instance != null && GameManager.Instance.IsRunOver;
        /// <summary>스테이지별 웨이브 구성(사전이 적 목록·등장 스테이지를 읽는다).</summary>
        public System.Collections.Generic.IReadOnlyList<RoundSet> Stages => stages;
        private RoundSet Phases => stages != null && _stageIndex < stages.Length ? stages[_stageIndex] : null;

        private void Awake()
        {
            if (stages == null || stages.Length == 0 || stages[0] == null) Debug.LogError("[StageDirector] 스테이지 RoundSet 미할당.", this);
            AppendLinkedStages();
            if (spawner == null) Debug.LogError("[StageDirector] EnemySpawner 미할당.", this);
            if (experience == null) Debug.LogError("[StageDirector] ExperienceSystem 미할당.", this);
            if (refit == null) Debug.LogError("[StageDirector] RefitController 미할당.", this);
        }

        private void OnEnable()
        {
            if (experience != null) experience.LevelUpRequested += OnLevelUpRequested;
            GameEvents.BossDefeated += OnBossDefeated;
            Game.World.DayNight.Changed += OnDayPhaseChanged;
        }

        private void OnDisable()
        {
            if (experience != null) experience.LevelUpRequested -= OnLevelUpRequested;
            GameEvents.BossDefeated -= OnBossDefeated;
            Game.World.DayNight.Changed -= OnDayPhaseChanged;
        }

        /// <summary>
        /// 씬에 적힌 스테이지 목록 뒤에, 마지막 스테이지의 RoundSet.NextStage를 따라 이어 붙인다(2026-10-05 스테이지 3 —
        /// 씬을 고치지 않고 스테이지를 늘린다). 같은 RoundSet이 다시 나오면 멈춘다.
        /// </summary>
        private void AppendLinkedStages()
        {
            if (stages == null || stages.Length == 0) return;
            var list = new System.Collections.Generic.List<RoundSet>(stages);
            var next = list[list.Count - 1] != null ? list[list.Count - 1].NextStage : null;
            while (next != null && !list.Contains(next) && list.Count < 12)
            {
                list.Add(next);
                next = next.NextStage;
            }
            if (list.Count != stages.Length) stages = list.ToArray();
        }

        private void Start()
        {
            if (Phases == null || Phases.Count == 0) return;
            var hud = FindFirstObjectByType<Game.UI.HUDView>();
            if (hud != null)
            {
                GameManager.Instance.SetState(GameState.Paused);
                hud.ShowStartScreen(() =>
                {
                    // 같은 함정 재출격이 WWII 시험 전투 함정이면(RunRestart.Retry) 그 전투로 다시 시작한다
                    if (Ruleset.IsWw2) { BeginWw2Battle(hud); return; }
                    RunSave.Delete();   // 새 출항: 이어하기 기록은 버린다(시작 화면이 미리 알린다)
                    Game.Combat.RunReport.BeginRun();     // 결과 분석 기록도 새로(2026-11-23 — 같은 실행의 지난 판 기록이 섞이던 것)
                    Game.Combat.CombatStats.Reset();
                    RunSeed.Begin();    // 새 판의 시드(점검 O07)
                    RouteMap.Begin(RunSeed.Current, StageCount);   // 이 판의 항로 지도(2026-10-31)
                    if (PlayerProfile.DangerStart)
                    {
                        // 고난도 출항(점검 K06): 첫 스테이지부터 위험 항로(적 +25%, 경험치 +25%)
                        DangerStartRun = true;
                        _dangerRoute = true;
                        if (experience != null) experience.RewardMultiplier = 1.25f;
                        GameEvents.RaiseBanner("고난도 출항 — 첫 스테이지부터 위험 항로(적 +25%, 경험치 +25%)");
                    }
                    GameManager.Instance.SetState(GameState.Playing);
                    BeginStage(0);
                }, () =>
                {
                    // 첫 출격 훈련(점검 U03): 스테이지를 시작하지 않고 훈련 안내가 단계마다 적을 낸다
                    _training = true;
                    Game.World.DayNight.Reset();
                    Game.World.SeaRegion.Leave();
                    RunSeed.Begin();
                    RouteMap.Clear();
                    GameManager.Instance.SetState(GameState.Playing);
                    Game.UI.TrainingDirector.Begin(hud.GetComponentInParent<Canvas>().rootCanvas.transform, hud.Font);
                }, data =>
                {
                    // 이어하기(점검 O01): 함선·편대·성장을 되살리고 저장된 스테이지 처음부터
                    RunSave.Apply(data, this);
                }, () => BeginWw2Battle(hud));
            }
            else
            {
                GameManager.Instance.SetState(GameState.Playing);
                BeginStage(0);
            }
        }

        /// <summary>
        /// WWII 시험 전투 시작(패치 B). 규칙 집합은 이미 ww2_v1이어야 한다(항구 버튼·재출격이 들여보낸다).
        /// 스테이지 목록을 규칙 집합의 것으로 바꾸고, 열린 바다(해역 없음)에서 구간을 돌린다.
        /// </summary>
        public void BeginWw2Battle(Game.UI.HUDView hud)
        {
            var def = Ruleset.Ww2Definition;
            if (!Ruleset.IsWw2 || def == null || def.Stages.Count == 0 || def.Stages[0] == null)
            {
                Debug.LogError("[StageDirector] WWII 규칙 집합·스테이지가 없습니다 — 현대 전투로 시작합니다.");
                Ruleset.Enter(Ruleset.Modern);
                GameManager.Instance.SetState(GameState.Playing);
                BeginStage(0);
                return;
            }
            _ww2 = true;
            _training = false;
            RouteMap.Clear();   // WWII 시험 전투는 항로 지도 없이
            stages = new RoundSet[def.Stages.Count];
            for (int i = 0; i < stages.Length; i++) stages[i] = def.Stages[i];
            Game.World.SeaRegion.Leave();
            RunSeed.Begin();
            GameManager.Instance.SetState(GameState.Playing);
            var ship = player != null ? player.GetComponent<Game.Ship.ShipController>() : null;
            Game.WW2.Ww2Battle.Begin(ship, hud);
            BeginStage(0);
        }

        private void BeginStage(int stageIndex)
        {
            _stageTransitioning = false;
            _stageIndex = stageIndex;
            Game.World.DayNight.Reset();   // 스테이지는 낮부터
            // 해역(점검 K04): 스테이지마다 군도 → 좁은 수로 → 개방해역. 수로는 지금 함선 위치·침로가 물길이 된다
            // WWII 시험 전투는 열린 바다에서 한다(군도·수로는 패치 E)
            if (player != null && !_ww2) Game.World.SeaRegion.Enter(Game.World.SeaRegion.ForStage(StageNumber), player.position, player.forward);
            _elapsed = 0f;
            _totalDuration = 0f;
            foreach (var p in Phases.Rounds) _totalDuration += Mathf.Max(5f, p.Duration);
            EnterPhase(0);
            // 전장 이벤트(2026-11-17): 자폭 보트 협공 · 구조 활동 · 적 보급선 추격 · 위치 노출 게이지 — 현대 판만
            var ship = player != null ? player.GetComponent<Game.Ship.ShipController>() : null;
            if (!_ww2 && ship != null) Game.Missions.FieldEventDirector.BeginStage(ship, experience, StageNumber, () => InBossPhase);
            else Game.Missions.FieldEventDirector.EndStage();
            // 2스테이지 작전(2026-12-01): 입구 보급대 · 기슭 관측소 · 격침 뒤 보급대 통과 — 좁은 수로에서만(아니면 정리만)
            Game.Missions.StraitOperation.BeginStage(ship, StageNumber, _ww2);
        }

        /// <summary>지금 마지막(보스) 구간인가.</summary>
        public bool InBossPhase => Phases != null && _index >= Phases.Count - 1;

        private void Update()
        {
            var phases = Phases;
            if (phases == null || GameManager.Instance == null || _training) return;
            if (GameManager.Instance.State != GameState.Playing) return;

            _elapsed += Time.deltaTime;
            GameEvents.RaiseStageProgressChanged(Mathf.Min(_elapsed, _totalDuration), _totalDuration);

            bool isLast = _index >= phases.Count - 1;
            if (!isLast && _elapsed >= _phaseEndsAt) EnterPhase(_index + 1);
            // 낮과 밤(2026-11-19): 구간 번호와 구간 안 시간으로 정한다
            Game.World.DayNight.Tick(_index, phases.Count, _ww2 ? -1 : phases.NightFromRound, _elapsed - _phaseStartedAt, _phaseEndsAt - _phaseStartedAt);
        }

        /// <summary>지금 구간 번호(0부터) — 검증용.</summary>
        public int PhaseIndex => _index;

        /// <summary>검증용: 이 구간으로 바로 넘어간다(구간 안 시간 elapsedInPhase초가 지난 것으로).</summary>
        public void DevJumpToPhase(int index, float elapsedInPhase = 0f)
        {
            var phases = Phases;
            if (phases == null) return;
            EnterPhase(Mathf.Clamp(index, 0, phases.Count - 1));
            _phaseStartedAt -= elapsedInPhase;
            _phaseEndsAt -= elapsedInPhase;
            _elapsed = Mathf.Max(_elapsed, 0f);
            Game.World.DayNight.Tick(_index, phases.Count, _ww2 ? -1 : phases.NightFromRound, _elapsed - _phaseStartedAt, _phaseEndsAt - _phaseStartedAt);
        }

        /// <summary>해질녘·새벽 안내(2026-11-19).</summary>
        private void OnDayPhaseChanged(Game.World.DayPhase phase)
        {
            if (_training || _ww2 || RunOver) return;
            if (phase == Game.World.DayPhase.Dusk)
            {
                bool heli = false;
                var grid = GameManager.Instance?.Player?.Grid;
                if (grid != null)
                    foreach (var m in grid.Modules)
                        if (m != null && !m.IsDestroyed && m.Runtime is Game.Modules.Runtime.HelicopterDeckModule) { heli = true; break; }
                string tip = heli ? $" · 헬기를 대잠 초계로 [{GameSettings.BindingLabel(NavalControl.HelicopterSelector)}]" : "";
                GameEvents.RaiseBanner($"해가 집니다 — 밤에는 잠수함·반잠수정이 몰려옵니다(소나 · 폭뢰 · 조명탄){tip}");
            }
            else if (phase == Game.World.DayPhase.Dawn)
                GameEvents.RaiseBanner("동이 틉니다 — 적 기함 출현");
        }

        private void EnterPhase(int index)
        {
            var phases = Phases;
            _index = index;
            // 낮과 밤(2026-11-19): 밤 구간은 잠수함·반잠수정 위주, 낮 구간은 잠수함을 줄인다(원본 에셋은 그대로 — 사본)
            int nightFrom = _ww2 ? -1 : phases.NightFromRound;
            bool night = Game.World.DayNight.IsNightRound(index, phases.Count, nightFrom);
            var phase = _ww2 ? phases.Get(index) : phases.ForTimeOfDay(index, night);
            if (spawner != null) spawner.ExtraSubmarineCap = night ? phases.NightExtraSubmarines : 0;
            _phaseStartedAt = _elapsed;
            _phaseEndsAt = _elapsed + Mathf.Max(5f, phase.Duration);

            if (_dangerRoute)
            {
                phase.SpawnRate *= 1.25f;
                phase.MaxAlive = Mathf.Max(phase.MaxAlive, Mathf.CeilToInt(phase.MaxAlive * 1.25f));
            }
            spawner?.SetPhase(phase, player);

            string title = string.IsNullOrEmpty(phase.Title) ? $"구간 {index + 1}" : phase.Title;
            if (nightFrom >= 0) title = night ? $"밤 · {title}" : index >= phases.Count - 1 ? $"새벽 · {title}" : title;
            if (Game.World.SeaRegion.Active) title = $"{Game.World.SeaRegion.CurrentProfile.Name} · {title}";   // 해역 이름(점검 K04)
            GameEvents.RaisePhaseStarted(StageNumber, index + 1, phases.Count, title);
        }

        /// <summary>보스 격침: 다음 스테이지가 있으면 이어서, 없으면 승리.</summary>
        private void OnBossDefeated()
        {
            if (_stageTransitioning || RunOver) return;
            Game.Missions.FieldEventDirector.EndStage();
            int next = _stageIndex + 1;
            bool hasNext = stages != null && next < stages.Length && stages[next] != null && stages[next].Count > 0;

            if (!hasNext)
            {
                Game.Missions.StraitOperation.EndStage();
                Game.View.ShipWreck.BeginFinale();
                GameManager.Instance?.TriggerVictory();
                return;
            }

            _stageTransitioning = true;
            spawner?.ClearAll();

            // 보스 격침 보상: 에픽 성장 카드가 한 장 들어간 카드 선택 → 배치 → 항로 선택.
            // 2스테이지 작전(2026-12-01): 먼저 보급대 통과 장면(9초 · 넘길 수 있음)이 끝나야 정비가 열리고, 보상은 무작위 2단계 블록 3장 중 하나
            bool convoy = Game.Missions.StraitOperation.WantsPassage;
            void Reward()
            {
                if (_stageIndex + 1 != next || RunOver) return;   // 장면 중 다른 전환 · 판 종료
                if (refit != null) refit.BeginBossReward(experience != null ? experience.Level : 1, () => ContinueAfterBossReward(next), convoy);
                else ContinueAfterBossReward(next);
            }
            if (convoy) { Game.Missions.StraitOperation.PlayPassage(Reward); return; }
            Reward();
        }

        private void ContinueAfterBossReward(int next)
        {
            GameManager.Instance?.SetState(GameState.Paused);
            var hud = FindFirstObjectByType<Game.UI.HUDView>();
            if (hud != null) hud.ShowRouteChoice(next + 1, hullRepairOnStageClear, danger => CompleteStageTransition(next, danger),
                () => CompleteStageTransition(next, false, true));
            else CompleteStageTransition(next, false);
        }

        private void CompleteStageTransition(int next, bool danger, bool mission = false)
        {
            if (!_stageTransitioning) return;
            _dangerRoute = danger;
            MissionRoute = mission;
            if (experience != null) experience.RewardMultiplier = danger ? 1.25f : 1f;
            // 보급 항로만 바로 수리한다(임무 항로는 보급선을 지키면 완전 수리)
            if (!danger && !mission && player != null && player.TryGetComponent<Game.Ship.ShipController>(out var ship))
                ship.RepairHull(hullRepairOnStageClear);
            var hud = FindFirstObjectByType<Game.UI.HUDView>();
            if (CombatPolicies.Doctrine == NavalDoctrine.None && hud != null)
            {
                hud.ShowDoctrineChoice(doctrine => FinishStageTransition(next, doctrine));
                return;
            }
            FinishStageTransition(next, NavalDoctrine.None);
        }

        private void FinishStageTransition(int next, NavalDoctrine doctrine)
        {
            if (!_stageTransitioning) return;
            CombatPolicies.ChooseDoctrine(doctrine);
            BeginStage(next);
            GameManager.Instance?.SetState(GameState.Playing);
            if (MissionRoute) StartMission();
            // 스테이지 경계 저장: 보상·항로·교리를 다 고른 뒤, 이 스테이지 처음부터 이어 할 수 있게(소리와 알림 문구를 함께)
            if (RunSave.Save(this))
            {
                UiSound.Play(UiSound.Cue.Save);
                GameEvents.RaiseBanner($"진행 저장됨 — 스테이지 {StageNumber} 처음부터 이어 할 수 있습니다");
            }
        }

        /// <summary>레벨업: 시간을 멈추고 카드 선택·배치 화면을 연다. 닫히면 전투로 돌아간다.</summary>
        private void OnLevelUpRequested(int level, System.Action onClosed)
        {
            if (RunOver) return;   // 기함 격침과 같은 순간의 마지막 격침 경험치 — 결과 화면 위에 정비를 열지 않는다
            if (refit == null) { onClosed?.Invoke(); return; }

            refit.BeginLevelUp(level, () =>
            {
                if (GameManager.Instance.State == GameState.Refit)
                    GameManager.Instance.SetState(GameState.Playing);
                onClosed?.Invoke();
            });
        }
    }
}
