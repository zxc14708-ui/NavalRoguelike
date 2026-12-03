#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Copy to Editor in the verification project together with Assets/BlockSpecVerification.
public static class VerifyBlockSpec
{
    private const string Folder = "Assets/BlockSpecVerification";
    private const string Palette = "Assets/_Game/Art/Models/Materials";

    private static readonly (string model, string reference, string mark)[] Cases =
    {
        ("MOD_Autocannon_S_AP", "Autocannon", "Warning Yellow"),
        ("MOD_Autocannon_S_PD", "Autocannon", "Sam Blue"),
        ("MOD_Gun76_S_Rapid", "Gun76", "Warning Yellow"),
        ("MOD_Gun76_S_Precision", "Gun76", "Medical White"),
        ("MOD_Nobong_S_AA", "Nobong", "Sam Blue"),
        ("MOD_Nobong_S_HE", "Nobong", "Warning Yellow"),
        ("MOD_Vls_S_Heavy", "Vls", "Medical White"),
        ("MOD_Vls_S_Cluster", "Vls", "Warning Yellow"),
    };

    public static void Run()
    {
        foreach (var test in Cases)
        {
            string path = $"{Folder}/{test.model}.fbx";
            var imported = Object.Instantiate(Import(path, remap: true));
            var original = Object.Instantiate(Import($"{Folder}/Reference_{test.reference}.fbx", remap: false));
            try
            {
                Verify(test.model, test.reference, test.mark, original.transform, imported.transform);
            }
            finally
            {
                Object.DestroyImmediate(imported);
                Object.DestroyImmediate(original);
            }
        }
        Debug.Log($"[BlockSpec] Unity verified {Cases.Length} models");
    }

    private static GameObject Import(string path, bool remap)
    {
        var importer = AssetImporter.GetAtPath(path) as ModelImporter;
        Require(importer != null, $"Missing FBX {path}");
        importer.bakeAxisConversion = false;
        importer.useFileScale = true;
        importer.useFileUnits = true;
        importer.importAnimation = false;
        if (remap)
        {
            foreach (var source in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
            {
                var destination = AssetDatabase.LoadAssetAtPath<Material>($"{Palette}/{source.name}.mat");
                Require(destination != null, $"No project palette slot {source.name} in {path}");
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(source), destination);
            }
        }
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static void Verify(string model, string weapon, string mark, Transform original, Transform imported)
    {
        Near(imported.localScale, original.localScale, model + " root scale");
        Require(imported.GetComponentsInChildren<Renderer>().SelectMany(renderer => renderer.sharedMaterials)
            .Any(material => material != null && AssetDatabase.GetAssetPath(material) == $"{Palette}/{mark}.mat"),
            model + " role material remap");
        if (weapon == "Vls")
        {
            for (int cell = 1; cell <= 8; cell++)
            {
                Transform hatch = SamePose(original, imported, $"VLSHatch_{cell:00}");
                SamePose(original, imported, $"HatchWarning_{cell:00}");
                SamePose(original, imported, $"LaunchPoint_{cell:00}");
                var bounds = hatch.GetComponent<Renderer>().bounds;
                var reference = Find(original, hatch.name).GetComponent<Renderer>().bounds;
                Near(bounds.center, reference.center, $"{model} cell {cell:00} center");
                Near(bounds.size, reference.size, $"{model} cell {cell:00} hinge bounds");
            }
        }
        else
        {
            Transform turret = SamePose(original, imported, "TurretPivot");
            Transform elevation = SamePose(original, imported, "ElevationPivot");
            Transform muzzle = Find(imported, "Muzzle");
            Require(elevation.parent == turret && muzzle.parent == elevation, model + " aiming hierarchy");
            Transform oldMuzzle = Find(original, "Muzzle");
            Vector3 aim = (oldMuzzle.position - Find(original, "ElevationPivot").position).normalized;
            Require(Vector3.Dot(aim, (muzzle.position - elevation.position).normalized) > .999f, model + " muzzle direction");
            if (weapon == "Nobong")
            {
                SamePose(original, imported, "Muzzle_01");
                SamePose(original, imported, "Muzzle_02");
            }
            if (model.EndsWith("_PD", StringComparison.Ordinal))
            {
                Transform spin = Find(imported, "BarrelSpin");
                Require(spin.parent == elevation && Vector3.Dot(spin.forward, aim) > .999f,
                    $"{model} BarrelSpin +Z ({spin.forward:F3}) along bore ({aim:F3})");
            }
            if (model.EndsWith("_AA", StringComparison.Ordinal))
            {
                Transform radar = Find(imported, "RadarPivot");
                Require(radar.parent == turret && Vector3.Dot(radar.up, Vector3.up) > .999f,
                    $"{model} RadarPivot +Y ({radar.up:F3}) upright");
            }
        }
        Debug.Log($"[BlockSpec] PASS {model} root scale {imported.localScale:F2}");
    }

    private static Transform SamePose(Transform original, Transform imported, string name)
    {
        var node = Find(imported, name);
        var old = Find(original, name);
        Near(node.position, old.position, name + " position");
        Require(Quaternion.Angle(node.rotation, old.rotation) < .06f, name + " rotation");
        return node;
    }

    private static Transform Find(Transform root, string name)
    {
        var node = root.GetComponentsInChildren<Transform>().SingleOrDefault(item => item.name == name);
        Require(node != null, $"Missing {name} in {root.name}");
        return node;
    }

    private static void Near(Vector3 actual, Vector3 expected, string message)
        => Require(Vector3.Distance(actual, expected) < .0012f, $"{message}: {actual:F4} vs {expected:F4}");

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
}
#endif
