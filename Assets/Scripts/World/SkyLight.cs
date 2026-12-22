using System;
using System.Linq;
using UnityEngine;

/// The light of the hour and of the weather: sun and moon, sky, haze, and the lamps that come on in the evening.
[DefaultExecutionOrder(50)]
public class SkyLight : MonoBehaviour
{
    [Serializable]
    public struct Mood
    {
        public float hour;
        public Color top, horizon, light;
        public float power;
        public Color above, around, below;
    }

    public Light sun;
    public Material sky;
    [Tooltip("The light at these hours; everything between is mixed.")]
    public Mood[] moods = Standard;
    [Tooltip("Where the sun goes down; the moon takes over the same light then.")]
    public float rises = 6, sets = 20;
    public float highest = 62;
    public Vector3 moon = new Vector3(48, 128, 0);

    [Header("Lamps")]
    [Tooltip("Always on, but in the evening they are all there is.")]
    public Light[] inside = new Light[0];
    public float insideAtNight = 1.9f;
    [Tooltip("Only on when it is dark.")]
    public Light[] outside = new Light[0];
    public Renderer[] bulbs = new Renderer[0];

    /// 0 - 1
    public float Dark { get; private set; }

    static Color C(float r, float g, float b) => new Color(r, g, b);
    static Mood[] Standard => new[]
    {
        new Mood { hour = 9,     top = C(.36f, .66f, .9f),  horizon = C(.7f, .87f, .92f),  light = C(1, .91f, .76f),   power = 1.3f,  above = C(.57f, .68f, .8f), around = C(.62f, .6f, .56f),  below = C(.54f, .46f, .35f) },
        new Mood { hour = 11.5f, top = C(.33f, .68f, .92f), horizon = C(.62f, .85f, .94f), light = C(1, .95f, .85f),   power = 1.42f, above = C(.58f, .7f, .82f), around = C(.62f, .6f, .55f),  below = C(.55f, .46f, .34f) },
        new Mood { hour = 16.5f, top = C(.34f, .66f, .9f),  horizon = C(.66f, .85f, .91f), light = C(1, .92f, .78f),   power = 1.4f,  above = C(.58f, .69f, .8f), around = C(.62f, .59f, .54f), below = C(.55f, .45f, .33f) },
        new Mood { hour = 18.4f, top = C(.4f, .56f, .78f),  horizon = C(1, .78f, .55f),    light = C(1, .72f, .42f),   power = 1.25f, above = C(.56f, .57f, .65f), around = C(.64f, .53f, .45f), below = C(.48f, .37f, .28f) },
        new Mood { hour = 19.4f, top = C(.25f, .28f, .5f),  horizon = C(.96f, .52f, .38f), light = C(1, .5f, .28f),    power = .7f,   above = C(.4f, .39f, .54f), around = C(.46f, .37f, .4f),  below = C(.32f, .25f, .25f) },
        new Mood { hour = 19.97f, top = C(.1f, .13f, .29f), horizon = C(.42f, .3f, .4f),   light = C(1, .5f, .4f),     power = 0,     above = C(.25f, .28f, .44f), around = C(.24f, .24f, .35f), below = C(.17f, .17f, .22f) },
        new Mood { hour = 20.03f, top = C(.095f, .125f, .28f), horizon = C(.4f, .29f, .4f), light = C(.55f, .68f, 1),  power = 0,     above = C(.25f, .28f, .44f), around = C(.24f, .24f, .35f), below = C(.17f, .17f, .22f) },
        new Mood { hour = 20.7f, top = C(.03f, .055f, .16f), horizon = C(.1f, .16f, .3f),  light = C(.55f, .68f, 1),   power = .42f,  above = C(.2f, .25f, .42f), around = C(.17f, .2f, .33f),  below = C(.12f, .14f, .21f) },
        new Mood { hour = 24,    top = C(.025f, .045f, .14f), horizon = C(.08f, .13f, .26f), light = C(.55f, .68f, 1), power = .42f,  above = C(.19f, .24f, .4f), around = C(.16f, .19f, .31f), below = C(.11f, .13f, .2f) },
    };

    float[] power, street;
    float shadows, fogEnd;

    void Awake()
    {
        power = inside.Select(l => l.intensity).ToArray();
        street = outside.Select(l => l.intensity).ToArray();
        shadows = sun.shadowStrength;
        fogEnd = RenderSettings.fogEndDistance;
        sky = new Material(sky);
        RenderSettings.skybox = sky;
        if (Camera.main) Camera.main.clearFlags = CameraClearFlags.Skybox;
    }

    void OnDestroy() => Destroy(sky);

    void Start() => Apply();
    void LateUpdate() => Apply();

    Mood At(float hour)
    {
        int i = 0;
        while (i < moods.Length - 2 && moods[i + 1].hour < hour) i++;
        Mood a = moods[i], b = moods[i + 1];
        float t = Mathf.Clamp01((hour - a.hour) / (b.hour - a.hour));
        Color Mix(Color x, Color y) => Color.Lerp(x, y, t);
        return new Mood { top = Mix(a.top, b.top), horizon = Mix(a.horizon, b.horizon), light = Mix(a.light, b.light), power = Mathf.Lerp(a.power, b.power, t), above = Mix(a.above, b.above), around = Mix(a.around, b.around), below = Mix(a.below, b.below) };
    }

    /// The same brightness without the colour, a little towards blue.
    static Color Grey(Color c, float bright)
    {
        float g = c.grayscale * bright;
        return new Color(g * .95f, g, g * 1.06f);
    }

    void Apply()
    {
        var day = DayCycle.Instance;
        var weather = Weather.Instance;
        if (!day || !weather) return;
        float hour = day.Hour, cover = Mathf.InverseLerp(.15f, 1, weather.Cover), rain = weather.Rain;
        var m = At(hour);

        bool up = hour < sets;
        float way = (hour - rises) / (sets - rises);
        sun.transform.rotation = up ? Quaternion.Euler(Mathf.Max(3, highest * Mathf.Sin(way * Mathf.PI)), Mathf.Lerp(-80, 98, way), 0) : Quaternion.Euler(moon);
        sun.color = Color.Lerp(m.light, Grey(m.light, 1), cover * .8f);
        sun.intensity = m.power * Mathf.Lerp(1, up ? .3f : .7f, cover) * (1 - .25f * rain);
        sun.shadowStrength = shadows * Mathf.Lerp(1, .5f, cover);

        float dim = 1 - (.13f * cover + .13f * rain) * (up ? 1 : .25f);
        Color top = Color.Lerp(m.top, Grey(Color.Lerp(m.top, m.horizon, .55f), .92f), cover * .92f) * dim, low = Color.Lerp(m.horizon, Grey(m.horizon, .95f), cover * .85f) * dim;
        RenderSettings.ambientSkyColor = Color.Lerp(m.above, Grey(m.above, 1), cover * (up ? .7f : .35f)) * dim;
        RenderSettings.ambientEquatorColor = Color.Lerp(m.around, Grey(m.around, 1), cover * (up ? .7f : .35f)) * dim;
        RenderSettings.ambientGroundColor = Color.Lerp(m.below, Grey(m.below, 1), cover * .5f) * dim;
        RenderSettings.fogColor = low;
        RenderSettings.fogEndDistance = fogEnd * (1 - .3f * rain);

        Dark = Mathf.Max(Mathf.SmoothStep(0, 1, Mathf.InverseLerp(19, 20, hour)), .3f * rain);
        RenderSettings.reflectionIntensity = 1 - .85f * Dark;
        for (int i = 0; i < inside.Length; i++) inside[i].intensity = power[i] * Mathf.Lerp(1, insideAtNight, Dark);
        for (int i = 0; i < outside.Length; i++)      // one after the other, not all at once
        {
            float on = Mathf.Clamp01((Dark - .45f - i * 7 % 5 * .06f) * 8);
            outside[i].enabled = on > 0;
            outside[i].intensity = street[i] * on;
        }
        bool glow = Dark > .5f;
        foreach (var b in bulbs) if (b.enabled != glow) b.enabled = glow;

        Vector3 to = -sun.transform.forward;
        sky.SetColor("_Top", top);
        sky.SetColor("_Horizon", low);
        sky.SetColor("_Glow", m.light);
        sky.SetVector("_Body", new Vector4(to.x, to.y, to.z, up ? 1 : 0));
        sky.SetFloat("_Clear", 1 - Mathf.Clamp01(cover * 1.25f));
        sky.SetFloat("_Cover", weather.Cover);
        sky.SetFloat("_Stars", Mathf.InverseLerp(20, 21, hour));
        sky.SetColor("_Cloud", Color.Lerp(Color.Lerp(low, Color.white, up ? .75f * Mathf.Clamp01(m.power) : .06f), low * .9f, cover));
        Shader.SetGlobalColor("_RainColor", Color.Lerp(low, Color.white, .25f * (1 - Dark)));
    }
}
