using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Footsteps of the player and of everybody close by, each floor with its own sound, and the summer around: the sea,
/// cicadas by day, crickets at night. The clips are in Resources/Audio (Essentials Series by NOX SOUND).
public class IslandSounds : MonoBehaviour
{
    enum Floor { Sand, Grass, Gravel, Wood, Tile, Rock, Metal }

    class Clips { public AudioClip[] walk, run; public AudioClip land; }

    const float Hears = 13;

    readonly Dictionary<Floor, Clips> clips = new Dictionary<Floor, Clips>();
    /// What the island is made of, looked down upon: "Island Floor" in Resources, one letter for each square. The land is one mesh with
    /// nine materials, which can't be asked in a finished game.
    byte[] map;
    const float Left = -42, Front = -40, Square = .25f;
    const int Wide = 384, Deep = 344;
    readonly Dictionary<Guest, float> walked = new Dictionary<Guest, float>();
    AudioSource[] voices;
    AudioSource cicadas, crickets;
    WaiterMotor player;
    GuestRoom room;
    float roof, look;
    int next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
        Ensure();
    }
    static void Loaded(Scene s, LoadSceneMode m) => Ensure();
    static void Ensure()
    {
        GameAudio.Shore = 1;
        if (FindAnyObjectByType<WaiterMotor>() && !FindAnyObjectByType<IslandSounds>()) new GameObject("Island Sounds").AddComponent<IslandSounds>();
    }

    static AudioClip Clip(string name) => Resources.Load<AudioClip>("Audio/" + name);
    static AudioClip[] Four(string name) => new[] { Clip(name + "_1"), Clip(name + "_2"), Clip(name + "_3"), Clip(name + "_4") };

    void Start()
    {
        var file = Resources.Load<TextAsset>("Audio/Island Floor");
        if (file && file.bytes.Length == Wide * Deep) map = file.bytes;
        foreach (Floor f in System.Enum.GetValues(typeof(Floor)))
            clips[f] = new Clips { walk = Four($"Step_{f}_Walk"), run = Four($"Step_{f}_Run"), land = Clip($"Step_{f}_Jump_1") };
        voices = new AudioSource[10];
        for (int i = 0; i < voices.Length; i++)
        {
            var v = voices[i] = new GameObject("Step").AddComponent<AudioSource>();
            v.transform.SetParent(transform, false);
            v.playOnAwake = false;
            v.minDistance = 1.5f;
            v.maxDistance = Hears + 2;
            v.rolloffMode = AudioRolloffMode.Linear;
        }
        cicadas = GameAudio.Loop(gameObject, Clip("Ambience_Cicadas"), 0);
        crickets = GameAudio.Loop(gameObject, Clip("Ambience_Night"), 0);
        player = FindAnyObjectByType<WaiterMotor>();
        room = FindAnyObjectByType<GuestRoom>();
        player.Stepped += Step;
        player.Landed += Land;
    }

    void OnDestroy() { if (player) { player.Stepped -= Step; player.Landed -= Land; } }

    // ------------------------------------------------------------------ steps
    void Step()
    {
        Vector3 at = player.transform.position;
        if (InSea(at)) return;       // that splashes already
        bool run = player.Stride > 1.1f;
        var c = clips[FloorAt(at)];
        Emit((run ? c.run : c.walk)[Random.Range(0, 4)], at, 0, run ? .5f : Mathf.Lerp(.14f, .34f, player.Stride));
    }

    void Land(float fall)
    {
        Vector3 at = player.transform.position;
        if (fall > 1.5f && !InSea(at)) Emit(clips[FloorAt(at)].land, at, 0, Mathf.Lerp(.35f, .7f, fall / 6));
    }

    static bool InSea(Vector3 p)
    {
        if (p.y > .1f) return false;
        var q = new Vector2(p.x, p.z);
        return SeaSurface.Height(q, SeaSurface.Away(q, out _)) > p.y + .03f;
    }

    void Emit(AudioClip clip, Vector3 at, float space, float volume)
    {
        if (!clip) return;
        var v = voices[next++ % voices.Length];
        v.transform.position = at;
        v.spatialBlend = space;
        v.pitch = Random.Range(.93f, 1.07f);
        v.PlayOneShot(clip, volume * GameSettings.Effects);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        Vector3 ear = player.transform.position;
        if (room)
            foreach (var g in room.Guests)
            {
                if (!g || !g.isActiveAndEnabled || (g.WorldPosition - ear).sqrMagnitude > Hears * Hears) continue;
                float speed = g.Velocity.magnitude;
                if (speed < .25f) continue;
                walked.TryGetValue(g, out float way);
                way += speed * dt;
                if (way > .58f)
                {
                    way = 0;
                    if (!g.GetComponentInChildren<WaiterRobot>()) Emit(clips[FloorAt(g.WorldPosition)].walk[Random.Range(0, 4)], g.WorldPosition, 1, .3f);      // a robot has wheels
                }
                walked[g] = way;
            }

        if ((look -= dt) <= 0)
        {
            look = .4f;
            roofed = Physics.Raycast(ear + Vector3.up * 1.6f, Vector3.up, 12, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
            var q = new Vector2(ear.x, ear.z);
            shore = Mathf.Lerp(1, .35f, Mathf.InverseLerp(4, 32, Mathf.Abs(SeaSurface.Away(q, out _))));
        }
        roof = Mathf.MoveTowards(roof, roofed ? 1 : 0, dt);
        float open = Mathf.Lerp(1, .5f, roof), hour = DayCycle.Instance ? DayCycle.Instance.Hour : 12, rain = Weather.Instance ? Weather.Instance.Rain : 0;
        float night = Mathf.Max(Mathf.InverseLerp(19.5f, 21, hour), Mathf.InverseLerp(6.5f, 5.5f, hour)), quiet = GameSettings.Effects * open * (1 - rain);
        cicadas.volume = Mathf.MoveTowards(cicadas.volume, .16f * (1 - night) * quiet, dt * .3f);
        crickets.volume = Mathf.MoveTowards(crickets.volume, .3f * night * quiet, dt * .3f);
        GameAudio.Shore = Mathf.MoveTowards(GameAudio.Shore, shore * open, dt * .6f);
    }
    bool roofed;
    float shore = 1;

    // ------------------------------------------------------------------ what one walks on
    Floor FloorAt(Vector3 p)
    {
        string m = MaterialAt(p);
        if (m != Island) return Kind(m);
        int x = Mathf.FloorToInt((p.x - Left) / Square), z = Mathf.FloorToInt((p.z - Front) / Square);
        return map == null || x < 0 || z < 0 || x >= Wide || z >= Deep ? Floor.Sand : (Floor)(map[z * Wide + x] - 'a');
    }
    const string Island = "island";

    static Floor Kind(string m)
    {
        bool Has(params string[] words) { foreach (var w in words) if (m.IndexOf(w, System.StringComparison.OrdinalIgnoreCase) >= 0) return true; return false; }
        if (Has("Sand")) return Floor.Sand;
        if (Has("Grass", "Lawn", "Hedge")) return Floor.Grass;
        if (Has("Gravel")) return Floor.Gravel;
        if (Has("wood", "Deck", "Pine", "Crate")) return Floor.Wood;
        if (Has("Floor", "Tile")) return Floor.Tile;
        if (Has("metal", "Car", "Tech")) return Floor.Metal;
        return Floor.Rock;
    }

    /// The name of the material under these feet.
    string MaterialAt(Vector3 p)
    {
        if (!Physics.Raycast(p + Vector3.up * .5f, Vector3.down, out var hit, 1.2f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) return "Sand";
        if (hit.collider.name == "Land") return Island;
        var r = hit.collider.GetComponentInParent<MeshRenderer>();
        var first = r && r.sharedMaterials.Length > 0 ? r.sharedMaterials[0] : null;       // builders put the floor first
        return first ? first.name : hit.collider.name;
    }

    /// For tests.
    public string Report(Vector3 p) => $"{FloorAt(p)} ({MaterialAt(p)})";
    public string Levels => $"cicadas {cicadas.volume:F2} crickets {crickets.volume:F2} shore {GameAudio.Shore:F2} voices {System.Array.FindAll(voices, v => v.isPlaying).Length}";
}
