// Editor script for an isolated Unity project. It remaps that project's FBX imports.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class VerifySupportPack
{
    private const string Palette = "Assets/_Game/Art/";
    private const string Models = "Assets/Models/";
    private const float Tolerance = .003f;

    public static void Run()
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-supportOut");
        Require(index >= 0 && index + 1 < args.Length, "Missing -supportOut");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var result = new List<string>
        {
            $"Unity {Application.unityVersion} / isolated project / existing project palette",
            "Models instantiated using the current Blender FBX convention (import root scale 100 + Y 180 wrapper)."
        };
        CheckShip("SUP_SupplyShip_L1", 3.2f, 11f, .93f, "Warning Yellow", result);
        CheckShip("SUP_SupplyShip_L2", 4f, 15f, 1.06f, "Warning Yellow", result);
        CheckShip("SUP_SupplyShip_L3", 4.8f, 19f, 1.15f, "Warning Yellow", result);
        CheckShip("SUP_FastBoat", 1.9f, 6.2f, .58f, "Role_FleetRelay", result);
        CheckBlock("BLK_FireSupport", "Role_FireSupport", result);
        CheckBlock("BLK_ReconDrone", "Role_ReconDrone", result);
        CheckBlock("BLK_EmergencyShield", "Role_Shield", result);
        CheckBlock("BLK_FleetRelay", "Role_FleetRelay", result);
        CheckDrone(result);
        result.Add("PASS All model slot names remapped to reusable game materials. No colliders or cameras on the meshes.");
        result.Add("PASS Each module tier tested separately with one shared deck base and role stripe.");
        result.Add("Scope: asset import, dimensions, hierarchy and socket orientation. Gameplay hookup was outside this project.");
        File.WriteAllLines(Path.Combine(args[index+1], "UnityValidation.txt"), result);
        Debug.Log("[Support Pack] PASS all 9 FBXs");
    }

    private static void CheckShip(string name, float width, float length, float deck, string stripe, List<string> result)
    {
        Transform root = Import(name, stripe);
        Bounds bounds = GetBounds(root);
        Bounds hull = root.Find("Hull").GetComponent<Renderer>().bounds;
        Near(bounds.size.x, width, name + " width");
        Near(bounds.size.z, length, name + " length");
        Near(hull.min.y, -.37f, name + " draft below waterline");
        Near(hull.max.z, length / 2, name + " bow");
        Require(hull.max.y > deck, name + " deck must be above waterline");
        int triangles = CountTriangles(root);

        if (name == "SUP_FastBoat")
        {
            Transform pivot = Socket(root, "TurretPivot", Vector3.up);
            Transform muzzle = Socket(pivot, "Muzzle", Vector3.forward);
            Require(pivot.position.z > 1 && muzzle.position.z > pivot.position.z, name + " gun in the bow");
            Near(Socket(root, "WakePoint", Vector3.back).position.z, -length / 2, name + " stern wake");
            result.Add($"PASS {name}: {length:F1} x {width:F1} m, draft 0.37 m, {triangles} tris, turret/muzzle/wake.");
        }
        else
        {
            Transform port = Socket(root, "TransferPoint", Vector3.left);
            Transform starboard = Socket(root, "TransferPoint_Starboard", Vector3.right);
            Near(port.position.x, -.479f * width, name + " port boom");
            Near(starboard.position.x, .479f * width, name + " starboard boom");
            Near(port.position.y - deck, 1.60f, name + " port boom height from deck");
            Near(starboard.position.y - deck, 1.60f, name + " starboard boom height from deck");
            Require(Socket(root, "LampPoint_Port", Vector3.up).position.x < 0, name + " port lamp");
            Require(Socket(root, "LampPoint_Starboard", Vector3.up).position.x > 0, name + " starboard lamp");
            Require(Socket(root, "LampPoint_Mast", Vector3.up).position.y > deck, name + " mast lamp");
            bool smoke = name.EndsWith("_L3", StringComparison.Ordinal);
            if (smoke)
                Require(Socket(root, "SmokePoint", Vector3.up).position.y > deck, name + " funnel smoke");
            result.Add($"PASS {name}: {length:F1} x {width:F1} m, draft 0.37 m, {triangles} tris, both boom sockets and lamps" +
                       (smoke ? " and funnel socket." : "."));
        }
        Object.DestroyImmediate(root.parent.gameObject);
    }

    private static void CheckBlock(string name, string role, List<string> result)
    {
        Transform root = Import(name, role);
        Transform baseNode = root.Find("DeckBase");
        Transform stripe = root.Find("RoleMark");
        Require(baseNode != null && stripe != null, name + " shared DeckBase and RoleMark");
        Bounds deck = baseNode.GetComponent<Renderer>().bounds;
        Near(deck.size.x, 1.78f, name + " base width");
        Near(deck.size.z, 1.78f, name + " base length");
        Require(stripe.position.x >= 0 && stripe.GetComponent<Renderer>().bounds.center.x > .87f &&
                stripe.GetComponent<Renderer>().sharedMaterial.name == role, name + " +X side mark");
        var tiers = Enumerable.Range(1, 3).Select(i => root.Find($"Visual_Level{i}")).ToArray();
        Require(tiers.All(tier => tier != null && tier.GetComponentsInChildren<MeshRenderer>(true).Length == 1),
                name + " each tier has one equipment mesh");

        if (name == "BLK_FleetRelay")
            Require(Socket(root, "SpinPivot", Vector3.up).Find("Dish").GetComponent<MeshRenderer>() != null,
                    name + " rotating dish is independent of tier");

        var report = new List<string>();
        for (int i = 0; i < tiers.Length; i++)
        {
            foreach (Transform other in tiers)
                other.gameObject.SetActive(other == tiers[i]);
            Bounds active = GetBounds(root);
            Near(active.min.y, 0, name + " floor pivot");
            Require(active.min.x >= -.90f && active.max.x <= .91f &&
                    active.min.z >= -.90f && active.max.z <= .90f, name + " within one grid cell");
            Require(active.max.y >= 1 && active.max.y <= 1.7f, name + $" level {i+1} height limits");
            report.Add($"L{i+1} {active.max.y:F2} m / {CountTriangles(root)} tris");
        }
        result.Add($"PASS {name}: shared base 1.78 x 1.78 m, {role}, {string.Join("; ", report)}.");
        Object.DestroyImmediate(root.parent.gameObject);
    }

    private static void CheckDrone(List<string> result)
    {
        const string name = "SUP_ReconDrone";
        Transform root = Import(name, "Role_FleetRelay");
        Near(GetBounds(root).size.x, 2, name + " model wingspan");
        Transform lamp = Socket(root, "LampPoint", Vector3.up);
        Transform prop = Socket(root, "PropPivot", Vector3.forward);
        Require(lamp.position.y > .19f && prop.position.z < -.75f &&
                prop.Find("Propeller").GetComponent<MeshRenderer>() != null, name + " lamp and pusher prop");
        result.Add($"PASS {name}: 2.00 m wingspan, {CountTriangles(root)} tris, LampPoint and PropPivot (+Z).");
        Object.DestroyImmediate(root.parent.gameObject);
    }

    private static Transform Import(string name, string requiredMaterial)
    {
        string path = Models + name + ".fbx";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        Require(model != null, "Missing " + path);
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        var slots = model.GetComponentsInChildren<MeshRenderer>(true)
            .SelectMany(renderer => renderer.sharedMaterials).Select(m => m.name).Distinct().ToArray();
        Require(slots.Contains(requiredMaterial) && !slots.Contains("Emergency Red"), name + " identification colors");
        foreach (string slot in slots)
        {
            string folder = slot.StartsWith("Role_", StringComparison.Ordinal) ? "StartingShips/Materials/" :
                            slot.StartsWith("MAT_art_", StringComparison.Ordinal) ? "" : "Models/Materials/";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(Palette + folder + slot + ".mat");
            Require(mat != null, name + " no game material for " + slot);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);
        }
        importer.SaveAndReimport();
        model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        var wrapper = new GameObject(name + " review");
        instance.transform.SetParent(wrapper.transform, false);
        wrapper.transform.rotation = Quaternion.Euler(0, 180, 0);
        Require(Vector3.Distance(instance.transform.localScale, Vector3.one * 100) < .01f, name + " FBX scale");
        Require(instance.transform.position.sqrMagnitude < .000001f, name + " centered root");
        Require(instance.GetComponentsInChildren<MeshRenderer>(true).SelectMany(r => r.sharedMaterials)
            .All(m => m != null && AssetDatabase.GetAssetPath(m).StartsWith(Palette, StringComparison.Ordinal)),
                name + " material remaps");
        Require(instance.GetComponentsInChildren<Collider>(true).Length == 0 &&
                instance.GetComponentsInChildren<Camera>(true).Length == 0, name + " art-only hierarchy");
        return instance.transform;
    }

    private static Bounds GetBounds(Transform root)
    {
        var renderers = root.GetComponentsInChildren<MeshRenderer>();
        Bounds result = renderers[0].bounds;
        foreach (MeshRenderer renderer in renderers.Skip(1))
            result.Encapsulate(renderer.bounds);
        return result;
    }

    private static int CountTriangles(Transform root)
    {
        return root.GetComponentsInChildren<MeshFilter>().Sum(filter =>
        {
            Mesh mesh = filter.sharedMesh;
            return Enumerable.Range(0, mesh.subMeshCount).Sum(i => (int)mesh.GetIndexCount(i) / 3);
        });
    }

    private static Transform Socket(Transform root, string name, Vector3 direction)
    {
        Transform socket = root.Find(name);
        Require(socket != null, $"{root.name} missing {name}");
        Require(socket.GetComponent<Renderer>() == null, name + " must be an empty node");
        Require(Vector3.Angle(socket.forward, direction) < .1f,
                $"{name} axis was {socket.forward}, expected {direction}");
        return socket;
    }

    private static void Near(float actual, float expected, string name)
    {
        Require(Mathf.Abs(actual - expected) < Tolerance, $"{name}: expected {expected}, got {actual}");
    }

    private static void Require(bool passed, string message)
    {
        if (!passed)
            throw new InvalidOperationException(message);
    }
}
