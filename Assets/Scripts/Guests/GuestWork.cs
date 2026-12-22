using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// Working instead of dining: going to an exact spot, holding something, reaching for a worktop.
public partial class Guest
{
    /// Slips past people in a narrow kitchen.
    public bool Nimble { get; set; }
    /// Has been getting nowhere for a while.
    public bool Stuck => patience > 2;
    /// The last walk ended where it should.
    public bool Arrived { get; private set; }

    [Tooltip("From the middle of the body to the front of the belly. Whoever works here keeps that much room to the furniture.")]
    public float belly = .3f;

    const float Knee = .34f, Chest = 1.02f;
    static readonly Collider[] touching = new Collider[24];
    CapsuleCollider room4Belly;

    /// Moves a spot out of everything the body would stand in. Only sideways, never up or down.
    Vector3 OutOfFurniture(Vector3 p)
    {
        if (!room4Belly)
        {
            var t = new GameObject("Belly") { layer = 2 }.transform;       // Ignore Raycast
            t.SetParent(transform, false);
            room4Belly = t.gameObject.AddComponent<CapsuleCollider>();
            room4Belly.isTrigger = true;       // only used to measure
            room4Belly.radius = belly;
            room4Belly.height = Chest - Knee + 2 * belly;
        }
        for (int round = 0; round < 4; round++)
        {
            Vector3 middle = p + Vector3.up * ((Knee + Chest) / 2), half = Vector3.up * ((Chest - Knee) / 2), most = Vector3.zero;
            int n = Physics.OverlapCapsuleNonAlloc(middle - half, middle + half, belly, touching, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var c = touching[i];
                if (c.attachedRigidbody) continue;       // people and doors make way
                if (!Physics.ComputePenetration(room4Belly, middle, Quaternion.identity, c, c.transform.position, c.transform.rotation, out Vector3 way, out float deep)) continue;
                way.y = 0;
                // over or under an edge the shortest way out is up, but a person can only step back
                if (way.magnitude < .5f) way = Flat(p - c.ClosestPointOnBounds(p));
                if (way.sqrMagnitude > .0001f && deep > most.magnitude) most = way.normalized * deep;
            }
            if (most.magnitude < .002f) break;
            p += most;
        }
        return p;
    }

    /// The closest one can stand to that spot without the belly being in the furniture: straight back from it.
    Vector3 StandClear(Vector3 spot, float face)
    {
        Vector3 back = Quaternion.Euler(0, face, 0) * Vector3.back;
        for (float d = 0; d < .4f; d += .01f)
        {
            Vector3 p = spot + back * d;
            if (Flat(OutOfFurniture(p) - p).magnitude < .004f) return p;
        }
        return OutOfFurniture(spot);       // no room behind either: the middle of what there is
    }

    Vector3 reachPoint;

    /// Where something is carried: in front of the chest.
    public Vector3 HoldPoint => transform.position + Forward * .5f + Vector3.up * Mathf.Max(hipHeight + .33f, CarryAbove);
    /// Never carries anything lower than this: whoever works at a counter has to get over its edge.
    public float CarryAbove { get; set; }
    public Vector3 Ahead => Forward;

    /// Walks there and stands exactly on the spot, facing the given way. The spot may be closer to furniture than one can walk.
    public void WorkAt(Vector3 spot, float face) { Arrived = false; Run(ToWork(spot, face)); }

    IEnumerator ToWork(Vector3 spot, float face)
    {
        if (Nimble) spot = StandClear(spot, face);
        yield return null;      // so that 'Busy' is true at least for a moment
        Vector3 near = spot;
        if (NavMesh.SamplePosition(spot, out var hit, 1, NavMesh.AllAreas)) near = new Vector3(hit.position.x, spot.y, hit.position.z);
        if (Flat(position - spot).magnitude > .3f) yield return Travel(near);
        if (Flat(position - near).magnitude < .5f) yield return Shift(spot, face, .035f);
        for (float t = 0; t < 1.5f && Mathf.Abs(Mathf.DeltaAngle(yaw, face)) > 5; t += Time.deltaTime) { Advance(Vector3.zero, face); yield return null; }
        Arrived = Flat(position - spot).magnitude < .12f;
    }

    public void StopWalking()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
    }

    /// Hands follow this thing from now on, wherever it is moved.
    public void Grasp(Transform thing, float radius, float height, bool both)
    {
        dish = thing;
        dishRadius = radius;
        dishHeight = height;
        Arms(Hold.Food, both ? Hold.Food : Left);
    }

    Transform inLeft;
    float leftRadius, leftHeight;
    Hold Left => tray ? Hold.Tray : inLeft ? Hold.Food : Hold.Swing;

    Transform tray;
    /// What sticks out beside whoever carries a tray; nobody should walk through it.
    public Vector3? TrayOut => tray && tray.gameObject.activeInHierarchy ? tray.position : (Vector3?)null;

    /// From now on the left hand belongs to this tray, wherever it is moved.
    public void HoldTray(Transform t)
    {
        tray = t;
        Change(left, Left);
    }


    public Quaternion Facing => Quaternion.Euler(0, yaw, 0);
    public Vector3 LeftShoulder => chest.TransformPoint(armL.root);

    /// How high a tray has to be here: over the heads of everybody it comes near, as far as the arm can lift it.
    public float OverHeads(GuestRoom among, Vector3 at, float radius)
    {
        float high = at.y, most = LeftShoulder.y + .88f;
        if (!among) return high;
        Vector3 soon = at + velocity * .3f;
        foreach (var g in among.Everyone)
        {
            if (!g || g == this || !g.isActiveAndEnabled) continue;
            Vector3 h = g.head.position;
            float top = h.y + g.crown + .06f;
            if (top < at.y || top > most) continue;
            float far = Mathf.Min(new Vector2(at.x - h.x, at.z - h.z).magnitude, new Vector2(soon.x - h.x, soon.z - h.z).magnitude);
            high = Mathf.Max(high, Mathf.Lerp(top, at.y, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(radius + .44f, radius + .85f, far))));
        }
        return high;
    }

    /// Beside somebody who sits there it keeps its distance, as long as it is not above them.
    public Vector3 Beside(GuestRoom among, Vector3 at, float radius)
    {
        for (int again = 0; again < 3; again++)
        {
            if (among)
                foreach (var g in among.Everyone)
                {
                    if (!g || g == this || !g.isActiveAndEnabled) continue;
                    Vector3 h = g.head.position, off = at - h;
                    if (at.y > h.y + g.crown + .03f || at.y < g.hips.position.y) continue;
                    off.y = 0;
                    float far = off.magnitude, little = radius + .36f - far;
                    if (little > 0 && far > .01f) at += off / far * Mathf.Min(little, .3f);
                }
            at = OutOfFace(at, radius);
        }
        return at;
    }

    /// Leaning forward brings the face over the tray: then it moves away, ahead and to the left.
    public Vector3 OutOfFace(Vector3 at, float radius)
    {
        Vector3 up = head.up, h = head.position;
        if (at.y > h.y + crown) return at;
        Vector3 middle = h + up * ((at.y - h.y) / Mathf.Max(.3f, up.y)), off = at - middle;
        off.y = 0;
        float far = off.magnitude;
        if (far < .01f) return at;
        off /= far;
        float need = radius + Mathf.Lerp(.31f, Mathf.Max(.31f, chin.z + .02f), Mathf.Clamp01(Vector3.Dot(off, Forward) * 1.3f)), little = need - far;
        if (little <= 0) return at;
        Vector3 way = (off - Right * Mathf.Min(.8f, little * 5)).normalized, p = middle + way * need;
        return new Vector3(p.x, at.y, p.z);
    }

    /// A wave that leaves the other hand alone.
    public void WaveRight(Vector3 who, float seconds)
    {
        LookAt(who, seconds);
        dish = null;
        Change(right, Hold.Wave);
    }

    /// The left hand keeps hold of this, whatever the right one does; nothing = it is free again.
    public void KeepInLeft(Transform thing, float radius = 0, float height = 0)
    {
        inLeft = thing;
        leftRadius = radius;
        leftHeight = height;
        Change(left, Left);
    }

    public Vector3 LeftHoldPoint => HoldPoint - Right * .24f;

    /// The right hand goes to a point in the world.
    public void ReachOut(Vector3 at)
    {
        reachPoint = at;
        Arms(Hold.Point, Left);
    }

    const float PalmLength = .1f;       // from the wrist to the middle of the palm
    Transform cloth;
    Vector3 clothSlip;
    float clothTurn;
    bool clothHeld;
    /// The palm has arrived on the cloth.
    public bool HandOnCloth => clothHeld && right.hold == Hold.Wipe;

    /// The right palm lies flat on this cloth and goes to a point on the worktop. The hand moves the cloth, never the other way round.
    public void Wipe(Transform what, Vector3 at)
    {
        if (cloth != what || right.hold != Hold.Wipe) clothHeld = false;
        cloth = what;
        reachPoint = at;
        Arms(Hold.Wipe, inLeft || tray ? Left : Hold.Hips);
    }

    void MoveCloth(bool arrived, Vector3 palm, float dt)
    {
        if (!arrived || !cloth) return;
        float heading = Heading(-armR.end.up);       // the way the fingers point
        if (!clothHeld)
        {
            clothHeld = true;
            clothSlip = Flat(cloth.position - palm);
            clothTurn = cloth.eulerAngles.y - heading;
        }
        clothSlip = Vector3.MoveTowards(clothSlip, Vector3.zero, .15f * dt);
        cloth.SetPositionAndRotation(new Vector3(palm.x + clothSlip.x, cloth.position.y, palm.z + clothSlip.z), Quaternion.Euler(0, heading + clothTurn, 0));
    }

    /// Both arms up and waving: over here!
    public void Beckon(Vector3 who, float seconds)
    {
        LookAt(who, seconds);
        dish = null;
        Arms(Hold.Wave, Hold.Wave);
    }

    public void LetGo(bool onHips = false)
    {
        dish = null;
        if (onHips && !inLeft && !tray) Arms(Hold.Hips, Hold.Hips); else Arms(Hold.Swing, Left);
    }

    public void Lean(float degrees) => wantLean = degrees;
}
