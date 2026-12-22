using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Drives along the ring road, keeps to its lane, and stops for everybody who stands in the way.
public class DeliveryVan : MonoBehaviour
{
    [Tooltip("The middle of the ring road, in the direction of travel.")]
    public Vector3[] road = new Vector3[0];
    [Tooltip("Metres from the middle of the road to the right.")]
    public float lane = 1;
    [Tooltip("Stops where its lane passes closest to this.")]
    public Transform stop;
    public float speed = 7.5f, pull = 2.6f, brake = 3.6f;
    public Transform model;
    public Transform[] wheels = new Transform[0];
    public float wheelRadius = .35f;
    public Transform doorRight, doorLeft;
    [Tooltip("The loading space behind the doors.")]
    public Transform load;
    public AudioClip engine;
    public GameObject[] standing = new GameObject[0];

    public float Speed { get; private set; }
    public bool Blocked { get; private set; }

    readonly List<Vector3> path = new List<Vector3>();
    readonly List<float> along = new List<float>();
    float length, at, stopAt, honk, tilt, tiltSpeed, lastSpeed;
    GuestRoom room;
    WaiterMotor player;
    AudioSource sound;
    Rigidbody body;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        int n = road.Length;
        for (int i = 0; i < n; i++)      // a soft line through all the points
        {
            Vector3 a = road[(i + n - 1) % n], b = road[i], c = road[(i + 1) % n], d = road[(i + 2) % n];
            for (int k = 0; k < 8; k++)
            {
                float t = k / 8f;
                path.Add(.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * (t * t) + (3 * b - a - 3 * c + d) * (t * t * t)));
            }
        }
        for (int i = 0; i < path.Count; i++) { along.Add(length); length += (path[(i + 1) % path.Count] - path[i]).magnitude; }
        float best = 1e9f;
        for (float s = 0; s < length; s += .1f)
        {
            float away = (Place(s, out _) - stop.position).sqrMagnitude;
            if (away < best) { best = away; stopAt = s; }
        }
        sound = GameAudio.Loop(gameObject, engine);
        room = FindAnyObjectByType<GuestRoom>();
        player = FindAnyObjectByType<WaiterMotor>();
        Show(false);
    }

    public bool Here => model.gameObject.activeSelf;
    /// The doors, 0 - 1.
    public float Open { get; private set; }

    /// In the game of a friend; where it stands is told as well.
    public void Told(bool here, float fast, float doors)
    {
        if (Here != here) Show(here);
        Speed = fast;
        if (Mathf.Abs(doors - Open) > .001f) Swing(doors);
    }

    void Show(bool on)
    {
        model.gameObject.SetActive(on);
        if (!on) sound.volume = 0;
    }

    Vector3 Middle(float s)
    {
        s = Mathf.Repeat(s, length);
        int i = along.BinarySearch(s);
        if (i < 0) i = ~i - 1;
        float next = i + 1 < along.Count ? along[i + 1] : length;
        return Vector3.Lerp(path[i], path[(i + 1) % path.Count], (s - along[i]) / Mathf.Max(.001f, next - along[i]));
    }

    Vector3 Place(float s, out Vector3 forward)
    {
        forward = (Middle(s + 1.4f) - Middle(s - 1.4f)).normalized;
        return Middle(s) + Vector3.Cross(Vector3.up, forward) * lane;
    }

    void Put()
    {
        Vector3 p = Place(at, out var f);
        transform.SetPositionAndRotation(p, Quaternion.LookRotation(f));
        body.position = p;
        body.rotation = transform.rotation;
    }

    bool Seen(float s) => room.Sees(Place(s, out _)) || room.PlayerDistance(Place(s, out _)) < 22;

    /// Comes from where nobody is looking and stands at the entrance when this ends.
    public IEnumerator Arrive()
    {
        float from = 45;
        while (from < length * .7f && Seen(stopAt - from)) from += 5;
        at = stopAt - from;
        Speed = lastSpeed = speed;
        Put();
        Show(true);
        yield return Drive(stopAt);
    }

    public IEnumerator Leave()
    {
        float to = stopAt + 40;
        yield return Drive(stopAt + length - 8, () => at > to && !Seen(at));
        Show(false);
    }

    IEnumerator Drive(float goal, System.Func<bool> gone = null)
    {
        while (goal - at > .03f && (gone == null || !gone()))
        {
            float dt = Time.deltaTime, left = goal - at;
            Blocked = InTheWay(out float gap);
            float most = Mathf.Min(speed, Mathf.Sqrt(2 * brake * .7f * left));
            if (Blocked) most = Mathf.Min(most, Mathf.Sqrt(2 * brake * Mathf.Max(0, gap - 1.1f)));
            Speed = Mathf.MoveTowards(Speed, most, (most < Speed ? brake * (Blocked ? 2.4f : 1.3f) : pull) * dt);
            if (Blocked && Speed < .1f) { if ((honk += dt) > 3.5f) { honk = 0; GameAudio.Play(Sfx.Horn, transform.position); } } else honk = 2.4f;
            at = Mathf.Min(goal, at + Mathf.Max(Blocked ? 0 : .02f, Speed) * dt);
            Put();
            yield return null;
        }
        Speed = 0;
        Blocked = false;
    }

    /// Anybody in front, closer than it takes to stop.
    bool InTheWay(out float gap)
    {
        float nearest = 99, look = 2.4f + 1.6f + Speed * Speed / (2 * brake);
        void Check(Vector3 p)
        {
            Vector3 q = transform.InverseTransformPoint(p);
            if (Mathf.Abs(q.x) < 1.45f && q.z > .5f && q.z < look + 1) nearest = Mathf.Min(nearest, q.z - 2.3f);
        }
        if (player) Check(player.transform.position);
        foreach (var other in RemotePlayer.All) Check(other.transform.position);
        foreach (var c in room.Customers) if (c.isActiveAndEnabled) Check(c.transform.position);
        gap = nearest;
        return nearest < 99;
    }

    public IEnumerator Doors(bool open)
    {
        GameAudio.Play(Sfx.Box, load.position);
        for (float t = 0; t < 1; t += Time.deltaTime / .55f)
        {
            Swing(Mathf.SmoothStep(0, 1, open ? t : 1 - t));
            yield return null;
        }
        Swing(open ? 1 : 0);
        if (!open) GameAudio.Play(Sfx.Place, load.position);
    }

    void Swing(float k)
    {
        Open = k;
        doorRight.localRotation = Quaternion.Euler(0, -118 * k, 0);
        doorLeft.localRotation = Quaternion.Euler(0, 118 * k, 0);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, .033f);
        if (dt == 0 || !model.gameObject.activeSelf) return;
        bool parked = Speed == 0;
        foreach (var o in standing) if (o.activeSelf != parked) o.SetActive(parked);      // nobody walks through it while it stands there
        foreach (var w in wheels) w.Rotate(Speed * dt / wheelRadius * Mathf.Rad2Deg, 0, 0, Space.Self);
        // it nods when it brakes and shakes a little while the engine runs
        float push = (Speed - lastSpeed) / dt;
        lastSpeed = Speed;
        tiltSpeed += ((-push * .55f - tilt) * 60 - tiltSpeed * 9) * dt;
        tilt = Mathf.Clamp(tilt + tiltSpeed * dt, -3, 3);
        model.localRotation = Quaternion.Euler(tilt, 0, Mathf.Sin(Time.time * 23) * .12f);
        model.localPosition = Vector3.up * (Mathf.Sin(Time.time * 31) * .003f);
        sound.volume = Mathf.MoveTowards(sound.volume, GameSettings.Effects * (parked ? .22f : .5f), dt * 2);
        sound.pitch = .8f + Speed * .075f;
    }
}