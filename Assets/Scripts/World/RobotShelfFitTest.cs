using System.Collections.Generic;
using System.Text;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Standalone shelf fit-test harness for WaiterRobot in Assets/Scenes/RobotTest.unity.
/// Spawns the game's actual Food prefabs onto WaiterRobot's 4 trays, measures exact Renderer.bounds
/// vs shelf vertical clearance and usable tray area, and logs PASS/FAIL per item to the Console.
/// </summary>
public class RobotShelfFitTest : MonoBehaviour
{
    [Header("Robot Reference")]
    public GameObject robotPrefab;
    public Transform robotInstance;

    [Header("Game Food & Drink Prefabs")]
    public GameObject burgerPrefab;
    public GameObject classicBurgerPrefab;
    public GameObject friesPrefab;
    public GameObject colaPrefab;
    public GameObject beerMugPrefab;
    public GameObject coffeeCupPrefab;
    public GameObject cupPrefab;

    [Header("Test Options")]
    [Tooltip("Keep false for clean static fit measurement; set true to test rigidbody resting stability on trays.")]
    public bool testWithPhysics = false;
    public bool runOnStart = true;

    private const string SpawnRootName = "RobotFitTest_Food";

    private struct Placement
    {
        public int trayIndex; // 1 = top, 4 = bottom
        public string label;
        public GameObject prefab;
        public Vector2 localOffsetXZ; // meters on tray plane (x = right/left, y = forward/back)
        public float yawDegrees;
    }

    private void Start()
    {
        if (runOnStart)
            RunShelfFitTest();
    }

    [ContextMenu("Clear Spawned Food")]
    public void ClearSpawnedFood()
    {
        var existing = transform.Find(SpawnRootName);
        if (existing == null && robotInstance != null)
            existing = robotInstance.Find(SpawnRootName);

        if (existing != null)
        {
            if (Application.isPlaying)
                Destroy(existing.gameObject);
            else
                DestroyImmediate(existing.gameObject);
        }
    }

    [ContextMenu("Run Shelf Fit Test")]
    public void RunShelfFitTest()
    {
        EnsureEditorAssetsLoaded();
        EnsureRobotPresent();

        if (robotInstance == null)
        {
            Debug.LogError("[RobotShelfFitTest] WaiterRobot not found and could not be loaded from Assets/Models/Robot/WaiterRobot.fbx.");
            return;
        }

        ClearSpawnedFood();

        // Measure the 4 trays (Tray_1 = top .. Tray_4 = bottom)
        var trayBounds = new Bounds[5];
        var traySlots = new Transform[5];
        var hasTray = new bool[5];

        for (int i = 1; i <= 4; i++)
        {
            Transform tray = FindChildRecursive(robotInstance, "Tray_" + i);
            Transform slot = FindChildRecursive(robotInstance, "TraySlot_" + i);
            traySlots[i] = slot;
            if (tray != null && TryGetCombinedBounds(tray.gameObject, out Bounds b))
            {
                trayBounds[i] = b;
                hasTray[i] = true;
            }
        }

        // Compute usable surface Y and clear vertical space above each shelf
        var surfaceY = new float[5];
        var clearanceM = new float[5];
        for (int i = 1; i <= 4; i++)
        {
            surfaceY[i] = traySlots[i] != null
                ? traySlots[i].position.y
                : (hasTray[i] ? trayBounds[i].min.y + 0.020f : 0f);
        }

        // Tray_1 is open-top (screen is set back inside the arch)
        clearanceM[1] = 0.50f;
        for (int i = 2; i <= 4; i++)
        {
            if (hasTray[i - 1])
                clearanceM[i] = trayBounds[i - 1].min.y - surfaceY[i];
            else
                clearanceM[i] = 0.275f;
        }

        // Optional colliders if testing physics
        if (testWithPhysics)
        {
            for (int i = 1; i <= 4; i++)
            {
                Transform tray = FindChildRecursive(robotInstance, "Tray_" + i);
                if (tray != null && tray.GetComponent<Collider>() == null)
                    tray.gameObject.AddComponent<MeshCollider>();
            }
        }

        var container = new GameObject(SpawnRootName);
        container.transform.SetParent(robotInstance, false);

        var placements = new List<Placement>
        {
            // Tray 1 (top, open above): Tall drinks + Fries + Coffee
            new Placement { trayIndex = 1, label = "Cola",           prefab = colaPrefab,          localOffsetXZ = new Vector2(-0.13f, -0.01f), yawDegrees = 15f },
            new Placement { trayIndex = 1, label = "Fries",          prefab = friesPrefab,         localOffsetXZ = new Vector2( 0.08f, -0.01f), yawDegrees = -10f },
            new Placement { trayIndex = 1, label = "Coffee Cup",     prefab = coffeeCupPrefab,     localOffsetXZ = new Vector2( 0.15f, -0.12f), yawDegrees = 25f },

            // Tray 2: Classic Burger + Beer Mug
            new Placement { trayIndex = 2, label = "Classic Burger", prefab = classicBurgerPrefab, localOffsetXZ = new Vector2(-0.07f,  0.00f), yawDegrees = 10f },
            new Placement { trayIndex = 2, label = "Beer Mug",       prefab = beerMugPrefab,       localOffsetXZ = new Vector2( 0.16f, -0.02f), yawDegrees = -30f },

            // Tray 3: Burger + Cup
            new Placement { trayIndex = 3, label = "Burger",         prefab = burgerPrefab,        localOffsetXZ = new Vector2(-0.06f,  0.00f), yawDegrees = 0f },
            new Placement { trayIndex = 3, label = "Cup",            prefab = cupPrefab,           localOffsetXZ = new Vector2( 0.17f, -0.04f), yawDegrees = 0f },

            // Tray 4 (bottom): 3 Drinks
            new Placement { trayIndex = 4, label = "Beer Mug",       prefab = beerMugPrefab,       localOffsetXZ = new Vector2(-0.14f, -0.01f), yawDegrees = 20f },
            new Placement { trayIndex = 4, label = "Cup",            prefab = cupPrefab,           localOffsetXZ = new Vector2( 0.01f, -0.01f), yawDegrees = 0f },
            new Placement { trayIndex = 4, label = "Coffee Cup",     prefab = coffeeCupPrefab,     localOffsetXZ = new Vector2( 0.15f, -0.01f), yawDegrees = -15f },
        };

        var sb = new StringBuilder();
        sb.AppendLine("=== WAITER ROBOT SHELF FIT TEST REPORT ===");
        for (int i = 1; i <= 4; i++)
        {
            if (hasTray[i])
            {
                Vector3 ts = trayBounds[i].size * 100f;
                string clr = i == 1 ? "OPEN-TOP (50+ cm)" : string.Format("{0:F1} cm", clearanceM[i] * 100f);
                sb.AppendLine(string.Format("Tray_{0}: outer {1:F1} x {2:F1} cm (usable ~50.0 x 40.0 cm), surfaceY={3:F1} cm, clearHeight={4}",
                    i, ts.x, ts.z, surfaceY[i] * 100f, clr));
            }
        }

        int passed = 0;
        int failed = 0;

        foreach (var p in placements)
        {
            if (p.prefab == null)
            {
                sb.AppendLine(string.Format("[SKIP] Tray_{0} {1}: prefab not assigned.", p.trayIndex, p.label));
                continue;
            }

            Vector3 slotPos = traySlots[p.trayIndex] != null
                ? traySlots[p.trayIndex].position
                : new Vector3(0f, surfaceY[p.trayIndex], 0f);

            // Spawn item
            GameObject item = Instantiate(p.prefab, container.transform);
            item.name = string.Format("T{0}_{1}", p.trayIndex, p.label.Replace(" ", ""));

            if (!testWithPhysics)
            {
                foreach (var rb in item.GetComponentsInChildren<Rigidbody>(true))
                {
                    rb.isKinematic = true;
                    rb.useGravity = false;
                }
            }

            // Position on tray using robot's local axes
            Vector3 worldOffset = robotInstance.right * p.localOffsetXZ.x + robotInstance.forward * p.localOffsetXZ.y;
            item.transform.position = slotPos + worldOffset;
            item.transform.rotation = robotInstance.rotation * Quaternion.Euler(0f, p.yawDegrees, 0f);

            if (TryGetCombinedBounds(item, out Bounds ib))
            {
                // Shift vertically so item bottom sits flush on tray surface
                float dy = surfaceY[p.trayIndex] - ib.min.y;
                item.transform.position += new Vector3(0f, dy, 0f);
                TryGetCombinedBounds(item, out ib);

                float wCm = ib.size.x * 100f;
                float dCm = ib.size.z * 100f;
                float hCm = ib.size.y * 100f;
                float clearCm = clearanceM[p.trayIndex] * 100f;
                float marginCm = clearCm - hCm;
                bool fitsVert = marginCm >= 0f;
                bool fitsHoriz = wCm <= 50.0f && dCm <= 40.0f;
                bool ok = fitsVert && fitsHoriz;
                if (ok) passed++; else failed++;

                sb.AppendLine(string.Format("[{0}] Tray_{1} | {2,-14} | {3:F1} x {4:F1} x {5:F1} cm (WxDxH) | clear={6:F1} cm | margin={7:+0.0;-0.0} cm",
                    ok ? "PASS" : "FAIL", p.trayIndex, p.label, wCm, dCm, hCm, clearCm, marginCm));
            }
            else
            {
                sb.AppendLine(string.Format("[WARN] Tray_{0} | {1}: no Renderer bounds found.", p.trayIndex, p.label));
            }
        }

        sb.AppendLine(string.Format("=== SUMMARY: {0} PASS, {1} FAIL ===", passed, failed));
        Debug.Log(sb.ToString());
    }

    private void EnsureRobotPresent()
    {
        if (robotInstance == null)
        {
            var found = GameObject.Find("WaiterRobot");
            if (found != null)
                robotInstance = found.transform;
        }

        if (robotInstance == null && robotPrefab != null)
        {
            GameObject inst = Instantiate(robotPrefab, Vector3.zero, Quaternion.identity);
            inst.name = "WaiterRobot";
            robotInstance = inst.transform;
        }
    }

    private void EnsureEditorAssetsLoaded()
    {
#if UNITY_EDITOR
        if (robotPrefab == null)
            robotPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Robot/WaiterRobot.fbx");
        if (burgerPrefab == null)
            burgerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Burger.prefab");
        if (classicBurgerPrefab == null)
            classicBurgerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Classic Burger.prefab");
        if (friesPrefab == null)
            friesPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Fries.prefab");
        if (colaPrefab == null)
            colaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Cola.prefab");
        if (beerMugPrefab == null)
            beerMugPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Beer Mug.prefab");
        if (coffeeCupPrefab == null)
            coffeeCupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Coffee Cup.prefab");
        if (cupPrefab == null)
            cupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Food/Cup.prefab");
#endif
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root.name == targetName) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform res = FindChildRecursive(root.GetChild(i), targetName);
            if (res != null) return res;
        }
        return null;
    }

    private static bool TryGetCombinedBounds(GameObject go, out Bounds bounds)
    {
        var renderers = go.GetComponentsInChildren<Renderer>(false);
        bounds = new Bounds();
        bool init = false;
        foreach (var r in renderers)
        {
            if (!init)
            {
                bounds = r.bounds;
                init = true;
            }
            else
            {
                bounds.Encapsulate(r.bounds);
            }
        }
        return init;
    }
}
