using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// Everything for fishing: the six kinds of fish and the one that is bought, the rods and the box in the boat, the hot zones, the fish grill of the kitchen, the fridge of the store room and the windows.
/// The models come from Tools/make_catch.py. The boat and the zones are in Resources/Fish Island, which FishIslandBuilder makes.
/// What is already in Assets/Data stays as it is, so prices and shares can be changed there by hand.
public static partial class PlayerSceneBuilder
{
    [MenuItem("Tools/Beach Restaurant/Rebuild fish grill and fishing windows")]
    public static void FishingFromMenu()
    {
        if (!EditorUtility.DisplayDialog("Rebuild", "This replaces the prefabs Resources/Fish Grill and Fishing UI. Manual changes to them are lost.", "Rebuild", "Cancel")) return;
        BuildFishGrill();
        BuildFishingUi();
    }

    /// All of it, with the island and the map.
    public static void RunFishing()
    {
        try { BuildFishIsland(); BuildFishGrill(); BuildFishingUi(); BuildMap(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    // ------------------------------------------------------------------ the fish
    static FishSpecies[] FishKinds()
    {
        FishSpecies Kind(string name, string model, float length, string bait, int share, int hot, float strength, float fight, float price, bool eaten, string served = null, string dishName = null)
        {
            var s = Data_<FishSpecies>("Fish " + name, f =>
            {
                f.displayName = name;
                f.length = length;
                f.bait = bait;
                (f.share, f.hotShare, f.strength, f.fight) = (share, hot, strength, fight);
                if (!eaten) f.price = price;
            });
            s.icon = Icon("fish_" + model.ToLowerInvariant());
            s.model = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Kitchen/Fish" + model + ".fbx");
            if (eaten)
            {
                served ??= model;
                dishName ??= name;
                var plate = Data_<Ingredient>("Grilled " + name, i => { i.displayName = "Grilled " + name; i.height = .05f; i.price = 0; i.importance = 40; i.whenMissing = "Where is my fish?"; });
                plate.icon = s.icon;
                plate.model = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Kitchen/Served" + served + ".fbx");
                s.dish = Data_<Product>(dishName, p => { p.displayName = dishName; p.kind = Product.Kind.Food; p.fish = true; p.price = price; });
                s.dish.icon = served == model ? s.icon : Icon("fish_" + served.ToLowerInvariant());
                s.recipe = Data_<Recipe>(dishName + " Recipe", r => r.steps = new[] { plate });
                s.recipe.result = s.dish;
                s.supply = Data_<Supply>("Supply " + name, u => { u.displayName = name; u.perPack = 1; u.price = 0; u.ingredients = new[] { plate }; });
                s.supply.ingredients = new[] { plate };
                if (served == model)
                {
                    s.supply.icon = s.icon;
                    s.supply.pack = s.model;
                }
                s.dish.prefab = FishDish(dishName, s.dish, s.recipe);
                foreach (var o in new UnityEngine.Object[] { plate, s.dish, s.recipe, s.supply }) EditorUtility.SetDirty(o);
            }
            EditorUtility.SetDirty(s);
            return s;
        }
        var heat = Data_<CookingProfile>("Fish Cooking", c => (c.cookedAt, c.overcookedAt, c.burntAt) = (10, 19, 28));       // for each side
        var all = new[]
        {
            Kind("Common Fish", "Common", .32f, "bait-worms", 70, 50, .8f, 2.6f, 10, true),
            Kind("Rare Fish", "Rare", .42f, "bait-worms", 30, 50, 1, 3.4f, 20, true),
            Kind("Big Fish", "Big", .8f, "bait-shrimp", 75, 55, 1.25f, 5, 30, true),
            Kind("Sunset Jewelfish", "Jewel", .36f, "bait-shrimp", 25, 45, 1.2f, 5, 40, false),
            Kind("Midnight Marlin", "Marlin", 1, "bait-lures", 75, 55, 1.6f, 7, 70, false),
            Kind("Golden Emperor", "Emperor", .62f, "bait-lures", 25, 45, 1.9f, 8.5f, 120, false),
            // bought in the Fish Shop, ten in a pack; nothing bites for it
            Kind("Fresh Fish", "Common", .32f, "", 0, 0, 1, 3, 8, true, "Fillet", "Fish of the Day"),
        };
        foreach (var k in all)
            if (k.recipe)
            {
                k.recipe.steps[0].cooking = heat;
                EditorUtility.SetDirty(k.recipe.steps[0]);
            }
        AssetDatabase.SaveAssets();
        return all;
    }

    /// The plate of the burger with a fish on it.
    static Carryable FishDish(string name, Product product, Recipe recipe)
    {
        string path = $"Assets/Prefabs/Food/{name}.prefab";
        var dish = PrefabUtility.LoadPrefabContents("Assets/Prefabs/Food/Classic Burger.prefab");
        try
        {
            dish.name = name;
            dish.GetComponent<Carryable>().displayName = name;
            dish.GetComponent<Servable>().product = product;
            dish.GetComponent<Dish>().recipe = recipe;
            return PrefabUtility.SaveAsPrefabAsset(dish, path).GetComponent<Carryable>();
        }
        finally { PrefabUtility.UnloadPrefabContents(dish); }
    }

    // ------------------------------------------------------------------ the boat, the sea and the fishmonger
    static void AddFishing(Transform root, MotorBoat boat)
    {
        var kinds = FishKinds();
        root.GetComponentInChildren<FishingGear>().species = kinds.Where(k => k.bait != "").ToArray();

        var f = boat.gameObject.AddComponent<Fishing>();
        boat.fishing = f;
        f.boat = boat;
        // in holders on the right, leaning back over the stern
        f.rods = new[] { "RodBamboo", "RodSea", "RodCaptain" }.Select((m, i) =>
        {
            var rod = Model(MapModels + m, boat.visual, new Vector3(.74f, .2f, -1.28f - i * .2f)).transform;
            rod.name = m;
            rod.localRotation = Quaternion.Euler(-16 - i * 3, 0, -9);
            rod.gameObject.SetActive(false);
            return rod;
        }).ToArray();
        f.bobber = Model(MapModels + "FishingFloat", boat.transform).transform;
        f.bobber.name = "Float";
        var line = Child("Line", boat.transform).gameObject.AddComponent<LineRenderer>();
        line.sharedMaterial = Paint("FishingLine", new Color(.96f, .97f, .95f), "Unlit");
        line.widthMultiplier = .007f;
        line.useWorldSpace = true;
        line.shadowCastingMode = ShadowCastingMode.Off;
        f.line = line;
        var box = Model("Kitchen/CatchBox", boat.visual, new Vector3(0, .15f, 1.24f)).transform;
        f.boxPlaces = Enumerable.Range(0, 6).Select(i =>
        {
            var p = Spot("Fish", box, (i % 2 - .5f) * .03f, .235f + i / 3 * .045f, (i % 3 - 1) * .095f);
            p.localRotation = Quaternion.Euler(0, i * 180 + (i * 7 % 5 - 2) * 6, 0);
            return p;
        }).ToArray();

        var zones = root.gameObject.AddComponent<HotZones>();
        zones.buoy = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Kitchen/HotBuoy.fbx");
        zones.jumper = kinds[1].model;
        var spray = zones.spray = Child("Spray", root).gameObject.AddComponent<ParticleSystem>();
        var main = spray.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1;
        main.maxParticles = 300;
        var emission = spray.emission;
        emission.enabled = false;
        var drops = spray.GetComponent<ParticleSystemRenderer>();
        drops.renderMode = ParticleSystemRenderMode.Mesh;
        drops.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        drops.sharedMaterial = Paint("Wake", new Color(.95f, .99f, .98f));
        drops.shadowCastingMode = ShadowCastingMode.Off;

        var monger = root.GetComponentsInChildren<Shopkeeper>().First(k => k.name == "Fishmonger");
        var buyer = monger.gameObject.AddComponent<FishBuyer>();
        buyer.keeper = monger;
        buyer.focus = Spot("Focus", monger.transform, 0, 1.35f, 0);
        buyer.focusRadius = .24f;
        buyer.reach = 3.2f;
        buyer.priority = 1.5f;
    }

    // ------------------------------------------------------------------ the kitchen
    static void BuildFishGrill()
    {
        AssetDatabase.Refresh();
        var root = new GameObject("Fish Grill");
        try
        {
            // where the table with the spices stood, between the fryer and the second grill
            root.transform.position = new Vector3(7.78f, .06f, 8.9f);
            var grill = root.AddComponent<FishGrill>();
            grill.species = FishKinds().Where(k => !k.Exotic).ToArray();
            grill.glowing = Meshes(Model("Kitchen/FishGrill", root.transform, Vector3.zero, 180));
            grill.sizzle = Clip("sizzle");
            grill.prompt = "Grill Fish";
            grill.hint = "Drag a fish from the ice onto the bars. Click it to turn it when it is green, then drag it onto the plate. Burnt ones go into the bin behind.";
            grill.ghost = Glow("DropPreview", new Color(.55f, 1, .6f, .8f), .35f);
            grill.focus = Spot("Focus", root.transform, 0, .98f, -.05f);
            grill.focusRadius = .72f;
            grill.reach = 2.2f;
            grill.viewPoint = Eye(root.transform, new Vector3(0, 2.05f, -.9f), new Vector3(0, .93f, .02f));
            grill.fieldOfView = 50;
            grill.worktop = Spot("Worktop", root.transform, 0, .982f, 0);
            grill.worktopSize = new Vector2(1.86f, .7f);
            grill.fire = Spot("Fire", root.transform, 0, .982f, 0);
            grill.spots = new[] { -.19f, 0, .19f }.Select(z => Spot("Grill Spot", root.transform, 0, .982f, z)).ToArray();
            grill.plate = Spot("Plate", root.transform, .62f, .965f, -.13f);
            grill.waste = Spot("Bin", root.transform, .62f, .97f, .2f);
            grill.ice = grill.species.Select((k, i) =>
            {
                var p = Spot("Ice " + k.displayName, root.transform, -.7f, .995f, .215f - i * .143f);
                p.localRotation = Quaternion.Euler(0, (i % 2 * 2 - 1) * 4, 0);
                return p;
            }).ToArray();
            grill.labels = grill.species.Select((k, i) =>
            {
                var paper = Paper("Label", root.transform, -.415f, 1.0f, .2f - i * .143f, 165, 76);
                paper.localRotation = Quaternion.Euler(58, 0, 0);
                Draw("Board", paper, null, 0, 0, 165, 76).color = grill.plain;
                return Write("Words", paper, k.displayName, 25, Ink, 0, 0, 163, 74);
            }).ToArray();
            var raw = Item("Raw Fish", .085f, .06f, .4f);
            raw.disposable = true;
            raw.gameObject.AddComponent<GrillFish>().profile = AssetDatabase.LoadAssetAtPath<CookingProfile>(Data + "Fish Cooking.asset");
            grill.rawFish = Store(raw);
            grill.steam = Steam(root.transform);
            var body = root.AddComponent<BoxCollider>();
            body.center = new Vector3(0, .46f, 0);
            body.size = new Vector3(1.9f, .92f, .74f);
            var block = root.AddComponent<NavMeshObstacle>();
            block.shape = NavMeshObstacleShape.Box;
            block.center = body.center;
            block.size = body.size;
            block.carving = true;
            var light = Spot("Embers", root.transform, 0, 1.5f, -.3f).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1, .5f, .2f);
            light.range = 1.9f;
            light.intensity = .1f;
            grill.glow = light;
            var sign = Paper("Sign", root.transform, 0, 1.2f, .335f, 620, 130);
            Draw("Plank", sign, Wood("plank", 26), 0, 0, 620, 130);
            Write("Words", sign, "FRESH CATCH", 66, Cream, 0, 5, 590, 100);
            BuildFishFridge(root.transform, grill.species);
            PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/Fish Grill.prefab");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    /// In the empty corner of the store room, between the racks.
    static void BuildFishFridge(Transform root, FishSpecies[] kinds)
    {
        var t = Child("Fish Fridge", root);
        t.SetPositionAndRotation(new Vector3(18.67f, .06f, 7.6f), Quaternion.Euler(0, -90, 0));
        var rack = t.gameObject.AddComponent<SupplyRack>();
        var fridge = t.gameObject.AddComponent<FishFridge>();
        rack.glowing = Meshes(Model("Kitchen/FishFridge", t));
        rack.focus = Spot("Focus", t, 0, 1.05f, .1f);
        rack.focusRadius = .7f;
        rack.reach = 2.8f;
        var body = t.gameObject.AddComponent<BoxCollider>();
        body.center = new Vector3(0, 1.04f, 0);
        body.size = new Vector3(1.5f, 2.08f, .7f);
        var block = t.gameObject.AddComponent<NavMeshObstacle>();
        block.shape = NavMeshObstacleShape.Box;
        block.center = body.center;
        block.size = body.size;
        block.carving = true;

        float[] boards = { 1.31f, .94f, .57f, .2f };       // SHELVES in make_catch.py
        fridge.labels = new Text[boards.Length];
        rack.places = kinds.Select((k, row) =>
        {
            var label = Paper("Label", t, .36f, boards[row] - .02f, .298f, 620, 62);
            label.localRotation = Quaternion.Euler(0, 180, 0);
            Draw("Board", label, Wood("plank", 26), 0, 0, 620, 62).pixelsPerUnitMultiplier = 2.5f;
            fridge.labels[row] = Write("Words", label, k.supply.displayName, 40, Cream, 0, 2, 600, 56);
            bool packs = k.bait == "";
            return new SupplyRack.Place
            {
                supply = k.supply,
                packs = Enumerable.Range(0, packs ? 5 : 8).Select(i =>
                {
                    // whole fish with the head to the front, packs side by side
                    var f = (packs ? Model(AssetPathOf(k.supply.pack), t) : Model("Kitchen/" + k.model.name, t)).transform;
                    f.localPosition = packs ? new Vector3(-.54f + i * .27f, boards[row] + .012f, 0) : new Vector3(-.6f + i * .171f, boards[row] + .045f, -.01f);
                    f.localRotation = packs ? Quaternion.Euler(0, (i * 37 % 7 - 3) * 2, 0) : Quaternion.Euler(0, 90 + (i * 5 % 4 - 1.5f) * 7, 0) * Quaternion.Euler(62, 0, 0);
                    if (!packs) f.localScale *= Mathf.Min(1, .5f / k.length);
                    return f;
                }).ToArray(),
            };
        }).ToArray();

        fridge.doors = new[] { 1, -1 }.Select(side =>
        {
            var hinge = Spot("Door", t, side * .745f, .165f, .345f);
            var door = Child("Mirror", hinge);
            door.localScale = new Vector3(side, 1, 1);
            Model("Kitchen/FishFridgeDoor", door);
            var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(glass.GetComponent<Collider>());
            glass.name = "Glass";
            glass.transform.SetParent(door, false);
            glass.transform.localPosition = new Vector3(-.37f, .78f, 0);
            glass.transform.localScale = new Vector3(.65f, 1.47f, .008f);
            glass.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Materials + "WindowGlass.mat");
            glass.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return hinge;
        }).ToArray();

        var sign = Paper("Sign", t, 0, 1.9f, .358f, 620, 150);
        sign.localRotation = Quaternion.Euler(0, 180, 0);
        Write("Words", sign, "FRESH FISH", 100, Cream, 0, 0, 620, 150);
        var light = Spot("Cold Light", t, 0, 1.5f, .25f).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(.8f, .95f, 1);
        light.range = 1.8f;
        light.intensity = .8f;
    }

    /// As Model() wants it: under Models, without the ending.
    static string AssetPathOf(GameObject model) => Path.ChangeExtension(AssetDatabase.GetAssetPath(model).Substring(Models.Length), null);

    // ------------------------------------------------------------------ the windows
    static void BuildFishingUi()
    {
        var kinds = FishKinds();
        var root = Screen_("Fishing UI", null, 12).transform;
        try
        {
            var ui = root.gameObject.AddComponent<FishingPanel>();

            ui.baits = Window("Baits", root, new Vector2(0, -70), 0, -20, 1000, 620);
            Sheet(ui.baits.transform, "CHOOSE YOUR BAIT", 38, 1000, 620, 480);
            ui.zone = Write("Zone", ui.baits.transform, "", 27, Ink, 0, 222, 860, 40);
            ui.cards = new[] { ("bait-worms", "Worms"), ("bait-shrimp", "Shrimp"), ("bait-lures", "Lures") }.Select((b, i) =>
            {
                var button = Press(b.Item2, ui.baits.transform, "card", "", 10, Ink, (i - 1) * 300, 6, 280, 380);
                UnityEngine.Object.DestroyImmediate(button.transform.Find("Label").gameObject);
                var t = button.transform;
                Write("Name", t, b.Item2, 34, Ink, 0, 150, 250, 50);
                var card = new FishingPanel.Card { bait = b.Item1, button = button, look = button.gameObject.AddComponent<CanvasGroup>() };
                card.left = Write("Left", t, "", 23, Faint, 0, 112, 250, 34);
                card.chances = kinds.Where(k => k.bait == b.Item1).Select((k, n) =>
                {
                    float y = 46 - n * 112;
                    Draw("Fish", t, k.icon, -62, y, 112, 84).preserveAspect = true;
                    Write("Kind", t, k.displayName, 19, Ink, 0, y - 48, 250, 28);
                    return Write("Chance", t, "", 36, Ink, 66, y + 2, 120, 50);
                }).ToArray();
                var key = Draw("Key", t, Wood("key", 18), 0, -186, 46, 42);
                Write("Letter", key.transform, (i + 1).ToString(), 22, Ink, 0, 2, 44, 40);
                return card;
            }).ToArray();
            Write("Help", ui.baits.transform, "Click one, or press 1, 2 or 3      F  Stop fishing", 22, Faint, 0, -240, 860, 34);

            ui.fight = Window("Fight", root, new Vector2(0, -40), 0, 210, 640, 190, new Vector2(.5f, 0));
            var f = ui.fight.transform;
            Draw("Board", f, Wood("panel"), 0, 0, 640, 190);
            ui.advice = Write("Advice", f, "REEL IN", 32, Ink, 0, 50, 560, 44);
            RectTransform Gauge(string name, float y, Color color)
            {
                Write(name, f, name, 22, Ink, -232, y, 110, 34, TextAnchor.MiddleLeft);
                Draw("Groove", f, Wood("groove", 15), 56, y, 432, 34);
                var fill = Draw("Fill", f, Wood("bar", 8), 0, y, 14, 20);
                fill.color = color;
                fill.pixelsPerUnitMultiplier = 1.8f;
                fill.rectTransform.pivot = new Vector2(0, .5f);
                fill.rectTransform.anchoredPosition = new Vector2(56 - 208, y);
                return fill.rectTransform;
            }
            ui.barWidth = 416;
            ui.progress = Gauge("Fish", 4, new Color(.3f, .68f, .86f));
            ui.tension = Gauge("Line", -42, new Color(.45f, .78f, .3f));
            ui.tensionColor = ui.tension.GetComponent<Image>();

            ui.caught = Window("Caught", root, new Vector2(0, -60), 0, 215, 720, 190, new Vector2(.5f, 0));
            var c = ui.caught.transform;
            Draw("Board", c, Wood("panel"), 0, 0, 720, 190);
            ui.picture = Draw("Picture", c, kinds[0].icon, -240, 0, 180, 140);
            ui.picture.preserveAspect = true;
            ui.title = Write("Name", c, "", 40, Ink, 90, 32, 460, 56);
            ui.worth = Write("Worth", c, "", 22, Ink, 90, -30, 450, 64);

            foreach (var p in new[] { ui.baits, ui.fight, ui.caught }) p.gameObject.SetActive(false);
            PrefabUtility.SaveAsPrefabAsset(root.gameObject, "Assets/Resources/Fishing UI.prefab");
        }
        finally { UnityEngine.Object.DestroyImmediate(root.gameObject); }
    }
}
