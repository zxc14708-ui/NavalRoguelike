using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using static Game.EditorTools.NavalEditorUtil;

namespace Game.EditorTools
{
    /// <summary>
    /// 지원 함정 모델(2026-12-01, Codex 납품 `ArtSource/SupportPack_v1` A — 요청서 `Docs/CODEX_MODEL_REQUESTS_SUPPORT_2026-11-22.md`).
    ///   - 보급선 3단계 `SUP_SupplyShip_L1~L3`(11 · 15 · 19m), 지원 고속정 `SUP_FastBoat`(6.2m).
    /// 순서: FBX를 Art/Models/Support로 복사 · 임포트(축 변환 굽기) → 재질 슬롯을 같은 이름의 기존 재질로 연결
    ///   (Art/Models/Materials · Art/StartingShips/Materials) → Resources/Support 프리팹(함수 = +Z, 원점 = 수면선 함 중심).
    /// 앞 방향은 소켓으로 정한다: 보급선은 좌현등 → 우현등이 +X, 고속정은 WakePoint → Muzzle이 +Z.
    /// 런타임(SupportFx.BuildSupplyShip · BuildFastBoat)이 프리팹을 불러 쓰고, 없으면 예전 임시 도형으로 짓는다.
    /// 같은 납품 B · C(2026-12-01 이어서): 지원 블록 4종 `BLK_FireSupport · BLK_ReconDrone · BLK_EmergencyShield · BLK_FleetRelay`(받침 1.78m,
    ///   한 FBX에 Visual_Level1~3) → 기존 블록 프리팹(Prefabs/StartingShips/Blocks, 같은 경로 · GUID · 런타임 그대로)의 Model을 바꾸고
    ///   ModuleUpgradeVisuals로 단계 외형 연결, 통신 중계 접시(SpinPivot)는 PartSpin으로 돌린다, 아이콘 다시 굽기.
    ///   정찰 드론 `SUP_ReconDrone`(날개 폭 2m — 게임에서 1.5배) → Resources/Support 프리팹(프로펠러 PartSpin).
    /// 배치 실행: -executeMethod Game.EditorTools.NavalSupportFleetArt.Run (아이콘을 굽으므로 -nographics 없이)
    /// </summary>
    public static class NavalSupportFleetArt
    {
        private const string Source = "ArtSource/SupportPack_v1/Models";
        private static readonly string[] Models = { "SUP_SupplyShip_L1", "SUP_SupplyShip_L2", "SUP_SupplyShip_L3", "SUP_FastBoat" };
        private static readonly string[] MaterialDirs = { Root + "/Art/Models/Materials", Root + "/Art/StartingShips/Materials", Root + "/Art" };
        private static readonly (string code, string id)[] Blocks =
        {
            ("FireSupport", "mod_firesupport"), ("ReconDrone", "mod_recondronebay"), ("EmergencyShield", "mod_emergencyshield"), ("FleetRelay", "mod_fleetrelay"),
        };
        private const string BlockPrefabs = "Assets/_Game/Prefabs/StartingShips/Blocks";

        [MenuItem("Naval/Art/Apply Support Fleet Models (Supply Ship · Fast Boat)", priority = 46)]
        public static void Run()
        {
            var log = new StringBuilder("[Support Fleet]");
            foreach (var name in Models)
            {
                string from = Path.GetFullPath(Path.Combine(Application.dataPath, "..", Source, name + ".fbx"));
                if (!File.Exists(from)) { Debug.LogError($"[Support Fleet] 원본 없음: {from}"); continue; }
                string modelPath = $"{Root}/Art/Models/Support/{name}.fbx";
                Directory.CreateDirectory(Path.GetDirectoryName(modelPath));
                File.Copy(from, modelPath, true);
                AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceUpdate);
                ImportAndRemap(modelPath, log);
                BuildPrefab(modelPath, $"{Root}/Resources/Support/{name}.prefab", name, log);
            }
            // 정찰 드론
            string droneModel = CopyAndImport("SUP_ReconDrone", "Support", log);
            if (droneModel != null) BuildDronePrefab(droneModel, $"{Root}/Resources/Support/SUP_ReconDrone.prefab", log);
            // 지원 블록 4종
            foreach (var (code, id) in Blocks)
            {
                string mp = CopyAndImport("BLK_" + code, "Support/Blocks", log);
                if (mp != null) ReplaceBlockModel(mp, code, id, log);
            }
            AssetDatabase.SaveAssets();
            Debug.Log(log.ToString());
        }

        private static string CopyAndImport(string name, string folder, StringBuilder log)
        {
            string from = Path.GetFullPath(Path.Combine(Application.dataPath, "..", Source, name + ".fbx"));
            if (!File.Exists(from)) { Debug.LogError($"[Support Fleet] 원본 없음: {from}"); return null; }
            string modelPath = $"{Root}/Art/Models/{folder}/{name}.fbx";
            Directory.CreateDirectory(Path.GetDirectoryName(modelPath));
            File.Copy(from, modelPath, true);
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceUpdate);
            ImportAndRemap(modelPath, log);
            return modelPath;
        }

        /// <summary>정찰 드론: 프로펠러(PropPivot) 반대쪽이 기수(+Z), 원점 = 몸통 가운데. 프로펠러는 앞축으로 돈다.</summary>
        private static void BuildDronePrefab(string modelPath, string prefabPath, StringBuilder log)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) return;
            var root = new GameObject("SUP_ReconDrone");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
            var prop = Find(inst.transform, "PropPivot");
            Bounds b = RendererBounds(inst);
            if (prop != null)
            {
                Vector3 back = prop.position - b.center; back.y = 0f;
                if (back.sqrMagnitude > 1e-4f) inst.transform.rotation = Quaternion.FromToRotation(-back.normalized, Vector3.forward) * inst.transform.rotation;
            }
            b = RendererBounds(inst);
            inst.transform.position -= b.center;
            var spin = root.AddComponent<Game.View.PartSpin>();
            spin.Configure(prop != null ? new[] { prop } : new Transform[0], Game.View.PartSpin.Axis.Forward, 2400f);
            b = RendererBounds(inst);
            var lamp = Find(inst.transform, "LampPoint");
            log.Append($"\n  SUP_ReconDrone: 날개 폭 {b.size.x:0.00} · 길이 {b.size.z:0.00} · 프로펠러 z {(prop != null ? prop.position.z : 0f):0.00}(뒤 = 음수) · 등 {(lamp != null ? "있음" : "없음")}");
            Directory.CreateDirectory(Path.GetDirectoryName(prefabPath));
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
        }

        /// <summary>
        /// 지원 블록: 기존 프리팹의 Model을 FBX로 바꾼다(루트 · 런타임 컴포넌트 · 경로 · GUID 그대로). FBX를 풀어 받침 · 역할 띠 · 접시는 Model 아래,
        /// Visual_Level1~3은 루트 바로 아래(아이콘 굽기가 루트 자식에서 찾는다)로 옮기고 ModuleUpgradeVisuals에 연결. 역할 띠가 +X 옆면에 오게 돌리고 바닥을 y 0에.
        /// </summary>
        private static void ReplaceBlockModel(string modelPath, string code, string id, StringBuilder log)
        {
            string prefabPath = $"{BlockPrefabs}/BLK_{code}.prefab";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null || AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) { Debug.LogError($"[Support Fleet] 블록 없음: {prefabPath}"); return; }
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            try
            {
                var old = root.transform.Find("Model");
                if (old != null) Object.DestroyImmediate(old.gameObject);
                for (int i = 1; i <= 3; i++) { var v = root.transform.Find($"Visual_Level{i}"); if (v != null) Object.DestroyImmediate(v.gameObject); }
                var holder = new GameObject("Model").transform;
                holder.SetParent(root.transform, false);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, holder);
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

                // 역할 띠가 +X 쪽이 되게(아니면 180° 돌린다), 바닥을 y 0, 받침 가운데를 원점에
                var role = Find(inst.transform, "RoleMark");
                var rr = role != null ? role.GetComponent<Renderer>() : null;
                if (rr != null && rr.bounds.center.x < root.transform.position.x)
                    inst.transform.rotation = Quaternion.Euler(0f, 180f, 0f) * inst.transform.rotation;
                var deck = Find(inst.transform, "DeckBase");
                var dr = deck != null ? deck.GetComponent<Renderer>() : null;
                Bounds db = dr != null ? dr.bounds : RendererBounds(inst);
                inst.transform.position += new Vector3(-db.center.x, -db.min.y, -db.center.z);
                db = dr != null ? dr.bounds : RendererBounds(inst);

                var levels = new GameObject[3];
                for (int i = 1; i <= 3; i++)
                {
                    var v = Find(inst.transform, $"Visual_Level{i}");
                    if (v == null) continue;
                    v.SetParent(root.transform, true);
                    v.gameObject.SetActive(i == 1);   // 미리보기 · 카드는 Lv1 모습(설치되면 ModuleUpgradeVisuals가 단계대로)
                    levels[i - 1] = v.gameObject;
                }
                var visuals = root.GetComponent<Game.Modules.ModuleUpgradeVisuals>();
                if (visuals == null) visuals = root.AddComponent<Game.Modules.ModuleUpgradeVisuals>();
                Configure(visuals, so => SetArray(so, "levels", levels[0], levels[1], levels[2]));
                var dish = Find(root.transform, "SpinPivot");
                if (dish != null)
                {
                    var spin = root.GetComponent<Game.View.PartSpin>();
                    if (spin == null) spin = root.AddComponent<Game.View.PartSpin>();
                    spin.Configure(new[] { dish }, Game.View.PartSpin.Axis.Up, 10f);
                }
                foreach (var c in root.GetComponentsInChildren<Collider>(true)) if (c.transform != root.transform) Object.DestroyImmediate(c);

                Bounds all = RendererBounds(root);
                int count = (levels[0] != null ? 1 : 0) + (levels[1] != null ? 1 : 0) + (levels[2] != null ? 1 : 0);
                float roleX = rr != null ? rr.bounds.center.x : 0f;
                log.Append($"\n  BLK_{code}: 받침 {db.size.x:0.00}×{db.size.z:0.00} 바닥 {db.min.y:0.00} · 높이 {all.max.y:0.00} · 단계 {count} · 역할 띠 x {roleX:0.00}{(dish != null ? " · 접시 회전" : "")}");
                PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }

            // 아이콘 다시 굽기(배치 실행의 첫 렌더는 어둡게 나올 수 있어 두 번)
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            NavalIconBaker.Bake(prefab, id);
            var icon = NavalIconBaker.Bake(prefab, id);
            var def = AssetDatabase.LoadAssetAtPath<Game.Modules.ModuleDefinition>($"Assets/_Game/Resources/Modules/{id}.asset");
            if (def != null && icon != null) Configure(def, so => Set(so, "icon", icon));
            log.Append(icon != null ? " · 아이콘 ok" : " · 아이콘 실패");
        }

        private static Bounds RendererBounds(GameObject go)
        {
            var b = new Bounds(go.transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            return b;
        }

        private static void ImportAndRemap(string path, StringBuilder log)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) { Debug.LogError($"[Support Fleet] 모델 없음: {path}"); return; }
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
            importer.bakeAxisConversion = true;
            importer.useFileScale = true;
            importer.globalScale = 1f;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importBlendShapes = false;
            importer.addCollider = false;
            importer.isReadable = false;
            importer.SaveAndReimport();

            var names = new HashSet<string>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Material m) names.Add(m.name);
            foreach (var kv in importer.GetExternalObjectMap()) if (kv.Key.type == typeof(Material)) names.Add(kv.Key.name);
            bool remapped = false;
            foreach (var n in names)
            {
                var target = Resolve(n);
                if (target == null) { Debug.LogWarning($"[Support Fleet] {Path.GetFileName(path)}: 연결할 재질 없음 '{n}'"); log.Append($" !{n}"); continue; }
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), n), target);
                remapped = true;
            }
            if (remapped) importer.SaveAndReimport();
        }

        private static Material Resolve(string fbxName)
        {
            string name = Regex.Replace(fbxName, @"\.\d+$", "");
            foreach (var dir in MaterialDirs)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"{dir}/{name}.mat");
                if (m != null) return m;
            }
            return null;
        }

        private static void BuildPrefab(string modelPath, string prefabPath, string name, StringBuilder log)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (model == null) { Debug.LogError($"[Support Fleet] 모델을 불러오지 못함: {modelPath}"); return; }
            var root = new GameObject(name);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);

            // 앞 방향: 보급선 = 좌현등 → 우현등이 +X(앞 = 오른쪽 × 위), 고속정 = 물보라 → 포구가 +Z
            Vector3 fwd = Vector3.forward;
            Transform port = Find(inst.transform, "LampPoint_Port"), star = Find(inst.transform, "LampPoint_Starboard");
            Transform muzzle = Find(inst.transform, "Muzzle"), wake = Find(inst.transform, "WakePoint");
            if (port != null && star != null)
            {
                Vector3 right = star.position - port.position; right.y = 0f;
                fwd = Vector3.Cross(right.normalized, Vector3.up);
            }
            else if (muzzle != null && wake != null) { fwd = muzzle.position - wake.position; fwd.y = 0f; fwd.Normalize(); }
            inst.transform.rotation = Quaternion.FromToRotation(fwd, Vector3.forward) * inst.transform.rotation;

            // 크기 · 흘수 보고(원점 = 수면선 함 중심)
            var b = new Bounds(inst.transform.position, Vector3.zero);
            bool any = false;
            foreach (var r in inst.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            log.Append($"\n  {name}: 길이 {b.size.z:0.00} · 폭 {b.size.x:0.00} · 바닥 {b.min.y:0.00} · 꼭대기 {b.max.y:0.00} · 중심 z {b.center.z:0.00}");
            var tp = Find(inst.transform, "TransferPoint");
            var tps = Find(inst.transform, "TransferPoint_Starboard");
            if (tp != null) log.Append($" · 보급 붐 좌 {tp.position.x:0.00},{tp.position.y:0.00}");
            if (tps != null) log.Append($" · 우 {tps.position.x:0.00},{tps.position.y:0.00}");
            if (muzzle != null) log.Append($" · 포구 z {muzzle.position.z:0.00} 앞축 {Vector3.Dot(muzzle.forward, Vector3.forward):0.00}");

            Directory.CreateDirectory(Path.GetDirectoryName(prefabPath));
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
        }

        private static Transform Find(Transform t, string name)
        {
            string n = t.name;
            int dot = n.IndexOf('.');
            if ((dot > 0 ? n.Substring(0, dot) : n) == name) return t;
            foreach (Transform c in t) { var f = Find(c, name); if (f != null) return f; }
            return null;
        }
    }
}
