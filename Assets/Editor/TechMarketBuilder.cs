using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// The Tech Market as one prefab: Resources/Tech Market. TechMarket.cs brings it into the game. The models come from Tools/make_tech.py.
public static partial class PlayerSceneBuilder
{
    const string TechPrefab = "Assets/Resources/Tech Market.prefab";

    [MenuItem("Tools/Beach Restaurant/Rebuild tech market")]
    public static void TechMarketFromMenu()
    {
        if (EditorUtility.DisplayDialog("Rebuild", "This replaces the prefab Resources/Tech Market. Manual changes to it are lost.", "Rebuild", "Cancel")) BuildTechMarket();
    }

    /// The shop, and the map with it.
    public static void RunTechMarket()
    {
        try { BuildTechMarket(); BuildMap(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void BuildTechMarket()
    {
        AssetDatabase.Refresh();
        WornModels();
        string before = colliderFolder;
        colliderFolder = Models + "Colliders/Tech";      // its own copies: the scene holds on to the others
        pieces.Clear();
        var root = new GameObject("Tech Market");
        try
        {
            var market = root.AddComponent<TechMarket>();
            var t = root.transform;
            Solid(MapModels + "TechMarket", t, Vector3.zero);
            GameObject Pane(Transform parent, Vector3 at, Vector3 size)
            {
                var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
                glass.name = "Shop Window";
                glass.transform.SetParent(parent, false);
                glass.transform.localPosition = at;
                glass.transform.localScale = size;
                glass.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Materials + "WindowGlass.mat");
                glass.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
                return glass;
            }
            foreach (int q in new[] { -1, 1 }) Pane(t, new Vector3(q * 2.375f, 1.35f, 3.38f), new Vector3(2.1f, 1.95f, .012f));
            var inside = Spot("Inside", t, 0, .06f, 0);
            var small = Child("Goods", inside);              // only there while somebody is near enough to see them
            var near = root.AddComponent<NearOnly>();
            near.things = new[] { small.gameObject };
            near.near = 30;

            var door = Spot("Doors", inside, 0, 0, 3.17f).gameObject.AddComponent<SlidingDoor>();
            Transform Half(string name, float x)
            {
                var h = Spot(name, door.transform, x, 0, 0);
                h.gameObject.AddComponent<Rigidbody>().isKinematic = true;
                Fixture(MapModels + "MarketDoor", h, Vector3.zero);
                foreach (var r in h.GetComponentsInChildren<MeshRenderer>())
                    r.sharedMaterials = r.sharedMaterials.Select(_ => Paint("TechDoor", new Color(.17f, .21f, .255f))).ToArray();
                Pane(h, new Vector3(0, 1.12f, 0), new Vector3(.78f, 2.06f, .012f));
                return h;
            }
            door.left = Half("Left", -.46f);
            door.right = Half("Right", .46f);

            // a board on the wall; the second line is the price
            Text Board(Vector3 at, float yaw, string name, string money)
            {
                var p = Paper("Sign", inside, at.x, at.y, at.z, 820, 270);
                p.localRotation = Quaternion.Euler(0, yaw + 180, 0);
                p.localScale *= 1.35f;
                p.SetParent(small, true);
                Draw("Board", p, Wood("plank", 26), 0, 0, 820, 270);
                Write("Name", p, name, 74, Cream, 0, 56, 780, 100);
                return Write("Money", p, money, 88, new Color(1, .84f, .35f), 0, -46, 780, 120);
            }

            // ---- scooters on the right as one comes in, robots on the left
            float[] scooterRow = { 2.05f, .4f, -1.25f }, robotRow = { 2.2f, .85f, -.5f };
            market.scooterPlaces = scooterRow.Select((z, i) =>
            {
                Solid(MapModels + "ScooterPad", inside, new Vector3(-2.9f, 0, z), 90);
                return At("Scooter Place " + (i + 1), inside, new Vector3(-2.9f, .112f, z), 70);
            }).ToArray();
            market.robotPlaces = robotRow.Select((z, i) =>
            {
                Solid(MapModels + "RobotPad", inside, new Vector3(3.1f, 0, z), 0);
                return At("Robot Place " + (i + 1), inside, new Vector3(3.1f, .112f, z), -90);
            }).ToArray();
            ScooterVariant[] scooterVariants = { ScooterVariant.OriginalTeal, ScooterVariant.RacingRed, ScooterVariant.MidnightGold };
            var parkSpot = Spot("Parking Place", t, 2.4f, 0, 4.55f);
            parkSpot.localRotation = Quaternion.Euler(0, 62, 0);
            var sales = new ScooterShopDisplay[3];
            for (int i = 0; i < 3; i++)
            {
                var v = scooterVariants[i];
                float cost = ScooterVisuals.DefaultPrice(v);
                var price = Board(new Vector3(-3.72f, 1.95f, scooterRow[i]), 90, ScooterVisuals.SignTitle(v), Euros(cost));
                Board(new Vector3(3.72f, 2.3f, robotRow[i]), -90, "WAITER ROBOT", "COMING SOON").fontSize = 70;
                var stand = Child(i == 0 ? "Scooter Shop Display" : "Scooter Shop Display " + v, market.scooterPlaces[i], GameLayers.World);
                var sale = stand.gameObject.AddComponent<ScooterShopDisplay>();
                sale.variant = v;
                sale.scooterPrice = cost;
                sale.displayName = ScooterVisuals.FriendlyName(v);
                sale.parkSlotIndex = i;
                sale.price = price;
                sale.park = parkSpot;
                sale.where = "outside the Tech Market";
                sales[i] = sale;
                if (i == 0) market.scooter = sale;
            }
            string[] robotModels = { "Robot/WaiterRobot_ClassicRed", "Robot/WaiterRobot_OceanTeal", "Robot/WaiterRobot_MidnightGold" };
            for (int i = 0; i < 3; i++)
            {
                var robot = Fixture(robotModels[i], market.robotPlaces[i], Vector3.zero);
                var show = robot.AddComponent<ShowPiece>();
                show.words = "Waiter Robot - coming soon";
                show.focus = Spot("Focus", robot.transform, 0, 1, 0);
                show.focusRadius = .5f;
                show.reach = 2.8f;
                show.glowing = Meshes(robot);
            }

            // ---- things to look at
            Solid(MapModels + "TechTable", inside, new Vector3(-.05f, 0, .35f), 0);
            for (int i = 0; i < 3; i++) Solid(MapModels + "TechShelf", inside, new Vector3(-2.6f + i * 1.104f, i % 2 * .004f, -3.0f), 0);
            Solid(MapModels + "ScreenWall", inside, new Vector3(2.05f, 1.85f, -3.25f), 0);

            // ---- the counter
            var counter = At("Tech Counter", inside, new Vector3(1.85f, 0, -1.75f), 0);
            Fixture(MapModels + "TechCounter", counter, Vector3.zero);
            var machine = Furniture("Kitchen/CashRegister", At("Shop Register", counter, new Vector3(.76f, .95f, 0), 180), Vector3.zero);
            machine.transform.localRotation = Quaternion.identity;
            var keeper = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Guests/Guest_Indie.prefab"), inside);
            PrefabUtility.UnpackPrefabInstance(keeper, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            keeper.name = "Tech Seller";
            keeper.transform.localPosition = new Vector3(1.75f, 0, -2.6f);
            keeper.transform.localRotation = Quaternion.identity;
            var customer = keeper.GetComponent<CustomerController>();
            if (customer.bubble) UnityEngine.Object.DestroyImmediate(customer.bubble.gameObject);
            UnityEngine.Object.DestroyImmediate(customer);
            var talks = keeper.AddComponent<Shopkeeper>();
            talks.above = keeper.GetComponent<Guest>().crown + .1f;
            talks.hellos = new[] { "Welcome to Tech Market!", "Scooters on the right, robots on the left!", "Feel free to try the laptops!", "Looking for something fast?" };
            talks.thanks = new[] { "Enjoy the ride!", "Great choice!", "It is parked right outside!", "Mind the crabs on the road!" };
            foreach (var s in sales) if (s) s.keeper = talks;

            foreach (float z in new[] { 1.5f, -1.7f })
            {
                var lamp = Spot("Shop Lamp", inside, 0, 2.4f, z).gameObject.AddComponent<Light>();
                lamp.type = LightType.Point;
                lamp.color = new Color(.95f, .98f, 1);
                lamp.intensity = 2.3f;
                lamp.range = 6.5f;
                lamp.shadows = LightShadows.None;
            }
            // what Surfaces() does for the rest of the map
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                if (Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(mesh)) == "TechMarket") r.sharedMaterials = r.sharedMaterials.Select(m => !m ? m : Known("HouseA", mesh.name, m) ?? m).ToArray();
            }
            PrefabUtility.SaveAsPrefabAsset(root, TechPrefab);
            AssetDatabase.SaveAssets();
            Debug.Log($"REPORT tech market: {root.GetComponentsInChildren<MeshRenderer>(true).Length} renderers, {root.GetComponentsInChildren<Collider>(true).Length} colliders");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            colliderFolder = before;
            pieces.Clear();
        }
    }
}
