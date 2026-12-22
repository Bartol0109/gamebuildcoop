using System.Collections.Generic;
using UnityEngine;

/// What the water does, for everything that floats: the same waves as Shaders/Sea.shader, the same shores as Tools/make_map.py and make_islet.py.
public static class SeaSurface
{
    public const float Level = -.15f;
    /// Where the middle of the islet lies; CENTRE in make_islet.py.
    public static readonly Vector2 Islet = new Vector2(70, 104.7f);
    /// How it is turned: its jetty looks at the one of the main island. TURN in make_islet.py.
    public const float IsletYaw = 215;
    /// The third island, out to sea from the rental beach; COVE_CENTRE and COVE_TURN in make_cove.py.
    public static readonly Vector2 Cove = new Vector2(-137.7f, 71.6f);
    public const float CoveYaw = 112;

    const float Waves = .16f, Run = .04f;      // _Height and _Run of the shader

    // COAST in make_islet.py, in pixels of the plan: the shore of the island with the rental beach in the west
    static readonly Vector2[] mainPoints =
    {
        new(-690, 680), new(-640, 900), new(-660, 1200), new(-590, 1490), new(-330, 1760), new(80, 1930), new(600, 2030),
        new(1150, 2070), new(1750, 2030), new(2320, 1870), new(2760, 1580), new(3030, 1130), new(3130, 620), new(3110, 100), new(2960, -400), new(2650, -780), new(2230, -1040), new(1750, -1170),
        new(1300, -1200), new(930, -1180), new(520, -1080), new(150, -1030), new(-300, -1080), new(-800, -1120), new(-1250, -1010), new(-1530, -720), new(-1570, -380),
        new(-1400, -80), new(-1080, 110), new(-780, 290), new(-680, 480),
    };
    // ISLET in make_islet.py, in metres round its middle
    static readonly Vector2[] isletPoints =
    {
        new(17.5f, 1), new(15.5f, 7.5f), new(9, 12.5f), new(1.5f, 14), new(-7, 13), new(-14, 9), new(-17.5f, 2), new(-16, -6), new(-10, -12), new(-2, -14), new(7, -13), new(14, -8),
    };

    // COVE in make_cove.py
    static readonly Vector2[] covePoints =
    {
        new(25, 2), new(23, 10), new(16, 17), new(6, 21), new(-5, 21), new(-15, 17), new(-23, 10), new(-26, 1), new(-23, -9), new(-15, -16), new(-5, -20), new(6, -20), new(16, -16), new(23, -8),
    };

    static readonly Vector2[] mainShore = Smooth(System.Array.ConvertAll(mainPoints, p => new Vector2((p.x - 960) * .0225f, (540 - p.y) * .0225f)));
    static readonly Vector2[] isletShore = Smooth(System.Array.ConvertAll(isletPoints, p => Islet + Turned(p)));
    static readonly Vector2[] coveShore = Smooth(System.Array.ConvertAll(covePoints, p => Cove + Turned(p, CoveYaw)));

    public static IReadOnlyList<Vector2> CoveShore => coveShore;

    static Vector2 Turned(Vector2 p, float yaw = IsletYaw)
    {
        float a = yaw * Mathf.Deg2Rad;
        return new Vector2(p.x * Mathf.Cos(a) + p.y * Mathf.Sin(a), p.y * Mathf.Cos(a) - p.x * Mathf.Sin(a));
    }

    /// The shoreline of one of the two islands, all the way round.
    public static IReadOnlyList<Vector2> Shore(bool islet) => islet ? isletShore : mainShore;

    static Vector2[] Smooth(Vector2[] p)
    {
        int n = p.Length;
        var all = new List<Vector2>();
        for (int i = 0; i < n; i++)
        {
            Vector2 a = p[(i + n - 1) % n], b = p[i], c = p[(i + 1) % n], d = p[(i + 2) % n];
            for (int k = 0; k < 5; k++)
            {
                float t = k / 5f;
                all.Add(.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t));
            }
        }
        return all.ToArray();
    }

    static float Away(Vector2 p, Vector2[] shore, out Vector2 outward)
    {
        float best = float.MaxValue;
        Vector2 at = default;
        bool land = false;
        for (int i = 0, j = shore.Length - 1; i < shore.Length; j = i++)
        {
            Vector2 a = shore[j], b = shore[i], ab = b - a, q = a + ab * Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            float d = (p - q).sqrMagnitude;
            if (d < best) { best = d; at = q; }
            if (a.y > p.y != b.y > p.y && p.x < ab.x * (p.y - a.y) / ab.y + a.x) land = !land;
        }
        best = Mathf.Sqrt(best);
        outward = (p - at) / Mathf.Max(best, .0001f) * (land ? -1 : 1);
        return land ? -best : best;
    }

    /// Metres from the nearest beach, below zero on land; outward points to the open sea.
    public static float Away(Vector2 p, out Vector2 outward)
    {
        float main = Away(p, mainShore, out outward), small = Away(p, isletShore, out var other), cove = Away(p, coveShore, out var third);
        if (cove < main && cove < small) { outward = third; return cove; }
        if (small >= main) return main;
        outward = other;
        return small;
    }

    /// The same for one of the two islands.
    public static float Away(Vector2 p, bool islet, out Vector2 outward) => Away(p, islet ? isletShore : mainShore, out outward);

    /// Which of the two islands is nearer.
    /// Which island is nearest: 0 the main one, 1 the fishing islet, 2 the cove.
    public static int Nearest(Vector2 p)
    {
        float main = Away(p, mainShore, out _), small = Away(p, isletShore, out _), cove = Away(p, coveShore, out _);
        return cove < main && cove < small ? 2 : small < main ? 1 : 0;
    }

    public static bool NearIslet(Vector2 p) => Away(p, isletShore, out _) < Away(p, mainShore, out _);

    /// Playing together: seconds that the waves of the host are ahead of the clock here.
    public static float Shift
    {
        get => shift;
        set { shift = value; Shader.SetGlobalFloat("_SeaShift", value); }
    }
    static float shift;

    /// How high the water is there right now. 'away' is the distance from the beach.
    public static float Height(Vector2 p, float away)
    {
        float t = Time.timeSinceLevelLoad + shift, open = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1, 11, away));
        // in the rain mostly the long waves grow; the short ones would come over the side of the boat
        float big = 1 + Weather.Swell, small = 1 + Weather.Swell * .35f;
        float wave = (Mathf.Sin(p.x * .31f + p.y * .22f + t * 1.05f) * .45f + Mathf.Sin(p.x * -.19f + p.y * .47f + t * 1.35f) * .3f) * big
                   + (Mathf.Sin(p.x * .83f - p.y * .61f + t * 1.9f) * .15f + Mathf.Sin(p.x * 1.3f + p.y * 1.1f - t * 2.4f) * .1f) * small;
        float run = Mathf.Sin(t * .85f + Mathf.Sin(p.x * .13f) * 1.5f + Mathf.Sin(p.y * .11f) * 1.5f);
        return Level + wave * Waves * Mathf.Lerp(.1f, 1, open) + run * Run * (1 - open);
    }
}
