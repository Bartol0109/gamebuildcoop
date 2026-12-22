using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Puts the restaurant together from the floor plan. Positions are pixels of the 1920 x 1080 drawing.
public static partial class PlayerSceneBuilder
{
    const string MapModels = "Restaurant/";
    const string RestaurantPath = "Assets/Scenes/Restaurant.unity";
    const float PlanScale = .0225f;      // metres per pixel; the same number is in Tools/make_map.py
    const float Inside = .06f, Garden = .03f;

    static Vector3 Plan(float x, float y, float height = 0) => new Vector3((x - 960) * PlanScale, height, (540 - y) * PlanScale);

    [MenuItem("Tools/Beach Restaurant/Rebuild restaurant map")]
    static void RestaurantFromMenu()
    {
        if (EditorUtility.DisplayDialog("Rebuild map", "This replaces the Restaurant scene. Manual changes to it are lost.", "Rebuild", "Cancel")
            && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildRestaurant();
    }

    public static void RunRestaurant()
    {
        try { BuildRestaurant(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static GameObject Put(string model, Transform parent, float x, float y, float height = 0, float yaw = 0) =>
        Solid(model, parent, Plan(x, y, height), yaw);

    static void BuildRestaurant()
    {
        WornModels();
        BuildPlayer();
        var menu = BuildMenu();
        BuildGoods(menu);
        people = BuildGuests();
        BuildMainMenu(menu);
        colliderFolder = Models + "Colliders/Restaurant";
        pieces.Clear();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var urp = (UniversalRenderPipelineAsset)GraphicsSettings.defaultRenderPipeline;
        urp.maxAdditionalLightsCount = 8;
        EditorUtility.SetDirty(urp);
        Daylight();

        var map = new GameObject("Map").transform;
        foreach (var part in new[] { "Land", "Building", "Terrace", "Roof" }) Solid(MapModels + part, map, Vector3.zero);
        foreach (var part in new[] { "Grass", "Sea" })       // nothing to bump into
        {
            var go = Model(MapModels + part, map);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) { r.gameObject.isStatic = true; r.shadowCastingMode = ShadowCastingMode.Off; }
        }
        foreach (float x in new[] { 960f, 1180, 1400, 1620 })       // the holes are in make_map.py, WINDOWS
        {
            var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);      // keeps its collider: nothing flies out
            glass.name = "Kitchen Window";
            glass.transform.SetParent(map, false);
            glass.transform.localPosition = Plan(x, 120 - (x - 843) * 2 / 967, 1.9f);
            glass.transform.localScale = new Vector3(1.34f, .85f, .02f);
            glass.isStatic = true;
            glass.GetComponent<MeshRenderer>().sharedMaterial = Glass("WindowGlass", new Color(.82f, .95f, 1, .1f));
            glass.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }
        // the thin pleats of the curtains let slits of sun through otherwise
        foreach (var r in map.GetComponentsInChildren<MeshRenderer>())
            if (r.name == "Terrace_Deco") r.shadowCastingMode = ShadowCastingMode.TwoSided;

        // ---- 17 tables, exactly where the plan has them
        var tables = new GameObject("Tables").transform;
        float[,] plan =
        {
            { 580, 424 }, { 742, 424 }, { 580, 585 }, { 742, 585 }, { 573, 846 }, { 742, 846 }, { 573, 998 }, { 742, 998 },
            { 990, 769 }, { 1228, 769 }, { 1454, 768 }, { 990, 908 }, { 1228, 908 }, { 1454, 908 }, { 990, 1028 }, { 1228, 1034 }, { 1454, 1034 },
        };
        for (int i = 0; i < plan.GetLength(0); i++)
        {
            bool garden = i >= 8;
            var t = Child($"{(garden ? "Garden" : "Terrace")} table {i + 1}", tables);
            t.localPosition = Plan(plan[i, 0], plan[i, 1], garden ? Garden : Inside);
            Solid(MapModels + "DiningTable", t, Vector3.zero);
            foreach (int side in new[] { -1, 1 })
                foreach (int end in new[] { -1, 1 })
                    ChairAt(t, side, end);
            NumberTable(t, i + 1);
            if (garden && i % 2 == 0) Solid("Umbrella", t, new Vector3(0, 0, .86f), i * 17);
        }

        // ---- kitchen
        var kitchen = new GameObject("Kitchen").transform;
        const float back = 145, ky = Inside;      // row against the top wall
        Put(MapModels + "Sink", kitchen, 905, back, ky, 180);
        BuildKitchenStations(kitchen, menu, back, ky);      // drinks, cups, burger table, raw meat and grill

        Put(MapModels + "Hood", kitchen, 1183, back + 3, ky, 180);
        Put("AssemblyTable", kitchen, 1310, back, ky, 180);
        Put("Grill", kitchen, 1380, back, ky, 180);
        Put(MapModels + "SteelFridge", kitchen, 1500, back, ky, 180);
        Put(MapModels + "SteelFridge", kitchen, 1562, back, ky, 180);
        BuildStoreRoom(kitchen, back, ky);
        Put(MapModels + "WorkTable", kitchen, 1420, 245, ky);
        Put(MapModels + "WorkTable", kitchen, 1560, 245, ky);
        BuildKitchenService(kitchen, back, ky);             // order board, pass, trash
        BuildOffice(kitchen);
        Put("Counter", kitchen, 1105, 245, ky, 180);
        Put("Counter", kitchen, 1199, 245, ky, 180);

        // ---- bar, and the fridges in the niche beside it
        var bar = new GameObject("Bar").transform;

        Put(MapModels + "Fan", bar, 1112, 505, Inside + 1.03f, -20);
        BuildJuice(bar, menu);
        BuildCoffee(bar, menu);
        BuildBeer(bar, menu);
        BuildDishes(bar, menu);
        BuildBarService(bar);
        BuildStockTags();
        // empties under the overhanging counter
        foreach (var (crate, x, level, yaw) in new[]
        {
            ("CrateRed", 1158f, 0, 1f), ("CrateWood", 1158.5f, 1, -2f), ("CrateTeal", 1178f, 0, -1f),
            ("CrateRed", 1236f, 0, -1f), ("CrateTeal", 1235.5f, 1, 1.5f), ("CrateRed", 1235.8f, 2, -1f), ("CrateWood", 1256f, 0, 2f),
            ("CrateWood", 1318f, 0, -1f), ("CrateRed", 1338f, 0, 1f), ("CrateRed", 1337.5f, 1, -1.5f),
        }) Put("Kitchen/" + crate, bar, x, 520.8f, Inside + level * .25f, yaw);
        Put(MapModels + "BottleFridge", bar, 1450, 367, Inside, 180);
        Put(MapModels + "BottleFridge", bar, 1491, 367, Inside, 180);
        Put(MapModels + "ColaFridge", bar, 1534, 367, Inside, 180);
        Put(MapModels + "Keg", bar, 1576, 362, Inside);

        // ---- the street side, as in the photo
        var front = new GameObject("Entrance").transform;
        Put(MapModels + "MenuBoard", front, 428, 573, 0, -90);
        Put(MapModels + "HappyHour", front, 440.4444f, 626.3556f, Garden, -75);     // placed by hand
        var gumballs = Put(MapModels + "Gumball", front, 436, 806, 0, -90);
        var pane = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pane.name = "Pane";
        pane.transform.SetParent(gumballs.transform, false);
        pane.transform.localPosition = new Vector3(0, 1.15f, .206f);
        pane.transform.localScale = new Vector3(.49f, .55f, .004f);
        pane.isStatic = true;
        pane.GetComponent<MeshRenderer>().sharedMaterial = Glass("GumballGlass", new Color(.8f, .94f, 1, .16f));
        pane.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        Put(MapModels + "Keg", front, 414.4f, 829.5556f, 0);                         // placed by hand
        foreach (var (x, y) in new[] { (446f, 488.0889f), (430f, 886f), (427f, 970f), (423f, 1054f), (419f, 1138f) }) Put(MapModels + "Hedge", front, x, y, 0, 90);
        foreach (var (x, y) in new[] { (874f, 656f), (874f, 785f), (1590f, 655f), (1068f, 535f), (1412f, 535f) }) Put(MapModels + "Planter", front, x, y, Garden);

        // ---- parkings
        var parking = new GameObject("Parking").transform;
        Put(MapModels + "CarBlue", parking, 659.1f, 182.7f, .015f, 178);
        Put(MapModels + "CarWhite", parking, 767.1f, 184.7f, .015f, 184);
        Put(MapModels + "CarRed", parking, 720, -60, .015f, 95);
        Put(MapModels + "CarWhite", parking, 279.1f, 968.4f, 0, 40);
        Put(MapModels + "CarBlue", parking, 110, 1095, 0, 48);

        // ---- beach
        var beach = new GameObject("Beach").transform;
        beach.localPosition = Vector3.down * .03f;     // the sand lies a little lower than the grass
        (float x, float y)[] sets = { (190, 90), (60, 250), (-70, 400), (110, -130), (-240, 520) };
        for (int i = 0; i < sets.Length; i++)
        {
            Put("Umbrella", beach, sets[i].x, sets[i].y, 0, i * 40);
            Put("Lounger", beach, sets[i].x - 45, sets[i].y + 35, 0, -55 + i * 4);
            Put("Lounger", beach, sets[i].x + 40, sets[i].y - 45, 0, -62 + i * 3);
        }
        foreach (var (x, y, yaw) in new[]
        {
            (270f, 180f, 20f), (150f, 440f, 140f), (330f, -90f, 250f), (-60f, 640f, 80f), (-330f, 700f, 10f), (320f, -420f, 60f), (440f, -760f, 200f), (900f, -1040f, 310f), (1420f, -1075f, 30f),
            (1980f, -990f, 120f), (2590f, -680f, 250f), (2985f, -60f, 300f), (2985f, 520f, 40f), (2890f, 1050f, 170f), (2500f, 1600f, 80f), (1900f, 1850f, 20f), (1280f, 1920f, 260f),
            (650f, 1890f, 130f), (120f, 1790f, 330f), (-350f, 1560f, 50f), (-510f, 1180f, 190f),
        }) Put("Palm", beach, x, y, 0, yaw);
        // more parasols round the island, each with two loungers that look at the sea
        foreach (var (x, y, seaward) in new[] { (640f, -960f, -20f), (1180f, -1060f, 0f), (1700f, -1040f, 10f), (2960f, 250f, 90f), (2930f, 800f, 100f), (1560f, 1900f, 175f), (420f, 1860f, 190f), (-480f, 960f, -90f) })
        {
            var t = Child("Parasol", beach);
            t.localPosition = Plan(x, y);
            t.localRotation = Quaternion.Euler(0, seaward, 0);
            Solid("Umbrella", t, Vector3.zero);
            Solid("Lounger", t, new Vector3(-1.1f, 0, .2f));
            Solid("Lounger", t, new Vector3(1.1f, 0, .2f));
        }
        foreach (var (x, y, yaw) in new[] { (-150f, 250f, 40f), (-115f, 225f, 120f), (-420f, 440f, 200f) }) Put("Rock", beach, x, y, -.05f, yaw);
        var crab = Put("Crab", beach, 20, 400, 0, 130); foreach (var t in crab.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false; crab.AddComponent<BeachCrab>();
        var ball = Ball(beach, Plan(130, 260, .02f));

        // ---- greenery and neighbours
        var around = new GameObject("Surroundings").transform;
        void Scatter(string model, params (float x, float y)[] spots)
        {
            for (int i = 0; i < spots.Length; i++) Put(MapModels + model, around, spots[i].x, spots[i].y, 0, i * 137 % 360);
        }
        Scatter("Tree", (1755, 1190), (1745, 800), (1960, 520), (2200, 590), (2200, 1080), (1960, -60), (1490, -50),
                (2560, -20), (60, 1290), (-120, 1200), (2330, 1260), (1560, -700));
        // put where they are by hand in the editor, so nothing moves these
        Put(MapModels + "Tree", around, 53.4f, 939.2f).name = "Tree (kept)";
        Put(MapModels + "Tree", around, 1246.2f, -50.2f, 0, 67).name = "Tree (kept)";
        Put(MapModels + "Tree", around, 992, -50.7f, 0, 204).name = "Tree (kept)";
        Scatter("Cypress", (500, 1235), (1040, -620), (1455, -610), (1525, -580), (2610, 330), (2180, 360), (905, 1530), (1345, 1545), (2060, 640), (1800, 920), (1760, 1490), (2420, -240), (715, -450), (100, 1400));
        Scatter("Bush", (1040, -330), (1460, -360), (1500, -250), (1930, -520), (2000, -180), (1975, 40), (1945, 362), (2150, 365), (2240, 400), (1760, 1010), (1790, 660),
                (900, 1430), (930, 1460), (480, 1480), (430, 1330), (110, 1230), (1740, 1340), (715, -375), (2590, 60), (-60, 1370));
        Scatter("Oleander", (1065, -540), (1440, -480), (1510, -420), (1925, -420), (2200, -60), (1880, 780), (2600, 860), (510, 1300), (890, 1340), (1750, 1260), (410, 1440), (1120, 60 - 20),
                (1400, 40), (1700, 40), (-160, 1080), (2200, 1180));

        // the village: front doors toward the ring road
        foreach (var (model, x, y, yaw) in new[]
        {
            ("HouseC", 900f, -430f, -6f), ("HouseA", 1270f, -420f, 4f), ("HouseD", 1720f, -450f, -3f), ("HouseC", 2140f, -310f, 35f),
            ("HouseE", 2370f, 110f, 88f), ("HouseB", 2430f, 520f, 90f), ("HouseD", 2388f, 930f, 92f), ("HouseC", 2035f, 200f, 90f), ("HouseA", 2025f, 858f, -88f),
            ("HouseC", 270f, 1340f, 190f), ("HouseB", 700f, 1400f, 183f), ("HouseE", 1560f, 1390f, 184f), ("HouseD", 1985f, 1325f, 170f),
        }) Put(MapModels + model, around, x, y, 0, yaw);

        var market = Put(MapModels + "Market", around, 1130, 1392, 0, 178);       // one can go in there

        void Row(string model, float length, float x0, float y0, float x1, float y1)
        {
            Vector3 a = Plan(x0, y0), b = Plan(x1, y1), d = b - a;
            int n = Mathf.Max(1, Mathf.RoundToInt(d.magnitude / length));
            for (int i = 0; i < n; i++) Solid(MapModels + model, around, Vector3.Lerp(a, b, (i + .5f) / n), Mathf.Atan2(-d.z, d.x) * Mathf.Rad2Deg);
        }
        Row("Hedge", 1.95f, 980, -190, 1460, -190);
        Row("GardenWall", 3, 1530, -205, 1930, -205);
        Row("GardenWall", 3, 1080, -690, 1213, -690);
        Row("GardenWall", 3, 1330, -690, 1463, -690);
        Row("GardenWall", 3, 2645, 330, 2645, 463);
        Row("GardenWall", 3, 2645, 577, 2645, 710);
        Row("Hedge", 1.95f, 1860, 400, 1860, 570);
        Row("Hedge", 1.95f, 1790, 1084, 1960, 1084);

        // street lamps: where they stand, and the piece of road they light
        foreach (var (x, y, tx, ty) in new[]
        {
            (640f, -240f, 520f, -250f), (512f, 256f, 400f, 250f), (232f, 838f, 130f, 740f), (-92f, 1062f, -200f, 970f), (760f, -590f, 690f, -670f), (1280f, -735f, 1280f, -850f), (2050f, -595f, 2110f, -710f),
            (2575f, -125f, 2680f, -180f), (2688f, 420f, 2800f, 410f), (2602f, 960f, 2700f, 1020f), (2092f, 1480f, 2140f, 1580f), (1400f, 1600f, 1400f, 1720f), (500f, 1560f, 480f, 1670f), (30f, 1440f, -40f, 1540f),
        }) Put(MapModels + "LampPost", around, x, y, 0, Mathf.Atan2(tx - x, y - ty) * Mathf.Rad2Deg);
        BuildPallets(front);
        GiveRoom(around);
        BuildShop(market.transform);

        // ---- lamps under the roof and in the kitchen
        var lights = new GameObject("Lamps").transform;
        foreach (var (x, y, height, power) in new[]
        {
            (660f, 505f, 2.1f, 2.2f), (660f, 922f, 2.1f, 2.2f), (960f, 470f, 2.1f, 2.4f), (1240f, 580f, 2.1f, 1.8f), (1240f, 430f, 1.9f, 1.8f),
            (1000f, 230f, 1.9f, 3f), (1330f, 230f, 1.9f, 3f), (1690f, 300f, 1.9f, 3f),
        })
        {
            var l = Child("Lamp", lights).gameObject.AddComponent<Light>();
            l.transform.localPosition = Plan(x, y, height);
            l.type = LightType.Point;
            l.color = new Color(1, .86f, .64f);
            l.intensity = power;
            l.range = 9;
            l.shadows = LightShadows.None;
        }

        // ---- what runs the place
        var restaurant = BuildManagers(tables, menu);
        BuildEntrance(front, restaurant);
        BuildGameUi();

        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath));
        player.transform.position = Plan(1185, 605, Inside);
        player.transform.Find("Motor").localRotation = Quaternion.Euler(0, 25, 0);

        restaurant.guests = AddGuests(restaurant.seating.seats);
        BuildDelivery(restaurant);
        BuildWorld(restaurant, lights);

        // ---- invisible edge of the world
        var edge = new GameObject("World edge").transform;
        // the shoreline of Tools/make_map.py; ankle deep is as far as a waiter goes
        Vector2[] shore =
        {
            new(20, -500), new(-60, -150), new(-230, 130), new(-480, 330), new(-640, 480), new(-690, 680), new(-640, 900), new(-660, 1200), new(-590, 1490), new(-330, 1760), new(80, 1930), new(600, 2030),
            new(1150, 2070), new(1750, 2030), new(2320, 1870), new(2760, 1580), new(3030, 1130), new(3130, 620), new(3110, 100), new(2960, -400), new(2650, -780), new(2230, -1040), new(1750, -1170),
            new(1300, -1200), new(930, -1180), new(520, -1080), new(200, -830),
        };
        var deep = new Vector3[shore.Length];
        for (int i = 0; i < shore.Length; i++)
        {
            Vector2 along = (shore[(i + 1) % shore.Length] - shore[(i + shore.Length - 1) % shore.Length]).normalized;
            Vector2 p = shore[i] + new Vector2(-along.y, along.x) * 120;
            deep[i] = Plan(p.x, p.y);
        }
        for (int i = 0; i < deep.Length; i++)
        {
            Vector3 a = deep[i], b = deep[(i + 1) % deep.Length];
            Edge(edge, (a + b) / 2, new Vector3(.5f, 12, (b - a).magnitude + .5f), Quaternion.LookRotation(b - a));
        }
        Surfaces();
        if (!EditorSceneManager.SaveScene(scene, RestaurantPath)) throw new IOException("Could not save " + RestaurantPath);
        AssetDatabase.SaveAssets();
        colliderFolder = Models + "Colliders";
        pieces.Clear();
        Debug.Log($"REPORT restaurant built: {plan.GetLength(0)} tables, {UnityEngine.Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include).Length} mesh colliders, "
                  + $"{UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include).Length} renderers, ball {ball.name}");
    }

    // ------------------------------------------------------------------ surfaces
    /// The models come in plain colours. Here grass, walls and floors get their pictures, and everything that grows or hangs gets the wind.
    static void Surfaces()
    {
        Directory.CreateDirectory(Materials + "Surfaces");
        AssetDatabase.Refresh();
        int painted = 0, moving = 0;
        foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
        {
            var mesh = r.GetComponent<MeshFilter>() ? r.GetComponent<MeshFilter>().sharedMesh : null;
            string path = mesh ? AssetDatabase.GetAssetPath(mesh) : "";
            if (!path.EndsWith(".fbx")) continue;
            string model = Path.GetFileNameWithoutExtension(path);
            var all = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < all.Length; i++)
            {
                if (!all[i]) continue;
                var m = Painted(model, mesh.name, all[i]);
                if (m) painted++;
                else if (m = Windy(model, mesh.name, all[i])) moving++;
                if (!m) continue;
                all[i] = m;
                changed = true;
            }
            if (changed) r.sharedMaterials = all;
        }
        Debug.Log($"REPORT surfaces: {painted} painted, {moving} in the wind");
    }

    static Material Painted(string model, string mesh, Material plain)
    {
        string c = plain.name;
        var (picture, size, smooth) = (model, c) switch
        {
            ("Land", "Grass" or "Lawn") => ("Grass", new Vector2(12, 12), 0f),
            ("Land", "Floor" or "KitchenFloor") => ("Tiles", new Vector2(5.6f, 5.6f), .38f),
            ("Land", "Sand" or "WetSand" or "Asphalt" or "Gravel" or "Paving") => ("Grain", new Vector2(5, 5), 0f),
            ("Building", "Plaster" or "PlasterIn") => ("Plaster", new Vector2(12, 3), 0f),
            ("Roof", "PlasterIn") => ("PlasterPlain", new Vector2(6, 6), 0f),
            ("HouseA" or "HouseB" or "HouseC" or "HouseD" or "Market", "Plaster" or "PlasterIn" or "Rose" or "Lemon") => ("PlasterPlain", new Vector2(6, 6), 0f),
            _ => (null, Vector2.one, 0f),
        };
        if (picture == null) return null;
        var m = Asset($"{Materials}Surfaces/{picture} {c}.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
        // the pictures are a little darker than white: the colour makes up for it
        Color color = plain.GetColor("_BaseColor") * (picture == "Grass" ? 1.1f : 1.08f);
        if (c == "Floor") color = new Color(.87f, .83f, .75f);
        m.SetColor("_BaseColor", new Color(Mathf.Min(1, color.r), Mathf.Min(1, color.g), Mathf.Min(1, color.b)));
        m.SetTexture("_BaseMap", Surface(picture));
        m.SetTextureScale("_BaseMap", new Vector2(1 / size.x, 1 / size.y));
        m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D Surface(string name)
    {
        string path = "Assets/Textures/" + name + ".png";
        if (AssetImporter.GetAtPath(path) is not TextureImporter t) throw new FileNotFoundException(path);
        if (t.anisoLevel != 8 || t.maxTextureSize != 4096 || t.filterMode != FilterMode.Trilinear)
        {
            t.wrapMode = TextureWrapMode.Repeat;
            t.anisoLevel = 8;
            t.maxTextureSize = 4096;
            t.filterMode = FilterMode.Trilinear;
            t.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Windy(string model, string mesh, Material plain)
    {
        string c = plain.name;
        if (model == "Sea") return Sea();
        bool leaves = mesh.EndsWith("_Deco");
        // still at this height, moves most at that height, by so much
        var (from, to, far, speed) = model switch
        {
            "Grass" => (0f, .2f, .06f, 1.25f),
            "Tree" when leaves => (1.6f, 4.8f, .11f, .8f),
            "Cypress" when leaves => (.4f, 5f, .13f, .75f),
            "Bush" or "Oleander" when leaves => (0f, 1.3f, .04f, 1f),
            "Hedge" when leaves => (0f, 1.2f, .022f, 1f),
            "Planter" when leaves && c != "Tile1" => (.44f, .95f, .025f, 1.1f),
            "Palm" => (.6f, 5f, .2f, .8f),
            "Terrace" when leaves && c is "Blue" or "BlueDark" => (2.72f, .1f, .075f, .9f),
            "Terrace" when leaves && c is "Leaf" or "Hedge" or "LeafDark" => (0f, 1.4f, .022f, 1f),
            _ => (0f, 0f, 0f, 0f),
        };
        if (far == 0) return null;
        var m = Asset($"{Materials}Surfaces/Wind {model} {c}.mat", () => new Material(Shader.Find("Restaurant/Sway")));
        m.shader = Shader.Find("Restaurant/Sway");
        m.SetColor("_BaseColor", plain.GetColor("_BaseColor"));
        m.SetFloat("_From", from);
        m.SetFloat("_To", to);
        m.SetFloat("_Strength", far);
        m.SetFloat("_Speed", speed);
        m.SetFloat("_Up", model == "Grass" ? 1 : 0);
        m.SetFloat("_Cull", model == "Grass" ? 0 : 2);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Sea()
    {
        var m = Asset(Materials + "Surfaces/Waves.mat", () => new Material(Shader.Find("Restaurant/Sea")));
        m.shader = Shader.Find("Restaurant/Sea");
        EditorUtility.SetDirty(m);
        return m;
    }

    /// A chair that really slides: its own body, not baked into the scenery.
    static void ChairAt(Transform table, int side, int end)
    {
        var go = Solid(MapModels + "Chair", table, new Vector3(side * .78f, 0, end * .41f), -side * 90 + end * side * 4);
        go.name = $"Chair {(side < 0 ? "west" : "east")} {(end < 0 ? "south" : "north")}";
        foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
        var body = go.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.interpolation = RigidbodyInterpolation.None;
        var seat = go.AddComponent<Seat>();
        seat.table = table;
        seat.side = side;
        seat.end = end;
    }

    /// Plants step aside until they no longer grow into a house, a wall, a car or each other.
    static readonly (float x, float y)[] RingRoad =      // its middle; the last point is the first one again
    {
        (480, 0), (447, 145), (412, 245), (360, 365), (312, 480), (265, 585), (210, 677), (155, 740), (95, 787), (17, 830), (-72, 872), (-190, 975), (-270, 1110), (-285, 1260), (-220, 1400), (-80, 1520), (200, 1620),
        (650, 1700), (1150, 1730), (1650, 1700), (2130, 1580), (2480, 1350), (2700, 1020), (2800, 620), (2790, 200), (2680, -180), (2450, -490), (2110, -710), (1700, -820), (1280, -850), (930, -800), (690, -670), (560, -450), (510, -200), (480, 0),
    };

    static void GiveRoom(Transform around)
    {
        var plants = new List<(Transform t, float crown, Vector3 from)>();
        var boxes = new List<(Vector2 centre, Vector2 right, Vector2 half)>();
        void Roof(float x0, float y0, float x1, float y1)
        {
            Vector3 a = Plan(x0, y1), b = Plan(x1, y0);
            boxes.Add((new Vector2(a.x + b.x, a.z + b.z) / 2, Vector2.right, new Vector2(b.x - a.x, b.z - a.z) / 2));
        }
        Roof(428, 272, 884, 1180);
        Roof(812, 84, 1862, 655);
        Roof(850, 640, 1640, 1165);      // and the garden stays open
        foreach (var root in around.gameObject.scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>())
            {
                if (PrefabUtility.GetNearestPrefabInstanceRoot(t.gameObject) != t.gameObject || t.name is "Land" or "Building" or "Terrace" or "Roof" or "Grass" or "Sea") continue;
                var bounds = new Bounds();
                foreach (var f in t.GetComponentsInChildren<MeshFilter>())
                {
                    Matrix4x4 local = t.worldToLocalMatrix * f.transform.localToWorldMatrix;
                    foreach (var v in f.sharedMesh.vertices)
                    {
                        Vector3 p = local.MultiplyPoint3x4(v);
                        if (bounds.size == Vector3.zero) bounds = new Bounds(p, Vector3.one * .001f); else bounds.Encapsulate(p);
                    }
                }
                if (t.name is "Tree" or "Tree (kept)" or "Cypress" or "Bush" or "Oleander") { plants.Add((t, Mathf.Max(bounds.extents.x, bounds.extents.z) + .04f, t.position)); continue; }
                Vector3 c = t.TransformPoint(bounds.center), r = t.right;
                boxes.Add((new Vector2(c.x, c.z), new Vector2(r.x, r.z).normalized, new Vector2(bounds.extents.x, bounds.extents.z)));
            }
        var road = RingRoad;
        float left = 0;
        for (int round = 0; round < 400; round++)
        {
            left = 0;
            for (int i = 0; i < plants.Count; i++)
            {
                var (t, crown, _) = plants[i];
                if (t.name == "Tree (kept)") continue;
                Vector2 p = new Vector2(t.position.x, t.position.z), push = Vector2.zero;
                foreach (var (centre, right, half) in boxes)
                {
                    Vector2 up = new Vector2(-right.y, right.x), d = p - centre, q = new Vector2(Vector2.Dot(d, right), Vector2.Dot(d, up));
                    Vector2 near = new Vector2(Mathf.Clamp(q.x, -half.x, half.x), Mathf.Clamp(q.y, -half.y, half.y)), gap = q - near;
                    if (gap.sqrMagnitude < .0001f)     // the trunk itself is inside: out by the shortest way
                    {
                        float ox = half.x - Mathf.Abs(q.x), oy = half.y - Mathf.Abs(q.y);
                        gap = ox < oy ? new Vector2(Mathf.Sign(q.x) * (ox + crown), 0) : new Vector2(0, Mathf.Sign(q.y) * (oy + crown));
                    }
                    else if (gap.magnitude < crown) gap = gap.normalized * (crown - gap.magnitude);
                    else continue;
                    push += right * gap.x + up * gap.y;
                }
                for (int j = 0; j < plants.Count; j++)
                {
                    if (j == i) continue;
                    Vector2 d = p - new Vector2(plants[j].t.position.x, plants[j].t.position.z);
                    float over = crown + plants[j].crown - d.magnitude;
                    if (over > 0) push += d.normalized * over * (plants[j].t.name == "Tree (kept)" ? 1 : .5f);
                }
                for (int j = 0; j + 1 < road.Length; j++)
                {
                    Vector3 a3 = Plan(road[j].x, road[j].y), b3 = Plan(road[j + 1].x, road[j + 1].y);
                    Vector2 a = new Vector2(a3.x, a3.z), ab = new Vector2(b3.x, b3.z) - a;
                    Vector2 d = p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    float over = 2.5f + Mathf.Min(crown, .6f) - d.magnitude;
                    if (over > 0) push += d.normalized * over;
                }
                if (push.magnitude < .002f) continue;
                left = Mathf.Max(left, push.magnitude);
                push = Vector2.ClampMagnitude(push, .25f);
                t.position += new Vector3(push.x, 0, push.y);
            }
            if (left == 0) break;
        }
        foreach (var (t, crown, from) in plants)
            if ((t.position - from).magnitude > .3f)
                Debug.Log($"REPORT moved {t.name} ({from.x / PlanScale + 960:F0},{540 - from.z / PlanScale:F0}) -> ({t.position.x / PlanScale + 960:F0},{540 - t.position.z / PlanScale:F0}) crown {crown:F2}");
        Debug.Log($"REPORT plants {plants.Count}, still too close by {left:F3} m");
    }

    static void Edge(Transform parent, Vector3 position, Vector3 size, Quaternion turn = default)
    {
        var t = Child("Edge", parent, 2);      // the Ignore Raycast layer: stops the waiter, invisible to everything else
        t.localPosition = position;
        t.localRotation = turn == default ? Quaternion.identity : turn;
        t.gameObject.AddComponent<BoxCollider>().size = size;
    }

    static GameObject Ball(Transform parent, Vector3 position)
    {
        var ball = Model("BeachBall", parent, position);
        foreach (var t in ball.GetComponentsInChildren<Transform>()) t.gameObject.layer = GameLayers.Carryable;
        var sphere = ball.AddComponent<SphereCollider>();
        sphere.center = Vector3.up * .3f;
        sphere.radius = .3f;
        sphere.sharedMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(Materials + "BeachBall.physicMaterial");
        var rb = ball.AddComponent<Rigidbody>();
        rb.mass = .4f;
        rb.linearDamping = .35f;
        rb.angularDamping = .4f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        return ball;
    }

    static void Daylight()
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.4f;
        sun.color = new Color(1, .93f, .8f);
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .78f;
        sun.transform.rotation = Quaternion.Euler(46, 62, 0);       // afternoon, over the sea, onto the street side
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.58f, .7f, .82f);
        RenderSettings.ambientEquatorColor = new Color(.62f, .6f, .55f);
        RenderSettings.ambientGroundColor = new Color(.55f, .46f, .34f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(.62f, .85f, .94f);
        RenderSettings.fogStartDistance = 35;
        RenderSettings.fogEndDistance = 125;
    }
}
