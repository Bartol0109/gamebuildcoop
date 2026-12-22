using System.Collections.Generic;
using UnityEngine;

/// The tray is a kinematic body driven by springs. Items on it are ordinary rigidbodies
/// held only by friction, so anything that tips or jerks the tray can make them slide off.
///
/// Four things tip it: uneven load, the waiter's acceleration, footsteps, and the player
/// (hold Balance and move the mouse). "Lean" is in degrees toward the waiter's right (x) and forward (y).
///
/// It can be carried in either hand, or left standing on any flat surface.
[RequireComponent(typeof(Rigidbody)), DefaultExecutionOrder(-40)]
public partial class ServingTray : MonoBehaviour
{
    public enum State { Carried, PuttingDown, Resting, PickingUp, Falling }
    /// Carry: beside the view. Aside: right out of the way. Focus: in the middle, to load and unload it.
    public enum Place { Carry, Aside, Focus }

    public WaiterMotor motor;
    public WaiterInput input;

    [Header("Carrying (right hand; mirrored for the left)")]
    public Vector3 carryOffset = new Vector3(.3f, 1.04f, .7f);
    public Vector3 asideOffset = new Vector3(.6f, .96f, .46f);
    public Vector3 focusOffset = new Vector3(.03f, 1.02f, .7f);
    public float surfaceHeight = .0144f;
    public float radius = .34f;
    [Tooltip("How far the tray trails behind a fast turn.")]
    public float turnLag = .1f;

    [Header("Tipping")]
    [Tooltip("Degrees per kg of load, per metre away from the centre.")]
    public float loadTip = 160f;
    [Tooltip("Degrees per m/s2 of the waiter's acceleration.")]
    public float accelerationTip = .6f;
    public float stepTip = 1.1f;
    [Range(0, 1), Tooltip("How much of an uneven load is felt while standing still to load, unload or serve.")]
    public float steadyLoad = .4f;
    public float maxLean = 30f;
    public float stiffness = 75f;
    public float damping = 9.5f;

    [Header("Fullness: first value with one item, second when full")]
    public int fullCount = 6;
    [Tooltip("How strongly walking, turning and braking rock the tray.")]
    public Vector2 motionByLoad = new Vector2(.4f, 1.7f);
    [Tooltip("How much an uneven load tips it.")]
    public Vector2 unevenByLoad = new Vector2(.55f, 1f);
    [Tooltip("Degrees of slow wandering while walking.")]
    public Vector2 wanderByLoad = new Vector2(0, 5f);
    [Tooltip("Share of the tray's motion passed straight to the items. The rest must come from friction.")]
    public Vector2 assistByLoad = new Vector2(.96f, .88f);
    [Range(0, 1), Tooltip("How much calmer the tray is in the careful walk.")]
    public float slowCalm = .5f;

    [Header("Something in the other hand: nothing steadies the tray while walking")]
    [Tooltip("How much more walking, turning and braking rock it.")]
    public float busyMotion = 1.35f;
    [Tooltip("Extra degrees of slow wandering while walking.")]
    public float busyWander = 2f;
    [Range(0, .2f), Tooltip("How much more the food has to hold on by itself.")]
    public float busySlip = .03f;

    [Header("Player balance")]
    public float balanceRange = 20f;
    public float balanceSensitivity = .55f;
    public float balanceRelease = 2.5f;

    [Header("Running into things")]
    [Tooltip("Solid shape of the tray: it stops at walls, posts and trees.")]
    public Collider bumper;
    [Tooltip("Speed lost in a collision (m/s) at which food starts to slip, and at which it all keeps flying.")]
    public Vector2 spillSpeed = new Vector2(.7f, 2.6f);
    [Tooltip("Degrees per second of tipping for every m/s lost.")]
    public float knockTip = 34f;

    [Header("Putting down")]
    public float moveTime = .42f;
    public float reachTime = .16f;

    public State Current { get; private set; }
    public bool IsCarried => Current == State.Carried;
    public Place View { get; set; }
    /// 1 when the right hand carries it, -1 for the left.
    public int Side { get; private set; } = 1;
    /// True while both hands are on it, passing it across.
    public bool IsSwapping => swapTime < .34f;
    /// The tray's tilt seen from the waiter: forward is where the waiter faces, however the tray was set down.
    public Quaternion HandRotation => transform.rotation * Quaternion.Euler(0, -spinOffset, 0);
    /// 0 with one item or none, 1 when full.
    public float Fullness { get; private set; }
    /// The waiter carries something in the other hand.
    public bool OtherHandFull { get; set; }
    public Vector2 Lean => lean;
    public Vector2 LoadLean { get; private set; }
    public Vector2 BalanceLean => balance;
    public int ItemCount => items.Count;
    public IReadOnlyList<Carryable> Items => items;

    readonly List<Carryable> items = new List<Carryable>();
    Rigidbody body;
    Vector3 hold, holdVelocity, sway, swayVelocity, lastVelocity, lastPosition, restPosition;
    Quaternion restRotation = Quaternion.identity;
    Vector2 lean, leanVelocity, balance, pendingLook;
    float yaw, yawVelocity, lastYawRate, lastHeading, spinOffset, restYaw;
    float busy, pull = 1, steady, careful, lift, bump, bumpVelocity, swapTime = 9, moveClock;
    Vector3 slack, spill;    // slack: how far an obstacle keeps the tray from where the hand wants it
    float sinceKnock = 9;
    bool started, passing;
    static readonly Collider[] near = new Collider[24];

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        motor.Landed += fall => bumpVelocity -= Mathf.Min(fall * .22f, 1.1f);
        motor.Stepped += () => bumpVelocity -= .045f * motor.Stride;
        motor.Bumped += Knock;
    }

    void Start() => Snap();

    /// Put the tray straight into the waiter's hand, without dragging items along.
    public void Snap()
    {
        Hold();
        Thin(false);
        Current = State.Carried;
        View = Place.Carry;
        yaw = lastHeading = motor.Yaw;
        yawVelocity = lastYawRate = spinOffset = 0;
        lean = leanVelocity = balance = Vector2.zero;
        sway = swayVelocity = lastVelocity = holdVelocity = Vector3.zero;
        hold = Mirrored(carryOffset);
        slack = spill = motor.Resistance = Vector3.zero;
        pull = 1;
        passing = false;
        lastPosition = motor.PhysicsPosition + Quaternion.Euler(0, yaw, 0) * hold;
        body.position = transform.position = lastPosition;
        body.rotation = transform.rotation = Quaternion.Euler(0, yaw, 0);
        started = true;
    }

    Vector3 Mirrored(Vector3 v) => new Vector3(v.x * Side, v.y, v.z);

    public void Swap()
    {
        if (!IsCarried || IsSwapping) return;
        Side = -Side;
        swapTime = 0;
    }

    public void PutDown(Vector3 point, Vector3 normal)
    {
        if (!IsCarried) return;
        restPosition = point;
        restYaw = yaw + spinOffset;
        restRotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0, restYaw, 0);
        Current = State.PuttingDown;
        moveClock = 0;
    }

    /// Stands there at once, without anybody carrying it over.
    public void Rest(Vector3 point)
    {
        Hold();
        Thin(false);
        restPosition = body.position = transform.position = lastPosition = point;
        restYaw = yaw + spinOffset;
        restRotation = body.rotation = transform.rotation = Quaternion.Euler(0, restYaw, 0);
        slack = spill = motor.Resistance = Vector3.zero;
        Current = State.Resting;
    }

    /// The same, and whatever stands on it comes along.
    public void RestWithLoad(Vector3 point)
    {
        Vector3 from = body.position;
        Quaternion was = body.rotation;
        var load = items.ToArray();
        Rest(point);
        Quaternion turn = restRotation * Quaternion.Inverse(was);
        foreach (var item in load)
        {
            if (!item) continue;
            item.Body.position = item.transform.position = point + turn * (item.Body.position - from);
            item.Body.rotation = item.transform.rotation = turn * item.Body.rotation;
            item.Body.linearVelocity = item.Body.angularVelocity = Vector3.zero;
        }
    }

    public void PickUp() => PickUp(Side);

    /// With the right hand (1) or the left (-1).
    public void PickUp(int side)
    {
        if (Current != State.Resting) return;
        if (Side != side) { Side = side; hold = Mirrored(carryOffset); }
        Thin(false);
        Current = State.PickingUp;
        yaw = motor.Yaw;
        yawVelocity = 0;
        // the tray is round: keep its heading, so it never spins under the food
        spinOffset = Mathf.DeltaAngle(yaw, restYaw);
        moveClock = -reachTime;    // the hand gets there first
    }

    /// Where one more thing could stand without touching the others, so that the load stays as even as possible.
    public bool FreeSpot(Carryable item, out Vector3 spot)
    {
        spot = default;
        near_.Clear();
        Vector2 moment = Vector2.zero;
        foreach (var other in Carryable.All)
        {
            if (other == item || !other.IsFree) continue;
            Vector3 p = transform.InverseTransformPoint(other.transform.position);
            if (p.y < -.05f || p.y > .5f || new Vector2(p.x, p.z).magnitude > radius + other.radius) continue;
            near_.Add(new Vector3(p.x, p.z, other.radius));
            moment += new Vector2(p.x, p.z) * other.Body.mass;
        }
        float limit = radius - item.radius * .85f, best = 99;
        for (int ring = 0; ring <= 8; ring++)
            for (int k = 0; k < (ring == 0 ? 1 : 24); k++)
            {
                float a = k * Mathf.PI / 12;
                Vector2 p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (limit * ring / 8);
                bool free = true;
                foreach (var o in near_) if ((p - new Vector2(o.x, o.y)).magnitude < o.z + item.radius + .012f) { free = false; break; }
                float uneven = (moment + p * item.Body.mass).magnitude;
                if (!free || uneven > best - .0001f) continue;
                best = uneven;
                spot = transform.TransformPoint(p.x, surfaceHeight, p.y);
            }
        return best < 99;
    }

    readonly List<Vector3> near_ = new List<Vector3>();

    void Update()
    {
        if (input.Balance) pendingLook += input.Look;
    }

    void FixedUpdate()
    {
        if (!started) return;
        float dt = Time.fixedDeltaTime;
        swapTime += dt;
        sinceKnock += dt;
        moveClock += dt;
        Rush(dt);
        if (Current == State.Falling) { Tumble(dt); return; }
        GatherLoad();
        CarriedPose(dt, out Vector3 target, out Quaternion rotation, out float heading);

        if (Current != State.Carried)
        {
            float t = Mathf.SmoothStep(0, 1, moveClock / moveTime);
            float inHand = Current == State.PuttingDown ? 1 - t : Current == State.PickingUp ? t : 0;
            // lift clear of the edge on the way
            target = Vector3.Lerp(restPosition, target, inHand) + Vector3.up * (.09f * Mathf.Sin(inHand * Mathf.PI));
            rotation = Quaternion.Slerp(restRotation, rotation, inHand);
            heading = Mathf.LerpAngle(restYaw, heading, inHand);
            if (t >= 1) Current = Current == State.PuttingDown ? State.Resting : Current == State.PickingUp ? State.Carried : Current;
        }
        target = StopAtObstacles(target, dt);
        if (Current == State.Falling) return;       // that was too much for the hand

        body.MovePosition(target);
        body.MoveRotation(rotation);
        CarryItems((target - lastPosition) / dt, Mathf.DeltaAngle(lastHeading, heading) * Mathf.Deg2Rad / dt);
        lastPosition = target;
        lastHeading = heading;
    }

    void CarriedPose(float dt, out Vector3 target, out Quaternion rotation, out float heading)
    {
        yaw = Mathf.SmoothDampAngle(yaw, motor.Yaw, ref yawVelocity, turnLag, 600, dt);
        Quaternion yawRotation = Quaternion.Euler(0, yaw, 0);
        Vector3 push = Quaternion.Inverse(yawRotation) * motor.Acceleration;

        // the hand gives a little when the waiter speeds up, brakes or lands
        swayVelocity += (-sway * 130 - swayVelocity * 15 - push * .3f) * dt;
        sway += swayVelocity * dt;
        bumpVelocity += (-bump * 160 - bumpVelocity * 15) * dt;
        bump += bumpVelocity * dt;
        UpdateLean(push, dt);

        Vector3 wanted = Mirrored(View == Place.Aside ? asideOffset : View == Place.Focus ? focusOffset : carryOffset);
        hold = Vector3.SmoothDamp(hold, wanted, ref holdVelocity, .17f, 3, dt);
        Vector3 offset = hold + sway;
        offset.y += bump + Mathf.Sin(motor.Phase * 2) * .008f * motor.Stride;
        Vector3 origin = motor.PhysicsPosition + motor.Velocity * dt, reach = yawRotation * new Vector3(offset.x, 0, offset.z);
        // caught behind something: draw the hand in toward the chest, so it can come round the other side
        Vector3 caught = IsCarried ? lastPosition - origin - reach : Vector3.zero;
        caught.y = 0;
        float open = 1 - .6f * Mathf.InverseLerp(.35f, .7f, caught.magnitude);
        pull = Mathf.MoveTowards(pull, open, dt * (open < pull ? 4 : 1.5f));
        target = origin + Vector3.up * offset.y + reach * pull;
        target.y += LiftOver(target, yawRotation, dt);

        Vector2 direction = lean.normalized;
        Quaternion tip = Quaternion.AngleAxis(lean.magnitude, Vector3.Cross(Vector3.up, new Vector3(direction.x, 0, direction.y)));
        rotation = yawRotation * tip * Quaternion.Euler(0, spinOffset, 0);
        heading = yaw + spinOffset;
    }

    void GatherLoad()
    {
        items.Clear();
        Vector2 moment = Vector2.zero;
        float mass = 0;
        Quaternion inverse = Quaternion.Inverse(body.rotation), spin = Quaternion.Euler(0, spinOffset, 0);
        foreach (var item in Carryable.All)
        {
            if (!item.IsFree || item.Distant) continue;
            Vector3 local = inverse * (item.Body.worldCenterOfMass - body.position);
            bool on = new Vector2(local.x, local.z).magnitude < radius + .06f && local.y > -.02f && local.y < .55f && !item.OnPass;
            item.SetOnTray(on);
            if (!on) continue;
            items.Add(item);
            local = spin * local;    // as the waiter sees it
            moment += new Vector2(local.x, local.z) * item.Body.mass;
            mass += item.Body.mass;
        }
        // past two or three items the weight itself keeps the tray calmer, or a full one could not be carried
        Fullness = Mathf.MoveTowards(Fullness, Mathf.Clamp01((items.Count - 1f) / (fullCount - 1)), Time.fixedDeltaTime * 2);
        LoadLean = moment * (Mathf.Lerp(unevenByLoad.x, unevenByLoad.y, Fullness) * loadTip / (1 + Mathf.Max(0, mass - .8f) * .8f));
    }

    void UpdateLean(Vector3 push, float dt)
    {
        if (!IsCarried) balance = Vector2.zero;
        else if (input.Balance) balance = Vector2.ClampMagnitude(balance + pendingLook * balanceSensitivity, balanceRange);
        else balance *= Mathf.Exp(-balanceRelease * dt);
        pendingLook = Vector2.zero;

        float s = motor.Stride;
        Vector2 steps = new Vector2(Mathf.Sin(motor.Phase), .5f * Mathf.Sin(motor.Phase * 2 + .7f)) * (stepTip * s * s);
        float time = Time.fixedTime * .8f;
        busy = Mathf.MoveTowards(busy, OtherHandFull ? 1 : 0, dt * 2);
        Vector2 wander = new Vector2(Mathf.PerlinNoise(time, 3.3f) - .5f, Mathf.PerlinNoise(8.1f, time) - .5f)
            * (2 * (Mathf.Lerp(wanderByLoad.x, wanderByLoad.y, Fullness) + busy * busyWander) * s);
        careful = Mathf.MoveTowards(careful, motor.Slow ? 1 : 0, dt * 2.5f);
        float calmer = 1 - careful * slowCalm, rock = Mathf.Lerp(motionByLoad.x, motionByLoad.y, Fullness) * Mathf.Lerp(1, busyMotion, busy) * calmer;
        bool calm = View != Place.Carry && new Vector2(motor.Velocity.x, motor.Velocity.z).magnitude < .6f;
        steady = Mathf.MoveTowards(steady, calm ? 1 : 0, dt * 3);
        Vector2 target = LoadLean * Mathf.Min(Mathf.Lerp(1, steadyLoad, steady), calmer) + balance
            + (steps - new Vector2(push.x, push.z) * accelerationTip) * rock + wander * calmer;
        // held by the rim it stays nearly level, so picking it up never throws the food off
        if (!IsCarried) target *= .4f;
        target = Vector2.ClampMagnitude(target, maxLean);
        leanVelocity += ((target - lean) * stiffness - leanVelocity * damping) * dt;
        lean += leanVelocity * dt;
    }

    /// Something stopped the tray or the waiter. The food has no reason to stop with them.
    void Knock(Vector3 lost)
    {
        float speed = lost.magnitude;
        if (TearsLoose(lost)) { Fall(Vector3.Project(rush, lost)); return; }
        if (!IsCarried || sinceKnock < .2f) return;
        sinceKnock = 0;
        spill = lost * (.9f * Mathf.InverseLerp(spillSpeed.x, spillSpeed.y, speed));
        Vector3 local = Quaternion.Inverse(Quaternion.Euler(0, yaw, 0)) * Vector3.ClampMagnitude(lost, 4);
        leanVelocity += new Vector2(local.x, local.z) * knockTip;
        swayVelocity += new Vector3(local.x, 0, local.z) * .12f;
    }

    /// Moves the tray toward the hand in small steps and stops it at whatever is in the way.
    Vector3 StopAtObstacles(Vector3 target, float dt)
    {
        slack *= Mathf.Exp(-11 * dt);
        Vector3 wanted = target + slack;
        if (!IsCarried || !bumper) { motor.Resistance = Vector3.zero; return wanted; }

        Vector3 flatSlack = new Vector3(slack.x, 0, slack.z);
        // hopelessly stuck (the waiter went round a post): let it through rather than tear the arm off
        passing = flatSlack.magnitude > (passing ? .25f : 1.15f);
        Vector3 position = wanted;
        if (!passing)
        {
            Vector3 path = wanted - lastPosition, blocked = Vector3.zero;
            int steps = Mathf.Clamp(Mathf.CeilToInt(path.magnitude / .025f), 1, 12);
            position = lastPosition;
            for (int i = 0; i < steps; i++)
            {
                position += path / steps;
                blocked += PushOut(ref position);
            }
            if (blocked != Vector3.zero)
            {
                Vector3 normal = blocked.normalized;
                float speed = -Vector3.Dot(lastVelocity, normal);
                if (speed > .6f) motor.Bump(normal * -speed);
                if (!IsCarried) return position;
            }
        }
        slack = position - target;
        motor.Resistance = passing ? Vector3.zero : new Vector3(slack.x, 0, slack.z);
        return position;
    }

    /// Returns the direction it was pushed, or zero if there is nothing in the way.
    Vector3 PushOut(ref Vector3 position)
    {
        Vector3 pushed = Vector3.zero;
        for (int round = 0; round < 3; round++)
        {
            Vector3 push = Deepest(position);
            position.y += Mathf.Min(rise, .02f);       // a thin board or somebody's head: over it
            if (push == Vector3.zero) break;
            // a low edge, such as a counter top, is stepped over instead
            if (Deepest(position + Vector3.up * .17f) == Vector3.zero && rise == 0) { position += Vector3.up * .012f + push; break; }      // but not through it
            position += push;
            pushed += push;
        }
        return pushed;
    }

    /// How far up the tray has to go to get out of what is right below it.
    float rise;

    Vector3 Deepest(Vector3 position)
    {
        rise = 0;
        Vector3 result = Vector3.zero, offset = bumper.transform.localPosition;
        int count = Physics.OverlapSphereNonAlloc(position, radius + .12f, near, GameLayers.TrayStops, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (!Physics.ComputePenetration(bumper, position + offset, Quaternion.identity,
                    near[i], near[i].transform.position, near[i].transform.rotation, out var direction, out float distance)) continue;
            // sideways only: the hand keeps its height
            Vector3 flat = new Vector3(direction.x, 0, direction.z);
            if (flat.magnitude < .3f) { rise = Mathf.Max(rise, direction.y * distance); continue; }
            flat = flat.normalized * Mathf.Min(distance / flat.magnitude + .0005f, .08f);
            if (flat.sqrMagnitude > result.sqrMagnitude) result = flat;
        }
        return result;
    }
    /// Raise the tray over a counter or table it is passing, so a tilted rim or a cup never catches on the edge.
    float LiftOver(Vector3 centre, Quaternion yawRotation, float dt)
    {
        float need = 0, clearance = .07f + radius * Mathf.Sin(lean.magnitude * Mathf.Deg2Rad);
        // also where it will be in a moment, so it is already up when it gets there
        Vector3 ahead = Vector3.ClampMagnitude(new Vector3(motor.Velocity.x, 0, motor.Velocity.z) * .3f, .8f);
        for (int k = 0; k < 18; k++)
        {
            int i = k % 9;
            Vector3 p = centre + Vector3.up * .26f + (k < 9 ? Vector3.zero : ahead);
            if (i > 0) p += yawRotation * Quaternion.Euler(0, i * 45, 0) * Vector3.forward * radius;
            if (Physics.Raycast(p, Vector3.down, out var hit, .56f, GameLayers.TrayStops, QueryTriggerInteraction.Ignore))
                need = Mathf.Max(need, hit.point.y + clearance - centre.y);
        }
        lift = Mathf.Lerp(lift, Mathf.Min(need, .36f), 1 - Mathf.Exp(-12 * dt));
        return lift;
    }

    void CarryItems(Vector3 velocity, float yawRate)
    {
        Vector3 spin = Vector3.up * yawRate, lastSpin = Vector3.up * lastYawRate;
        // moved deliberately by hand there is nothing to balance, so the food simply comes along
        float assist = IsCarried && swapTime > .65f ? Mathf.Lerp(assistByLoad.x, assistByLoad.y, Fullness) - busy * busySlip : 1;
        // the tray moving aside or to the middle by itself is not the player's doing, so it never costs food
        assist = Mathf.Lerp(assist, 1, holdVelocity.magnitude / .3f);
        foreach (var item in items)
        {
            Vector3 arm = item.Body.worldCenterOfMass - body.position;
            Vector3 change = velocity + Vector3.Cross(spin, arm) - lastVelocity - Vector3.Cross(lastSpin, arm);
            item.Body.AddForce(change * assist + spill, ForceMode.VelocityChange);
            if (spill != Vector3.zero)    // top-heavy things trip over the edge of their own base
            {
                item.Body.AddForce(Vector3.up * (Mathf.Min(spill.magnitude, 3) * Random.Range(.15f, .4f)), ForceMode.VelocityChange);
                item.Body.AddTorque(Vector3.Cross(Vector3.up, spill) * Random.Range(.6f, 1.8f), ForceMode.VelocityChange);
            }
            item.Body.AddTorque((spin - lastSpin) * assist, ForceMode.VelocityChange);
        }
        spill = Vector3.zero;
        lastVelocity = velocity;
        lastYawRate = yawRate;
    }

    public Vector3 PointVelocity(Vector3 point) =>
        lastVelocity + Vector3.Cross(Vector3.up * lastYawRate, point - body.position);
}
