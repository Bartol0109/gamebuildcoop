using System;
using UnityEngine;

/// Moves the waiter. The capsule floats on a spring above the ground, so kerbs and
/// steps are smoothed out before they ever reach the tray.
[RequireComponent(typeof(Rigidbody), typeof(WaiterInput)), DefaultExecutionOrder(-50)]
public class WaiterMotor : MonoBehaviour
{
    [Header("Speed")]
    [Tooltip("Careful walk, switched on and off with its own key.")]
    public float slowSpeed = 1.2f;
    public float walkSpeed = 2.7f;
    public float sprintSpeed = 4.7f;
    [Tooltip("Reached gradually, so setting off never jerks the tray.")]
    public float acceleration = 8.5f;
    public float braking = 11f;
    public float slowAcceleration = 3.5f;
    public float slowBraking = 5f;
    [Tooltip("How fast the push builds up, m/s3.")]
    public float jerk = 45f;
    public float airControl = 4f;
    public float jumpSpeed = 3.6f;

    [Header("Ground spring")]
    public float groundStiffness = 320f;
    public float groundDamping = 32f;

    public float Yaw { get; private set; }
    public float Pitch { get; private set; }
    public bool Grounded { get; private set; }
    public bool Slow { get; private set; }
    /// Velocity the body will have for the next physics step.
    public Vector3 Velocity { get; private set; }
    /// Horizontal acceleration, smoothed, world space.
    public Vector3 Acceleration { get; private set; }
    /// Walk cycle in radians; one full turn is two steps.
    public float Phase { get; set; }
    /// 0 standing, 1 walking, about 1.5 sprinting.
    public float Stride { get; private set; }
    public float HorizontalSpeed => new Vector2(Velocity.x, Velocity.z).magnitude;
    public Vector3 PhysicsPosition => body.position;
    public Quaternion YawRotation => Quaternion.Euler(0, Yaw, 0);

    public event Action<float> Landed;
    public event Action Stepped;
    /// Ran into something. The argument is the velocity that was lost.
    public event Action<Vector3> Bumped;
    /// What the tray is pressed against: points away from it, and its length is how far the arm has given way.
    public Vector3 Resistance { get; set; }

    Rigidbody body;
    WaiterInput input;
    Vector3 spawn;
    float spawnYaw, jumpBuffer, jumpLock, lastFall, push;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        input = GetComponent<WaiterInput>();
        spawn = transform.position;
        Yaw = spawnYaw = transform.eulerAngles.y;
        transform.rotation = Quaternion.identity;   // the body never turns; Yaw does
        body.rotation = Quaternion.identity;
    }

    float movedAt = -9;

    /// Being moved somewhere else is not a collision, though the tray and the plates still have to catch up.
    public void Bump(Vector3 lost) { if (Time.time - movedAt > 1.5f) Bumped?.Invoke(lost); }

    public void SetView(float yaw, float pitch) { Yaw = yaw; Pitch = pitch; }

    public void Teleport(Vector3 position)
    {
        movedAt = Time.time;
        body.position = transform.position = position;
        body.linearVelocity = Velocity = Resistance = Vector3.zero;
    }

    /// What the waiter is riding; it moves him while this component is off. Null when he walks.
    public IRide Ride
    {
        get => ride;
        set
        {
            ride = value;
            if (ride == null || !Flying) return;
            Flying = false;         // climbed on in mid-air
            body.detectCollisions = true;
        }
    }
    IRide ride;

    /// One physics step on a vehicle. Camera, body and tray keep reading the same values as when walking.
    public void Carry(Vector3 position, Vector3 velocity, float dt)
    {
        Vector3 change = velocity - Velocity;
        change.y = 0;
        Acceleration = Vector3.Lerp(Acceleration, change / dt, 1 - Mathf.Exp(-22 * dt));
        Velocity = velocity;
        Stride = Mathf.MoveTowards(Stride, 0, dt * 8);
        Grounded = true;
        body.MovePosition(position);
    }

    /// Stands on something that somebody else steers, exactly where it is drawn.
    public void Sit(Vector3 position)
    {
        movedAt = Time.time;        // what is carried comes along, whatever the waves do
        transform.position = body.position = position;
        Velocity = Acceleration = Resistance = Vector3.zero;
        Stride = 0;
        Grounded = true;
    }

    /// Through the air and through walls, for testing. Set by DeveloperTools.
    public bool Flying { get; private set; }
    const float FlySpeed = 11, FastFlySpeed = 42, FlyCeiling = 150;

    public void Fly(bool on)
    {
        if (Flying == on) return;
        Flying = on;
        body.detectCollisions = !on;
        jumpBuffer = lastFall = 0;
        Slow = false;
        if (on) return;
        // straight down onto whatever is below, instead of a long fall that empties the tray
        Vector3 at = body.position;
        if (Physics.Raycast(at + Vector3.up * .8f, Vector3.down, out var hit, FlyCeiling + 10, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) at.y = hit.point.y + .02f;
        Teleport(at);
    }

    /// One physics step in the air: where he looks is forward.
    void Hover(float dt)
    {
        Vector3 wish = Quaternion.Euler(Pitch, Yaw, 0) * new Vector3(input.Move.x, 0, input.Move.y) + Vector3.up * input.Rise;
        wish = Vector3.ClampMagnitude(wish, 1) * (input.Sprint ? FastFlySpeed : FlySpeed);
        Vector3 v = Vector3.Lerp(Velocity, wish, 1 - Mathf.Exp(-9 * dt));
        if (body.position.y > FlyCeiling && v.y > 0 || body.position.y < -2 && v.y < 0) v.y = 0;
        movedAt = Time.time;        // the tray has nothing to feel up here
        Grounded = false;
        Acceleration = Resistance = Vector3.zero;
        body.linearVelocity = Velocity = v;
    }

    void Update()
    {
        if (!input.Balance)   // while balancing, the mouse tips the tray instead
        {
            Yaw += input.Look.x;
            Pitch = Mathf.Clamp(Pitch - input.Look.y, -80, 80);
        }
        if (input.JumpPressed) jumpBuffer = .12f;
        if (input.SlowPressed && !Flying) Slow = !Slow;
        if (input.Sprint && input.Move.y > .1f) Slow = false;    // running always wins

        float speed = HorizontalSpeed;
        float wanted = Grounded ? Mathf.Min(speed / walkSpeed, 1.5f) : 0;
        Stride = Mathf.Lerp(Stride, wanted, 1 - Mathf.Exp(-12 * Time.deltaTime));
        float strideLength = speed < walkSpeed ? Mathf.Lerp(.7f, 1.15f, speed / walkSpeed)
            : Mathf.Lerp(1.15f, 1.9f, Mathf.InverseLerp(walkSpeed, sprintSpeed, speed));
        float before = Phase;
        if (Grounded) Phase += speed / strideLength * 2 * Mathf.PI * Time.deltaTime;
        // a foot lands each time the cycle passes a quarter or three quarters
        if (Stride > .25f && Mathf.Floor((before - Mathf.PI / 2) / Mathf.PI) != Mathf.Floor((Phase - Mathf.PI / 2) / Mathf.PI))
            Stepped?.Invoke();
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        if (Flying) { Hover(dt); return; }
        Vector3 v = body.linearVelocity;
        Vector3 wasHorizontal = new Vector3(Velocity.x, 0, Velocity.z);
        jumpBuffer -= dt;
        jumpLock -= dt;

        float gap = 99;
        if (Physics.SphereCast(body.position + Vector3.up * .65f, .2f, Vector3.down, out var hit, .9f,
                GameLayers.WorldMask, QueryTriggerInteraction.Ignore) && hit.normal.y > .55f)
            gap = body.position.y - (body.position.y + .65f - hit.distance - .2f);

        bool was = Grounded;
        Grounded = jumpLock <= 0 && gap < (was ? .16f : .02f);
        if (Grounded)
        {
            if (!was) Landed?.Invoke(Mathf.Max(0, -lastFall));
            v.y += (-gap * groundStiffness - v.y * groundDamping) * dt;
            if (jumpBuffer > 0)
            {
                v.y = jumpSpeed;
                jumpBuffer = 0;
                jumpLock = .2f;
                Grounded = false;
            }
        }
        else v.y += Physics.gravity.y * dt;
        lastFall = v.y;

        // whatever the last step took away from the speed that was asked for went into an obstacle
        Vector3 lost = wasHorizontal - new Vector3(v.x, 0, v.z);
        if (lost.magnitude > .9f && Vector3.Dot(lost, wasHorizontal) > 0) Bump(lost);

        Vector3 wish = YawRotation * new Vector3(input.Move.x, 0, input.Move.y);
        wish *= input.Sprint && input.Move.y > .1f ? sprintSpeed : Slow ? slowSpeed : walkSpeed;
        Vector3 current = new Vector3(v.x, 0, v.z);
        float most = wish.sqrMagnitude > .01f ? (Slow ? slowAcceleration : acceleration) : Slow ? slowBraking : braking;
        // the push grows from nothing and fades again just before the wanted speed is reached
        float fade = Mathf.Sqrt(2 * jerk * (wish - current).magnitude) + .3f;
        push = Mathf.Min(Mathf.MoveTowards(push, most, jerk * dt), fade);
        Vector3 flat = Vector3.MoveTowards(current, wish, (Grounded ? push : airControl) * dt);

        // the arm gives a little, then the tray holds the waiter back, and pushes him off if he turns into a wall
        float give = Resistance.magnitude;
        if (give > .08f)
        {
            Vector3 away = Resistance / give;
            float into = -Vector3.Dot(flat, away);
            if (into > 0) flat += away * (into * Mathf.InverseLerp(.08f, .2f, give));
            flat += away * Mathf.Clamp((give - .22f) * 4, 0, 1.2f);
        }

        Velocity = new Vector3(flat.x, v.y, flat.z);
        body.linearVelocity = Velocity;
        Acceleration = Vector3.Lerp(Acceleration, (flat - wasHorizontal) / dt, 1 - Mathf.Exp(-22 * dt));

        if (body.position.y < -5) { Teleport(spawn); Yaw = spawnYaw; }
    }
}
