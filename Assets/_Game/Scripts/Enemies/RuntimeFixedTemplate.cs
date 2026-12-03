using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Enemies
{
    /// <summary>
    /// 에셋 없이 만드는 고정 적의 런타임 틀(2026-12-01): 2스테이지 기슭 관측소(ObservationPost) · 4스테이지 룬급 보급 바지선(RearmBarge).
    /// 꺼진 GameObject를 풀(PoolManager)의 "프리팹"으로 쓴다 — 복제가 켜질 때 Awake가 돈다. 씬이 바뀌면 틀도 사라지고 다음에 다시 만든다.
    /// </summary>
    public static class RuntimeFixedTemplate
    {
        public const int EnemyLayer = 7;   // 해안포대 프리팹과 같은 적 판정 층
        private static readonly Dictionary<string, Material> s_islandMats = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_islandMats.Clear();

        /// <summary>꺼진 뿌리 + 모델 자리(ModelPivot 이름은 쓰지 않는다 — 수면선 맞추기가 모델을 내린다).</summary>
        public static GameObject Root(string name, out Transform model)
        {
            var root = new GameObject(name);
            root.SetActive(false);
            root.layer = EnemyLayer;
            model = new GameObject("Model").transform;
            model.SetParent(root.transform, false);
            return root;
        }

        /// <summary>Resources 모델을 붙인다(판정 상자는 지우고 섬 재질 이름은 Resources/Islands 재질로). 없으면 null.</summary>
        public static GameObject AddModel(Transform parent, string resourcesPath, Vector3 local, float yaw = 0f)
        {
            var prefab = Resources.Load<GameObject>(resourcesPath);
            if (prefab == null) return null;
            var go = UnityEngine.Object.Instantiate(prefab, parent, false);
            go.name = prefab.name;
            go.transform.localPosition = local;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            RemapIslandMaterials(go);
            return go;
        }

        /// <summary>판정 없는 상자 하나(받침 · 띠 등).</summary>
        public static GameObject Cube(Transform parent, string name, Vector3 local, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>뿌리 기준 메시 경계(꺼진 틀은 Renderer.bounds가 비어 있어 메시 경계를 직접 옮겨 잰다).</summary>
        public static Bounds MeshBounds(GameObject root, Transform under)
        {
            bool any = false;
            var b = new Bounds();
            var toRoot = root.transform.worldToLocalMatrix;
            foreach (var mf in under.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                var m = toRoot * mf.transform.localToWorldMatrix;
                for (int k = 0; k < 8; k++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1));
                    var p = m.MultiplyPoint3x4(corner);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; } else b.Encapsulate(p);
                }
            }
            return b;
        }

        /// <summary>판정 상자 · 층 정리.</summary>
        public static BoxCollider Finish(GameObject root, Vector3 center, Vector3 size)
        {
            var box = root.AddComponent<BoxCollider>();
            box.center = center;
            box.size = size;
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = EnemyLayer;
            return box;
        }

        public static void RemapIslandMaterials(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name.Replace(" (Instance)", "");
                    if (!n.StartsWith("MAT_Island", StringComparison.Ordinal)) continue;
                    if (!s_islandMats.TryGetValue(n, out var m)) s_islandMats[n] = m = Resources.Load<Material>("Islands/" + n);
                    if (m != null) { mats[i] = m; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }
    }
}
