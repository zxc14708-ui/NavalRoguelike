using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Game.World
{
    /// <summary>
    /// 로우폴리 적 군항 배치(G 묶음, 2026-12-07 — `Docs/LOWPOLY_ENV_PLAN_2026-12-03.md` 9-2 G). 판 시드로 셋 중 하나:
    ///   화물항 HBR_Layout_Cargo(컨테이너 크레인 2 — Pivot_Boom · Pivot_Boom_02 오르내림) · 잠수함 기지 HBR_Layout_SubBase · 연료항 HBR_Layout_Fuel(Snap_Tanker에 IND_MooredTanker).
    /// 규칙: ① 배치 모델은 바다 = 모델 +Z라 군항 좌표(+z = 육지)에 180° 돌려 세운다(원점 = 안벽 가장자리 가운데, 높이 = 안벽 윗면).
    ///        FBX 축이 반대(−Z)로 들어온 경우가 있어(D 묶음) 메시 범위를 manifest 판정 상자와 비교해 뒤집혔으면 한 번 더 돌린다.
    ///       ② 잠수함 기지 · 연료항이면 예전 화물 돌제 · 화물선(CargoPort)과 그 판정을 세우지 않는다.
    ///       ③ 예전 시설 중 배치 판정 상자와 겹치는 것은 치운다(둘 중 하나만) — 안벽 부지 · 안벽 면 · 군함 부두 · 등대는 남긴다.
    ///       ⑥ 판정은 manifest 상자만(섬 층).
    /// 군함 부두 · BossBerth · EscortBerths · BatterySpots는 세 배치 모두 그대로(Codex verify.py가 4m 여유로 검사).
    /// </summary>
    public static partial class HarborBuilder
    {
        public static readonly string[] Layouts = { "HBR_Layout_Cargo", "HBR_Layout_SubBase", "HBR_Layout_Fuel" };
        private const string LayoutDir = "Environment/LowPoly/G/";

        /// <summary>검증 · 테스트용: 0 이상이면 판 시드 대신 이 배치. −1이면 시드. −2면 예전 군항만.</summary>
        public static int ForceLayout = -1;
        /// <summary>검증용: 마지막으로 세운 배치 이름(없으면 null) · 겹쳐서 치운 예전 시설 수 · 뒤집어 세웠는가.</summary>
        public static string LastLayout { get; private set; }
        public static int LastCleared { get; private set; }
        public static bool LastFlipped { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetLayoutStatics() { ForceLayout = -1; LastLayout = null; LastCleared = 0; LastFlipped = false; }

        private static readonly HashSet<string> Keep = new() { "Harbor yard", "Quay face", "Naval pier", "Naval pier edge L", "Naval pier edge R" };

        /// <summary>배치를 세운다. 예전 화물 부두(CargoPort)가 남았으면 true.</summary>
        private static bool ApplyLayout(Transform root, int seed)
        {
            LastLayout = null; LastCleared = 0; LastFlipped = false;
            if (ForceLayout == -2 || IslandBuilder.ArtDisabled) return true;
            int pick = ForceLayout >= 0 ? ForceLayout % Layouts.Length : (int)(((uint)(seed * 2654435761u) >> 8) % (uint)Layouts.Length);
            string name = Layouts[pick];
            var prefab = Resources.Load<GameObject>(LayoutDir + name);
            var boxes = ManifestBoxes(name);
            if (prefab == null || boxes.Count == 0) return true;

            // 예전 시설 목록(배치를 놓기 전 직계 자식)
            var legacy = new List<Transform>();
            foreach (Transform c in root) legacy.Add(c);

            // 배치 기준 노드: 군항 로컬 (0, 안벽 윗면, 0), 180°
            var holder = new GameObject("Layout " + name).transform;
            holder.SetParent(root, false);
            holder.localPosition = new Vector3(0f, DeckY, 0f);
            holder.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var model = IslandBuilder.PlaceKitModel(holder, LayoutDir + name, Vector3.zero, 0f);
            if (model == null) { Object.Destroy(holder.gameObject); return true; }

            // 축 확인: 메시 범위 가운데 z가 판정 상자 가운데 z와 반대 부호 쪽에 더 가까우면 뒤집혔다
            var meshB = BoundsIn(holder, model.transform);
            var boxB = new Bounds(boxes[0].center, boxes[0].size);
            foreach (var b in boxes) boxB.Encapsulate(new Bounds(b.center, b.size));
            if (Mathf.Abs(meshB.center.z + boxB.center.z) < Mathf.Abs(meshB.center.z - boxB.center.z) && Mathf.Abs(boxB.center.z) > 2f)
            {
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;
                LastFlipped = true;
            }

            // 판정 상자(섬 층)
            var solids = new GameObject("Layout solids").transform;
            solids.SetParent(holder, false);
            foreach (var b in boxes)
            {
                var col = new GameObject("Solid " + b.name).AddComponent<BoxCollider>();
                col.transform.SetParent(solids, false);
                col.transform.localPosition = b.center;
                col.size = b.size;
            }

            // 화물항이 아니면 예전 화물 돌제 · 화물선을 치운다(②). 그 밖에는 배치 상자와 겹치는 예전 시설만(③)
            bool cargoKept = true;
            var rects = new List<Rect>();
            foreach (var b in boxes)
            {
                var c = root.InverseTransformPoint(holder.TransformPoint(b.center));
                var e = new Vector2(b.size.x, b.size.z) * 0.5f + new Vector2(0.4f, 0.4f);   // 180°라 축이 그대로 맞는다(부호만 바뀜)
                rects.Add(new Rect(c.x - e.x, c.z - e.y, e.x * 2f, e.y * 2f));
            }
            foreach (var t in legacy)
            {
                if (t == null || Keep.Contains(t.name) || t.name.StartsWith("Quay coping") || t.name.StartsWith("Quay safety")) continue;
                bool cargo = t.name == "Codex CargoPort" || t.name == "Cargo pier collider" || t.name.StartsWith("Moored ");
                bool clear = cargo && name != "HBR_Layout_Cargo";
                if (!clear)
                {
                    var r = LocalRect(root, t);
                    if (r.HasValue) foreach (var rect in rects) if (rect.Overlaps(r.Value)) { clear = true; break; }
                }
                if (!clear) continue;
                if (cargo) cargoKept = false;
                Object.Destroy(t.gameObject);
                LastCleared++;
            }
            if (!cargoKept)   // 화물 부두 일부가 치워졌으면 판정 · 정박선도 같이
                foreach (var t in legacy)
                    if (t != null && (t.name == "Codex CargoPort" || t.name == "Cargo pier collider" || t.name.StartsWith("Moored "))) Object.Destroy(t.gameObject);

            // 움직임 · 정박 유조선
            var booms = new List<Transform>();
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) if (t.name.StartsWith("Pivot_Boom")) booms.Add(t);
            if (booms.Count > 0) model.AddComponent<BoomCycle>().Init(booms);
            var snap = IslandBuilder.FindDeep(model.transform, "Snap_Tanker");
            if (snap != null) PlaceLayoutTanker(holder, snap, boxes);

            LowPolyMaterials.Apply(holder.gameObject);
            LastLayout = name;
            return cargoKept;
        }

        /// <summary>Snap_Tanker에 유조선 루트를 자리 · 회전 그대로. ShoreConnection(현측)이 잔교(manifest LandingPier — 없으면 육지) 쪽이 아니면 180° 돌린다. 판정 = 메시 범위 상자.</summary>
        private static void PlaceLayoutTanker(Transform holder, Transform snap, List<LayoutBox> boxes)
        {
            var prefab = Resources.Load<GameObject>(IslandBuilder.InlandKit + "IND_MooredTanker");
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, holder);
            go.name = "Moored tanker";
            go.AddComponent<KeepSharedMeshes>();
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
            go.transform.SetPositionAndRotation(new Vector3(snap.position.x, holder.position.y - DeckY + IslandBuilder.SeaY, snap.position.z),
                                                Quaternion.Euler(0f, snap.eulerAngles.y, 0f) * prefab.transform.rotation);
            var shore = IslandBuilder.FindDeep(go.transform, "ShoreConnection");
            if (shore != null)
            {
                // 잔교 쪽(없으면 육지 = holder −z)
                Vector3 toward = -holder.forward;
                foreach (var box in boxes)
                    if (box.name == "LandingPier") { toward = holder.TransformPoint(box.center) - go.transform.position; toward.y = 0f; break; }
                if (Vector3.Dot(shore.position - go.transform.position, toward) < 0f)
                    go.transform.RotateAround(go.transform.position, Vector3.up, 180f);
            }
            var b = BoundsIn(holder, go.transform);
            var col = new GameObject("Moored tanker solid").AddComponent<BoxCollider>();
            col.transform.SetParent(holder, false);
            float lo = holder.InverseTransformPoint(new Vector3(0f, IslandBuilder.SeaY - 1f, 0f)).y;
            col.center = new Vector3(b.center.x, (Mathf.Min(b.min.y, lo) + b.max.y) * 0.5f, b.center.z);
            col.size = new Vector3(b.size.x, b.max.y - Mathf.Min(b.min.y, lo), b.size.z);
        }

        private static Bounds BoundsIn(Transform space, Transform target)
        {
            var inv = space.worldToLocalMatrix;
            var b = new Bounds(); bool any = false;
            foreach (var mf in target.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = inv * mf.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var q = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { b = new Bounds(q, Vector3.zero); any = true; } else b.Encapsulate(q);
                }
            }
            return b;
        }

        /// <summary>예전 시설 하나의 수평 범위(군항 로컬). 렌더러도 콜라이더도 없으면 null. 0.3m 안쪽으로 줄인다.</summary>
        private static Rect? LocalRect(Transform root, Transform t)
        {
            bool any = false;
            float x0 = 0, x1 = 0, z0 = 0, z1 = 0;
            void Add(Bounds wb)
            {
                for (int i = 0; i < 4; i++)
                {
                    var p = root.InverseTransformPoint(new Vector3((i & 1) == 0 ? wb.min.x : wb.max.x, wb.center.y, (i & 2) == 0 ? wb.min.z : wb.max.z));
                    if (!any) { x0 = x1 = p.x; z0 = z1 = p.z; any = true; }
                    else { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z); }
                }
            }
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) Add(r.bounds);
            if (!any) foreach (var c in t.GetComponentsInChildren<Collider>(true)) Add(c.bounds);
            if (!any) return null;
            const float shrink = 0.3f;
            if (x1 - x0 > 2f * shrink) { x0 += shrink; x1 -= shrink; }
            if (z1 - z0 > 2f * shrink) { z0 += shrink; z1 -= shrink; }
            return new Rect(x0, z0, x1 - x0, z1 - z0);
        }

        // ------------------------------------------------------------ manifest 판정 상자

        public readonly struct LayoutBox
        {
            public readonly string name; public readonly Vector3 center, size;
            public LayoutBox(string n, Vector3 c, Vector3 s) { name = n; center = c; size = s; }
        }

        private static readonly Dictionary<string, List<LayoutBox>> s_boxes = new();
        private static readonly Regex BoxRx = new(@"\{\s*""name""\s*:\s*""([^""]*)""\s*,\s*""center""\s*:\s*\[([^\]]*)\]\s*,\s*""size""\s*:\s*\[([^\]]*)\]\s*\}", RegexOptions.Compiled);

        /// <summary>LowPolyManifest.json에서 그 모델의 collision 상자 목록(유니티 축, 모델 기준). 없으면 빈 목록.</summary>
        public static List<LayoutBox> ManifestBoxes(string model)
        {
            if (s_boxes.TryGetValue(model, out var list)) return list;
            list = new List<LayoutBox>();
            s_boxes[model] = list;
            var text = Resources.Load<TextAsset>("Environment/LowPoly/LowPolyManifest")?.text;
            if (string.IsNullOrEmpty(text)) return list;
            int at = text.IndexOf("\"name\": \"" + model + "\"", System.StringComparison.Ordinal);
            if (at < 0) return list;
            int col = text.IndexOf("\"collision\"", at, System.StringComparison.Ordinal);
            int open = col >= 0 ? text.IndexOf('[', col) : -1;
            if (open < 0) return list;
            int depth = 0, close = -1;
            for (int i = open; i < text.Length; i++)
            {
                if (text[i] == '[') depth++;
                else if (text[i] == ']' && --depth == 0) { close = i; break; }
            }
            if (close < 0) return list;
            foreach (Match m in BoxRx.Matches(text.Substring(open, close - open + 1)))
            {
                var c = Vec(m.Groups[2].Value); var s = Vec(m.Groups[3].Value);
                if (c.HasValue && s.HasValue) list.Add(new LayoutBox(m.Groups[1].Value, c.Value, s.Value));
            }
            return list;
        }

        private static Vector3? Vec(string csv)
        {
            var p = csv.Split(',');
            if (p.Length != 3) return null;
            if (!float.TryParse(p[0].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) ||
                !float.TryParse(p[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var y) ||
                !float.TryParse(p[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var z)) return null;
            return new Vector3(x, y, z);
        }
    }

    /// <summary>컨테이너 크레인 붐이 천천히 오르내린다(Pivot_Boom — X축, 18초 주기 · 0~35°). 함선에서 170m 밖이면 멈춘다.</summary>
    public sealed class BoomCycle : MonoBehaviour
    {
        private Transform[] _booms;
        private Quaternion[] _rest;

        public void Init(List<Transform> booms)
        {
            _booms = booms.ToArray();
            _rest = new Quaternion[_booms.Length];
            for (int i = 0; i < _booms.Length; i++) _rest[i] = _booms[i].localRotation;
        }

        private void LateUpdate()
        {
            if (_booms == null) return;
            var gm = Game.Core.GameManager.Instance;
            if (gm != null && gm.Player != null && (gm.Player.transform.position - transform.position).sqrMagnitude > 170f * 170f) return;
            for (int i = 0; i < _booms.Length; i++)
            {
                if (_booms[i] == null) continue;
                float k = 0.5f - 0.5f * Mathf.Cos((Time.time / 18f + i * 0.37f) * Mathf.PI * 2f);
                _booms[i].localRotation = _rest[i] * Quaternion.Euler(-35f * k, 0f, 0f);
            }
        }
    }
}
