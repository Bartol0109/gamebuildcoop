using System.Collections.Generic;
using UnityEngine;

/// Food and drink that can be picked up, balanced and dropped. The pivot is the base of the item.
[RequireComponent(typeof(Rigidbody))]
public class Carryable : MonoBehaviour
{
    public static readonly List<Carryable> All = new List<Carryable>();

    public string displayName = "Burger";
    public float radius = .16f;
    public float height = .26f;
    [Tooltip("Half as wide as the part a hand goes round, when that is slimmer than the whole thing. 0 = the same.")]
    public float girth;
    public float Girth => girth > 0 ? girth : radius;
    [Tooltip("Child holding the mesh; it squashes while the collider stays rigid.")]
    public Transform visual;
    [Tooltip("For things with a handle: the middle of it, with forward pointing at the rest of the thing. Empty = held around the middle.")]
    public Transform handle;
    [Tooltip("Stands on a plate: carried on the palm, and a second one fits on the forearm.")]
    public bool plate;
    [Tooltip("A board with things on it: carried flat on the palm like a plate, but steady.")]
    public bool onPalm;
    [Tooltip("Degrees the handle is turned towards the hand that carries it.")]
    public float handleTurn = 32;
    [Tooltip("Needs both hands, one on each side.")]
    public bool bulky;
    [Tooltip("Where it is carried, from the eyes: to the side, up, ahead. It stays there wherever the player looks. Zero = in front of the face, like food.")]
    public Vector3 carry;
    [Tooltip("What it falls apart into when it hits the floor. Empty = it survives.")]
    public Debris broken;
    [Tooltip("Seconds until a new one appears where this one started. 0 = it is gone for good.")]
    public float returnDelay = 5f;
    [Tooltip("May be thrown into the trash.")]
    public bool disposable;

    /// Something really hit the floor; once per fall, however often it bounces.
    public static event System.Action<Carryable, Vector3> FellOnFloor;

    public Rigidbody Body { get; private set; }
    bool held;
    /// In somebody's hand, or looked after by a friend in a co-op game.
    public bool IsHeld => held || Owner >= 0;
    public bool IsOnTray { get; private set; }
    public bool IsBroken { get; private set; }
    /// Moved by something else, such as a station or the guest who is eating it.
    public bool IsPinned { get; private set; }
    /// Lying or standing somewhere, whole and in nobody's hand.
    public bool IsFree => !IsHeld && !IsBroken && !IsPinned;
    /// Waiting on the pass: a tray carried over it leaves it alone.
    public bool OnPass { get; set; }
    public int TimesDropped { get; private set; }
    /// For things that fall apart into what they were made of; used instead of 'broken'.
    public System.Func<Debris> Shatter { get; set; }

    // ---- playing together
    /// At the host: the friend who carries it or has it on the tray, or -1.
    public int Owner { get; set; } = -1;
    /// In the game of a friend: it is at the host's and only shown here, until somebody here takes it.
    public bool Distant { get; private set; }
    /// Taken by the player here, who doesn't wait for the host to agree.
    public static event System.Action<Carryable> Claimed;
    /// In the game of a friend the host decides what breaks.
    public System.Action<Vector3, float> Breaks { get; set; }
    /// What a friend is told about it, because the parts that know it are only at the host.
    public int ToldTable { get; set; }
    public int ToldCup { get; set; } = -1;
    public float ToldGrip { get; set; }
    public bool ToldFried { get; set; }
    /// In the game of a friend: one of the things that are the same for everybody.
    public bool Shared { get; set; }
    /// The shopping basket: what is in it.
    public class Shopping { public int packs, kinds; public string lines, full; public float total; }
    public Shopping ToldBasket { get; set; }
    public void SetFree(bool free) { if (Distant) IsPinned = !free; }

    /// -1 if it isn't a cup, otherwise its CupSize, and how far from its middle the palm goes.
    public int CupKind => TryGetComponent(out Cup c) ? (int)c.size : ToldCup;
    public float CupGrip => TryGetComponent(out Cup c) ? (c.radius.x + c.radius.y) / 2 + .005f : ToldGrip;

    public void BeDistant(bool free)
    {
        Distant = true;
        held = false;
        IsPinned = !free;
        if (!Body) return;
        SetOnTray(false);
        foreach (var c in colliders) c.isTrigger = false;
        if (!Body.isKinematic) Body.linearVelocity = Body.angularVelocity = Vector3.zero;
        Body.interpolation = RigidbodyInterpolation.None;
        Body.isKinematic = true;
    }

    public void BeMine()
    {
        Distant = IsPinned = fallen = false;
        Body.isKinematic = false;
        Body.useGravity = true;
        Body.interpolation = RigidbodyInterpolation.Interpolate;
        Body.position = transform.position;
        Body.rotation = transform.rotation;
        Body.WakeUp();
    }

    /// It hit something in the game of the friend who had it.
    public void Smash(Vector3 point, Vector3 velocity, float speed)
    {
        Body.linearVelocity = velocity;
        if (point.y < .4f && disposable) { fallen = true; FellOnFloor?.Invoke(this, point); }
        if (broken || Shatter != null) Break(point, speed);
    }

    Collider[] colliders;
    Vector3 home;
    Quaternion homeRotation;
    float squash, squashVelocity, brokenTime, pop = 1, highlight;
    bool hovered, fallen;

    void Awake()
    {
        Body = GetComponent<Rigidbody>();
        Body.centerOfMass = Vector3.up * height * .42f;
        Body.maxDepenetrationVelocity = .35f;   // touching items nudge apart, never pop
        Body.sleepThreshold = 0.001f;
        colliders = GetComponentsInChildren<Collider>();
        home = transform.position;
        homeRotation = transform.rotation;
        if (Distant) Body.isKinematic = true;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public void SetHovered(bool value) => hovered = value;

    public void SetOnTray(bool value)
    {
        if (IsOnTray == value) return;
        IsOnTray = value;
        SetLayer(value ? GameLayers.OnTray : GameLayers.Carryable);
        Body.sleepThreshold = value ? 0 : 0.001f;
        Body.WakeUp();
    }

    public void SetHeld(bool value)
    {
        if (value && Distant) { BeMine(); Claimed?.Invoke(this); }
        held = value;
        fallen = false;
        Body.useGravity = !value;
        foreach (var c in colliders) c.isTrigger = value;
        if (value) { SetOnTray(false); Body.WakeUp(); }
    }

    /// Takes it out of the physics, so it can be moved by hand; or gives it back, at rest.
    public void Pin(bool value)
    {
        if (value) SetOnTray(false);
        if (held) SetHeld(false);
        IsPinned = value;
        fallen = false;
        foreach (var c in colliders) c.enabled = !value;
        if (value && !Body.isKinematic) Body.linearVelocity = Body.angularVelocity = Vector3.zero;
        Body.interpolation = value ? RigidbodyInterpolation.None : RigidbodyInterpolation.Interpolate;
        Body.isKinematic = value;
        if (value) return;
        Body.position = transform.position;
        Body.rotation = transform.rotation;
        Body.linearVelocity = Body.angularVelocity = Vector3.zero;
        Body.WakeUp();
    }

    public void Squash(float amount) => squashVelocity -= amount;

    void SetLayer(int layer)
    {
        gameObject.layer = layer;
        foreach (var c in colliders) c.gameObject.layer = layer;
    }

    void OnCollisionEnter(Collision collision)
    {
        float speed = collision.relativeVelocity.magnitude;
        if (speed > .6f) Squash(Mathf.Min(speed * 1.1f, 5));
        if (collision.gameObject.layer != GameLayers.World || !IsFree) return;
        // the floor is anything well below table height; a table only breaks food that is thrown at it
        bool floor = collision.GetContact(0).point.y < .4f;
        if (floor && !fallen && speed > 1.2f && disposable && !Shared) { fallen = true; FellOnFloor?.Invoke(this, collision.GetContact(0).point); }
        if (!broken && Shatter == null && Breaks == null) return;
        if (speed > (floor ? 1.3f : 3.2f)) Break(collision.GetContact(0).point, speed);
    }

    void Break(Vector3 point, float speed)
    {
        if (Breaks != null) { Breaks(point, speed); return; }
        Coop.Broken(this, Body.linearVelocity, speed);
        TimesDropped++;
        if (point.y < .05f) Puffs.Play(point, 9);
        if (plate || TryGetComponent(out Cup cup) && cup.Glass) GameAudio.Play(Sfx.Break, point);
        (Shatter != null ? Shatter() : Instantiate(broken, transform.position, transform.rotation)).Launch(Body.linearVelocity, speed);
        if (returnDelay <= 0) { SetPresent(false); Destroy(gameObject); return; }
        SetOnTray(false);
        SetPresent(false);
        brokenTime = 0;
    }

    void SetPresent(bool value)
    {
        IsBroken = !value;
        visual.gameObject.SetActive(value);
        foreach (var c in colliders) c.enabled = value;
        if (!value) Body.linearVelocity = Body.angularVelocity = Vector3.zero;
        Body.isKinematic = !value;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, .033f);
        squashVelocity += (-squash * 420 - squashVelocity * 15) * dt;
        squash = Mathf.Clamp(squash + squashVelocity * dt, -.35f, .3f);
        highlight = Mathf.MoveTowards(highlight, hovered ? 1 : 0, dt * 8);

        if (IsBroken)
        {
            brokenTime += dt;
            if (returnDelay > 0 && brokenTime > returnDelay) GoHome();
            return;
        }
        pop = Mathf.MoveTowards(pop, 1, dt * 5);
        if (transform.position.y < -5 && !Shared) GoHome();

        float ease = Mathf.SmoothStep(0, 1, pop) * (1 + highlight * .07f);
        float y = 1 + squash, side = 1 / Mathf.Sqrt(y);
        visual.localScale = new Vector3(side, y, side) * Mathf.Max(ease, .001f);
    }

    void GoHome()
    {
        if (returnDelay <= 0) { Destroy(gameObject); return; }
        if (Physics.CheckSphere(home + Vector3.up * height * .5f, radius * .8f, GameLayers.ItemMask)) return; // wait until it is free
        pop = 0.01f;
        SetPresent(true);
        Body.position = transform.position = home + Vector3.up * .03f;
        Body.rotation = transform.rotation = homeRotation;
        Body.linearVelocity = Body.angularVelocity = Vector3.zero;
    }
}
