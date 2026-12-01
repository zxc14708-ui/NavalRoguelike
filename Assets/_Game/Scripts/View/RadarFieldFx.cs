using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Game.Combat;

namespace Game.View
{
    /// <summary>
    /// 레이더망 장판 연출(2026-11-20, 범용 초계함 고유 스킬). 수면에 레이더 화면 문양을 눕혀 배를 따라다니게 한다(북쪽 = 화면 위, 배가 돌아도 문양은 그대로).
    ///   - 문양(코드로 그린 텍스처): 옅은 바탕 · 격자 · 거리 고리(1/3 · 2/3 조금 진하게, 1/6 · 1/2 · 5/6 옅게) · 바깥 방위 고리(5° · 10° · 30° 눈금) · 십자선.
    ///     2026-12-01: 선이 굵어 시야를 가린다 → 레이더 콘솔처럼 가는 선. 텍스처(1024px)가 장판(약 98m)에 3배 넘게 늘어나 1텍셀 선도 화면 6px로 굵었다
    ///     → 선을 메시로 그린다(월드 폭 고정: 거리 고리 0.14m · 방위 고리 0.16m · 가는 고리 0.07m · 격자 0.05m — 화면 약 2~5px). 바탕만 옅은 원판. 퍼지는 고리 1.1 → 0.3m.
    ///   - 방위 숫자 000 · 030 … 330, 거리 숫자(m) — HUD 글꼴을 빌린다(없으면 숫자 없이).
    ///   - 회전 스윕(잔광 꼬리) · 스윕이 적 위를 지나면 초록 에코(잠수함은 하늘색으로 크게).
    ///   - 펼침: 0.45초에 중심에서 퍼지며 번쩍 · 3초마다 바깥으로 퍼지는 고리 · 끝: 0.5초에 옅어지며 사라진다.
    /// </summary>
    public sealed class RadarFieldFx : MonoBehaviour
    {
        public static readonly Color Green = new(0.38f, 1f, 0.5f);
        private const float SweepSeconds = 2.4f, PulseEvery = 3f;
        private static Sprite s_sweep;
        private static TMP_FontAsset s_font;

        private Transform _ship;
        private float _radius, _until, _age, _endAt = -1f, _sweep, _pulse;
        private SpriteRenderer _sweepRenderer;
        private Mesh _lines;               // 문양 선(메시) — 색은 매 프레임 정점 색으로(번쩍 · 숨쉬기 · 사라짐)
        private Color[] _lineColors;
        private float[] _lineAlpha;
        private Mesh _lead;                // 스윕 앞선(가는 메시)
        private Color[] _leadColors;
        private Transform _scaled;   // 문양 · 스윕만 반경만큼 키운다(글자는 크기 그대로, 자리만 옮김)
        private readonly List<(TMP_Text text, Vector3 dir, float fraction)> _labels = new();
        private static readonly float[] ThinRings = { 1f / 6f, 0.5f, 5f / 6f }, ThickRings = { 1f / 3f, 2f / 3f };

        public static RadarFieldFx Active { get; private set; }
        /// <summary>검증용: 지금 펼친 정도(0~1) · 에코 수.</summary>
        public float Open { get; private set; }
        public int Echoes { get; private set; }

        public static RadarFieldFx Begin(Transform ship, float radius, float duration)
        {
            if (ship == null) return null;
            if (Active != null) Destroy(Active.gameObject);
            var go = new GameObject("Radar field");
            var fx = go.AddComponent<RadarFieldFx>();
            fx.Init(ship, radius, duration);
            Active = fx;
            return fx;
        }

        public void End() { if (_endAt < 0f) _endAt = Time.time; }

        /// <summary>그 자리에 에코 한 번(잠수함은 하늘색 · 크게).</summary>
        public void Echo(Vector3 at, bool submarine)
        {
            Echoes++;
            var c = submarine ? new Color(0.45f, 0.95f, 1f, 0.95f) : new Color(Green.r, Green.g, Green.b, 0.9f);
            DecorFx.Emit(DecorFx.Flash, new Vector3(at.x, 0.4f, at.z), Vector3.zero, submarine ? 0.5f : 0.3f, submarine ? 5f : 3.2f, c);
        }

        private void Init(Transform ship, float radius, float duration)
        {
            _ship = ship; _radius = radius; _until = Time.time + duration;
            _scaled = new GameObject("Scaled").transform;
            _scaled.SetParent(transform, false);
            BuildLines();
            _sweepRenderer = Flat("Radar sweep", Sweep(), 31);
            BuildLead();
            BuildLabels();
            Game.Ship.SignatureFx.Ring(ship.position, radius, 0.7f, new Color(Green.r, Green.g, Green.b, 0.85f), 0.4f, 2, 0.15f);
            Explosions.FlashLight(ship.position + Vector3.up * 2f, 0.3f, Green);
            LateUpdate();
        }

        private SpriteRenderer Flat(string name, Sprite sprite, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_scaled, false);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);   // 눕힌다: 텍스처 위쪽 = 북(+Z)
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;
            return sr;
        }

        private void BuildLabels()
        {
            if (s_font == null)
            {
                var any = FindFirstObjectByType<TMP_Text>();
                s_font = any != null ? any.font : TMP_Settings.defaultFontAsset;
            }
            if (s_font == null) return;
            for (int b = 0; b < 360; b += 30)
                Label(b.ToString("000"), b, 0.93f, b % 90 == 0 ? 24f : 18f);   // TMP 3D: 글자 크기 10 ≈ 높이 약 0.7m
            // 거리 숫자(m): 동쪽 선을 따라 굵은 고리 · 바깥 고리
            foreach (float f in new[] { 1f / 3f, 2f / 3f })
                Label($"{_radius * f:0}m", 90f, f + 0.06f, 15f, 0.55f);
        }

        private void Label(string text, float bearing, float radiusFraction, float size, float alpha = 1f)
        {
            var go = new GameObject("Radar label " + text);
            go.transform.SetParent(transform, false);
            float a = bearing * Mathf.Deg2Rad;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var t = go.AddComponent<TextMeshPro>();
            t.font = s_font;
            t.text = text;
            t.fontSize = size;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.rectTransform.sizeDelta = new Vector2(12f, 4f);
            t.color = new Color(Green.r, Green.g, Green.b, alpha);
            var mr = t.GetComponent<MeshRenderer>();
            if (mr != null) { mr.sortingOrder = 32; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; }
            _labels.Add((t, new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), radiusFraction));   // 1 = 장판 반경(방위 고리)
        }

        private void LateUpdate()
        {
            if (_ship == null || !_ship.gameObject.activeInHierarchy) { Destroy(gameObject); return; }
            float dt = Time.deltaTime;
            _age += dt;
            if (_endAt < 0f && Time.time >= _until) End();
            float fade = _endAt >= 0f ? Mathf.Clamp01(1f - (Time.time - _endAt) / 0.5f) : 1f;
            if (fade <= 0f) { Destroy(gameObject); return; }

            // 펼침: 0.45초에 퍼짐(살짝 넘쳤다 돌아옴)
            float u = Mathf.Clamp01(_age / 0.45f);
            Open = u < 1f ? 1f - Mathf.Pow(1f - u, 3f) * Mathf.Cos(u * 5f) * 0.9f - 0.1f * (1f - u) : 1f;
            Open = Mathf.Clamp(Open, 0f, 1.06f);
            transform.position = new Vector3(_ship.position.x, 0.14f, _ship.position.z);
            float scale = _radius / 0.92f * Mathf.Lerp(0.96f, 1f, fade) * Open;   // 문양 방위 고리(0.92) = 반경
            _scaled.localScale = Vector3.one * scale;

            float flash = _age < 0.6f ? 1f - _age / 0.6f : 0f;
            float breathe = 0.85f + 0.15f * Mathf.Sin(Time.time * 3f);
            var c = Color.Lerp(Green, Color.white, flash * 0.5f);
            float mul = (0.75f + 0.25f * flash) * breathe * fade;
            for (int i = 0; i < _lineColors.Length; i++) { var lc0 = c; lc0.a = _lineAlpha[i] * mul; _lineColors[i] = lc0; }
            _lines.colors = _lineColors;
            var sc = Green; sc.a = 0.7f * fade;
            _sweepRenderer.color = sc;
            var ld = Green; ld.a = 0.9f * fade;
            for (int i = 0; i < _leadColors.Length; i++) _leadColors[i] = ld;
            _lead.colors = _leadColors;
            foreach (var (t, dir, f) in _labels)
            {
                if (t == null) continue;
                t.transform.localPosition = dir * (f * _radius * Open) + Vector3.up * 0.02f;
                var lc = t.color; lc.a = Mathf.Min(1f, fade * Mathf.Clamp01(Open) * (t.fontSize < 20f ? 0.55f : 0.85f)); t.color = lc;
            }

            // 스윕(시계 방향 — 방위가 늘어나는 쪽) · 에코
            float prev = _sweep;
            _sweep = Mathf.Repeat(_sweep + 360f * dt / SweepSeconds, 360f);
            _sweepRenderer.transform.localRotation = Quaternion.Euler(90f, _sweep, 0f);
            if (_endAt < 0f) SweepEchoes(prev, _sweep);

            _pulse -= dt;
            if (_endAt < 0f && _age > 0.5f && _pulse <= 0f)
            {
                _pulse = PulseEvery;
                Game.Ship.SignatureFx.Ring(_ship.position, _radius, 1.1f, new Color(Green.r, Green.g, Green.b, 0.45f), 0.3f);
            }
        }

        private void SweepEchoes(float from, float to)
        {
            Vector3 c = _ship.position;
            float r2 = _radius * _radius;
            foreach (var kind in new[] { TargetKind.Surface, TargetKind.Aircraft })
            {
                var list = TargetRegistry.HostileTo(CombatFaction.Player, kind);
                for (int i = 0; i < list.Count; i++)
                {
                    var t = list[i];
                    if (t == null || !t.IsAlive || t.Transform == null) continue;
                    Vector3 d = t.Transform.position - c; d.y = 0f;
                    if (d.sqrMagnitude > r2 || d.sqrMagnitude < 1f) continue;
                    float bearing = Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 360f);
                    bool crossed = from <= to ? bearing > from && bearing <= to : bearing > from || bearing <= to;
                    if (crossed) Echo(t.Transform.position, false);
                }
            }
        }

        private void OnDestroy()
        {
            if (Active == this) Active = null;
            if (_lines != null) Destroy(_lines);
            if (_lead != null) Destroy(_lead);
        }

        // ------------------------------------------------------------ 문양 선(메시, 2026-12-01)

        /// <summary>월드 폭(m) — 장판이 다 펼쳤을 때 화면에서 이 굵기(문양 단위는 방위 고리 0.92 = 반경).</summary>
        private const float WThick = 0.14f, WThin = 0.07f, WBearing = 0.16f, WRim = 0.08f, WCross = 0.07f, WGrid = 0.05f;

        /// <summary>검증용: 선 메시 정점 수.</summary>
        public int LineVertexCount => _lines != null ? _lines.vertexCount : 0;

        private void BuildLines()
        {
            var go = new GameObject("Radar lines");
            go.transform.SetParent(_scaled, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Game.Ship.SignatureFx.Additive;
            mr.sortingOrder = 30;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _lines = new Mesh { name = "RadarFieldLines" };
            _lines.MarkDynamic();
            var v = new List<Vector3>(8000); var a = new List<float>(8000); var t = new List<int>(12000);
            float k = 0.92f / Mathf.Max(1f, _radius);   // 월드 m → 문양 단위
            const float R = 0.92f;

            // 옅은 바탕(원판)
            Fan(v, a, t, R, 0.03f, 96);
            // 격자(0.125 간격, 원 안만) · 십자선
            for (int i = -7; i <= 7; i++)
            {
                float x = i * 0.125f;
                if (Mathf.Abs(x) >= R) continue;
                float h = Mathf.Sqrt(R * R - x * x);
                float w = (i == 0 ? WCross : WGrid) * k, al = i == 0 ? 0.32f : 0.13f;
                Seg(v, a, t, new Vector2(x, -h), new Vector2(x, h), w, al);
                Seg(v, a, t, new Vector2(-h, x), new Vector2(h, x), w, al);
            }
            foreach (float f in ThinRings) Ring(v, a, t, f * R, WThin * k, 0.4f);
            foreach (float f in ThickRings) Ring(v, a, t, f * R, WThick * k, 0.7f);
            Ring(v, a, t, R, WBearing * k, 0.9f);       // 방위 고리
            Ring(v, a, t, 1f, WRim * k, 0.55f);         // 맨 바깥 테
            Fan(v, a, t, 0.45f * k, 0.9f, 16);          // 가운데 점(지름 약 0.9m)
            // 방위 눈금: 5° 짧게 · 10° 중간 · 30° 길고 진하게
            for (int b = 0; b < 360; b += 5)
            {
                float len = b % 30 == 0 ? 1f : b % 10 == 0 ? 0.965f : 0.948f;
                float w = (b % 30 == 0 ? 0.13f : b % 10 == 0 ? 0.08f : 0.05f) * k;
                float rad = b * Mathf.Deg2Rad;
                var d = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
                Seg(v, a, t, d * R, d * len, w, b % 30 == 0 ? 0.9f : 0.55f);
            }
            _lineAlpha = a.ToArray();
            _lineColors = new Color[v.Count];
            _lines.SetVertices(v);
            _lines.colors = _lineColors;
            _lines.SetTriangles(t, 0);
            _lines.bounds = new Bounds(Vector3.zero, new Vector3(2.2f, 0.1f, 2.2f));
            mf.sharedMesh = _lines;
        }

        /// <summary>스윕 앞선: 스윕 스프라이트(눕힌 XY 평면) 자식으로 가운데 → 방위 고리까지 가는 띠.</summary>
        private void BuildLead()
        {
            var go = new GameObject("Radar sweep lead");
            go.transform.SetParent(_sweepRenderer.transform, false);
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Game.Ship.SignatureFx.Additive;
            mr.sortingOrder = 32;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            float w = 0.09f * 0.92f / Mathf.Max(1f, _radius) * 0.5f;
            _lead = new Mesh { name = "RadarSweepLead" };
            // 스프라이트 위쪽(+Y) = 북 = 앞선
            _lead.SetVertices(new List<Vector3> { new(-w, 0.02f, 0f), new(w, 0.02f, 0f), new(w, 0.92f, 0f), new(-w, 0.92f, 0f) });
            _leadColors = new Color[4];
            _lead.colors = _leadColors;
            _lead.SetTriangles(new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 }, 0);   // 양면(눕힌 각도와 상관없이 보이게)
            _lead.bounds = new Bounds(new Vector3(0f, 0.46f, 0f), new Vector3(0.1f, 1f, 0.1f));
            mf.sharedMesh = _lead;
        }

        private static Vector3 P(Vector2 p) => new(p.x, 0f, p.y);   // 문양 평면: x = 동, y(위) = 북(+Z)

        private static void Quad(List<Vector3> v, List<float> a, List<int> t, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float alpha)
        {
            int b = v.Count;
            v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
            a.Add(alpha); a.Add(alpha); a.Add(alpha); a.Add(alpha);
            // 양면 — 감김 방향과 상관없이 위에서 보이게
            t.Add(b); t.Add(b + 1); t.Add(b + 2); t.Add(b); t.Add(b + 2); t.Add(b + 3);
            t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2);
        }

        private static void Seg(List<Vector3> v, List<float> a, List<int> t, Vector2 p0, Vector2 p1, float width, float alpha)
        {
            Vector2 d = (p1 - p0).normalized, n = new Vector2(d.y, -d.x) * (width * 0.5f);
            Quad(v, a, t, P(p0 - n), P(p1 - n), P(p1 + n), P(p0 + n), alpha);
        }

        private static void Ring(List<Vector3> v, List<float> a, List<int> t, float r, float width, float alpha, int segs = 192)
        {
            float r0 = r - width * 0.5f, r1 = r + width * 0.5f;
            for (int i = 0; i < segs; i++)
            {
                float a0 = i * Mathf.PI * 2f / segs, a1 = (i + 1) * Mathf.PI * 2f / segs;
                Vector2 d0 = new(Mathf.Sin(a0), Mathf.Cos(a0)), d1 = new(Mathf.Sin(a1), Mathf.Cos(a1));
                Quad(v, a, t, P(d0 * r0), P(d0 * r1), P(d1 * r1), P(d1 * r0), alpha);
            }
        }

        private static void Fan(List<Vector3> v, List<float> a, List<int> t, float r, float alpha, int segs)
        {
            int c = v.Count;
            v.Add(Vector3.zero); a.Add(alpha);
            for (int i = 0; i < segs; i++)
            {
                float ang = i * Mathf.PI * 2f / segs;
                v.Add(P(new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * r)); a.Add(alpha);
            }
            for (int i = 0; i < segs; i++)
            {
                t.Add(c); t.Add(c + 1 + i); t.Add(c + 1 + (i + 1) % segs);
                t.Add(c); t.Add(c + 1 + (i + 1) % segs); t.Add(c + 1 + i);
            }
        }

        // ------------------------------------------------------------ 텍스처(흰색 + 알파, 색은 SpriteRenderer)

        private static Sprite Sweep()
        {
            if (s_sweep != null) return s_sweep;
            const int N = 512;
            var pixels = new Color32[N * N];
            const float tail = 70f;
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    var p = new Vector2((x + 0.5f) / N * 2f - 1f, (y + 0.5f) / N * 2f - 1f);
                    float r = p.magnitude, a = 0f;
                    if (r < 0.92f && r > 0.02f)
                    {
                        // 앞선(북, 0°)에서 반시계 쪽으로 꼬리(돌면 시계 방향으로 나아간다)
                        float behind = Mathf.Repeat(-Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg, 360f);
                        if (behind < tail) a = 0.3f * Mathf.Pow(1f - behind / tail, 2f);
                        // 앞선은 메시로 그린다(BuildLead) — 텍스처 선은 늘어나 굵어진다
                    }
                    pixels[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
                }
            s_sweep = MakeSprite(pixels, N);
            return s_sweep;
        }

        private static Sprite MakeSprite(Color32[] pixels, int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n / 2f);   // 반경 1 = 1 유닛
        }
    }
}
