#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Reference export from existing display assemblies in the Unity verification copy.
public static class ExportStartingShips
{
    [Serializable]
    private sealed class Surface
    {
        public string material;
        public Color color;
        public int[] triangles;
    }

    [Serializable]
    private sealed class Part
    {
        public string name;
        public string group;
        public Vector3 anchor;
        public Vector3[] points;
        public Vector3[] normals;
        public Surface[] surfaces;
    }

    [Serializable]
    private sealed class Reference
    {
        public string assembly;
        public Part[] parts;
    }

    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-startingShipExport");
        if (index < 0 || index + 1 == args.Length) throw new ArgumentException("Supply -startingShipExport <folder>.");
        string output = args[index + 1];
        Directory.CreateDirectory(output);
        foreach (string kind in new[] { "Patrol", "Command", "Assault", "Missile" })
        {
            string name = $"SHIP_{kind}_Start";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Game/Prefabs/StartingShips/Assemblies/{name}.prefab");
            if (prefab == null) throw new FileNotFoundException(name);
            var ship = Object.Instantiate(prefab);
            try
            {
                var parts = new List<Part>();
                foreach (var filter in ship.GetComponentsInChildren<MeshFilter>(false))
                {
                    var mesh = filter.sharedMesh;
                    if (mesh == null || !filter.TryGetComponent<MeshRenderer>(out var renderer) || !renderer.enabled) continue;
                    var moduleRoot = ship.transform.Find("ModuleRoot");
                    var group = filter.transform;
                    while (group.parent != ship.transform && group.parent != moduleRoot) group = group.parent;
                    var matrix = ship.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                    var normalMatrix = matrix.inverse.transpose;
                    var surfaces = new Surface[mesh.subMeshCount];
                    var materials = renderer.sharedMaterials;
                    for (int sub = 0; sub < surfaces.Length; sub++)
                    {
                        var material = sub < materials.Length ? materials[sub] : null;
                        var triangles = mesh.GetTriangles(sub);
                        // Normalize mirrored hierarchy transforms before the Blender coordinate conversion.
                        if (matrix.determinant < 0f)
                            for (int t = 0; t < triangles.Length; t += 3)
                                (triangles[t + 1], triangles[t + 2]) = (triangles[t + 2], triangles[t + 1]);
                        surfaces[sub] = new Surface
                        {
                            material = material != null ? material.name : "Deck Grey",
                            color = material != null && material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.gray,
                            triangles = triangles,
                        };
                    }
                    parts.Add(new Part
                    {
                        name = filter.name,
                        group = group.name,
                        anchor = ship.transform.InverseTransformPoint(group.position),
                        points = mesh.vertices.Select(p => matrix.MultiplyPoint3x4(p)).ToArray(),
                        normals = mesh.normals.Select(n => normalMatrix.MultiplyVector(n).normalized).ToArray(),
                        surfaces = surfaces,
                    });
                }
                if (parts.Count == 0) throw new InvalidDataException($"No active meshes in {name}");
                string json = JsonUtility.ToJson(new Reference { assembly = name, parts = parts.ToArray() });
                using var file = File.Create(Path.Combine(output, $"{kind}.json.gz"));
                using var zipped = new GZipStream(file, System.IO.Compression.CompressionLevel.Optimal);
                byte[] content = Encoding.UTF8.GetBytes(json);
                zipped.Write(content, 0, content.Length);
                Debug.Log($"[ShipUpgrade] Exported {name}: {parts.Count} visible parts");
            }
            finally
            {
                Object.DestroyImmediate(ship);
            }
        }
    }
}
#endif
