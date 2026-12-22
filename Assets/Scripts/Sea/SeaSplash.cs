using UnityEngine;

/// Water that flies up: when something falls into the sea, and round the legs of whoever wades in it. HotZones adds it to itself.
public class SeaSplash : MonoBehaviour
{
    static SeaSplash instance;

    WaiterMotor player;
    AudioClip plunge;
    readonly AudioClip[] steps = new AudioClip[4];
    AudioSource[] voices;
    int next;

    ParticleSystem spray;
    Material water;
    Mesh drop;
    readonly Ring[] rings = new Ring[8];
    int nextRing;

    /// Foam that runs out over the water and gets thinner.
    class Ring { public Transform at; public Mesh mesh; public Vector3[] points; public float age, life, size, ground; }
    const int Corners = 24;
    bool wet;
    float quiet;

    void Awake()
    {
        instance = this;
        plunge = Resources.Load<AudioClip>("Audio/Step_Water_Jump_1");
        for (int i = 0; i < steps.Length; i++) steps[i] = Resources.Load<AudioClip>("Audio/Step_Water_Walk_" + (i + 1));
        Build();
        voices = new AudioSource[4];
        for (int i = 0; i < voices.Length; i++)
        {
            voices[i] = new GameObject("Splash Voice").AddComponent<AudioSource>();
            voices[i].transform.SetParent(transform, false);
            voices[i].playOnAwake = false;
            voices[i].spatialBlend = 1;
            voices[i].minDistance = 2.5f;
            voices[i].maxDistance = 40;
        }
    }

    void Start()
    {
        player = FindAnyObjectByType<WaiterMotor>();
        if (!player) return;
        player.Stepped += Step;
        player.Landed += Land;
    }

    void OnDestroy()
    {
        if (player) { player.Stepped -= Step; player.Landed -= Land; }
        Destroy(drop);
        Destroy(water);
        foreach (var r in rings) if (r != null) Destroy(r.mesh);
        if (instance == this) instance = null;
    }

    void Build()
    {
        water = new Material(GetComponent<HotZones>().spray.GetComponent<ParticleSystemRenderer>().sharedMaterial) { name = "Splash" };
        water.SetColor("_BaseColor", new Color(1.05f, 1.3f, 1.38f));
        // a drop with a tail
        Vector3 nose = Vector3.forward * .55f, tail = Vector3.back * .95f;
        var v = new Vector3[24];
        for (int i = 0; i < 4; i++)
        {
            Vector3 a = Quaternion.Euler(0, 0, i * 90) * Vector3.right * .42f, b = Quaternion.Euler(0, 0, i * 90 + 90) * Vector3.right * .42f;
            (v[i * 6], v[i * 6 + 1], v[i * 6 + 2]) = (nose, a, b);
            (v[i * 6 + 3], v[i * 6 + 4], v[i * 6 + 5]) = (tail, b, a);
        }
        var t = new int[24];
        for (int i = 0; i < 24; i++) t[i] = i;
        drop = new Mesh { name = "Drop", vertices = v, triangles = t };
        drop.RecalculateNormals();

        spray = new GameObject("Splash").AddComponent<ParticleSystem>();
        spray.transform.SetParent(transform, false);
        var main = spray.main;
        main.loop = main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1;
        main.maxParticles = 500;
        var emission = spray.emission;
        emission.enabled = false;
        var shape = spray.shape;
        shape.enabled = false;
        var size = spray.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, new AnimationCurve(new Keyframe(0, 1), new Keyframe(.6f, .9f), new Keyframe(1, 0)));
        var look = spray.GetComponent<ParticleSystemRenderer>();
        look.renderMode = ParticleSystemRenderMode.Mesh;
        look.mesh = drop;
        look.alignment = ParticleSystemRenderSpace.Velocity;
        look.sharedMaterial = water;
        look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        for (int i = 0; i < rings.Length; i++)
        {
            var r = rings[i] = new Ring { at = new GameObject("Splash Ring").transform, points = new Vector3[Corners * 2] };
            r.at.SetParent(transform, false);
            var tris = new int[Corners * 6];
            for (int k = 0; k < Corners; k++)
            {
                int a = k * 2, b = (k + 1) % Corners * 2;
                new[] { a, a + 1, b + 1, a, b + 1, b }.CopyTo(tris, k * 6);
            }
            var up = new Vector3[Corners * 2];
            System.Array.Fill(up, Vector3.up);
            r.mesh = new Mesh { name = "Ring", vertices = r.points, normals = up, triangles = tris };
            r.at.gameObject.AddComponent<MeshFilter>().sharedMesh = r.mesh;
            var m = r.at.gameObject.AddComponent<MeshRenderer>();
            m.sharedMaterial = water;
            m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.at.gameObject.SetActive(false);
        }
    }

    void Spread(Vector3 at, float strength)
    {
        var r = rings[nextRing++ % rings.Length];
        r.at.position = at;
        r.age = 0;
        r.life = Mathf.Lerp(.5f, 1.15f, strength);
        r.size = Mathf.Lerp(.22f, 1.05f, strength);
        r.ground = SeaSurface.Away(new Vector2(at.x, at.z), out _);
        Shape(r);
        r.at.gameObject.SetActive(true);
    }

    /// Every corner lies on the water where it is.
    void Shape(Ring r)
    {
        float k = r.age / r.life, far = r.size * (.3f + .7f * (1 - (1 - k) * (1 - k))), wide = r.size * .2f * (1 - k) * Mathf.Min(1, .35f + k * 4);
        Vector3 c = r.at.position;
        float over = .018f + .1f * Mathf.InverseLerp(1, 9, r.ground);      // the triangles of the sea are big out there
        for (int i = 0; i < Corners; i++)
        {
            float a = i * 2 * Mathf.PI / Corners, uneven = 1 + .035f * Mathf.Sin(i * 1.7f + r.size * 40);
            var side = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
            for (int e = 0; e < 2; e++)
            {
                Vector3 p = side * ((far + (e == 0 ? -wide : wide) * .5f) * uneven);
                p.y = SeaSurface.Height(new Vector2(c.x + p.x, c.z + p.z), r.ground) + over - c.y;
                r.points[i * 2 + e] = p;
            }
        }
        r.mesh.vertices = r.points;
        r.mesh.RecalculateBounds();
    }

    // ------------------------------------------------------------------ whoever wades
    /// How deep the feet are under water; below zero when they are dry.
    float Depth(out Vector3 surface)
    {
        surface = player.transform.position;
        if (player.Ride != null || surface.y > .1f) return -1;
        var p = new Vector2(surface.x, surface.z);
        float away = SeaSurface.Away(p, out _);
        if (away < -.5f) return -1;
        float feet = surface.y;
        surface.y = SeaSurface.Height(p, away);
        return surface.y - feet;
    }

    void Update()
    {
        quiet -= Time.deltaTime;
        foreach (var r in rings)
        {
            if (!r.at.gameObject.activeSelf) continue;
            if ((r.age += Time.deltaTime) >= r.life) r.at.gameObject.SetActive(false); else Shape(r);
        }
        if (!player) return;
        float depth = Depth(out Vector3 at);
        if (wet ? depth > -.03f : depth < .03f) return;       // a wave that comes and goes is not a step into the water
        wet = !wet;
        if (!wet || quiet > 0) return;
        quiet = .8f;
        Make(at + Ahead * .15f, Mathf.Lerp(.3f, .55f, player.HorizontalSpeed / 5));
    }

    Vector3 Ahead { get { Vector3 v = player.Velocity; v.y = 0; return Vector3.ClampMagnitude(v, 1); } }

    void Step()
    {
        if (Depth(out Vector3 at) < .03f) return;
        if (quiet < .15f) Make(at + Ahead * .3f, Mathf.Lerp(.1f, .34f, player.HorizontalSpeed / 5));
    }

    void Land(float fall)
    {
        if (fall < 1 || Depth(out Vector3 at) < .02f) return;
        quiet = .4f;
        Make(at, Mathf.Lerp(.3f, .7f, fall / 6));
    }

    // ------------------------------------------------------------------ the splash
    /// 'strength' 0 is a foot, 1 something that is thrown in with all one's might.
    public static void Make(Vector3 at, float strength)
    {
        if (!instance) return;
        strength = Mathf.Clamp01(strength);
        var spray = instance.spray;
        instance.Spread(at, strength);
        float wide = Mathf.Lerp(.08f, .3f, strength);
        void Drop(Vector3 position, Vector3 velocity, float size, float life) => spray.Emit(new ParticleSystem.EmitParams { position = position, velocity = velocity, startSize = size, startLifetime = life }, 1);

        // a crown that opens to all sides
        int crown = Mathf.RoundToInt(Mathf.Lerp(9, 40, strength));
        for (int i = 0; i < crown; i++)
        {
            float a = (i + Random.value * .7f) / crown * 2 * Mathf.PI;
            var side = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            float up = Mathf.Lerp(1.1f, 3.4f, strength) * Random.Range(.65f, 1.1f);
            Drop(at + side * wide, side * (up * Random.Range(.3f, .5f)) + Vector3.up * up, Random.Range(.03f, .065f) * Mathf.Lerp(.9f, 1.5f, strength), Random.Range(.35f, .6f) * Mathf.Lerp(.7f, 1.5f, strength));
        }
        // what shoots up in the middle when the water closes again
        int jet = Mathf.RoundToInt(strength * 14);
        for (int i = 0; i < jet; i++)
        {
            Vector2 s = Random.insideUnitCircle * .09f;
            Drop(at + new Vector3(s.x, 0, s.y), new Vector3(s.x * 3, Mathf.Lerp(1.6f, 4.6f, strength) * Random.Range(.5f, 1), s.y * 3), Random.Range(.045f, .095f), Random.Range(.5f, .95f));
        }
        var v = instance.voices[instance.next++ % instance.voices.Length];
        v.transform.position = at;
        v.pitch = Random.Range(.9f, 1.12f) * Mathf.Lerp(1.2f, .85f, strength);
        v.PlayOneShot(strength > .25f ? instance.plunge : instance.steps[Random.Range(0, 4)], Mathf.Lerp(.14f, .8f, strength) * GameSettings.Effects);
    }

    /// Rushing water that gets darker and dies away, with a few drops that fall back.
    static AudioClip Noise(string name, float seconds, float decay, float bright, int drops)
    {
        const int rate = 44100;
        var random = new System.Random(name.Length);
        var d = new float[(int)(rate * seconds)];
        float low = 0, lower = 0, most = 0;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)rate;
            low += ((float)random.NextDouble() * 2 - 1 - low) * Mathf.Lerp(bright, bright * .3f, t / seconds);
            lower += (low - lower) * .012f;
            d[i] = (low - lower) * Mathf.Min(1, t * 160) * Mathf.Exp(-decay * t) * (1 - t / seconds);
        }
        foreach (float x in d) most = Mathf.Max(most, Mathf.Abs(x));
        for (int i = 0; i < d.Length; i++) d[i] *= .75f / most;
        for (int k = 0; k < drops; k++)
        {
            int from = (int)(d.Length * (.25f + .6f * (float)random.NextDouble()));
            float pitch = 600 + 900 * (float)random.NextDouble();
            for (int i = from; i < d.Length; i++) { float t = (i - from) / (float)rate; d[i] += Mathf.Sin(2 * Mathf.PI * (pitch + 3000 * t) * t) * Mathf.Exp(-55 * t) * Mathf.Min(1, t * 700) * .1f; }
        }
        var clip = AudioClip.Create(name, d.Length, 1, rate, false);
        clip.SetData(d, 0);
        return clip;
    }
}
