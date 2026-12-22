using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// Day and night, the weather, and the lamps of the evening.
public static partial class PlayerSceneBuilder
{
    static readonly Color Warm = new Color(1, .8f, .5f);

    /// Big meshes are lit by many lamps at night; this way there is no limit of eight for one object.
    static void ManyLights()
    {
        var renderer = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Settings/URP_Renderer.asset");
        var o = new SerializedObject(renderer);
        o.FindProperty("m_RenderingMode").intValue = 2;     // Forward+
        o.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(renderer);
    }

    static void BuildWorld(RestaurantManager restaurant, Transform inside)
    {
        ManyLights();
        var root = new GameObject("World").transform;
        var sky = root.gameObject.AddComponent<SkyLight>();
        sky.sun = RenderSettings.sun;
        sky.sky = Asset(Materials + "Sky.mat", () => new Material(Shader.Find("Restaurant/Sky")));
        sky.sky.shader = Shader.Find("Restaurant/Sky");
        sky.inside = inside.GetComponentsInChildren<Light>();

        var glowing = Paint("BulbGlow", new Color(1, .86f, .55f), "Unlit");
        var street = new List<Light>();
        var bulbs = new List<Renderer>();
        Renderer Bulb(Vector3 at, Vector3 size, PrimitiveType shape = PrimitiveType.Sphere)
        {
            var go = GameObject.CreatePrimitive(shape);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = "Glow";
            go.transform.SetParent(root, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = glowing;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.enabled = false;
            bulbs.Add(r);
            return r;
        }
        Light Lamp(Vector3 at, LightType type, float power, float range)
        {
            var l = Child("Evening Lamp", root).gameObject.AddComponent<Light>();
            l.transform.localPosition = at;
            l.transform.localRotation = Quaternion.Euler(90, 0, 0);
            l.type = type;
            l.color = Warm;
            l.intensity = power;
            l.range = range;
            l.shadows = LightShadows.None;
            l.enabled = false;
            street.Add(l);
            return l;
        }

        foreach (var post in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).Where(t => t.name == "LampPost" && (!t.parent || t.parent.name != "LampPost")))
        {
            var glass = Bulb(post.TransformPoint(0, 4.25f, .9f), new Vector3(.17f, .02f, .38f), PrimitiveType.Cube);
            glass.transform.rotation = post.rotation;
            var l = Lamp(post.TransformPoint(0, 4.2f, .9f), LightType.Spot, 34, 12);
            l.spotAngle = 128;
            l.innerSpotAngle = 50;
        }
        // the strings over the garden, exactly on the bulbs of Tools/make_map.py
        foreach (var (x0, y0, x1, y1) in new[] { (854f, 660f, 1625.75f, 900f), (1606f, 640f, 854f, 900f), (854f, 970f, 1630.5f, 1010f) })
            for (int k = 1; k < 25; k += 2)
                Bulb(Vector3.Lerp(Plan(x0, y0), Plan(x1, y1), k / 24f) + Vector3.up * (2.98f - Mathf.Sin(k / 24f * Mathf.PI) * .12f), Vector3.one * .112f);
        foreach (var (x, y) in new[] { (1110f, 838f), (1341f, 838f), (1560f, 838f), (1110f, 970f), (1341f, 970f), (1560f, 970f) }) Lamp(Plan(x, y, 2.3f), LightType.Point, 3.6f, 7);      // between the tables, not against a parasol
        foreach (var (x, y) in new[] { (660f, 505f), (660f, 700f), (660f, 922f), (960f, 470f), (1240f, 580f), (1500f, 450f) }) Bulb(Plan(x, y, 2.63f), Vector3.one * .15f);
        // where no lamp is needed by day
        foreach (var (x, y) in new[] { (660f, 700f), (1500f, 450f) }) Lamp(Plan(x, y, 2.1f), LightType.Point, 5, 9);
        Lamp(Plan(372, 701, 2.6f), LightType.Point, 4.5f, 7);        // in front of the entrance, below the name
        sky.outside = street.ToArray();
        sky.bulbs = bulbs.ToArray();

        var drops = Child("Rain", root).gameObject;
        drops.AddComponent<MeshFilter>();
        var rain = drops.AddComponent<MeshRenderer>();
        rain.sharedMaterial = Asset(Materials + "Rain.mat", () => new Material(Shader.Find("Restaurant/Rain")));
        rain.sharedMaterial.shader = Shader.Find("Restaurant/Rain");
        rain.shadowCastingMode = ShadowCastingMode.Off;
        rain.receiveShadows = false;
        var weather = root.gameObject.AddComponent<Weather>();
        weather.rain = rain;
        weather.sound = Clip("rain");

        var day = restaurant.gameObject.AddComponent<DayCycle>();
        day.weather = weather;
        day.screen = Object.FindAnyObjectByType<DayScreen>(FindObjectsInactive.Include);
        Debug.Log($"REPORT evening: {street.Count} lamps, {bulbs.Count} bulbs, {sky.inside.Length} inside");
    }

    static void BuildClock(Transform hud)
    {
        var board = Draw("Clock", hud, Wood("plank"), -24, -22, 250, 56, Vector2.one);
        var clock = board.gameObject.AddComponent<ClockHud>();
        clock.sunny = Icon("weather_sunny");
        clock.cloudy = Icon("weather_cloudy");
        clock.rainy = Icon("weather_rainy");
        clock.moon = Icon("weather_moon");
        clock.icon = Draw("Icon", board.transform, clock.sunny, -98, 2, 50, 50);
        clock.icon.preserveAspect = true;
        clock.time = Write("Time", board.transform, "09:30", 27, Cream, -22, 2, 100, 44);
        clock.day = Write("Day", board.transform, "Day 1", 20, new Color(.93f, .78f, .57f), 72, 1, 96, 40);
    }

    /// Over everything, but nothing can be clicked on it.
    static void BuildDayScreen(Transform root)
    {
        var all = Cover("Day Screen", root);
        var s = all.gameObject.AddComponent<DayScreen>();
        s.all = all.gameObject.AddComponent<CanvasGroup>();
        s.all.blocksRaycasts = s.all.interactable = false;
        s.all.alpha = 0;
        var dark = Cover("Dark", all).gameObject.AddComponent<Image>();
        dark.color = new Color(.035f, .03f, .06f);
        dark.raycastTarget = false;
        var words = Cover("Words", all);
        s.words = words.gameObject.AddComponent<CanvasGroup>();
        Draw("Board", words, Wood("panel"), 0, -10, 760, 440);
        Draw("Sign", words, Wood("title"), 0, 190, 880, 190);
        s.title = Write("Title", words, "", 54, Ink, 0, 209, 700, 90);
        s.lines = Write("Lines", words, "", 33, Ink, 0, -44, 660, 240);
        s.lines.lineSpacing = 1.25f;
    }
}
