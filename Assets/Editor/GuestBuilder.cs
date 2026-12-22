using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// Turns the parts made by Tools/make_guests.py into one soft-bending body per guest, ready to come in.
public static partial class PlayerSceneBuilder
{
    const string GuestModels = Models + "Guests", GuestPrefabs = Prefabs + "Guests";

    static float Smooth(float from, float to, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, x));

    static Dictionary<string, GameObject> BuildGuests()
    {
        Directory.CreateDirectory(GuestPrefabs);
        Directory.CreateDirectory(GuestModels + "/Bodies");
        AssetDatabase.Refresh();
        var files = AssetDatabase.FindAssets("t:Model", new[] { GuestModels }).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".fbx")).OrderBy(p => p).ToArray();
        if (files.Length == 0) throw new FileNotFoundException(GuestModels);

        // every colour of every guest on one small picture, so each guest is a single draw
        const int size = 32;
        var palette = Asset(Materials + "GuestPalette.asset", () => new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
        var pixels = new Color32[size * size];
        var colours = new Dictionary<Color32, int>();
        Vector2 Texel(Color c)
        {
            Color32 k = c;
            if (!colours.TryGetValue(k, out int i))
            {
                i = colours.Count;
                if (i >= pixels.Length) throw new InvalidOperationException("Too many guest colours");
                colours[k] = i;
                pixels[i] = k;
            }
            return new Vector2((i % size + .5f) / size, (i / size + .5f) / size);
        }
        var paint = Paint("Guests", Color.white);
        paint.shader = Shader.Find("Restaurant/Fish");
        paint.SetTexture("_BaseMap", palette);
        paint.SetTexture("_Skin", Surface("WornSkin"));
        paint.SetTexture("_Cloth", Surface("WornCloth"));
        paint.SetFloat("_Smoothness", .22f);

        var made = new Dictionary<string, GameObject>();
        foreach (var file in files) made[Path.GetFileNameWithoutExtension(file)] = Join(file, Texel, paint);
        palette.SetPixels32(pixels);
        palette.Apply();
        EditorUtility.SetDirty(palette);
        Debug.Log($"REPORT guests built: {made.Count}, {colours.Count} colours");
        return made;
    }

    static GameObject Join(string file, Func<Color, Vector2> texel, Material paint)
    {
        string name = Path.GetFileNameWithoutExtension(file);
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(file);
        var parts = source.GetComponentsInChildren<MeshFilter>().ToDictionary(f => f.name.Split('_')[0], f => f);
        int Number(string part, int i) => int.Parse(parts[part].name.Split('_')[i]);
        Vector3 Pivot(string part) => source.transform.InverseTransformPoint(parts[part].transform.position);

        var root = new GameObject(name);
        var guest = root.AddComponent<Guest>();
        var bones = new List<Transform>();
        Transform Bone(string n, Transform parent, Vector3 at)
        {
            var t = Child(n, parent);
            t.position = at;
            bones.Add(t);
            return t;
        }

        // proportions, read back from where the joints are
        Vector3 leg = Pivot("LegR"), arm = Pivot("ArmR");
        float belt = leg.y + .1f, tall = (arm.y - belt) / .3f;     // belt to crown, about
        float Share(float y) => (y - belt) / tall;
        Vector3 hipsAt = new Vector3(0, leg.y, 0), chestAt = new Vector3(0, belt + .12f * tall, 0), headAt = new Vector3(0, belt + .42f * tall, 0);
        guest.hips = Bone("Hips", root.transform, hipsAt);
        guest.chest = Bone("Chest", guest.hips, chestAt);
        guest.head = Bone("Head", guest.chest, headAt);
        guest.jaw = Bone("Jaw", guest.head, Pivot("Jaw"));
        guest.pupilR = Bone("PupilR", guest.head, Pivot("PupilR"));
        guest.pupilL = Bone("PupilL", guest.head, Pivot("PupilL"));
        guest.lidR = Bone("LidR", guest.head, Pivot("LidR"));
        guest.lidL = Bone("LidL", guest.head, Pivot("LidL"));
        guest.browR = Bone("BrowR", guest.head, Pivot("BrowR"));
        guest.browL = Bone("BrowL", guest.head, Pivot("BrowL"));
        if (parts.ContainsKey("DorsalFin"))
            guest.dorsalFin = Bone("DorsalFin", guest.head, Pivot("DorsalFin"));
        guest.jawRest = guest.jaw.localPosition;
        guest.lidOpen = Number("LidR", 1);
        guest.lidTilt = Number("LidR", 2);
        guest.hipHeight = leg.y;

        Guest.Limb Limb(string part, Transform on, Vector3 from, bool isArm)
        {
            Vector3 p = Pivot(part);
            float a = Number(part, 1) / 1000f, b = Number(part, 2) / 1000f;
            string s = part.Substring(3);
            var l = new Guest.Limb { root = p - from, upperLength = a, lowerLength = b, side = Mathf.Sign(p.x) };
            l.upper = Bone((isArm ? "UpperArm" : "Thigh") + s, root.transform, p);
            l.lower = Bone((isArm ? "Forearm" : "Shin") + s, root.transform, p + Vector3.down * a);
            l.end = Bone((isArm ? "Hand" : "Foot") + s, root.transform, p + Vector3.down * (a + b));
            if (isArm) l.tip = Bone("Fingers" + s, l.end, p + Vector3.down * (a + b + .085f));
            return l;
        }
        guest.armR = Limb("ArmR", guest.chest, chestAt, true);
        guest.armL = Limb("ArmL", guest.chest, chestAt, true);
        guest.legR = Limb("LegR", guest.hips, hipsAt, false);
        guest.legL = Limb("LegL", guest.hips, hipsAt, false);

        // ---- one mesh out of all the parts
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var rest = new List<Vector4>();
        var w = new List<BoneWeight>();
        var tris = new List<int>();
        int Index(Transform t) => bones.IndexOf(t);
        BoneWeight Mix(params (Transform bone, float weight)[] m)
        {
            var sorted = m.Where(q => q.weight > .001f).OrderByDescending(q => q.weight).Take(4).ToArray();
            float sum = sorted.Sum(q => q.weight);
            var r = new BoneWeight();
            for (int i = 0; i < sorted.Length; i++)
            {
                int b = Index(sorted[i].bone);
                float k = sorted[i].weight / sum;
                if (i == 0) { r.boneIndex0 = b; r.weight0 = k; }
                else if (i == 1) { r.boneIndex1 = b; r.weight1 = k; }
                else if (i == 2) { r.boneIndex2 = b; r.weight2 = k; }
                else { r.boneIndex3 = b; r.weight3 = k; }
            }
            return r;
        }
        foreach (var (part, f) in parts)
        {
            bool skirt = f.name.EndsWith("_Skirt");
            var limb = part == "ArmR" ? guest.armR : part == "ArmL" ? guest.armL : part == "LegR" ? guest.legR : part == "LegL" ? guest.legL : null;
            Vector3 pivot = Pivot(part);
            BoneWeight Weight(Vector3 p)
            {
                float d = pivot.y - p.y;
                if (limb != null && part.StartsWith("Arm"))
                {
                    float a = limb.upperLength, all = limb.Length;
                    float lower = Smooth(a - .045f, a + .045f, d), hand = Smooth(all - .02f, all + .02f, d);
                    bool thumb = p.z - pivot.z > .052f && d < all + .12f;
                    float tip = thumb ? 0 : Smooth(all + .072f, all + .1f, d);
                    return Mix((limb.upper, 1 - lower), (limb.lower, lower * (1 - hand)), (limb.end, hand * (1 - tip)), (limb.tip, hand * tip));
                }
                if (limb != null)
                {
                    float a = limb.upperLength, all = limb.Length;
                    float hip = 1 - Smooth(-.06f, .05f, d), lower = Smooth(a - .045f, a + .045f, d), foot = Smooth(all - .03f, all, d);
                    return Mix((guest.hips, hip), (limb.upper, (1 - hip) * (1 - lower)), (limb.lower, lower * (1 - foot)), (limb.end, foot));
                }
                if (part == "Jaw") return Mix((guest.jaw, 1));
                if (part == "PupilR") return Mix((guest.pupilR, 1));
                if (part == "PupilL") return Mix((guest.pupilL, 1));
                if (part == "LidR") return Mix((guest.lidR, 1));
                if (part == "LidL") return Mix((guest.lidL, 1));
                if (part == "BrowR") return Mix((guest.browR, 1));
                if (part == "BrowL") return Mix((guest.browL, 1));
                if (part == "DorsalFin" && guest.dorsalFin) return Mix((guest.dorsalFin, 1));
                float t = Share(p.y), up = Smooth(-.02f, .26f, t), top = Smooth(.34f, .52f, t);
                float cloth = skirt ? (1 - Smooth(-.13f, .03f, t)) * Mathf.Lerp(.5f, 1, Smooth(-.16f, .02f, p.z)) : 0, right = Smooth(-.1f, .1f, p.x);
                return Mix((guest.hips, (1 - up) * (1 - cloth)), (guest.chest, up * (1 - top)), (guest.head, up * top), (guest.legR.upper, cloth * right), (guest.legL.upper, cloth * (1 - right)));
            }
            var mesh = f.sharedMesh;
            var materials = f.GetComponent<MeshRenderer>().sharedMaterials;
            Matrix4x4 place = source.transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
            var mv = mesh.vertices;
            var mn = mesh.normals;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                Vector2 colour = texel(materials[s].GetColor("_BaseColor"));
                string named = materials[s].name;
                int kind = named.Contains("~skin") ? 1 : named.Contains("~cloth") || named.Contains("_White") || named.Contains("_Red") ? 2 : 0;
                var map = new Dictionary<int, int>();
                foreach (int i in mesh.GetTriangles(s))
                {
                    if (!map.TryGetValue(i, out int j))
                    {
                        map[i] = j = v.Count;
                        Vector3 p = place.MultiplyPoint3x4(mv[i]);
                        v.Add(p);
                        n.Add(place.MultiplyVector(mn[i]).normalized);
                        uv.Add(colour);
                        rest.Add(new Vector4(p.x, p.y, p.z, kind));
                        w.Add(Weight(p));
                    }
                    tris.Add(j);
                }
            }
        }
        string path = $"{GuestModels}/Bodies/{name}.asset";
        var body = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!body) { body = new Mesh { name = name }; AssetDatabase.CreateAsset(body, path); }
        body.Clear();
        body.SetVertices(v);
        body.SetNormals(n);
        body.SetUVs(0, uv);
        body.SetUVs(1, rest);
        body.SetUVs(2, n);
        body.SetTriangles(tris, 0);
        body.boneWeights = w.ToArray();
        body.bindposes = bones.Select(b => b.worldToLocalMatrix * root.transform.localToWorldMatrix).ToArray();
        body.RecalculateBounds();
        EditorUtility.SetDirty(body);

        // the spots on the face a hand goes to
        float front = v.Where(p => Mathf.Abs(Share(p.y) - .44f) < .05f && Mathf.Abs(p.x) < .08f).Max(p => p.z);
        float beside = v.Where(p => Mathf.Abs(Share(p.y) - .74f) < .04f && Mathf.Abs(p.z) < .1f).Max(p => p.x);
        guest.chin = new Vector3(.075f, belt + .33f * tall, front + .035f) - headAt;
        guest.temple = new Vector3(beside + .05f, belt + .66f * tall, .02f) - headAt;

        float back = -v.Where(p => Share(p.y) > -.05f && Share(p.y) < .28f && Mathf.Abs(p.x) < .2f).Min(p => p.z);
        guest.seatForward = Mathf.Clamp(back - .195f, .02f, .14f);

        guest.belly = Mathf.Clamp(v.Where(p => p.y > leg.y - .2f && p.y < 1.1f && Mathf.Abs(p.x) < .16f).Max(p => p.z) + .015f, .2f, .4f);

        var skin = Child("Skin", root.transform).gameObject.AddComponent<SkinnedMeshRenderer>();
        skin.sharedMesh = body;
        skin.bones = bones.ToArray();
        skin.rootBone = guest.hips;
        skin.sharedMaterial = paint;
        skin.localBounds = new Bounds(new Vector3(0, .25f, 0), new Vector3(1.7f, 2.4f, 1.7f));

        // what the waiter bumps into
        float crown = body.bounds.max.y, girth = Mathf.Clamp(v.Where(p => Share(p.y) > .2f && Share(p.y) < .5f).Max(p => p.z), .2f, .31f);
        var solid = Child("Solid", root.transform);
        solid.position = hipsAt;
        var capsule = solid.gameObject.AddComponent<CapsuleCollider>();
        capsule.radius = girth;
        capsule.height = Mathf.Min(crown, belt + tall * 1.02f) - leg.y + .34f;
        capsule.center = Vector3.up * (capsule.height / 2 - .34f);
        guest.solid = solid.gameObject.AddComponent<Rigidbody>();
        guest.solid.isKinematic = true;
        // who works here is never asked for an order
        StaffAI ai = name == "Chef" ? root.AddComponent<ChefAI>() : name == "Bartender" ? root.AddComponent<BartenderAI>() : name == "Waiter" ? root.AddComponent<WaiterAI>() : null;
        if (ai) ai.above = crown - headAt.y + .1f;
        else if (name == "Shopkeeper") root.AddComponent<Shopkeeper>().above = crown - headAt.y + .1f;
        else
        {
            var customer = root.AddComponent<CustomerController>();
            customer.focus = guest.chest;
            customer.focusRadius = .34f;
            customer.reach = 2.7f;
            customer.bubble = Bubble(root.transform, guest.head, crown - headAt.y + .1f);
        }
        guest.crown = crown - headAt.y;
        guest.walkSpeed = Mathf.Lerp(.68f, 1.02f, Mathf.InverseLerp(.34f, .8f, leg.y));

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{GuestPrefabs}/{name}.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        Debug.Log($"REPORT guest {name}: {tris.Count / 3} tris, {v.Count} vertices, hips {leg.y:F2}, belly {guest.belly:F2}, crown {crown:F2}");
        return prefab;
    }

    /// Everybody there is, by name; made once per build.
    static Dictionary<string, GameObject> people;

    static GuestRoom AddGuests(Seat[] seats)
    {
        var cast = new Dictionary<string, GameObject>(people);

        cast.Remove("Shopkeeper");

        var room = new GameObject("Guests").AddComponent<GuestRoom>();
        UnityEngine.Physics.SyncTransforms();

        // ---- the floor they can walk on
        Vector3 a = Plan(-760, 2120, -.07f), b = Plan(3200, -1260, 2.5f);      // the whole island, down to where the beach goes into the water
        var area = new Bounds((a + b) / 2, b - a);
        var sources = new List<NavMeshBuildSource>();
        UnityEngine.AI.NavMeshBuilder.CollectSources(area, GameLayers.WorldMask, NavMeshCollectGeometry.PhysicsColliders, 0, new List<NavMeshBuildMarkup>(), sources);
        var settings = NavMesh.GetSettingsByID(0);
        settings.agentRadius = .37f;
        settings.agentHeight = 1.9f;
        settings.agentClimb = .16f;
        settings.agentSlope = 20;
        settings.overrideVoxelSize = true;
        settings.voxelSize = .06f;
        var floor = UnityEngine.AI.NavMeshBuilder.BuildNavMeshData(settings, sources, area, Vector3.zero, Quaternion.identity);
        const string floorPath = "Assets/Scenes/RestaurantFloor.asset";
        AssetDatabase.DeleteAsset(floorPath);
        AssetDatabase.CreateAsset(floor, floorPath);
        room.floor = floor;
        room.brolly = HandUmbrella();
        room.roadEnds = new[] { Plan(-190, 975), Plan(470, -110) };

        StaffAI Employ(string name, Vector3 place)
        {
            var spot = new GameObject(name + " Idle Place").transform;
            spot.SetPositionAndRotation(place, Quaternion.Euler(0, 180, 0));
            var person = (GameObject)PrefabUtility.InstantiatePrefab(cast[name]);
            cast.Remove(name);
            person.transform.SetPositionAndRotation(spot.position, spot.rotation);
            var ai = person.GetComponent<StaffAI>();
            ai.idleSpot = spot;
            return ai;
        }
        var staff = UnityEngine.Object.FindAnyObjectByType<StaffManager>();
        staff.chef = (ChefAI)Employ("Chef", Plan(1285, 192, Inside));
        var bar = staff.bartender = (BartenderAI)Employ("Bartender", Plan(1262, 444, Inside));
        bar.walkSpeed = 1.15f;                                      // quick hands, or the waiter waits at the bar
        bar.handTime = new Vector2(.3f, .45f);
        bar.pause = new Vector2(.1f, .25f);
        foreach (var d in UnityEngine.Object.FindObjectsByType<DrinkStation>(FindObjectsInactive.Exclude))
            if (d.name == "Beer Tap") bar.beer = d; else bar.juice = d;
        bar.coffee = UnityEngine.Object.FindAnyObjectByType<EspressoMachine>();
        bar.mill = UnityEngine.Object.FindAnyObjectByType<CoffeeGrinder>();
        foreach (var d in UnityEngine.Object.FindObjectsByType<CupDispenser>(FindObjectsInactive.Exclude))
            if (d.name == "Cup Stand") bar.juiceCups = d; else if (d.name == "Mug Stand") bar.mugs = d; else bar.coffeeCups = d;
        bar.mat = UnityEngine.Object.FindAnyObjectByType<TrayMat>();
        bar.shelf = bar.mat.transform.parent.GetComponentInChildren<PassShelf>();
        bar.bell = bar.mat.transform.parent.Find("Service Bell");
        bar.cloth = bar.mat.transform.parent.Find("Bar Cloth");

        // ---- the waiter, beside the entrance with a view of the door
        var waiter = staff.waiter = (WaiterAI)Employ("Waiter", Plan(540, 772, Inside));
        waiter.idleSpot.rotation = Quaternion.Euler(0, -50, 0);
        waiter.walkSpeed = 1.5f;
        waiter.handTime = new Vector2(.32f, .46f);
        waiter.pause = new Vector2(.1f, .25f);
        waiter.waitSpot = new GameObject("Waiter Waiting Place").transform;
        waiter.waitSpot.SetPositionAndRotation(Plan(900, 560, Inside), Quaternion.Euler(0, -90, 0));
        waiter.pass = UnityEngine.Object.FindAnyObjectByType<KitchenPass>();
        waiter.bar = bar.shelf;
        waiter.mat = bar.mat;
        var tray = waiter.tray = Child("Serving Tray", waiter.transform).gameObject.AddComponent<HandTray>();
        Model("Player/ServingTray", tray.transform);
        tray.pad = Child("Order Pad", tray.transform);
        tray.pad.localPosition = new Vector3(.04f, tray.surface, 0);
        Model("Kitchen/OrderPad", tray.pad);
        tray.pencil = Child("Pencil", tray.transform);
        Model("Kitchen/Pencil", tray.pencil);

        foreach (var (name, prefab) in cast)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, room.transform);
            g.name = name.Replace("Guest_", "");
            g.transform.position = room.roadEnds[0];
            g.SetActive(false);
        }
        foreach (var s in seats) s.Slide(0);
        Debug.Log($"REPORT guest room: {seats.Length} seats, {cast.Count} guests, {sources.Count} floor sources");
        return room;
    }
}
