using System.Collections.Generic;
using UnityEngine;

/// Poses the waiter's body every frame from what the motor, tray and free hand are doing.
/// Legs follow the walk cycle, arms are solved to reach their target, fingers curl on grip.
[DefaultExecutionOrder(60)]
public class WaiterBody : MonoBehaviour
{
    public WaiterMotor motor;
    public ServingTray tray;
    public WaiterGrab grab;
    public Transform view;
    [Tooltip("Full character; only its shadow is drawn.")]
    public Transform shadowBody;

    [Header("Walk")]
    public float legSwing = 25f;
    public float kneeBend = 50f;
    public float waddle = 3f;

    [Header("Holding a handle")]
    [Tooltip("0 = the hand comes from the side with the palm up, 90 = from above.")]
    public float handleAngle = 35;
    public float handleCurl = 112;
    [Tooltip("The same around a bottle.")]
    public float slimCurl = 78;
    [Tooltip("Where the handle lies in the hand: distance from the wrist, and from the middle of the palm.")]
    public Vector2 handleInPalm = new Vector2(.094f, .046f);


    [Header("Head (FPP / Co-op)")]
    [Tooltip("The player looking through this body: its own camera never draws the head.")]
    public bool isLocalPlayer = true;
    public float maxHeadPitch = 55f;
    public float maxHeadYaw = 50f;
    [Tooltip("How quickly the head follows the camera.")]
    public float headFollow = 14f;

    class Arm { public Transform upper, fore, hand, thumb; public Transform[] fingers; public Vector3 shoulder; public float side, upperLength, foreLength, curl, over, shelf, thumbUp, aside, time = 1; public Vector3 elbow; public Leg leg; public Grip grip; public Pose local, from; public bool posed; }
    class Leg { public Transform thigh, shin, foot; public Vector3 hip; public float offset, thighLength, shinLength, ankle; }

    struct Pose
    {
        public Vector3 position;
        public Quaternion rotation;
        public float curl;
        /// Wrist pose from the way the fingers point and the way the palm faces.
        public Pose(Vector3 position, Vector3 fingers, Vector3 palm, float curl)
        {
            this.position = position;
            this.curl = curl;
            rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(palm, fingers).normalized, -fingers.normalized);
        }
        public static Pose Blend(Pose a, Pose b, float t) => new Pose
        {
            position = Vector3.Lerp(a.position, b.position, t),
            rotation = Quaternion.Slerp(a.rotation, b.rotation, t),
            curl = Mathf.Lerp(a.curl, b.curl, t),
        };
    }

    /// Under: flat beneath the tray. Edge: holding its rim. Reach and Hold: around a piece of food.
    enum Grip { Hang, Under, Edge, Reach, Hold, Bar, Ball, BallThrow }

    const float HipHeight = .7f, ForearmRadius = .045f;

    struct SkinPart { public string name; public MeshFilter filter; public MeshRenderer renderer; public Mesh mesh; public Material[] materials; }
    static readonly Dictionary<PlayerRole, Dictionary<string, (Mesh mesh, Material[] materials)>> roleSkins = new();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ForgetSkins() => roleSkins.Clear();

    PlayerRoles roles;
    SkinPart[] skinParts;
    Transform torso, head;
    Renderer[] headRenderers;
    Vector3 headOffset;
    int headDefaultLayer;
    Transform lidR, lidL;
    Quaternion lidRestR, lidRestL;
    float headYaw, headPitch, blink = 2, blinkTime = 1;
    const float LidOpen = 35, LidShut = 64, BlinkClose = .055f, BlinkOpen = .085f;     // lids turn as the guests' do (GuestPose)
    Arm right, left;
    Leg rightLeg, leftLeg;
    Vector3 bodyPosition, walkDirection = Vector3.forward;
    Quaternion bodyRotation, yawRotation;
    float yaw, yawVelocity, air, lean, leanVelocity, roll;

    void Awake()
    {
        torso = transform.Find("Body");
        right = MakeArm("R", 1);
        left = MakeArm("L", -1);
        rightLeg = MakeLeg("R", 0);
        leftLeg = MakeLeg("L", Mathf.PI);
        right.leg = rightLeg;
        left.leg = leftLeg;
        motor.Stepped += OnStep;
        motor.Landed += fall => { if (fall > 1.5f) Puffs.Play(motor.transform.position, 12); };
        head = transform.Find("Head");
        if (head)
        {
            lidR = transform.Find("EyelidR");
            lidL = transform.Find("EyelidL");
            if (lidR) { lidR.SetParent(head, true); lidRestR = lidR.localRotation; }
            if (lidL) { lidL.SetParent(head, true); lidRestL = lidL.localRotation; }
            headOffset = head.localPosition;
            headRenderers = head.GetComponentsInChildren<Renderer>(true);
            headDefaultLayer = head.gameObject.layer;
            SetLocalHeadHidden(isLocalPlayer);
        }
        var filters = GetComponentsInChildren<MeshFilter>(true);
        skinParts = new SkinPart[filters.Length];
        for (int i = 0; i < filters.Length; i++)
        {
            var r = filters[i].GetComponent<MeshRenderer>();
            skinParts[i] = new SkinPart { name = filters[i].name, filter = filters[i], renderer = r, mesh = filters[i].sharedMesh, materials = r ? r.sharedMaterials : null };
        }
        roles = motor ? motor.GetComponent<PlayerRoles>() : GetComponentInParent<PlayerRoles>();
    }

    void OnEnable() { if (roles) roles.Changed += ApplyRoleSkin; }
    void OnDisable() { if (roles) roles.Changed -= ApplyRoleSkin; }

    /// Swaps every body part's mesh and materials to match the player's current job.
    public void ApplyRoleSkin(PlayerRole role)
    {
        if (skinParts == null) return;
        var skin = SkinOf(role);
        foreach (var p in skinParts)
        {
            if (!p.filter || !p.renderer) continue;
            Wear(p, p.filter, p.renderer, skin);
        }
        if (head) SetLocalHeadHidden(isLocalPlayer);
    }

    /// The same clothes for a copy of this body: another player in co-op.
    public void Dress(Transform copy, PlayerRole role)
    {
        var skin = SkinOf(role);
        foreach (var f in copy.GetComponentsInChildren<MeshFilter>(true))
            foreach (var p in skinParts)
                if (p.name == f.name && p.renderer) { Wear(p, f, f.GetComponent<MeshRenderer>(), skin); break; }
    }

    static Dictionary<string, (Mesh mesh, Material[] materials)> SkinOf(PlayerRole role)
    {
        Dictionary<string, (Mesh mesh, Material[] materials)> skin = null;
        if (role != PlayerRole.DefaultPlayer && !roleSkins.TryGetValue(role, out skin))
        {
            var prefab = Resources.Load<GameObject>("PlayerSkins/" + role + "_FP");
            if (prefab)
            {
                skin = new Dictionary<string, (Mesh, Material[])>();
                foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    if (mr) skin[mf.name] = (mf.sharedMesh, mr.sharedMaterials);
                }
                roleSkins[role] = skin;
            }
        }
        return skin;
    }

    static void Wear(SkinPart p, MeshFilter filter, MeshRenderer renderer, Dictionary<string, (Mesh mesh, Material[] materials)> skin)
    {
        bool has = skin != null && skin.TryGetValue(p.name, out var s) && s.mesh;
        filter.sharedMesh = has ? skin[p.name].mesh : p.mesh;
        renderer.sharedMaterials = has ? skin[p.name].materials : p.materials;
    }

    /// Hidden: on LocalHead, which the owner's camera leaves out; Scene view and other cameras still see it.
    /// Shown: back on its own layer, for other players in co-op or a third-person camera.
    public void SetLocalHeadHidden(bool hide)
    {
        if (headRenderers == null) return;
        int layer = hide ? GameLayers.LocalHead : headDefaultLayer;
        foreach (var t in head.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        foreach (var r in headRenderers)
        {
            r.enabled = true;
            r.shadowCastingMode = hide && shadowBody ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;   // shadowBody already casts the head's shadow
        }
        if (!hide) return;
        Camera cam = view ? view.GetComponentInChildren<Camera>(true) ?? view.GetComponentInParent<Camera>() : null;
        if (!cam) cam = Camera.main;
        if (cam) cam.cullingMask &= ~(1 << GameLayers.LocalHead);
    }

    void Start()
    {
        yaw = motor.Yaw;
        if (roles) ApplyRoleSkin(roles.Current);
    }

    Arm MakeArm(string s, float side)
    {
        var a = new Arm
        {
            upper = transform.Find("UpperArm" + s), fore = transform.Find("Forearm" + s), hand = transform.Find("Hand" + s),
            thumb = transform.Find("Thumb" + s), side = side,
            fingers = new[] { transform.Find($"Finger{s}1"), transform.Find($"Finger{s}2"), transform.Find($"Finger{s}3") },
        };
        a.shoulder = a.upper.localPosition;
        a.upperLength = a.upper.localPosition.y - a.fore.localPosition.y;
        a.foreLength = a.fore.localPosition.y - a.hand.localPosition.y;
        foreach (var f in a.fingers) f.SetParent(a.hand, true);
        a.thumb.SetParent(a.hand, true);
        return a;
    }

    Leg MakeLeg(string s, float offset)
    {
        var l = new Leg { thigh = transform.Find("Thigh" + s), shin = transform.Find("Shin" + s), foot = transform.Find("Foot" + s), offset = offset };
        l.hip = l.thigh.localPosition;
        l.thighLength = l.thigh.localPosition.y - l.shin.localPosition.y;
        l.shinLength = l.shin.localPosition.y - l.foot.localPosition.y;
        l.ankle = l.foot.localPosition.y;
        return l;
    }

    void OnStep()
    {
        var leg = Mathf.Sin(motor.Phase) > 0 ? rightLeg : leftLeg;
        if (motor.transform.position.y < .05f) Puffs.Play(leg.foot.position + Vector3.down * leg.ankle, motor.Stride > 1.1f ? 5 : 2, .6f);
    }

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, .033f);
        if (dt == 0) return;     // paused
        if (dt <= 0) return;
        TurnBody(dt);
        PoseTorsoAndLegs(dt);
        if (head) PoseHead(dt);

        Solve(right, Animate(right, dt), dt);
        Solve(left, Animate(left, dt), dt);

        if (shadowBody) shadowBody.SetPositionAndRotation(torso.position, torso.rotation);
    }

    /// The head sits on the neck and turns, within limits and a little behind, toward where the camera looks.
    /// It breathes and looks about when standing, bobs with the steps when walking, and blinks.
    void PoseHead(float dt)
    {
        head.position = bodyPosition + bodyRotation * headOffset;
        float yawTo = 0, pitchTo = 0;
        if (view)
        {
            Vector3 look = Quaternion.Inverse(bodyRotation) * view.forward;
            yawTo = Mathf.Clamp(Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, -maxHeadYaw, maxHeadYaw);
            pitchTo = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(look.y, -1, 1)) * Mathf.Rad2Deg, -maxHeadPitch, maxHeadPitch);
        }
        float k = 1 - Mathf.Exp(-headFollow * dt);
        headYaw = Mathf.LerpAngle(headYaw, yawTo, k);
        headPitch = Mathf.LerpAngle(headPitch, pitchTo, k);

        float walk = Mathf.Clamp01(motor.Stride), still = 1 - walk, t = Time.time;
        float nod = Mathf.Sin(t * 1.7f) * 1.2f * still + Mathf.Sin(motor.Phase * 2) * 2.5f * walk;
        float sway = (Mathf.Sin(t * .37f) + Mathf.Sin(t * .61f + 1) * .5f) * 3 * still;
        float tilt = Mathf.Sin(motor.Phase) * 3 * walk + Mathf.Sin(t * .45f) * 1.5f * still;
        head.rotation = bodyRotation * Quaternion.Euler(headPitch + nod, headYaw + sway, tilt);

        blink -= dt;
        if (blink <= 0) { blinkTime = 0; blink = Random.value < .15f ? .22f : Random.Range(2.5f, 5.5f); }   // now and then a double blink
        blinkTime += dt;
        float shut = blinkTime < BlinkClose ? Mathf.SmoothStep(0, 1, blinkTime / BlinkClose) : Mathf.SmoothStep(1, 0, (blinkTime - BlinkClose) / BlinkOpen);
        var lid = Quaternion.Euler(Mathf.Lerp(-LidOpen, LidShut, shut), 0, 0);
        if (lidR) lidR.localRotation = lidRestR * lid;
        if (lidL) lidL.localRotation = lidRestL * lid;
    }

    /// The feet stay planted for small looks around, then the body shuffles to catch up.
    void TurnBody(float dt)
    {
        if (motor.Ride != null)     // stands the way it goes; only the head looks around
        {
            yaw = motor.Ride.Heading;
            yawVelocity = 0;
            yawRotation = Quaternion.Euler(0, yaw, 0);
            return;
        }
        float error = Mathf.DeltaAngle(yaw, motor.Yaw);
        float slack = motor.Stride > .2f ? 0 : 16;
        float target = yaw + Mathf.Sign(error) * Mathf.Max(0, Mathf.Abs(error) - slack);
        yaw = Mathf.SmoothDampAngle(yaw, target, ref yawVelocity, .09f, 720, dt);
        yaw = motor.Yaw - Mathf.Clamp(Mathf.DeltaAngle(yaw, motor.Yaw), -45, 45);
        yawRotation = Quaternion.Euler(0, yaw, 0);
    }

    void PoseTorsoAndLegs(float dt)
    {
        Vector3 local = Quaternion.Inverse(yawRotation) * motor.Velocity;
        local.y = 0;
        if (local.magnitude > .3f) walkDirection = Vector3.Slerp(walkDirection, local.normalized, 1 - Mathf.Exp(-12 * dt)).normalized;
        if (walkDirection.sqrMagnitude < .5f) walkDirection = Vector3.forward;
        air = Mathf.MoveTowards(air, motor.Grounded ? 0 : 1, dt * (motor.Grounded ? 9 : 5));

        float stride = motor.Stride;
        float shuffle = Mathf.Clamp01(Mathf.Abs(yawVelocity) / 220) * (1 - Mathf.Clamp01(stride * 2)) * (1 - air);
        if (shuffle > .02f) motor.Phase += shuffle * 11 * dt;

        // lean into acceleration like a spring, never instantly
        Vector3 push = Quaternion.Inverse(yawRotation) * motor.Acceleration;
        float wantLean = local.z * .9f + push.z * .5f;
        leanVelocity += ((wantLean - lean) * 90 - leanVelocity * 14) * dt;
        lean += leanVelocity * dt;
        roll = Mathf.Lerp(roll, -local.x * .8f, 1 - Mathf.Exp(-8 * dt));

        // solve both legs first, then lower the hips until the longer one touches the ground
        float rightDrop = SwingLeg(rightLeg, stride, shuffle), leftDrop = SwingLeg(leftLeg, stride, shuffle);
        float full = rightLeg.thighLength + rightLeg.shinLength;
        float hips = Mathf.Lerp(Mathf.Max(rightDrop, leftDrop) - full, 0, air);

        if (motor.Ride != null) hips = -motor.Ride.Crouch;

        float breath = Mathf.Sin(Time.time * 1.9f);
        Quaternion tilt = Quaternion.Euler(lean, Mathf.Sin(motor.Phase) * 3 * stride, roll - Mathf.Sin(motor.Phase) * waddle * Mathf.Max(stride, shuffle));
        bodyRotation = yawRotation * tilt;
        Vector3 pelvis = motor.transform.position + Vector3.up * (HipHeight + hips);
        bodyPosition = pelvis - bodyRotation * (Vector3.up * HipHeight);
        torso.SetPositionAndRotation(bodyPosition, bodyRotation);
        torso.localScale = new Vector3(1 - breath * .004f, 1 + breath * .006f, 1 + breath * .008f);

        if (motor.Ride != null)
        {
            StandOnDeck(leftLeg, motor.Ride.Foot(-1));
            StandOnDeck(rightLeg, motor.Ride.Foot(1));
            return;
        }
        PlaceLeg(rightLeg);
        PlaceLeg(leftLeg);
    }

    /// The foot stays flat on the deck where the ride wants it, and the knee bends as far as that needs.
    void StandOnDeck(Leg leg, UnityEngine.Pose sole)
    {
        Quaternion foot = sole.rotation;
        Vector3 hip = bodyPosition + bodyRotation * leg.hip, ankle = sole.position + foot * Vector3.up * leg.ankle;
        Vector3 to = ankle - hip, ahead = foot * Vector3.forward;
        float a = leg.thighLength, b = leg.shinLength, distance = Mathf.Clamp(to.magnitude, .1f, (a + b) * .999f);
        Vector3 direction = to.normalized, bend = Vector3.ProjectOnPlane(ahead, direction).normalized;
        float cos = Mathf.Clamp((a * a + distance * distance - b * b) / (2 * a * distance), -1, 1);
        Vector3 knee = hip + direction * (cos * a) + bend * (Mathf.Sqrt(1 - cos * cos) * a);
        leg.thigh.SetPositionAndRotation(hip, Upright(hip - knee, ahead));
        leg.shin.SetPositionAndRotation(knee, Upright(knee - ankle, ahead));
        leg.foot.SetPositionAndRotation(ankle, foot);
    }

    static Quaternion Upright(Vector3 up, Vector3 ahead) => Quaternion.LookRotation(Vector3.ProjectOnPlane(ahead, up), up);

    /// Sets the joint rotations and returns how far below the hip the ankle ends up.
    float SwingLeg(Leg leg, float stride, float shuffle)
    {
        float phase = motor.Phase + leg.offset;
        float swing = Mathf.Sin(phase) * legSwing * stride;
        // the knee folds only while the foot travels forward
        float lift = Mathf.Pow(Mathf.Max(0, Mathf.Cos(phase)), 1.4f);
        float knee = lift * kneeBend * Mathf.Max(stride, shuffle * .7f) + 4;
        swing += knee * .45f;
        bool front = leg == rightLeg;
        swing = Mathf.Lerp(swing, front ? 38 : 14, air);
        knee = Mathf.Lerp(knee, front ? 55 : 42, air);

        Vector3 axis = Vector3.Cross(Vector3.up, walkDirection);
        Quaternion bendForward = Quaternion.AngleAxis(-knee * .45f, Vector3.right);
        Quaternion thigh = Quaternion.AngleAxis(-(swing - knee * .45f), axis) * bendForward;
        Quaternion shin = thigh * Quaternion.AngleAxis(knee, Vector3.right);
        leg.thigh.rotation = yawRotation * thigh;
        leg.shin.rotation = yawRotation * shin;

        // heel first at the front of the step, toes pushing off at the back
        float toe = Mathf.Max(0, Mathf.Sin(phase)) * -14 * stride + Mathf.Max(0, -Mathf.Sin(phase - .35f)) * 24 * stride;
        toe = Mathf.Lerp(toe * Mathf.Sign(walkDirection.z + .01f), 22, air);
        leg.foot.rotation = yawRotation * Quaternion.Euler(toe, leg.hip.x > 0 ? 9 : -9, 0);
        return -(thigh * Vector3.down * leg.thighLength + shin * Vector3.down * leg.shinLength).y;
    }

    void PlaceLeg(Leg leg)
    {
        leg.thigh.position = bodyPosition + bodyRotation * leg.hip;
        leg.shin.position = leg.thigh.position - leg.thigh.up * leg.thighLength;
        leg.foot.position = leg.shin.position - leg.shin.up * leg.shinLength;
    }

    Grip Wanted(Arm arm)
    {
        bool noTray = tray.Loose;
        if (grab.Both) return grab.Current == WaiterGrab.State.Reaching ? Grip.Reach : Grip.Hold;
        if (noTray || arm.side != tray.Side)    // a free hand
        {
            if (grab.In(arm.side)) return arm.side == grab.Hand && grab.Current == WaiterGrab.State.Reaching ? Grip.Reach : Grip.Hold;
            if (BeachBall.HeldBy(this)) return Grip.Ball;
            if (BeachBall.ThrowingBy(this, out _)) return Grip.BallThrow;
            if (motor.Ride != null && motor.Ride.Handle(arm.side) && !tray.IsSwapping) return Grip.Bar;
            if (noTray) return Grip.Hang;
            if (tray.IsSwapping) return Grip.Under;    // keeps its support until the other hand has it
            bool steady = tray.IsCarried && tray.View != ServingTray.Place.Aside && (tray.ItemCount > 0 || tray.Lean.magnitude > 5);
            return steady ? Grip.Edge : Grip.Hang;
        }
        return tray.Current switch
        {
            ServingTray.State.Carried => Grip.Under,
            ServingTray.State.Resting or ServingTray.State.Falling => Grip.Hang,
            _ => Grip.Edge,
        };
    }

    Pose Animate(Arm arm, float dt)
    {
        Grip wanted = Wanted(arm);
        if (wanted != arm.grip)
        {
            // Reach and Hold share a pose, so only the fingers need to close between them
            bool continuous = arm.grip == Grip.Reach && wanted == Grip.Hold;
            arm.grip = wanted;
            if (!continuous) { arm.from = arm.local; arm.time = 0; }
        }
        bool food = arm.grip == Grip.Reach || arm.grip == Grip.Hold;
        float blend = food ? grab.reachTime : arm.grip == Grip.Ball || arm.grip == Grip.BallThrow ? .16f : arm.grip == Grip.Edge && arm.side == tray.Side ? tray.reachTime : .26f;
        arm.time += dt / blend;

        BeachBall heldBall = arm.grip == Grip.Ball ? BeachBall.HeldBy(this) : null;
        Pose target = arm.grip switch
        {
            Grip.Hang => Hanging(arm),
            Grip.Under => UnderTray(arm),
            Grip.Edge => TrayEdge(arm),
            Grip.Bar when motor.Ride != null && motor.Ride.Handle(arm.side) => OnBar(arm, motor.Ride.Handle(arm.side)),
            Grip.Bar => Hanging(arm),
            Grip.Ball when heldBall => OnBall(arm, heldBall),
            Grip.Ball => Hanging(arm),
            Grip.BallThrow when BeachBall.ThrowingBy(this, out Vector3 tDir) => AfterBallThrow(arm, tDir),
            Grip.BallThrow => Hanging(arm),
            _ => grab.Both ? AtSide(arm, grab.Both) : Round(arm, grab.In(arm.side), dt),
        };
        Pose result = target;
        if (arm.posed && arm.time < 1)
        {
            Pose from = arm.from;
            from.position = bodyPosition + yawRotation * from.position;
            from.rotation = yawRotation * from.rotation;
            result = Pose.Blend(from, target, Mathf.SmoothStep(0, 1, arm.time));
            // travel in an arc rather than a straight line
            result.position += (Vector3.up * .05f + yawRotation * Vector3.right * (.07f * arm.side)) * Mathf.Sin(arm.time * Mathf.PI);
        }
        if (tray.IsCarried && !food && arm.grip != Grip.Bar && arm.grip != Grip.Ball && arm.grip != Grip.BallThrow)
        {
            // on its way from or to the tray a hand passes below it, never through it
            Vector3 up = tray.transform.up, palm = result.position + result.rotation * Vector3.down * .1f;
            foreach (Vector3 p in new[] { result.position, palm })
            {
                Vector3 off = p - tray.transform.position;
                float over = Vector3.Dot(off, up) + .034f;
                if (over > 0 && over < .3f && Vector3.ProjectOnPlane(off, up).magnitude < tray.radius + .03f) result.position -= up * over;
            }
        }
        arm.posed = true;
        arm.local = result;
        arm.local.position = Quaternion.Inverse(yawRotation) * (result.position - bodyPosition);
        arm.local.rotation = Quaternion.Inverse(yawRotation) * result.rotation;
        return result;
    }

    Pose Hanging(Arm arm)
    {
        float swing = -Mathf.Sin(motor.Phase + arm.leg.offset) * motor.Stride;
        Vector3 local = arm.shoulder + new Vector3((.07f + air * .25f) * arm.side, -.62f + Mathf.Abs(swing) * .05f + air * .22f, .07f + swing * .2f);
        Vector3 fingers = bodyRotation * new Vector3((.1f + air) * arm.side, -1, .15f + swing * .5f);
        return new Pose(bodyPosition + bodyRotation * local, fingers, bodyRotation * Vector3.left * arm.side, 22);
    }

    Pose UnderTray(Arm arm)
    {
        Quaternion q = tray.HandRotation;
        Vector3 fingers = q * new Vector3(-.35f * arm.side, 0, 1).normalized;
        float apart = tray.IsSwapping ? .12f : .03f;
        return new Pose(tray.transform.position - fingers * .13f + q * new Vector3(apart * arm.side, -.035f, 0), fingers, q * Vector3.up, -6);
    }

    Pose TrayEdge(Arm arm)
    {
        // a tray standing on a table is taken by the side facing the waiter
        Quaternion q = tray.IsCarried ? tray.HandRotation : yawRotation;
        Vector3 fingers = q * new Vector3(-arm.side, 0, .25f).normalized;
        Vector3 rim = tray.transform.position + q * new Vector3((tray.radius - .02f) * arm.side, tray.IsCarried ? -.028f : .02f, -.07f);
        return new Pose(rim - fingers * .13f, fingers, q * Vector3.up, 14);
    }

    /// The palm flat under the plate; near a table only the rim is held, so that the hand stays out of the table.
    Pose UnderPlate(Arm arm, Carryable item)
    {
        bool low = item == grab.Held && (arm.grip == Grip.Reach || grab.OverSurface);
        arm.over = Mathf.MoveTowards(arm.over, low ? 1 : 0, Time.deltaTime * 7);
        float k = Mathf.SmoothStep(0, 1, arm.over);
        Vector3 ahead = Vector3.Lerp(new Vector3(-.41f * arm.side, 0, .91f), -WaiterGrab.AlongArm(arm.side), arm.shelf);
        Vector3 fingers = Quaternion.Euler(0, arm.aside, 0) * yawRotation * Vector3.Lerp(ahead, new Vector3(-.91f * arm.side, 0, .41f), k).normalized;
        // part of the plate: the palm tips with it, the fingers lie against it up to its middle and the thumb holds the rim
        Vector3 up = item.transform.up;
        fingers = Vector3.ProjectOnPlane(fingers, up).normalized;
        Vector3 wrist = item.transform.position - fingers * (item.radius + Mathf.Lerp(.066f, .085f, k)) + up * Mathf.Lerp(-.029f, .004f, k);
        return new Pose(wrist, fingers, up, Mathf.Lerp(6, 12, k));
    }

    /// One hand on each side of a box or a keg, low down, the fingers pointing ahead and a little under it.
    Pose AtSide(Arm arm, Carryable item)
    {
        Vector3 out_ = item.transform.right * arm.side, up = item.transform.up, ahead = item.transform.forward;
        Vector3 fingers = (ahead * .82f - up * .5f).normalized;
        Vector3 palm = item.transform.position + out_ * (item.Girth + .034f) + up * (item.height * .42f) - ahead * .02f;
        return new Pose(palm - fingers * .1f, fingers, -out_, 4);
    }

    /// Both hands cradling the left and right sides of the beach ball, fingers curved around its skin.
    Pose OnBall(Arm arm, BeachBall ball)
    {
        Vector3 right = view ? view.right : yawRotation * Vector3.right;
        Vector3 up = view ? view.up : Vector3.up;
        Vector3 ahead = view ? view.forward : yawRotation * Vector3.forward;
        Vector3 out_ = right * arm.side;
        Vector3 surfOut = (out_ * .92f - up * .26f - ahead * .25f).normalized;
        Vector3 palm = ball.WorldCentre + surfOut * (ball.WorldRadius + .026f);
        Vector3 fingers = (ahead * .84f + up * .32f - out_ * .38f).normalized;
        float curl = Mathf.Lerp(18f, 30f, ball.Charge);
        return new Pose(palm - fingers * .1f, fingers, -surfOut, curl);
    }

    /// Brief forward follow-through after releasing a thrown beach ball.
    Pose AfterBallThrow(Arm arm, Vector3 throwDir)
    {
        Vector3 ahead = throwDir.sqrMagnitude > 1e-4f ? throwDir.normalized : (view ? view.forward : yawRotation * Vector3.forward);
        Vector3 right = view ? view.right : yawRotation * Vector3.right;
        Vector3 up = view ? view.up : Vector3.up;
        Vector3 origin = view ? view.position : bodyPosition + Vector3.up * 1.45f;
        Vector3 palm = origin + ahead * .72f + right * (.24f * arm.side) - up * .16f;
        Vector3 fingers = (ahead * .9f + up * .22f - right * (.12f * arm.side)).normalized;
        return new Pose(palm - fingers * .1f, fingers, -right * arm.side, -4f);
    }

    /// Comes to it from the side on which nothing else is in the way of the hand and the forearm.
    Pose Round(Arm arm, Carryable item, float dt)
    {
        float want = 0;
        if (item && !item.handle && (arm.grip == Grip.Reach || grab.OverSurface && item == grab.Held))
        {
            near.Clear();
            foreach (var c in Carryable.All)
                if (c != item && !c.IsHeld && !c.IsBroken && (c.transform.position - item.transform.position).sqrMagnitude < .5f) TableTop.Add(near, c, c.transform.position);
            float now = arm.aside, over = arm.over, least = 99;
            Vector3 shoulder = bodyPosition + bodyRotation * arm.shoulder;
            if (near.Count > 0)
                for (int i = 0; i < 9; i++)
                {
                    float turn = (i + 1) / 2 * 22 * (i % 2 == 0 ? 1 : -1);
                    arm.aside = turn;
                    Pose p = Around(arm, item);
                    Vector3 fingers = -(p.rotation * Vector3.up), back = shoulder - p.position;
                    float cost = Mathf.Abs(turn) * .0003f + Mathf.Abs(turn - now) * .0001f;
                    for (int j = 0; j < 7; j++) cost += TableTop.Inside(near, j < 3 ? p.position + fingers * (j * .07f) : p.position + back.normalized * ((j - 2) * .09f), .05f, null);
                    if (cost >= least) continue;
                    least = cost;
                    want = turn;
                }
            arm.aside = now;
            arm.over = over;
        }
        arm.aside = Mathf.MoveTowards(arm.aside, want, dt * 420);
        return Around(arm, item);
    }

    readonly List<TableTop.Thing> near = new List<TableTop.Thing>();

    const float Slim = .06f;

    Pose Around(Arm arm, Carryable item)
    {
        if (!item) return Hanging(arm);
        if (item.plate || item.onPalm) return UnderPlate(arm, item);
        if (item.handle) return AroundHandle(arm, item.handle);
        Vector3 centre = item.transform.position + item.transform.up * (item.height * .4f);
        Vector3 away = Vector3.ProjectOnPlane(arm.upper.position - centre, Vector3.up).normalized;
        away = Quaternion.Euler(0, arm.aside, 0) * (away * .7f + view.right * (.8f * arm.side)).normalized;
        Vector3 fingers = (Vector3.Cross(away, Vector3.up) + Vector3.up * .25f).normalized;
        if (Vector3.Dot(fingers, Quaternion.Euler(0, arm.aside, 0) * view.forward) < 0) fingers = (Vector3.Cross(Vector3.up, away) + Vector3.up * .25f).normalized;
        if (item.CupGrip is var r && r > 0)
        {
            // the palm against its side, and the fingers close until they touch it
            fingers = Vector3.ProjectOnPlane(fingers, Vector3.up).normalized;
            return new Pose(centre + away * (r + .03f) - fingers * .075f, fingers, -away, arm.grip == Grip.Reach ? 5 : TableTop.Curl(r, .075f, .13f, .03f, .026f));
        }
        if (item.Girth < Slim)
        {
            // a bottle lies in the fist: the fingers go all the way round it
            fingers = (fingers - Vector3.up * .25f).normalized;
            return new Pose(centre + away * (item.Girth + .022f) - fingers * .1f, fingers, -away, arm.grip == Grip.Reach ? 5 : slimCurl);
        }
        return new Pose(centre + away * (item.radius + .03f) - fingers * .12f, fingers, -away, arm.grip == Grip.Reach ? -12 : Mathf.Lerp(48, 20, item.radius / .16f));
    }

    /// A fist: the handle lies across the palm, the thumb towards the thing itself.
    Pose AroundHandle(Arm arm, Transform handle)
    {
        Vector3 along = handle.forward, inward = Vector3.Cross(handle.up, along) * -arm.side;
        float a = handleAngle * Mathf.Deg2Rad;
        Vector3 fingers = inward * Mathf.Cos(a) - handle.up * Mathf.Sin(a), palm = handle.up * Mathf.Cos(a) + inward * Mathf.Sin(a);
        return new Pose(handle.position - fingers * handleInPalm.x - palm * handleInPalm.y, fingers, palm, arm.grip == Grip.Reach ? 25 : handleCurl);
    }

    /// Over the handlebar from behind, the fingers closed around it.
    Pose OnBar(Arm arm, Transform bar)
    {
        Vector3 fingers = Quaternion.AngleAxis(20, bar.right) * bar.forward, palm = Vector3.Cross(fingers, bar.right);
        if (palm.y > 0) palm = -palm;
        return new Pose(bar.position - fingers * handleInPalm.x - palm * handleInPalm.y, fingers, palm, handleCurl);
    }

    /// Two-bone reach. Past full length the arm stretches: rubbery, but the hand always arrives.
    void Solve(Arm arm, Pose pose, float dt)
    {
        Vector3 shoulder = bodyPosition + bodyRotation * arm.shoulder;
        Vector3 to = pose.position - shoulder;
        float distance = Mathf.Max(to.magnitude, .12f), reach = (arm.upperLength + arm.foreLength) * .985f;
        float stretch = Mathf.Max(1, distance / reach);
        float a = arm.upperLength * stretch, b = arm.foreLength * stretch;
        Vector3 direction = to / Mathf.Max(to.magnitude, .0001f);
        Vector3 pole = bodyRotation * new Vector3(arm.side * .75f, -1, -.25f);
        Vector3 bend = Vector3.ProjectOnPlane(pole, direction).normalized;

        float cos = Mathf.Clamp((a * a + distance * distance - b * b) / (2 * a * distance), -1, 1);
        Vector3 elbow = shoulder + direction * (cos * a) + bend * (Mathf.Sqrt(1 - cos * cos) * a);
        Vector3 wrist = shoulder + direction * distance;
        // a second plate lies on the forearm: the elbow goes wherever the arm then passes right under it
        var shelf = grab.OnArm(arm.side);
        arm.shelf = Mathf.MoveTowards(arm.shelf, shelf ? 1 : 0, dt * 6);
        if (shelf)
        {
            Vector3 under = shelf.transform.position - shelf.transform.up * ForearmRadius - wrist;
            arm.elbow = Quaternion.Inverse(yawRotation) * (wrist + under.normalized * Mathf.Max(arm.foreLength, under.magnitude + .1f) - bodyPosition);
        }
        if (arm.shelf > 0)
        {
            float k = Mathf.SmoothStep(0, 1, arm.shelf);
            elbow = Vector3.Lerp(elbow, bodyPosition + yawRotation * arm.elbow, k);
            bend = Vector3.Slerp(bend, Vector3.down, k);      // the fin hangs down, out of the way of the plate
        }
        PlaceBone(arm.upper, shoulder, elbow, bend, (elbow - shoulder).magnitude / arm.upperLength);
        PlaceBone(arm.fore, elbow, wrist, bend, (wrist - elbow).magnitude / arm.foreLength);
        arm.hand.SetPositionAndRotation(wrist, pose.rotation);

        arm.curl = Mathf.Lerp(arm.curl, pose.curl, 1 - Mathf.Exp(-20 * dt));
        for (int i = 0; i < 3; i++)
        {
            float ripple = Mathf.Sin(Time.time * 2.3f + i * .8f) * 1.5f;
            arm.fingers[i].localRotation = Quaternion.Euler(-arm.curl - ripple, 0, (i - 1) * Mathf.Clamp(10 - arm.curl * .2f, 0, 12));
        }
        var held = grab.In(arm.side);
        bool rim = held && (held.plate || held.onPalm) && (arm.grip == Grip.Hold || arm.grip == Grip.Reach);
        arm.thumbUp = Mathf.MoveTowards(arm.thumbUp, rim ? 46 * (1 - arm.over) : 0, dt * 400);
        arm.thumb.localRotation = Quaternion.Euler(-arm.curl * (held && !held.handle && held.CupKind >= 0 ? .55f : .7f) - arm.thumbUp, 0, 0);
    }

    static void PlaceBone(Transform bone, Vector3 from, Vector3 to, Vector3 bend, float stretch)
    {
        Vector3 along = (to - from).normalized;
        Vector3 inside = Vector3.ProjectOnPlane(-bend, along);
        if (inside.sqrMagnitude < .0001f) inside = Vector3.ProjectOnPlane(Vector3.forward, along);
        bone.SetPositionAndRotation(from, Quaternion.LookRotation(inside.normalized, -along));
        float thin = 1 / Mathf.Sqrt(stretch);
        bone.localScale = new Vector3(thin, stretch, thin);
    }
}
