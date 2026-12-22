using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// The third island, out to sea from the rental beach, as one prefab: Resources/Cafe Island. CafeIsland.cs brings it into the game.
/// The models come from Tools/make_cove.py (Cove, CoveBar, BarStool and the sea with three islands); the tables and chairs are the ones of the Beach Café.
public static partial class PlayerSceneBuilder
{
    const string CovePrefab = "Assets/Resources/Cafe Island.prefab";

    [MenuItem("Tools/Beach Restaurant/Rebuild cafe island")]
    public static void CafeIslandFromMenu()
    {
        if (EditorUtility.DisplayDialog("Rebuild", "This replaces the prefab Resources/Cafe Island. Manual changes to it are lost.", "Rebuild", "Cancel")) BuildCafeIsland();
    }

    public static void RunCafeIsland()
    {
        try { BuildCafeIsland(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void BuildCafeIsland()
    {
        AssetDatabase.Refresh();
        WornModels();
        string before = colliderFolder;
        colliderFolder = Models + "Colliders/Cove";
        pieces.Clear();
        var root = new GameObject("Cafe Island");
        try
        {
            var all = root.AddComponent<CafeIsland>();
            const float floor = .36f;
            var land = At("Cove", root.transform, new Vector3(SeaSurface.Cove.x, 0, SeaSurface.Cove.y), SeaSurface.CoveYaw);
            Solid(MapModels + "Cove", land, Vector3.zero);

            // the bar and its terrace
            var bar = At("Cove Bar", land, Vector3.zero, 0);
            Solid(MapModels + "CoveBar", bar, Vector3.zero);
            foreach (var x in new[] { -1.6f, -1.02f, -.45f }) Solid(MapModels + "BarStool", bar, new Vector3(x, floor, 6.0f), x * 9);       // the right half is for the waiter
            var business = FurnishBar(bar, floor);
            int number = 0;
            foreach (var (x, z) in new[] { (-2.9f, 7.5f), (2.9f, 7.5f), (-2.9f, 10.4f), (2.9f, 10.4f) })
            {
                number++;
                Solid("Cafe/CafeTable", bar, new Vector3(x, floor, z), x * 7 + z * 5);
                for (int k = 0; k < 3; k++)
                {
                    float a = (k * 120 + (x < 0 ? 30 : 90) + z * 11) * Mathf.Deg2Rad;
                    var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                    var at = new Vector3(x, floor, z) + dir * .78f;
                    if (Mathf.Abs(at.x) > 4.45f) continue;      // no chair against the railing
                    // people sit on it, so it moves; it faces its table exactly
                    float yaw = Mathf.Atan2(-dir.x, -dir.z) * Mathf.Rad2Deg;
                    var chair = Solid("Cafe/CafeChair", bar, at, yaw);
                    foreach (var c in chair.GetComponentsInChildren<Transform>()) c.gameObject.isStatic = false;
                    chair.AddComponent<Rigidbody>().isKinematic = true;
                    var seat = chair.AddComponent<Seat>();
                    seat.table = At("Side of table " + number, bar, new Vector3(x, floor, z), yaw + 90);
                    seat.number = number;
                }
            }
            all.coffeePlace = Spot("Coffee Machine Place", bar, -1.62f, floor + .94f, 2.62f);
            all.fridgePlaces = new[] { Spot("Fridge Place 1", bar, .41f, floor, 2.62f), Spot("Fridge Place 2", bar, 1.35f, floor, 2.62f) };
            Lantern(bar, new Vector3(0, 2.6f, 8.6f), 3.2f, 10);
            Lantern(bar, new Vector3(0, 2.6f, 4.2f), 1.8f, 5);

            // the houses behind it, their doors toward the bar
            foreach (var (model, x, z, yaw) in new[] { ("HouseA", -13f, -5f, 30f), ("HouseG", -2f, -12f, 4f), ("HouseC", 10.5f, -10f, -28f), ("HouseF", 15.5f, 2f, -72f) })
                Solid(MapModels + model, land, new Vector3(x, -.03f, z), yaw);      // a little into the ground: some stand on the sand, which is lower than the grass
            foreach (var (x, z, yaw) in new[] { (-20f, 6f, 20f), (19.5f, -6.5f, 140f), (-8.5f, 14f, 250f), (9f, 14.5f, 80f), (-19f, -10f, 200f), (4.5f, -17f, 310f), (21f, 8f, 40f), (-14f, 13.5f, 170f) })
                Solid("Palm", land, new Vector3(x, -.03f, z), yaw);
            foreach (var (model, x, z, yaw) in new[] { ("Bush", -8.2f, -1.2f, 0f), ("Oleander", 6.4f, -3f, 70f), ("Bush", 7.2f, 1.6f, 130f), ("Oleander", -16.5f, 1.6f, 200f), ("Oleander", -6.5f, -9.5f, 20f), ("Bush", 3.6f, -9.8f, 260f), ("Bush", 17f, -2.6f, 90f) })
                Solid(MapModels + model, land, new Vector3(x, 0, z), yaw);
            foreach (var (x, z, yaw) in new[] { (-23.5f, 3f, 40f), (-21.6f, 11.6f, 160f), (22.6f, 11f, 90f), (-21f, -12.6f, 10f), (2f, -21.4f, 200f), (17.6f, -16.4f, 300f), (24.5f, -3f, 120f) })
                Solid("Rock", land, new Vector3(x, -.08f, z), yaw);

            all.jetty = Pier("Cove Jetty", root.transform, land.TransformPoint(0, -.03f, 18.2f), SeaSurface.CoveYaw);

            // what Surfaces() does for the rest of the map
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                string model = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(mesh));
                string like = model == "Cove" ? "Land" : model is "HouseF" or "HouseG" ? "HouseA" : model;
                r.sharedMaterials = r.sharedMaterials.Select(m => !m ? m : Known(like, mesh.name, m) ?? m).ToArray();
            }
            // ---- where people can walk, and who lives here (CoveLife)
            UnityEngine.Physics.SyncTransforms();
            var sources = new System.Collections.Generic.List<UnityEngine.AI.NavMeshBuildSource>();
            UnityEngine.AI.NavMeshBuilder.CollectSources(root.transform, GameLayers.WorldMask, UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders, 0, new System.Collections.Generic.List<UnityEngine.AI.NavMeshBuildMarkup>(), sources);
            var settings = UnityEngine.AI.NavMesh.GetSettingsByID(0);      // like GuestBuilder
            settings.agentRadius = .37f;
            settings.agentHeight = 1.9f;
            settings.agentClimb = .16f;
            settings.agentSlope = 20;
            settings.overrideVoxelSize = true;
            settings.voxelSize = .06f;
            var area = new Bounds();
            area.SetMinMax(new Vector3(SeaSurface.Cove.x - 34, -.07f, SeaSurface.Cove.y - 34), new Vector3(SeaSurface.Cove.x + 34, 2.6f, SeaSurface.Cove.y + 34));
            var walk = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(settings, sources, area, Vector3.zero, Quaternion.identity);
            const string walkPath = "Assets/Scenes/CoveFloor.asset";
            AssetDatabase.DeleteAsset(walkPath);
            AssetDatabase.CreateAsset(walk, walkPath);
            all.floor = walk;
            all.residents = Directory.GetFiles(Prefabs + "Guests", "Guest_*.prefab").Select(p => AssetDatabase.LoadAssetAtPath<GameObject>(p.Replace('\\', '/'))).Where(p => p).ToArray();
            EmployBar(business, bar, floor);       // after the floor, so that they are no obstacles
            PrefabUtility.SaveAsPrefabAsset(root, CovePrefab);
            AssetDatabase.SaveAssets();
            foreach (var r in bar.GetComponentsInChildren<Renderer>(true)) if (r.transform.parent && r.GetComponentInParent<CoveBar>() && !r.GetComponentInParent<Guest>() && r.transform.position.y > floor + .8f && r is MeshRenderer && r.name.Contains("Machine")) Debug.Log($"REPORT {r.name} {bar.InverseTransformPoint(r.bounds.center)} {r.bounds.size}");
            Debug.Log($"REPORT cafe island: {root.GetComponentsInChildren<MeshRenderer>(true).Length} renderers, {root.GetComponentsInChildren<Collider>(true).Length} colliders");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            colliderFolder = before;
            pieces.Clear();
        }
    }
}
