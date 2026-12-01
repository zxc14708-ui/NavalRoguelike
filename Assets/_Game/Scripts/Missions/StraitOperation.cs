using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Game.Combat;
using Game.Core;
using Game.Enemies;
using Game.Modules.Runtime;
using Game.Ship;
using Game.World;

namespace Game.Missions
{
    /// <summary>
    /// 2스테이지 작전(2026-12-01, Codex 11-26 제안 2단계 — 사용자 결정: 보급대 장면 8~10초 · 보상은 2단계 블록 3장 중 하나).
    ///   ① 입구 보급대: 수로 입구(기함 뒤쪽 반대 기슭)에 닻을 내린 보급선 2 · 호위 고속정 1. 무전 안내만 하고 적이 노리지 않는다
    ///      (표적 등록 · 판정 상자가 없다 — 적의 표적 고르기는 TargetRegistry만 본다).
    ///   ② 기슭 관측소: 한쪽 기슭 물가(앞쪽 200m)의 고정 적(ObservationPost). 붉은 점선 신호선이 출구 쪽으로(군항이 열리면 안벽 해안포대로) 이어진다.
    ///      부수면 신호선이 끊기고 군항 해안포대가 관측을 잃는다(CoastalBattery.SetBlinded — 사격 간격 ×1.6 · 사거리 ×0.7 · 흩어짐 ×1.8).
    ///      군항이 관측소 자리에 열리면 만 입구 바깥 기슭으로 옮긴다.
    ///   ③ 보스 격침 뒤 보급대 통과(PassageSeconds 9초, [Enter]로 넘김): 기함 뒤에서 보급대가 수로를 따라 올라와 지나가고,
    ///      선두 보급선이 기함 옆에 붙어 호스로 탄약을 건넨다(RefillAt 5.5초 · 넘기면 바로). 장면이 끝나야 정비(보상) 화면이 열린다(StageDirector).
    ///   ④ 다음 정비 보상: 무작위 2단계 블록 3장 중 하나(RefitController.BeginBossReward convoyReward · RefitDraft.DrawConvoyCards).
    /// 현대 판의 좁은 수로(2스테이지)에서만. 스테이지 시작(StageDirector.BeginStage)에서 열고, 다음 스테이지 시작 · 승리에서 치운다.
    /// </summary>
    public sealed class StraitOperation : MonoBehaviour
    {
        public const float PostAhead = 200f, PostShoreInset = 2.2f;
        public const float PassageSeconds = 9f, RefillAt = 5.5f, HoseFrom = 3.6f, HoseUntil = 7.2f;
        private const float WaterLine = 0.12f;
        private static readonly Color SignalColor = new(1f, 0.42f, 0.22f, 0.8f);

        public static StraitOperation Instance { get; private set; }
        /// <summary>이번 스테이지에 작전이 열려 있다.</summary>
        public static bool Active => Instance != null && Instance._active;
        /// <summary>관측소를 부숴 신호선이 끊겼다.</summary>
        public static bool SignalCut => Instance != null && Instance._active && Instance._signalCut;
        /// <summary>보스 격침 뒤 보급대 통과 장면을 틀어야 하는가.</summary>
        public static bool WantsPassage => Active && Instance._ship != null && !Instance._passageDone;

        // 검증용
        public ObservationPost Post => _post;
        public int ConvoyCount => _convoy.Count;
        public IReadOnlyList<Transform> ConvoyShips => _convoy;
        public int SignalLineCount { get { int n = 0; foreach (var l in _lines) if (l != null && l.enabled) n++; return n; } }
        public IReadOnlyList<LineRenderer> SignalLines => _lines;
        public bool PassagePlaying { get; private set; }
        public float PassageElapsed { get; private set; }
        public bool PassageSkipped { get; private set; }
        public int LastRefilled { get; private set; } = -1;
        public float LeadClosest { get; private set; } = 999f;
        public bool HoseShown { get; private set; }
        public int PostMoves { get; private set; }

        private ShipController _ship;
        private bool _active, _signalCut, _passageDone, _battleSeen, _skipRequested;
        private int _side = 1;
        private float _postAlong, _radioAt;
        private ObservationPost _post;
        private readonly List<Transform> _convoy = new();
        private readonly List<float> _bobPhase = new();
        private readonly List<LineRenderer> _lines = new();
        private readonly List<Vector3> _ends = new();
        private LineRenderer _hose;
        private static Material s_signalMat, s_hoseMat;

        // ------------------------------------------------------------ 열기 · 닫기

        public static void BeginStage(ShipController ship, int stageNumber, bool ww2)
        {
            EndStage();
            if (ww2 || ship == null || !SeaRegion.IsStrait) return;
            if (Instance == null) new GameObject("Strait operation").AddComponent<StraitOperation>();
            Instance.Open(ship);
        }

        /// <summary>작전 정리(다음 스테이지 · 승리 · 검사). 진행 중인 통과 장면도 멈춘다(콜백은 부르지 않는다).</summary>
        public static void EndStage()
        {
            if (Instance == null) return;
            Instance.StopAllCoroutines();
            Instance.Cleanup();
        }

        private void Awake()
        {
            Instance = this;
            SeaRegion.HarborChanged += OnHarborChanged;
            ObservationPost.Destroyed += OnPostDestroyed;
        }

        private void OnDestroy()
        {
            SeaRegion.HarborChanged -= OnHarborChanged;
            ObservationPost.Destroyed -= OnPostDestroyed;
            if (Instance == this) Instance = null;
        }

        private void Open(ShipController ship)
        {
            _ship = ship;
            _active = true;
            _signalCut = _passageDone = _battleSeen = false;
            PassagePlaying = PassageSkipped = HoseShown = false;
            LastRefilled = -1;
            LeadClosest = 999f;
            PostMoves = 0;
            _side = UnityEngine.Random.value < 0.5f ? -1 : 1;

            // ① 입구 보급대: 기함 뒤, 관측소 반대 기슭 쪽에 닻을 내린다
            float along = SeaRegion.Along(ship.transform.position);
            float lat = -_side * (SeaRegion.ChannelHalfWidth - 24f);
            AddConvoyShip(Game.Modules.Runtime.SupportFx.BuildSupplyShip(transform, 2), SeaRegion.ChannelPoint(along - 42f, lat));
            AddConvoyShip(Game.Modules.Runtime.SupportFx.BuildSupplyShip(transform, 1), SeaRegion.ChannelPoint(along - 64f, lat + _side * 2f));
            AddConvoyShip(Game.Modules.Runtime.SupportFx.BuildFastBoat(transform), SeaRegion.ChannelPoint(along - 30f, lat + _side * 9f));
            foreach (var t in _convoy) t.rotation = Quaternion.LookRotation(SeaRegion.ChannelAxis, Vector3.up);

            // ② 기슭 관측소
            _postAlong = along + PostAhead;
            PlacePost(_postAlong);

            GameEvents.RaiseBanner("보급대 무전: 수로 입구에 닻을 내렸습니다 — 출구 군항을 치면 지나가며 탄약을 넘기겠습니다");
            _radioAt = Time.time + 7f;
        }

        private void AddConvoyShip(Transform t, Vector3 pos)
        {
            if (t == null) return;
            pos.y = 0f;
            var root = new GameObject(t.name + " (convoy)").transform;
            root.SetParent(transform, false);
            root.position = pos;
            t.SetParent(root, false);
            t.localPosition = Vector3.zero;
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) Destroy(c);   // 판정 없음 — 적 · 포탄과 엮이지 않는다
            Game.View.ShipWake.Ensure(root.gameObject);
            _convoy.Add(root);
            _bobPhase.Add(UnityEngine.Random.value * 6f);
        }

        private void PlacePost(float along)
        {
            var spawner = EnemySpawner.Instance;
            if (spawner == null) return;
            Vector3 pos = PostSpot(along, out var rot);
            _post = spawner.SpawnFixed(ObservationPost.Definition, pos, rot) as ObservationPost;
            OnHarborChanged();   // 군항이 이미 그 자리에 열려 있으면 만 입구 바깥으로
        }

        private Vector3 PostSpot(float along, out Quaternion rot)
        {
            var field = IslandField.Instance;
            float shore = field != null ? IslandBuilder.BankShore(along, _side, field.Seed) : SeaRegion.ChannelHalfWidth;
            rot = Quaternion.LookRotation(-SeaRegion.ChannelRight * _side, Vector3.up);
            return SeaRegion.ChannelPoint(along, _side * (shore - PostShoreInset));
        }

        private void Cleanup()
        {
            _active = false;
            PassagePlaying = false;
            if (_post != null && _post.IsAlive) _post.RemoveWithoutReward();
            _post = null;
            foreach (var t in _convoy) if (t != null) Destroy(t.gameObject);
            _convoy.Clear();
            _bobPhase.Clear();
            foreach (var l in _lines) if (l != null) Destroy(l.gameObject);
            _lines.Clear();
            if (_hose != null) Destroy(_hose.gameObject);
            _hose = null;
        }

        // ------------------------------------------------------------ 관측소 · 신호선

        private static bool InHarborZone(Vector3 p) => SeaRegion.HarborActive && SeaRegion.HarborT(p) > SeaRegion.HarborEntranceT - 40f;

        /// <summary>군항이 관측소 자리에 열리면(기슭 모양이 만으로 바뀐다) 만 입구 바깥 기슭으로 옮긴다.</summary>
        private void OnHarborChanged()
        {
            if (!_active || _post == null || !_post.IsAlive || !InHarborZone(_post.transform.position)) return;
            float along = SeaRegion.HarborCenterAlong + (SeaRegion.HarborEntranceT - 46f) * SeaRegion.HarborDir;
            Vector3 pos = PostSpot(along, out var rot);
            _post.transform.SetPositionAndRotation(pos, rot);
            _postAlong = along;
            PostMoves++;
        }

        private void OnPostDestroyed(ObservationPost post)
        {
            if (!_active || post != _post) return;
            _signalCut = true;
            foreach (var l in _lines) if (l != null) Destroy(l.gameObject);
            _lines.Clear();
            Game.View.Explosions.Spawn(post.SignalPoint, 1f, Game.View.Explosions.Kind.Impact);
            BlindBatteries();
            GameEvents.RaiseBanner("기슭 관측소 파괴 — 신호선이 끊겼습니다. 군항 해안포대: 사격 간격 ×1.6 · 사거리 −30% · 탄착이 흩어집니다");
            CombatLog.Add("2스테이지 작전", "기슭 관측소 파괴 — 군항 해안포대 관측 상실");
        }

        private static HarborAssault Assault => EnemySpawner.Instance != null ? EnemySpawner.Instance.GetComponent<HarborAssault>() : null;

        private static void BlindBatteries()
        {
            var a = Assault;
            if (a == null) return;
            foreach (var b in a.Batteries)
                if (b is CoastalBattery cb && cb.IsAlive && !cb.Blinded) cb.SetBlinded(true);
        }

        private void Update()
        {
            if (!_active) return;
            BobAnchored();
            if (Time.time >= _radioAt && _radioAt > 0f)
            {
                _radioAt = 0f;
                if (_post != null && _post.IsAlive)
                    GameEvents.RaiseBanner("보급대 무전: 앞쪽 기슭에 적 관측소 — 붉은 신호선으로 출구 군항 포대와 이어져 있습니다. 부수면 포대가 눈을 잃습니다");
            }
            var assault = Assault;
            if (!_battleSeen && assault != null && assault.State == HarborAssault.Step.Battle)
            {
                _battleSeen = true;
                if (_signalCut) GameEvents.RaiseBanner("관측소가 끊긴 군항 해안포대 — 사격이 느리고 빗나갑니다");
            }
            if (_signalCut) { BlindBatteries(); return; }
            if (_post == null || !_post.IsAlive) { HideLines(); return; }
            UpdateSignalLines(assault);
        }

        private void BobAnchored()
        {
            if (PassagePlaying) return;
            for (int i = 0; i < _convoy.Count; i++)
            {
                var t = _convoy[i];
                if (t == null) continue;
                var p = t.position;
                p.y = Mathf.Sin(Time.time * 0.9f + _bobPhase[i]) * 0.07f;
                t.position = p;
                t.rotation = Quaternion.LookRotation(SeaRegion.ChannelAxis, Vector3.up) * Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 0.7f + _bobPhase[i]) * 1.2f);
            }
        }

        private void UpdateSignalLines(HarborAssault assault)
        {
            _ends.Clear();
            if (assault != null && assault.State == HarborAssault.Step.Battle)
            {
                foreach (var b in assault.Batteries) if (b != null && b.IsAlive) _ends.Add(b.transform.position + Vector3.up * 3f);
            }
            else if (SeaRegion.HarborActive)
            {
                foreach (var s in HarborBuilder.BatterySpots) _ends.Add(HarborBuilder.ToWorld(s) + Vector3.up * 3f);
            }
            if (_ends.Count == 0)
            {
                // 군항이 아직 없다: 기슭을 따라 출구 쪽(앞)으로
                var field = IslandField.Instance;
                float a = _postAlong + 240f;
                float shore = field != null ? IslandBuilder.BankShore(a, _side, field.Seed) : SeaRegion.ChannelHalfWidth;
                _ends.Add(SeaRegion.ChannelPoint(a, _side * (shore - 6f)) + Vector3.up * 3f);
            }
            while (_lines.Count < _ends.Count) _lines.Add(MakeLine("Observation signal line", SignalColor, 0.32f, SignalMaterial()));
            Vector3 from = _post.SignalPoint;
            for (int i = 0; i < _lines.Count; i++)
            {
                var l = _lines[i];
                bool on = i < _ends.Count;
                l.enabled = on;
                if (!on) continue;
                Vector3 to = _ends[i];
                float len = Vector3.Distance(from, to);
                l.positionCount = 2;
                l.SetPosition(0, from);
                l.SetPosition(1, to);
                l.material.mainTextureScale = new Vector2(len / 3f, 1f);   // 3m마다 점선 하나
                l.material.mainTextureOffset = new Vector2(-Time.time * 1.6f, 0f);   // 신호가 포대 쪽으로 흐른다
            }
        }

        private void HideLines() { foreach (var l in _lines) if (l != null) l.enabled = false; }

        // ------------------------------------------------------------ ③ 보스 격침 뒤 보급대 통과

        /// <summary>보급대 통과 장면을 틀고, 끝나거나 넘기면 onDone. 작전이 없으면 바로 onDone.</summary>
        public static void PlayPassage(Action onDone)
        {
            if (!WantsPassage) { onDone?.Invoke(); return; }
            Instance.StartCoroutine(Instance.Passage(onDone));
        }

        /// <summary>검증용 · [Enter]: 통과 장면을 넘긴다.</summary>
        public void Skip() { if (PassagePlaying) _skipRequested = true; }

        private IEnumerator Passage(Action onDone)
        {
            _passageDone = true;
            PassagePlaying = true;
            PassageSkipped = _skipRequested = false;
            PassageElapsed = 0f;
            LeadClosest = 999f;
            LastRefilled = -1;
            HideLines();
            if (_post != null && _post.IsAlive) _post.RemoveWithoutReward();   // 보통은 ClearAll이 이미 치웠다

            var ship = _ship;
            Vector3 p0 = Flat(ship.transform.position);
            // 방향: 군항이 있으면 앞쪽이 70m 넘게 트인 쪽(안벽에 들이받지 않게), 없으면 물길 방향
            Vector3 dir = SeaRegion.ChannelAxis;
            if (SeaRegion.HarborActive)
                dir = SeaRegion.HarborQuayOffset - SeaRegion.HarborT(p0) > 75f ? SeaRegion.HarborForward : -SeaRegion.HarborForward;
            Vector3 right = new(dir.z, 0f, -dir.x);
            float side = SeaRegion.WaterRoom(p0 + right * 22f) >= SeaRegion.WaterRoom(p0 - right * 22f) ? 1f : -1f;

            // 출발 자리: 기함 뒤 · 옆 차선
            Vector3[] start =
            {
                p0 - dir * 60f + right * (side * 13f),   // 선두 보급선(기함 옆에 붙는다)
                p0 - dir * 88f + right * (side * 24f),   // 둘째 보급선(지나간다)
                p0 - dir * 46f + right * (side * 30f),   // 호위 고속정
            };
            for (int i = 0; i < _convoy.Count && i < start.Length; i++)
            {
                var t = _convoy[i];
                if (t == null) continue;
                Vector3 s = start[i];
                SeaRegion.ClampToChannel(ref s, 6f);
                t.SetPositionAndRotation(s, Quaternion.LookRotation(dir, Vector3.up));
            }
            GameEvents.RaiseBanner("보급대 수로 통과 — 선두 보급선이 기함 옆에 붙어 탄약을 건넵니다   [Enter] 넘기기");

            var lead = _convoy.Count > 0 ? _convoy[0] : null;
            float leadSpeed = 13f, slotSide = 0f;
            while (PassageElapsed < PassageSeconds)
            {
                yield return null;
                var gm = GameManager.Instance;
                if (gm != null && gm.State != GameState.Playing) continue;   // 일시 정지 중에는 멈춘다
                var kb = Keyboard.current;
                if (kb != null && PassageElapsed > 0.4f && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) _skipRequested = true;
                if (_skipRequested) { PassageSkipped = true; break; }
                float dt = Time.deltaTime;
                PassageElapsed += dt;
                Vector3 me = Flat(ship.transform.position);

                // 선두: 기함 옆 자리로 다가가(감속) 붙어 있다가 HoseUntil 뒤 앞으로 빠진다
                if (lead != null)
                {
                    // 옆 자리는 기함 침로 기준(기함과 나란히) — 물이 더 넓은 쪽 현
                    Vector3 sf = Flat(ship.transform.forward);
                    if (sf.sqrMagnitude < 1e-4f) sf = dir;
                    sf.Normalize();
                    Vector3 sr = new(sf.z, 0f, -sf.x);
                    if (slotSide == 0f) slotSide = SeaRegion.WaterRoom(me + sr * 12f) >= SeaRegion.WaterRoom(me - sr * 12f) ? 1f : -1f;
                    Vector3 slot = me + sr * (slotSide * 10.5f);
                    Vector3 pos = Flat(lead.position);
                    Vector3 face;
                    if (PassageElapsed < HoseUntil)
                    {
                        Vector3 to = slot - pos;
                        float want = Mathf.Clamp(to.magnitude * 1.4f, 0f, 16f);
                        leadSpeed = Mathf.MoveTowards(leadSpeed, want, 10f * dt);
                        pos += to.normalized * Mathf.Min(to.magnitude, leadSpeed * dt);
                        // 멀면 다가가는 쪽을, 가까우면(12m 안) 기함과 같은 침로를 본다
                        face = to.magnitude > 12f ? Flat(to).normalized : sf;
                    }
                    else
                    {
                        leadSpeed = Mathf.MoveTowards(leadSpeed, 13f, 6f * dt);
                        face = Vector3.Slerp(Flat(lead.forward).normalized, dir, Mathf.Clamp01(dt * 0.9f));
                        pos += face * (leadSpeed * dt);
                    }
                    // 기함 선체와 겹치지 않게 8.5m 안으로는 들어오지 않는다(다가오는 길이 기함을 가로질러도 바깥으로 돈다)
                    Vector3 off = pos - me;
                    if (off.sqrMagnitude < 8.5f * 8.5f) pos = me + (off.sqrMagnitude > 1e-4f ? off.normalized : sr * slotSide) * 8.5f;
                    SeaRegion.ClampToChannel(ref pos, 5f);
                    var rot = Quaternion.RotateTowards(Quaternion.LookRotation(Flat(lead.forward).sqrMagnitude > 1e-4f ? Flat(lead.forward) : dir, Vector3.up),
                                                       Quaternion.LookRotation(face.sqrMagnitude > 1e-4f ? face : dir, Vector3.up), 70f * dt);
                    lead.SetPositionAndRotation(new Vector3(pos.x, Mathf.Sin(Time.time * 1.2f) * 0.06f, pos.z), rot);
                    LeadClosest = Mathf.Min(LeadClosest, Vector3.Distance(Flat(lead.position), me));
                    UpdateHose(lead, ship, PassageElapsed >= HoseFrom && PassageElapsed < HoseUntil && Vector3.Distance(Flat(lead.position), slot) < 4f);
                }
                // 나머지: 차선을 따라 지나간다
                for (int i = 1; i < _convoy.Count; i++)
                {
                    var t = _convoy[i];
                    if (t == null) continue;
                    Vector3 pos = t.position + dir * ((i == 2 ? 15f : 11.5f) * dt);
                    SeaRegion.ClampToChannel(ref pos, 5f);
                    pos.y = Mathf.Sin(Time.time * 1.1f + i) * 0.06f;
                    t.SetPositionAndRotation(pos, Quaternion.LookRotation(dir, Vector3.up));
                }
                if (LastRefilled < 0 && PassageElapsed >= RefillAt) Refill(ship);
            }
            if (LastRefilled < 0) Refill(ship);
            PassagePlaying = false;
            if (_hose != null) { Destroy(_hose.gameObject); _hose = null; }
            foreach (var t in _convoy) if (t != null) Destroy(t.gameObject);
            _convoy.Clear();
            _bobPhase.Clear();
            onDone?.Invoke();
        }

        private void Refill(ShipController ship)
        {
            int n = 0;
            var grid = ship != null ? ship.Grid : null;
            if (grid != null)
                foreach (var m in grid.Modules)
                    if (m?.Runtime is IAmmoUser user && user.Ammo != null && !user.Ammo.Infinite && user.Ammo.Current < user.Ammo.Capacity)
                    { user.Ammo.Refill(); n++; }
            LastRefilled = n;
            GameEvents.RaiseBanner(n > 0 ? $"보급대 보급 완료 — 무장 {n}기 탄약 가득" : "보급대 보급 완료 — 탄약은 이미 가득합니다");
            CombatLog.Add("2스테이지 작전", $"보급대 통과: 탄약 보급 {n}기");
        }

        private void UpdateHose(Transform lead, ShipController ship, bool show)
        {
            if (!show)
            {
                if (_hose != null) _hose.enabled = false;
                return;
            }
            if (_hose == null)
            {
                if (s_hoseMat == null) s_hoseMat = Game.Ship.SignatureFx.Lit(new Color(0.12f, 0.12f, 0.12f), 0.3f);
                _hose = MakeLine("Convoy supply hose", Color.white, 0.22f, s_hoseMat);
                _hose.alignment = LineAlignment.View;
                _hose.positionCount = 12;
            }
            _hose.enabled = true;
            HoseShown = true;
            Vector3 me = ship.transform.position;
            Transform socket = null;
            float best = float.MaxValue;
            foreach (var t in lead.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("TransferPoint", StringComparison.Ordinal)) continue;
                float d = (t.position - me).sqrMagnitude;
                if (d < best) { best = d; socket = t; }
            }
            Vector3 a = socket != null ? socket.position : lead.position + Vector3.up * 2.5f;
            Vector3 toLead = Flat(lead.position - me);
            Vector3 b = me + (toLead.sqrMagnitude > 0.01f ? toLead.normalized : Vector3.right) * 1.6f + Vector3.up * 1.6f;
            for (int i = 0; i < 12; i++)
            {
                float t = i / 11f;
                float sway = Mathf.Sin(Time.time * 1.6f + t * 3f) * 0.12f;
                _hose.SetPosition(i, Vector3.Lerp(a, b, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * (1.1f + sway)));
            }
        }

        // ------------------------------------------------------------ 도움

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        private LineRenderer MakeLine(string name, Color color, float width, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.material = mat;   // 신호선은 점선이 흐르도록 줄마다 사본
            line.startColor = line.endColor = color;
            line.startWidth = line.endWidth = width;
            line.useWorldSpace = true;
            line.textureMode = LineTextureMode.Tile;
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        /// <summary>붉은 점선(흰 반 · 빈 반) — Sprites/Default에 줄무늬 텍스처.</summary>
        private static Material SignalMaterial()
        {
            if (s_signalMat != null) return s_signalMat;
            var tex = new Texture2D(16, 2, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "Signal dash" };
            for (int x = 0; x < 16; x++)
                for (int y = 0; y < 2; y++)
                    tex.SetPixel(x, y, x < 9 ? Color.white : new Color(1f, 1f, 1f, 0f));
            tex.Apply();
            var shader = Shader.Find("Sprites/Default");
            s_signalMat = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit")) { name = "Observation signal (Runtime)", mainTexture = tex };
            return s_signalMat;
        }
    }
}
