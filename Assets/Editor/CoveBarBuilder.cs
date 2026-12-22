using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// What stands in the bar of the cafe island, and who works there. Called by CafeIslandBuilder.
public static partial class PlayerSceneBuilder
{
    static CoveBar FurnishBar(Transform bar, float floor)
    {
        var b = bar.gameObject.AddComponent<CoveBar>();
        var sources = new List<CoveBar.Source>();
        T Data<T>(string name) where T : UnityEngine.Object => AssetDatabase.LoadAssetAtPath<T>($"Assets/Data/{name}.asset") ?? throw new FileNotFoundException(name);
        float top = floor + 1, back = floor + .935f;
        // one works at everything from its -z side, as in the restaurant
        Transform Place(string name, float x, float y, float z, float yaw) => At(name, bar, new Vector3(x, y, z), yaw);

        // ---- on the bar: juice on the left, beer on the right, the finished drinks between them
        var cups = Place("Cup Stand", -1.6f, top, 5.2f, 0);
        Furniture("Kitchen/CupTray", cups, Vector3.zero).transform.localRotation = Quaternion.Euler(0, 270, 0);
        var juice = Place("Juice Machine", -1.17f, top, 5.2f, 0);
        Furniture("Kitchen/JuiceMachine", juice, Vector3.zero).transform.localScale *= .93f;
        sources.Add(Tap(juice, cups, "Regular Juice", new Vector3(0, .072f, -.102f), .342f, "pour", .0085f, 1));
        var tap = Place("Beer Tap", 1.22f, top, 5.2f, 0);
        Furniture("Kitchen/BeerTap", tap, Vector3.zero);
        var mugs = Place("Mug Stand", 1.6f, top, 5.2f, 0);
        Furniture("Kitchen/MugTray", mugs, Vector3.zero);
        sources.Add(Tap(tap, mugs, "Beer", new Vector3(0, .037f, -.13f), .27f, "pour", .0075f, 1.4f));
        b.pass = Enumerable.Range(0, 4).Select(i => Place("Drink Place " + (i + 1), .16f + i * .22f, top + .012f, 5.26f, 0)).ToArray();
        var mat = Model("Kitchen/BarCloth", bar, new Vector3(-.62f, top, 5.08f), 12);
        mat.name = "Bar Cloth";
        Model("Kitchen/ServiceBell", bar, new Vector3(-.3f, top, 5.3f));
        b.wash = Place("Empty Glasses", .5f, floor + .62f, 4.95f, 0);

        // ---- on the back counter: coffee
        var coffee = Place("Espresso Machine", -1.66f, back + .012f, 2.6f, 180);
        Furniture("Kitchen/EspressoMachine", coffee, Vector3.zero);
        var grinder = Place("Coffee Grinder", -1.2f, back, 2.58f, 180);
        var mill = Furniture("Kitchen/CoffeeGrinder", grinder, Vector3.zero);
        mill.transform.Find("Hopper_Deco").GetComponent<MeshRenderer>().sharedMaterial = Glass("HopperGlass", new Color(.9f, .97f, 1, .14f));
        var small = Place("Coffee Cup Stand", -.82f, back, 2.6f, 180);
        Furniture("Kitchen/CoffeeCupTray", small, Vector3.zero);
        sources.Add(Tap(coffee, small, "Espresso", new Vector3(0, .074f, -.13f), .228f, "brew", .0042f, 1.4f));
        // wine and lemonade on the shelf above
        var bottles = new[] { "Vino", "Vino", "Vino", "Cunka", "Fentnana", "Spunkin", "Cunka", "Fentnana" };
        for (int i = 0; i < bottles.Length; i++) Model("Kitchen/Bottle" + bottles[i], bar, new Vector3(-2.08f + i * .19f, floor + 1.566f, 2.33f), i * 41);

        // ---- the two fridges, full
        Transform Fridge(string model, float x, string low)
        {
            var t = At("Fridge " + model, bar, new Vector3(x, floor, 2.62f), 0);
            Model("Kitchen/DrinksFridge" + model, t);
            foreach (float y in new[] { 1.365f, 1.02f, .675f, .295f })
                for (int i = 0; i < 4; i++) Model("Kitchen/Six" + (y < .5f ? low : model), t, new Vector3(-.175f + i % 2 * .35f, y + .001f, i < 2 ? -.06f : .175f));
            var body = t.gameObject.AddComponent<BoxCollider>();
            body.center = new Vector3(0, 1, 0);
            body.size = new Vector3(.85f, 2, .72f);
            ColdLight(t, new Vector3(0, 1.3f, .2f), 1.3f, .5f);
            return GlassDoor(t, "DrinksFridgeDoor", new Vector3(.423f, .28f, .363f), .846f, 1.44f, .045f);
        }
        foreach (var (model, name, low, lowName, x) in new[] { ("Cunka", "Cunka Cunka", "Spunkin", "Spunkin", .41f), ("Fentnana", "Fentnana", "Vino", "Vino", 1.35f) })
        {
            var door = Fridge(model, x, low);
            var stand = Place(name + " Stand", x, floor, 2.62f, 180);
            foreach (var (what, y) in new[] { (name, 1.05f), (lowName, .45f) })
                sources.Add(new CoveBar.Source { product = Data<Product>(what), stand = stand, slot = Spot("Bottles", stand, 0, y, -.3f), back = -.9f, door = door, chance = 1 });
        }

        // ---- a spare keg and empties in the corner
        Solid(MapModels + "Keg", bar, new Vector3(-1.93f, floor, 3.35f), 90);
        foreach (var (crate, level, yaw) in new[] { ("CrateRed", 0, 90f), ("CrateTeal", 1, 87f) }) Solid("Kitchen/" + crate, bar, new Vector3(-1.96f, floor + level * .25f, 3.95f), yaw);

        // ---- the board by the steps
        var sign = At("Cove Bar Board", bar, new Vector3(2.7f, 0, 14.2f), 8);
        Solid(MapModels + "BeachSign", sign, Vector3.zero);
        var paper = Paper("Sign", sign, 0, 1.2f, .032f, 1500, 1020);
        paper.localRotation = Quaternion.Euler(0, 180, 0);
        var gold = new Color(1, .84f, .35f);
        Draw("Board", paper, Wood("plank", 26), 0, 0, 1500, 1020);
        Write("Name", paper, "COVE BAR", 190, Cream, 0, 320, 1400, 230);
        Write("Drinks", paper, "Coffee, beer, juice, wine", 96, Cream, 0, 130, 1400, 130);
        Write("Money", paper, $"Brings {Whole(b.income)} a day", 96, Cream, 0, -30, 1400, 130);
        Write("Staff", paper, $"Staff {Whole(b.wage)} + {Whole(b.wage)} a day", 96, Cream, 0, -170, 1400, 130);
        b.state = Write("State", paper, $"FOR SALE: {Whole(b.price)}", 124, gold, 0, -350, 1400, 160);
        b.sources = sources.ToArray();
        return b;

        string Whole(float money) => BeachClub.Whole(money);

        CoveBar.Source Tap(Transform machine, Transform stack, string product, Vector3 slot, float height, string sound, float thick, float chance)
        {
            var s = new CoveBar.Source
            {
                product = Data<Product>(product), drink = Data<Drink>(product + " Drink"), cups = stack, stand = machine, chance = chance, thickness = thick,
                slot = Spot("Cup Place", machine, slot.x, slot.y, slot.z), tap = Spot("Tap", machine, 0, height, slot.z), sound = Clip(sound),
            };
            s.stream = Cylinder("Stream", bar);
            return s;
        }
    }

    /// The bartender and the waiter of the restaurant have relatives here: the same work clothes, other colours.
    static void EmployBar(CoveBar b, Transform bar, float floor)
    {
        T Hire<T>(string name, string title, float hue, Vector3 at, float yaw) where T : StaffAI
        {
            var person = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}Guests/{name}.prefab"), bar);
            PrefabUtility.UnpackPrefabInstance(person, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            person.name = title;
            person.transform.localPosition = at;
            person.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var old = person.GetComponent<StaffAI>();
            float above = old.above;
            UnityEngine.Object.DestroyImmediate(old);
            var ai = person.AddComponent<T>();
            ai.above = above;
            ai.idleSpot = At(title + " Idle Place", bar, at, yaw);
            foreach (var r in person.GetComponentsInChildren<SkinnedMeshRenderer>()) r.sharedMaterial = Recoloured(r.sharedMaterial, title, hue);
            person.SetActive(false);
            return ai;
        }
        b.bartender = Hire<CoveBartender>("Bartender", "Cove Bartender", .42f, new Vector3(-.1f, floor, 4.15f), 0);
        b.bartender.bar = b;
        b.bartender.walkSpeed = 1.1f;
        b.bartender.handTime = new Vector2(.4f, .6f);
        var guest = b.bartender.GetComponent<Guest>();
        var offer = b.bartender.gameObject.AddComponent<CoveOffer>();
        offer.bar = b;
        offer.focus = guest.chest;
        offer.focusRadius = .5f;
        offer.reach = 3.4f;

        b.waiter = Hire<CoveWaiter>("Waiter", "Cove Waiter", .55f, new Vector3(1.35f, floor, 6), 0);
        b.waiter.bar = b;
        b.waiter.walkSpeed = 1.2f;
        b.waiter.handTime = new Vector2(.4f, .55f);
        var tray = b.waiter.tray = Child("Serving Tray", b.waiter.transform).gameObject.AddComponent<HandTray>();
        Model("Player/ServingTray", tray.transform);
    }

    /// The small picture with the colours of all people, turned round the colour wheel; greys, black and white stay.
    static Material Recoloured(Material from, string name, float hue)
    {
        var old = (Texture2D)from.GetTexture("_BaseMap");
        var pixels = old.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
        {
            Color.RGBToHSV(pixels[i], out float h, out float s, out float v);
            if (s < .12f) continue;
            Color c = Color.HSVToRGB(Mathf.Repeat(h + hue, 1), s, v);
            c.a = pixels[i].a / 255f;
            pixels[i] = c;
        }
        var palette = Asset(Materials + name + " Palette.asset", () => new Texture2D(old.width, old.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
        palette.SetPixels32(pixels);
        palette.Apply();
        EditorUtility.SetDirty(palette);
        var m = Asset(Materials + name + ".mat", () => new Material(from));
        m.CopyPropertiesFromMaterial(from);
        m.SetTexture("_BaseMap", palette);
        EditorUtility.SetDirty(m);
        return m;
    }
}
