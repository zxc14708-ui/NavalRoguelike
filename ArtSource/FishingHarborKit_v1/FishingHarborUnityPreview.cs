// Editor-only capture helper. Copy into an isolated project's Assets/Editor.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Game.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class FishingHarborUnityPreview
{
    public static void Capture()
    {
        try
        {
            var args = Environment.GetCommandLineArgs();
            int dest = Array.IndexOf(args, "-harborPreviewOut");
            if (dest < 0 || dest + 1 == args.Length)
                throw new ArgumentException("Missing -harborPreviewOut directory.");
            string output = args[dest + 1];
            Directory.CreateDirectory(output);
            var scene = EditorSceneManager.OpenScene("Assets/_Game/Scenes/Prototype_Main.unity");
            foreach (var root in scene.GetRootGameObjects())
                if (!root.TryGetComponent<Light>(out _)) root.SetActive(false);

            var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
            plane.name = "Review water";
            plane.transform.position = new Vector3(0, -0.90f, 0);
            plane.transform.localScale = Vector3.one * 25;
            plane.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/MAT_ocean.mat");
            plane.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var buildWave = typeof(OceanWaveTexture).GetMethod("Build", BindingFlags.NonPublic | BindingFlags.Static);
            Shader.SetGlobalTexture("_NavalOceanWaves", (Texture2D)buildWave.Invoke(null, null));
            Shader.SetGlobalFloat("_NavalOceanWavesOn", 1);
            Shader.SetGlobalFloat("_NavalOceanAnimOn", 0);

            var cam = new GameObject("Harbor review camera").AddComponent<Camera>();
            cam.fieldOfView = 45f;
            cam.farClipPlane = 180f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.23f,.45f,.48f);
            var render = new RenderTexture(1600, 1000, 24);
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = render };
            var buffer = new Texture2D(render.width, render.height, TextureFormat.RGB24, false);
            var materials = new Dictionary<string, Material>();
            foreach (char label in "ABC")
            {
                string path = $"Assets/HarborKitReview/HarborReview_{label}.fbx";
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                if (!importer.isReadable) { importer.isReadable = true; importer.SaveAndReimport(); }
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var port = Object.Instantiate(model);
                port.transform.position = Vector3.down * 0.9f;
                foreach (var renderer in port.GetComponentsInChildren<MeshRenderer>())
                {
                    var slots = renderer.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++) slots[i] = ReviewMaterial(slots[i], materials);
                    renderer.sharedMaterials = slots;
                }
                var shell = port.GetComponentsInChildren<MeshFilter>().First(t => t.name.Contains("Coastal ground"));
                var center = shell.GetComponent<Renderer>().bounds.center;
                float inland = Mathf.Sign(center.z);
                var focus = new Vector3(0, 0, -inland);
                cam.transform.position = focus + new Vector3(20,38,-inland*24);
                cam.transform.LookAt(focus);
                var mask = ShoreMask(shell);
                Shader.SetGlobalTexture("_NavalShoreMask",mask);
                Shader.SetGlobalVector("_NavalShoreRect",new Vector4(-55,-55,1f/110f,1f/110f));
                Shader.SetGlobalFloat("_NavalShoreFx",1);
                RenderPipeline.SubmitRenderRequest(cam, request);
                RenderTexture.active = render;
                buffer.ReadPixels(new Rect(0,0,render.width,render.height),0,0);
                buffer.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(output,$"Unity_{label}.png"),buffer.EncodeToPNG());
                Debug.Log($"Captured harbor {label} | {port.GetComponentsInChildren<MeshRenderer>().Length} meshes");
                Object.DestroyImmediate(port);
                Object.DestroyImmediate(mask);
            }
            EditorApplication.Exit(0);
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorApplication.Exit(2);
        }
    }

    private static Material ReviewMaterial(Material imported, Dictionary<string, Material> cache)
    {
        string name = System.Text.RegularExpressions.Regex.Replace(imported.name, @"\.\d+$", "");
        if (cache.TryGetValue(name, out var material)) return material;
        material = Resources.Load<Material>("Islands/" + name);
        if (!material)
            material = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Art/Models/Materials/Environment/"+name+".mat");
        if (!material)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = imported.color };
            material.SetFloat("_Smoothness",.12f);
        }
        cache[name] = material;
        return material;
    }

    private static Texture2D ShoreMask(MeshFilter shell)
    {
        const int n = 256;
        var outline = shell.sharedMesh.vertices.Select(shell.transform.TransformPoint)
            .Where(p => Mathf.Abs(p.y - (-.87f)) < .02f)
            .Select(p => new Vector2(p.x,p.z)).Distinct().ToArray();
        if (outline.Length < 8) throw new InvalidDataException("Waterline vertices missing from the review terrain.");
        var center = outline.Aggregate(Vector2.zero,(sum,p)=>sum+p)/outline.Length;
        Array.Sort(outline, (a,b) => Mathf.Atan2(a.y-center.y,a.x-center.x).CompareTo(Mathf.Atan2(b.y-center.y,b.x-center.x)));
        var colors = new Color32[n*n];
        for (int z = 0; z < n; z++)
        for (int x = 0; x < n; x++)
        {
            var p = new Vector2(-55 + (x+.5f)*110/n,-55 + (z+.5f)*110/n);
            float best = 32f * 32f;
            for (int i = 0; i < outline.Length; i++)
            {
                var a = outline[i];
                var span = outline[(i+1)%outline.Length] - a;
                var nearest = a + span * Mathf.Clamp01(Vector2.Dot(p-a,span)/Mathf.Max(.0001f,span.sqrMagnitude));
                best = Mathf.Min(best,(nearest-p).sqrMagnitude);
            }
            colors[z*n+x] = new Color32((byte)Mathf.RoundToInt(Mathf.Sqrt(best)*255/32f),255,0,255);
        }
        var tex = new Texture2D(n,n,TextureFormat.RGBA32,false,true) { wrapMode = TextureWrapMode.Clamp };
        tex.SetPixels32(colors);
        tex.Apply();
        return tex;
    }
}
