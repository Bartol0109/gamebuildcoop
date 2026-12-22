using System.Collections.Generic;
using UnityEngine;

/// What stands on a table, seen as upright cylinders: where there is still room for something, and what a hand has to go round.
public static class TableTop
{
    public struct Thing
    {
        public Vector3 at;
        public float radius, height;
        /// Nothing = it belongs to the table.
        public Carryable item;
    }

    /// Half of the table top: across, and along the side with two chairs.
    public static readonly Vector2 Half = new Vector2(.46f, .635f);

    /// The number in the middle, two sauces and the napkins at one end. They are part of the table.
    static readonly Vector4[] Always = { new Vector4(0, 0, .068f, .141f), new Vector4(-.06f, .54f, .031f, .17f), new Vector4(.02f, .54f, .031f, .17f), new Vector4(.13f, .54f, .056f, .14f) };

    class Look { public float time = -9; public readonly List<Thing> things = new List<Thing>(); }
    class Coming { public Transform table; public Thing thing; public float until; }

    static readonly Dictionary<Transform, Look> looks = new Dictionary<Transform, Look>();
    static readonly List<Coming> coming = new List<Coming>();
    static readonly List<Renderer> parts = new List<Renderer>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() { looks.Clear(); coming.Clear(); }

    /// Everything standing on this table. Looked up a few times a second, for all who sit there together.
    public static List<Thing> On(Transform table)
    {
        if (!looks.TryGetValue(table, out var look)) looks[table] = look = new Look();
        if (Time.time >= look.time && Time.time < look.time + .12f) return look.things;
        look.time = Time.time;
        look.things.Clear();
        foreach (var a in Always) look.things.Add(new Thing { at = table.TransformPoint(a.x, Seat.TableTop, a.y), radius = a.z, height = a.w });
        foreach (var c in Carryable.All)
        {
            if (c.IsHeld || c.IsBroken || c.IsOnTray) continue;
            Vector3 p = table.InverseTransformPoint(c.transform.position);
            if (Mathf.Abs(p.y - Seat.TableTop) < .05f && Mathf.Abs(p.x) < Half.x + .06f && Mathf.Abs(p.z) < Half.y + .06f) Add(look.things, c, c.transform.position);
        }
        for (int i = coming.Count - 1; i >= 0; i--)
            if (Time.time > coming[i].until || !coming[i].thing.item) coming.RemoveAt(i); else if (coming[i].table == table) Add(look.things, coming[i].thing.item, coming[i].thing.at);
        return look.things;
    }

    /// Something is on its way to this spot: whoever has a hand there takes it away.
    public static void Expect(Transform table, Carryable item, Vector3 at)
    {
        coming.Add(new Coming { table = table, thing = new Thing { item = item, at = at }, until = Time.time + .7f });
        if (looks.TryGetValue(table, out var look)) look.time = -9;
    }

    /// A plate is wide and low, and what lies on it narrower and higher.
    public static void Add(List<Thing> to, Carryable c, Vector3 at)
    {
        if (!c.plate && !c.onPalm) { to.Add(new Thing { item = c, at = at, radius = Mathf.Min(c.radius, c.Girth), height = c.height }); return; }
        to.Add(new Thing { item = c, at = at, radius = c.radius - .005f, height = .034f });
        float high = Tall(c);
        if (high > .04f) to.Add(new Thing { item = c, at = at, radius = Mathf.Min(c.radius * .84f, high < .1f ? .12f : 1), height = Mathf.Min(high, c.height + .02f) });
    }

    /// How high it really is right now: a fish is flat, and a burger gets lower with every layer that is missing.
    public static float Tall(Carryable c)
    {
        float high = 0;
        c.GetComponentsInChildren(parts);
        foreach (var r in parts) if (r.enabled) high = Mathf.Max(high, r.bounds.max.y - c.transform.position.y);
        return high;
    }

    /// How far a point would have to go up to be over whatever is there; it begins a little before the edge, so that a hand glides over it.
    public static float Rise(List<Thing> things, Vector3 p, float margin, Carryable but)
    {
        float most = 0;
        foreach (var t in things)
        {
            if (but && t.item == but) continue;
            float over = t.at.y + t.height + margin - p.y;
            if (over <= most || p.y < t.at.y - .06f) continue;
            float x = p.x - t.at.x, z = p.z - t.at.z, off = Mathf.Sqrt(x * x + z * z) - t.radius - margin;
            if (off < .06f) most = Mathf.Max(most, over * Mathf.SmoothStep(1, 0, off / .06f));
        }
        return most;
    }

    /// How deep a point is inside something, with a margin around it.
    public static float Inside(List<Thing> things, Vector3 p, float margin, Carryable but)
    {
        float most = 0;
        foreach (var t in things)
        {
            if (but && t.item == but) continue;
            float under = t.at.y + t.height + margin - p.y;
            if (under <= most || p.y < t.at.y - .02f) continue;
            float x = p.x - t.at.x, z = p.z - t.at.z;
            most = Mathf.Max(most, Mathf.Min(under, t.radius + margin - Mathf.Sqrt(x * x + z * z)));
        }
        return most;
    }

    /// How far fingers close until they touch something round. The palm lies against it, 'along' is where its middle is, from the wrist;
    /// then the palm's length and half the thickness of palm and fingers.
    public static float Curl(float radius, float along, float palm, float flesh, float finger)
    {
        float x = radius + flesh, y = palm - along, far = Mathf.Sqrt(x * x + y * y);
        return (Mathf.Atan2(x, -y) - Mathf.Asin(Mathf.Clamp01((radius + finger) / far))) * Mathf.Rad2Deg;
    }

    // ------------------------------------------------------------------ laying the table
    /// Where things belong in front of a chair (outward, and from the edge towards the middle), the best place first:
    /// food in the middle, the drink on the inner side beside the hand, so that both hands get round the food, and the fries behind.
    static readonly Vector2[] food = { new Vector2(0, .172f), new Vector2(.05f, .175f), new Vector2(-.04f, .19f) },
        fries = { new Vector2(-.207f, .3415f), new Vector2(-.24f, .335f), new Vector2(.1f, .41f), new Vector2(-.27f, .3f) },
        friesAlone = { new Vector2(0, .16f), new Vector2(-.05f, .18f), new Vector2(-.24f, .335f) },
        drinks = { new Vector2(-.32f, .12f), new Vector2(-.04f, .405f), new Vector2(.07f, .4f), new Vector2(-.31f, .28f), new Vector2(-.13f, .39f) },
        boards = { new Vector2(-.312f, .172f), new Vector2(-.29f, .27f), new Vector2(-.255f, .34f), new Vector2(0, .33f), new Vector2(0, .172f) };

    public static Vector2[] Places(Carryable item, bool alone)
    {
        item.TryGetComponent(out Servable s);
        if (item.onPalm) return boards;
        if (!item.plate) return drinks;
        return s && s.product && s.product.fried || item.ToldFried ? alone ? friesAlone : fries : food;
    }

    public static Vector3 Spot(Seat seat, Vector2 place)
    {
        // square to the table: the chairs stand a little askew
        Vector3 p = seat.Point(place.x, 0) + Vector3.ProjectOnPlane(seat.Forward, seat.Outward).normalized * (Seat.Edge + place.y);
        p.y = seat.table.position.y + Seat.TableTop + .002f;
        return p;
    }

    /// Is this spot free of the things that belong to the table?
    public static bool Clear(Transform table, Vector3 p, float radius)
    {
        Vector3 q = table.InverseTransformPoint(p);
        foreach (var a in Always) if (new Vector2(q.x - a.x, q.z - a.y).magnitude < a.z + radius - .014f) return false;
        return true;
    }

    /// Food faces the guest. A handle points to the middle and a little ahead, where neither the fingers around it nor the hands at the plate are.
    public static Quaternion Facing(Seat seat, Carryable item, Vector3 spot)
    {
        int cup = item.CupKind;
        if (cup != (int)CupSize.Mug && cup != (int)CupSize.Small) return Quaternion.LookRotation(-seat.Forward);
        float inner = -Mathf.Sign(Vector3.Dot(spot - seat.Point(0, 0), seat.Outward));
        Vector3 handle = seat.Outward * (inner * .82f) + seat.Forward * .57f;
        return Quaternion.LookRotation(-handle) * Quaternion.Euler(0, cup == (int)CupSize.Small ? SmallHandle : 0, 0);
    }

    /// The handle of the coffee cup is on another side than the mug's.
    const float SmallHandle = 90;
}
