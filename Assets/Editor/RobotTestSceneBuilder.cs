using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds and saves the isolated Assets/Scenes/RobotTest.unity scene with WaiterRobot
/// and real game food/drink prefabs placed on all 4 trays for fit verification.
/// </summary>
public static class RobotTestSceneBuilder
{
    private const string ScenePath = "Assets/Scenes/RobotTest.unity";
    private const string RobotModelPath = "Assets/Models/Robot/WaiterRobot.fbx";

    [MenuItem("Tools/Salty Service/Build Robot Test Scene")]
    public static void BuildRobotTestScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // 1. Directional Light
        var lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;
        light.color = new Color(1f, 0.96f, 0.90f);
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(45f, -35f, 0f);

        // 2. Main Camera aimed at WaiterRobot (front 3/4 view)
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.24f, 0.27f, 0.31f);
        cam.fieldOfView = 38f;
        camGo.transform.position = new Vector3(-1.45f, 1.55f, 2.55f);
        camGo.transform.LookAt(new Vector3(0f, 0.85f, 0f));
        camGo.AddComponent<AudioListener>();

        // 3. Floor plane
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "TestFloor";
        floor.transform.position = Vector3.zero;
        floor.transform.localScale = new Vector3(1.2f, 1f, 1.2f);
        var floorRenderer = floor.GetComponent<Renderer>();
        if (floorRenderer != null)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit != null)
            {
                var mat = new Material(urpLit);
                mat.color = new Color(0.38f, 0.41f, 0.45f);
                floorRenderer.sharedMaterial = mat;
            }
        }

        // 4. WaiterRobot prefab instance
        var robotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RobotModelPath);
        GameObject robotGo = null;
        if (robotPrefab != null)
        {
            robotGo = (GameObject)PrefabUtility.InstantiatePrefab(robotPrefab);
            robotGo.name = "WaiterRobot";
            robotGo.transform.position = Vector3.zero;
            robotGo.transform.rotation = Quaternion.identity;
        }
        else
        {
            Debug.LogWarning("[RobotTestSceneBuilder] Could not find " + RobotModelPath + " yet. Reimport assets and re-run menu item.");
        }

        // 5. RobotShelfFitTest harness wired with all 7 food/drink prefabs
        var harnessGo = new GameObject("RobotShelfFitTest");
        var test = harnessGo.AddComponent<RobotShelfFitTest>();
        test.robotPrefab = robotPrefab;
        test.robotInstance = robotGo != null ? robotGo.transform : null;
        test.burgerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Burger.prefab");
        test.classicBurgerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Classic Burger.prefab");
        test.friesPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Fries.prefab");
        test.colaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Cola.prefab");
        test.beerMugPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Beer Mug.prefab");
        test.coffeeCupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Coffee Cup.prefab");
        test.cupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Cup.prefab");

        // Pre-populate trays in Edit Mode so Bartol immediately sees all items & console fit report
        if (robotGo != null)
            test.RunShelfFitTest();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.Refresh();
        Debug.Log("[RobotTestSceneBuilder] Saved " + ScenePath);
    }
}
