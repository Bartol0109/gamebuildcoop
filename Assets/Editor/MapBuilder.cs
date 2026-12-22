using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// Takes the picture of the islands from above and builds the map: Resources/Map UI. Do it again after something big on the islands has moved.
public static partial class PlayerSceneBuilder
{
    const string MapFolder = "Assets/UI/Map/";
    static readonly Rect mapWorld = new Rect(-168, -76, 300, 300);       // with the cove in the west;       // metres

    [MenuItem("Tools/Beach Restaurant/Rebuild map")]
    public static void MapFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) BuildMap();
    }

    public static void RunMap()
    {
        try { BuildMap(); }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void BuildMap()
    {
        Directory.CreateDirectory(MapFolder);
        EditorSceneManager.OpenScene(RestaurantPath);
        try { TakeMapPictures(); }
        finally { EditorSceneManager.OpenScene(RestaurantPath); }      // nothing of this stays in the scene
        DrawMapSigns();
        AssetDatabase.Refresh();
        var root = MapUi();
        Directory.CreateDirectory("Assets/Resources");
        PrefabUtility.SaveAsPrefabAsset(root, "Assets/Resources/Map UI.prefab");
        UnityEngine.Object.DestroyImmediate(root);
        EditorSceneManager.OpenScene(RestaurantPath);
        AssetDatabase.SaveAssets();
        Debug.Log("REPORT map built");
    }

    static Color32[] Photo(Camera camera, int side, bool clear)
    {
        var rt = new RenderTexture(side, side, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
        camera.targetTexture = rt;
        camera.Render();
        RenderTexture.active = rt;
        var t = new Texture2D(side, side, TextureFormat.RGBA32, false);
        t.ReadPixels(new Rect(0, 0, side, side), 0, 0);
        RenderTexture.active = null;
        camera.targetTexture = null;
        var all = t.GetPixels32();
        UnityEngine.Object.DestroyImmediate(t);
        UnityEngine.Object.DestroyImmediate(rt);
        if (!clear) for (int i = 0; i < all.Length; i++) all[i].a = 255;
        return all;
    }

    static void SavePicture(string path, Color32[] pixels, int side)
    {
        var t = new Texture2D(side, side, TextureFormat.RGBA32, false);
        t.SetPixels32(pixels);
        File.WriteAllBytes(path, t.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(t);
    }

    static void TakeMapPictures()
    {
        PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(IsletPrefab));
        PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ClubPrefab));
        PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CovePrefab));
        var old = TechMarket.OldHouse();
        if (old)
        {
            var tech = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(TechPrefab));
            tech.transform.SetPositionAndRotation(old.position, old.rotation);
            old.gameObject.SetActive(false);
        }
        foreach (var r in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Exclude)) r.enabled = false;
        var player = UnityEngine.Object.FindAnyObjectByType<WaiterMotor>();
        if (player) player.transform.root.gameObject.SetActive(false);
        foreach (var boat in UnityEngine.Object.FindObjectsByType<MotorBoat>(FindObjectsInactive.Exclude)) boat.gameObject.SetActive(false);      // it has its own badge
        RenderSettings.fog = false;
        var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        float shadows = pipeline.shadowDistance;
        Material calm = null;
        var camera = new GameObject("Photographer").AddComponent<Camera>();
        camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        camera.orthographic = true;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.nearClipPlane = .1f;
        try
        {
            pipeline.shadowDistance = 0;       // a drawing has no shadows
            ShaderUtil.allowAsyncCompilation = false;
            // the waves stand still, or the pieces would not fit together
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude))
                if (r.sharedMaterial && r.sharedMaterial.shader.name == "Restaurant/Sea") { calm = new Material(r.sharedMaterial); calm.SetFloat("_Speed", 0); r.sharedMaterial = calm; }
            // in four by four pieces, so that shadows and edges stay sharp
            const int side = 4096, parts = 4, piece = side / parts;
            var all = new Color32[side * side];
            camera.backgroundColor = new Color(.2f, .6f, .72f);
            camera.farClipPlane = 80;
            camera.orthographicSize = mapWorld.width / parts / 2;
            for (int k = -parts * parts; k < parts * parts; k++)      // the first time round only wakes up shaders and textures
            {
                int i = (k + parts * parts) % (parts * parts), px = i % parts, py = i / parts;
                camera.transform.SetPositionAndRotation(new Vector3(mapWorld.x + (px + .5f) * mapWorld.width / parts, 40, mapWorld.y + (py + .5f) * mapWorld.height / parts), Quaternion.Euler(90, 0, 0));
                var got = Photo(camera, piece, false);
                for (int y = 0; y < piece; y++) Array.Copy(got, y * piece, all, (py * piece + y) * side + px * piece, piece);
            }
            OnPaper(all, side);
            SavePicture(MapFolder + "islands.png", all, side);

            // the badges, like the pictures of the food
            const int studio = 31;
            camera.cullingMask = 1 << studio;
            camera.backgroundColor = Color.clear;
            foreach (var (name, models, turn) in new[] { ("boat", new[] { "Restaurant/Boat", "Restaurant/BoatMotor" }, 235f), ("scooter", new[] { "Scooter" }, 230f), ("basket", new[] { "Kitchen/Basket" }, 30f), ("tech", new[] { "Restaurant/Laptop" }, 205f), ("beach", new[] { "Umbrella", "Lounger" }, 215f), ("tackle", new[] { "Restaurant/FishingFloat" }, 0f), ("cafe", new[] { "Restaurant/CoffeeMachine" }, 200f) })
            {
                var stage = new GameObject("Stage").transform;
                stage.position = new Vector3(0, 300, 0);
                foreach (var m in models)
                {
                    var o = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Models + m + ".fbx"), stage);
                    o.transform.localPosition = m.EndsWith("Motor") ? new Vector3(0, .5f, -2.1f) : Vector3.zero;
                }
                stage.rotation = Quaternion.Euler(0, turn, 0);
                foreach (var c in stage.GetComponentsInChildren<Transform>()) c.gameObject.layer = studio;
                var box = new Bounds();
                bool first = true;
                foreach (var r in stage.GetComponentsInChildren<Renderer>()) { if (first) box = r.bounds; else box.Encapsulate(r.bounds); first = false; }
                var look = Quaternion.Euler(28, 0, 0);
                float far = box.extents.magnitude * 2;
                camera.farClipPlane = far * 2;
                camera.orthographicSize = box.extents.magnitude * .8f;
                camera.transform.SetPositionAndRotation(box.center - look * Vector3.forward * far, look);
                // once more, so that it just fills the picture
                var trial = Photo(camera, 256, true);
                int left = 256, right = 0, low = 256, high = 0;
                for (int i = 0; i < trial.Length; i++)
                    if (trial[i].a > 8) { left = Mathf.Min(left, i % 256); right = Mathf.Max(right, i % 256); low = Mathf.Min(low, i / 256); high = Mathf.Max(high, i / 256); }
                float metres = camera.orthographicSize * 2 / 256;
                camera.transform.position += camera.transform.right * (((left + right) / 2f - 127.5f) * metres) + camera.transform.up * (((low + high) / 2f - 127.5f) * metres);
                camera.orthographicSize = Mathf.Max(right - left, high - low) * metres * .52f;
                SaveSign(name, Photo(camera, 256, true));
                UnityEngine.Object.DestroyImmediate(stage.gameObject);
            }
        }
        finally
        {
            pipeline.shadowDistance = shadows;
            ShaderUtil.allowAsyncCompilation = true;
            UnityEngine.Object.DestroyImmediate(calm);
        }
    }

    static readonly Color sheet = new Color(.945f, .85f, .62f), ink = new Color(.30f, .18f, .08f), tan = new Color(.70f, .48f, .24f);

    /// A thing cut out of the photo, with an ink line and a pale rim round it, so that it stands on the map without a frame.
    static void SaveSign(string name, Color32[] from)
    {
        const int n = 256, rim = 15, line = 7;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.SetPixels32(from);
        t.Apply();
        var small = new Color[n * n];
        for (int i = 0; i < small.Length; i++)
        {
            float u = (i % n + .5f) / n * 1.18f - .09f, v = (i / n + .5f) / n * 1.18f - .09f;
            if (u > 0 && u < 1 && v > 0 && v < 1) small[i] = t.GetPixelBilinear(u, v);
        }
        UnityEngine.Object.DestroyImmediate(t);
        var all = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float near = 99;
                for (int dy = -rim; dy <= rim; dy++)
                    for (int dx = -rim; dx <= rim; dx++)
                        if (x + dx >= 0 && x + dx < n && y + dy >= 0 && y + dy < n && small[(y + dy) * n + x + dx].a > .5f) near = Mathf.Min(near, Mathf.Sqrt(dx * dx + dy * dy));
                Color c = small[y * n + x];
                Color under = Color.Lerp(new Color(1, .95f, .78f), ink, Mathf.Clamp01(line - near + .5f));
                Color r = Color.Lerp(under, new Color(c.r, c.g, c.b), c.a);
                r.a = Mathf.Clamp01(rim - near);
                all[y * n + x] = r;
            }
        SavePicture(MapFolder + "sign_" + name + ".png", all, n);
    }

    static float Segment(Vector2 p, Vector2 a, Vector2 b) => (p - a - (b - a) * Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude)).magnitude;

    /// From a photo to a pirate's drawing: the sea is bare parchment, the land green with an ink shore, the road a sandy trail.
    static void OnPaper(Color32[] all, int side)
    {
        const int n = 513;
        var deep = new float[n * n];
        for (int i = 0; i < deep.Length; i++)
            deep[i] = SeaSurface.Away(new Vector2(mapWorld.x + i % n / (n - 1f) * mapWorld.width, mapWorld.y + i / n / (n - 1f) * mapWorld.height), out _);

        // what everything is: 0 sand, 1 green, 2 road and stone, 3 roof, 4 wood, 5 white, 6 the rest
        var kind = new byte[all.Length];
        for (int i = 0; i < all.Length; i++)
        {
            Color.RGBToHSV(all[i], out float hue, out float sat, out float v);
            kind[i] = (byte)(sat < .24f ? v > .8f ? 5 : 2 : hue < .062f || hue > .93f ? 3 : hue < .108f ? 4 : hue < .165f ? 0 : hue < .47f ? 1 : 6);
        }
        Vector2[] anchors = { new(8, 58), new(78, 22), new(22, 100), new(104, 74), new(-52, 24), new(-44, 60), new(50, -44), new(96, -20), new(-58, -40), new(90, 134), new(-20, 130), new(118, 30) };
        Vector2 from = new Vector2(42.6f, 42.6f), to = new Vector2(53.4f, 83.4f), bend = new Vector2(62, 58);
        var route = new Vector2[41];
        for (int i = 0; i < route.Length; i++) { float t = i / 40f; route[i] = (1 - t) * (1 - t) * from + 2 * t * (1 - t) * bend + t * t * to; }

        var made = new Color[all.Length];
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                int at = y * side + x;
                float gx = (x + .5f) / side * (n - 1), gy = (y + .5f) / side * (n - 1);
                int cx = (int)gx, cy = (int)gy, q = cy * n + cx;
                float away = Mathf.Lerp(Mathf.Lerp(deep[q], deep[q + 1], gx - cx), Mathf.Lerp(deep[q + n], deep[q + n + 1], gx - cx), gy - cy);
                Vector2 p = new Vector2(mapWorld.x + (x + .5f) / side * mapWorld.width, mapWorld.y + (y + .5f) / side * mapWorld.height);
                float blot = Mathf.PerlinNoise(x * .006f, y * .006f + 3), grain = Mathf.PerlinNoise(x * .13f + 40, y * .13f) - .5f;
                float shake = (Mathf.PerlinNoise(x * .02f, y * .02f + 9) - .5f) * .7f;
                int what = kind[at];
                Color photo = all[at];
                float grey = photo.r * .3f + photo.g * .59f + photo.b * .11f;

                Color sea = Color.Lerp(sheet, tan, Mathf.Clamp01(blot - .45f) * .5f);
                sea = Color.Lerp(sea, tan, Mathf.Clamp01(1 - away / 5.5f) * .42f);       // the colour ran into the paper along the shore
                void Pen(ref Color c, float d, float wide, float strong) => c = Color.Lerp(c, ink, Mathf.Clamp01((wide - d) * 16) * strong);
                if (away > 1)
                {
                    Pen(ref sea, Mathf.Abs(away - 2 - shake), .09f, .5f);
                    Pen(ref sea, Mathf.Abs(away - 3.5f - shake * 1.5f), .08f, .4f * Mathf.Clamp01((Mathf.PerlinNoise(x * .013f + 7, y * .013f) - .42f) * 9));
                    foreach (var a in anchors)
                    {
                        Vector2 l = (p - a) / 1.25f;
                        if (l.sqrMagnitude > 9) continue;
                        float d = Mathf.Min(Mathf.Min(Mathf.Abs((l - new Vector2(0, 1.75f)).magnitude - .42f), Segment(l, new Vector2(0, 1.3f), new Vector2(0, -2))), Segment(l, new Vector2(-.85f, .85f), new Vector2(.85f, .85f)));
                        float low = l.y < -.4f ? Mathf.Abs((l - new Vector2(0, -.35f)).magnitude - 1.6f) : 9;
                        d = Mathf.Min(d, Mathf.Min(low, Mathf.Min(Segment(l, new Vector2(-1.58f, -.5f), new Vector2(-1.05f, -.95f)), Segment(l, new Vector2(1.58f, -.5f), new Vector2(1.05f, -.95f)))));
                        sea = Color.Lerp(sea, new Color(.20f, .32f, .42f), Mathf.Clamp01((.21f - d) * 14) * .9f);
                    }
                    // the way over to the fish
                    if (p.x > 36 && p.x < 66 && p.y > 40 && p.y < 86)
                        for (int i = 0; i + 1 < route.Length; i += 2)
                            sea = Color.Lerp(sea, new Color(.70f, .16f, .10f), Mathf.Clamp01((.32f - Segment(p, route[i], Vector2.Lerp(route[i], route[i + 1], .9f))) * 12));
                }

                // two greens in patches, as if from two brushes
                float patch = Mathf.PerlinNoise(p.x * .13f + 50, p.y * .13f + 50) + (Mathf.PerlinNoise(p.x * .5f, p.y * .5f) - .5f) * .25f;
                Color meadow = Color.Lerp(new Color(.80f, .80f, .38f), new Color(.71f, .75f, .30f), Mathf.Clamp01((patch - .5f) * 30));
                Color land = what switch
                {
                    0 => meadow,
                    1 => Color.Lerp(new Color(.22f, .36f, .10f), new Color(.60f, .70f, .22f), Mathf.Clamp01((grey - .28f) / .36f)),
                    2 => new Color(.90f, .77f, .51f),
                    3 => Color.Lerp(new Color(.42f, .15f, .07f), new Color(.80f, .36f, .20f), Mathf.Clamp01((grey - .2f) / .35f)),
                    4 => Color.Lerp(new Color(.42f, .25f, .10f), new Color(.76f, .52f, .26f), Mathf.Clamp01((grey - .25f) / .4f)),
                    5 => new Color(.98f, .92f, .74f),
                    _ => Color.Lerp(photo, tan, .4f)
                };
                if (what < 3) land = Color.Lerp(land, new Color(.45f, .50f, .14f), Mathf.Clamp01(1 + (away + .4f) / 1.3f) * .75f);      // darker towards the shore
                // an ink line wherever one thing ends and another begins
                float edge = 0;
                if (x > 2 && y > 2 && x < side - 3 && y < side - 3)
                    foreach (int step in new[] { 2, -2, 2 * side, -2 * side, 1, -1, side, -side })
                        if (kind[at + step] != what && (what is 3 or 4 or 2 || kind[at + step] is 3 or 4 or 2)) edge += .125f;
                land = Color.Lerp(land, ink, Mathf.Min(edge * 1.3f, .7f));

                bool jetty = away > -.5f && photo.r > photo.b + .09f && what is 3 or 4 && away > 1;
                Color r = jetty ? land : Color.Lerp(land, sea, Mathf.Clamp01((away + .1f) * 8));
                if (!jetty) r = Color.Lerp(r, ink, Mathf.Clamp01((.24f - Mathf.Abs(away - .1f - shake * .15f)) * 12) * .95f);
                // the net of lines over it all
                const float net = 22;
                float wave = (Mathf.PerlinNoise(p.x * .05f, p.y * .05f) - .5f) * 2.4f;
                float lx = Mathf.Abs(Mathf.Repeat(p.x + wave + net / 2, net) - net / 2), ly = Mathf.Abs(Mathf.Repeat(p.y - wave + net / 2, net) - net / 2);
                r = Color.Lerp(r, ink, Mathf.Clamp01((.085f - Mathf.Min(lx, ly)) * 18) * .42f);
                r *= 1 + grain * .09f + (blot - .5f) * .06f;
                r.a = 1;
                made[at] = r;
            }
        for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                int at = y * side + x, l = x > 0 ? -1 : 0, r = x < side - 1 ? 1 : 0, d = y > 0 ? -side : 0, u = y < side - 1 ? side : 0;
                all[at] = made[at] * .4f + (made[at + l] + made[at + r] + made[at + d] + made[at + u]) * .15f;
            }
    }

    /// An old scroll: both sides rolled up, the upper and lower edge torn. The map shows through between the rolls.
    /// Everything in units of the canvas; the picture has twice as many pixels.
    static void DrawScroll(string name, int W, int H, float roll, float tear, int rips, int seed)
    {
        const int fine = 2;
        int w = W * fine, h = H * fine;
        var random = new System.Random(seed);
        float Any(float a, float b) => a + (float)random.NextDouble() * (b - a);
        // how far the paper is torn off along an edge
        float[] Torn()
        {
            var e = new float[w];
            float o = Any(0, 90);
            var rip = new Vector4[rips];
            for (int i = 0; i < rips; i++) rip[i] = new Vector4(roll + (W - 2 * roll) * (i + Any(.2f, .8f)) / rips, Any(.1f, .2f) * tear + 2, Any(.5f, 1.5f) * tear, Any(-.5f, .5f));
            for (int x = 0; x < w; x++)
            {
                float X = x / (float)fine;
                e[x] = tear * .75f + Mathf.PerlinNoise(X * .022f * 22 / tear + o, 1) * tear * .7f + (Mathf.PerlinNoise(X * .2f + o, 5) - .5f) * 3;
                foreach (var r in rip)
                {
                    float d = X - r.x;
                    e[x] += r.z * Mathf.Pow(Mathf.Clamp01(1 - Mathf.Abs(d) / (r.y * (d * r.w > 0 ? 1.8f : 1))), .8f);
                }
            }
            return e;
        }
        float[] top = Torn(), bottom = Torn();
        var paint = new Color[w * h];
        var cut = new Color32[w * h];
        var solid = new float[w * h];
        float lid = roll * .17f;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float X = (x + .5f) / fine, Y = (y + .5f) / fine;
                int x1 = Mathf.Max(x - 1, 0), x2 = Mathf.Min(x + 1, w - 1);
                float To(float[] e, float d) { float slope = (e[x2] - e[x1]) * fine / (x2 - x1); return d / Mathf.Sqrt(1 + slope * slope); }
                float fromRoll = Mathf.Min(X, W - X) - roll;
                float deepIn = fromRoll < -roll / 2 ? -9 : Mathf.Min(To(top, H - Y - top[x]), To(bottom, Y - bottom[x]));
                float noise = Mathf.PerlinNoise(X * .05f + seed, Y * .05f) - .5f, dust = Mathf.PerlinNoise(X * .5f, Y * .5f + seed) - .5f;

                // over the drawing: brown edges, soft bends of the paper, the shadow of the rolls
                float brown = Mathf.Clamp01(1 - deepIn / (tear * 1.1f + noise * 12));
                float bends = Mathf.Sin(X / W * 21 + Mathf.Sin(Y / H * 3) * .5f) * .055f;
                float shade = Mathf.Exp(-Mathf.Max(fromRoll, 0) / (roll * .3f)) * .5f;
                Color c = bends > 0 ? new Color(1, .96f, .82f) : tan * .7f;
                float a = Mathf.Abs(bends);
                void Over(Color o, float s) { float sum = s + a * (1 - s); if (sum > 0) c = (o * s + c * a * (1 - s)) / sum; a = sum; }
                Over(tan, brown * brown * .75f);
                Over(new Color(.22f, .12f, .04f), shade);
                Over(ink, Mathf.Clamp01(1.7f - deepIn));
                float on = Mathf.Clamp01(deepIn * fine + .5f);
                a *= on;
                cut[y * w + x] = new Color(1, 1, 1, Mathf.Clamp01((deepIn - .4f) * fine));

                // the two rolls
                bool second = X > W / 2f;
                float r = roll / 2 - 1.5f, t = ((second ? W - X : X) - roll / 2) / r;
                float waist = 1 - .05f * Mathf.Sin(Y / H * Mathf.PI) - (Mathf.PerlinNoise(Y * .03f, second ? 8 : 2) - .5f) * .05f;
                t /= waist;
                if (Mathf.Abs(t) < 1.1f)
                {
                    float bow = lid * Mathf.Sqrt(Mathf.Max(0, 1 - t * t));
                    float crown = H - 3 - lid, foot = 3 + lid;
                    float dUp = crown + bow - Y, dLow = Y - (foot - bow);
                    float d = Mathf.Min((1 - Mathf.Abs(t)) * r, Mathf.Min(dUp, dLow));
                    float body = Mathf.Clamp01(d * fine + .5f);
                    if (body > 0)
                    {
                        float light = Mathf.Sqrt(Mathf.Max(0, 1 - (t + .25f) * (t + .25f) * .62f));
                        Color p = Color.Lerp(tan * .62f, new Color(1, .93f, .73f), Mathf.Pow(light, 2.6f));
                        p *= 1 + noise * .14f + dust * .07f;
                        // the end of the sheet, lying on the roll
                        float end = t - .46f - (Mathf.PerlinNoise(Y * .05f, seed) - .5f) * .16f;
                        if (end > 0) p = Color.Lerp(p, tan * .55f, Mathf.Clamp01(1 - end * 7) * .5f);
                        p = Color.Lerp(p, ink, Mathf.Clamp01(1 - Mathf.Abs(end) * r / .6f) * .55f);
                        // looking into it from above
                        float dy = (Y - crown) / lid, ring = Mathf.Sqrt(t * t + dy * dy);
                        if (ring < 1)
                        {
                            float turn = Mathf.Atan2(dy, t) / (2 * Mathf.PI);
                            float wound = Mathf.Repeat(ring * 3 + turn, 1);
                            p = Color.Lerp(tan * .5f, new Color(.93f, .80f, .54f), Mathf.Clamp01(Mathf.Abs(wound - .5f) * 3 - .35f));
                            p = Color.Lerp(p, ink, Mathf.Clamp01(1 - (1 - ring) * lid / 1.1f) * .8f);
                        }
                        p = Color.Lerp(p, ink, Mathf.Clamp01(1.5f - d));
                        Over(p, body);
                        on = Mathf.Max(on, body);
                    }
                }
                c.a = a;
                paint[y * w + x] = c;
                solid[y * w + x] = on;
            }
        // a soft shadow below all of it
        var soft = (float[])solid.Clone();
        for (int pass = 0; pass < 4; pass++)
        {
            int step = pass % 2 == 0 ? 1 : w, count = step == 1 ? w : h, lines = step == 1 ? h : w, reach = 4 * fine;
            var next = new float[soft.Length];
            for (int l = 0; l < lines; l++)
            {
                int start = step == 1 ? l * w : l;
                float sum = 0;
                for (int i = -reach; i < count; i++)
                {
                    if (i + reach < count) sum += soft[start + (i + reach) * step];
                    if (i - reach - 1 >= 0) sum -= soft[start + (i - reach - 1) * step];
                    if (i >= 0) next[start + i * step] = sum / (2 * reach + 1);
                }
            }
            soft = next;
        }
        var all = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x, above = Mathf.Min(y + 4 * fine, h - 1) * w + x;
                float s = soft[above] * .5f * (1 - solid[i]);
                Color c = paint[i];
                float sum = c.a + s * (1 - c.a);
                if (sum > 0) { var m = c * (c.a / sum); m.a = sum; all[i] = m; }
            }
        SaveSheet(MapFolder + name + ".png", all, w, h);
        SaveSheet(MapFolder + name + "_cut.png", cut, w, h);
    }

    /// The rose of the winds, in ink.
    static void DrawRose()
    {
        const int n = 256;
        var all = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var sum = Vector4.zero;
                for (int k = 0; k < 4; k++)
                {
                    var p = new Vector2(x - 127.75f + k % 2 * .5f, y - 127.75f + k / 2 * .5f);
                    float m = p.magnitude, angle = Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg;
                    Color c = Color.clear;
                    if (Mathf.Abs(m - 66) < 1.8f || Mathf.Abs(m - 74) < 1.2f) c = ink;
                    // two stars, the long one on top
                    foreach (var (shift, tall, waist) in new[] { (45f, 84f, 24f), (0f, 122f, 25f) })
                    {
                        float off = Mathf.DeltaAngle(0, Mathf.Repeat(angle - shift + 45, 90) - 45) * Mathf.Deg2Rad;
                        float along = m * Mathf.Cos(off), side = m * Mathf.Sin(off);
                        Vector2 a = new Vector2(tall, 0), b = new Vector2(waist * .7071f, waist * .7071f), l = b - a;
                        float inside = (l.x * (Mathf.Abs(side) - a.y) - l.y * (along - a.x)) / l.magnitude;
                        if (inside < 0) continue;
                        c = inside < 2.6f || Mathf.Abs(side) < .9f ? ink : side > 0 ? new Color(.62f, .40f, .18f) : new Color(1, .93f, .72f);
                    }
                    sum += new Vector4(c.r, c.g, c.b, 1) * c.a;
                }
                if (sum.w > 0) all[y * n + x] = new Color(sum.x / sum.w, sum.y / sum.w, sum.z / sum.w, sum.w / 4);
            }
        SavePicture(MapFolder + "rose.png", all, n);
    }

    static void SaveSheet(string path, Color32[] pixels, int w, int h)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.SetPixels32(pixels);
        File.WriteAllBytes(path, t.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(t);
    }

    /// The arrow of the player, the rose and the two scrolls.
    static void DrawMapSigns()
    {
        const int n = 128;
        Vector2[] tip = { new(0, 52), new(38, -42), new(0, -22), new(-38, -42) };
        float Inside(Vector2 p)        // how deep in the arrow, below zero outside
        {
            float best = 999;
            bool on = false;
            for (int i = 0, j = 3; i < 4; j = i++)
            {
                Vector2 a = tip[j], b = tip[i], ab = b - a;
                best = Mathf.Min(best, (p - a - ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude)).magnitude);
                if (a.y > p.y != b.y > p.y && p.x < ab.x * (p.y - a.y) / ab.y + a.x) on = !on;
            }
            return on ? best : -best;
        }
        var arrow = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector2(x - 63.5f, y - 63.5f);
                float d = Inside(p);
                Color c = Color.Lerp(new Color(.24f, .12f, .05f), p.x < 0 ? new Color(1, .86f, .36f) : new Color(.98f, .68f, .16f), Mathf.Clamp01(d - 1.5f));
                c.a = Mathf.Clamp01(d + 7.5f);
                arrow[y * n + x] = c;
            }
        SavePicture(MapFolder + "arrow.png", arrow, n);
        foreach (var name in new[] { "burger", "pack_fish", "hot_zone" })
        {
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes("Assets/UI/Icons/" + name + ".png"));
            var got = new Color32[256 * 256];
            for (int i = 0; i < got.Length; i++) got[i] = t.GetPixelBilinear((i % 256 + .5f) / 256, (i / 256 + .5f) / 256);
            UnityEngine.Object.DestroyImmediate(t);
            SaveSign(name, got);
        }
        DrawRose();
        DrawScroll("scroll_small", 320, 270, 38, 11, 4, 5);
        DrawScroll("scroll_big", 800, 690, 78, 21, 6, 12);
    }

    static GameObject MapUi()
    {
        var islands = (TextureImporter)AssetImporter.GetAtPath(MapFolder + "islands.png");
        islands.wrapMode = TextureWrapMode.Mirror;
        islands.mipmapEnabled = true;
        islands.maxTextureSize = 4096;
        islands.textureCompression = TextureImporterCompression.CompressedHQ;
        islands.SaveAndReimport();
        var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(MapFolder + "islands.png");
        Sprite tip = Picture(MapFolder + "arrow.png", 0), rose = Picture(MapFolder + "rose.png", 0);

        var root = Screen_("Map UI", null, 9).transform;       // under the windows of Game UI
        var map = root.gameObject.AddComponent<MapScreen>();
        map.world = mapWorld;
        map.restaurant = Picture(MapFolder + "sign_burger.png", 0);
        map.market = Picture(MapFolder + "sign_basket.png", 0);
        map.fishShop = Picture(MapFolder + "sign_pack_fish.png", 0);
        map.boat = Picture(MapFolder + "sign_boat.png", 0);
        map.scooter = Picture(MapFolder + "sign_scooter.png", 0);
        map.tech = Picture(MapFolder + "sign_tech.png", 0);
        map.beach = Picture(MapFolder + "sign_beach.png", 0);
        map.tackle = Picture(MapFolder + "sign_tackle.png", 0);
        map.cafe = Picture(MapFolder + "sign_cafe.png", 0);
        map.hotZone = Picture(MapFolder + "sign_hot_zone.png", 0);

        // the picture lies under the scroll, signs and arrow on it
        (RawImage, RectTransform) Paper_(Transform parent, string name, float w, float h)
        {
            var cut = Draw("Paper", parent, Picture(MapFolder + name + "_cut.png", 0), 0, 0, w, h);
            cut.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var i = Cover("Islands", cut.transform).gameObject.AddComponent<RawImage>();
            i.texture = picture;
            i.raycastTarget = false;
            Draw("Scroll", parent, Picture(MapFolder + name + ".png", 0), 0, 0, w, h);
            return (i, Cover("Signs", parent));
        }
        RectTransform Badge(Transform parent, float side)
        {
            var b = Area("Badge", parent, 0, 0, side, side);
            Draw("Picture", b, null, 0, 0, side, side).preserveAspect = true;
            return b;
        }

        // ---- in the corner
        var corner = Area("Corner", root, 12, 12, 320, 270, Vector2.zero);
        map.corner = corner.gameObject.AddComponent<CanvasGroup>();
        map.corner.blocksRaycasts = false;
        (map.small, map.smallSigns) = Paper_(corner, "scroll_small", 320, 270);
        map.smallEdge = new Vector2(118, 104);
        Draw("Rose", map.smallSigns, rose, -90, 72, 48, 48);
        map.smallBadge = Badge(map.smallSigns, 46);
        map.smallArrow = Draw("You", map.smallSigns, tip, 0, 0, 36, 36).rectTransform;
        var key = Draw("Key", corner, Wood("key", 18), -19, 34, 42, 38, new Vector2(1, 0));
        Write("Letter", key.transform, "M", 20, Ink, 0, 2, 40, 36);

        // ---- the big scroll, on the left so that he sees where he walks, above the line with the keys of the ride
        map.panel = Window("Big Scroll", root, new Vector2(-90, -160), 10, 104, 800, 690, Vector2.zero);
        map.panel.smallest = .7f;
        var large = map.panel.transform;
        (map.big, map.bigSigns) = Paper_(large, "scroll_big", 800, 690);
        map.bigEdge = new Vector2(300, 264);
        var north = Draw("Rose", map.bigSigns, rose, -232, 196, 124, 124);
        Write("North", north.transform, "N", 26, ink, 0, 76, 40, 32);
        map.bigBadge = Badge(map.bigSigns, 76);
        var words = Write("Label", map.bigBadge, "", 25, ink, 0, -50, 260, 32);
        var halo = words.gameObject.AddComponent<Outline>();
        halo.effectColor = new Color(1, .95f, .78f, .95f);
        halo.effectDistance = new Vector2(2, -2);
        map.bigArrow = Draw("You", map.bigSigns, tip, 0, 0, 56, 56).rectTransform;
        void Hint(string cap, string what, float x, float wide)
        {
            var k = Draw("Key", large, Wood("key", 18), x, -372, wide, 38);
            Write("Letter", k.transform, cap, 19, Ink, 0, 2, wide, 34);
            Write("Text", large, what, 22, Cream, x + wide / 2 + 70, -371, 120, 34, TextAnchor.MiddleLeft, true);
        }
        Hint("M", "Close", -350, 42);
        Hint("Wheel", "Zoom", -190, 84);
        Hint("Hold M", "Small map", -20, 84);
        map.panel.gameObject.SetActive(false);
        return root.gameObject;
    }
}
