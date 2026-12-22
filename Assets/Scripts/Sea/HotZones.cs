using System.Collections.Generic;
using UnityEngine;

/// Places at sea with more and better fish, each marked by a buoy and by fish that jump around it.
/// After a number of catches a place is empty, and the fish gather somewhere else.
public class HotZones : MonoBehaviour
{
    public class Zone
    {
        public Transform buoy, jumper;
        public Vector2 at;
        public int left;
        public float away, next, jump = 1;
        public Vector3 from, to;
    }

    public static HotZones Instance { get; private set; }

    public GameObject buoy, jumper;
    [Tooltip("White drops of sea water.")]
    public ParticleSystem spray;
    public int count = 3;
    public float radius = 13;
    [Tooltip("How many fish can be caught in one place, the least and the most.")]
    public Vector2Int fish = new Vector2Int(6, 10);
    [Tooltip("Metres from the nearest beach.")]
    public Vector2 offshore = new Vector2(18, 36);
    public float apart = 45;
    [Tooltip("Where they can be: x and z of the corner, width and depth.")]
    public Rect waters = new Rect(-70, -60, 190, 200);

    readonly List<Zone> zones = new List<Zone>();
    public IReadOnlyList<Zone> All => zones;

    void Awake()
    {
        Instance = this;
        gameObject.AddComponent<SeaSplash>();
        for (int i = 0; i < count; i++)
        {
            var z = new Zone { buoy = Instantiate(buoy, transform).transform, jumper = Instantiate(jumper, transform).transform };
            z.buoy.name = "Hot Zone";
            z.jumper.gameObject.SetActive(false);
            Settle(z);
            zones.Add(z);
        }
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    void Settle(Zone z)
    {
        z.left = Random.Range(fish.x, fish.y + 1);
        for (int i = 0; i < 400; i++)
        {
            var p = new Vector2(Random.Range(waters.xMin, waters.xMax), Random.Range(waters.yMin, waters.yMax));
            float away = SeaSurface.Away(p, out _);
            if (away < offshore.x || away > offshore.y || (p - z.at).magnitude < apart || zones.Exists(o => o != z && (o.at - p).magnitude < apart)) continue;
            (z.at, z.away) = (p, away);
            break;
        }
        z.buoy.position = new Vector3(z.at.x, SeaSurface.Level, z.at.y);
    }

    /// The zone this place belongs to, or null.
    public Zone At(Vector2 p) => zones.Find(z => (z.at - p).magnitude < radius);

    /// One fish less. True when that was the last one and they have moved.
    public bool Caught(Zone z)
    {
        if (z != null && Coop.IsGuest) { CoopCast.Fished(CoopCast.Fishy.Zone, "", zones.IndexOf(z)); return z.left <= 1; }
        if (z == null || --z.left > 0) return false;
        Settle(z);
        return true;
    }

    /// In the game of a friend they are where the host has them.
    public void Told(int i, Vector2 at, int left)
    {
        if (i >= zones.Count) return;
        var z = zones[i];
        z.left = left;
        if (z.at == at) return;
        z.at = at;
        z.away = SeaSurface.Away(at, out _);
        z.jump = 1;
        z.jumper.gameObject.SetActive(false);
    }

    void Update()
    {
        foreach (var z in zones)
        {
            float y = SeaSurface.Height(z.at, z.away), t = Time.time + z.at.x;
            z.buoy.SetPositionAndRotation(new Vector3(z.at.x, y, z.at.y), Quaternion.Euler(Mathf.Sin(t * 1.1f) * 7, z.at.x * 20, Mathf.Sin(t * .9f + 1) * 7));
            if (z.jump >= 1)
            {
                if ((z.next -= Time.deltaTime) > 0) continue;
                z.next = Random.Range(.5f, 2.2f);
                z.jump = 0;
                Vector2 a = z.at + Random.insideUnitCircle.normalized * Random.Range(2, radius - 2), d = Random.insideUnitCircle.normalized * Random.Range(1.2f, 2.2f);
                z.from = new Vector3(a.x, y - .15f, a.y);
                z.to = z.from + new Vector3(d.x, 0, d.y);
                z.jumper.gameObject.SetActive(true);
                Splash(z.from + Vector3.up * .15f, 10);
            }
            z.jump += Time.deltaTime / .95f;
            z.jumper.position = Vector3.Lerp(z.from, z.to, z.jump) + Vector3.up * (Mathf.Sin(z.jump * Mathf.PI) * 1.1f);
            z.jumper.rotation = Swim(z.to - z.from + Vector3.up * (Mathf.Cos(z.jump * Mathf.PI) * 3.4f));
            if (z.jump < 1) continue;
            z.jumper.gameObject.SetActive(false);
            Splash(z.to + Vector3.up * .15f, 14);
        }
    }

    /// Something falls into the sea, or jumps out of it.
    public static void Splash(Vector3 at, int drops)
    {
        if (!Instance) return;
        for (int i = 0; i < drops; i++)
        {
            Vector2 side = Random.insideUnitCircle;
            Instance.spray.Emit(new ParticleSystem.EmitParams
            {
                position = at + new Vector3(side.x, 0, side.y) * .12f,
                velocity = new Vector3(side.x * 1.3f, Random.Range(1.2f, 3), side.y * 1.3f),
                startSize = Random.Range(.025f, .06f),
                startLifetime = Random.Range(.4f, .75f),
            }, 1);
        }
    }

    /// The fish models look along -X.
    static Quaternion Swim(Vector3 way) => Quaternion.LookRotation(way) * Quaternion.Euler(0, 90, 0);
}
