using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

/// The rental beach as one prefab: Resources/Beach Club. BeachClub.cs brings it into the game. Its sand and the stand come from Tools/make_beach.py.
public static partial class PlayerSceneBuilder
{
    const string ClubPrefab = "Assets/Resources/Beach Club.prefab";

    [MenuItem("Tools/Beach Restaurant/Rebuild beach club")]
    public static void BeachClubFromMenu()
    {
        if (EditorUtility.DisplayDialog("Rebuild", "This replaces the prefab Resources/Beach Club. Manual changes to it are lost.", "Rebuild", "Cancel")) BuildBeachClub();
    }

    /// The beach, and the map with it.
    public static void RunBeachClub()
    {
        try { BuildBeachClub(); BuildMap(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void BuildBeachClub()
    {
        AssetDatabase.Refresh();
        WornModels();
        string before = colliderFolder;
        colliderFolder = Models + "Colliders/Beach";      // its own copies: the scene holds on to the others
        pieces.Clear();
        var root = new GameObject("Beach Club");
        try
        {
            var club = root.AddComponent<BeachClub>();
            var t = root.transform;
            const float sand = -.032f, walk = 23;
            Solid(MapModels + "BeachSand", t, Vector3.zero);
            Solid(MapModels + "BeachWalk", t, Vector3.zero);

            // ---- fifteen loungers, every one with its own umbrella, all look at the sea
            var blue = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Worn/paint AwningBlue 2F6DB5.mat");
            var beds = new List<Transform>();
            foreach (var (x, sides) in new[] { (-37.5f, new[] { -8.4f, -3.7f, 3.7f, 8.4f }), (-42.5f, new[] { -8.4f, -3.7f, 3.7f, 8.4f }), (-47.5f, new[] { -8.4f, -3.7f, 3.7f, 8.4f }), (-52.3f, new[] { -4.6f, 0, 4.6f }) })
                foreach (float side in sides)
                {
                    int i = beds.Count;
                    var place = At("Rental " + (i + 1), t, new Vector3(x + (i * 37 % 5 - 2) * .09f, sand, walk + side), 270 + (i * 53 % 9 - 4));
                    beds.Add(Solid("Lounger", place, Vector3.zero).transform);
                    var umbrella = Solid("Umbrella", place, new Vector3(0, 0, -1.3f), i * 47);
                    foreach (var r in umbrella.GetComponentsInChildren<MeshRenderer>())
                        r.sharedMaterials = r.sharedMaterials.Select(m => m && m.name.Contains("Red") ? blue : m).ToArray();
                }
            club.loungers = beds.ToArray();
            foreach (var (x, z, yaw) in new[] { (-25f, 33.6f, 40f), (-32.5f, 33.4f, 210f), (-40f, 35f, 100f), (-50f, 32.4f, 320f), (-27.5f, 11.8f, 70f), (-36.5f, 9.6f, 180f), (-45f, 12f, 260f) })
                Solid("Palm", t, new Vector3(x, sand, z), yaw);
            foreach (var (x, z, yaw) in new[] { (-34.6f, 7f, 10f), (-35.6f, 6.6f, 130f), (-55.2f, 28.6f, 200f), (-45.5f, 35.6f, 80f) }) Solid("Rock", t, new Vector3(x, -.08f, z), yaw);

            // ---- the stand
            var hut = At("Lounger Stand", t, new Vector3(-29, -.03f, 27.1f), 180);
            Solid(MapModels + "BeachHut", hut, Vector3.zero);
            club.desk = Spot("Desk", hut, 0, 0, 1.85f);
            Lantern(hut, new Vector3(0, 2.2f, .5f), 3.4f, 8);
            var keeper = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Guests/Guest_Surfer.prefab"), hut);
            PrefabUtility.UnpackPrefabInstance(keeper, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            keeper.name = "Beach Seller";
            keeper.transform.localPosition = new Vector3(-.1f, .06f, .05f);
            keeper.transform.localRotation = Quaternion.identity;
            var customer = keeper.GetComponent<CustomerController>();
            if (customer.bubble) UnityEngine.Object.DestroyImmediate(customer.bubble.gameObject);
            UnityEngine.Object.DestroyImmediate(customer);
            var guest = keeper.GetComponent<Guest>();
            var talks = keeper.AddComponent<Shopkeeper>();
            talks.above = guest.crown + .1f;
            talks.hellos = new[] { "Sun's out! Need a lounger?", "Best spot on the island!", "Ten euros and the sun is yours!", "Aloha! Nice and warm today!" };
            talks.thanks = new[] { "Deal! Now you're the boss!" };
            var seller = club.seller = keeper.AddComponent<BeachSeller>();
            seller.club = club;
            seller.keeper = talks;
            seller.focus = guest.chest;
            seller.focusRadius = .45f;
            seller.reach = 3.2f;

            var sign = At("Beach Board", t, new Vector3(-25.4f, sand, 25.5f), 140);
            Solid(MapModels + "BeachSign", sign, Vector3.zero);
            var paper = Paper("Sign", sign, 0, 1.2f, .032f, 1500, 1020);
            paper.localRotation = Quaternion.Euler(0, 180, 0);
            var gold = new Color(1, .84f, .35f);
            Draw("Board", paper, Wood("plank", 26), 0, 0, 1500, 1020);
            Write("Name", paper, "LOUNGER + UMBRELLA", 112, Cream, 0, 350, 1400, 150);
            Write("Money", paper, Euros(club.fee), 210, gold, 0, 145, 1400, 250);
            club.today = Write("Today", paper, "Rented today: 0", 104, Cream, 0, -130, 1400, 150);
            club.earned = Write("Earned", paper, "BUSINESS FOR SALE", 104, gold, 0, -320, 1400, 150);

            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))      // what Surfaces() does for the rest of the map
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                string model = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(mesh));
                r.sharedMaterials = r.sharedMaterials.Select(m => !m ? m : Known(model == "BeachSand" ? "Land" : model, mesh.name, m) ?? m).ToArray();
            }

            // ---- where people can walk, and how they get here from the old beach
            UnityEngine.Physics.SyncTransforms();
            var sources = new List<NavMeshBuildSource>();
            UnityEngine.AI.NavMeshBuilder.CollectSources(t, GameLayers.WorldMask, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
            var settings = NavMesh.GetSettingsByID(0);      // like GuestBuilder
            settings.agentRadius = .37f;
            settings.agentHeight = 1.9f;
            settings.agentClimb = .16f;
            settings.agentSlope = 20;
            settings.overrideVoxelSize = true;
            settings.voxelSize = .06f;
            var area = new Bounds();
            area.SetMinMax(new Vector3(-62, -.07f, 0), new Vector3(-8, 2.5f, 42));
            var floor = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(settings, sources, area, Vector3.zero, Quaternion.identity);
            const string floorPath = "Assets/Scenes/BeachFloor.asset";
            AssetDatabase.DeleteAsset(floorPath);
            AssetDatabase.CreateAsset(floor, floorPath);
            club.floor = floor;
            // the old shore here, from make_map.py
            var shore = new[] { (200f, -830f), (20f, -500f), (-60f, -150f), (-230f, 130f), (-480f, 330f) }.Select(p => Plan(p.Item1, p.Item2)).ToArray();
            var bridges = new List<Vector3>();
            foreach (float z in new[] { 11.5f, 14.8f, 18.1f, 21.4f, 24.7f, 28 })
                for (int i = 0; i + 1 < shore.Length; i++)
                    if (shore[i].z >= z && shore[i + 1].z < z)
                    {
                        float x = Mathf.Lerp(shore[i].x, shore[i + 1].x, Mathf.InverseLerp(shore[i].z, shore[i + 1].z, z));
                        bridges.Add(new Vector3(x + 2.5f, -.03f, z));
                        bridges.Add(new Vector3(x - 1.5f, sand, z));
                    }
            club.bridges = bridges.ToArray();
            PrefabUtility.SaveAsPrefabAsset(root, ClubPrefab);
            AssetDatabase.SaveAssets();
            Debug.Log($"REPORT beach club: {beds.Count} loungers, {root.GetComponentsInChildren<MeshRenderer>(true).Length} renderers, {root.GetComponentsInChildren<Collider>(true).Length} colliders, {bridges.Count / 2} bridges");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            colliderFolder = before;
            pieces.Clear();
        }
    }
}
