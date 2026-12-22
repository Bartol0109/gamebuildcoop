using UnityEngine;

/// A jetty: starts on the beach at its origin and goes out to sea along +Z. The boat lies on its right side.
/// One can walk on it but not fall off it, and the invisible edge of the island lets one through here.
public class Jetty : MonoBehaviour
{
    public const float Length = 14.5f, Half = 1.1f, Top = .42f;
    const float Ramp = 2.4f, Side = 2.4f, Out = 8.2f;

    public Vector2 Foot => new Vector2(transform.position.x, transform.position.z);
    public Vector2 Along => new Vector2(transform.forward.x, transform.forward.z);

    /// Where the boat waits: which way it looks, and the middle of it on the water.
    public float MooringYaw => transform.eulerAngles.y;
    public Vector2 Mooring { get { var p = transform.TransformPoint(Side, 0, Out); return new Vector2(p.x, p.z); } }

    /// The nearest point of its middle line, as far as it reaches over the water.
    public Vector2 Nearest(Vector2 p, float from = Ramp, float shorter = 0) => Foot + Along * Mathf.Clamp(Vector2.Dot(p - Foot, Along), from, Length - shorter);

    /// How far a boat is from the part of it that stands in the water.
    public float Distance(Vector2 boat) => (Nearest(boat) - boat).magnitude;

    /// Where a boat has to go next to get to its berth: round the end of the jetty if it is on the other side.
    public Vector2 WayIn(Vector2 boat, out bool last)
    {
        Vector3 p = transform.InverseTransformPoint(new Vector3(boat.x, 0, boat.y));
        last = p.x > Side - .5f;
        if (last) return Mooring;
        var via = p.z < Length + 2.2f ? new Vector3(Mathf.Min(p.x, -Side - .3f), 0, Length + 3.2f) : new Vector3(Side + .6f, 0, Length + 3);
        via = transform.TransformPoint(via);
        return new Vector2(via.x, via.z);
    }

    /// Where somebody steps onto the planks from a boat that lies here.
    public Vector3 Step(Vector2 boat)
    {
        Vector2 p = Nearest(boat, Ramp + .6f, .6f);
        p += Vector2.ClampMagnitude(boat - p, .45f);
        return new Vector3(p.x, transform.position.y + Top + .03f, p.y);
    }

    /// The walls round an island end where a jetty begins. Each wall is a box along its own Z.
    public void OpenWall(BoxCollider wall)
    {
        var t = wall.transform;
        Vector3 f = t.InverseTransformPoint(transform.position) - wall.center, d = t.InverseTransformDirection(transform.forward);
        if (Mathf.Abs(d.x) < .2f) return;
        float way = -f.x / d.x, at = f.z + way * d.z, gap = (Half + .16f + wall.size.x / 2 * Mathf.Abs(d.z)) / Mathf.Abs(d.x), half = wall.size.z / 2;
        if (way < 0 || way > Length || at - gap > half || at + gap < -half) return;
        Vector3 size = wall.size, centre = wall.center;
        Part(wall, -half, at - gap);
        Part(wall.gameObject.AddComponent<BoxCollider>(), at + gap, half);

        void Part(BoxCollider box, float from, float to)
        {
            box.enabled = to - from > .02f;
            box.size = new Vector3(size.x, size.y, Mathf.Max(.02f, to - from));
            box.center = new Vector3(centre.x, centre.y, centre.z + (from + to) / 2);
        }
    }
}
