using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// The beach café: a scene of its own, from the models of Tools/make_cafe.py. A boardwalk over the salt marsh and through
/// the sandy pine wood ends at the back of the bar; the deck under the reed roof has round tables and orange chairs,
/// the fast-food cabin has a window with a picture menu.
public static partial class PlayerSceneBuilder
{
    const string CafePath = "Assets/Scenes/BeachCafe.unity", CafeModels = "Cafe/";

    /// The waterline, as shore() in make_cafe.py.
    static float Shore(float z) => -22 + 3 * Mathf.Sin(z / 23) + 2 * Mathf.Sin(z / 57 + 1);

    [MenuItem("Tools/Build Beach Cafe")]
    public static void BuildCafe()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        colliderFolder = Models + "Colliders";
        pieces.Clear();
        Daylight();
        RenderSettings.fogStartDistance = 90;
        RenderSettings.fogEndDistance = 1300;
        RenderSettings.fogColor = new Color(.72f, .84f, .93f);
        var sky = Asset(Materials + "CafeSky.mat", () => new Material(Shader.Find("Skybox/Procedural")));
        sky.SetFloat("_SunSize", .03f);
        sky.SetFloat("_AtmosphereThickness", .75f);
        sky.SetColor("_SkyTint", new Color(.45f, .62f, .9f));
        sky.SetColor("_GroundColor", new Color(.6f, .72f, .8f));
        sky.SetFloat("_Exposure", 1.25f);
        RenderSettings.skybox = sky;

        // ---- land, sea, boardwalk and the café itself
        var world = new GameObject("Beach Cafe").transform;
        Solid(CafeModels + "CafeLand", world, Vector3.zero);
        Solid(CafeModels + "CafePromenade", world, Vector3.zero);
        var cafe = Solid(CafeModels + "CafeBar", world, Vector3.zero);
        foreach (var part in new[] { "CafeSea", "CafeFar" })
        {
            var go = Model(CafeModels + part, world);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) { r.gameObject.isStatic = true; r.shadowCastingMode = ShadowCastingMode.Off; if (part == "CafeSea") r.sharedMaterial = Sea(); }
        }
        foreach (var r in world.GetComponentsInChildren<MeshRenderer>())
        {
            var all = r.sharedMaterials;
            for (int i = 0; i < all.Length; i++)
                if (all[i] && all[i].name is "Sand" or "ForestSand" or "WetSand")
                {
                    var plain = all[i];
                    var m = Asset($"{Materials}Surfaces/Grain Cafe {plain.name}.mat", () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
                    m.SetColor("_BaseColor", plain.GetColor("_BaseColor") * 1.08f);
                    m.SetTexture("_BaseMap", Surface("Grain"));
                    m.SetTextureScale("_BaseMap", new Vector2(.2f, .2f));
                    m.SetFloat("_Smoothness", plain.name == "WetSand" ? .3f : 0);
                    EditorUtility.SetDirty(m);
                    all[i] = m;
                }
            r.sharedMaterials = all;
        }
        // the reed roof is one thin sheet: it throws its shadow from both sides
        foreach (var r in cafe.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.TwoSided;

        // ---- the sandy pine wood on both sides of the boardwalk, and parasols on the beach
        var wood = new GameObject("Pine Wood").transform;
        var rng = new System.Random(4);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var trees = new List<Vector3>();
        for (int tries = 0; trees.Count < 120 && tries < 5000; tries++)
        {
            var p = new Vector3(R(14, 50), 0, (rng.Next(2) * 2 - 1) * R(4.5f, 90));
            if (trees.Any(q => (q - p).sqrMagnitude < 16)) continue;
            trees.Add(p);
            Solid(CafeModels + "Pine" + "ABC"[rng.Next(3)], wood, p, R(0, 360));
        }
        var beach = new GameObject("Beach").transform;
        foreach (float z in new[] { -40f, -32, -24, -16, 16, 24, 32, 40 })
            foreach (float dx in new[] { 4.5f, 11, 18 })
            {
                var t = Child("Parasol", beach);
                t.localPosition = new Vector3(Shore(z) + dx, 0, z + (dx == 11 ? 3 : 0));
                t.localRotation = Quaternion.Euler(0, -90, 0);       // the loungers look at the sea
                Solid(CafeModels + "StrawParasol", t, Vector3.zero, R(0, 90));
                Solid("Lounger", t, new Vector3(-1, 0, .3f));
                Solid("Lounger", t, new Vector3(1, 0, .3f));
            }

        // ---- tables: many more than the sketch, all on the deck west of the bar
        const float deck = .12f;
        var tables = new GameObject("Tables").transform;
        var list = new List<CafeTable>();
        var spots = new List<Vector2>();
        foreach (float x in new[] { -11f, -7.9f, -4.8f, -1.7f })
            foreach (float z in new[] { -7.2f, -4.6f, -2f, .6f, 3.2f, 5.6f })
                if (!(z > 5 && x > -2)) spots.Add(new Vector2(x, z));
        for (int i = 0; i < spots.Count; i++)
        {
            var t = Child($"Table {i + 1}", tables);
            t.localPosition = new Vector3(spots[i].x, deck, spots[i].y);
            var round = Solid(CafeModels + "CafeTable", t, Vector3.zero);
            var table = t.gameObject.AddComponent<CafeTable>();
            table.seats = new[] { -1, 1 }.Select(side =>
            {
                var chair = Solid(CafeModels + "CafeChair", t, new Vector3(side * .78f, 0, 0), -side * 90);
                chair.name = side < 0 ? "Chair west" : "Chair east";
                foreach (var c in chair.GetComponentsInChildren<Transform>()) c.gameObject.isStatic = false;
                chair.AddComponent<Rigidbody>().isKinematic = true;
                var seat = chair.AddComponent<Seat>();
                seat.table = t;
                seat.number = i + 1;
                seat.side = side;
                return seat;
            }).ToArray();
            table.focus = Spot("Focus", t, 0, .8f, 0);
            table.focusRadius = .45f;
            table.reach = 2.4f;
            table.glowing = Meshes(round);
            var paper = Paper("Wants", t, 0, 1.85f, 0, 560, 260);
            Draw("Back", paper, null, 0, 0, 560, 260).color = new Color(1, .98f, .92f, .92f);
            table.label = Write("Text", paper, "", 50, new Color(.25f, .18f, .12f), 0, 0, 540, 250);
            paper.gameObject.SetActive(false);
            list.Add(table);
        }

        // ---- the cabin: cook, fridges, and the picture menu beside the window
        var cabin = new GameObject("Food Cabin").transform;
        Solid("Grill", cabin, new Vector3(-2.2f, deck, 11.3f), 180);
        Solid("Fryer", cabin, new Vector3(-.8f, deck, 11.3f), 180);
        Solid("AssemblyTable", cabin, new Vector3(.8f, deck, 11.3f), 180);
        Solid(MapModels + "SteelFridge", cabin, new Vector3(3.2f, deck, 11.4f), 180);
        var food = new[] { ("Classic Burger", new Color(.93f, .55f, .2f)), ("French Fries", new Color(.95f, .78f, .2f)), ("Fish of the Day", new Color(.3f, .62f, .85f)), ("Big Fish", new Color(.2f, .45f, .75f)) };
        for (int i = 0; i < food.Length; i++)
        {
            var product = Asset_<Product>(food[i].Item1);
            var tile = Paper("Menu " + product.displayName, cabin, -3.3f, 2.06f - i * .3f, 7.87f, 860, 260);
            Draw("Picture", tile, null, 0, 0, 860, 260).color = food[i].Item2;
            Write("Name", tile, $"{product.displayName.ToUpper()}\n<size=60>€{CafeService.Price(product):0.##}</size>", 66, Color.white, 0, 0, 840, 250);
            var station = tile.gameObject.AddComponent<CafeStation>();
            station.product = product;
            station.kitchen = true;
            station.focusRadius = .13f;
            station.reach = 2.6f;
        }
        Write("Title", Paper("Menu Title", cabin, -3.3f, 2.3f, 7.87f, 900, 160), "PICK YOUR FOOD", 72, Color.white, 0, 0, 900, 160);
        var sill = Enumerable.Range(0, 8).Select(i => Spot("Sill " + (i + 1), cabin, -2.25f + i * .74f, 1.045f, 7.95f)).ToArray();

        // ---- the bar: fridges against the cabin, coffee on the back counter, beer and juice by the boardwalk
        var bar = new GameObject("Bar").transform;
        void Station(GameObject model, string product, string drink, string verb, float height = -1, float side = 0)
        {
            var b = model.GetComponentsInChildren<MeshRenderer>().Select(r => r.bounds).Aggregate((p, q) => { p.Encapsulate(q); return p; });
            var s = Child(product, model.transform).gameObject.AddComponent<CafeStation>();
            s.transform.position = new Vector3(b.center.x + side, height < 0 ? b.center.y : height, b.center.z);
            s.product = Asset_<Product>(product);
            s.drink = drink == null ? null : Asset_<Drink>(drink);
            s.verb = verb;
            s.focusRadius = side != 0 || height >= 0 ? .16f : .3f;
            s.reach = 2.3f;
            s.glowing = Meshes(model);
        }
        var cola = Solid(MapModels + "ColaFridge", bar, new Vector3(3.8f, deck, 7.45f), 180);
        Station(cola, "Cunka Cunka", null, "Take", deck + 1.5f);
        Station(cola, "Fentnana", null, "Take", deck + 1.05f);
        Station(cola, "Spunkin", null, "Take", deck + .6f);
        Station(Solid(MapModels + "BottleFridge", bar, new Vector3(4.75f, deck, 7.45f), 180), "Vino", null, "Take");
        Station(Solid(MapModels + "CoffeeMachine", bar, new Vector3(6.15f, .975f, 6.4f), -90), "Espresso", "Espresso Drink", "Make");
        Station(Solid(MapModels + "Keg", bar, new Vector3(6.35f, deck, -4.3f), -90), "Beer", "Beer Drink", "Pour");
        Station(Solid("DrinkMachine", bar, new Vector3(6.35f, deck, -2.6f), -90), "Regular Juice", "Regular Juice Drink", "Pour");

        // ---- guests, and what runs the café
        var service = new GameObject("Cafe Service").AddComponent<CafeService>();
        service.tables = list.ToArray();
        service.sill = sill;
        service.drinks = new[] { "Espresso", "Espresso", "Beer", "Regular Juice", "Cunka Cunka", "Fentnana", "Spunkin", "Vino" }.Select(Asset_<Product>).ToArray();
        service.food = food.Select(f => Asset_<Product>(f.Item1)).ToArray();
        service.ways = new[] { ("Boardwalk", new Vector3(20, deck, 0)), ("Beach north", new Vector3(-9, 0, 30)), ("Beach south", new Vector3(-9, 0, -30)) }
            .Select(w => { var t = Child(w.Item1, service.transform); t.position = w.Item2; return t; }).ToArray();

        UnityEngine.Physics.SyncTransforms();
        var area = new Bounds(new Vector3(12, 1, 0), new Vector3(90, 5, 124));
        var sources = new List<NavMeshBuildSource>();
        UnityEngine.AI.NavMeshBuilder.CollectSources(area, GameLayers.WorldMask, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
        var settings = NavMesh.GetSettingsByID(0);         // like GuestBuilder
        settings.agentRadius = .37f;
        settings.agentHeight = 1.9f;
        settings.agentClimb = .16f;
        settings.agentSlope = 20;
        settings.overrideVoxelSize = true;
        settings.voxelSize = .06f;
        var floor = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(settings, sources, area, Vector3.zero, Quaternion.identity);
        const string floorPath = "Assets/Scenes/BeachCafeFloor.asset";
        AssetDatabase.DeleteAsset(floorPath);
        AssetDatabase.CreateAsset(floor, floorPath);
        service.floor = floor;

        var people = new List<Guest>();
        foreach (var path in Directory.GetFiles(Prefabs + "Guests", "Guest_*.prefab"))
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path.Replace('\\', '/')), service.transform);
            g.name = Path.GetFileNameWithoutExtension(path).Replace("Guest_", "");
            g.transform.position = service.ways[0].position;
            foreach (var c in g.GetComponents<CustomerController>()) Object.DestroyImmediate(c);     // the restaurant's waiter logic; here CafeService decides
            g.SetActive(false);
            people.Add(g.GetComponent<Guest>());
        }
        service.guests = people.ToArray();

        // ---- the screen: money, a note, and the pause card
        var screen = Screen_("Cafe Screen", service.transform, 5).transform;
        var corner = Area("Money", screen, -40, -30, 420, 90, new Vector2(1, 1));
        service.money = Write("Text", corner, "€0.00", 64, new Color(1, .93f, .6f), 0, 0, 420, 90, TextAnchor.MiddleRight, true);
        var top = Area("Note", screen, 0, -40, 1300, 80, new Vector2(.5f, 1));
        service.note = Write("Text", top, "", 40, Color.white, 0, 0, 1300, 80, TextAnchor.MiddleCenter, true);
        var card = Area("Pause", screen, 0, 0, 900, 380);
        service.pause = card.gameObject.AddComponent<CanvasGroup>();
        Draw("Panel", card, Wood("panel"), 0, 0, 900, 380);
        Write("Text", card, "PAUSED\n<size=40>Esc - back to the café\nEnter - main menu</size>", 70, new Color(1, .95f, .82f), 0, 0, 840, 340, TextAnchor.MiddleCenter, true);

        // ---- edges: ankle deep in the sea, the ends of the beach, the marsh beside the boardwalk
        var edge = new GameObject("World edge").transform;
        for (float z = -62; z < 62; z += 4)
        {
            Vector3 a = new Vector3(Shore(z) - 3, 0, z), b = new Vector3(Shore(z + 4) - 3, 0, z + 4);
            Edge(edge, (a + b) / 2, new Vector3(.5f, 8, (b - a).magnitude + .3f), Quaternion.LookRotation(b - a));
        }
        foreach (float z in new[] { -62f, 62 }) Edge(edge, new Vector3(15, 0, z), new Vector3(80, 8, .5f));
        foreach (float s in new[] { -1, 1 })
        {
            Edge(edge, new Vector3(52, 0, s * 31.7f), new Vector3(.5f, 8, 60.6f));
            Edge(edge, new Vector3(95, 0, s * 1.45f), new Vector3(86, 8, .3f));
        }
        Edge(edge, new Vector3(138, 0, 0), new Vector3(.5f, 8, 3));

        Sound(new GameObject("Audio").AddComponent<GameAudio>());
        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath));
        player.transform.position = new Vector3(24, deck, 0);
        player.transform.Find("Motor").localRotation = Quaternion.Euler(0, -90, 0);
        foreach (var c in player.GetComponentsInChildren<Camera>(true)) c.farClipPlane = 2500;
        // no reputation or stock to show here
        foreach (var h in player.GetComponentsInChildren<ReputationHud>(true)) h.gameObject.SetActive(false);
        foreach (var h in player.GetComponentsInChildren<StockHud>(true)) h.gameObject.SetActive(false);

        if (!EditorSceneManager.SaveScene(scene, CafePath)) throw new IOException("Could not save " + CafePath);
        Debug.Log($"REPORT cafe: {list.Count} tables, {people.Count} guests, {trees.Count} pines, {sources.Count} floor sources");
    }

    static T Asset_<T>(string name) where T : Object
    {
        var a = AssetDatabase.LoadAssetAtPath<T>($"Assets/Data/{name}.asset");
        if (!a) throw new FileNotFoundException("Assets/Data/" + name);
        return a;
    }
}
