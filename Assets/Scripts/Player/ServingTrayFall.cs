using UnityEngine;

/// The tray out of the hand: running into something, or being hit, tears it loose. It falls as an ordinary thing,
/// with whatever stood on it, and lies there until somebody picks it up.
public partial class ServingTray
{
    [Header("Dropping it")]
    [Tooltip("Speed the waiter loses in a collision (m/s) that tears the tray out of the hand. Walking never gets there, running does.")]
    public float dropSpeed = 3f;
    [Tooltip("Speed at which something flying into the tray knocks it out of the hand.")]
    public float hitSpeed = 4.5f;

    /// Nobody holds it: it lies somewhere, or is on its way down.
    public bool Loose => Current is State.Resting or State.Falling;

    const float Underside = -.0115f;

    MeshCollider disc;
    Vector3 discPlace, discSize;
    float fallTime, still, clang;
    Vector3 rush;      // how fast the waiter was going until just now
    static AudioClip ring;

    /// The disc is thick in the hand, so that nothing sinks through it; lying down it is as thin as it looks.
    void Thin(bool value)
    {
        if (!disc)
        {
            foreach (var c in GetComponentsInChildren<MeshCollider>()) if (c != bumper) { disc = c; break; }
            if (!disc) return;
            (discPlace, discSize) = (disc.transform.localPosition, disc.transform.localScale);
        }
        float thin = (surfaceHeight - Underside) / 2, thick = surfaceHeight - discPlace.y;
        disc.transform.localPosition = value ? Vector3.up * (surfaceHeight + Underside) / 2 : discPlace;
        disc.transform.localScale = value ? new Vector3(discSize.x, discSize.y * thin / thick, discSize.z) : discSize;
    }

    void Rush(float dt)
    {
        Vector3 v = new Vector3(motor.Velocity.x, 0, motor.Velocity.z);
        rush = Vector3.ClampMagnitude(rush, Mathf.Max(0, rush.magnitude - 9 * dt));
        if (v.magnitude > rush.magnitude) rush = v;
    }

    /// He ran straight into it. Swinging the tray round into a post or braking hard only spills.
    bool TearsLoose(Vector3 lost) => IsCarried && !IsSwapping && lost.magnitude > .8f && Vector3.Dot(rush, lost.normalized) > dropSpeed;

    /// Out of the hand, on with the speed it had.
    public void Fall(Vector3 lost)
    {
        if (!IsCarried) return;
        rush = Vector3.zero;
        lost = Vector3.ClampMagnitude(new Vector3(lost.x, 0, lost.z), 5);
        Vector3 way = lost.normalized;
        Current = State.Falling;
        fallTime = still = 0;
        swapTime = 9;
        slack = spill = motor.Resistance = Vector3.zero;
        balance = Vector2.zero;
        Thin(true);
        body.isKinematic = false;
        body.useGravity = true;
        body.mass = 1.1f;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        body.maxAngularVelocity = 9;
        body.angularDamping = .6f;
        // it hit something, so it comes back a little; the food had no reason to stop
        body.linearVelocity = -way * Random.Range(.3f, .7f) + Vector3.up * Random.Range(.6f, 1.1f);
        body.angularVelocity = Vector3.Cross(Vector3.up, way) * Random.Range(2.2f, 3.6f) + Vector3.up * Random.Range(-2f, 2f);
        foreach (var item in items)
        {
            if (!item || !item.IsFree) continue;
            item.SetOnTray(false);
            item.Body.linearVelocity = lost * Random.Range(.3f, .6f) + Vector3.up * Random.Range(.8f, 1.5f);
            item.Body.angularVelocity = Vector3.Cross(Vector3.up, lost) * Random.Range(.6f, 1.5f);
        }
        items.Clear();
        Clang(3);
    }

    void Tumble(float dt)
    {
        fallTime += dt;
        lastPosition = body.position;
        lastVelocity = Vector3.zero;
        // like a coin: however it tumbles, it ends up the right way round
        Vector3 up = body.rotation * Vector3.up;
        Vector3 axis = Vector3.Cross(up, Vector3.up);
        if (axis.sqrMagnitude < .001f && up.y < 0) axis = body.rotation * Vector3.right;
        body.AddTorque(axis * (up.y < .3f ? 30 : 12), ForceMode.Acceleration);

        Vector3 p = body.position;
        float away = SeaSurface.Away(new Vector2(p.x, p.z), out _);
        if (p.y < -5 || away > 0 && p.y < SeaSurface.Height(new Vector2(p.x, p.z), away) + (away > 3 ? .25f : -.1f)) { Rescue(); return; }

        still = body.linearVelocity.magnitude < .06f && body.angularVelocity.magnitude < .25f ? still + dt : 0;
        if (still < .25f && fallTime < 8) return;
        Settle();
    }

    void Settle()
    {
        Vector3 forward = Vector3.ProjectOnPlane(body.rotation * Vector3.forward, Vector3.up);
        Hold();
        restPosition = lastPosition = body.position;
        restRotation = body.rotation;
        restYaw = forward.sqrMagnitude > .01f ? Quaternion.LookRotation(forward).eulerAngles.y : yaw;
        lastHeading = restYaw;
        Current = State.Resting;
    }

    /// It sank: another one waits on the bar.
    void Rescue()
    {
        TrayMat.SendBack(this);
        if (Current == State.Falling) Snap();
    }

    /// Moved by hand again, not by the physics.
    void Hold()
    {
        if (body.isKinematic) return;
        body.linearVelocity = body.angularVelocity = Vector3.zero;
        body.collisionDetectionMode = CollisionDetectionMode.Discrete;
        body.isKinematic = true;
    }

    void OnCollisionEnter(Collision collision)
    {
        float speed = collision.relativeVelocity.magnitude;
        if (Current == State.Falling)
        {
            if (collision.gameObject.layer == GameLayers.World) Clang(speed);
            return;
        }
        // something thrown at the waiter; the food on the tray and his own throws don't count
        var other = collision.rigidbody;
        if (!IsCarried || speed < hitSpeed || !other || other.isKinematic || other.TryGetComponent<Carryable>(out _)) return;
        Vector3 to = motor.transform.position - other.position, way = -collision.relativeVelocity;
        if (Vector3.Dot(way, body.position - other.position) < 0) way = -way;
        to.y = 0;
        if (Vector3.Dot(way, to) > 0) Fall(way * .5f);
    }

    /// A tin plate on a hard floor.
    void Clang(float speed)
    {
        if (speed < .5f || Time.time < clang) return;
        clang = Time.time + .07f;
        if (!ring)
        {
            const int rate = 44100;
            var d = new float[(int)(rate * .75f)];
            float[] tone = { 611, 1187, 1693, 2549, 3371, 4703 }, loud = { .3f, .32f, .24f, .18f, .12f, .08f }, fade = { 7, 8, 10, 13, 17, 24 };
            var noise = new System.Random(5);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)rate, v = ((float)noise.NextDouble() - .5f) * .7f * Mathf.Exp(-t * 130);
                for (int k = 0; k < tone.Length; k++) v += Mathf.Sin(2 * Mathf.PI * tone[k] * t) * loud[k] * Mathf.Exp(-t * fade[k]);
                d[i] = v * .6f * Mathf.Clamp01((d.Length - i) / 2000f);
            }
            ring = AudioClip.Create("Tray", d.Length, 1, rate, false);
            ring.SetData(d, 0);
        }
        if (!voice)
        {
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1;
            voice.minDistance = 2;
            voice.maxDistance = 25;
        }
        voice.pitch = Random.Range(.93f, 1.08f);
        voice.PlayOneShot(ring, Mathf.Clamp01(speed / 4) * .55f * GameSettings.Effects);
    }

    AudioSource voice;
}
