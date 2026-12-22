using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;

/// One guest: walks, sits down, gets up. The body itself is in GuestPose.cs and eating in GuestMeal.cs;
/// what the guest wants in the restaurant is decided by CustomerController.
[DefaultExecutionOrder(40)]
public partial class Guest : MonoBehaviour
{
    public enum State { Away, Walking, Settling, Seated }

    [Header("Walk")]
    public float walkSpeed = .95f;

    /// 1 is a stroll; somebody who storms out is faster.
    public float Pace { get; set; } = 1;

    public State Current { get; private set; } = State.Away;
    public Seat Seat { get; private set; }
    public Vector3 Velocity => velocity;
    /// Time in the current state, in seconds.
    public float Since { get; private set; }
    /// Free to be sent somewhere: settled in a chair, nothing else going on.
    public bool Idle => Current == State.Seated && routine == null;
    public bool Busy => routine != null;

    GuestRoom room;
    Coroutine routine;
    Vector3 position, velocity, push;
    float yaw, yawVelocity, steer, patience;

    readonly RaycastHit[] hits = new RaycastHit[12];
    static readonly float[] Directions = { 0, 18, -18, 38, -38, 62, -62, 88, -88 };

    // ------------------------------------------------------------------ orders
    public void Join(GuestRoom r) => room = r;

    /// Stands at the roadside from now on, looking where they are going.
    public void Appear(Vector3 from, Vector3 toward)
    {
        ForgetHouse();
        CameFrom = null;
        position = Ground(from);
        yaw = Heading(toward - from);
        velocity = push = Vector3.zero;
        sit = yawVelocity = seatFeet = footR.seated = footL.seated = hop = hopLean = steer = patience = 0;
        talkTime = laughTime = gazeTime = bite = chew = wantLean = wantTip = 0;
        DropCutlery();
        dish = inLeft = null;
        biting = null;
        remaining.Clear();
        PutUmbrellaAway();
        poseKnown = right.posed = left.posed = false;
        Pace = 1;
        anger = joy = default;
        helloTime = 0;
        Arms(Hold.Swing, Hold.Swing);
        Plant();
        gameObject.SetActive(true);
        Set(State.Walking);
        if (WantsUmbrella && !SeatingManager.UnderRoof(position)) TakeUmbrella(true);
        Pose(.02f);
    }

    public void Go(Vector3 goal) => Run(Travel(goal));

    /// Walks to a chair that was already given to this guest, and sits down.
    public void TakeChair(Seat seat)
    {
        Seat = seat;
        seat.Taken = this;
        Run(ToChair());
    }

    /// Another chair, on the way to the first one.
    public void ChangeChair(Seat seat)
    {
        LeaveSeat();
        TakeChair(seat);
    }

    public void StandUp() => Run(FromChair());

    /// Gone at once; the chair is free and back in its place.
    public void Vanish()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        ForgetHouse();
        LeaveSeat();
        Set(State.Away);
        gameObject.SetActive(false);
    }

    void LeaveSeat()
    {
        if (!Seat) return;
        Seat.Slide(0);
        if (Seat.Taken == this) Seat.Taken = null;
        Seat = null;
    }

    void Set(State s) { Current = s; Since = 0; }
    void Run(IEnumerator what)
    {
        if (routine != null) StopCoroutine(routine);
        if (fork) DropCutlery();
        routine = StartCoroutine(Wrap(what));
    }
    IEnumerator Wrap(IEnumerator what) { yield return what; routine = null; }

    IEnumerator ToChair()
    {
        yield return Travel(Seat.Point(.78f, -.58f));
        yield return SitDown();
    }

    IEnumerator FromChair()
    {
        yield return GetUp();
        LeaveSeat();
    }
    // ------------------------------------------------------------------ chair
    /// Nobody should be caught between a chair and the next table.
    bool ChairFree => !room || (room.PlayerDistance(Seat.Point(0, -.75f)) > .8f && room.PlayerDistance(Seat.Point(.4f, -.2f)) > .8f && room.PlayerDistance(position) > .7f);

    IEnumerator SitDown()
    {
        Set(State.Settling);
        float side = Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, Seat.Forward), -Seat.Outward));   // the hand on the chair's side
        while (!ChairFree) { Advance(Vector3.zero, Seat.Yaw); yield return null; }

        // pull it out by the backrest
        LookAt(Seat.Middle + Vector3.up * .6f, 1.4f);
        if (side > 0) Arms(Hold.Chair, Hold.Swing); else Arms(Hold.Swing, Hold.Chair);
        for (float t = 0; t < .5f; t += Time.deltaTime) { Advance(Vector3.zero, Seat.Yaw); yield return null; }
        for (float t = 0; t < 1; t += Time.deltaTime / .75f)
        {
            Seat.Slide(Mathf.SmoothStep(0, Seat.Open, t));
            Advance(Vector3.zero, Seat.Yaw);
            yield return null;
        }
        Seat.Slide(Seat.Open);
        Arms(Hold.Swing, Hold.Swing);

        // in between the chair and the table, already turning to face it
        Vector3 stand = Seat.Point(0, -Seat.Open + Step);
        yield return Shift(Seat.Point(.66f, -.1f), Seat.Yaw - side * 25, .2f);
        yield return Shift(stand, Seat.Yaw, .035f);

        yield return Lower(position, Seat.Middle + Seat.Forward * SeatForward, 0, 1, 1.05f);
        seatFeet = 1;
        Arms(Hold.Table, Hold.Table);
        yield return Scoot(Seat.Open, Tucked, 2, .42f);
        velocity = push = Vector3.zero;
        Set(State.Seated);
        RestArms(false);
    }

    IEnumerator GetUp()
    {
        while (!ChairFree) yield return null;
        Set(State.Settling);
        LookAt(Seat.Point(.5f, .5f) + Vector3.up, 1);
        Arms(Hold.Table, Hold.Table);
        yield return Pause(.35f);
        Plant(Seat.Point(0, -Seat.Open + Step), Seat.Yaw);
        seatFeet = 0;
        yield return Scoot(Tucked, Seat.Open, 2, .38f);
        Vector3 stand = Seat.Point(0, -Seat.Open + Step);
        yield return Lower(position, stand, 1, 0, .95f);
        Arms(Hold.Swing, Hold.Swing);

        float side = Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, Seat.Forward), Seat.Outward));
        yield return Shift(Seat.Point(.66f, -.1f), Seat.Yaw + side * 50, .18f);
        yield return Shift(Seat.Point(.78f, -.58f), Seat.Yaw, .05f);
        // tuck it in again
        side = -side;
        LookAt(Seat.Middle + Vector3.up * .6f, 1.2f);
        if (side > 0) Arms(Hold.Chair, Hold.Swing); else Arms(Hold.Swing, Hold.Chair);
        for (float t = 0; t < .4f; t += Time.deltaTime) { Advance(Vector3.zero, Seat.Yaw); yield return null; }
        for (float t = 0; t < 1; t += Time.deltaTime / .7f)
        {
            Seat.Slide(Mathf.SmoothStep(Seat.Open, 0, t));
            Advance(Vector3.zero, Seat.Yaw);
            yield return null;
        }
        Seat.Slide(0);
        Arms(Hold.Swing, Hold.Swing);
        Set(State.Walking);
    }

    /// The seat of the trousers leads: back and down together, the chest tips forward for balance.
    IEnumerator Lower(Vector3 from, Vector3 to, float sitFrom, float sitTo, float seconds)
    {
        for (float t = 0; t < 1; t += Time.deltaTime / seconds)
        {
            if (Time.deltaTime == 0) { yield return null; continue; }
            float k = t * t * t * (t * (t * 6 - 15) + 10);
            sit = Mathf.Lerp(sitFrom, sitTo, k);
            Vector3 p = Vector3.Lerp(from, to, sitTo > sitFrom ? Mathf.Clamp01(k * 1.15f) : Mathf.Clamp01(k * 1.15f - .15f));
            position = new Vector3(p.x, position.y, p.z);
            velocity = Vector3.SmoothDamp(velocity, Vector3.zero, ref push, .12f);      // only the feet still care
            yaw = Mathf.SmoothDampAngle(yaw, Seat.Yaw, ref yawVelocity, .15f);
            yield return null;
        }
        sit = sitTo;
        position = new Vector3(to.x, position.y, to.z);
    }

    /// Little hops with the chair.
    IEnumerator Scoot(float from, float to, int hops, float seconds)
    {
        for (int i = 0; i < hops; i++)
        {
            float a = Mathf.Lerp(from, to, (float)i / hops), b = Mathf.Lerp(from, to, (i + 1f) / hops);
            for (float t = 0; t < 1; t += Time.deltaTime / seconds)
            {
                Seat.Slide(Mathf.Lerp(a, b, Mathf.SmoothStep(0, 1, Mathf.Clamp01((t - .15f) / .7f))));
                hop = Mathf.Sin(t * Mathf.PI);
                hopLean = Mathf.Sin(t * Mathf.PI * 2) * Mathf.Sign(from - to);
                Follow();
                yield return null;
            }
        }
        hop = hopLean = 0;
        Seat.Slide(to);
        Follow();

        void Follow()
        {
            Vector3 p = Seat.Middle + Seat.Forward * SeatForward;
            position = new Vector3(p.x, position.y, p.z);
        }
    }

    // ------------------------------------------------------------------ walking
    IEnumerator Pause(float seconds)
    {
        for (float t = 0; t < seconds; t += Time.deltaTime) { if (sit < .5f) Advance(Vector3.zero, yaw); yield return null; }
    }

    /// A short move without path finding, facing whichever way is asked.
    IEnumerator Shift(Vector3 goal, float face, float close)
    {
        for (float t = 0; t < 6; t += Time.deltaTime)
        {
            Vector3 to = goal - position;
            to.y = 0;
            if (to.magnitude < close) break;
            bool blocked = room && room.PlayerDistance(position + to.normalized * .25f) < .5f;
            if (blocked) t -= Time.deltaTime;
            Advance(blocked ? Vector3.zero : to.normalized * Mathf.Clamp(to.magnitude * 3.2f, .12f, .62f * (Nimble ? Pace : 1)), face);
            yield return null;
        }
    }

    /// Follows the walkable floor. Aims a little ahead on the path, so corners become curves.
    /// 'over' are places to pass on the way.
    IEnumerator Travel(Vector3 goal, IReadOnlyList<Vector3> over = null)
    {
        Set(State.Walking);
        HomeTo = null;
        if (House) yield return ComeOut();
        if (IsLounging || !NavMesh.SamplePosition(position, out _, 1.5f, NavMesh.AllAreas)) yield return WalkOntoNavMesh();
        var path = new NavMeshPath();
        Vector3[] corners = null;
        float walked = 0, length = 0, replan = 0, limit = 120;
        int passed = 0;
        bool partial = false;
        for (float t = 0; t < limit; t += Time.deltaTime)
        {
            replan -= Time.deltaTime;
            if (corners == null || replan <= 0 && patience > 1.5f)
            {
                if (!NavMesh.SamplePosition(position, out var a, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(goal, out var b, 1f, NavMesh.AllAreas)
                    || !NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path)) { Debug.LogWarning($"{name} finds no way to {goal}", this); yield break; }
                corners = path.corners;
                partial = path.status == NavMeshPathStatus.PathPartial;
                if (over != null && passed < over.Count && Over(a.position, b.position, over, passed, path, out bool cut) is Vector3[] way) { corners = way; partial = cut; }
                if (corners.Length < 2) corners = new[] { a.position, b.position };
                walked = 0;
                replan = 2;
                length = 0;
                for (int i = 1; i < corners.Length; i++) length += Flat(corners[i] - corners[i - 1]).magnitude;
                limit = Mathf.Max(limit, t + length * 3);
            }
            // never falls behind its own progress
            while (walked < length && Flat(Along(corners, walked) - position).magnitude < .55f) walked += .04f;
            while (over != null && passed < over.Count && Flat(over[passed] - position).magnitude < 1.3f) passed++;
            if (partial && walked >= length && length > 3) { partial = false; corners = null; replan = 0; yield return null; continue; }     // the way was too long to find in one go
            Vector3 aim = walked >= length ? goal : Along(corners, walked);
            Vector3 to = Flat(aim - position);
            float left = length - walked + to.magnitude;
            float miss = Flat(goal - position).magnitude;
            if (walked >= length && miss < .07f || patience > 3 && miss < 1.4f && Current == State.Walking && sit == 0 && !ToSeat(goal)) break;

            Vector3 wish = Steer(to.normalized, out float free);
            float speed = walkSpeed * Pace * Mathf.Clamp(left / .75f, .16f, 1) * free;
            float turn = Mathf.Abs(Mathf.DeltaAngle(yaw, Heading(wish)));
            speed *= Mathf.Lerp(1, .25f, Mathf.InverseLerp(40, 120, turn));
            patience = free < .2f ? patience + Time.deltaTime : Mathf.Max(0, patience - Time.deltaTime * (Nimble ? 2 : .7f));
            Advance(wish * speed, left > .35f ? Heading(wish) : yaw);
            yield return null;
        }
        patience = 0;
    }

    /// The way through all the places still to pass, or null when one of them can't be reached.
    static Vector3[] Over(Vector3 from, Vector3 goal, IReadOnlyList<Vector3> over, int passed, NavMeshPath path, out bool partial)
    {
        var all = new List<Vector3> { from };
        partial = false;
        for (int i = passed; i <= over.Count; i++)
        {
            Vector3 to = i < over.Count ? over[i] : goal;
            if (Flat(to - all[all.Count - 1]).magnitude < .05f) continue;
            if (!NavMesh.CalculatePath(all[all.Count - 1], to, NavMesh.AllAreas, path)) return null;
            var c = path.corners;
            for (int k = 1; k < c.Length; k++) all.Add(c[k]);
            if (path.status == NavMeshPathStatus.PathPartial) { partial = true; break; }
        }
        return all.ToArray();
    }

    bool ToSeat(Vector3 goal) => Seat && Flat(Seat.Point(.78f, -.58f) - goal).magnitude < .1f;

    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
    static float Heading(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

    static Vector3 Along(Vector3[] corners, float distance)
    {
        for (int i = 1; i < corners.Length; i++)
        {
            float d = Flat(corners[i] - corners[i - 1]).magnitude;
            if (distance <= d) return Vector3.Lerp(corners[i - 1], corners[i], distance / Mathf.Max(d, .0001f));
            distance -= d;
        }
        return corners[corners.Length - 1];
    }

    /// 0 - 1: how ready they are to squeeze past others. Grows while they get nowhere, so two groups can never block each other for good.
    float Tight => Mathf.InverseLerp(2, 7, patience);

    /// Looks for the most open direction close to the wanted one. 'free' drops to 0 when there is none.
    Vector3 Steer(Vector3 wish, out float free)
    {
        float best = -99;
        Vector3 result = wish;
        free = 1;
        float bestAngle = 0;
        foreach (float angle in Directions)
        {
            Vector3 dir = Quaternion.Euler(0, angle, 0) * wish;
            float open = room ? room.Clearance(this, position, dir, 1.6f, Tight) : 1.6f;
            if (angle != 0 && open > .5f && NavMesh.Raycast(position, position + dir * .7f, out var edge, NavMesh.AllAreas)) open = Mathf.Min(open, edge.distance);
            float score = open - Mathf.Abs(angle) * .0075f - Mathf.Abs(angle - steer) * .003f;
            if (angle > 0 && !Nimble) score += .12f;        // everybody keeps to the right, so people who meet step apart
            if (score <= best) continue;
            best = score;
            result = dir;
            bestAngle = angle;
            free = Mathf.Clamp01((open - .08f) / .55f);
        }
        steer = Mathf.MoveTowards(steer, bestAngle, 160 * Time.deltaTime);
        return free > 0 ? Quaternion.Euler(0, steer, 0) * wish : wish;
    }

    void Advance(Vector3 wanted, float face)
    {
        float dt = Time.deltaTime;
        if (dt == 0) return;     // paused
        velocity = Vector3.SmoothDamp(velocity, wanted, ref push, .16f, 8, dt);
        if (wanted == Vector3.zero && velocity.magnitude < .01f) velocity = Vector3.zero;
        if (room) velocity = room.KeepApart(this, position, velocity, Tight);
        position += velocity * dt;
        if (Nimble) position = OutOfFurniture(position);
        yaw = Mathf.SmoothDampAngle(yaw, face, ref yawVelocity, .24f, 260, dt);
    }

    /// No floor they walk on is higher than this.
    [System.NonSerialized] public float highest = .25f;

    /// The floor under a point. Chairs and people have bodies, scenery doesn't.
    Vector3 Ground(Vector3 p)
    {
        int n = Physics.RaycastNonAlloc(new Vector3(p.x, highest + .2f, p.z), Vector3.down, hits, highest + .95f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
        float y = -99;
        for (int i = 0; i < n; i++) if (!hits[i].rigidbody && hits[i].normal.y > .7f && hits[i].point.y < highest) y = Mathf.Max(y, hits[i].point.y);
        return new Vector3(p.x, y > -90 ? y : position.y, p.z);
    }

    void Update()
    {
        Since += Time.deltaTime;
        if (Current == State.Seated) Fidget();
        else if (Current == State.Walking && routine == null) Advance(Vector3.zero, yaw);      // just standing there
        Umbrella(Time.deltaTime);
    }

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, .05f);
        if (dt > 0) { if (IsLounging) PoseLounging(dt); else Pose(dt); }
    }
}
