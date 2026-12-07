using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using UnityEngine;
using Game.Combat;
using Game.Enemies;
using Game.World;

namespace Game.View
{
    /// <summary>
    /// 적 함정 해역 표식(2026-12-07, LOWPOLY 계획 4-6 · Codex EnemyRegionLivery_v1): 해역 깃발(깃대 포함) + 상부 구조 옆벽 문장(우현 · 좌현 대칭).
    ///   - 소켓: Resources/Environment/LowPoly/Livery/LiverySockets.json(모델 미터, 유니티 축 = 선체 루트 방향 · 선수 +Z · 우현 +X).
    ///   - 깃발 폭 = 선체 길이 × 13%(0.9~2.6m), 높이 = 폭 × 0.625. 아래 끝이 bottom, 선미 쪽(−Z)으로 펼친다. 깃대는 소켓 자리부터 깃발 위 끝까지.
    ///   - 모델 피벗(ModelPivot — 크기 · 파도 흔들림 포함) 아래 "Region livery" 틀에 붙인다(회전 레이더 노드 아래에는 붙이지 않는다).
    ///   - 색: 해역 테마의 LIV_Field · LIV_Trim · LIV_Emblem 칸(SeaTheme). 그림자 · 실루엣 · 판정 없음.
    ///   - 풀에서 다시 나오면 해역이 같을 때 그대로 쓰고, 해역이 바뀌었으면 새로 단다.
    /// 깃발 · 문장 모델은 축 변환과 상관없이 맞도록 붙인 뒤 실제 경계 · 법선을 재서 크기 · 방향을 맞춘다.
    /// </summary>
    public sealed class RegionLivery : MonoBehaviour
    {
        private const string Dir = "Environment/LowPoly/Livery/";
        public const float WidthPerLength = 0.13f, MinWidth = 0.9f, MaxWidth = 2.6f, HeightPerWidth = 0.625f;

        /// <summary>검증용: 켜면 달지 않는다.</summary>
        public static bool Disabled;
        /// <summary>검증용 집계: 새로 단 배 · 깃발 · 문장 수.</summary>
        public static int Ships, Flags, Emblems;

        public SeaKind Kind;

        /// <summary>적 프리팹 이름 → 모델(소켓 키). 프리팹 빌더(NavalPrefabBuilder)의 짝.</summary>
        private static readonly Dictionary<string, string> PrefabModel = new()
        {
            ["ENE_FastBoat"] = "EnemyFastBoat", ["ENE_SuicideBoat"] = "EnemySuicideBoat", ["ENE_UnmannedCraft"] = "EnemyUnmannedAttackCraft",
            ["ENE_TorpedoBoat"] = "EnemyTorpedoBoat", ["ENE_MissileBoat"] = "EnemyMissileBoat", ["ENE_ArtilleryBoat"] = "EnemyArtilleryBoat",
            ["ENE_ArmoredBoat"] = "EnemyArmoredAssaultBoat", ["ENE_RepairBoat"] = "EnemyRepairBoat", ["ENE_MineLayer"] = "EnemyMineLayer",
            ["ENE_PccCorvette"] = "EnemyPccCorvette", ["ENE_EwCorvette"] = "EnemyEwCorvette", ["ENE_BossCorvette"] = "EnemyModernCorvette",
            ["ENE_AaFrigate"] = "EnemyAirDefenseFrigate", ["ENE_Boss"] = "PatrolBoat_CoastalBoss", ["ENE_Boss2"] = "EnemyHybridBoss",
        };

        private struct Socket
        {
            public float Length, Bottom;
            public Vector3 FlagPos;
            public bool Mast, HasEmblem;
            public Vector3 EmblemPos, EmblemNormal;
            public float EmblemSize;
        }

        private static Dictionary<string, Socket> s_sockets;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_sockets = null;
            Ships = Flags = Emblems = 0;
        }

        public static string RegionName(SeaKind kind) => kind switch
        {
            SeaKind.Strait => "Channel",
            SeaKind.Open => "Open",
            SeaKind.InlandSea => "Inland",
            _ => "Archipelago",
        };

        /// <summary>적 프리팹 이름(복제 꼬리 무시)의 소켓 키(없으면 null).</summary>
        public static string ModelKey(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return null;
            string n = objectName.Replace("(Clone)", "").Trim();
            return PrefabModel.TryGetValue(n, out var key) ? key : null;
        }

        /// <summary>적대 수상함에 지금 해역 표식을 단다(여러 번 불러도 같다).</summary>
        public static void Apply(EnemyController enemy)
        {
            if (enemy == null || enemy.Faction != CombatFaction.Hostile || enemy.Kind != TargetKind.Surface) return;
            var existing = enemy.GetComponentInChildren<RegionLivery>(true);
            var theme = Disabled ? null : SeaTheme.Current;
            if (theme == null)
            {
                if (existing != null) existing.gameObject.SetActive(false);
                return;
            }
            if (existing != null)
            {
                if (existing.Kind == theme.Kind) { existing.gameObject.SetActive(true); return; }
                existing.gameObject.SetActive(false);
                Destroy(existing.gameObject);
            }
            string key = ModelKey(enemy.gameObject.name);
            if (key == null || !Sockets().TryGetValue(key, out var s)) return;
            var pivot = enemy.transform.Find("ModelPivot");
            if (pivot == null) return;
            Build(pivot, s, theme, enemy.gameObject.layer);
        }

        private static void Build(Transform pivot, Socket s, SeaTheme theme, int layer)
        {
            // 틀: 모델 피벗의 선수 보정(180°)을 되돌려 소켓 좌표(선수 +Z)를 그대로 쓴다. 크기는 피벗 것을 물려받는다.
            var frame = new GameObject("Region livery").transform;
            frame.SetParent(pivot, false);
            frame.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var livery = frame.gameObject.AddComponent<RegionLivery>();
            livery.Kind = theme.Kind;
            string region = RegionName(theme.Kind);

            float width = Mathf.Clamp(s.Length * WidthPerLength, MinWidth, MaxWidth);
            float height = width * HeightPerWidth;
            float top = s.Bottom + height;

            // 깃대: 소켓 자리(돛대 꼭대기 · 레이더 받침 · 선미 갑판)부터 깃발 위 끝까지 늘인다
            var pole = Place(Dir + "FLAG_Pole_Short", frame, s.FlagPos);
            if (pole != null)
            {
                var b = BoundsIn(pole, frame);
                float h = b.size.y;
                if (h > 0.01f)
                {
                    pole.localScale = new Vector3(1f, Mathf.Max(0.1f, top - s.FlagPos.y) / h, 1f);
                    b = BoundsIn(pole, frame);
                    pole.localPosition += new Vector3(s.FlagPos.x - b.center.x, s.FlagPos.y - b.min.y, s.FlagPos.z - b.center.z);
                }
            }

            // 깃발: 위 끝 = top, 깃대 쪽 가장자리 = 깃대 자리, 선미(−Z) 쪽으로 펼친다
            var flag = Place(Dir + "FLAG_Enemy_" + region, frame, new Vector3(s.FlagPos.x, top, s.FlagPos.z));
            if (flag != null)
            {
                var b = BoundsIn(flag, frame);
                if (b.size.y > 0.01f)
                {
                    if (b.center.z > flag.localPosition.z) flag.localRotation = Quaternion.Euler(0f, 180f, 0f) * flag.localRotation;
                    flag.localScale *= height / b.size.y;
                    b = BoundsIn(flag, frame);
                    flag.localPosition += new Vector3(s.FlagPos.x - b.center.x, top - b.max.y, s.FlagPos.z - b.max.z);
                    Flags++;
                }
            }

            // 문장: 우현(+X) · 좌현(−X) 대칭. 판의 앞면 법선을 재서 소켓 법선에 맞춘다(뒷면은 그리지 않는다)
            if (s.HasEmblem)
                for (int side = 1; side >= -1; side -= 2)
                {
                    var n = new Vector3(s.EmblemNormal.x * side, s.EmblemNormal.y, s.EmblemNormal.z).normalized;
                    var p = new Vector3(s.EmblemPos.x * side, s.EmblemPos.y, s.EmblemPos.z) + n * 0.012f;
                    var emb = Place(Dir + "EMB_Side_" + region, frame, p);
                    if (emb == null) continue;
                    var b0 = BoundsIn(emb, frame);   // 회전 전 — 판은 얇으니 가장 긴 변이 지름
                    float extent = Mathf.Max(0.01f, Mathf.Max(b0.size.x, Mathf.Max(b0.size.y, b0.size.z)));
                    var face = FaceNormal(emb, frame);
                    if (face.sqrMagnitude < 0.5f) face = Vector3.right;
                    var faceUp = Mathf.Abs(Vector3.Dot(face, Vector3.up)) > 0.9f ? Vector3.forward : Vector3.up;
                    emb.localRotation = Quaternion.LookRotation(n, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(face, faceUp)) * emb.localRotation;
                    emb.localScale *= s.EmblemSize / extent;
                    var b = BoundsIn(emb, frame);
                    emb.localPosition += p - b.center;
                    Emblems++;
                }

            foreach (var t in frame.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            foreach (var c in frame.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in frame.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            LowPolyMaterials.Apply(frame.gameObject, theme, solid: true);
            Ships++;
        }

        /// <summary>틀 아래 감쌈 노드(원점 · 회전 없음)에 모델을 임포트 그대로 넣는다. 감쌈 노드를 돌려준다.</summary>
        private static Transform Place(string path, Transform frame, Vector3 localPos)
        {
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null) return null;
            var wrap = new GameObject(prefab.name).transform;
            wrap.SetParent(frame, false);
            wrap.localPosition = localPos;
            var go = Instantiate(prefab, wrap, false);
            go.name = prefab.name;
            return wrap;
        }

        /// <summary>노드 아래 메시 경계(틀 좌표).</summary>
        private static Bounds BoundsIn(Transform node, Transform frame)
        {
            var w2f = frame.worldToLocalMatrix;
            bool any = false;
            var result = new Bounds(node.localPosition, Vector3.zero);
            foreach (var mf in node.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var m = w2f * mf.transform.localToWorldMatrix;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var q = m.MultiplyPoint3x4(corner);
                    if (!any) { result = new Bounds(q, Vector3.zero); any = true; }
                    else result.Encapsulate(q);
                }
            }
            return result;
        }

        /// <summary>판 모델 앞면의 평균 법선(감쌈 노드 좌표 — 회전 전). 읽을 수 없는 메시면 0.</summary>
        private static Vector3 FaceNormal(Transform node, Transform frame)
        {
            var sum = Vector3.zero;
            var toNode = node.worldToLocalMatrix;
            foreach (var mf in node.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var m = toNode * mf.transform.localToWorldMatrix;
                var v = mesh.vertices;
                var tris = mesh.triangles;
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    var a = m.MultiplyPoint3x4(v[tris[i]]);
                    var b = m.MultiplyPoint3x4(v[tris[i + 1]]);
                    var c = m.MultiplyPoint3x4(v[tris[i + 2]]);
                    sum += Vector3.Cross(b - a, c - a);   // 유니티 앞면(시계 방향)의 바깥 법선 쪽 — 넓이 가중
                }
            }
            // Unity는 왼손 좌표 · 시계 방향이 앞면: Cross(b−a, c−a)가 앞면 법선과 같은 쪽이다
            return sum.sqrMagnitude > 1e-10f ? sum.normalized : Vector3.zero;
        }

        private static Dictionary<string, Socket> Sockets()
        {
            if (s_sockets != null) return s_sockets;
            s_sockets = new Dictionary<string, Socket>();
            var text = Resources.Load<TextAsset>(Dir + "LiverySockets");
            if (text == null) return s_sockets;
            const string num = @"(-?[\d.]+(?:[eE][-+]?\d+)?)";
            string vec = $@"\[\s*{num}\s*,\s*{num}\s*,\s*{num}\s*\]";
            var rx = new Regex($@"""(\w+)""\s*:\s*\{{\s*""length""\s*:\s*{num}\s*,\s*""freeboard""\s*:\s*{num}\s*,\s*""flag""\s*:\s*\{{\s*""pos""\s*:\s*{vec}\s*,\s*""mast""\s*:\s*(true|false)\s*,\s*""bottom""\s*:\s*{num}\s*\}}\s*,\s*""emblem""\s*:\s*(?:null|\{{\s*""pos""\s*:\s*{vec}\s*,\s*""normal""\s*:\s*{vec}\s*,\s*""size""\s*:\s*{num}\s*\}})");
            foreach (Match m in rx.Matches(text.text))
            {
                float F(int g) => float.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);
                var s = new Socket
                {
                    Length = F(2),
                    FlagPos = new Vector3(F(4), F(5), F(6)),
                    Mast = m.Groups[7].Value == "true",
                    Bottom = F(8),
                    HasEmblem = m.Groups[9].Success,
                };
                if (s.HasEmblem)
                {
                    s.EmblemPos = new Vector3(F(9), F(10), F(11));
                    s.EmblemNormal = new Vector3(F(12), F(13), F(14));
                    s.EmblemSize = F(15);
                }
                s_sockets[m.Groups[1].Value] = s;
            }
            return s_sockets;
        }
    }
}
