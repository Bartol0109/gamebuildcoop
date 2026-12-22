using System.Collections.Generic;
using UnityEngine;

/// The free hand: look at food and click to take it, look at the tray or any
/// flat surface and click again to set it down exactly there.
/// Without the tray both hands are free, so each can carry one thing. A plate leaves room for a second one
/// on the forearm, the way waiters do it: four at most. They are put down one by one, from the fuller side.
/// Plates have to be balanced like the tray: whoever runs into something loses them.
[RequireComponent(typeof(WaiterInput), typeof(WaiterMotor)), DefaultExecutionOrder(-30)]
public class WaiterGrab : MonoBehaviour
{
    public enum State { Idle, Reaching, Holding, Placing }

    public Transform view;
    public ServingTray tray;
    [Tooltip("Flat ring showing where the item will land.")]
    public Renderer marker;
    public float reach = 1.5f;
    [Tooltip("Furthest an item's near edge may be from the body, flat, so the arm never stretches.")]
    public float bodyReach = 1.1f;
    public float reachTime = .15f;
    public Color markerFree = new Color(1, .95f, .55f);
    public Color markerBlocked = new Color(.95f, .25f, .2f);

    [Header("Balancing plates: first value with one plate, second with four")]
    [Tooltip("How strongly walking, turning and braking rock them.")]
    public Vector2 motionByPlates = new Vector2(.5f, 2);
    [Tooltip("Degrees of slow wandering while walking.")]
    public Vector2 wanderByPlates = new Vector2(.5f, 4.5f);
    [Tooltip("Degrees a plate may tip before it slides off.")]
    public Vector2 slipByPlates = new Vector2(24, 17);
    [Tooltip("Degrees per m/s2 of acceleration, and per step.")]
    public float accelerationTip = .6f, stepTip = 1.1f;
    [Range(0, 1), Tooltip("How much calmer they are in the careful walk.")]
    public float slowCalm = .5f;
    public float stiffness = 75, damping = 9.5f;

    [Header("Running into things with plates")]
    [Tooltip("Speed lost in a collision (m/s) that throws a plate off the hand, and one off the forearm.")]
    public float handHold = 2.1f, armHold = 1.9f;
    [Tooltip("Every further plate makes them fall that much earlier.")]
    public float holdPerPlate = .1f;
    [Tooltip("Degrees per second of tipping for every m/s lost.")]
    public float knockTip = 80;

    /// 0 = level, 1 = the next plate slides off.
    public float Risk { get; private set; }
    /// Degrees towards the waiter's right (x) and forward (y).
    public Vector2 Lean(float side) => tilts[Index(side)].lean;

    class Tilt { public Vector2 lean, speed; public bool blocked; }
    readonly Tilt[] tilts = { new Tilt(), new Tilt() };
    Vector2 balance, pendingLook;
    float sinceKnock = 9, careful;

    public State Current { get; private set; }
    public Carryable Held { get => hands[Index(Hand)]; private set => hands[Index(Hand)] = value; }
    public Carryable Hovered { get; private set; }
    public bool CanPlace { get; private set; }
    /// What waits in the other hand while this one works. Only without the tray.
    public Carryable Spare => hands[Index(-Hand)];
    /// The hand that works: 1 is the right one, -1 the left.
    public int Hand { get; private set; } = -1;
    /// A hand with nothing in it at all.
    public bool HasFreeHand => Current == State.Idle || Current == State.Holding && !Spare && NoTray && !Held.bulky;
    /// Could take this as well, in a hand or on a forearm.
    /// Nothing in the hands, and the tray is out of the way or can be put aside.
    public bool BothFree => Current == State.Idle && !Spare && (NoTray || TrayMat.Free(tray));
    public bool CanTake(Carryable item) => item.bulky ? BothFree : HasFreeHand || Current == State.Holding && NoTray && item.plate && (Stacks(Hand) || Stacks(-Hand));
    public Carryable In(float side) => hands[Index(side)];
    /// Something carried with both hands.
    public Carryable Both => Held && Held.bulky ? Held : null;
    public Carryable OnArm(float side) => arms[Index(side)];
    /// The working hand is over a table or the tray.
    public bool OverSurface => hasSurface;
    public int Count { get { int n = 0; foreach (var _ in All) n++; return n; } }
    /// Everything carried without the tray, the working hand first.
    public IEnumerable<Carryable> All
    {
        get
        {
            if (Held) yield return Held;
            if (OnArm(Hand)) yield return OnArm(Hand);
            if (Spare) yield return Spare;
            if (OnArm(-Hand)) yield return OnArm(-Hand);
        }
    }

    readonly Carryable[] hands = new Carryable[2], arms = new Carryable[2];
    static int Index(float side) => side > 0 ? 1 : 0;
    bool NoTray => tray.Loose;
    bool Stacks(int side) => In(side) && In(side).plate && !OnArm(side);
    int Load(int side) => (In(side) ? 1 : 0) + (OnArm(side) ? 1 : 0);

    /// The held item was taken off the tray, so it is probably being served.
    public bool FromTray { get; private set; }

    WaiterInput input;
    WaiterMotor motor;
    MaterialPropertyBlock block;
    Transform surface;
    Vector3 surfaceLocal, normal = Vector3.up;
    bool hasSurface;
    float timer, refuse;
    readonly List<TableTop.Thing> beside = new List<TableTop.Thing>();
    /// Room made on the tray: where each item already there (and, last, the held one) should go.
    readonly List<Carryable> crowd = new List<Carryable>();
    readonly List<Vector2> places = new List<Vector2>();

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    void Awake()
    {
        input = GetComponent<WaiterInput>();
        motor = GetComponent<WaiterMotor>();
        block = new MaterialPropertyBlock();
        motor.Bumped += Knock;
    }

    void OnDestroy() { if (motor) motor.Bumped -= Knock; }

    Vector3 SurfacePoint => surface ? surface.TransformPoint(surfaceLocal) : surfaceLocal;

    void Update()
    {
        timer += Time.deltaTime;
        if (input.Balance) pendingLook += input.Look;
        refuse = Mathf.MoveTowards(refuse, 0, Time.deltaTime * 4);
        for (int i = 0; i < 2; i++)
        {
            if (hands[i] && !hands[i].isActiveAndEnabled) hands[i] = null;
            if (arms[i] && !arms[i].isActiveAndEnabled) arms[i] = null;
            Shift(i);
        }
        if (!Held && (Current != State.Idle || Spare)) Next();
        tray.OtherHandFull = tray.IsCarried && Held;

        Carryable look = null;
        if (Current == State.Idle && PlayControl.Walking) look = FindItem(3.5f);
        else if (Current == State.Holding)
        {
            // with a hand to spare, whatever is right under the crosshair can be taken as well
            if (NoTray && PlayControl.Walking) look = FindItem(0);
            if (look) hasSurface = CanPlace = false; else FindSurface();
        }
        if (look != Hovered)
        {
            if (Hovered) Hovered.SetHovered(false);
            Hovered = look;
            if (Hovered) Hovered.SetHovered(true);
        }

        switch (Current)
        {
            case State.Idle or State.Holding when input.GrabPressed && Hovered:
                LeaveTray(Hovered);
                UseFreeHand();
                hasSurface = false;
                Held = Hovered;
                FromTray = Held.IsOnTray;
                Hovered.SetHovered(false);
                Hovered = null;
                Current = State.Reaching;
                timer = 0;
                break;
            case State.Reaching when timer >= reachTime:
                Held.SetHeld(true);
                Held.Squash(1.2f);
                Current = State.Holding;
                break;
            case State.Holding when input.GrabPressed:
                if (!hasSurface) Toss();
                else if (CanPlace) { Current = State.Placing; timer = 0; }
                else refuse = 1;
                break;
        }
        DrawMarker();
    }

    /// While the tray is carried only one group of food is in play: what is on it when it is
    /// held in front, everything else otherwise. So the load never blocks the counter behind it.
    bool InPlay(Carryable item)
    {
        if (!item.IsFree || Coop.IsGuest && !item.Shared) return false;
        if (!tray.IsCarried) return true;
        bool loadOnly = tray.View == ServingTray.Place.Focus && tray.ItemCount > 0;
        return item.IsOnTray == loadOnly;
    }

    /// Nobody goes shopping with a tray: an empty one waits on the bar meanwhile.
    void LeaveTray(Carryable item) { if (item.carry != Vector3.zero && !NoTray && TrayMat.Free(tray)) TrayMat.Stow(tray); }

    /// A little shake of the head from the hand: that can't be done right now.
    public void Refuse() => refuse = 1;

    /// Without the tray: the other hand takes over, or takes what this one holds.
    public void SwapHands()
    {
        if (Current != State.Holding || !NoTray || Both) return;
        if (!Spare) { (hands[0], hands[1]) = (hands[1], hands[0]); (arms[0], arms[1]) = (arms[1], arms[0]); }
        Hand = -Hand;
        FromTray = hasSurface = false;
        Held.Squash(.8f);
    }

    /// The hand that has nothing in it becomes the one that works. If there is none, a plate moves up to the forearm.
    void UseFreeHand()
    {
        if (!NoTray) { Hand = -tray.Side; return; }
        if (!Held) { Hand = 1; return; }
        if (!Spare) { Hand = -Hand; return; }
        if (Stacks(-Hand)) Hand = -Hand;
        arms[Index(Hand)] = Held;
        Held = null;
    }

    /// What lay on the forearm slides down into the empty hand.
    void Shift(int i)
    {
        if (hands[i] || !arms[i]) return;
        hands[i] = arms[i];
        arms[i] = null;
    }

    /// The working hand is empty: go on with the fuller side, so that both stay about even.
    void Next()
    {
        Shift(Index(Hand));
        if (Spare && Load(-Hand) >= Load(Hand)) Hand = -Hand;
        Current = Held ? State.Holding : State.Idle;
        FromTray = hasSurface = false;
        timer = 0;
    }

    /// Puts something straight into a free hand. False if there is none.
    public bool Give(Carryable item)
    {
        if (!CanTake(item)) return false;
        if (Hovered) { Hovered.SetHovered(false); Hovered = null; }
        LeaveTray(item);
        UseFreeHand();
        Held = item;
        FromTray = hasSurface = false;
        item.SetHeld(true);
        item.Squash(1.2f);
        Current = State.Holding;
        timer = 0;
        return true;
    }

    /// Takes it out of whichever hand has it.
    public void Surrender(Carryable item)
    {
        if (!item) return;
        if (item == Held) { Surrender(); return; }
        for (int i = 0; i < 2; i++)
        {
            if (hands[i] != item && arms[i] != item) continue;
            if (hands[i] == item) hands[i] = null; else arms[i] = null;
            Shift(i);
            item.SetHeld(false);
        }
    }

    /// The other way round: somebody takes it out of the hand.
    public Carryable Surrender()
    {
        var item = Held;
        if (item) Release();
        hasSurface = false;
        return item;
    }

    Carryable FindItem(float forgive)
    {
        Vector3 eye = view.position, forward = view.forward;
        Carryable best = null;
        float bestMiss = forgive;
        foreach (var item in Carryable.All)
        {
            if (!InPlay(item) || !CanTake(item)) continue;
            Vector3 to = item.transform.position + item.transform.up * (item.height * .5f) - eye;
            float distance = to.magnitude;
            if (distance > reach || Flat(item.transform.position) - item.radius > bodyReach) continue;
            // degrees between the crosshair and the edge of the item; below zero means right on it
            float miss = Vector3.Angle(forward, to) - Mathf.Atan2(item.radius, distance) * Mathf.Rad2Deg;
            miss = Mathf.Max(miss, -3) + distance * .8f;    // of two under the crosshair, the nearer one
            if (item == Hovered) miss -= 1.5f;
            if (miss >= bestMiss || Physics.Linecast(eye, eye + to, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
            best = item;
            bestMiss = miss;
        }
        return best;
    }

    void FindSurface()
    {
        hasSurface = CanPlace = false;
        facing = null;
        Vector3 point = Vector3.zero;
        bool onTray = false;
        var ray = new Ray(view.position, view.forward);
        bool big = Held.carry != Vector3.zero;       // a basket, a box or a keg; not for the tray
        if (!big && tray.IsCarried && tray.View == ServingTray.Place.Focus)
        {
            // the tray moves, so aim at its plane and forgive near misses
            Transform t = tray.transform;
            if (new Plane(t.up, t.position + t.up * tray.surfaceHeight).Raycast(ray, out float along))
            {
                point = ray.GetPoint(along);
                onTray = (point - t.position).magnitude < tray.radius + .16f;
            }
        }
        if (!onTray)
        {
            int mask = GameLayers.WorldMask | (tray.Current == ServingTray.State.Resting ? GameLayers.TrayMask : 0);
            if (!Physics.Raycast(ray, out var hit, big ? Mathf.Min(1.5f, reach) : reach, mask, QueryTriggerInteraction.Ignore)) return;
            onTray = hit.collider.gameObject.layer == GameLayers.Tray;
            if (onTray && big) return;
            if (!onTray && hit.normal.y < .7f) return;
            if (Flat(hit.point) - Held.radius > bodyReach) return;
            point = hit.point;
            normal = hit.normal;
        }
        hasSurface = true;
        surface = onTray ? tray.transform : null;
        surfaceLocal = point;
        if (onTray)
        {
            Vector3 p = tray.transform.InverseTransformPoint(point);
            var flat = new Vector2(p.x, p.z);
            CanPlace = MakeRoom(ref flat);
            surfaceLocal = new Vector3(flat.x, tray.surfaceHeight, flat.y);
            normal = tray.transform.up;
            return;
        }
        CanPlace = Settle(ref surfaceLocal);
    }

    /// The way the held thing will face when it is put on a laid table.
    Quaternion? facing;
    Vector3 settled;

    /// Finds the sensible spot near the aim: on a table a place in front of a chair, elsewhere the nearest free one, with nothing hanging over the edge.
    bool Settle(ref Vector3 at)
    {
        facing = null;
        if (Held.carry != Vector3.zero) return Alone(at);      // boxes and kegs go exactly where one looks
        var table = TableService.At(at);
        Vector3 aim = at;
        if (table)
        {
            float best = .2f;
            Seat seat = null;
            foreach (var s in table.Seats)
                foreach (var place in TableTop.Places(Held, false))
                {
                    Vector3 p = TableTop.Spot(s, place);
                    p.y = aim.y;
                    float far = (p - aim).magnitude - ((p - settled).sqrMagnitude < .0001f ? .04f : 0);       // stays where it was rather than jump to and fro
                    if (far >= best || !Fine(p)) continue;
                    best = far;
                    at = p;
                    seat = s;
                }
            if (seat)
            {
                settled = at;
                if (!Held.handle) facing = TableTop.Facing(seat, Held, at);
                return true;
            }
        }
        if (Fine(aim)) return true;
        if ((settled - aim).magnitude < .2f && Mathf.Abs(settled.y - aim.y) < .01f && Fine(settled)) { at = settled; return true; }
        for (float r = .03f; r < .27f; r += .03f)
            for (int i = 0; i < 16; i++)
            {
                Vector3 p = aim + Quaternion.Euler(0, i * 22.5f, 0) * motor.YawRotation * Vector3.back * r;
                if (!Fine(p)) continue;
                at = settled = p;
                return true;
            }
        return Alone(aim);

        bool Fine(Vector3 p) => Flat(p) - Held.radius <= bodyReach && Alone(p) && (table ? Within(p) && TableTop.Clear(table.transform, p, Held.radius) : Stands(p));

        bool Within(Vector3 p)
        {
            Vector3 q = table.transform.InverseTransformPoint(p);
            return Mathf.Abs(q.x) < TableTop.Half.x - Held.radius + .01f && Mathf.Abs(q.z) < TableTop.Half.y - Held.radius + .01f;
        }

        bool Stands(Vector3 p)
        {
            for (int i = 0; i < 5; i++)
            {
                Vector3 q = p + (i == 4 ? Vector3.zero : Quaternion.Euler(0, 90 * i, 0) * Vector3.forward * (Mathf.Min(Held.radius, Held.Girth) * .7f));
                if (!Physics.Raycast(q + Vector3.up * .05f, Vector3.down, out var hit, .1f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.point.y - p.y) > .015f) return false;
            }
            return true;
        }

        bool Alone(Vector3 p)
        {
            foreach (var other in Carryable.All)
            {
                if (other == Held || !other.IsFree && !other.IsPinned) continue;
                Vector3 d = other.transform.position - p;
                if (Mathf.Abs(d.y) < .25f && new Vector2(d.x, d.z).magnitude < other.radius + Held.radius - .004f) return false;
            }
            return true;
        }
    }

    float Flat(Vector3 p) { Vector3 d = p - motor.transform.position; return new Vector2(d.x, d.z).magnitude; }

    float Limit(Carryable item) => Mathf.Max(0, tray.radius - item.radius * .75f);

    /// Finds a spot near the aim, shuffling the rest of the load along if it has to.
    bool MakeRoom(ref Vector2 aim)
    {
        crowd.Clear();
        places.Clear();
        foreach (var other in tray.Items)
        {
            if (other == Held) continue;
            Vector3 o = tray.transform.InverseTransformPoint(other.transform.position);
            crowd.Add(other);
            places.Add(new Vector2(o.x, o.z));
        }
        crowd.Add(Held);
        places.Add(Vector2.ClampMagnitude(aim, Limit(Held)));

        float worst = 0;
        for (int round = 0; round < 80; round++)
        {
            worst = 0;
            for (int a = 0; a < crowd.Count; a++)
                for (int b = a + 1; b < crowd.Count; b++)
                {
                    Vector2 gap = places[b] - places[a];
                    float overlap = crowd[a].radius + crowd[b].radius + .01f - gap.magnitude;
                    if (overlap <= .0005f) continue;
                    worst = Mathf.Max(worst, overlap);
                    Vector2 push = (gap.sqrMagnitude > .00001f ? gap.normalized : Vector2.right) * overlap;
                    // the new item gives way first; the others move only when it can't
                    float share = b == crowd.Count - 1 ? (round < 12 ? 1 : .5f) : .5f;
                    places[b] = Vector2.ClampMagnitude(places[b] + push * share, Limit(crowd[b]));
                    places[a] = Vector2.ClampMagnitude(places[a] - push * (1 - share), Mathf.Max(Limit(crowd[a]), places[a].magnitude));
                }
            if (worst == 0) break;
        }
        aim = places[places.Count - 1];
        return worst < .008f;
    }

    void Shuffle()
    {
        for (int i = 0; i < crowd.Count - 1; i++)
        {
            var item = crowd[i];
            if (!item || !item.IsFree || !item.IsOnTray) continue;
            Vector3 p = tray.transform.InverseTransformPoint(item.transform.position);
            Vector3 move = tray.transform.TransformVector(new Vector3(places[i].x - p.x, 0, places[i].y - p.z));
            if (move.magnitude > .004f) item.Body.linearVelocity = tray.PointVelocity(item.transform.position) + Vector3.ClampMagnitude(move * 22, 2);
        }
    }

    void Toss()
    {
        var item = Held;
        Release();
        item.Body.linearVelocity = motor.Velocity + view.forward * 1.8f + Vector3.up * .8f;
    }

    void Release()
    {
        Held.SetHeld(false);
        Held = null;
        Next();
    }

    // ------------------------------------------------------------------ balancing
    int Plates { get { int n = 0; foreach (var i in All) if (i.plate) n++; return n; } }
    float Crowded(int plates) => Mathf.Clamp01((plates - 1) / 3f);

    /// Each side tips on its own spring: from setting off, braking, turning, steps, and from the mouse while balancing.
    void Balance(float dt)
    {
        int plates = Plates;
        sinceKnock += dt;
        if (plates == 0) balance = Vector2.zero;
        else if (input.Balance) balance = Vector2.ClampMagnitude(balance + pendingLook * tray.balanceSensitivity, tray.balanceRange);
        else balance *= Mathf.Exp(-tray.balanceRelease * dt);
        pendingLook = Vector2.zero;
        careful = Mathf.MoveTowards(careful, motor.Slow ? 1 : 0, dt * 2.5f);

        float full = Crowded(plates), s = motor.Stride, time = Time.fixedTime * .8f, calmer = 1 - careful * slowCalm, risk = 0;
        float limit = Mathf.Lerp(slipByPlates.x, slipByPlates.y, full);
        Vector3 push = Quaternion.Inverse(motor.YawRotation) * motor.Acceleration;
        for (int side = -1; side < 2; side += 2)
        {
            var t = tilts[Index(side)];
            if (!In(side) || !In(side).plate) { t.lean = t.speed = Vector2.zero; t.blocked = false; continue; }
            Touch(side, t);
            Vector2 steps = new Vector2(Mathf.Sin(motor.Phase), .5f * Mathf.Sin(motor.Phase * 2 + .7f * side)) * (stepTip * s * s);
            Vector2 wander = new Vector2(Mathf.PerlinNoise(time, 3.3f + side * 5) - .5f, Mathf.PerlinNoise(8.1f + side * 5, time) - .5f) * (2 * Mathf.Lerp(wanderByPlates.x, wanderByPlates.y, full) * s);
            Vector2 target = balance + ((steps - new Vector2(push.x, push.z) * accelerationTip) * Mathf.Lerp(motionByPlates.x, motionByPlates.y, full) + wander) * calmer;
            t.speed += ((Vector2.ClampMagnitude(target, 32) - t.lean) * stiffness - t.speed * damping) * dt;
            t.lean += t.speed * dt;

            // the one on the forearm goes first
            float far = t.lean.magnitude;
            risk = Mathf.Max(risk, far / limit);
            if (far < limit - 2) continue;
            var loose = OnArm(side) ? OnArm(side) : far > limit && !(In(side) == Held && (hasSurface || Current != State.Holding)) ? In(side) : null;
            if (!loose) continue;
            Vector3 way = motor.YawRotation * new Vector3(t.lean.x, 0, t.lean.y).normalized;
            Drop(loose, motor.Velocity + way * .9f);
            t.speed *= .3f;
            t.lean *= .6f;
        }
        Risk = Mathf.MoveTowards(Risk, risk, dt * 4);
    }

    /// The plates get to a wall before the waiter does.
    void Touch(int side, Tilt t)
    {
        Vector3 arm = FreePlatePoint(side, false) - view.position, normal = Vector3.zero;
        bool blocked = Physics.SphereCast(view.position, .104f, arm.normalized, out var hit, arm.magnitude + .04f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
        if (blocked) { normal = new Vector3(hit.normal.x, 0, hit.normal.z); blocked = normal.magnitude > .7f; }
        if (blocked && !t.blocked)
        {
            normal.Normalize();
            float speed = -Vector3.Dot(motor.Velocity, normal);
            if (speed > .9f) motor.Bump(normal * -speed);
        }
        t.blocked = blocked;
    }

    /// Something stopped the waiter. The plates have no reason to stop as well.
    void Knock(Vector3 lost)
    {
        int plates = Plates;
        if (plates == 0 || sinceKnock < .5f) return;
        sinceKnock = 0;
        lost = Vector3.ClampMagnitude(new Vector3(lost.x, 0, lost.z), 4);
        float speed = lost.magnitude, limit = Mathf.Lerp(slipByPlates.x, slipByPlates.y, Crowded(plates));
        Vector3 local = Quaternion.Inverse(motor.YawRotation) * lost;
        for (int side = -1; side < 2; side += 2)
        {
            if (!In(side) || !In(side).plate) continue;
            var t = tilts[Index(side)];
            float less = holdPerPlate * (plates - 1) + .5f * Mathf.Clamp01(t.lean.magnitude / limit);
            t.speed += new Vector2(local.x, local.z) * knockTip;
            var arm = OnArm(side);
            var hand = In(side);
            if (arm && speed > armHold - less) Fly(arm);
            if (speed > handHold - less) Fly(hand);
        }

        void Fly(Carryable item) => Drop(item, lost * Random.Range(.55f, .8f) + Vector3.up * Random.Range(.5f, 1.1f));
    }

    void Drop(Carryable item, Vector3 velocity)
    {
        Surrender(item);
        item.Body.linearVelocity = velocity;
        item.Body.angularVelocity = Vector3.Cross(Vector3.up, new Vector3(velocity.x, 0, velocity.z)) * Random.Range(1.5f, 3);
    }

    /// The way a plate on that side points up.
    Vector3 Up(int side)
    {
        Vector2 l = tilts[Index(side)].lean;
        return motor.YawRotation * (Quaternion.AngleAxis(l.magnitude, Vector3.Cross(Vector3.up, new Vector3(l.x, 0, l.y))) * Vector3.up);
    }

    /// Plates are carried low and level, whatever the player looks at; the second one further back, on the forearm.
    Vector3 PlatePoint(int side, bool onArm) => Clear(FreePlatePoint(side, onArm), .13f);

    Vector3 FreePlatePoint(int side, bool onArm)
    {
        Quaternion q = motor.YawRotation * Quaternion.Euler(Mathf.Clamp(motor.Pitch, -30, 60) * .4f, 0, 0);
        if (!OnArm(side)) return view.position + q * new Vector3(.27f * side, -.35f, .69f);
        // with a second plate the arm is held further out, so that there is room for it between hand and elbow
        Vector3 hand = view.position + q * new Vector3(.23f * side, -.34f, .78f);
        if (onArm) hand += motor.YawRotation * AlongArm(side) * ((In(side) ? In(side).radius : .155f)  + .21f) + Vector3.up * .02f;
        return hand;
    }

    /// From the hand to the elbow, seen by the waiter, while a plate lies on the forearm.
    public static Vector3 AlongArm(float side) => new Vector3(.6f * side, 0, -.8f);

    /// Never inside a wall.
    Vector3 Clear(Vector3 target, float radius)
    {
        Vector3 arm = target - view.position;
        if (Physics.SphereCast(view.position, radius * .8f, arm.normalized, out var wall, arm.magnitude + .04f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
            target = view.position + arm.normalized * Mathf.Max(wall.distance - .04f, .2f);
        return target;
    }

    /// Where a hand carries its thing. With two of them they are held apart, and the waiting one out of the way.
    Vector3 HoldPoint(Carryable item, int side, bool waiting)
    {
        if (item.plate || item.onPalm) return PlatePoint(side, false);
        if (item.carry != Vector3.zero)
        {
            // always at the same height; at a wall or a counter it comes closer to the chest, not up into the face
            Vector3 from = view.position + Vector3.up * item.carry.y, ahead = motor.YawRotation * new Vector3(item.carry.x * side, 0, item.carry.z);
            float far = ahead.magnitude, thick = Mathf.Min(item.radius * .8f, item.height * .45f);
            if (Physics.SphereCast(from + Vector3.up * (item.height / 2), thick, ahead.normalized, out var wall, far + .04f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) far = Mathf.Max(wall.distance - .04f, .38f);
            return from + ahead.normalized * far;
        }
        Vector3 target = view.position + (waiting ? view.forward * .74f - view.up * .27f + view.right * (.31f * side)
            : view.forward * .85f - view.up * .2f + view.right * ((Spare ? .25f : tray.Loose ? .2f : .12f) * side));
        return Clear(target, item.radius);
    }

    void FixedUpdate()
    {
        Balance(Time.fixedDeltaTime);
        for (int side = -1; side < 2; side += 2) if (OnArm(side)) Follow(OnArm(side), side, PlatePoint(side, true), motor.Velocity, 16, Up(side));
        if (Spare) Follow(Spare, -Hand, HoldPoint(Spare, -Hand, true), motor.Velocity, 16, Spare.plate ? Up(-Hand) : Vector3.up);
        if (!Held || Current == State.Reaching) return;
        var body = Held.Body;
        Vector3 carrier = motor.Velocity, target;
        if (hasSurface && (Held.carry == Vector3.zero || Current == State.Placing))      // a box is too heavy to be held out at arm's length
        {
            bool crowded = surface && crowd.Count > 1 && timer < .14f;    // the others step aside first
            if (surface && Current == State.Placing) Shuffle();
            target = SurfacePoint + normal * (Current == State.Placing && !crowded ? .006f : .09f);
            carrier = surface ? tray.PointVelocity(target) : Vector3.zero;
        }
        else
        {
            // away from a table: over the bottles beside it, hand and all
            target = HoldPoint(Held, Hand, false);
            if (Held.carry == Vector3.zero)
            {
                beside.Clear();
                foreach (var c in Carryable.All)
                    if (c != Held && !c.IsHeld && !c.IsBroken && !c.IsOnTray && (c.transform.position - body.position).sqrMagnitude < .4f) TableTop.Add(beside, c, c.transform.position);
                target += Vector3.up * Mathf.Min(.25f, TableTop.Rise(beside, body.position, Held.plate || Held.onPalm ? .15f : .1f, null));
            }
        }
        target += view.right * (Mathf.Sin(refuse * 28) * .02f * refuse);

        Vector3 error = target - body.position;
        if (Current == State.Placing && (error.magnitude < .02f && timer > .15f || timer > .4f))
        {
            body.linearVelocity = carrier;
            body.angularVelocity = Vector3.zero;
            Held.Squash(2f);
            Release();
            return;
        }
        Follow(Held, Hand, target, carrier, Current == State.Placing ? 26 : 16, hasSurface ? normal : Held.plate ? Up(Hand) : Vector3.up);
    }

    void Follow(Carryable item, int side, Vector3 target, Vector3 carrier, float haste, Vector3 straight)
    {
        var body = item.Body;
        Vector3 velocity = (target - body.position) * haste;
        body.linearVelocity = carrier + Vector3.ClampMagnitude(velocity, 7);

        // hangs back a little when swung around
        Vector3 up = (straight - velocity * .035f).normalized;
        Quaternion upright = Quaternion.FromToRotation(Vector3.up, up) * (item == Held && hasSurface && facing.HasValue ? facing.Value : motor.YawRotation);
        if (item.handle) upright *= Quaternion.Euler(0, -item.handleTurn * side, 0);
        (upright * Quaternion.Inverse(body.rotation)).ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180) angle -= 360;
        body.angularVelocity = Mathf.Abs(angle) < .05f ? Vector3.zero : axis * (angle * Mathf.Deg2Rad * 12);
    }

    void DrawMarker()
    {
        if (!marker) return;
        bool show = Current == State.Holding && hasSurface;
        marker.enabled = show;
        if (!show) return;
        marker.transform.SetPositionAndRotation(SurfacePoint + normal * .005f, Quaternion.FromToRotation(Vector3.up, normal));
        marker.transform.localScale = Vector3.one * (Held.radius * (1.15f + .04f * Mathf.Sin(Time.time * 6)));
        block.SetColor(BaseColor, CanPlace ? markerFree : markerBlocked);
        marker.SetPropertyBlock(block);
    }
}
