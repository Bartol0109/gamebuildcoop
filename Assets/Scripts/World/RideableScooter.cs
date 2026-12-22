using UnityEngine;

/// Rideable Mediterranean low-poly scooter purchased from Beach Market.
/// - Press E / LMB to mount (blocked if holding a bulky two-handed item).
/// - WASD to ride around the island, Shift for boost, mouse to look around.
/// - Press E or Space to dismount cleanly beside the scooter.
/// It moves in physics steps like the waiter does, and is drawn in between them, so the tray and the
/// camera ride along without shaking. Runs before PlayerInteractor and the tray: while riding, E is ours.
[DefaultExecutionOrder(-46)]
public class RideableScooter : Interactable, IRide, IKept
{
    [Header("Riding")]
    public float topSpeed = 7.4f;
    public float boostSpeed = 10.0f;
    public float reverseSpeed = 2.4f;
    public float acceleration = 8.5f;
    public float braking = 14.0f;
    public float coastDrag = 4.2f;
    public float turnRate = 115f;
    public float maxSteerAngle = 26f;
    [Tooltip("Height of the ground under the water (the sea is at -0.15) where the scooter stops.")]
    public float shallowest = -0.3f;
    [Tooltip("Degrees the rider can look to either side of where the scooter goes.")]
    public float lookAround = 120f;

    ScooterVisuals.Rig rig;
    CharacterController controller;
    BoxCollider parkedCollider;

    bool riding;
    float speed;
    float throttle, steerInput;
    bool boost;
    Vector3 lastPosition;
    Quaternion lastRotation;
    float shownHeading;
    int shownKmh = -1;
    float verticalVelocity;
    float steerAngle;
    float visualRoll;
    float wheelSpinDeg;
    Vector3 lastSafePos;

    // Rider references captured on mount and restored identically on dismount
    WaiterMotor riderMotor;
    WaiterInput riderInput;
    PlayerInteractor riderInteractor;
    Rigidbody riderRb;
    Collider[] riderColliders;
    bool[] riderColliderWasEnabled;

    // Minimal espresso-and-cream riding HUD pill
    RideHud hud;

    public ScooterVariant variant = ScooterVariant.OriginalTeal;

    public static RideableScooter Create(Vector3 position, Quaternion rotation, ScooterVariant variant = ScooterVariant.OriginalTeal)
    {
        var go = new GameObject(ScooterVisuals.FriendlyName(variant));
        go.layer = GameLayers.World;
        go.transform.SetPositionAndRotation(position, rotation);
        var scooter = go.AddComponent<RideableScooter>();
        scooter.variant = variant;
        scooter.Setup();
        CoopCast.Parked(scooter);
        return scooter;
    }

    // ------------------------------------------------------------------ playing together: whoever rides it moves it for everybody
    int keeper = -1;
    float toldSteer;
    bool Distant => keeper >= 0 && !riding;

    public Transform Frame => rig.visualRoot;
    public bool InHand => false;
    public void Tell(System.IO.BinaryWriter w) { w.Write(steerAngle); w.Write(speed); }
    public void Told(System.IO.BinaryReader r) { toldSteer = r.ReadSingle(); speed = r.ReadSingle(); }

    public void Follow(Vector3 at, Quaternion turn)
    {
        transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn.eulerAngles.y, 0f));
        rig.visualRoot.SetPositionAndRotation(at, turn);
        visualRoll = Mathf.DeltaAngle(0f, turn.eulerAngles.z);
    }

    public void Kept(int who, Vector3 at, Quaternion turn)
    {
        keeper = who;
        if (who == Coop.Instance.Me) { if (!riding) Mount(null); return; }
        if (riding) { Dismount(); keeper = who; }
        parkedCollider.enabled = who < 0;
        if (who >= 0) return;
        speed = toldSteer = 0f;
        transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn.eulerAngles.y, 0f));
        lastPosition = lastSafePos = transform.position;
        lastRotation = transform.rotation;
    }

    void Setup()
    {
        focusRadius = 0.55f;
        reach = 2.6f;
        priority = 1.5f;

        var focusGo = new GameObject("Focus");
        focusGo.transform.SetParent(transform, false);
        focusGo.transform.localPosition = new Vector3(0f, 0.58f, 0f);
        focus = focusGo.transform;

        rig = ScooterVisuals.Build(transform, GameLayers.World, parkedLean: true, variant: variant);
        glowing = rig.meshes;

        parkedCollider = gameObject.AddComponent<BoxCollider>();
        parkedCollider.center = new Vector3(0f, 0.54f, 0f);
        parkedCollider.size = new Vector3(0.46f, 1.08f, 1.12f);

        controller = gameObject.AddComponent<CharacterController>();
        controller.radius = 0.28f;
        controller.height = 1.15f;
        controller.center = new Vector3(0f, 0.58f, 0f);
        controller.stepOffset = 0.35f;
        controller.slopeLimit = 45f;
        controller.skinWidth = 0.03f;
        controller.enabled = false;

        lastSafePos = transform.position;
        visualRoll = ScooterVisuals.ParkedLeanDeg;
        lastPosition = transform.position;
        lastRotation = transform.rotation;
    }

    public override bool ClickToo => true;

    public override string Prompt(PlayerInteractor player)
    {
        if (riding || keeper >= 0) return null;
        if (player && player.Both) return "Put item down first";
        return "Ride Scooter";
    }

    public override bool Usable(PlayerInteractor player)
    {
        return !riding && keeper < 0 && !(player && player.Both);
    }

    public override void Interact(PlayerInteractor player)
    {
        if (riding || keeper >= 0) return;
        if (player && player.Both)
        {
            GameAudio.Play(Sfx.No, Focus);
            GameUI.Say("Put item down before riding the scooter");
            return;
        }
        if (Coop.IsGuest) CoopCast.Ask(this); else Mount(player);       // the host says who was first
    }

    void Mount(PlayerInteractor interactor)
    {
        riderInteractor = interactor ? interactor : FindAnyObjectByType<PlayerInteractor>();
        riderMotor = riderInteractor ? riderInteractor.GetComponent<WaiterMotor>() : FindAnyObjectByType<WaiterMotor>();
        if (!riderMotor) return;

        riderInput = riderMotor.GetComponent<WaiterInput>();
        riderRb = riderMotor.GetComponent<Rigidbody>();

        // Disable player walking & physics body cleanly so it never fights the scooter
        riderMotor.enabled = false;
        if (riderInteractor) riderInteractor.enabled = false;
        if (riderRb)
        {
            riderRb.linearVelocity = Vector3.zero;
            riderRb.angularVelocity = Vector3.zero;
            riderRb.isKinematic = true;
        }

        riderColliders = riderMotor.GetComponents<Collider>();
        riderColliderWasEnabled = new bool[riderColliders.Length];
        for (int i = 0; i < riderColliders.Length; i++)
        {
            riderColliderWasEnabled[i] = riderColliders[i].enabled;
            riderColliders[i].enabled = false;
        }

        // Switch scooter from static parked collider to active CharacterController
        parkedCollider.enabled = false;
        gameObject.layer = GameLayers.Player;
        controller.enabled = true;

        riding = true;
        CoopCast.Take(this);
        speed = throttle = steerInput = 0f;
        boost = false;
        verticalVelocity = 0f;
        lastSafePos = lastPosition = transform.position;
        lastRotation = transform.rotation;
        shownHeading = transform.eulerAngles.y;

        // Position player standing on the deck, looking forward over the handlebars
        riderMotor.Ride = this;
        riderMotor.transform.position = DeckStand;
        if (riderRb) riderRb.position = DeckStand;
        riderMotor.SetView(shownHeading, Mathf.Clamp(riderMotor.Pitch, -30f, 30f));

        GameAudio.Play(Sfx.Snap, transform.position);
        SetHudVisible(true);
    }

    void Dismount()
    {
        if (!riding) return;
        riding = false;
        speed = 0f;
        verticalVelocity = 0f;
        steerAngle = 0f;
        PlaceVisual(transform.position, transform.rotation);

        // Find a safe grounded dismount spot beside the scooter
        Vector3 dismountPos = FindSafeDismountPosition();

        CoopCast.Drop(this);
        keeper = -1;

        controller.enabled = false;
        gameObject.layer = GameLayers.World;
        parkedCollider.enabled = true;

        if (riderColliders != null)
        {
            for (int i = 0; i < riderColliders.Length; i++)
                if (riderColliders[i]) riderColliders[i].enabled = riderColliderWasEnabled[i];
        }

        if (riderRb) riderRb.isKinematic = false;
        if (riderMotor)
        {
            riderMotor.Ride = null;
            riderMotor.Teleport(dismountPos);
            riderMotor.enabled = true;
        }
        if (riderInteractor) riderInteractor.enabled = true;

        GameAudio.Play(Sfx.Click, transform.position);
        SetHudVisible(false);
    }

    Vector3 FindSafeDismountPosition()
    {
        Vector3[] candidates =
        {
            transform.position - transform.right * 0.78f,
            transform.position + transform.right * 0.78f,
            transform.position - transform.forward * 0.88f,
            transform.position + transform.forward * 0.88f,
        };

        foreach (var cand in candidates)
        {
            Vector3 p = cand;
            if (Physics.Raycast(cand + Vector3.up * 1.6f, Vector3.down, out var hit, 4.0f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                p.y = hit.point.y + 0.02f;
            else
                p.y = transform.position.y + 0.02f;

            Vector3 p0 = p + Vector3.up * 0.35f;
            Vector3 p1 = p + Vector3.up * 1.55f;
            if (!Physics.CheckCapsule(p0, p1, 0.24f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
                return p;
        }
        return transform.position + Vector3.up * 0.18f;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        if (Distant)
        {
            steerAngle = Mathf.Lerp(steerAngle, toldSteer, 1f - Mathf.Exp(-14f * dt));
            if (rig.steeringPivot) rig.steeringPivot.localRotation = Quaternion.Euler(0f, steerAngle, 0f);
            wheelSpinDeg = (wheelSpinDeg + speed * dt / ScooterVisuals.WheelRadius * Mathf.Rad2Deg) % 360f;
            var spin = Quaternion.Euler(wheelSpinDeg, 0f, 0f);
            if (rig.frontWheel) rig.frontWheel.localRotation = spin;
            if (rig.rearWheel) rig.rearWheel.localRotation = spin;
            if (rig.kickstandPivot) rig.kickstandPivot.localRotation = Quaternion.Slerp(rig.kickstandPivot.localRotation, Quaternion.Euler(0f, 0f, -80f), 1f - Mathf.Exp(-12f * dt));
            return;
        }

        if (!riding)
        {
            // Smoothly return visual lean & kickstand to parked stance
            visualRoll = Mathf.Lerp(visualRoll, ScooterVisuals.ParkedLeanDeg, 1f - Mathf.Exp(-10f * dt));
            PlaceVisual(transform.position, transform.rotation);
            if (rig.steeringPivot) rig.steeringPivot.localRotation = Quaternion.Slerp(rig.steeringPivot.localRotation, Quaternion.identity, 1f - Mathf.Exp(-10f * dt));
            if (rig.kickstandPivot) rig.kickstandPivot.localRotation = Quaternion.Slerp(rig.kickstandPivot.localRotation, Quaternion.identity, 1f - Mathf.Exp(-10f * dt));
            return;
        }

        if (!riderMotor) { Dismount(); return; }

        bool canControl = PlayControl.Walking;

        // E or Space gets off. The key is used up, or the tray would be put down with it.
        if (canControl && riderInput && (riderInput.TrayPressed || riderInput.JumpPressed))
        {
            riderInput.TrayPressed = riderInput.JumpPressed = false;
            Dismount();
            return;
        }

        Vector2 move = canControl && riderInput ? riderInput.Move : Vector2.zero;
        throttle = move.y;
        steerInput = move.x;
        boost = canControl && riderInput && riderInput.Sprint;

        // Drawn between the last two physics steps, exactly as the rider's body is
        float between = Mathf.Clamp01((Time.time - Time.fixedTime) / Time.fixedDeltaTime);
        Quaternion rotation = Quaternion.Slerp(lastRotation, transform.rotation, between);
        float turned = Mathf.DeltaAngle(shownHeading, rotation.eulerAngles.y);
        shownHeading = rotation.eulerAngles.y;

        // The view turns with the scooter, and the mouse looks around from there
        bool looking = canControl && riderInput && !riderInput.Balance;
        float side = Mathf.DeltaAngle(shownHeading, riderMotor.Yaw + turned + (looking ? riderInput.Look.x : 0f));
        riderMotor.SetView(shownHeading + Mathf.Clamp(side, -lookAround, lookAround),
            Mathf.Clamp(riderMotor.Pitch - (looking ? riderInput.Look.y : 0f), -75f, 75f));

        // Animate steering handlebars, spinning wheels, banking lean, and tucked kickstand
        steerAngle = Mathf.Lerp(steerAngle, steerInput * maxSteerAngle, 1f - Mathf.Exp(-14f * dt));
        if (rig.steeringPivot) rig.steeringPivot.localRotation = Quaternion.Euler(0f, steerAngle, 0f);

        Quaternion wheelRot = Quaternion.Euler(wheelSpinDeg, 0f, 0f);
        if (rig.frontWheel) rig.frontWheel.localRotation = wheelRot;
        if (rig.rearWheel)  rig.rearWheel.localRotation  = wheelRot;

        float targetRoll = -steerInput * Mathf.Clamp01(Mathf.Abs(speed) / topSpeed) * 9.5f;
        visualRoll = Mathf.Lerp(visualRoll, targetRoll, 1f - Mathf.Exp(-10f * dt));
        PlaceVisual(Vector3.Lerp(lastPosition, transform.position, between), rotation);

        if (rig.kickstandPivot)
            rig.kickstandPivot.localRotation = Quaternion.Slerp(rig.kickstandPivot.localRotation, Quaternion.Euler(0f, 0f, -80f), 1f - Mathf.Exp(-12f * dt));

        // Riding HUD, out of the way while a menu is open
        SetHudVisible(canControl);
        int kmh = Mathf.RoundToInt(Mathf.Abs(speed) * 3.6f);
        if (kmh != shownKmh)
        {
            shownKmh = kmh;
            hud?.Write($"WASD Ride  •  Shift Boost  •  E / Space Dismount    |    {kmh} km/h");
        }
    }

    void FixedUpdate()
    {
        if (!riding || !riderMotor) return;
        float dt = Time.fixedDeltaTime;
        lastPosition = transform.position;
        lastRotation = transform.rotation;

        // Speed integration (smooth acceleration, active braking, natural coasting)
        if (throttle > 0.05f)
            speed = Mathf.MoveTowards(speed, throttle * (boost ? boostSpeed : topSpeed), (speed < 0f ? braking : acceleration) * dt);
        else if (throttle < -0.05f)
            speed = Mathf.MoveTowards(speed, throttle * reverseSpeed, (speed > 0f ? braking : acceleration * 0.7f) * dt);
        else
            speed = Mathf.MoveTowards(speed, 0f, coastDrag * dt);

        // Steering (smooth turn rate; still lets you pivot gently at low speed)
        float steerFactor = Mathf.Clamp01(Mathf.Abs(speed) / 1.4f + 0.35f);
        transform.Rotate(0f, steerInput * turnRate * steerFactor * (speed >= -0.05f ? 1f : -1f) * dt, 0f, Space.World);

        if (controller.isGrounded)
        {
            verticalVelocity = -2.2f;
            lastSafePos = transform.position;
        }
        else verticalVelocity += -18f * dt;

        Vector3 wanted = transform.forward * speed;
        controller.Move(new Vector3(wanted.x, verticalVelocity, wanted.z) * dt);

        // Safety net against falling below the island
        if (transform.position.y < -5f)
        {
            controller.enabled = false;
            transform.position = lastPosition = lastSafePos + Vector3.up * 0.25f;
            controller.enabled = true;
            speed = 0f;
            verticalVelocity = 0f;
        }

        // The sea: no further out, but back up the beach is always possible
        if (transform.position.y < shallowest && transform.position.y < lastPosition.y)
        {
            controller.enabled = false;
            transform.position = lastPosition;
            controller.enabled = true;
            verticalVelocity = 0f;
        }

        // What was really covered: a wall takes the speed away, and the rider and the tray feel it
        Vector3 moved = transform.position - lastPosition;
        float along = Vector3.Dot(moved, transform.forward) / dt;
        if (Mathf.Abs(speed) > 0.5f && Mathf.Abs(along) < Mathf.Abs(speed) * 0.25f)
        {
            if (Mathf.Abs(speed) > 1.5f) riderMotor.Bump(wanted);
            speed *= 0.45f;
        }
        wheelSpinDeg = (wheelSpinDeg + along * dt / ScooterVisuals.WheelRadius * Mathf.Rad2Deg) % 360f;

        riderMotor.Carry(DeckStand, new Vector3(moved.x, 0f, moved.z) / dt, dt);
    }

    /// Which way it is drawn to face right now.
    public float Heading => shownHeading;
    /// One foot in front of the other in the middle of the deck, and they lean with the scooter: the left one ahead, the right one behind and turned out.
    public Pose Foot(float side) => new Pose(rig.visualRoot.TransformPoint(0, ScooterVisuals.DeckTop, side > 0 ? -.25f : .015f), rig.visualRoot.rotation * Quaternion.Euler(0, side > 0 ? 32 : -10, 0));
    public float Crouch => .05f;
    /// Where a hand holds on: 1 is the right one, -1 the left.
    public Transform Handle(float side) => side > 0 ? rig.rightGrip : rig.leftGrip;

    Vector3 DeckStand => transform.position + Vector3.up * 0.13f - transform.forward * 0.18f;

    void PlaceVisual(Vector3 position, Quaternion rotation)
    {
        if (rig.visualRoot) rig.visualRoot.SetPositionAndRotation(position, rotation * Quaternion.Euler(0f, 0f, visualRoll));
    }

    void OnDestroy()
    {
        if (riding) Dismount();
        hud?.Destroy();
    }

    void SetHudVisible(bool visible)
    {
        if (visible && hud == null) { hud = new RideHud("ScooterRideHud"); shownKmh = -1; }
        hud?.Show(visible);
    }
}
