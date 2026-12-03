using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// 무장 블록 Lv3 특화 모델(Codex `ArtSource/BlockSpec_v1`, 2026-12-03)을 게임에 연결한다.
    ///   1. Art/Models/Specs/*.fbx 임포트 설정을 강화 모델(MOD_*_U2)과 맞추고, 재질을 이름으로 기존 팔레트(Art/Models/Materials)에 연결한다.
    ///   2. Resources/Modules/Specs/MOD_*_S_*.prefab = 모델 그대로(루트 변환은 임포트 그대로).
    /// 런타임(ModuleSpecVisual)이 Lv3 외형의 강화 모델 자리에 같은 자세로 놓고(포탑 무장) 조준 피벗을 다시 연결하거나,
    /// VLS는 원래 모델의 같은 이름 부품(덮개 · 경고 띠) 아래로 옮겨 열림 연출을 그대로 따르게 한다.
    /// 배치 실행: -executeMethod Game.EditorTools.NavalBlockSpecArtBuilder.RunBatch
    /// </summary>
    public static class NavalBlockSpecArtBuilder
    {
        private const string ModelDir = "Assets/_Game/Art/Models/Specs";
        private const string PaletteDir = "Assets/_Game/Art/Models/Materials";
        private const string PrefabDir = "Assets/_Game/Resources/Modules/Specs";

        public static void RunBatch()
        {
            BuildAll();
            var report = Report();
            Debug.Log(report);
            File.WriteAllText("blockspec_art_report.md", report, Encoding.UTF8);
        }

        [MenuItem("Naval/Art/Build Block Spec (Lv3) Prefabs", priority = 43)]
        public static void BuildAll()
        {
            EnsureFolder(PrefabDir);
            foreach (var path in Fbx()) ImportAndRemap(path);
            AssetDatabase.SaveAssets();
            foreach (var path in Fbx()) MakePrefab(path);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[BlockSpec Art] 특화 프리팹 생성 완료");
        }

        private static IEnumerable<string> Fbx()
        {
            if (!Directory.Exists(ModelDir)) yield break;
            foreach (var f in Directory.GetFiles(ModelDir, "*.fbx")) yield return f.Replace('\\', '/');
        }

        private static void ImportAndRemap(string path)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            if (importer == null) return;
            bool dirty = false;
            void Set<T>(T current, T wanted, System.Action<T> apply)
            {
                if (EqualityComparer<T>.Default.Equals(current, wanted)) return;
                apply(wanted);
                dirty = true;
            }
            // 축 처리는 원본 강화 모델과 같게: 40mm(MOD_Nobong_T3)만 축 변환을 굽고, 나머지(MOD_*_U2 · MOD_VLS)는 루트에 둔다
            bool bake = Path.GetFileName(path).StartsWith("MOD_Nobong");
            Set(importer.bakeAxisConversion, bake, v => importer.bakeAxisConversion = v);
            Set(importer.useFileScale, true, v => importer.useFileScale = v);
            Set(importer.useFileUnits, true, v => importer.useFileUnits = v);
            Set(importer.materialImportMode, ModelImporterMaterialImportMode.ImportStandard, v => importer.materialImportMode = v);
            Set(importer.materialLocation, ModelImporterMaterialLocation.InPrefab, v => importer.materialLocation = v);
            Set(importer.animationType, ModelImporterAnimationType.None, v => importer.animationType = v);
            Set(importer.importAnimation, false, v => importer.importAnimation = v);
            Set(importer.importCameras, false, v => importer.importCameras = v);
            Set(importer.importLights, false, v => importer.importLights = v);
            Set(importer.addCollider, false, v => importer.addCollider = v);
            Set(importer.isReadable, false, v => importer.isReadable = v);
            if (dirty) importer.SaveAndReimport();

            var names = new HashSet<string>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Material m) names.Add(m.name);
            foreach (var kv in importer.GetExternalObjectMap()) if (kv.Key.type == typeof(Material)) names.Add(kv.Key.name);
            bool remapped = false;
            foreach (var name in names)
            {
                string clean = Regex.Replace(name, @"\.\d+$", "");
                var target = AssetDatabase.LoadAssetAtPath<Material>($"{PaletteDir}/{clean}.mat");
                if (target == null) { Debug.LogWarning($"[BlockSpec Art] {Path.GetFileName(path)}: 연결할 재질 없음 '{name}'"); continue; }
                var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), name);
                if (importer.GetExternalObjectMap().TryGetValue(id, out var existing) && existing == target) continue;
                importer.AddRemap(id, target);
                remapped = true;
            }
            if (remapped) importer.SaveAndReimport();
        }

        private static void MakePrefab(string fbxPath)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (model == null) return;
            string name = Path.GetFileNameWithoutExtension(fbxPath);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            try
            {
                inst.name = name;
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    r.receiveShadows = true;
                }
                PrefabUtility.SaveAsPrefabAsset(inst, $"{PrefabDir}/{name}.prefab");
            }
            finally { Object.DestroyImmediate(inst); }
        }

        /// <summary>검증 · 맞춤용: 특화 프리팹과 기존 Lv3 외형 · VLS 모델의 계층(이름 · 자세 · 재질).</summary>
        public static string Report()
        {
            var sb = new StringBuilder("# Block spec art report\n");
            if (Directory.Exists(PrefabDir))
                foreach (var f in Directory.GetFiles(PrefabDir, "*.prefab"))
                {
                    var go = AssetDatabase.LoadAssetAtPath<GameObject>(f.Replace('\\', '/'));
                    if (go == null) continue;
                    var missing = new HashSet<string>();
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        foreach (var m in r.sharedMaterials) if (m == null || !AssetDatabase.GetAssetPath(m).StartsWith(PaletteDir)) missing.Add(m != null ? m.name : "(null)");
                    sb.AppendLine($"\n## {go.name}{(missing.Count > 0 ? $"  UNMAPPED [{string.Join(", ", missing)}]" : "")}");
                    Dump(sb, go.transform, 0);
                }
            foreach (var p in new[] { "MOD_Autocannon", "MOD_Gun76", "MOD_Nobong", "MOD_Vls" })
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/Modules/{p}.prefab");
                if (go == null) continue;
                sb.AppendLine($"\n## prefab {p}");
                Dump(sb, go.transform, 0, p == "MOD_Vls" ? 4 : 5);
            }
            return sb.ToString();
        }

        private static void Dump(StringBuilder sb, Transform t, int depth, int maxDepth = 6)
        {
            if (depth > maxDepth) return;
            var mf = t.GetComponent<MeshFilter>();
            var mr = t.GetComponent<MeshRenderer>();
            string mats = mr != null ? " [" + string.Join(",", System.Array.ConvertAll(mr.sharedMaterials, m => m != null ? m.name : "null")) + "]" : "";
            sb.AppendLine($"{new string(' ', depth * 2)}- {t.name} p{t.localPosition:F3} r{t.localEulerAngles:F1} s{t.localScale:F2}{(mf != null ? " mesh" : "")}{mats}{(t.gameObject.activeSelf ? "" : " (off)")}");
            for (int i = 0; i < t.childCount; i++) Dump(sb, t.GetChild(i), depth + 1, maxDepth);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
