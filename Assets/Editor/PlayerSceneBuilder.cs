using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Builds the waiter, the food prefabs and a small beach to try them on.
public static partial class PlayerSceneBuilder
{
    const string Models = "Assets/Models/", Prefabs = "Assets/Prefabs/", Materials = "Assets/Materials/";
    const string PlayerPath = Prefabs + "Player/Waiter Player.prefab";
    const string ScenePath = "Assets/Scenes/WaiterTest.unity";

    [MenuItem("Tools/Beach Restaurant/Rebuild waiter and test scene")]
    static void FromMenu()
    {
        if (EditorUtility.DisplayDialog("Rebuild", "This replaces the waiter and food prefabs and the WaiterTest scene. Manual changes to them are lost.", "Rebuild", "Cancel")
            && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Build();
    }

    public static void Run()
    {
        try { Build(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void Build()
    {
        foreach (var d in new[] { Prefabs + "Player", Prefabs + "Food", Prefabs + "Broken", "Assets/Scenes", "Assets/Materials" }) Directory.CreateDirectory(d);
        AssetDatabase.Refresh();
        NameLayers();
        var urp = (UniversalRenderPipelineAsset)GraphicsSettings.defaultRenderPipeline;
        urp.shadowDistance = 35;
        urp.shadowCascadeCount = 4;
        urp.mainLightShadowmapResolution = 4096;
        EditorUtility.SetDirty(urp);

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var food = Physics("Food", .155f);   // flat contacts hold about twice this, so sliding starts near 18 degrees
        var burger = Food("Burger", .155f, .26f, .35f, food);
        var cola = Food("Cola", .08f, .27f, .45f, food);
        var fries = Food("Fries", .085f, .25f, .2f, food);
        BuildPlayer();
        BuildScene(burger, cola, fries);
        AssetDatabase.SaveAssets();
        var disc = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "Food/Burger.prefab").GetComponentInChildren<MeshCollider>();
        Debug.Log($"REPORT player scene built, burger collider {Vector3.Scale(disc.sharedMesh.bounds.size, disc.transform.localScale)}");
    }

    static void NameLayers()
    {
        var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tags.FindProperty("layers");
        layers.GetArrayElementAtIndex(GameLayers.Player).stringValue = "Player";
        layers.GetArrayElementAtIndex(GameLayers.Tray).stringValue = "Tray";
        layers.GetArrayElementAtIndex(GameLayers.Carryable).stringValue = "Carryable";
        layers.GetArrayElementAtIndex(GameLayers.OnTray).stringValue = "On Tray";
        layers.GetArrayElementAtIndex(GameLayers.Debris).stringValue = "Debris";
        tags.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ assets
    static T Asset<T>(string path, Func<T> make) where T : UnityEngine.Object
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!a) { a = make(); AssetDatabase.CreateAsset(a, path); }
        return a;
    }

    static PhysicsMaterial Physics(string name, float friction, PhysicsMaterialCombine combine = PhysicsMaterialCombine.Average)
    {
        var m = Asset(Materials + name + ".physicMaterial", () => new PhysicsMaterial(name));
        m.staticFriction = friction * 1.1f;
        m.dynamicFriction = friction;
        m.bounciness = .05f;
        m.frictionCombine = combine;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Paint(string name, Color color, string shader = "Lit", float smooth = 0)
    {
        var m = Asset(Materials + name + ".mat", () => new Material(Shader.Find("Universal Render Pipeline/" + shader)));
        m.SetColor("_BaseColor", color);
        if (shader == "Lit") m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Model(string name, Transform parent, Vector3 position = default, float yaw = 0)
    {
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Models + name + ".fbx");
        if (!source) throw new FileNotFoundException(Models + name + ".fbx");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(source, parent);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        return go;
    }

    static Transform Child(string name, Transform parent, int layer = 0)
    {
        var t = new GameObject(name) { layer = layer }.transform;
        t.SetParent(parent, false);
        return t;
    }

    static MeshCollider Disc(Transform parent, float radius, float bottom, float top, PhysicsMaterial material, int layer)
    {
        var t = Child("Collider", parent, layer);
        t.localPosition = Vector3.up * (bottom + top) / 2;
        var cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
        Vector3 half = cylinder.bounds.extents;
        t.localScale = new Vector3(radius / half.x, (top - bottom) / 2 / half.y, radius / half.z);
        var c = t.gameObject.AddComponent<MeshCollider>();
        c.sharedMesh = cylinder;
        c.convex = true;
        c.sharedMaterial = material;
        return c;
    }

    static GameObject Food(string name, float radius, float height, float mass, PhysicsMaterial material)
    {
        var root = new GameObject(name) { layer = GameLayers.Carryable };
        var rb = root.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.linearDamping = .05f;
        rb.angularDamping = .6f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.solverIterations = 14;
        Disc(root.transform, radius, 0, height, material, GameLayers.Carryable);
        var item = root.AddComponent<Carryable>();
        item.displayName = name;
        item.radius = radius;
        item.height = height;
        item.broken = Broken(name);
        item.visual = Child("Visual", root.transform);
        Model(name, item.visual);
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}Food/{name}.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    /// The same food in loose pieces, each with its own body.
    static Debris Broken(string name)
    {
        var root = Model("Broken/Broken" + name, null);
        PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        var crumbs = Physics("Crumbs", .45f);
        foreach (var f in root.GetComponentsInChildren<MeshFilter>())
        {
            f.gameObject.layer = GameLayers.Debris;
            var c = f.gameObject.AddComponent<MeshCollider>();
            c.sharedMesh = f.sharedMesh;
            c.convex = true;
            c.sharedMaterial = crumbs;
            var rb = f.gameObject.AddComponent<Rigidbody>();
            rb.mass = .05f;
            rb.linearDamping = .25f;
            rb.angularDamping = 1.2f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        }
        var debris = root.AddComponent<Debris>();
        debris.scatter = name == "Burger" ? 1.6f : 1;
        if (name == "Cola")
        {
            debris.puddle = Child("Puddle", root.transform);
            debris.puddle.gameObject.AddComponent<MeshFilter>().sharedMesh = Asset(Models + "Broken/Puddle.asset", Blob);
            var r = debris.puddle.gameObject.AddComponent<MeshRenderer>();
            r.sharedMaterial = Paint("ColaPuddle", new Color(.3f, .11f, .05f), "Lit", .3f);
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}Broken/Broken {name}.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        return prefab.GetComponent<Debris>();
    }

    /// An uneven, flat-sided puddle.
    static Mesh Blob()
    {
        float[] r = { .86f, .93f, .95f, .88f, .8f, .78f, .85f, .97f, 1.04f, 1, .9f, .82f, .8f, .87f, .92f, .88f, .8f, .76f, .79f, .83f };
        var v = new Vector3[r.Length + 1];
        var tri = new int[r.Length * 3];
        for (int i = 0; i < r.Length; i++)
        {
            float a = i * Mathf.PI * 2 / r.Length;
            v[i + 1] = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * r[i];
            new[] { 0, i + 1, (i + 1) % r.Length + 1 }.CopyTo(tri, i * 3);
        }
        var m = new Mesh { name = "Puddle", vertices = v, triangles = tri };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static Mesh Ring()
    {
        const int n = 40;
        var v = new Vector3[n * 2];
        var tri = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2 / n;
            var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
            v[i * 2] = d * .9f;
            v[i * 2 + 1] = d;
            int p = i * 2, q = (i + 1) % n * 2;
            new[] { p, p + 1, q + 1, p, q + 1, q }.CopyTo(tri, i * 6);
        }
        var m = new Mesh { name = "Ring", vertices = v, triangles = tri };
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    // ------------------------------------------------------------------ player
    static void BuildPlayer()
    {
        var rig = new GameObject("Waiter Player").transform;

        var motorT = Child("Motor", rig, GameLayers.Player);
        var rb = motorT.gameObject.AddComponent<Rigidbody>();
        rb.mass = 70;
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        var capsule = motorT.gameObject.AddComponent<CapsuleCollider>();
        capsule.radius = .3f;
        capsule.height = 1.5f;
        capsule.center = Vector3.up * 1.03f;    // bottom sits above step height
        capsule.sharedMaterial = Physics("Player", 0, PhysicsMaterialCombine.Minimum);
        var input = motorT.gameObject.AddComponent<WaiterInput>();
        var motor = motorT.gameObject.AddComponent<WaiterMotor>();
        var grab = motorT.gameObject.AddComponent<WaiterGrab>();

        var control = motorT.gameObject.AddComponent<WaiterTrayControl>();

        var camT = Child("Camera", rig);
        camT.gameObject.tag = "MainCamera";
        camT.localPosition = new Vector3(0, 1.62f, .1f);
        var cam = camT.gameObject.AddComponent<Camera>();
        cam.nearClipPlane = .04f;
        cam.farClipPlane = 150;
        cam.fieldOfView = 68;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.52f, .81f, .94f);
        camT.gameObject.AddComponent<AudioListener>();
        var look = camT.gameObject.AddComponent<WaiterCamera>();
        look.motor = motor;
        look.input = input;

        var tray0 = new Vector3(.3f, 1.04f, .7f);
        var trayT = Child("Tray", rig, GameLayers.Tray);
        trayT.localPosition = tray0;
        var trayBody = trayT.gameObject.AddComponent<Rigidbody>();
        trayBody.isKinematic = true;
        trayBody.interpolation = RigidbodyInterpolation.Interpolate;
        var tray = trayT.gameObject.AddComponent<ServingTray>();
        tray.motor = motor;
        tray.input = input;
        Model("Player/ServingTray", trayT);
        var grip = Physics("Tray", .155f);
        Disc(trayT, .344f, -.05f, tray.surfaceHeight, grip, GameLayers.Tray);
        for (int i = 0; i < 20; i++)    // the rim is a shallow ramp: it slows a sliding item but does not cage it
        {
            var r = Child("Rim", trayT, GameLayers.Tray);
            r.localRotation = Quaternion.Euler(0, i * 18, 0);
            r.localPosition = r.localRotation * new Vector3(0, .0065f, .354f);
            r.localRotation *= Quaternion.Euler(-10, 0, 0);
            var box = r.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(.116f, .022f, .054f);
            box.sharedMaterial = grip;
        }

        var bumper = Disc(trayT, .375f, -.04f, .1f, grip, GameLayers.Tray);
        bumper.name = "Bumper";
        bumper.isTrigger = true;    // only used to measure against the scenery, the food never touches it
        tray.bumper = bumper;

        var body = Model("Player/Waiter_FP", rig);
        body.name = "Body";
        // the torso alone casts no shadow: the full character below does, head included
        body.transform.Find("Body").GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        var pose = body.AddComponent<WaiterBody>();
        pose.motor = motor;
        pose.tray = tray;
        pose.grab = grab;
        pose.view = camT;
        var shadow = Model("Characters/Waiter", rig);
        shadow.name = "Shadow";
        foreach (var r in shadow.GetComponentsInChildren<MeshRenderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            if (r.name.Contains("_Arm") || r.name.Contains("_Leg")) r.enabled = false;
        }
        pose.shadowBody = shadow.transform;

        control.tray = tray;
        control.view = camT;
        control.marker = Marker("Tray Marker", rig);

        grab.view = camT;
        grab.tray = tray;
        grab.marker = Marker("Place Marker", rig);
        BuildPuffs(rig, "Sand Puffs", Paint("SandPuff", new Color(.96f, .87f, .64f)), false);
        BuildPuffs(rig, "Cola Drops", Paint("ColaPuddle", new Color(.3f, .11f, .05f), "Lit", .3f), true);
        var interactor = motorT.gameObject.AddComponent<PlayerInteractor>();
        motorT.gameObject.AddComponent<PlayerRoles>();
        interactor.view = camT;
        interactor.tray = tray;
        interactor.glow = Glow("Highlight", new Color(1, .84f, .35f, .5f), .16f);
        look.tray = tray;
        look.hideWhenFocused = new[] { body.transform, trayT };
        BuildHud(rig, interactor, control);
        PrefabUtility.SaveAsPrefabAsset(rig.gameObject, PlayerPath);
        UnityEngine.Object.DestroyImmediate(rig.gameObject);
    }

    static Renderer Marker(string name, Transform rig)
    {
        var t = Child(name, rig);
        t.gameObject.AddComponent<MeshFilter>().sharedMesh = Asset(Models + "Player/Ring.asset", Ring);
        var ring = t.gameObject.AddComponent<MeshRenderer>();
        ring.sharedMaterial = Paint("PlaceMarker", Color.white, "Unlit");
        ring.shadowCastingMode = ShadowCastingMode.Off;
        ring.enabled = false;
        return ring;
    }

    static void BuildPuffs(Transform rig, string name, Material material, bool liquid)
    {
        var t = Child(name, rig);
        var ps = t.gameObject.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = liquid ? 1 : .45f;
        main.startRotation3D = true;
        main.maxParticles = 200;
        var emission = ps.emission;
        emission.enabled = false;
        var shape = ps.shape;
        shape.enabled = false;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, .6f), new Keyframe(.25f, 1), new Keyframe(1, 0)));
        var r = t.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Mesh;
        r.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        t.gameObject.AddComponent<Puffs>().liquid = liquid;
    }

    // ------------------------------------------------------------------ scene
    static GameObject Solid(string name, Transform parent, Vector3 position, float yaw = 0)
    {
        var go = Model(name, parent, position, yaw);
        foreach (var f in go.GetComponentsInChildren<MeshFilter>())
        {
            // trimmings have no collider; a few stick out so far that the tray has to know about them
            bool trimming = f.name.EndsWith("_Deco"), only = f.name is "WorkTable_Deco" or "Sink_Deco" or "CashRegister_Deco" or "DeliverySign_Deco" or "CupTray_Deco" or "MugTray_Deco" or "CoffeeCupTray_Deco";
            if (trimming && !only) continue;
            var on = only ? Child("For the tray", f.transform, GameLayers.TrayOnly).gameObject : f.gameObject;
            foreach (var (mesh, convex) in Pieces(name, f.sharedMesh))
            {
                var c = on.AddComponent<MeshCollider>();
                c.convex = convex;
                c.sharedMesh = mesh;
            }
        }
        // nobody walks through leaves, and the tray doesn't either
        BoxCollider Leaves(Vector3 middle, Vector3 size)
        {
            var c = go.AddComponent<BoxCollider>();
            c.center = middle;
            c.size = size;
            return c;
        }
        switch (Path.GetFileName(name))
        {
            case "Hedge": Leaves(new Vector3(0, .6f, 0), new Vector3(2.1f, 1.2f, .82f)); break;
            case "Terrace":
                Leaves(Plan(1247, 1160, .71f), new Vector3(17.3f, 1.42f, .86f));
                // the curtains hang together next to each post
                foreach (var line in new[] { new[] { (483, 345), (477, 478), (470, 612) }, new[] { (465, 790), (459, 910), (454, 1030), (448, 1150) } })
                    for (int i = 0; i < line.Length; i++)
                        foreach (int to in new[] { i - 1, i + 1 })
                        {
                            if (to < 0 || to >= line.Length) continue;
                            Vector3 post = Plan(line[i].Item1, line[i].Item2), along = (Plan(line[to].Item1, line[to].Item2) - post).normalized;
                            var t = Child("Curtain", go.transform);
                            t.SetPositionAndRotation(post + along * .31f + Vector3.up * 1.2f, Quaternion.LookRotation(along));
                            t.gameObject.AddComponent<BoxCollider>().size = new Vector3(.18f, 2, .5f);
                        }
                // the lattice toward the parking; nobody gets past the planks below it, but the tray would go through
                var lattice = new[] { Plan(490, 316), Plan(610, 312), Plan(730, 308), Plan(838, 305) };
                for (int i = 0; i + 1 < lattice.Length; i++)
                {
                    var t = Child("Lattice", go.transform, GameLayers.TrayOnly);
                    t.SetPositionAndRotation((lattice[i] + lattice[i + 1]) / 2 + Vector3.up * 1.66f, Quaternion.LookRotation(lattice[i + 1] - lattice[i]));
                    t.gameObject.AddComponent<BoxCollider>().size = new Vector3(.09f, 2.12f, (lattice[i + 1] - lattice[i]).magnitude);
                }
                break;
            case "BottleFridge" or "ColaFridge" or "SteelFridge":
                // the doors are shut
                var all = go.GetComponentsInChildren<MeshRenderer>().Select(r => r.bounds).Aggregate((p, q) => { p.Encapsulate(q); return p; });
                Leaves(go.transform.InverseTransformPoint(all.center), all.size);
                break;
            case "Bush" or "Oleander" or "Cypress":
                var b = go.GetComponentsInChildren<MeshRenderer>().Select(r => r.bounds).Aggregate((p, q) => { p.Encapsulate(q); return p; });
                var round = go.AddComponent<CapsuleCollider>();
                round.radius = Mathf.Min(b.extents.x, b.extents.z) * (name.EndsWith("Cypress") ? .72f : .74f);
                round.height = b.max.y - go.transform.position.y - .06f;
                round.center = Vector3.up * round.height / 2;
                break;
        }
        foreach (var t in go.GetComponentsInChildren<Transform>()) t.gameObject.isStatic = !t.name.EndsWith("_Door");      // house doors open
        return go;
    }

    static string colliderFolder = Models + "Colliders";
    static readonly Dictionary<Mesh, List<(Mesh, bool)>> pieces = new Dictionary<Mesh, List<(Mesh, bool)>>();

    /// Splits a model into its separate parts (post, plank, leg...) so each can be a filled, solid collider.
    /// A part that is not convex keeps its exact surface, or openings in it would be filled in.
    static List<(Mesh, bool)> Pieces(string model, Mesh source)
    {
        if (pieces.TryGetValue(source, out var done) && done.All(p => p.Item1)) return done;
        var points = new List<Vector3>();
        var index = new Dictionary<Vector3Int, int>();
        var weld = source.vertices.Select(v =>
        {
            var key = Vector3Int.RoundToInt(v * 5000);
            if (!index.TryGetValue(key, out int i)) { index[key] = i = points.Count; points.Add(v); }
            return i;
        }).ToArray();
        var parent = Enumerable.Range(0, points.Count).ToArray();
        int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
        var tris = source.triangles.Select(i => weld[i]).ToArray();
        for (int t = 0; t < tris.Length; t += 3) { parent[Root(tris[t + 1])] = Root(tris[t]); parent[Root(tris[t + 2])] = Root(tris[t]); }

        Directory.CreateDirectory(colliderFolder);
        string path = $"{colliderFolder}/{model.Replace((char)47, (char)95)}_{source.name}.asset";
        AssetDatabase.DeleteAsset(path);
        var list = new List<(Mesh, bool)>();
        string hollow = "";
        foreach (var part in Enumerable.Range(0, tris.Length / 3).GroupBy(t => Root(tris[t * 3])))
        {
            var map = new Dictionary<int, int>();
            var v = new List<Vector3>();
            var tri = part.SelectMany(t => new[] { tris[t * 3], tris[t * 3 + 1], tris[t * 3 + 2] }).Select(i =>
            {
                if (!map.TryGetValue(i, out int n)) { map[i] = n = v.Count; v.Add(points[i]); }
                return n;
            }).ToArray();
            var m = new Mesh { name = $"{source.name} {list.Count}", vertices = v.ToArray(), triangles = tri };
            m.RecalculateBounds();
            m.RecalculateNormals();
            Vector3 size = m.bounds.size;
            if (Mathf.Max(size.x, size.y, size.z) < .05f) continue;    // screws and crumbs
            float above = 0, below = 0;
            for (int t = 0; t < tri.Length; t += 3)
            {
                Vector3 n = Vector3.Cross(v[tri[t + 1]] - v[tri[t]], v[tri[t + 2]] - v[tri[t]]).normalized;
                foreach (var p in v) { float d = Vector3.Dot(p - v[tri[t]], n); above = Mathf.Max(above, d); below = Mathf.Max(below, -d); }
            }
            bool convex = above < .03f && below > .004f;
            if (!convex) hollow += $" {size.x:F2}x{size.y:F2}x{size.z:F2}";
            if (list.Count == 0) AssetDatabase.CreateAsset(m, path); else AssetDatabase.AddObjectToAsset(m, path);
            list.Add((m, convex));
        }
        Debug.Log($"REPORT colliders {model}: {list.Count(p => p.Item2)} solid, {list.Count(p => !p.Item2)} exact{hollow}");
        return pieces[source] = list;
    }

    static void Slab(string name, Transform parent, Vector3 position, Vector3 scale, Material material, bool solid)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        go.isStatic = true;
        if (!solid) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    static void BuildScene(GameObject burger, GameObject cola, GameObject fries)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.35f;
        sun.color = new Color(1, .94f, .82f);
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .8f;
        sun.transform.rotation = Quaternion.Euler(47, 215, 0);
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.55f, .68f, .8f);
        RenderSettings.ambientEquatorColor = new Color(.6f, .6f, .56f);
        RenderSettings.ambientGroundColor = new Color(.52f, .43f, .3f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(.62f, .85f, .94f);
        RenderSettings.fogStartDistance = 30;
        RenderSettings.fogEndDistance = 110;

        var ground = new GameObject("Ground").transform;
        Slab("Sand", ground, new Vector3(0, -.5f, 0), new Vector3(160, 1, 34), Paint("BeachSand", new Color(.9f, .77f, .52f)), true);
        Slab("Wet sand", ground, new Vector3(0, -.53f, 18.5f), new Vector3(160, 1, 4), Paint("WetSand", new Color(.72f, .58f, .38f), "Lit", .35f), true);
        Slab("Foam", ground, new Vector3(0, -.545f, 21), new Vector3(160, 1, 1.2f), Paint("Foam", new Color(.95f, .98f, .97f)), true);
        Slab("Sea", ground, new Vector3(0, -.56f, 71), new Vector3(220, 1, 100), Paint("Sea", new Color(.13f, .62f, .68f), "Lit", .6f), true);

        var kitchen = new GameObject("Kitchen").transform;
        Solid("Shack", kitchen, new Vector3(0, 0, -6));
        const float floor = .115f;
        Solid("Grill", kitchen, new Vector3(-2.9f, floor, -7.95f));
        Solid("Fryer", kitchen, new Vector3(-1.6f, floor, -7.95f));
        Solid("AssemblyTable", kitchen, new Vector3(-.1f, floor, -7.95f));
        Solid("DrinkMachine", kitchen, new Vector3(1.5f, floor, -7.95f));
        Solid("Trash", kitchen, new Vector3(3.2f, floor, -7.9f));
        Solid("Counter", kitchen, new Vector3(-1.75f, floor, -4.1f));
        Solid("Counter", kitchen, new Vector3(.36f, floor, -4.1f));

        var seating = new GameObject("Seating").transform;
        Vector3[] tables = { new Vector3(-4.2f, 0, 1.2f), new Vector3(.4f, 0, 3.4f), new Vector3(4.8f, 0, .8f) };
        for (int i = 0; i < tables.Length; i++)
        {
            Solid("Table", seating, tables[i]);
            for (int k = 0; k < 3; k++)
            {
                float a = (k * 120 + 40 + i * 25) * Mathf.Deg2Rad;
                Solid("Stool", seating, tables[i] + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * 1.02f, k * 33);
            }
            Solid("Umbrella", seating, tables[i] + new Vector3(i == 1 ? 1.15f : i - 1, 0, i == 1 ? .3f : 1.05f), i * 20);
        }

        var scenery = new GameObject("Scenery").transform;
        Solid("Palm", scenery, new Vector3(-7.2f, 0, -3.5f), 15);
        Solid("Palm", scenery, new Vector3(7.6f, 0, -5.5f), 160);
        Solid("Palm", scenery, new Vector3(9.5f, 0, 8), 250);
        Solid("Rock", scenery, new Vector3(-8.5f, 0, 7), 40);
        Solid("Rock", scenery, new Vector3(-7.4f, -.1f, 7.8f), 120);
        Solid("Lounger", scenery, new Vector3(-3.2f, 0, 10.5f), 200);
        Solid("Lounger", scenery, new Vector3(-1.6f, 0, 10.9f), 185);
        Solid("Crab", scenery, new Vector3(3.6f, 0, 8.6f), 25);

        var ball = Model("BeachBall", scenery, new Vector3(2.6f, 0, 6.4f));
        foreach (var t in ball.GetComponentsInChildren<Transform>()) t.gameObject.layer = GameLayers.Carryable;
        var sphere = ball.AddComponent<SphereCollider>();
        sphere.center = Vector3.up * .3f;
        sphere.radius = .3f;
        sphere.sharedMaterial = Physics("BeachBall", .4f);
        sphere.sharedMaterial.bounciness = .7f;
        var rb = ball.AddComponent<Rigidbody>();
        rb.mass = .4f;
        rb.linearDamping = .35f;
        rb.angularDamping = .4f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;

        var stock = new GameObject("Food").transform;
        GameObject[] order = { burger, cola, fries, burger, cola, fries };
        for (int i = 0; i < order.Length; i++)
        {
            var f = (GameObject)PrefabUtility.InstantiatePrefab(order[i], stock);
            f.transform.position = new Vector3(-2.25f + i * .58f, floor + 1.002f, -4.1f);
            f.name = $"{order[i].name} {i / 3 + 1}";
        }

        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPath));
        player.transform.position = new Vector3(-.7f, floor, -5.5f);

        if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Could not save " + ScenePath);
    }
}
