using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Sets up rendering, imports the models and builds the showcase scene.
/// Run from the menu (Tools > Beach Restaurant) or with -executeMethod ProjectSetup.Run.
public static class ProjectSetup
{
    const string ModelDir = "Assets/Models";
    const string CharacterDir = "Assets/Models/Characters";
    const string ScenePath = "Assets/Scenes/ModelShowcase.unity";

    [MenuItem("Tools/Beach Restaurant/Rebuild model showcase")]
    public static void RunFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
    }

    public static void Run()
    {
        try { Build(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void Build()
    {
        foreach (var dir in new[] { "Assets/Settings", "Assets/Scenes", "Assets/Materials" }) Directory.CreateDirectory(dir);
        AssetDatabase.Refresh();
        SetupRendering();

        // Models must be imported after URP is active so their materials use the URP shader.
        AssetDatabase.ImportAsset(ModelDir, ImportAssetOptions.ImportRecursive | ImportAssetOptions.ForceUpdate);
        BuildScene();
        AssetDatabase.SaveAssets();
        Report();
    }

    static void SetupRendering()
    {
        PlayerSettings.colorSpace = ColorSpace.Linear;
        const string path = "Assets/Settings/URP.asset";
        var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
        if (urp == null)
        {
            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, "Assets/Settings/URP_Renderer.asset");
            urp = UniversalRenderPipelineAsset.Create(renderer);
            urp.msaaSampleCount = 4;
            urp.shadowDistance = 45;
            AssetDatabase.CreateAsset(urp, path);
        }
        GraphicsSettings.defaultRenderPipeline = urp;
        int level = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = urp;
        }
        QualitySettings.SetQualityLevel(level, false);
        AssetDatabase.SaveAssets();
    }

    static string[] Models(string dir) => AssetDatabase.FindAssets("t:Model", new[] { dir })
        .Select(AssetDatabase.GUIDToAssetPath)
        .Where(p => Path.GetDirectoryName(p).Replace('\\', '/') == dir).OrderBy(p => p).ToArray();

    static GameObject Place(string path, Vector3 position, Transform parent, float yaw = 0)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) throw new FileNotFoundException("Model not imported: " + path);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0, yaw, 0) * go.transform.rotation;
        return go;
    }

    static void BuildScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.6f;
        sun.color = new Color(1f, .95f, .84f);
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(48, 205, 0);
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.58f, .66f, .74f);

        const string sandPath = "Assets/Materials/Sand.mat";
        var sand = AssetDatabase.LoadAssetAtPath<Material>(sandPath);
        if (sand == null)
        {
            sand = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(.93f, .82f, .56f) };
            sand.SetFloat("_Smoothness", 0);
            AssetDatabase.CreateAsset(sand, sandPath);
        }
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Sand";
        ground.transform.localScale = new Vector3(8, 1, 8);
        ground.GetComponent<MeshRenderer>().sharedMaterial = sand;

        var characters = new GameObject("Characters").transform;
        var cast = Models(CharacterDir);
        for (int i = 0; i < cast.Length; i++)
            Place(cast[i], new Vector3((i % 6 - 2.5f) * 1.5f, 0, i < 6 ? 2.5f : 0), characters);

        var props = new GameObject("Props").transform;
        Place(ModelDir + "/Shack.fbx", new Vector3(0, 0, -11), props);
        Place(ModelDir + "/Palm.fbx", new Vector3(-7, 0, -8), props);
        Place(ModelDir + "/Palm.fbx", new Vector3(7.5f, 0, -9), props, 130);
        string[] furniture = { "Grill", "Fryer", "DrinkMachine", "AssemblyTable", "Counter", "Trash", "Table", "Stool", "Umbrella", "Lounger" };
        for (int i = 0; i < furniture.Length; i++)
            Place($"{ModelDir}/{furniture[i]}.fbx", new Vector3((i - 4.5f) * 2.1f, 0, -4), props);
        string[] small = { "Burger", "Fries", "Cola", "Tray", "RawPatty", "Crab", "BeachBall", "Rock" };
        for (int i = 0; i < small.Length; i++)
            Place($"{ModelDir}/{small[i]}.fbx", new Vector3((i - 3.5f) * 1.1f, 0, 4.6f), props);

        var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.gameObject.AddComponent<AudioListener>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.5f, .8f, .95f);
        cam.fieldOfView = 45;
        cam.transform.position = new Vector3(0, 5.5f, 13.5f);
        cam.transform.LookAt(new Vector3(0, 1.2f, -2));

        if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Could not save " + ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        Capture(cam, "Previews/unity_showcase.png");
    }

    static void Capture(Camera cam, string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.Render(); // the first frame after loading draws every material in one colour
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG());
        cam.targetTexture = null;
        RenderTexture.active = null;
        UnityEngine.Object.DestroyImmediate(rt);
        UnityEngine.Object.DestroyImmediate(tex);
    }

    static void Report()
    {
        int count = 0;
        foreach (var path in Models(CharacterDir).Concat(Models(ModelDir)))
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var renderers = go.GetComponentsInChildren<MeshRenderer>();
            var bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            var shaders = renderers.SelectMany(r => r.sharedMaterials).Select(m => m ? m.shader.name : "MISSING").Distinct();
            Debug.Log($"REPORT {Path.GetFileName(path)} parts={renderers.Length} height={bounds.size.y:F2} shaders={string.Join(",", shaders)}");
            count++;
        }
        Debug.Log($"REPORT DONE models={count}");
    }
}
