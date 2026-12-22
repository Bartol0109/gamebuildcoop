using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// The little island with the fish shop, both jetties and the boat, as one prefab: Resources/Fish Island.
/// FishIsland.cs brings it into the game, so the restaurant scene stays as it is. The models come from Tools/make_islet.py, make_fish.py and make_tackle.py.
public static partial class PlayerSceneBuilder
{
    const string IsletPrefab = "Assets/Resources/Fish Island.prefab";

    [MenuItem("Tools/Beach Restaurant/Rebuild fish island")]
    public static void FishIslandFromMenu()
    {
        if (EditorUtility.DisplayDialog("Rebuild", "This replaces the prefab Resources/Fish Island. Manual changes to it are lost.", "Rebuild", "Cancel")) BuildFishIsland();
    }

    public static void RunFishIsland()
    {
        try { BuildFishIsland(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void BuildFishIsland()
    {
        AssetDatabase.Refresh();
        WornModels();
        string before = colliderFolder;
        colliderFolder = Models + "Colliders/Islet";      // its own copies: the scene holds on to the others
        pieces.Clear();
        var root = new GameObject("Fish Island");
        try
        {
            var all = root.AddComponent<FishIsland>();
            all.fish = Data_<Supply>("Supply Fresh Fish", s =>
            {
                s.displayName = "Fresh Fish";
                s.icon = Icon("pack_fish");
                s.pack = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Kitchen/PackFish.fbx");
                s.perPack = 10;
                s.price = 12;
            });
            Vector3 middle = new Vector3(SeaSurface.Islet.x, 0, SeaSurface.Islet.y);
            var land = At("Islet", root.transform, middle, SeaSurface.IsletYaw);
            Solid(MapModels + "Islet", land, Vector3.zero);
            Solid(MapModels + "HouseF", land, new Vector3(-8.1f, 0, -.9f), 35);
            foreach (var (x, z, yaw) in new[] { (-12.6f, 6.6f, 20f), (12.4f, 7f, 140f), (-3.4f, -9.6f, 250f), (6.4f, -9.4f, 80f), (-13.6f, -4.6f, 200f), (14f, -4.6f, 310f) }) Solid("Palm", land, new Vector3(x, -.03f, z), yaw);
            foreach (var (model, x, z, yaw) in new[] { ("Bush", -4.4f, -3.6f, 0f), ("Oleander", -11.4f, 3f, 70f), ("Bush", 6.1f, -3.4f, 130f), ("Oleander", 13f, 2.6f, 200f), ("Oleander", 1.6f, -5.6f, 20f), ("Bush", -8.4f, -6.2f, 260f) })
                Solid(MapModels + model, land, new Vector3(x, 0, z), yaw);
            foreach (var (x, z, yaw) in new[] { (-9.8f, 11f, 40f), (-10.9f, 10.2f, 160f), (13.6f, 8.4f, 90f), (-15.6f, -2.2f, 10f), (3f, -12.8f, 200f), (11.6f, -9.6f, 300f) }) Solid("Rock", land, new Vector3(x, -.08f, z), yaw);
            Solid(MapModels + "NetRack", land, new Vector3(-6.6f, -.03f, 8.2f), 18);
            Solid(MapModels + "FishCrates", land, new Vector3(5.5f, 0, 2.9f), -12);
            Solid(MapModels + "Barrel", land, new Vector3(5.35f, 0, 1.9f));
            Solid(MapModels + "Barrel", land, new Vector3(5.75f, 0, 1.35f), 40);
            Solid(MapModels + "Barrel", land, new Vector3(-2.1f, 0, 2.7f), 70);
            BuildFishShop(land, all.fish);
            BuildTackleShop(land);

            // in front of the yellow house between the stone one and the pink one
            all.home = Pier("Jetty", root.transform, new Vector3(33.62f, -.03f, 29.22f), 35);
            all.islet = Pier("Islet Jetty", root.transform, land.TransformPoint(1.5f, -.03f, 11), SeaSurface.IsletYaw);
            all.boat = BuildBoat(root.transform, all.home);
            AddFishing(root.transform, all.boat);

            // what Surfaces() does for the rest of the map
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                string model = Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(mesh));
                string like = model == "Islet" ? "Land" : model == "HouseF" ? "HouseA" : model;
                r.sharedMaterials = r.sharedMaterials.Select(m => !m ? m : Known(like, mesh.name, m) ?? m).ToArray();
            }
            PrefabUtility.SaveAsPrefabAsset(root, IsletPrefab);
            AssetDatabase.SaveAssets();
            Debug.Log($"REPORT fish island: {root.GetComponentsInChildren<MeshRenderer>(true).Length} renderers, {root.GetComponentsInChildren<Collider>(true).Length} colliders");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
            colliderFolder = before;
            pieces.Clear();
        }
    }

    static Material Known(string model, string mesh, Material plain)
    {
        var m = Painted(model, mesh, plain);
        return m ? m : (m = Windy(model, mesh, plain)) ? m : null;
    }

    static void Lantern(Transform parent, Vector3 at, float power, float range)
    {
        var l = Spot("Lantern", parent, at.x, at.y, at.z).gameObject.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1, .84f, .6f);
        l.intensity = power;
        l.range = range;
        l.shadows = LightShadows.None;
        l.gameObject.AddComponent<EveningLamp>().lamp = l;
    }

    static Jetty Pier(string name, Transform parent, Vector3 at, float yaw)
    {
        var t = At(name, parent, at, yaw);
        Solid(MapModels + "Jetty", t, Vector3.zero);
        // nobody falls off it
        void Wall(Vector3 middle, Vector3 size)
        {
            var w = Child("Edge", t, GameLayers.Edge);
            w.localPosition = middle;
            w.gameObject.AddComponent<BoxCollider>().size = size;
        }
        const float from = 3.4f, tall = 4;
        foreach (int q in new[] { -1, 1 }) Wall(new Vector3(q * (Jetty.Half + .1f), tall / 2, (from + Jetty.Length) / 2), new Vector3(.2f, tall, Jetty.Length - from));
        Wall(new Vector3(0, tall / 2, Jetty.Length + .1f), new Vector3(Jetty.Half * 2 + .4f, tall, .2f));
        var round = Spot("Standing", t, 0, .5f, Jetty.Length / 2).gameObject.AddComponent<NavMeshObstacle>();      // people on the beach walk round it
        round.shape = NavMeshObstacleShape.Box;
        round.size = new Vector3(Jetty.Half * 2 + .2f, 1.6f, Jetty.Length);
        round.carving = true;
        Lantern(t, new Vector3(-.65f, 2.15f, Jetty.Length - .35f), 2.6f, 8);
        return t.gameObject.AddComponent<Jetty>();
    }

    // ------------------------------------------------------------------ the shop: the same basket, shelf, till and box as in the Beach Market
    static void BuildFishShop(Transform land, Supply fish)
    {
        var shop = At("Fish Shop", land, new Vector3(1.5f, 0, 1.2f), 0);
        Solid(MapModels + "FishShop", shop, Vector3.zero);
        var inside = Spot("Inside", shop, 0, .06f, 0);
        var small = Child("Goods", inside);
        var near = shop.gameObject.AddComponent<NearOnly>();
        near.things = new[] { small.gameObject };
        near.near = 34;

        var stand = At("Fresh Fish", inside, new Vector3(-1.22f, 0, .95f), 0);
        var shelf = stand.gameObject.AddComponent<ShopShelf>();
        shelf.supply = fish;
        shelf.reach = 2.8f;
        shelf.focus = Spot("Focus", stand, -.2f, .9f, .1f);
        shelf.focusRadius = .6f;
        shelf.glowing = Meshes(Fixture(MapModels + "FishStand", stand, Vector3.zero));
        shelf.front = (from row in new[] { .24f, -.02f, -.28f } from i in Enumerable.Range(0, 5)
                       select Model("Kitchen/PackFish", stand, new Vector3(-.88f + i * .27f, .79f - row * .404f, row)).transform).ToArray();
        foreach (var p in shelf.front)
        {
            p.localRotation = Quaternion.Euler(22, 0, 0);
            p.SetParent(small, true);
        }
        var price = Paper("Price", stand, -.35f, 1.45f, -.4f, 780, 150);
        price.localRotation = Quaternion.Euler(0, 180, 0);
        price.SetParent(small, true);
        Draw("Board", price, Wood("plank", 26), 0, 0, 780, 150);
        Write("Name", price, fish.displayName, 62, Cream, -115, 6, 520, 110, TextAnchor.MiddleLeft);
        Write("Money", price, Euros(fish.price), 70, new Color(1, .84f, .35f), 275, 6, 190, 110, TextAnchor.MiddleRight);
        var pole = Cylinder("Pole", stand);
        pole.localPosition = new Vector3(-.35f, 1.15f, -.43f);
        pole.localScale = new Vector3(.03f, .26f, .03f);
        pole.GetComponent<MeshRenderer>().sharedMaterial = Paint("ShopPole", new Color(.35f, .22f, .13f));

        var stack = At("Baskets", inside, new Vector3(-2.62f, 0, 1.42f), 0).gameObject.AddComponent<BasketStack>();
        stack.basket = AssetDatabase.LoadAssetAtPath<Carryable>("Assets/Prefabs/Food/Shopping Basket.prefab");
        stack.outside = 3.4f;
        stack.glowing = Enumerable.Range(0, 4).SelectMany(i => Meshes(Model("Kitchen/Basket", stack.transform, new Vector3(0, i * .07f, 0), i * 3 - 4))).ToArray();
        stack.focus = Spot("Focus", stack.transform, 0, .35f, 0);
        stack.focusRadius = .3f;
        var wall = stack.gameObject.AddComponent<BoxCollider>();
        wall.center = Vector3.up * .22f;
        wall.size = new Vector3(.44f, .44f, .3f);

        var counter = At("Fish Counter", inside, new Vector3(1.38f, 0, .95f), 0);
        var till = counter.gameObject.AddComponent<ShopTill>();
        till.glowing = Meshes(Fixture(MapModels + "ShopCounter", counter, Vector3.zero));
        till.focus = Spot("Focus", counter, .1f, 1, .1f);
        till.focusRadius = .6f;
        till.reach = 2.6f;
        till.whereTo = "Take it home in the boat, to the racks in the store room";
        till.box = AssetDatabase.LoadAssetAtPath<SupplyBox>("Assets/Prefabs/Food/Delivery Box.prefab");
        till.keg = AssetDatabase.LoadAssetAtPath<SupplyBox>("Assets/Prefabs/Food/Supply Keg.prefab");
        till.basketPlace = Spot("Basket Place", counter, .12f, .95f, 0);
        till.boxPlace = Spot("Box Place", counter, -.43f, .95f, 0);
        till.kegPlaces = new Transform[0];
        var register = At("Shop Register", counter, new Vector3(.76f, .95f, 0), 180).gameObject.AddComponent<CashRegister>();
        register.shop = true;
        register.focusRadius = .01f;
        var machine = Furniture("Kitchen/CashRegister", register.transform, Vector3.zero);
        machine.transform.localRotation = Quaternion.identity;
        register.drawer = machine.transform.Find("Drawer_Deco");
        register.displays = new[] { (-.0715f, 180f), (-.1285f, 0f) }.Select(side =>
        {
            var face = Paper("Display", register.transform, 0, .325f, side.Item1, 222, 60);
            face.localRotation = Quaternion.Euler(0, side.Item2, 0);
            return Write("Money", face, "", 40, new Color(.55f, 1, .62f), 0, 0, 216, 56);
        }).ToArray();
        till.register = register;

        // the fisherman himself; he doesn't come to eat, so nothing of a customer stays on him
        var keeper = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Guests/Guest_Fisher.prefab"), inside);
        PrefabUtility.UnpackPrefabInstance(keeper, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        keeper.name = "Fishmonger";
        keeper.transform.localPosition = new Vector3(1.3f, 0, .1f);
        keeper.transform.localRotation = Quaternion.identity;
        var customer = keeper.GetComponent<CustomerController>();
        if (customer.bubble) UnityEngine.Object.DestroyImmediate(customer.bubble.gameObject);
        UnityEngine.Object.DestroyImmediate(customer);
        var talks = keeper.AddComponent<Shopkeeper>();
        talks.above = keeper.GetComponent<Guest>().crown + .1f;
        talks.hellos = new[] { "Ahoy! Caught this morning!", "Welcome to the little island!", "Baskets are on the left, fish is on ice!", "Calm sea today, isn't it?" };
        talks.thanks = new[] { "Keep it cool on the way home!", "Fair winds, chef!", "Your guests will love it!", "See you tomorrow, same jetty!" };
        till.keeper = talks;

        Lantern(inside, new Vector3(0, 2.2f, .3f), 4, 7);
    }

    // ------------------------------------------------------------------ rods and bait, at the end of the stones on the right
    static void BuildTackleShop(Transform land)
    {
        var shop = At("Tackle Shop", land, new Vector3(10.06f, 0, -.55f), -35);
        Solid(MapModels + "TackleShop", shop, Vector3.zero);
        var inside = Spot("Inside", shop, 0, .06f, 0);
        var small = Child("Goods", inside);
        var near = shop.gameObject.AddComponent<NearOnly>();
        near.things = new[] { small.gameObject };
        near.near = 34;
        var gear = shop.gameObject.AddComponent<FishingGear>();

        // the signs hang on something, so they stay when the rod is gone
        Text Price(Vector3 at, float w, float h, string name, float price, int size)
        {
            var p = Paper("Price", inside, at.x, at.y, at.z, w, h);
            p.localRotation = Quaternion.Euler(0, 180, 0);
            p.SetParent(small, true);
            Draw("Board", p, Wood("plank", 26), 0, 0, w, h);
            Write("Name", p, name, size, Cream, 0, h * .21f, w - 24, h * .42f);
            return Write("Money", p, Euros(price), size + 12, new Color(1, .84f, .35f), 0, -h * .2f, w - 24, h * .46f);
        }
        TackleItem Item(string id, string title, bool rod, float price, Vector3 at, GameObject[] models, float high, float round)
        {
            var t = models[0].transform.parent;
            t.name = title;
            var item = t.gameObject.AddComponent<TackleItem>();
            item.id = id;
            item.title = title;
            item.rod = rod;
            item.price = price;
            item.gear = gear;
            item.model = rod ? models[0] : null;
            item.glowing = Meshes(models);
            item.focus = Spot("Focus", t, 0, high, 0);
            item.focusRadius = round;
            item.reach = 2.9f;
            item.money = rod ? Price(at + new Vector3(-.4f, 1.2f, -.05f), 560, 210, title.ToUpperInvariant(), price, 54) : Price(new Vector3(at.x, .7f, .95f), 500, 200, $"{title.ToUpperInvariant()} x10", price, 50);
            return item;
        }
        TackleItem Rod(string id, string title, string model, float price, float x)
        {
            var at = new Vector3(x, .1f, -1.72f);
            return Item(id, title, true, price, at, new[] { Model(MapModels + model, At(title, inside, at, 0), Vector3.zero) }, 1.15f, .34f);
        }
        TackleItem Bait(string id, string title, string model, float price, float x)
        {
            var at = new Vector3(x, .95f, .6f);
            var t = At(title, inside, at, 0);
            return Item(id, title, false, price, at, new[] { (-.1f, -.13f, 12f), (.11f, -.12f, -9f), (0f, .1f, 3f) }.Select(p => Model(MapModels + model, t, new Vector3(p.Item1, 0, p.Item2), p.Item3)).ToArray(), .03f, .2f);
        }
        Solid(MapModels + "TackleCounter", inside, new Vector3(1.5f, 0, .6f));
        gear.goods = new[]
        {
            Rod("rod-bamboo", "Bamboo Rod", "RodBamboo", 80, .35f),
            Rod("rod-sea", "Sea Rod", "RodSea", 300, -.6f),
            Rod("rod-captain", "Captain's Rod", "RodCaptain", 900, -1.55f),
            Bait("bait-worms", "Worms", "BaitWorms", 5, 2.1f),
            Bait("bait-shrimp", "Shrimp", "BaitShrimp", 15, 1.5f),
            Bait("bait-lures", "Lures", "BaitLures", 40, .9f),
        };

        var keeper = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Guests/Guest_Grandpa.prefab"), inside);
        PrefabUtility.UnpackPrefabInstance(keeper, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        keeper.name = "Tackle Seller";
        keeper.transform.localPosition = new Vector3(1.5f, 0, -.3f);
        keeper.transform.localRotation = Quaternion.identity;
        var customer = keeper.GetComponent<CustomerController>();
        if (customer.bubble) UnityEngine.Object.DestroyImmediate(customer.bubble.gameObject);
        UnityEngine.Object.DestroyImmediate(customer);
        var talks = keeper.AddComponent<Shopkeeper>();
        talks.above = keeper.GetComponent<Guest>().crown + .1f;
        talks.hellos = new[] { "Looking for a rod? You found me!", "Fresh worms, still wiggling!", "Every big fish starts with good bait!", "I once caught one THIS big!" };
        talks.thanks = new[] { "Tight lines, my friend!", "The fish won't know what hit them!", "Good choice, I use it myself!", "Bring me a photo of the big one!" };
        gear.keeper = talks;

        Lantern(inside, new Vector3(0, 2.2f, .3f), 4, 7);
    }

    // ------------------------------------------------------------------ the boat
    static MotorBoat BuildBoat(Transform root, Jetty home)
    {
        var t = At("Boat", root, new Vector3(home.Mooring.x, SeaSurface.Level, home.Mooring.y), home.MooringYaw);
        var boat = t.gameObject.AddComponent<MotorBoat>();
        boat.visual = Child("Visual", t);
        var glowing = Meshes(Model(MapModels + "Boat", boat.visual)).ToList();
        boat.wheel = Spot("Wheel", boat.visual, 0, 1.0f, -.46f);
        glowing.AddRange(Meshes(Model(MapModels + "BoatWheel", boat.wheel)));
        boat.engine = Spot("Engine", boat.visual, 0, .5f, -2.1f);
        glowing.AddRange(Meshes(Model(MapModels + "BoatMotor", boat.engine)));
        boat.glowing = glowing.ToArray();
        boat.leftGrip = Child("Left Grip", boat.visual);
        boat.rightGrip = Child("Right Grip", boat.visual);
        boat.focus = Spot("Focus", boat.visual, 0, .8f, -.5f);
        boat.focusRadius = .75f;
        boat.reach = 4.2f;
        boat.sound = Clip("engine");

        var cargo = Child("Cargo", boat.visual).gameObject.AddComponent<BoatCargo>();
        cargo.boat = boat;
        cargo.focus = Spot("Focus", cargo.transform, 0, .4f, .6f);
        cargo.focusRadius = .5f;
        cargo.reach = 4.2f;
        cargo.priority = 1.5f;
        cargo.places = new[] { (-.27f, .27f), (.27f, .27f), (-.27f, .69f), (.27f, .69f) }.Select(p => Spot("Place", cargo.transform, p.Item1, .15f, p.Item2)).ToArray();
        boat.cargo = cargo;

        // foam behind it: flat round flakes that melt away
        var wake = Spot("Wake", boat.visual, 0, .02f, -2.3f);
        var ps = boat.wake = wake.gameObject.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = new ParticleSystem.MinMaxCurve(.2f, .9f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
        main.startSize3D = true;
        main.startSizeX = new ParticleSystem.MinMaxCurve(.07f, .24f);
        main.startSizeY = .008f;
        main.startSizeZ = new ParticleSystem.MinMaxCurve(.07f, .24f);
        main.startRotation3D = true;
        main.startRotationX = main.startRotationZ = 0;
        main.startRotationY = new ParticleSystem.MinMaxCurve(0, Mathf.PI);
        main.maxParticles = 400;
        var emission = ps.emission;
        emission.rateOverTime = 0;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(1.3f, .02f, .3f);
        shape.rotation = new Vector3(0, 180, 0);
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .4f), new Keyframe(.25f, 1), new Keyframe(1, 0)));
        var r = wake.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.alignment = ParticleSystemRenderSpace.World;
        r.mesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        r.sharedMaterial = Paint("Wake", new Color(.95f, .99f, .98f));
        r.shadowCastingMode = ShadowCastingMode.Off;

        // the board on the jetty, until it is sold
        var sign = Spot("For Sale", home.transform, .78f, Jetty.Top, 4.6f);
        var post = Cylinder("Post", sign);
        post.localPosition = new Vector3(0, .6f, .03f);
        post.localScale = new Vector3(.05f, .6f, .05f);
        post.GetComponent<MeshRenderer>().sharedMaterial = Paint("ShopPole", new Color(.35f, .22f, .13f));
        var board = Paper("Board", sign, 0, 1.22f, 0, 800, 300);
        Draw("Plank", board, Wood("plank", 26), 0, 0, 800, 300);
        Write("Words", board, "BOAT FOR SALE", 78, Cream, 0, 62, 760, 110);
        Write("Money", board, Euros(boat.price), 110, new Color(1, .84f, .35f), 0, -52, 760, 140);
        boat.sign = sign.gameObject;
        return boat;
    }
}
