using UnityEngine;
using Random = UnityEngine.Random;

public enum WeatherKind { Sunny, Cloudy, Rainy }

/// Mostly sunny, sometimes cloudy, now and then rain. It changes a few times a day, slowly: clouds come first, then the rain.
public class Weather : MonoBehaviour
{
    public static Weather Instance { get; private set; }

    [Tooltip("How often each kind comes, compared to the others.")]
    public float sunny = 65, cloudy = 23, rainy = 12;
    [Tooltip("Hours on the clock until it may change, from - to.")]
    public Vector2 lasts = new Vector2(2, 4.5f);
    [Tooltip("In the rain guests come this much slower.")]
    public float rainPause = 1.3f;
    [Tooltip("In the rain the big waves are higher by this much; 1 = twice as high.")]
    public float roughSea = 1.6f;
    public bool changing = true;

    [Header("Rain")]
    public MeshRenderer rain;
    public AudioClip sound;

    public WeatherKind Kind { get; private set; }
    /// 0 - 1: how much of the sky is covered, and how hard it rains.
    public float Cover { get; private set; }
    public float Rain { get; private set; }
    /// How rough the sea is, 0 - 1. It takes longer to come up than the rain, and longer to calm down.
    public float Storm { get; private set; }
    /// What that adds to the big waves. Shaders/Sea.shader gets the same number.
    public static float Swell => Instance ? Mathf.SmoothStep(0, 1, Instance.Storm) * Instance.roughSea : 0;
    public static bool Raining => Instance && Instance.Rain > .3f;
    public static float Pause => Raining ? Instance.rainPause : 1;

    const float Cell = .4f;
    static readonly Vector2 From = new Vector2(-42, -38), Size = new Vector2(94, 80);

    float until, muffled;
    AudioSource noise;
    /// The heights of the main island, and those round the player when they are anywhere else.
    Texture2D ground, away;
    Rect main, near;
    bool usesAway;
    Coroutine measuring;
    Mesh mesh;
    Transform eye;

    float WantedCover => Kind == WeatherKind.Sunny ? .15f : Kind == WeatherKind.Cloudy ? .82f : 1;

    void Awake()
    {
        Instance = this;
        Cover = WantedCover;
        noise = GameAudio.Loop(gameObject, Resources.Load<AudioClip>("Audio/Ambience_Rain") is { } heavy && heavy ? heavy : sound, 0);
        mesh = Drops(2600, 700);
        rain.GetComponent<MeshFilter>().sharedMesh = mesh;
        rain.enabled = false;
    }

    void Start()
    {
        eye = Camera.main ? Camera.main.transform : transform;
        until = DayCycle.Instance.starts + Random.Range(lasts.x, lasts.y);      // the first day begins with sun
        Measure();
    }

    void OnDestroy() { Destroy(mesh); Destroy(ground); Destroy(away); Shader.SetGlobalFloat("_Swell", 0); }

    public void Set(WeatherKind kind, bool atOnce = false)
    {
        if (kind != Kind && !atOnce)
        {
            if (kind == WeatherKind.Rainy) GameUI.Say("Dark clouds are coming, it will rain");
            else if (Kind == WeatherKind.Rainy) GameUI.Say("The rain is stopping");
        }
        Kind = kind;
        until = DayCycle.Instance.Hour + Random.Range(lasts.x, lasts.y);
        if (!atOnce) return;
        Cover = WantedCover;
        Rain = Storm = kind == WeatherKind.Rainy ? 1 : 0;
    }

    public void NewDay()
    {
        until = 0;
        Set(Pick(), true);
    }

    WeatherKind Pick()
    {
        float r = Random.value * (sunny + cloudy + rainy);
        return r < sunny ? WeatherKind.Sunny : r < sunny + cloudy ? WeatherKind.Cloudy : WeatherKind.Rainy;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (changing && DayCycle.Instance.Hour >= until) Set(Pick());
        Cover = Mathf.MoveTowards(Cover, WantedCover, dt / 24);
        Rain = Mathf.MoveTowards(Rain, Kind == WeatherKind.Rainy && Cover > .9f ? 1 : 0, dt / 10);

        if (Rain > 0 || Kind == WeatherKind.Rainy) Follow();
        rain.enabled = Rain > 0;
        Shader.SetGlobalFloat("_Rain", Rain);
        bool rough = Kind == WeatherKind.Rainy && Cover > .9f;
        Storm = Mathf.MoveTowards(Storm, rough ? 1 : 0, dt / (rough ? 18 : 30));
        Shader.SetGlobalFloat("_Swell", Swell);
        bool roof = Rain > 0 && Physics.Raycast(eye.position, Vector3.up, 12, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
        muffled = Mathf.MoveTowards(muffled, roof ? 1 : 0, dt * 2);
        noise.volume = Rain * GameSettings.Effects * Mathf.Lerp(.42f, .24f, muffled);
        noise.pitch = Mathf.Lerp(1, .86f, muffled);
    }

    /// How high the highest thing is everywhere, so that no drop falls through a roof.
    void Measure()
    {
        main = new Rect(From, Size);
        int w = Mathf.CeilToInt(Size.x / Cell), h = Mathf.CeilToInt(Size.y / Cell);
        var heights = new float[w * h];
        for (int y = 0; y < h; y++) Row(heights, y, w, From, false);
        ground = Heights(null, heights, w, h);
        Use(ground, From, w, h);
    }

    static void Row(float[] heights, int y, int w, Vector2 corner, bool still)
    {
        for (int x = 0; x < w; x++)
        {
            var from = new Vector3(corner.x + (x + .5f) * Cell, 25, corner.y + (y + .5f) * Cell);
            bool hits = Physics.Raycast(from, Vector3.down, out var hit, 30, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
            heights[y * w + x] = hits && !(still && hit.rigidbody) ? hit.point.y : -.35f;      // the boat won't stay there
        }
    }

    static Texture2D Heights(Texture2D into, float[] heights, int w, int h)
    {
        if (!into) into = new Texture2D(w, h, TextureFormat.RFloat, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        into.SetPixelData(heights, 0);
        into.Apply(false);
        return into;
    }

    static void Use(Texture2D heights, Vector2 corner, int w, int h)
    {
        Shader.SetGlobalTexture("_RainGround", heights);
        Shader.SetGlobalVector("_RainArea", new Vector4(corner.x, corner.y, 1 / (w * Cell), 1 / (h * Cell)));
    }

    const int Around = 140;      // cells

    /// Off the main island (the other islands, the far beach, the sea) the heights round the player are measured, a few rows in every frame.
    void Follow()
    {
        if (!eye) return;
        static bool Covers(Rect r, Vector3 p, float edge) => p.x - edge > r.xMin && p.x + edge < r.xMax && p.z - edge > r.yMin && p.z + edge < r.yMax;
        Vector3 at = eye.position;
        if (Covers(main, at, 11.5f))
        {
            if (usesAway) Use(ground, From, ground.width, ground.height);
            usesAway = false;
            return;
        }
        if (away && !usesAway && Covers(near, at, 11.5f)) { usesAway = true; Use(away, near.min, Around, Around); }
        if (measuring == null && !(away && Covers(near, at, 17))) measuring = StartCoroutine(MeasureRound(at));
    }

    System.Collections.IEnumerator MeasureRound(Vector3 middle)
    {
        const float side = Around * Cell;
        var corner = new Vector2(middle.x - side / 2, middle.z - side / 2);
        var heights = new float[Around * Around];
        for (int y = 0; y < Around; y++)
        {
            Row(heights, y, Around, corner, true);
            if (y % 10 == 9) yield return null;
        }
        away = Heights(away, heights, Around, Around);
        near = new Rect(corner, Vector2.one * side);
        usesAway = false;       // Follow takes it if it is needed
        measuring = null;
    }

    /// Streaks and little rings on the ground; the shader puts them round the camera and lets them fall.
    static Mesh Drops(int streaks, int rings)
    {
        int n = streaks + rings;
        var points = new Vector3[n * 4];
        var corners = new Vector4[n * 4];
        var tris = new int[n * 6];
        var random = new System.Random(7);
        for (int i = 0; i < n; i++)
        {
            var p = new Vector3((float)random.NextDouble(), (float)random.NextDouble(), (float)random.NextDouble());
            float id = (float)random.NextDouble();
            for (int k = 0; k < 4; k++)
            {
                points[i * 4 + k] = p;
                corners[i * 4 + k] = new Vector4(k % 2, k / 2, i < streaks ? 0 : 1, id);
            }
            new[] { 0, 2, 1, 1, 2, 3 }.CopyTo(tris, i * 6);
            for (int k = 0; k < 6; k++) tris[i * 6 + k] += i * 4;
        }
        var m = new Mesh { name = "Rain", vertices = points };
        m.SetUVs(0, corners);
        m.triangles = tris;
        m.bounds = new Bounds(Vector3.zero, Vector3.one * 1000);
        return m;
    }
}
