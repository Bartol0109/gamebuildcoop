using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// Everything that makes the restaurant work: products and recipes, the kitchen stations, the rope, the managers.
public static partial class PlayerSceneBuilder
{
    const string Data = "Assets/Data/", Sounds = "Assets/Audio/";

    class Menu
    {
        public Product burger, juice, coffee, beer, fries;
        public Recipe burgerRecipe, friesRecipe;
        public Ingredient fry;
        public Drink juiceDrink, coffeeDrink, beerDrink;
        public Ingredient[] boxes;      // what stands in the five boxes, left to right
        public Ingredient[] sauces;     // and in the bottles in front of them
        public Ingredient patty;
        public Carryable rawPatty, cup, coffeeCup, mug;
        public Material ghost;
    }

    /// Settings a person may have changed stay as they are; only links that are missing are filled in.
    static T Data_<T>(string name, Action<T> first) where T : ScriptableObject
    {
        Directory.CreateDirectory(Data);
        var a = AssetDatabase.LoadAssetAtPath<T>(Data + name + ".asset");
        if (a) return a;
        a = ScriptableObject.CreateInstance<T>();
        first(a);
        AssetDatabase.CreateAsset(a, Data + name + ".asset");
        return a;
    }

    static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>(Sounds + name + ".wav") ?? throw new FileNotFoundException(Sounds + name);

    static Material Glow(string name, Color color, float fill)
    {
        var m = Asset(Materials + name + ".mat", () => new Material(Shader.Find("Restaurant/Highlight")));
        m.shader = Shader.Find("Restaurant/Highlight");
        m.SetColor("_Color", color);
        m.SetFloat("_Fill", fill);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Glass(string name, Color color)
    {
        var m = Paint(name, color, "Lit", .75f);
        m.SetFloat("_Surface", 1);
        m.SetFloat("_Blend", 0);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", 1);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        m.renderQueue = (int)RenderQueue.Transparent;
        return m;
    }

    // ------------------------------------------------------------------ products
    static Menu BuildMenu()
    {
        foreach (var path in Directory.GetFiles(Models + "Kitchen", "Part*.fbx"))      // these are cut up while playing
            if (AssetImporter.GetAtPath(path.Replace((char)92, (char)47)) is ModelImporter { isReadable: false } importer) { importer.isReadable = true; importer.SaveAndReimport(); }
        var menu = new Menu { ghost = Glow("DropPreview", new Color(.55f, 1, .6f, .8f), .35f) };
        menu.burger = Data_<Product>("Classic Burger", p => { p.displayName = "Classic Burger"; p.kind = Product.Kind.Food; });
        menu.juice = Data_<Product>("Regular Juice", p => { p.displayName = "Regular Juice"; p.kind = Product.Kind.Drink; });
        menu.juiceDrink = Data_<Drink>("Regular Juice Drink", d => d.product = menu.juice);
        if (menu.burger.displayName == "Classic Burger") menu.burger.displayName = "Burger";      // hardly any two are the same now
        menu.coffee = Data_<Product>("Espresso", p => { p.displayName = "Espresso"; p.kind = Product.Kind.Drink; });
        menu.coffeeDrink = Data_<Drink>("Espresso Drink", d => { d.product = menu.coffee; d.color = new Color(.36f, .19f, .09f); d.fillTime = 4; });
        menu.beer = Data_<Product>("Beer", p => { p.displayName = "Beer"; p.kind = Product.Kind.Drink; });
        menu.beerDrink = Data_<Drink>("Beer Drink", d => { d.product = menu.beer; d.color = new Color(.93f, .47f, .03f); d.fillTime = 3.2f; });
        var profile = Data_<CookingProfile>("Patty Cooking", _ => { });

        Ingredient Part(string name, string model, string icon, float height) => Data_<Ingredient>(name, i =>
        {
            i.displayName = name;
            i.icon = Icon(icon);
            i.model = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}Kitchen/Part{model}.fbx");
            i.height = height;
            i.needsCooking = model == "Patty";
        });
        // how much it hurts when it is missing, and what is said about it; only where nobody has set it yet
        void Worth(Ingredient i, float importance, string line) { if (i.importance >= 0) return; i.importance = importance; i.whenMissing = line; EditorUtility.SetDirty(i); }
        var bottom = Part("Bottom Bun", "BunBottom", "part_bunbottom", .048f);
        menu.patty = Part("Cooked Patty", "Patty", "part_patty", .042f);
        var cheese = Part("Cheese", "Cheese", "part_cheese", .012f);
        var lettuce = Part("Lettuce", "Lettuce", "part_lettuce", .018f);
        var tomato = Part("Tomato", "Tomato", "part_tomato", .02f);
        var top = Part("Top Bun", "BunTop", "part_buntop", .085f);
        Worth(bottom, 20, "Where's the bun?");
        Worth(menu.patty, 38, "Did they forget the meat?");
        Worth(cheese, 12, "Where's the cheese?");
        Worth(lettuce, 9, "No lettuce?");
        Worth(tomato, 9, "Wasn't there supposed to be tomato?");
        Worth(top, 16, "Where's the top of my bun?");
        var ketchup = Part("Ketchup", "Ketchup", "part_ketchup", .011f);
        var mayo = Part("Mayonnaise", "Mayo", "part_mayo", .011f);
        Worth(ketchup, 8, "I asked for ketchup.");
        Worth(mayo, 8, "Where's the mayo?");
        foreach (var (sauce, model) in new[] { (ketchup, "BottleKetchup"), (mayo, "BottleMayo") })
            if (!sauce.bottle) { sauce.bottle = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}Kitchen/{model}.fbx"); EditorUtility.SetDirty(sauce); }
        // a burger with everything in it is 10
        void Costs(Ingredient i, float price) { if (i.price >= 0) return; i.price = price; EditorUtility.SetDirty(i); }
        Costs(menu.patty, 3);
        foreach (var i in new[] { bottom, top, cheese, lettuce, tomato, ketchup, mayo }) Costs(i, 1);
        foreach (var p in new[] { menu.juice, menu.coffee, menu.beer }) if (p.price < 0) { p.price = 3; EditorUtility.SetDirty(p); }
        menu.sauces = new[] { ketchup, mayo };
        if (!menu.patty.cooking) { menu.patty.cooking = profile; EditorUtility.SetDirty(menu.patty); }
        Data_<FoodQuality>("Food Quality Rules", _ => { });
        Data_<CustomerTaste>("Customer Taste", _ => { });
        menu.boxes = new[] { bottom, cheese, lettuce, tomato, top };
        menu.burgerRecipe = Data_<Recipe>("Classic Burger Recipe", r => { r.result = menu.burger; r.steps = new[] { bottom, menu.patty, cheese, lettuce, tomato, top }; });

        if (menu.burgerRecipe.everything == null || menu.burgerRecipe.everything.Length == 0)
        {
            menu.burgerRecipe.everything = new[] { bottom, menu.patty, cheese, ketchup, lettuce, tomato, mayo, top };
            EditorUtility.SetDirty(menu.burgerRecipe);
        }

        // ---- fries
        menu.fries = Data_<Product>("French Fries", p => { p.displayName = "Fries"; p.kind = Product.Kind.Food; p.fried = true; });
        var frying = Data_<CookingProfile>("Fries Frying", f =>
        {
            f.cookedAt = 13; f.overcookedAt = 30; f.burntAt = 42;
            f.raw = new Color(.97f, .93f, .72f); f.halfway = new Color(1, .87f, .47f); f.cooked = new Color(1, .74f, .2f); f.overcooked = new Color(.55f, .3f, .1f); f.burnt = new Color(.12f, .08f, .06f);
        });
        menu.fry = Data_<Ingredient>("Fries", i => { i.displayName = "Fries"; i.height = .165f; i.fried = true; });
        menu.fry.icon = Icon("part_fries");
        menu.fry.model = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Kitchen/FriesBox.fbx");
        menu.fry.piece = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Kitchen/Fry.fbx");
        if (!menu.fry.cooking) menu.fry.cooking = frying;
        Worth(menu.fry, 60, "Where are my fries?");
        EditorUtility.SetDirty(menu.fry);
        menu.friesRecipe = Data_<Recipe>("Fries Recipe", r => { r.result = menu.fries; r.steps = new[] { menu.fry }; });
        menu.fries.icon = Icon("fries");
        menu.fries.prefab = FriesItem(menu.fries, menu.friesRecipe);
        if (menu.fries.price < 0) menu.fries.price = 3;
        EditorUtility.SetDirty(menu.fries);

        menu.burger.icon = Icon("burger");
        menu.juice.icon = Icon("juice");
        menu.rawPatty = PattyItem(profile);
        menu.burger.prefab = BurgerItem(menu.burger, menu.burgerRecipe);
        menu.juice.prefab = menu.cup = CupItem("Cup", "Kitchen/Cup", .0765f, .204f, CupSize.Large, new Vector2(.0492f, .066f), new Vector2(.016f, .168f), Glass("CupGlass", new Color(.82f, .95f, 1, .34f)),
            "Juice", new Color(1, .62f, .12f), null, 1);
        menu.coffee.icon = Icon("coffee");
        menu.coffee.prefab = menu.coffeeCup = CupItem("Coffee Cup", "Kitchen/CoffeeCup", .061f, .09f, CupSize.Small, new Vector2(.035f, .0495f), new Vector2(.013f, .074f), null,
            "Coffee", new Color(.3f, .16f, .08f), Paint("Ceramic", new Color(.98f, .96f, .91f), "Lit", .4f), .6f);
        menu.beer.icon = Icon("beer");
        menu.beer.prefab = menu.mug = CupItem("Beer Mug", "Kitchen/BeerMug", .08f, .19f, CupSize.Mug, new Vector2(.0562f, .057f), new Vector2(.031f, .163f), Glass("MugGlass", new Color(.86f, .95f, 1, .17f)),
            "Beer", new Color(.95f, .68f, .2f), null, 1, item =>
            {
                item.displayName = "Mug";
                item.girth = .066f;
                item.visual.GetChild(0).localRotation = Quaternion.Euler(0, 180, 0) * item.visual.GetChild(0).localRotation;      // the handle towards whoever holds it
                item.handle = Spot("Handle", item.visual, 0, .1f, -.104f);
                item.handle.localRotation = Quaternion.LookRotation(Vector3.up, Vector3.forward);
                item.handleTurn = 72;
                var cup = item.GetComponent<Cup>();
                cup.foam = Child("Foam", item.visual);
                Model("Kitchen/BeerFoam", cup.foam);
            });
        EditorUtility.SetDirty(menu.beer);
        PortafilterItem();
        EditorUtility.SetDirty(menu.coffee);
        EditorUtility.SetDirty(menu.burger);
        EditorUtility.SetDirty(menu.juice);
        return menu;
    }

    /// An item with its body and collider, but nothing to see yet.
    static Carryable Item(string name, float radius, float height, float mass)
    {
        var root = new GameObject(name) { layer = GameLayers.Carryable };
        var rb = root.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.linearDamping = .05f;
        rb.angularDamping = .6f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.solverIterations = 14;
        Disc(root.transform, radius, 0, height, Physics("Food", .155f), GameLayers.Carryable);
        var item = root.AddComponent<Carryable>();
        item.displayName = name;
        item.radius = radius;
        item.height = height;
        item.returnDelay = 0;
        item.disposable = true;
        item.visual = Child("Visual", root.transform);
        return item;
    }

    static Carryable Store(Carryable item)
    {
        Directory.CreateDirectory(Prefabs + "Food");
        var prefab = PrefabUtility.SaveAsPrefabAsset(item.gameObject, $"{Prefabs}Food/{item.name}.prefab");
        UnityEngine.Object.DestroyImmediate(item.gameObject);
        return prefab.GetComponent<Carryable>();
    }

    static Carryable PattyItem(CookingProfile profile)
    {
        var item = Item("Raw Patty", .13f, .042f, .25f);
        item.displayName = "Patty";
        var patty = item.gameObject.AddComponent<Patty>();
        patty.profile = profile;
        patty.model = Model("Kitchen/PartPatty", item.visual).transform;
        return Store(item);
    }

    static Carryable BurgerItem(Product product, Recipe recipe)
    {
        var item = Item("Classic Burger", .155f, .223f, .35f);
        item.gameObject.AddComponent<Servable>().product = product;
        var dish = item.gameObject.AddComponent<Dish>();       // gets its layers when it is made
        dish.recipe = recipe;
        OnPlate(dish, 1);
        dish.body = item.GetComponentInChildren<MeshCollider>();
        dish.crumbs = Physics("Crumbs", .45f);
        return Store(item);
    }

    static void OnPlate(Dish dish, float size)
    {
        dish.GetComponent<Carryable>().plate = true;
        dish.plate = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Kitchen/DishPlate.fbx");
        dish.plateBroken = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Kitchen/DishPlateBroken.fbx");
        dish.plateSize = size;
    }

    static Carryable FriesItem(Product product, Recipe recipe)
    {
        var item = Item("Fries", .116f, .165f, .25f);
        item.gameObject.AddComponent<Servable>().product = product;
        var dish = item.gameObject.AddComponent<Dish>();
        OnPlate(dish, .74f);
        dish.recipe = recipe;
        dish.body = item.GetComponentInChildren<MeshCollider>();
        dish.crumbs = Physics("Crumbs", .45f);
        return Store(item);
    }

    static void PortafilterItem()
    {
        var item = Item("Portafilter", .054f, .07f, .4f);
        item.disposable = false;
        item.returnDelay = 5;       // it can't be lost
        var model = Model("Kitchen/Portafilter", item.visual, Vector3.zero, 180);       // the handle towards whoever holds it
        var f = item.gameObject.AddComponent<Portafilter>();
        f.grounds = model.transform.Find("Grounds");
        f.grounds.localPosition = Vector3.up * .047f;
        item.handle = Spot("Handle", item.visual, 0, .05f, -.165f);
        Store(item);
    }

    /// Glass cups get a see-through material; 'shards' is what a broken one looks like.
    static Carryable CupItem(string name, string model, float radius, float height, CupSize size, Vector2 inside, Vector2 levels, Material glass, string drink, Color puddle, Material shards, float shardSize, Action<Carryable> more = null)
    {
        var item = Item(name, radius, height, .3f);
        var shell = Model(model, item.visual).GetComponentInChildren<MeshRenderer>();
        if (glass)
        {
            shell.sharedMaterial = glass;
            shell.shadowCastingMode = ShadowCastingMode.Off;
        }
        var liquid = Child("Liquid", item.visual);
        item.gameObject.AddComponent<Servable>();
        var cup = item.gameObject.AddComponent<Cup>();
        cup.size = size;
        cup.radius = inside;
        cup.height = levels;
        cup.liquid = liquid.gameObject.AddComponent<MeshFilter>();
        cup.liquidRenderer = liquid.gameObject.AddComponent<MeshRenderer>();
        cup.liquidRenderer.sharedMaterial = Paint("Liquid", Color.white, "Lit", .55f);
        var spilled = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Broken/Broken Cola.prefab"));
        PrefabUtility.UnpackPrefabInstance(spilled, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        if (shards) foreach (var r in spilled.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(_ => shards).ToArray();
        spilled.GetComponent<Debris>().puddle.GetComponent<Renderer>().sharedMaterial = Paint(drink + "Puddle", puddle, "Lit", .4f);
        spilled.transform.localScale *= shardSize;
        cup.spilled = PrefabUtility.SaveAsPrefabAsset(spilled, $"{Prefabs}Broken/Broken {drink}.prefab").GetComponent<Debris>();
        UnityEngine.Object.DestroyImmediate(spilled);
        more?.Invoke(item);
        return Store(item);
    }

    // ------------------------------------------------------------------ kitchen stations
    /// Furniture that lights up when looked at, so it can't be part of the static scenery.
    static GameObject Furniture(string model, Transform parent, Vector3 position)
    {
        var go = Solid(model, parent, position, 180);
        foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
        return go;
    }

    static Transform Spot(string name, Transform parent, float x, float y, float z)
    {
        var t = Child(name, parent);
        t.localPosition = new Vector3(x, y, z);
        return t;
    }

    static Transform Eye(Transform parent, Vector3 from, Vector3 to)
    {
        var t = Spot("View", parent, from.x, from.y, from.z);
        t.localRotation = Quaternion.LookRotation(to - from);
        return t;
    }

    /// Shown by the glow only: the top piece of a supply that never runs out.
    static void Outline(Transform at, GameObject model)
    {
        foreach (var f in model.GetComponentsInChildren<MeshFilter>())
        {
            var t = Child("Outline", at);
            t.localRotation = f.transform.localRotation;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = f.sharedMesh;
        }
    }

    static MeshFilter[] Meshes(params GameObject[] models) => models.SelectMany(m => m.GetComponentsInChildren<MeshFilter>()).ToArray();

    /// Cups and juice stand on the bar top, between the fan and the coffee machine; one works from the bar side.
    static void BuildJuice(Transform bar, Menu menu)
    {
        Transform Place(string name, float x) { var t = Child(name, bar); t.localPosition = Plan(x, 364, Inside + .9f); return t; }

        var stand = Place("Cup Stand", 1124);
        var dispenser = stand.gameObject.AddComponent<CupDispenser>();
        var tray = Furniture("Kitchen/CupTray", stand, Vector3.zero);
        tray.transform.localRotation = Quaternion.Euler(0, 90, 0) * tray.transform.localRotation;
        dispenser.glowing = Meshes(tray);
        dispenser.focus = Spot("Focus", stand, 0, .17f, -.03f);
        dispenser.focusRadius = .17f;
        dispenser.cup = menu.cup;

        const float size = .93f;        // it has to fit between the cups and the coffee machine
        var machine = Place("Drink Station", 1143.5f);
        var drinks = machine.gameObject.AddComponent<DrinkStation>();
        var body = Furniture("Kitchen/JuiceMachine", machine, Vector3.zero);
        body.transform.localScale *= size;
        drinks.glowing = Meshes(body);
        drinks.drink = menu.juiceDrink;
        drinks.slot = Spot("Cup Place", machine, 0, .077f * size, -.11f * size);
        drinks.tap = Spot("Tap", machine, 0, .368f * size, -.11f * size);
        drinks.focus = Spot("Focus", machine, 0, .3f, -.12f);
        drinks.focusRadius = .25f;
        drinks.pouring = Clip("pour");
        var stream = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        UnityEngine.Object.DestroyImmediate(stream.GetComponent<Collider>());
        stream.name = "Stream";
        stream.transform.SetParent(machine, false);
        stream.transform.localScale = Vector3.one * .01f;
        stream.GetComponent<MeshRenderer>().sharedMaterial = Paint("Liquid", Color.white, "Lit", .55f);
        stream.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        drinks.stream = stream.transform;
    }

    /// Small cups, espresso machine and grinder, in the middle of the bar top.
    static void BuildCoffee(Transform bar, Menu menu)
    {
        Transform Place(string name, float x) { var t = Child(name, bar); t.localPosition = Plan(x, 364, Inside + .9f); return t; }

        var machine = Place("Espresso Machine", 1170);
        var coffee = machine.gameObject.AddComponent<EspressoMachine>();
        coffee.glowing = Meshes(Furniture("Kitchen/EspressoMachine", machine, Vector3.zero));
        coffee.drink = menu.coffeeDrink;
        coffee.size = CupSize.Small;
        coffee.slot = Spot("Cup Place", machine, 0, .074f, -.13f);
        coffee.slot.localRotation = Quaternion.Euler(0, -35, 0);
        coffee.tap = Spot("Tap", machine, 0, .228f, -.13f);
        coffee.focus = Spot("Focus", machine, 0, .26f, -.14f);
        coffee.focusRadius = .26f;
        coffee.pouring = Clip("brew");
        coffee.thickness = .0042f;
        coffee.stream = Child("Stream", machine);
        foreach (int side in new[] { -1, 1 })       // one thread from each spout
        {
            var thread = Cylinder("Thread", coffee.stream);
            thread.localPosition = Vector3.right * (side * 1.7f);
        }
        coffee.dock = machine.gameObject.AddComponent<FilterDock>();
        coffee.dock.place = Spot("Group", machine, 0, .23f, -.13f);
        coffee.dock.twist = -38;
        coffee.filter = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Food/Portafilter.prefab"), bar)).GetComponent<Portafilter>();
        coffee.filter.transform.SetPositionAndRotation(coffee.dock.place.position, coffee.dock.place.rotation);
        coffee.steam = Steam(machine);
        var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        UnityEngine.Object.DestroyImmediate(lamp.GetComponent<Collider>());
        lamp.name = "Lamp";
        lamp.transform.SetParent(machine, false);
        lamp.transform.localPosition = new Vector3(.13f, .445f, -.228f);
        lamp.transform.localScale = Vector3.one * .026f;
        coffee.lamp = lamp.GetComponent<MeshRenderer>();
        coffee.lamp.sharedMaterial = Paint("Lamp", Color.white, "Unlit");

        var mill = Place("Coffee Grinder", 1189);
        var grinder = mill.gameObject.AddComponent<CoffeeGrinder>();
        var model = Furniture("Kitchen/CoffeeGrinder", mill, Vector3.zero);
        grinder.body = model.transform;
        grinder.coffee = menu.coffee;
        grinder.glowing = Meshes(model);
        var hopper = model.transform.Find("Hopper_Deco").GetComponent<MeshRenderer>();
        hopper.sharedMaterial = Glass("HopperGlass", new Color(.9f, .97f, 1, .14f));
        hopper.shadowCastingMode = ShadowCastingMode.Off;
        grinder.focus = Spot("Focus", mill, 0, .28f, -.06f);
        grinder.focusRadius = .16f;
        grinder.priority = 1;
        grinder.chute = Spot("Chute", mill, 0, .292f, -.1f);
        grinder.dock = mill.gameObject.AddComponent<FilterDock>();
        grinder.dock.place = Spot("Fork", mill, 0, .164f, -.1f);
        grinder.dock.below = -.015f;
        grinder.grinding = Clip("grind");
        var crumb = GameObject.CreatePrimitive(PrimitiveType.Cube);
        UnityEngine.Object.DestroyImmediate(crumb.GetComponent<Collider>());
        crumb.name = "Crumb";
        crumb.transform.SetParent(mill, false);
        crumb.transform.localScale = Vector3.one * .006f;
        crumb.GetComponent<MeshRenderer>().sharedMaterial = Paint("GroundCoffee", new Color(.29f, .16f, .09f));
        crumb.SetActive(false);
        grinder.crumb = crumb.transform;

        var stand = Place("Coffee Cup Stand", 1203);
        var cups = stand.gameObject.AddComponent<CupDispenser>();
        cups.glowing = Meshes(Furniture("Kitchen/CoffeeCupTray", stand, Vector3.zero));
        cups.focus = Spot("Focus", stand, 0, .08f, -.03f);
        cups.focusRadius = .13f;
        cups.cup = menu.coffeeCup;
    }

    /// Mugs and the tap, right of the coffee. The measures are those of make_beer.py.
    static void BuildBeer(Transform bar, Menu menu)
    {
        Transform Place(string name, float x) { var t = Child(name, bar); t.localPosition = Plan(x, 364, Inside + .9f); return t; }

        var stand = Place("Mug Stand", 1223);
        var mugs = stand.gameObject.AddComponent<CupDispenser>();
        var tray = Furniture("Kitchen/MugTray", stand, Vector3.zero);
        mugs.glowing = Meshes(tray);
        mugs.focus = Spot("Focus", stand, 0, .13f, -.05f);
        mugs.focusRadius = .19f;
        mugs.cup = menu.mug;

        var machine = Place("Beer Tap", 1244.5f);
        var beer = machine.gameObject.AddComponent<DrinkStation>();
        var body = Furniture("Kitchen/BeerTap", machine, Vector3.zero);
        beer.glowing = Meshes(body);
        beer.drink = menu.beerDrink;
        beer.size = CupSize.Mug;
        beer.startsItself = true;
        beer.place = "Place Mug";
        beer.missing = "Take a mug first";
        beer.lever = body.transform.Find("Lever_Deco");
        beer.slot = Spot("Cup Place", machine, 0, .037f, -.13f);
        beer.slot.localRotation = Quaternion.Euler(0, -50, 0);       // the handle to the right, and the beer in full view
        beer.tap = Spot("Tap", machine, 0, .27f, -.13f);
        beer.focus = Spot("Focus", machine, 0, .27f, -.12f);
        beer.focusRadius = .24f;
        beer.pouring = Clip("pour");
        beer.thickness = .0075f;
        beer.stream = Cylinder("Stream", machine);
    }

    /// The end of the work top: dirty plates, the sink with its sprayer, clean plates.
    static void BuildDishes(Transform bar, Menu menu)
    {
        var at = Child("Dish Station", bar);
        at.localPosition = Plan(1311.6f, 362, Inside);
        var wash = at.gameObject.AddComponent<DishStation>();
        wash.glowing = Meshes(Furniture("Kitchen/DishStation", at, Vector3.zero));
        wash.prompt = "Wash Dishes";
        wash.role = PlayerRole.DefaultPlayer;
        wash.focus = Spot("Focus", at, 0, .96f, -.08f);
        wash.focusRadius = .62f;
        wash.reach = 2.2f;
        wash.worktop = Spot("Worktop", at, 0, .9f, 0);
        wash.worktopSize = new Vector2(2.2f, .6f);
        Vector3 plate = new Vector3(0, 1.1f, -.06f), eye = new Vector3(0, 1.72f, -.86f);
        wash.viewPoint = Eye(at, eye, new Vector3(0, 1.055f, -.02f));
        wash.fieldOfView = 46;
        wash.ghost = menu.ghost;
        wash.plate = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Kitchen/DishPlate.fbx");
        wash.stains = new[] { 1, 2, 3 }.Select(i => AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}Kitchen/DishStain{i}.fbx")).ToArray();
        wash.dirtyPlace = Spot("Dirty Plates", at, -.83f, .913f, -.02f);
        wash.cleanPlace = Spot("Clean Plates", at, .83f, .921f, -.02f);
        wash.washPlace = Spot("Plate In The Air", at, plate.x, plate.y, plate.z);
        Vector3 face = (eye - plate).normalized;        // its up looks at the player, but it lies back a little
        face = Vector3.Slerp(face, Vector3.up, .12f);
        wash.washPlace.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, face), face);

        var water = GameObject.CreatePrimitive(PrimitiveType.Cube);
        UnityEngine.Object.DestroyImmediate(water.GetComponent<Collider>());
        water.name = "Water";
        water.transform.SetParent(at, false);
        water.transform.localPosition = new Vector3(0, .74f, -.03f);
        water.transform.localScale = new Vector3(.89f, .07f, .39f);
        water.GetComponent<MeshRenderer>().sharedMaterial = Glass("SinkWater", new Color(.5f, .82f, .9f, .62f));
        water.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        wash.suds = Child("Suds", at);
        wash.suds.localPosition = new Vector3(0, .777f, -.03f);
        Model("Kitchen/DishSuds", wash.suds, Vector3.zero, 180);

        wash.rest = Spot("Sprayer Place", at, .38f, 1.25f, -.05f);
        wash.rest.localRotation = Quaternion.LookRotation(new Vector3(-.05f, -1, -.25f), Vector3.back);
        wash.sprayer = Child("Sprayer", at);
        wash.sprayer.SetPositionAndRotation(wash.rest.position, wash.rest.rotation);
        Model("Kitchen/DishSprayer", wash.sprayer);
        wash.hoseInto = Spot("Hose End", wash.sprayer, 0, -.06f, -.158f);
        wash.hoseInto.localRotation = Quaternion.LookRotation(new Vector3(0, -.5f, -.85f));
        wash.hoseFrom = Spot("Hose Start", at, .38f, 1.45f, .198f);
        var skin = Paint("Hose", new Color(.2f, .27f, .31f), "Lit", .35f);
        var ring = Paint("HoseRing", new Color(.78f, .82f, .85f), "Lit", .5f);
        var hose = Child("Hose", at);
        wash.hose = Enumerable.Range(0, 26).Select(i =>
        {
            var c = Cylinder("Piece", hose);
            c.GetComponent<MeshRenderer>().sharedMaterial = i % 2 == 0 ? ring : skin;
            float wide = i % 2 == 0 ? .0225f : .0175f;
            c.localScale = new Vector3(wide, .02f, wide);
            return c;
        }).ToArray();
        wash.stream = Cylinder("Water Jet", at);
        wash.stream.GetComponent<MeshRenderer>().sharedMaterial = Glass("WaterJet", new Color(.75f, .93f, 1, .7f));
        wash.spraying = Clip("spray");
        wash.drops = Drops("Water Drops", at);
    }

    /// Small round drops that fall; the station says when and where.
    static ParticleSystem Drops(string name, Transform parent)
    {
        var ps = Steam(parent);
        ps.name = name;
        var size = ps.sizeOverLifetime;
        size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .8f), new Keyframe(.6f, 1), new Keyframe(1, .2f)));
        var fade = ps.colorOverLifetime;
        fade.enabled = false;
        var main = ps.main;
        main.maxParticles = 300;
        main.gravityModifier = .45f;
        return ps;
    }

    /// The counter to the garden: the waiter leaves the tray there and the bartender fills it. The waiter's side is -z.
    static void BuildBarService(Transform bar)
    {
        Transform Place(string name, float x) { var t = Child(name, bar); t.localPosition = Plan(x, 509, Inside + 1.03f); return t; }

        var mat = Place("Tray Mat", 1165).gameObject.AddComponent<TrayMat>();
        mat.glowing = Meshes(Model("Kitchen/TrayMat", mat.transform, Vector3.zero, 180));
        mat.counter = Place("Bar Top", 1249);
        mat.focus = Spot("Focus", mat.transform, 0, .05f, 0);
        mat.focusRadius = .34f;

        Model("Kitchen/ServiceBell", Place("Service Bell", 1188), Vector3.zero, 180);
        var cloth = Place("Bar Cloth", 1312);      // on the bartender's side, within reach
        cloth.localPosition += Vector3.forward * .19f;
        Model("Kitchen/BarCloth", cloth, Vector3.zero, 160);

        // the keys and the drawer are on the bartender's side, the display is seen from both
        var till = Place("Cash Register", 1342).gameObject.AddComponent<CashRegister>();
        var box = Furniture("Kitchen/CashRegister", till.transform, Vector3.zero);
        box.transform.localRotation = Quaternion.identity;
        till.glowing = Meshes(box);
        till.drawer = box.transform.Find("Drawer_Deco");
        till.focus = Spot("Focus", till.transform, 0, .2f, 0);
        till.focusRadius = .2f;
        till.displays = new[] { (-.0715f, 180f), (-.1285f, 0f) }.Select(side =>
        {
            var face = Paper("Display", till.transform, 0, .325f, side.Item1, 222, 60);
            face.localRotation = Quaternion.Euler(0, side.Item2, 0);
            return Write("Money", face, "", 40, new Color(.55f, 1, .62f), 0, 0, 216, 56);
        }).ToArray();

        var shelf = Place("Finished Drinks", 1245).gameObject.AddComponent<PassShelf>();
        shelf.middle = Spot("Places", shelf.transform, 0, 0, .04f);
        shelf.spacing = new Vector2(.3f, .26f);
        shelf.arrival = Sfx.Cup;
        shelf.plate = Child("Coaster", shelf.middle);
        Model("Kitchen/Coaster", shelf.plate, Vector3.zero);
        shelf.sign = Paper("Sign", shelf.middle, 0, .04f, -.2f, 210, 72);
        shelf.sign.localRotation = Quaternion.Euler(24, 0, 0);
        Draw("Board", shelf.sign, Wood("plank", 26), 0, 0, 210, 72);
        Write("Table", shelf.sign, "TABLE 1", 36, Cream, 0, 3, 200, 60);
    }

    /// The corner of the store room where the restaurant is run from. Its back is to the wall, which isn't quite straight.
    static void BuildOffice(Transform kitchen)
    {
        var at = Child("Office", kitchen);
        at.localPosition = Plan(1690, 549.2f, Inside);
        at.localRotation = Quaternion.Euler(0, -2.65f, 0);
        var desk = at.gameObject.AddComponent<ComputerStation>();
        Solid("Kitchen/OfficeDesk", at, Vector3.zero);
        Model("Kitchen/CorkBoard", at, new Vector3(0, 1.68f, -.343f)).isStatic = true;
        var machine = Solid("Kitchen/Computer", at, Vector3.zero);
        foreach (var t in machine.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
        desk.glowing = Meshes(machine);
        desk.mouse = Child("Mouse", at);
        desk.mouse.localPosition = new Vector3(-.3f, .74f, .13f);
        Model("Kitchen/ComputerMouse", desk.mouse);
        desk.chair = Child("Chair", at);
        desk.chair.localPosition = new Vector3(0, 0, .74f);
        Furniture("Kitchen/OfficeChair", desk.chair, Vector3.zero).transform.localRotation = Quaternion.identity;

        desk.prompt = "Use Computer";
        desk.role = PlayerRole.DefaultPlayer;
        desk.hint = "Order supplies, or look through the other places. A van brings what you order.";
        desk.focus = Spot("Focus", at, 0, 1.04f, -.08f);
        desk.focusRadius = .4f;
        desk.reach = 2.6f;
        desk.worktop = Spot("Worktop", at, 0, .74f, .1f);
        desk.viewPoint = Eye(at, new Vector3(0, 1.1f, .6f), new Vector3(0, 1.035f, -.0735f));
        desk.fieldOfView = 45;

        PlaceOffer Offer(string name, string picture, int tables, string words) => Data_<PlaceOffer>("Place " + name, o =>
        {
            o.displayName = name;
            o.tables = tables;
            o.description = words;
            o.picture = Picture("Assets/UI/Places/" + picture + ".png", 0);
        });
        desk.offers = new[]
        {
            Offer("Food Truck", "truck", 6, "Small, red and never in the same place twice. Parking tickets not included."),
            Offer("Old Town", "old_town", 12, "Narrow streets, a fountain and hungry tourists from morning till night."),
            Offer("The Pier", "pier", 10, "Right above the water. Guests arrive by boat, seagulls arrive uninvited."),
            Offer("Mountain Lodge", "lodge", 14, "Cold outside, warm inside. Skiers eat for two."),
            Offer("City Rooftop", "rooftop", 16, "The best view in town, and the longest way to carry a tray."),
            Offer("Private Island", "island", 20, "Three palms, one hut and nobody complaining about the noise."),
        };
        var screen = Paper("Screen", at, 0, 1.06f, -.0725f, 620, 360);
        screen.localRotation = Quaternion.Euler(0, 180, 0);
        screen.GetComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 4;
        screen.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
        desk.screen = screen.GetComponent<Canvas>();
        BuildPlacesPage(desk, screen);
    }

    static Transform Cylinder(string name, Transform parent)
    {
        var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        UnityEngine.Object.DestroyImmediate(c.GetComponent<Collider>());
        c.name = name;
        c.transform.SetParent(parent, false);
        c.GetComponent<MeshRenderer>().sharedMaterial = Paint("Liquid", Color.white, "Lit", .55f);
        c.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        return c.transform;
    }

    /// Words on something in the world; one unit is a millimetre.
    static Transform Paper(string name, Transform parent, float x, float y, float z, float w, float h)
    {
        var r = Area(name, parent, 0, 0, w, h);
        var canvas = r.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        r.gameObject.AddComponent<UnityEngine.UI.CanvasScaler>().dynamicPixelsPerUnit = 2;
        r.sizeDelta = new Vector2(w, h);
        r.localPosition = new Vector3(x, y, z);
        r.localRotation = Quaternion.identity;
        r.localScale = Vector3.one * .001f;
        return r;
    }

    /// What isn't cooked at: the order board on the wall, the pass by the door and the trash.
    static void BuildKitchenService(Transform kitchen, float back, float floor)
    {
        foreach (var (x, y, yaw) in new[] { (992f, back, 0f), (871f, 320f, -90f), (1432f, back, 0f),
                                         (1102.222f, 368.9333f, 0f) })      // the last one was put behind the bar by hand
        {
            var t = Child("Trash Bin", kitchen);
            t.localPosition = Plan(x, y, floor);
            t.localRotation = Quaternion.Euler(0, yaw, 0);      // its back to the wall
            var bin = t.gameObject.AddComponent<TrashBin>();
            var model = Furniture("Kitchen/TrashBin", t, Vector3.zero);
            bin.glowing = Meshes(model);
            bin.lid = model.transform.Find("Lid");
            bin.focus = Spot("Focus", t, 0, .7f, 0);
            bin.focusRadius = .34f;
        }

        // ---- the order board: free wall between two windows, right above the burger table
        var wall = Child("Order Board", kitchen);
        wall.localPosition = Plan(1068, 127.6f, floor + 2.02f);
        var model2 = Model("Kitchen/OrderBoard", wall, Vector3.zero, 180);
        foreach (var t in model2.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = true;
        var board = wall.gameObject.AddComponent<OrderBoard>();
        board.first = Spot("Cards", wall, -2.5f * board.spacing, .46f, -.045f);
        board.more = Write("More", Paper("More", wall, 1.08f, .56f, -.1f, 500, 90), "", 74, Cream, 0, 0, 500, 90, TextAnchor.MiddleCenter, true);

        var root = Child("Card", board.first);
        var card = board.card = root.gameObject.AddComponent<OrderCard>();
        Model("Kitchen/OrderCard", root, Vector3.zero, 180);
        var paper = Paper("Writing", root, 0, -.42f, -.029f, 460, 900);
        card.number = Write("Number", paper, "#1", 50, Ink, -128, 372, 160, 60, TextAnchor.MiddleLeft);
        card.table = Write("Table", paper, "TABLE 1", 46, Ink, 78, 372, 260, 60, TextAnchor.MiddleRight);
        Draw("Line", paper, null, 0, 336, 410, 4).color = Faint;
        card.icon = Draw("Icon", paper, Icon("burger"), -150, 266, 120, 120);
        card.icon.preserveAspect = true;
        card.title = Write("Title", paper, "Classic Burger", 40, Ink, 34, 270, 240, 110, TextAnchor.MiddleLeft);
        card.amount = Write("Amount", paper, "x1", 58, Ink, 178, 270, 90, 70, TextAnchor.MiddleRight);
        card.row = Area("Row", paper, 0, -168, 410, 62);
        Draw("Picture", card.row, null, -118, 0, 58, 58).preserveAspect = true;
        Write("Step", card.row, "1", 32, Faint, -184, 0, 40, 50);
        Write("Name", card.row, "", 35, Ink, 60, 0, 280, 50, TextAnchor.MiddleLeft);
        Draw("Line", paper, null, 0, -212, 410, 4).color = Faint;
        Write("Waiting", paper, "Waiting", 34, Faint, -120, -258, 170, 50, TextAnchor.MiddleLeft);
        card.wait = Write("Wait", paper, "0:00", 52, Ink, 110, -258, 190, 60, TextAnchor.MiddleRight);
        card.strip = Draw("Strip", paper, Wood("bar", 15), 0, -350, 410, 92);
        card.status = Write("Status", card.strip.transform, "PENDING", 44, Color.white, 0, 0, 400, 80);

        // ---- the pass: against the wall to the restaurant, beside the door. Its front looks into the kitchen.
        var table = Child("Kitchen Pass", kitchen);
        table.localPosition = Plan(1062, 328.5f, floor);
        Solid("Kitchen/KitchenPass", table, Vector3.zero);
        var pass = table.gameObject.AddComponent<KitchenPass>();
        pass.middle = Spot("Places", table, 0, .94f, -.03f);
        pass.middle.localRotation = Quaternion.Euler(0, 180, 0);
        pass.plate = Child("Plate", pass.middle);
        Model("Kitchen/PassMat", pass.plate, Vector3.zero);
        pass.sign = Paper("Sign", pass.middle, 0, .05f, -.235f, 250, 84);
        pass.sign.localRotation = Quaternion.Euler(24, 0, 0);
        Draw("Board", pass.sign, Wood("plank", 26), 0, 0, 250, 84);
        Write("Table", pass.sign, "TABLE 1", 42, Cream, 0, 3, 240, 70);
        kitchen.GetComponentInChildren<AssemblyStation>().pass = pass;
        kitchen.GetComponentInChildren<FryerStation>().pass = pass;
    }

    /// The row the player cooks at. All of it faces away from the wall, so x is the player's right and z the wall.
    static void BuildKitchenStations(Transform kitchen, Menu menu, float back, float floor)
    {
        Transform Place(string name, float x) { var t = Child(name, kitchen); t.localPosition = Plan(x, back, floor); return t; }

        // ---- burger table
        var table = Place("Assembly Station", 1050);
        var assembly = table.gameObject.AddComponent<AssemblyStation>();
        assembly.glowing = Meshes(Furniture("Kitchen/BurgerStation", table, Vector3.zero));
        assembly.prompt = "Assemble Burger";
        assembly.hint = "Drag ingredients and cooked patties onto the board. Take the top one off again if it is wrong.";
        assembly.focus = Spot("Focus", table, 0, 1, 0);
        assembly.focusRadius = .5f;
        assembly.reach = 2.2f;
        assembly.viewPoint = Eye(table, new Vector3(.07f, 2.4f, -.82f), new Vector3(.07f, .96f, 0));      // the list of layers covers the left
        assembly.fieldOfView = 50;
        assembly.worktop = Spot("Worktop", table, .33f, .972f, 0);      // up to the end of the meat table beside it
        assembly.worktopSize = new Vector2(2, .78f);
        assembly.ghost = menu.ghost;
        assembly.recipe = menu.burgerRecipe;
        assembly.meat = menu.patty;
        assembly.buildSpot = Spot("Build Spot", table, 0, .9765f, -.17f);
        assembly.platter = Spot("Platter", table, .43f, .974f, -.18f);
        assembly.boxes = menu.boxes.Select((ingredient, i) =>
        {
            var place = Spot("Box " + ingredient.displayName, table, -.52f + i * .26f, i is 0 or 4 ? 1.02f : 1.03f, .235f);
            Outline(place, ingredient.model);
            return new AssemblyStation.Box { ingredient = ingredient, place = place };
        }).Concat(menu.sauces.Select((sauce, i) =>
        {
            var place = Spot("Bottle " + sauce.displayName, table, -.5f + i * .14f, .96f, -.02f - i * .05f);
            var bottle = Model("Kitchen/" + sauce.bottle.name, place, Vector3.zero, 180);
            return new AssemblyStation.Box { ingredient = sauce, place = place, bottle = bottle, radius = .075f };
        })).ToArray();

        // ---- grill, with the raw meat beside it
        const float tableAt = 1095.5f, grillAt = 1140, middle = (tableAt - .32f / PlanScale + grillAt + .65f / PlanScale) / 2;
        var fire = Place("Cooking Station", middle);
        float meatX = (tableAt - middle) * PlanScale, grillX = (grillAt - middle) * PlanScale;
        var cooking = fire.gameObject.AddComponent<CookingStation>();
        cooking.glowing = Meshes(Furniture("Grill", fire, new Vector3(grillX, 0, 0)), Furniture("Kitchen/PattyTable", fire, new Vector3(meatX, 0, 0)));
        cooking.prompt = "Use Cooking Station";
        cooking.hint = "Drag raw patties onto the grill. Take them off while they are green and stack them on the board.";
        cooking.focus = Spot("Focus", fire, 0, .98f, -.05f);
        cooking.focusRadius = .72f;
        cooking.reach = 2.2f;
        cooking.viewPoint = Eye(fire, new Vector3(0, 2.05f, -.98f), new Vector3(0, .93f, .0f));
        cooking.fieldOfView = 50;
        cooking.worktop = Spot("Worktop", fire, 0, .962f, 0);
        cooking.worktopSize = new Vector2(1.95f, .72f);
        cooking.ghost = menu.ghost;
        cooking.rawPatty = menu.rawPatty;
        cooking.meat = menu.patty;
        cooking.rawBox = Spot("Raw Patties", fire, meatX, 1, .19f);
        for (int i = -1; i <= 1; i += 2) Outline(Spot("Pile", cooking.rawBox, i * .13f, -.016f, 0), AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Kitchen/PartPatty.fbx"));
        cooking.fire = Spot("Fire", fire, grillX, .966f, 0);
        cooking.fireSize = new Vector2(1.14f, .6f);
        cooking.grillSpots = (from z in new[] { -.15f, .15f } from x in new[] { -.36f, 0, .36f } select Spot("Grill Spot", fire, grillX + x, .966f, z)).ToArray();
        var rack = Child("Patty Stacks", fire).gameObject.AddComponent<PattyRack>();
        rack.places = new[] { -.135f, .135f }.Select((x, i) => Spot("Stack " + (char)('A' + i), fire, meatX + x, .9485f, -.17f)).ToArray();
        rack.focus = Spot("Focus", fire, meatX, 1.0f, -.17f);
        rack.focusRadius = .24f;
        rack.priority = 4;
        cooking.rack = assembly.rack = rack;
        cooking.sizzle = Clip("sizzle");
        cooking.steam = Steam(fire);

        BuildFryer(Place("Fryer Station", 1217.5f), menu);
    }

    /// Fryer on the left, the bag and the cartons on the table to the right. The measures are those of make_fryer.py.
    static void BuildFryer(Transform at, Menu menu)
    {
        const float vat = .215f, left = -.5f, right = .48f, deep = -.03f;
        var fryer = at.gameObject.AddComponent<FryerStation>();
        fryer.glowing = Meshes(Furniture("Kitchen/FryStation", at, Vector3.zero));
        fryer.prompt = "Use Fryer";
        fryer.hint = "Hold the bag over a basket and pull the mouse down to turn it over. Drag the baskets into the oil and back up. Scoop with a carton.";
        fryer.focus = Spot("Focus", at, 0, .98f, -.05f);
        fryer.focusRadius = .75f;
        fryer.reach = 2.2f;
        fryer.viewPoint = Eye(at, new Vector3(-.06f, 2.3f, -1.12f), new Vector3(-.06f, 1.0f, .02f));
        fryer.fieldOfView = 52;
        fryer.worktop = Spot("Worktop", at, 0, .948f, 0);
        fryer.worktopSize = new Vector2(1.94f, .74f);
        fryer.ghost = menu.ghost;
        fryer.recipe = menu.friesRecipe;
        fryer.fries = menu.fry;
        fryer.spare = Spot("Spare Place", at, right - .22f, .95f, -.2f);
        fryer.bag = Spot("Fry Bag", at, right + .25f, .96f, .05f);
        Model("Kitchen/FryBag", fryer.bag, Vector3.zero, 180);
        fryer.cartons = Spot("Cartons", at, right - .22f, .958f, .13f);
        foreach (var (x, z, n) in new[] { (-.075f, .06f, 4), (.075f, .05f, 5), (0f, -.07f, 3) })
            for (int i = 0; i < n; i++)
            {
                var c = Model("Kitchen/FriesBox", fryer.cartons, new Vector3(x, i * .014f, z), 180 + (i % 2) * 5);
                PrefabUtility.UnpackPrefabInstance(c, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                UnityEngine.Object.DestroyImmediate(c.transform.Find("Sticks").gameObject);
            }
        fryer.sizzle = Clip("sizzle");
        fryer.steam = Steam(at);
        fryer.drops = Steam(at);
        fryer.drops.name = "Oil Drops";
        var size = fryer.drops.sizeOverLifetime;
        size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .6f), new Keyframe(.7f, 1), new Keyframe(1, .2f)));
        var fade = fryer.drops.colorOverLifetime;
        fade.enabled = false;
        var main = fryer.drops.main;
        main.maxParticles = 220;
        fryer.baskets = new[] { -1, 1 }.Select(side =>
        {
            float x = left + side * vat;
            var b = Spot("Basket " + (side < 0 ? "Left" : "Right"), at, x, 1.0f, .06f).gameObject.AddComponent<FryBasket>();
            var net = Model("Kitchen/FryBasket", b.transform, Vector3.zero, 180);
            foreach (var f in net.GetComponentsInChildren<MeshFilter>()) Child("For the tray", f.transform, GameLayers.TrayOnly).gameObject.AddComponent<MeshCollider>().sharedMesh = f.sharedMesh;
            b.down = Spot("In The Oil", at, x, .79f, deep);
            b.up = Spot("On The Rail", at, x, 1.0f, .06f);
            b.handle = Spot("Handle", b.transform, 0, .216f, -.37f);
            b.handle.localRotation = Quaternion.Euler(10, 0, 0);
            b.profile = menu.fry.cooking;
            b.fry = menu.fry.piece;
            var oil = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.Object.DestroyImmediate(oil.GetComponent<Collider>());
            oil.name = "Oil";
            oil.transform.SetParent(at, false);
            oil.transform.localPosition = new Vector3(x, .8f, deep);
            oil.transform.localScale = new Vector3(.332f, .14f, .432f);
            oil.GetComponent<MeshRenderer>().sharedMaterial = Glass("FryingOil", new Color(.93f, .62f, .1f, .72f));
            oil.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            b.oil = Spot("Oil Surface", at, x, .87f, deep);
            return b;
        }).ToArray();
    }

    /// Soft little clouds; the station says when and where.
    static ParticleSystem Steam(Transform parent)
    {
        var t = Child("Steam", parent);
        var ps = t.gameObject.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = true;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 120;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .5f), new Keyframe(1, 2.6f)));
        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .22f), new GradientAlphaKey(0, 1) });
        fade.color = g;
        var r = t.GetComponent<ParticleSystemRenderer>();
        var m = Asset(Materials + "Steam.mat", () => new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")));
        Transparent(m, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Wood/puff.png"));
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return ps;
    }

    static void Transparent(Material m, Texture2D picture)
    {
        m.SetTexture("_BaseMap", picture);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", 1);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
    }

    // ------------------------------------------------------------------ tables and entrance
    static void NumberTable(Transform table, int number)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Models + "Kitchen/TableNumbers.fbx").transform.Find("Number" + number);
        var go = UnityEngine.Object.Instantiate(source.gameObject, table);
        go.name = "Number " + number;
        go.transform.localPosition = Vector3.up * Seat.TableTop;
        go.transform.localRotation = source.localRotation;
        go.isStatic = true;
        foreach (var s in table.GetComponentsInChildren<Seat>()) s.number = number;
    }

    /// The bubble over a guest's head, shown while they wave.
    static SpeechBubble Bubble(Transform guest, Transform head, float above)
    {
        var t = Child("Bubble", guest);
        var bubble = t.gameObject.AddComponent<SpeechBubble>();
        bubble.head = head;
        bubble.above = above;
        var picture = GameObject.CreatePrimitive(PrimitiveType.Quad);
        UnityEngine.Object.DestroyImmediate(picture.GetComponent<Collider>());
        picture.name = "Picture";
        picture.transform.SetParent(t, false);
        picture.transform.localPosition = Vector3.up * .2f;
        picture.transform.localScale = new Vector3(.337f, .4f, 1);
        var r = picture.GetComponent<MeshRenderer>();
        var m = Asset(Materials + "Bubble.mat", () => new Material(Shader.Find("Universal Render Pipeline/Unlit")));
        Transparent(m, AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Wood/bubble.png"));
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return bubble;
    }

    static void BuildEntrance(Transform front, RestaurantManager restaurant)
    {
        Vector3 north = Plan(470, 612), south = Plan(465, 790), across = (south - north).normalized, street = Vector3.Cross(across, Vector3.up);
        if (street.x > 0) street = -street;
        var root = Child("Entrance Rope", front);
        restaurant.gate = Child("Gate", front);
        restaurant.gate.SetPositionAndRotation((north + south) / 2 + Vector3.up * Inside, Quaternion.LookRotation(street));
        restaurant.inside = Child("Inside", front);
        restaurant.inside.position = Plan(548, 704, Inside);

        Transform Hook(string name, Vector3 at)
        {
            var t = Child(name, root);
            t.position = at;
            var ring = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(t, false);
            ring.transform.localScale = Vector3.one * .065f;
            ring.GetComponent<MeshRenderer>().sharedMaterial = Paint("Brass", new Color(.92f, .68f, .2f), "Lit", .5f);
            return t;
        }
        var rope = root.gameObject.AddComponent<EntranceRope>();
        rope.restaurant = restaurant;
        rope.hookA = Hook("Hook North", north + across * .1f + Vector3.up * 1.02f);
        rope.hookB = Hook("Hook South", south - across * .1f + Vector3.up * 1.02f);
        rope.parked = Hook("Hook Open", north + street * .1f + Vector3.up * 1.16f);
        rope.focusRadius = .16f;
        rope.reach = 2.6f;
        var cord = Child("Rope", root);
        rope.rope = cord.gameObject.AddComponent<MeshFilter>();
        cord.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Paint("Rope", new Color(.8f, .62f, .36f));
        var barrier = Child("Barrier", root);
        barrier.SetPositionAndRotation(restaurant.gate.position + Vector3.up * .55f, restaurant.gate.rotation);
        rope.barrier = barrier.gameObject.AddComponent<BoxCollider>();
        rope.barrier.size = new Vector3((south - north).magnitude, 1.1f, .1f);
        rope.barrier.enabled = false;       // the rope switches it on; until then it must not cut the walkable floor
        var sign = Model("Kitchen/GateSign", root);
        sign.name = "Sign";
        rope.sign = sign.transform;
        rope.signClosed = sign.transform.Find("SignClosed").gameObject;
        rope.signOpen = sign.transform.Find("SignOpen").gameObject;
        rope.signOpen.SetActive(false);
        sign.transform.SetPositionAndRotation((rope.hookA.position + rope.hookB.position) / 2 + Vector3.down * .3f, restaurant.gate.rotation);
        rope.signOpenPlace = Child("Sign Open Place", root);
        rope.signOpenPlace.position = north + street * .13f + Vector3.up * 2.12f;
    }

    // ------------------------------------------------------------------ managers
    static RestaurantManager BuildManagers(Transform tables, Menu menu)
    {
        var go = new GameObject("Restaurant");
        var restaurant = go.AddComponent<RestaurantManager>();
        restaurant.seating = go.AddComponent<SeatingManager>();
        restaurant.seating.seats = tables.GetComponentsInChildren<Seat>();
        var orders = go.AddComponent<OrderManager>();
        orders.menu = new[]
        {
            new OrderManager.MenuItem { product = menu.burger, chance = .88f, most = 1 },
            new OrderManager.MenuItem { product = menu.fries, chance = .5f, most = 1 },
            new OrderManager.MenuItem { product = menu.juice, chance = .45f, most = 2 },
            new OrderManager.MenuItem { product = menu.coffee, chance = .4f, most = 1 },
            new OrderManager.MenuItem { product = menu.beer, chance = .45f, most = 2 },
        };
        go.AddComponent<RecipeManager>().recipes = new[] { menu.burgerRecipe, menu.friesRecipe };

        go.AddComponent<OrderHistory>();
        go.AddComponent<RestaurantReputation>();
        go.AddComponent<RestaurantEconomy>();
        go.AddComponent<StockManager>().supplies = goods.all;
        var food = go.AddComponent<FoodManager>();
        food.quality = Data_<FoodQuality>("Food Quality Rules", _ => { });
        food.taste = Data_<CustomerTaste>("Customer Taste", _ => { });
        EditorUtility.SetDirty(food.taste);     // writes down the values that are new
        go.AddComponent<DialogueDirector>().book = Words();
        go.AddComponent<StaffManager>();

        var audio = new GameObject("Audio").AddComponent<GameAudio>();
        Sound(audio);

        var tools = new GameObject("Developer Tools").AddComponent<DeveloperTools>();
        tools.rawPatty = menu.rawPatty;
        tools.burger = menu.burger.prefab;
        tools.fries = menu.fries.prefab;
        tools.emptyCup = menu.cup;
        tools.juice = menu.juiceDrink;
        tools.coffeeCup = menu.coffeeCup;
        tools.coffee = menu.coffeeDrink;
        tools.mug = menu.mug;
        tools.beer = menu.beerDrink;
        return restaurant;
    }

    /// New occasions are added to lines that are already there; nothing anybody wrote is changed.
    static CustomerDialogue Words()
    {
        var book = Data_<CustomerDialogue>("Customer Dialogue", _ => { });
        var fresh = ScriptableObject.CreateInstance<CustomerDialogue>();
        foreach (var g in fresh.groups)
        {
            var old = Array.Find(book.groups, o => o.name == g.name);
            if (old == null) ArrayUtility.Add(ref book.groups, g);
            else if (old.feelings == Feelings.Any && old.because == Grievance.Anything) { old.feelings = g.feelings; old.because = g.because; }
        }
        UnityEngine.Object.DestroyImmediate(fresh);
        EditorUtility.SetDirty(book);
        return book;
    }

    static void Sound(GameAudio audio)
    {
        audio.music = Clip("music");
        audio.ambience = Clip("sea");
        var quiet = new Dictionary<Sfx, float> { [Sfx.Hover] = .35f, [Sfx.Click] = .6f, [Sfx.Pick] = .6f, [Sfx.Place] = .7f, [Sfx.Bite] = .7f, [Sfx.Sip] = .6f, [Sfx.Bell] = .55f, [Sfx.Cash] = .6f, [Sfx.Boot] = .5f, [Sfx.Horn] = .5f };
        audio.sounds = ((Sfx[])Enum.GetValues(typeof(Sfx))).Select(s => new GameAudio.Sound { name = s, clip = Clip(s.ToString().ToLowerInvariant()), volume = quiet.TryGetValue(s, out float v) ? v : .85f }).ToArray();
    }

    // ------------------------------------------------------------------ first screen
    /// A bit down the beach: the three jobs, standing exactly above their buttons.
    static void BuildJobs(MainMenu menu)
    {
        const float away = 4.6f, middle = 13, line = 3;
        var place = new GameObject("Jobs").transform;
        menu.rolesView = Child("View", place);
        menu.rolesView.position = new Vector3(middle, 1.02f, line - away);
        float metre = 1080 / (2 * away * Mathf.Tan(26 * Mathf.Deg2Rad));        // in pixels of the canvas
        foreach (var job in menu.jobs)
        {
            string name = job.role == PlayerRole.DefaultPlayer ? "Waiter" : job.role.ToString();
            job.spot = Child(name + " Place", place);
            job.spot.position = new Vector3(middle + ((RectTransform)job.button.transform).anchoredPosition.x / metre, 0, line);
            job.spot.rotation = Quaternion.Euler(0, 180, 0);
            var person = (GameObject)PrefabUtility.InstantiatePrefab(people[name], place);
            PrefabUtility.UnpackPrefabInstance(person, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            if (person.TryGetComponent(out StaffAI ai)) UnityEngine.Object.DestroyImmediate(ai);        // a day off
            person.transform.SetPositionAndRotation(job.spot.position, job.spot.rotation);
            job.person = person.GetComponent<Guest>();
        }
        foreach (var (model, x, z, yaw) in new[] { ("Palm", 17.6f, 7.5f, 60f), ("Umbrella", 15.6f, 8.5f, 40f), ("Lounger", 14.7f, 8.1f, 20f), ("Rock", 18.6f, 11f, 70f) }) Model(model, place, new Vector3(x, 0, z), yaw);
        // the sun is behind them
        var fill = Child("Fill Light", place).gameObject.AddComponent<Light>();
        fill.type = LightType.Spot;
        fill.transform.position = new Vector3(middle - 1.5f, 3.2f, line - away - 1);
        fill.transform.LookAt(new Vector3(middle, 1, line));
        fill.spotAngle = 75;
        fill.range = 14;
        fill.color = new Color(1, .95f, .86f);
        fill.intensity = 26;
        fill.shadows = LightShadows.None;
    }

    static void BuildMainMenu(Menu menu)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Daylight();
        RenderSettings.sun.transform.rotation = Quaternion.Euler(38, 205, 0);
        colliderFolder = Models + "Colliders";
        pieces.Clear();
        var beach = new GameObject("Beach").transform;
        Slab("Sand", beach, new Vector3(0, -.5f, 0), new Vector3(160, 1, 34), Paint("BeachSand", new Color(.9f, .77f, .52f)), false);
        Slab("Wet sand", beach, new Vector3(0, -.53f, 18.5f), new Vector3(160, 1, 4), Paint("WetSand", new Color(.72f, .58f, .38f), "Lit", .35f), false);
        Slab("Foam", beach, new Vector3(0, -.545f, 21), new Vector3(160, 1, 1.2f), Paint("Foam", new Color(.95f, .98f, .97f)), false);
        Slab("Sea", beach, new Vector3(0, -.56f, 71), new Vector3(220, 1, 100), Paint("Sea", new Color(.13f, .62f, .68f), "Lit", .6f), false);
        foreach (var (model, x, z, yaw) in new[]
        {
            ("Palm", -6.4f, 7.5f, 30f), ("Palm", 7.6f, 9.5f, 200f), ("Palm", 10.5f, 5f, 100f), ("Umbrella", 5.6f, 6.4f, 10f), ("Lounger", 4.6f, 6f, 12f), ("Lounger", 6.7f, 6.2f, -8f),
            ("Rock", -10f, 12f, 40f), ("Rock", -8.8f, 12.8f, 130f), ("Crab", -1.9f, 2.6f, 190f), (MapModels + "Bush", -7.6f, 6.2f, 0f),
            (MapModels + "DiningTable", -4.3f, 3.2f, 100f), (MapModels + "Chair", -4.5f, 4.25f, 190f), (MapModels + "Chair", -3.9f, 2.15f, 15f),
        }) Model(model, beach, new Vector3(x, 0, z), yaw);
        Model("BeachBall", beach, new Vector3(2.5f, 0, 3.4f), 25);
        var burger = Model("Kitchen/ClassicBurger", beach, new Vector3(-4.1f, Seat.TableTop, 3f), 160);
        for (int i = 1; i < 4; i++) burger.transform.Find("Bite" + i).gameObject.SetActive(false);

        var cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.transform.SetPositionAndRotation(new Vector3(-.2f, 1.65f, -3.2f), Quaternion.Euler(3, 0, 0));
        cam.fieldOfView = 52;
        cam.farClipPlane = 220;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.52f, .81f, .94f);
        cam.gameObject.AddComponent<AudioListener>();
        Sound(new GameObject("Audio").AddComponent<GameAudio>());
        BuildMenuUi(cam.transform);
        BuildJobs(UnityEngine.Object.FindAnyObjectByType<MainMenu>());
        const string path = "Assets/Scenes/MainMenu.unity";
        if (!EditorSceneManager.SaveScene(scene, path)) throw new IOException("Could not save " + path);
    }
}
