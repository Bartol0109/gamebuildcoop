using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Pickable, throwable, bouncy beach ball. Throwing it at guests immediately makes them angry.
/// Carried physically in both hands in front of the camera: drops if blocked/squeezed by an obstacle.
/// Tap Grab for a toss, hold Grab to charge a throw, press Tray (E) to set it down gently.
[DefaultExecutionOrder(-50)]
public class BeachBall : Interactable, IKept
{
    [Header("Holding")]
    [Tooltip("Metres in front of the camera.")] public float holdForward = 0.92f;
    [Tooltip("Metres below the eye line.")] public float holdDown = 0.26f;
    [Tooltip("Sideways offset; 0 keeps it straight in front.")] public float holdRight = 0f;
    [Tooltip("How firmly the hands track the hold spot.")] public float holdSpring = 22f;
    [Tooltip("Max speed the held ball may move to catch up to the hands while touching an obstacle.")] public float maxHoldSpeed = 10f;
    [Tooltip("Max catch-up speed in open air, so quick turns track smoothly.")] public float maxHoldSpeedFree = 18f;
    [Tooltip("Seconds a world contact counts as still touching.")] public float contactMemory = 0.10f;
    [Tooltip("Drop the ball if an obstacle pushes it this far from the hands.")] public float dropDistance = 0.36f;
    [Tooltip("Drop the ball if an obstacle squeezes it closer than this to the camera.")] public float minCameraDistance = 0.58f;
    [Tooltip("Seconds after pickup before obstacle-drop activates, so the ball can slide into the hands.")] public float pickupDropGrace = 0.22f;
    [Tooltip("How far the ball pulls back towards you at full charge.")] public float chargePullBack = 0.18f;

    [Header("Throwing")]
    public float tossSpeed = 7.5f;
    public float throwSpeed = 13.5f;
    [Tooltip("Seconds of holding Grab for the strongest throw.")] public float chargeTime = 0.75f;
    [Tooltip("Degrees a soft toss is lifted above the centre dot; a full throw flies straight at it.")] public float throwLift = 4f;
    [Tooltip("Aim distance when the centre dot looks at nothing.")] public float aimDistance = 25f;
    public float maxAimDistance = 35f;
    public float minAimDistance = 1.5f;
    public float carrierInherit = 0.45f;
    public float carrierVerticalInherit = 0.2f;
    public float backspin = 7f;
    public float dropSpeed = 1.2f;
    [Tooltip("Seconds the ball ignores the thrower after leaving the hand.")] public float ignoreThrower = 0.15f;
    [Tooltip("Seconds the arms stay in follow-through after a throw.")] public float throwFollowTime = 0.22f;

    [Header("Physics")]
    public float mass = 0.25f;
    public float linearDamping = 0.45f;
    public float angularDamping = 0.45f;
    public float bounciness = 0.8f;
    [Range(0, 1)] public float gravityReduction = 0.3f;
    public float magnus = 0.012f;
    public float maxMagnus = 2.5f;

    [Header("Kicking")]
    public float kickMinSpeed = 1.2f;
    public float kickStrength = 1.1f;
    public float kickPop = 1.6f;
    public float kickCooldown = 0.35f;

    [Header("Water")]
    public float buoyancy = 2.6f;
    public float waterDamping = 2.5f;
    [Tooltip("How fast the waves bring it back to the beach, m/s. Farther out they are a little faster.")]
    public float washSpeed = 0.42f;

    [Header("Guests")]
    public float hitSpeedThreshold = 1.15f;
    public float guestHitCooldown = 4.0f;
    public float guestHitRadius = 0.45f;

    Rigidbody rb;
    SphereCollider sphere;
    PlayerInteractor holder;
    Transform lastThrowerRoot;
    Vector3 lastThrowDir;
    float followTimer;
    float lastWorldContactTime = -10f;
    Vector3 homePos;
    float thrownTimer, pickupGrace, heldTime, charge, kickTimer;
    bool charging;
    Quaternion heldLocalRotation = Quaternion.identity;
    Collider[] ignored;
    float ignoreTimer;
    // on its way back from the sea
    bool adrift, toIslet, inWater;
    float bestAway, stuckTimer, sideTimer, sideWay = 1f;
    readonly Collider[] overlap = new Collider[16];
    readonly Dictionary<Guest, float> recentlyHit = new Dictionary<Guest, float>();

    public override Vector3 Focus => transform.TransformPoint(Vector3.up * 0.3f);
    public override bool ClickToo => true;
    public float WorldRadius => sphere ? sphere.radius * Mathf.Abs(transform.lossyScale.y) : 0.3f;
    public Vector3 WorldCentre => sphere ? transform.TransformPoint(sphere.center) : Focus;
    public float Charge => charging ? charge : 0f;

    // ------------------------------------------------------------------ playing together: whoever had it last moves it for everybody
    bool elsewhere, toldHeld;

    public Transform Frame => transform;
    public bool InHand => elsewhere ? toldHeld : holder;
    public void Tell(BinaryWriter w) => w.Write((bool)holder);
    public void Told(BinaryReader r) => toldHeld = r.ReadBoolean();
    public void Follow(Vector3 at, Quaternion turn) => transform.SetPositionAndRotation(at, turn);

    public void Kept(int who, Vector3 at, Quaternion turn)
    {
        bool mine = who == Coop.Instance.Me;
        if (mine != elsewhere) return;
        elsewhere = !mine;
        toldHeld = false;
        if (mine)
        {
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.isKinematic = false;
            rb.useGravity = true;
            return;
        }
        holder = null;
        charging = false;
        thrownTimer = 0f;
        RestoreThrowerCollisions();
        if (!rb.isKinematic) rb.linearVelocity = rb.angularVelocity = Vector3.zero;
        rb.interpolation = RigidbodyInterpolation.None;
        rb.isKinematic = true;
    }

    public static BeachBall HeldBy(Component player)
    {
        if (!player) return null;
        Transform root = player.transform.root;
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i] is BeachBall b && b.holder && b.holder.transform.root == root) return b;
        }
        return null;
    }

    public static bool ThrowingBy(Component player, out Vector3 throwDir)
    {
        throwDir = Vector3.forward;
        if (!player) return false;
        Transform root = player.transform.root;
        for (int i = 0; i < All.Count; i++)
        {
            if (All[i] is BeachBall b && b.followTimer > 0f && b.lastThrowerRoot == root)
            {
                throwDir = b.lastThrowDir;
                return true;
            }
        }
        return false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void HookSceneLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachToSceneBall();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachToSceneBall();

    static void AttachToSceneBall()
    {
        GameObject ballGo = null;
        var beach = GameObject.Find("Beach");
        if (beach)
        {
            var tf = beach.transform.Find("BeachBall");
            if (tf) ballGo = tf.gameObject;
        }
        if (!ballGo) ballGo = GameObject.Find("BeachBall");
        if (!ballGo) return;

        if (!ballGo.GetComponent<BeachBall>())
            ballGo.AddComponent<BeachBall>();
    }

    void Awake()
    {
        focusRadius = 0.34f;
        reach = 2.8f;
        priority = 2f;

        sphere = GetComponent<SphereCollider>();
        if (!sphere)
        {
            sphere = gameObject.AddComponent<SphereCollider>();
            sphere.center = Vector3.up * 0.3f;
            sphere.radius = 0.3f;
        }
        // always a beach ball, whatever the scene set up
        sphere.sharedMaterial = new PhysicsMaterial("BeachBallRuntime")
        {
            bounciness = bounciness,
            dynamicFriction = 0.35f,
            staticFriction = 0.35f,
            bounceCombine = PhysicsMaterialCombine.Maximum,
            frictionCombine = PhysicsMaterialCombine.Average
        };

        rb = GetComponent<Rigidbody>();
        if (!rb) rb = gameObject.AddComponent<Rigidbody>();
        rb.mass = mass;
        rb.linearDamping = linearDamping;
        rb.angularDamping = angularDamping;
        rb.maxAngularVelocity = 25f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        glowing = GetComponentsInChildren<MeshFilter>();
        homePos = transform.position;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        RestoreThrowerCollisions();
    }

    public override string Prompt(PlayerInteractor player)
    {
        if (InHand) return null;
        if (!player.HandFree) return "Hands full";
        return "Pick up beach ball";
    }

    public override bool Usable(PlayerInteractor player) => !InHand && player.HandFree;

    public override void Interact(PlayerInteractor player)
    {
        if (InHand || !player || !player.HandFree) return;
        CoopCast.Take(this);
        holder = player;
        pickupGrace = 0.12f;
        heldTime = 0f;
        charging = false;
        charge = 0f;
        thrownTimer = 0f;
        followTimer = 0f;

        IgnoreThrower(startCountdown: false);

        sphere.isTrigger = false;
        rb.isKinematic = false;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        Transform cam = View();
        heldLocalRotation = cam ? Quaternion.Inverse(cam.rotation) * transform.rotation : Quaternion.identity;
    }

    Transform View() => holder && holder.view ? holder.view : (Camera.main ? Camera.main.transform : null);
    static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward; }

    void Update()
    {
        if (followTimer > 0f) followTimer = Mathf.Max(0f, followTimer - Time.deltaTime);
        if (kickTimer > 0f) kickTimer -= Time.deltaTime;
        if (elsewhere) return;

        if (holder)
        {
            Transform cam = View();
            if (!cam) { DropOutOfHand(null); return; }

            heldTime += Time.deltaTime;

            if (pickupGrace > 0f)
            {
                pickupGrace -= Time.deltaTime;
                return;
            }

            var inp = holder.Input;
            if (!inp) return;

            if (inp.TrayPressed && !charging)
            {
                inp.TrayPressed = false;
                inp.GrabPressed = false;
                PlaceBall(cam);
                return;
            }
            if (inp.GrabPressed)
            {
                // consume so the press doesn't also grab a plate
                inp.GrabPressed = false;
                inp.TrayPressed = false;
                charging = true;
                charge = 0f;
            }
            if (charging)
            {
                charge = Mathf.Min(charge + Time.deltaTime / Mathf.Max(0.01f, chargeTime), 1f);
                if (!inp.GrabHeld) ThrowBall(cam);
            }
            return;
        }

        if (thrownTimer > 0f)
        {
            thrownTimer -= Time.deltaTime;
            CheckGuestProximityHit();
        }
        if (ignoreTimer > 0f && (ignoreTimer -= Time.deltaTime) <= 0f) RestoreThrowerCollisions();

        // Safety reset if knocked deep underwater or way off the island
        if (transform.position.y < -1.5f || (transform.position - homePos).sqrMagnitude > 65f * 65f)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            transform.position = homePos + Vector3.up * 0.2f;
            thrownTimer = 0f;
        }
    }

    /// The held spot: straight in front of the camera, pulled back a little while charging.
    Vector3 HoldPoint(Transform cam)
    {
        float pull = charging ? Mathf.SmoothStep(0f, 1f, charge) * chargePullBack : 0f;
        return cam.position + cam.forward * (holdForward - pull) - cam.up * holdDown + cam.right * holdRight;
    }

    /// The point under the centre dot: whatever the camera looks at, or far ahead.
    Vector3 AimPoint(Transform cam)
    {
        float dist = aimDistance;
        var hits = Physics.RaycastAll(cam.position, cam.forward, maxAimDistance, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            if (h.collider == sphere || IsHolder(h.collider)) continue;
            if (h.distance < dist) dist = h.distance;
        }
        return cam.position + cam.forward * Mathf.Max(dist, minAimDistance);
    }

    /// From the release point straight at the centre dot, lifted slightly so a soft toss still reaches it.
    Vector3 ThrowDirection(Transform cam, Vector3 from, float speed)
    {
        Vector3 f = (AimPoint(cam) - from).normalized;
        // more lift for softer throws, none when aiming steeply
        float lift = throwLift * Mathf.InverseLerp(throwSpeed, tossSpeed, speed) * (1f - Mathf.Abs(f.y));
        Vector3 right = Vector3.Cross(Vector3.up, f);   // Unity: up x forward = right
        if (right.sqrMagnitude < 1e-4f || lift <= 0f) return f;
        // negative angle about +right pitches the nose up
        return Quaternion.AngleAxis(-lift, right.normalized) * f;
    }

    bool IsHolder(Collider c) => holder && c && c.transform.IsChildOf(holder.transform.root);

    void Release(Vector3 velocity, Vector3 spin)
    {
        holder = null;
        charging = false;
        ignoreTimer = ignoreThrower;

        sphere.isTrigger = false;
        rb.isKinematic = false;
        rb.useGravity = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.linearVelocity = velocity;
        rb.angularVelocity = spin;
    }

    void ThrowBall(Transform cam)
    {
        var motor = holder.GetComponent<WaiterMotor>();
        Vector3 carrier = motor ? motor.Velocity : Vector3.zero;
        Vector3 inherit = new Vector3(carrier.x, 0f, carrier.z) * carrierInherit + Vector3.up * (Mathf.Max(0f, carrier.y) * carrierVerticalInherit);

        float speed = Mathf.Lerp(tossSpeed, throwSpeed, Mathf.SmoothStep(0f, 1f, charge));
        Vector3 from = WorldCentre;
        Vector3 dir = ThrowDirection(cam, from, speed);
        // backspin: -right in Unity, so Cross(spin, velocity) points up
        Vector3 spinAxis = Vector3.Cross(Vector3.up, dir);
        if (spinAxis.sqrMagnitude < 1e-4f) spinAxis = cam.right;
        Vector3 spin = -spinAxis.normalized * backspin * (speed / throwSpeed);

        lastThrowerRoot = holder.transform.root;
        lastThrowDir = dir;
        followTimer = throwFollowTime;

        Release(inherit + dir * speed, spin);
        thrownTimer = 4.0f;
    }

    void PlaceBall(Transform cam)
    {
        var motor = holder.GetComponent<WaiterMotor>();
        Vector3 carrier = motor ? motor.Velocity : Vector3.zero;
        Vector3 v = new Vector3(carrier.x, 0f, carrier.z) * 0.5f + Flat(cam.forward) * dropSpeed - Vector3.up * 0.4f;
        Release(v, Vector3.zero);
        thrownTimer = 0f;
    }

    /// Drops the ball naturally out of the hand when blocked or squeezed by an obstacle.
    void DropOutOfHand(Transform cam)
    {
        Vector3 v = Vector3.ClampMagnitude(rb.linearVelocity, 2.2f);
        if (cam)
        {
            // gentle pop slightly away from the camera so it never wedges in the player's face
            Vector3 away = Vector3.ProjectOnPlane(WorldCentre - cam.position, Vector3.up);
            if (away.sqrMagnitude > 1e-4f) v += away.normalized * 0.6f;
        }
        v.y = Mathf.Min(v.y, 0.5f);
        Release(v, Vector3.zero);
        thrownTimer = 0f;
    }

    void IgnoreThrower(bool startCountdown)
    {
        RestoreThrowerCollisions();
        ignored = holder ? holder.transform.root.GetComponentsInChildren<Collider>() : null;
        if (ignored == null) return;
        foreach (var c in ignored) if (c && c != sphere) Physics.IgnoreCollision(sphere, c, true);
        ignoreTimer = startCountdown ? ignoreThrower : 0f;
    }

    void RestoreThrowerCollisions()
    {
        if (ignored != null)
            foreach (var c in ignored) if (c && c != sphere) Physics.IgnoreCollision(sphere, c, false);
        ignored = null;
        ignoreTimer = 0f;
    }

    void FixedUpdate()
    {
        if (rb.isKinematic) return;

        if (holder)
        {
            Transform cam = View();
            if (!cam) { DropOutOfHand(null); return; }

            adrift = false;
            bestAway = 999f;
            toIslet = SeaSurface.NearIslet(new Vector2(rb.position.x, rb.position.z));
            var motor = holder.GetComponent<WaiterMotor>();
            Vector3 carrier = motor ? motor.Velocity : Vector3.zero;
            Vector3 targetCentre = HoldPoint(cam);
            Vector3 currentCentre = WorldCentre;
            Vector3 err = targetCentre - currentCentre;

            // only a real snag on a trunk, wall or prop drops it; fast turns in open air never do
            bool touchingObstacle = Time.time - lastWorldContactTime <= contactMemory;
            if (touchingObstacle && heldTime > pickupDropGrace)
            {
                if (err.magnitude > dropDistance || Vector3.Distance(currentCentre, cam.position) < minCameraDistance)
                {
                    DropOutOfHand(cam);
                    return;
                }
            }

            rb.linearVelocity = carrier + Vector3.ClampMagnitude(err * holdSpring, touchingObstacle ? maxHoldSpeed : maxHoldSpeedFree);

            // keep orientation steady relative to the camera — zero idle spin
            Quaternion wantRot = cam.rotation * heldLocalRotation;
            (wantRot * Quaternion.Inverse(rb.rotation)).ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;
            rb.angularVelocity = Mathf.Abs(angle) < 0.05f ? Vector3.zero : axis * (angle * Mathf.Deg2Rad * 16f);
            return;
        }

        float dt = Time.fixedDeltaTime;

        // floatier than a real ball: part of gravity cancelled
        rb.AddForce(-Physics.gravity * gravityReduction, ForceMode.Acceleration);

        // Magnus: backspin lifts, sidespin curves
        Vector3 m = Vector3.Cross(rb.angularVelocity, rb.linearVelocity) * magnus;
        if (m.y < 0f) m.y = 0f;   // gentle float only, never pushes it down
        rb.AddForce(Vector3.ClampMagnitude(m, maxMagnus), ForceMode.Acceleration);

        // bobs on the sea
        Vector3 c = WorldCentre;
        var q = new Vector2(c.x, c.z);
        float water = SeaSurface.Height(q, SeaSurface.Away(q, out _));
        float r = WorldRadius;
        float depth = water - (c.y - r);
        if (depth > 0.05f) adrift = true;
        if (inWater && depth < -0.08f) inWater = false;
        else if (!inWater && depth > 0.03f)
        {
            inWater = true;
            float hit = rb.linearVelocity.magnitude;
            if (-rb.linearVelocity.y > 0.9f || hit > 2.2f) SeaSplash.Make(new Vector3(c.x, water, c.z), Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(1f, 10f, hit)));
        }
        if (adrift) WashAshore(q, water, c.y - r, Mathf.Clamp01(depth / (2f * r)), dt);
        if (depth > 0f)
        {
            float sub = Mathf.Clamp01(depth / (2f * r));
            rb.AddForce(Vector3.up * (-Physics.gravity.y * (1f - gravityReduction) * buoyancy * sub), ForceMode.Acceleration);
            rb.linearVelocity *= 1f / (1f + waterDamping * sub * dt);
            rb.angularVelocity *= 1f / (1f + waterDamping * sub * dt);
        }
    }

    /// Every wave carries it a little nearer to the beach it was thrown from, and the last one leaves it on the sand.
    void WashAshore(Vector2 at, float water, float bottom, float sub, float dt)
    {
        const float up = -0.7f;       // so far up the sand
        float away = SeaSurface.Away(at, toIslet, out Vector2 outward);
        if (away < up) { adrift = false; bestAway = 999f; stuckTimer = sideTimer = 0f; return; }
        bool beach = away < 3f;
        if (bottom > water + (beach ? 0.25f : 0f)) return;      // in the air

        // held up by a post or a boat: a bit to the side, then on
        if (away < bestAway - 0.25f || away > bestAway + 3f) { bestAway = away; stuckTimer = 0f; }
        else if ((stuckTimer += dt) > 4f) { stuckTimer = 0f; bestAway = away; sideTimer = 3.5f; sideWay = -sideWay; }
        sideTimer -= dt;

        // quick on the crest, nearly still in the trough
        float crest = Mathf.Clamp((water - SeaSurface.Level) / 0.1f, -1f, 1f);
        float speed = washSpeed * (1f + Mathf.Clamp01(away / 30f) + 0.4f * Weather.Swell) * (1f + 0.75f * crest);
        Vector2 way = -outward;
        if (sideTimer > 0f) way = way * 0.3f + new Vector2(outward.y, -outward.x) * sideWay;
        // round the jetties, not under them
        if (FishIsland.Instance)
        {
            var jetty = FishIsland.Instance.NearestJetty(at);
            Vector3 p = jetty.transform.InverseTransformPoint(new Vector3(at.x, 0f, at.y));
            if (Mathf.Abs(p.x) < Jetty.Half + 0.7f && p.z > 0.5f && p.z < Jetty.Length + 3f)
            {
                Vector3 aside = jetty.transform.right * (Mathf.Abs(p.x) < 0.15f ? sideWay : Mathf.Sign(p.x));
                way = new Vector2(aside.x, aside.z) + way * (Mathf.Abs(p.x) < Jetty.Half + 0.3f ? 0f : 0.5f);
                if (sideTimer > 0f) way += outward * 0.8f;      // off a post
            }
        }
        Vector3 v = rb.linearVelocity;
        if (!beach) { way *= speed * (waterDamping * sub + linearDamping); rb.AddForce(new Vector3(way.x, 0f, way.y), ForceMode.Acceleration); return; }
        // where it is shallow it rolls, and there is hardly any water left to push it
        float lacks = speed - Vector2.Dot(new Vector2(v.x, v.z), way.normalized);
        if (lacks > 0f) rb.AddForce(new Vector3(way.x, 0f, way.y) * Mathf.Min(lacks * 5f, 5f), ForceMode.Acceleration);
    }

    void NoteWorldContact(Collision collision)
    {
        if (holder && !collision.collider.isTrigger && !IsHolder(collision.collider)) lastWorldContactTime = Time.time;
    }

    void OnCollisionEnter(Collision collision)
    {
        NoteWorldContact(collision);
        TryKick(collision);
        if (holder || thrownTimer <= 0f) return;
        if (collision.relativeVelocity.magnitude < hitSpeedThreshold) return;

        var guest = collision.collider.GetComponentInParent<Guest>();
        if (guest) TriggerGuestHit(guest, collision.GetContact(0).normal);
    }

    void OnCollisionStay(Collision collision)
    {
        NoteWorldContact(collision);
        TryKick(collision);
    }

    /// A player walking into the ball sends it rolling.
    void TryKick(Collision collision)
    {
        if (InHand || kickTimer > 0f || rb.isKinematic && !elsewhere) return;
        var motor = collision.collider.GetComponentInParent<WaiterMotor>();
        if (!motor) return;
        Vector3 v = motor.Velocity; v.y = 0f;
        if (v.magnitude < kickMinSpeed) return;
        if (elsewhere) CoopCast.Take(this);
        Vector3 dir = v.normalized;
        Vector3 target = v * kickStrength + Vector3.up * kickPop;
        Vector3 cur = rb.linearVelocity;
        if (Vector3.Dot(cur, dir) >= Vector3.Dot(target, dir)) return;
        rb.linearVelocity = new Vector3(target.x, Mathf.Max(cur.y, target.y), target.z);
        rb.angularVelocity += Vector3.Cross(Vector3.up, dir) * 4f;
        kickTimer = kickCooldown;
    }

    void CheckGuestProximityHit()
    {
        if (rb.isKinematic || rb.linearVelocity.magnitude < hitSpeedThreshold) return;

        Vector3 ballCenter = WorldCentre;
        int n = Physics.OverlapSphereNonAlloc(ballCenter, WorldRadius + guestHitRadius - 0.3f, overlap, ~0, QueryTriggerInteraction.Collide);
        for (int i = 0; i < n; i++)
        {
            var g = overlap[i] ? overlap[i].GetComponentInParent<Guest>() : null;
            if (!g || !(Coop.IsGuest ? g.gameObject.activeInHierarchy : g.isActiveAndEnabled)) continue;

            Vector3 gPos = g.transform.position;
            float dy = ballCenter.y - gPos.y;
            if (dy < -0.1f || dy > 1.95f) continue;
            Vector3 away = new Vector3(ballCenter.x - gPos.x, 0.35f, ballCenter.z - gPos.z).normalized;
            TriggerGuestHit(g, away);
        }
    }

    /// What they say to it.
    public static void Hit(Guest guest, Vector3 thrower)
    {
        if (!guest.TryGetComponent(out CustomerController customer)) StreetTalk.StruckAtWork(guest, thrower);
        else if (customer.enabled) customer.HitByBall();
        else if (guest.TryGetComponent(out StreetTalk passer)) passer.Struck(thrower);
    }

    void TriggerGuestHit(Guest guest, Vector3 bounceNormal)
    {
        float now = Time.time;
        if (recentlyHit.TryGetValue(guest, out float lastHit) && now - lastHit < guestHitCooldown)
            return;
        recentlyHit[guest] = now;

        Vector3 thrower = Camera.main ? Camera.main.transform.position : WorldCentre;
        if (!CoopCast.Struck(guest, thrower)) Hit(guest, thrower);

        // Playful bounce off the guest
        if (!rb.isKinematic)
        {
            Vector3 bounce = bounceNormal.sqrMagnitude > 0.01f ? bounceNormal.normalized : -rb.linearVelocity.normalized;
            rb.linearVelocity = bounce * Mathf.Clamp(rb.linearVelocity.magnitude * 0.45f, 2.2f, 5.5f) + Vector3.up * 2.2f;
        }
    }
}
