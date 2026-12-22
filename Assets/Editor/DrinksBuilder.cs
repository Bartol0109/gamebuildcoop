using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// The bottled drinks: the small fridges under the bar, the three big ones for the store, the shelf in the shop and the crate they come in.
/// The models come from Tools/make_drinks.py. What is already in Assets/Data stays as it is, so prices can be changed there by hand.
public static partial class PlayerSceneBuilder
{
    [MenuItem("Tools/Beach Restaurant/Rebuild drinks and their fridges")]
    public static void DrinksFromMenu()
    {
        if (EditorUtility.DisplayDialog("Rebuild", "This replaces the prefab Resources/Drinks Bar. Manual changes to it are lost.", "Rebuild", "Cancel")) BuildDrinks();
    }

    public static void RunDrinks()
    {
        try { BuildDrinks(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static readonly (string name, string model, float buy, float sell, float chance, Color glass, Color liquid)[] BottledDrinks =
    {
        ("Cunka Cunka", "Cunka", 5, 3, .22f, new Color(.3f, .13f, .08f, .42f), new Color(.2f, .08f, .05f)),
        ("Spunkin", "Spunkin", 5, 3, .22f, new Color(.35f, .85f, .45f, .38f), new Color(.86f, .97f, .74f)),
        ("Fentnana", "Fentnana", 5, 3, .22f, new Color(1, .72f, .38f, .28f), new Color(1, .54f, .1f)),
        ("Vino", "Vino", 42, 18, .1f, default, new Color(.5f, .06f, .16f)),
    };

    /// How much bigger than first drawn, as in make_drinks.py.
    const float Bottle = 1.5f;

    static void BuildDrinks()
    {
        AssetDatabase.Refresh();
        var supplies = BottledDrinks.Select(d =>
        {
            var product = Data_<Product>(d.name, p => { p.displayName = d.name; p.kind = Product.Kind.Drink; p.price = d.sell; });
            product.icon = Icon("drink_" + d.model.ToLowerInvariant());
            product.prefab = d.model == "Vino" ? WineItem(d.name, product, d.liquid) : BottleItem(d.name, d.model, product, d.glass, d.liquid);
            var s = Data_<Supply>("Supply " + d.name, u => { u.displayName = d.name; u.perPack = 6; u.price = d.buy; });
            s.bottled = true;
            s.drink = product;
            s.icon = Icon("pack_" + d.model.ToLowerInvariant());
            s.pack = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}Kitchen/Pack{d.model}.fbx");
            EditorUtility.SetDirty(product);
            EditorUtility.SetDirty(s);
            return s;
        }).ToArray();
        AssetDatabase.SaveAssets();

        var root = new GameObject("Drinks Bar");
        try
        {
            var bar = root.AddComponent<DrinksBar>();
            bar.drinks = supplies.Select((s, i) => new DrinksBar.Drink { supply = s, chance = BottledDrinks[i].chance }).ToArray();
            bar.crate = DrinkCrate(supplies);
            bar.small = supplies.Select((s, i) => SmallFridge(root.transform, s, BottledDrinks[i].model, 7.73f + i * .47f)).ToArray();
            BigFridges(bar, supplies);
            DrinksShelf(bar, supplies);
            PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/Drinks Bar.prefab");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    // ------------------------------------------------------------------ what is served
    static Debris Spilled(string drink, Color puddle, Color glass)
    {
        var spilled = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Broken/Broken Cola.prefab"));
        PrefabUtility.UnpackPrefabInstance(spilled, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var shards = Paint(drink + "Shards", glass, "Lit", .6f);
        foreach (var r in spilled.GetComponentsInChildren<MeshRenderer>(true)) r.sharedMaterials = r.sharedMaterials.Select(_ => shards).ToArray();
        spilled.GetComponent<Debris>().puddle.GetComponent<Renderer>().sharedMaterial = Paint(drink + "Puddle", puddle, "Lit", .4f);
        var d = PrefabUtility.SaveAsPrefabAsset(spilled, $"{Prefabs}Broken/Broken {drink}.prefab").GetComponent<Debris>();
        UnityEngine.Object.DestroyImmediate(spilled);
        return d;
    }

    static Carryable BottleItem(string name, string model, Product product, Color glass, Color liquid)
    {
        var item = Item(name, .036f * Bottle, .205f * Bottle, .4f);
        var shell = Model("Kitchen/Open" + model, item.visual).GetComponentsInChildren<MeshRenderer>().First(r => r.name.StartsWith("Glass"));
        shell.sharedMaterial = Glass(model + "Glass", glass);
        shell.shadowCastingMode = ShadowCastingMode.Off;
        item.gameObject.AddComponent<Servable>().product = product;
        var cup = item.gameObject.AddComponent<Cup>();
        cup.bottled = true;
        cup.size = CupSize.Bottle;
        cup.lip = .0148f * Bottle;
        cup.radius = new Vector2(.0285f, .0285f) * Bottle;
        cup.height = new Vector2(.008f, .134f) * Bottle;
        var inside = Child("Liquid", item.visual);
        cup.liquid = inside.gameObject.AddComponent<MeshFilter>();
        cup.liquidRenderer = inside.gameObject.AddComponent<MeshRenderer>();
        cup.liquidRenderer.sharedMaterial = Paint(model + "Liquid", liquid, "Lit", .55f);
        cup.spilled = Spilled(name, liquid, new Color(glass.r, glass.g, glass.b, 1));
        return Store(item);
    }

    /// A bucket with ice and the bottle in it, and two glasses; the guest drinks from the glasses.
    static Carryable WineItem(string name, Product product, Color liquid)
    {
        var item = Item(name, .155f, .4f, .9f);
        item.girth = .146f;
        item.onPalm = true;
        Model("Kitchen/WineSet", item.visual);
        item.gameObject.AddComponent<Servable>().product = product;
        var cup = item.gameObject.AddComponent<Cup>();
        cup.bottled = true;
        cup.size = CupSize.Bottle;
        const float big = 1.4f;
        (cup.glassHeight, cup.glassRadius, cup.lip) = (.12f * big, .03f * big, .0265f * big);
        var glass = Glass("WineGlass", new Color(.9f, .96f, 1, .17f));
        cup.glasses = new[] { -1, 1 }.Select(q =>
        {
            var t = Spot("Wine Glass", item.visual, q * .062f, .0145f, .079f);
            t.localScale = Vector3.one * big;
            foreach (var r in Model("Kitchen/WineGlass", t).GetComponentsInChildren<MeshRenderer>())
            {
                r.sharedMaterial = glass;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
            return t;
        }).ToArray();
        cup.fills = cup.glasses.Select(g =>
        {
            var t = Model("Kitchen/WineFill", Spot("Wine", g, 0, .0655f, 0)).transform;
            t.GetComponentInChildren<MeshRenderer>().sharedMaterial = Paint("Wine", liquid, "Lit", .55f);
            return t.parent;
        }).ToArray();
        cup.spilled = Spilled(name, liquid, new Color(.2f, .42f, .28f));
        return Store(item);
    }

    // ------------------------------------------------------------------ how they are delivered
    static SupplyBox DrinkCrate(Supply[] supplies)
    {
        var item = Item("Drink Crate", .28f, .34f, 4);
        item.bulky = true;
        item.carry = new Vector3(0, -.63f, .62f);
        item.disposable = false;
        item.returnDelay = 5;
        item.girth = .25f;
        UnityEngine.Object.DestroyImmediate(item.GetComponentInChildren<MeshCollider>().gameObject);
        var solid = Child("Collider", item.transform, GameLayers.Carryable).gameObject.AddComponent<BoxCollider>();
        solid.center = new Vector3(0, .17f, 0);
        solid.size = new Vector3(.5f, .34f, .38f);
        solid.sharedMaterial = Physics("Food", .155f);
        var box = item.gameObject.AddComponent<SupplyBox>();
        box.glowing = Meshes(Model("Kitchen/DrinkCrate", item.visual));
        box.focusRadius = .26f;
        var bottles = Child("Bottles", item.visual);
        box.flaps = bottles.gameObject;
        var crate = item.gameObject.AddComponent<DrinkCrate>();
        crate.supplies = supplies;
        crate.bottles = BottledDrinks.Select(d => AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}Kitchen/Bottle{d.model}.fbx")).ToArray();
        crate.places = Enumerable.Range(0, 12).Select(i => Spot("Place", bottles, -.168f + i % 4 * .112f, .021f, -.112f + i / 4 * .112f)).ToArray();
        return Store(item).GetComponent<SupplyBox>();
    }

    // ------------------------------------------------------------------ the fridges
    /// A glass door that hangs on the right, as one stands before it... seen from inside on the left.
    static Transform GlassDoor(Transform parent, string model, Vector3 hinge, float width, float height, float rim)
    {
        var door = Spot("Door", parent, hinge.x, hinge.y, hinge.z);
        Model("Kitchen/" + model, door);
        var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
        UnityEngine.Object.DestroyImmediate(glass.GetComponent<Collider>());
        glass.name = "Glass";
        glass.transform.SetParent(door, false);
        glass.transform.localPosition = new Vector3(-width / 2, height / 2, 0);
        glass.transform.localScale = new Vector3(width - rim * 2, height - rim * 2, .006f);
        var r = glass.GetComponent<MeshRenderer>();
        r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Materials + "WindowGlass.mat");
        r.shadowCastingMode = ShadowCastingMode.Off;
        return door;
    }

    static Text FridgeName(Transform parent, string words, Vector3 at, int width, int height, int size)
    {
        var label = Paper("Label", parent, at.x, at.y, at.z, width, height);
        label.localRotation = Quaternion.Euler(0, 180, 0);
        return Write("Words", label, words, size, Cream, 0, 0, width, height);
    }

    static Light ColdLight(Transform parent, Vector3 at, float range, float strength)
    {
        var light = Spot("Cold Light", parent, at.x, at.y, at.z).gameObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(.85f, .96f, 1);
        light.range = range;
        light.intensity = strength;
        return light;
    }

    static BottleFridge SmallFridge(Transform root, Supply s, string model, float x)
    {
        // against the stone wall of the bar, beside the till; its front looks at the bartender
        var t = Child(s.displayName + " Fridge", root);
        t.position = new Vector3(x, .06f, 1.155f);
        var f = t.gameObject.AddComponent<BottleFridge>();
        f.supply = s;
        f.glowing = Meshes(Model("Kitchen/MiniFridge" + model, t));
        f.focus = Spot("Focus", t, 0, .6f, .1f);
        f.focusRadius = .36f;
        f.reach = 2.4f;
        f.hand = Spot("Hand", t, 0, .66f, .04f);
        float[] boards = { .1f, .465f };       // as in make_drinks.py
        f.bottles = (from y in boards from i in Enumerable.Range(0, 5)        // two at the back, three before the gaps between them
                     select Model("Kitchen/Bottle" + model, t, i < 2 ? new Vector3(-.062f + i * .124f, y + .001f, -.022f) : new Vector3(-.124f + (i - 2) * .124f, y + .001f, .056f), i * 37).transform).ToArray();
        f.door = GlassDoor(t, "MiniFridgeDoor", new Vector3(.228f, .09f, .123f), .456f, .74f, .026f);
        f.label = FridgeName(t, s.displayName, new Vector3(0, .89f, .118f), 410, 86, s.displayName.Length > 9 ? 50 : 58);
        var body = t.gameObject.AddComponent<BoxCollider>();
        body.center = new Vector3(0, .475f, 0);
        body.size = new Vector3(.46f, .95f, .23f);
        return f;
    }

    static void BigFridges(DrinksBar bar, Supply[] supplies)
    {
        // where the old ones stood
        var t = Child("Big Fridges", bar.transform);
        t.SetPositionAndRotation(new Vector3(11.975f, .06f, 3.89f), Quaternion.Euler(0, 180, 0));
        float[] across = { .945f, .025f, -.945f }, boards = { 1.365f, 1.02f, .675f };
        const float bottom = .295f;
        var rack = bar.store = t.gameObject.AddComponent<SupplyRack>();
        rack.focus = Spot("Focus", t, 0, 1.05f, .25f);
        rack.focusRadius = 1;
        rack.reach = 3;
        Transform Six(int kind, float x, float y, int i) => Model("Kitchen/Six" + BottledDrinks[kind].model, t, new Vector3(x - .175f + i % 2 * .35f, y + .001f, i < 2 ? -.06f : .175f)).transform;
        rack.places = supplies.Select((s, k) => new SupplyRack.Place
        {
            supply = s,
            packs = (k < 3 ? from y in boards from i in Enumerable.Range(0, 4) select Six(k, across[k], y, i)
                           : from x in new[] { across[1], across[0], across[2] } from i in Enumerable.Range(0, 4) select Six(k, x, bottom, i)).ToArray(),
        }).ToArray();
        var cabinets = across.Select((x, k) => Model("Kitchen/DrinksFridge" + BottledDrinks[k].model, t, new Vector3(x, 0, 0))).ToArray();
        rack.glowing = Meshes(cabinets);
        bar.doors = across.Select(x => GlassDoor(t, "DrinksFridgeDoor", new Vector3(x + .423f, .28f, .363f), .846f, 1.44f, .045f)).ToArray();
        bar.labels = across.Select((x, k) => FridgeName(t, supplies[k].displayName, new Vector3(x, 1.86f, .36f), 800, 220, 92))
            .Append(FridgeName(t, supplies[3].displayName, new Vector3(across[1], .23f, .364f), 600, 90, 76)).ToArray();
        foreach (float x in across)
        {
            var body = t.gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(x, 1, 0);
            body.size = new Vector3(.85f, 2, .72f);
            ColdLight(t, new Vector3(x, 1.3f, .2f), 1.3f, .5f);
        }
    }

    // ------------------------------------------------------------------ the shop
    static void DrinksShelf(DrinksBar bar, Supply[] supplies)
    {
        var t = bar.shelf = Child("Drinks Shelf", bar.transform);
        for (int k = 0; k < supplies.Length; k++)
        {
            float side = k % 2 == 0 ? -.26f : .26f, board = k < 2 ? 1.3f : .86f;
            var place = Spot(supplies[k].displayName, t, side, board, 0);
            var shelf = place.gameObject.AddComponent<ShopShelf>();
            shelf.supply = supplies[k];
            shelf.reach = 2.6f;
            shelf.focus = Spot("Focus", place, 0, .12f, .1f);
            shelf.focusRadius = .2f;
            shelf.front = new[] { Model("Kitchen/" + supplies[k].pack.name, place, new Vector3(0, .002f, .06f)).transform };
            shelf.glowing = Meshes(shelf.front.Select(p => p.gameObject).ToArray());
            var sign = Paper("Price", place, 0, -.032f, .226f, 490, 66);
            sign.localRotation = Quaternion.Euler(0, 180, 0);
            Draw("Board", sign, Wood("plank", 26), 0, 0, 490, 66).pixelsPerUnitMultiplier = 2.5f;
            Write("Name", sign, supplies[k].displayName, 42, Cream, -70, 2, 320, 60, TextAnchor.MiddleLeft);
            Write("Money", sign, Euros(supplies[k].price), 44, new Color(1, .84f, .35f), 165, 2, 130, 60, TextAnchor.MiddleRight);
            if (k < 2) Model("Kitchen/" + supplies[k * 2 + 1].pack.name, t, new Vector3(side, .422f, .06f));      // only to look at
        }
        var name = Paper("Drinks", t, 0, 2.09f, .245f, 780, 150);
        name.localRotation = Quaternion.Euler(0, 180, 0);
        Draw("Board", name, Wood("plank", 26), 0, 0, 780, 150);
        Write("Words", name, "Drinks", 76, Cream, 0, 6, 740, 120);
    }
}
