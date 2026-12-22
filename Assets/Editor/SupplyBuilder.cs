using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// Everything the restaurant uses up: the store room, the shop in the village, the page to order on, and the van that brings it.
public static partial class PlayerSceneBuilder
{
    class Goods
    {
        public Supply buns, patties, cheese, lettuce, tomatoes, ketchup, mayo, fries, oranges, coffee, beer;
        public Supply[] all;
        public SupplyBox box, keg;
        public Carryable basket;
    }

    static Goods goods;

    static string Euros(float price) => "€" + price.ToString("0.##", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------------ what there is
    static void BuildGoods(Menu menu)
    {
        Supply Make(string name, string pack, string icon, float price, Action<Supply> more) => Data_<Supply>("Supply " + name, s =>
        {
            s.displayName = name;
            s.icon = Icon(icon);
            s.pack = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}Kitchen/{pack}.fbx");
            s.price = price;
            more(s);
        });
        Supply Part(string name, string pack, string icon, float price, params Ingredient[] parts) => Make(name, pack, icon, price, s => s.ingredients = parts);
        var g = goods = new Goods();
        g.buns = Make("Burger Buns", "PackBuns", "pack_buns", 10, s => { s.ingredients = new[] { menu.boxes[0], menu.boxes[4] }; s.pieces = 2; });
        g.patties = Part("Patties", "PackPatties", "pack_patties", 18, menu.patty);
        g.cheese = Part("Cheese", "PackCheese", "pack_cheese", 5, menu.boxes[1]);
        g.lettuce = Part("Lettuce", "PackLettuce", "pack_lettuce", 4, menu.boxes[2]);
        g.tomatoes = Part("Tomatoes", "PackTomatoes", "pack_tomatoes", 5, menu.boxes[3]);
        g.ketchup = Part("Ketchup", "PackKetchup", "pack_ketchup", 3, menu.sauces[0]);
        g.mayo = Part("Mayonnaise", "PackMayo", "pack_mayo", 3, menu.sauces[1]);
        g.fries = Make("Frozen Fries", "PackFries", "pack_fries", 12, s => { s.ingredients = new[] { menu.fry }; s.pieces = 18; });
        g.oranges = Make("Oranges", "PackOranges", "pack_oranges", 14, s => s.drink = menu.juice);
        g.coffee = Make("Coffee Beans", "PackCoffee", "pack_coffee", 12, s => s.drink = menu.coffee);
        g.beer = Make("Beer Keg", "PackKeg", "pack_keg", 40, s => { s.drink = menu.beer; s.perPack = 50; s.keg = true; });
        g.all = new[] { g.buns, g.patties, g.cheese, g.lettuce, g.tomatoes, g.ketchup, g.mayo, g.fries, g.oranges, g.coffee, g.beer };

        // ---- the box it travels in
        Carryable Big(Carryable item, Vector3 carry)
        {
            item.bulky = true;
            item.carry = carry;
            item.disposable = false;
            item.returnDelay = 5;
            return item;
        }
        var box = Big(Item("Delivery Box", .28f, .355f, 4), new Vector3(0, -.63f, .62f));
        UnityEngine.Object.DestroyImmediate(box.GetComponentInChildren<MeshCollider>().gameObject);
        var solid = Child("Collider", box.transform, GameLayers.Carryable).gameObject.AddComponent<BoxCollider>();
        solid.center = new Vector3(0, .1775f, 0);
        solid.size = new Vector3(.5f, .355f, .38f);
        solid.sharedMaterial = Physics("Food", .155f);
        box.girth = .25f;
        var carton = Model("Kitchen/Carton", box.visual);
        var b = box.gameObject.AddComponent<SupplyBox>();
        b.flaps = carton.transform.Find("Flaps").gameObject;
        b.flaps.transform.localPosition += Vector3.up * .34f;
        b.glowing = Meshes(carton);
        b.focusRadius = .26f;
        g.box = Store(box).GetComponent<SupplyBox>();

        var keg = Big(Item("Supply Keg", .2f, .57f, 6), new Vector3(0, -.86f, .56f));
        var k = keg.gameObject.AddComponent<SupplyBox>();
        k.glowing = Meshes(Model("Kitchen/PackKeg", keg.visual));
        k.focusRadius = .24f;
        g.keg = Store(keg).GetComponent<SupplyBox>();

        // ---- the basket of the shop
        var basket = Item("Shopping Basket", .2f, .2f, 1);
        basket.disposable = false;
        basket.carry = new Vector3(.36f, -.86f, .56f);
        Model("Kitchen/Basket", basket.visual);
        basket.handle = Spot("Handle", basket.visual, 0, .38f, 0);
        basket.handle.localRotation = Quaternion.Euler(90, 0, 0);
        basket.handleTurn = 0;
        var shopping = basket.gameObject.AddComponent<ShoppingBasket>();
        shopping.places = Enumerable.Range(0, 8).Select(i => i < 6
            ? Spot("Place", basket.visual, -.12f + i % 3 * .12f, .024f, i < 3 ? -.06f : .06f)
            : Spot("Place", basket.visual, i == 6 ? -.07f : .07f, .15f, 0)).ToArray();
        g.basket = Store(basket);
    }

    /// Scenery that may light up.
    static GameObject Fixture(string model, Transform parent, Vector3 position, float yaw = 0)
    {
        var go = Solid(model, parent, position, yaw);
        foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = false;
        return go;
    }

    static Transform At(string name, Transform parent, Vector3 position, float yaw)
    {
        var t = Child(name, parent);
        t.localPosition = position;
        t.localRotation = Quaternion.Euler(0, yaw, 0);
        return t;
    }

    // ------------------------------------------------------------------ the store room
    static void BuildStoreRoom(Transform kitchen, float back, float floor)
    {
        Transform Rack(string name, float x, float y, float yaw, params Supply[] shelves)
        {
            var t = At(name, kitchen, Plan(x, y, floor), yaw);
            var rack = t.gameObject.AddComponent<SupplyRack>();
            rack.glowing = Meshes(Fixture("Restaurant/StoreRack", t, Vector3.zero));
            rack.focus = Spot("Focus", t, 0, 1.0f, .1f);
            rack.focusRadius = .75f;
            rack.reach = 2.6f;
            float[] boards = { 1.32f, .77f, .22f, 1.87f };
            rack.places = shelves.Select((s, n) =>
            {
                var label = Paper("Label", t, 0, boards[n] - .02f, .2455f, 360, 58);
                label.localRotation = Quaternion.Euler(0, 180, 0);
                Draw("Board", label, null, 0, 0, 360, 58).color = new Color(.98f, .96f, .9f);
                Write("Name", label, s.displayName, 34, Ink, 0, 0, 350, 54);
                return new SupplyRack.Place
                {
                    supply = s,
                    packs = Enumerable.Range(0, 10).Select(i =>
                        Model($"Kitchen/{s.pack.name}", t, new Vector3(-.58f + i % 5 * .29f, boards[n], i < 5 ? .105f : -.125f), (i * 37 % 7 - 3) * 1.6f).transform).ToArray(),
                };
            }).ToArray();
            return t;
        }
        Rack("Store Rack 1", 1660, back - 6, 180, goods.buns, goods.patties, goods.cheese);
        Rack("Store Rack 2", 1740, back - 6, 180, goods.lettuce, goods.tomatoes, goods.fries);
        Rack("Store Rack 3", 1798, 290, -90, goods.ketchup, goods.mayo, goods.coffee);
        var spare = Rack("Store Rack 4", 1798, 380, -90, goods.oranges);       // the lower shelves are for whatever comes next
        foreach (var (x, y, yaw) in new[] { (-.42f, .22f, 3f), (.3f, .22f, -4f), (-.1f, .77f, 2f) }) Solid("Kitchen/Carton", spare, new Vector3(x, y, 0), yaw);

        var corner = At("Keg Corner", kitchen, Plan(1792, 498, floor), -90);
        var kegs = corner.gameObject.AddComponent<SupplyRack>();
        kegs.focus = Spot("Focus", corner, 0, .4f, 0);
        kegs.focusRadius = .5f;
        kegs.places = new[]
        {
            new SupplyRack.Place
            {
                supply = goods.beer,
                packs = new[] { (1800f, 470f), (1800f, 491f), (1800f, 512f), (1779f, 470f), (1779f, 491f), (1800f, 533f) }.Select(p =>
                {
                    var t = Model("Kitchen/PackKeg", kitchen, Plan(p.Item1, p.Item2, floor), p.Item2 * 7).transform;
                    var c = t.gameObject.AddComponent<CapsuleCollider>();
                    c.center = Vector3.up * .285f;
                    c.radius = .2f;
                    c.height = .57f;
                    return t;
                }).ToArray(),
            },
        };
        kegs.glowing = Meshes(kegs.places[0].packs[0].gameObject);
    }

    // ------------------------------------------------------------------ the little signs where things are taken
    static void BuildStockTags()
    {
        void Tag(Supply s, Transform at, Vector3 sign, float tilt, float size = 1, Vector2 lid = default, Vector3 lidAt = default)
        {
            var t = Child("Stock " + s.displayName, at);
            var tag = t.gameObject.AddComponent<StockTag>();
            tag.supply = s;
            var paper = Paper("Sign", t, sign.x, sign.y, sign.z, 130, 56);
            paper.localRotation = Quaternion.Euler(tilt, 0, 0);
            paper.localScale *= size;
            tag.sign = paper.gameObject;
            tag.board = Draw("Board", paper, Wood("bar", 15), 0, 0, 130, 56);
            tag.words = Write("Left", paper, "15", 36, Ink, 0, 1, 126, 50);
            if (lid == default) return;
            var cover = Child("Cover", t);
            cover.localPosition = lidAt + Vector3.up * .044f;
            var model = Model("Kitchen/BinLid", cover);
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var plate = Child("Plate", cover);
            model.transform.Find("BinLid").SetParent(plate, true);
            plate.localScale = new Vector3(lid.x, 1, lid.y);
            tag.cover = cover.gameObject;
        }
        var table = UnityEngine.Object.FindAnyObjectByType<AssemblyStation>();
        foreach (var b in table.boxes)
        {
            var s = goods.all.First(g => g.ingredients.Contains(b.ingredient));
            if (b.bottle) Tag(s, b.place, new Vector3(0, .02f, -.085f), 55, .72f);
            else Tag(s, b.place, new Vector3(0, 0, -.175f), 55, .95f, new Vector2(.25f, .29f));
        }
        var grill = UnityEngine.Object.FindAnyObjectByType<CookingStation>();
        Tag(goods.patties, grill.rawBox, new Vector3(0, 0, -.185f), 55, 1, new Vector2(.55f, .31f));
        var fryer = UnityEngine.Object.FindAnyObjectByType<FryerStation>();
        Tag(goods.fries, fryer.bag, new Vector3(0, .03f, -.19f), 55);
        Tag(goods.coffee, UnityEngine.Object.FindAnyObjectByType<CoffeeGrinder>().transform, new Vector3(0, .03f, -.17f), 30);
        foreach (var d in UnityEngine.Object.FindObjectsByType<DrinkStation>(FindObjectsInactive.Exclude))
            if (d.name == "Beer Tap") Tag(goods.beer, d.transform, new Vector3(0, .035f, -.275f), 30);
            else if (d.name == "Drink Station") Tag(goods.oranges, d.transform, new Vector3(0, .035f, -.275f), 30);
    }

    // ------------------------------------------------------------------ the shop
    static void BuildShop(Transform house)
    {
        GameObject Pane(Transform parent, Vector3 at, Vector3 size)
        {
            var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
            glass.name = "Shop Window";
            glass.transform.SetParent(parent, false);
            glass.transform.localPosition = at;
            glass.transform.localScale = size - Vector3.forward * .024f;      // never level with a frame
            glass.GetComponent<MeshRenderer>().sharedMaterial = Glass("WindowGlass", new Color(.82f, .95f, 1, .1f));
            glass.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            return glass;
        }
        var shop = At("Beach Market", null, house.position, house.eulerAngles.y);
        foreach (int q in new[] { -1, 1 }) Pane(shop, new Vector3(q * 2.5f, 1.46f, 3.88f), new Vector3(2.3f, 1.68f, .02f)).isStatic = true;
        var inside = Spot("Inside", shop, 0, .06f, 0);
        var small = Child("Goods", inside);              // only there while somebody is near enough to see them
        shop.gameObject.AddComponent<NearOnly>().things = new[] { small.gameObject };

        // ---- doors that open by themselves
        var door = Spot("Doors", inside, 0, 0, 3.67f).gameObject.AddComponent<SlidingDoor>();
        Transform Half(string name, float x)
        {
            var t = Spot(name, door.transform, x, 0, 0);
            t.gameObject.AddComponent<Rigidbody>().isKinematic = true;
            Fixture("Restaurant/MarketDoor", t, Vector3.zero);
            Pane(t, new Vector3(0, 1.12f, 0), new Vector3(.78f, 2.06f, .012f));
            return t;
        }
        door.left = Half("Left", -.46f);
        door.right = Half("Right", .46f);

        // ---- goods
        void Price(Transform t, Supply s, Vector3 at)
        {
            var sign = Paper("Price", t, at.x, at.y, at.z, 780, 150);
            sign.localRotation = Quaternion.Euler(0, 180, 0);
            sign.SetParent(small, true);
            Draw("Board", sign, Wood("plank", 26), 0, 0, 780, 150);
            Write("Name", sign, s.displayName, 62, Cream, -115, 6, 520, 110, TextAnchor.MiddleLeft);
            Write("Money", sign, Euros(s.price), 70, new Color(1, .84f, .35f), 275, 6, 190, 110, TextAnchor.MiddleRight);
        }
        Transform Pack(Transform t, Supply s, Vector3 at, float yaw = 0)
        {
            var p = Model($"Kitchen/{s.pack.name}", t, at, yaw).transform;
            p.SetParent(small, true);
            return p;
        }
        void Shelf(string model, Supply s, float x, float z, float yaw)
        {
            float odd = (Mathf.RoundToInt((z - .5f) / 1.1f) & 1) * .004f;       // neighbours share no plane, that would flicker
            var t = At(s.displayName, inside, new Vector3(x + odd, odd, z), yaw);
            var shelf = t.gameObject.AddComponent<ShopShelf>();
            shelf.supply = s;
            shelf.reach = 2.6f;
            bool cold = model == "ShopCooler", stand = model == "ShopStand";
            shelf.glowing = Meshes(Fixture("Restaurant/" + model, t, Vector3.zero));
            shelf.focus = Spot("Focus", t, 0, stand ? .9f : 1.05f, .12f);
            shelf.focusRadius = stand ? .42f : .52f;
            if (stand)
            {
                // three rows up the slope
                shelf.front = (from row in new[] { .24f, -.02f, -.28f } from i in Enumerable.Range(0, 4)
                               select Pack(t, s, new Vector3(-.375f + i * .25f, .79f - row * .404f, row), i * 5 - 7)).ToArray();
                foreach (var p in shelf.front) p.rotation = t.rotation * Quaternion.Euler(22, 0, 0) * (Quaternion.Inverse(t.rotation) * p.rotation);
                Price(t, s, new Vector3(0, 1.36f, -.36f));
                var pole = Cylinder("Pole", t);
                pole.localPosition = new Vector3(0, 1.1f, -.375f);
                pole.localScale = new Vector3(.03f, .22f, .03f);
                pole.GetComponent<MeshRenderer>().sharedMaterial = Paint("ShopPole", new Color(.35f, .22f, .13f));
                return;
            }
            shelf.front = (from board in new[] { 1.3f, .86f, .42f } from i in Enumerable.Range(0, 4)
                           select Pack(t, s, new Vector3(-.375f + i * .25f, board, .08f), (i * 3 + (int)(board * 10)) % 5 * 2 - 4)).ToArray();
            Price(t, s, cold ? new Vector3(0, 2.065f, .352f) : new Vector3(0, 2.09f, .245f));
        }
        Shelf("ShopShelf", goods.buns, -3.79f, 1.6f, 90);
        Shelf("ShopShelf", goods.ketchup, -3.79f, .5f, 90);
        Shelf("ShopShelf", goods.mayo, -3.79f, -.6f, 90);
        Shelf("ShopShelf", goods.coffee, -3.79f, -1.7f, 90);
        Shelf("ShopCooler", goods.patties, -2.55f, -3.45f, 0);
        Shelf("ShopCooler", goods.cheese, -1.44f, -3.45f, 0);
        Shelf("ShopCooler", goods.fries, -.33f, -3.45f, 0);
        Shelf("ShopStand", goods.lettuce, -1.6f, -.1f, 0);
        Shelf("ShopStand", goods.tomatoes, -.5f, -.1f, 0);
        Shelf("ShopStand", goods.oranges, .6f, -.1f, 0);
        for (int i = 0; i < 3; i++) Solid("Restaurant/ShopSnacks", inside, new Vector3(-1.6f + i * 1.1f, 0, -.8f), 180);
        Solid("Restaurant/ShopSnacks", inside, new Vector3(3.79f, 0, -1.35f), -90);

        // ---- an empty bay for what comes later
        Solid("Restaurant/ShopShelf", inside, new Vector3(3.786f, .004f, -2.46f), -90);
        var soon = Paper("Soon", inside, 3.56f, 1.5f, -2.46f, 820, 170);
        soon.localRotation = Quaternion.Euler(0, 90, 0);
        soon.SetParent(small, true);
        Draw("Board", soon, Wood("plank", 26), 0, 0, 820, 170);
        Write("Words", soon, "More coming soon", 78, Cream, 0, 6, 790, 130);

        // ---- kegs on two pallets
        var cellar = At(goods.beer.displayName, inside, new Vector3(1.75f, 0, -3.15f), 0);
        var kegs = cellar.gameObject.AddComponent<ShopShelf>();
        kegs.supply = goods.beer;
        kegs.reach = 2.6f;
        kegs.focus = Spot("Focus", cellar, 0, .5f, .1f);
        kegs.focusRadius = .62f;
        var front = new List<Transform>();
        foreach (int q in new[] { -1, 1 })
        {
            Solid("Restaurant/Pallet", cellar, new Vector3(q * .6f, 0, 0));
            foreach (float x in new[] { -.26f, .26f })
            {
                front.Add(Pack(cellar, goods.beer, new Vector3(q * .6f + x, .11f, .22f), x * 90));
                Pack(cellar, goods.beer, new Vector3(q * .6f + x, .11f, -.22f), x * 200);
            }
            Spot("Solid", cellar, q * .6f, .39f, 0).gameObject.AddComponent<BoxCollider>().size = new Vector3(1, .57f, .86f);
        }
        kegs.front = front.ToArray();
        kegs.glowing = front.SelectMany(f => f.GetComponentsInChildren<MeshFilter>()).ToArray();
        Price(cellar, goods.beer, new Vector3(0, 1.35f, -.55f));

        // ---- baskets by the door
        var stack = At("Baskets", inside, new Vector3(-1.62f, 0, 3.25f), 0).gameObject.AddComponent<BasketStack>();
        stack.basket = goods.basket;
        stack.glowing = Enumerable.Range(0, 4).SelectMany(i => Meshes(Model("Kitchen/Basket", stack.transform, new Vector3(0, i * .07f, 0), i * 3 - 4))).ToArray();
        stack.focus = Spot("Focus", stack.transform, 0, .35f, 0);
        stack.focusRadius = .3f;
        var basketWall = stack.gameObject.AddComponent<BoxCollider>();
        basketWall.center = Vector3.up * .22f;
        basketWall.size = new Vector3(.44f, .44f, .3f);

        // ---- the counter: customers on the side of the room, the shopkeeper by the wall
        var counter = At("Shop Counter", inside, new Vector3(2.62f, 0, 1.25f), -90);
        var till = counter.gameObject.AddComponent<ShopTill>();
        till.glowing = Meshes(Fixture("Restaurant/ShopCounter", counter, Vector3.zero));
        till.focus = Spot("Focus", counter, .1f, 1.0f, .1f);
        till.focusRadius = .6f;
        till.reach = 2.6f;
        till.box = goods.box;
        till.keg = goods.keg;
        till.basketPlace = Spot("Basket Place", counter, .12f, .95f, 0);
        till.boxPlace = Spot("Box Place", counter, -.43f, .95f, 0);
        till.kegPlaces = new[] { Spot("Keg Place", counter, -1.42f, 0, .12f), Spot("Keg Place", counter, -1.9f, 0, .12f) };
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

        var keeper = (GameObject)PrefabUtility.InstantiatePrefab(people["Shopkeeper"], inside);
        keeper.name = "Shopkeeper";
        keeper.transform.localPosition = new Vector3(3.5f, 0, 1.2f);
        keeper.transform.localRotation = Quaternion.Euler(0, -90, 0);
        till.keeper = keeper.GetComponent<Shopkeeper>();

        var lamp = Spot("Shop Lamp", inside, 0, 2.35f, .2f).gameObject.AddComponent<Light>();
        lamp.type = LightType.Point;
        lamp.color = new Color(1, .9f, .74f);
        lamp.intensity = 4.5f;
        lamp.range = 7.5f;
        lamp.shadows = LightShadows.None;
        Debug.Log($"REPORT shop: {small.GetComponentsInChildren<MeshRenderer>().Length} renderers of goods");
    }

    // ------------------------------------------------------------------ deliveries
    /// Two pallets against the wall, right of the door to the store room; they have to stand there before the floor for walking is made.
    static void BuildPallets(Transform front)
    {
        var at = At("Delivery Place", front, Plan(1574, 549, Inside), -90);        // faces the bar
        foreach (int q in new[] { -1, 1 }) Solid("Restaurant/Pallet", at, new Vector3(q * .62f, 0, 0));
        Solid("Restaurant/DeliverySign", at, new Vector3(-1.42f, 0, -.2f));
        for (int i = 0; i < 8; i++) Spot("Parcel Place", at, (i < 4 ? -.62f : .62f) + (i % 2 == 0 ? -.27f : .27f), .11f, i % 4 < 2 ? -.215f : .215f);
    }

    static void BuildDelivery(RestaurantManager restaurant)
    {
        var root = new GameObject("Delivery Van");
        root.AddComponent<Rigidbody>().isKinematic = true;
        var van = root.AddComponent<DeliveryVan>();
        // against the order of the ring road's points: so the restaurant is on the right
        van.road = RingRoad.Take(RingRoad.Length - 1).Select(p => Plan(p.x, p.y)).Reverse().ToArray();
        van.stop = new GameObject("Van Stop").transform;
        van.stop.position = Plan(262, 655);
        van.engine = Clip("engine");
        var model = van.model = Child("Model", root.transform);
        Fixture("Restaurant/DeliveryVan", model, Vector3.zero);
        van.wheels = (from x in new[] { -.88f, .88f } from z in new[] { -1.42f, 1.38f } select Spot("Wheel", model, x, .35f, z)).ToArray();
        foreach (var w in van.wheels) Model("Restaurant/VanWheel", w);
        van.doorRight = Spot("Door Right", model, .78f, 0, -2.2475f);
        Model("Restaurant/VanDoor", van.doorRight);
        van.doorLeft = Spot("Door Left", model, -.78f, 0, -2.2475f);
        Model("Restaurant/VanDoor", Child("Mirror", van.doorLeft)).transform.parent.localScale = new Vector3(-1, 1, 1);
        van.load = Spot("Load", root.transform, 0, .6f, -2.0f);

        var wall = Spot("Standing", root.transform, 0, 1, 0);
        var hole = wall.gameObject.AddComponent<NavMeshObstacle>();
        hole.shape = NavMeshObstacleShape.Box;
        hole.size = new Vector3(2, 2, 4.6f);
        hole.carving = true;
        hole.carveOnlyStationary = false;
        wall.gameObject.SetActive(false);
        van.standing = new[] { wall.gameObject };


        var d = restaurant.gameObject.AddComponent<DeliveryManager>();
        d.van = van;

        d.box = goods.box;
        d.keg = goods.keg;
        d.places = GameObject.Find("Delivery Place").GetComponentsInChildren<Transform>().Where(t => t.name == "Parcel Place").ToArray();
    }

    // ------------------------------------------------------------------ the page to order on
    static WebShop BuildWebShop(Transform page)
    {
        Color dark = Ink, grey = Pale, teal = Bar, white = new Color(1, .985f, .94f);
        Image Plain(string name, Transform parent, Color color, float x, float y, float w, float h) { var i = Draw(name, parent, null, x, y, w, h); i.color = color; return i; }
        Button Small(string name, Transform parent, string sprite, string words, float x, float y)
        {
            var b = Press(name, parent, sprite, words, 17, Ink, x, y, 27, 24);
            b.GetComponent<Image>().pixelsPerUnitMultiplier = 3;
            b.GetComponentInChildren<Text>().rectTransform.sizeDelta = new Vector2(27, 22);
            return b;
        }
        var web = page.gameObject.AddComponent<WebShop>();
        web.offers = goods.all.Select((s, i) =>
        {
            float x = -257 + i % 4 * 99, y = 83 - i / 4 * 106;
            var mark = Plain("Mark " + s.displayName, page, new Color(1, .72f, .16f), x, y, 98, 104);
            var card = Plain(s.displayName, page, white, x, y, 92, 98).transform;
            Draw("Icon", card, s.icon, -21, 25, 46, 46).preserveAspect = true;
            Write("Price", card, Euros(s.price), 16, teal, 24, 32, 44, 20);
            Write("Pack", card, "for " + s.perPack, 10, grey, 24, 17, 44, 14).fontStyle = FontStyle.Normal;
            Write("Name", card, s.displayName, 12, dark, 0, -6, 92, 16);
            return new WebShop.Offer
            {
                supply = s,
                stock = Write("Stock", card, "", 11, grey, 0, -19, 92, 14),
                less = Small("Less", card, "button_red", "-", -29, -35),
                count = Write("Count", card, "0", 15, dark, 0, -35, 28, 20),
                more = Small("More", card, "button_gold", "+", 29, -35),
                mark = mark.gameObject,
            };
        }).ToArray();
        // the last field says what is still to come
        var later = Plain("Later", page, new Color(.95f, .87f, .72f), -257 + 3 * 99, 83 - 2 * 106, 92, 98).transform;
        Write("Words", later, "More\ncoming\nsoon", 13, grey, 0, 0, 90, 60);

        var cart = Plain("Cart", page, white, 212, -20, 184, 312).transform;
        Plain("Top", cart, teal, 0, 143, 184, 26);
        Write("Title", cart, "Your order", 15, white, 0, 143, 176, 24);
        web.list = Write("List", cart, "", 12, dark, 0, 46, 164, 154, TextAnchor.UpperLeft);
        Plain("Line", cart, new Color(.8f, .78f, .72f), 0, -39, 164, 2);
        web.sums = Write("Sums", cart, "", 14, dark, 0, -61, 164, 38, TextAnchor.MiddleRight);
        web.order = Press("Order", cart, "button_green", "Order", 18, Cream, 0, -104, 150, 36);
        web.clear = Press("Clear", cart, "button_red", "Empty", 12, Cream, 0, -139, 84, 22);
        web.clear.GetComponent<Image>().pixelsPerUnitMultiplier = 2;
        web.clear.GetComponentInChildren<Text>().rectTransform.sizeDelta = new Vector2(80, 20);
        web.state = Write("State", cart, "", 11, new Color(.82f, .45f, .05f), 0, -79.5f, 176, 14, TextAnchor.MiddleLeft);
        return web;
    }

    // ------------------------------------------------------------------ on the screen
    static void BuildStockHud(Transform hud)
    {
        // only the picture and how many are left; what it is called is said once, when it runs low
        var all = Area("Stock", hud, 24, -144, 66, 400, new Vector2(0, 1));
        var list = all.gameObject.AddComponent<StockHud>();
        list.rows = Enumerable.Range(0, 5).Select(i =>
        {
            var board = Draw("Row", all, Wood("card"), 0, -i * 72, 66, 66, new Vector2(0, 1));
            var r = new StockHud.Row { group = board.gameObject.AddComponent<CanvasGroup>() };
            r.icon = Draw("Icon", board.transform, Icon("pack_buns"), 0, 5, 48, 48);
            r.icon.preserveAspect = true;
            r.badge = Draw("Badge", board.transform, Wood("bar", 15), 17, -21, 38, 25);
            r.left = Write("Left", r.badge.transform, "", 18, Cream, 0, 0, 38, 25);
            return r;
        }).ToArray();
        list.more = Write("More", all, "", 22, Cream, 0, -178, 66, 28, TextAnchor.MiddleCenter, true);
    }

    static void BuildBasketHud(Transform root)
    {
        var r = Area("Basket", root, -24, 40, 290, 120, new Vector2(1, 0));
        var hud = r.gameObject.AddComponent<BasketHud>();
        hud.group = r.gameObject.AddComponent<CanvasGroup>();
        hud.group.blocksRaycasts = false;
        hud.group.alpha = 0;
        hud.board = r;
        var board = Cover("Board", r).gameObject.AddComponent<Image>();
        board.sprite = Wood("plank", 26);
        board.type = Image.Type.Sliced;
        board.raycastTarget = false;
        Text Pin(Text t, float y, float edge)
        {
            var q = t.rectTransform;
            q.anchorMin = q.anchorMax = q.pivot = new Vector2(.5f, edge);
            q.anchoredPosition = new Vector2(0, y);
            return t;
        }
        Pin(Write("Title", r, "In the basket", 21, new Color(1, .84f, .35f), 0, 0, 246, 28, TextAnchor.MiddleLeft), -11, 1);
        hud.lines = Pin(Write("Lines", r, "", 22, Cream, 0, 0, 246, 28, TextAnchor.UpperLeft), -41, 1);
        hud.total = Pin(Write("Total", r, "", 23, Cream, 0, 0, 246, 32, TextAnchor.MiddleRight), 13, 0);
    }
}
