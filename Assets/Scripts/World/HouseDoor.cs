using System.Collections.Generic;
using UnityEngine;

/// The front door of a house, and the little room behind it. People come out of it and go home through it (Guest, GuestHouse.cs), one
/// at a time; it opens for whoever has the turn. For the player it stays shut: there is nothing else in there.
public class HouseDoor : MonoBehaviour
{
    const float Swing = 104, RoomDepth = 1.42f;

    static readonly List<HouseDoor> all = new List<HouseDoor>();
    public static IReadOnlyList<HouseDoor> All => all;

    /// Outside in front of the step, on the walkable floor.
    public Vector3 Spot { get; private set; }
    /// In the room, where one is out of the way of the door.
    public Vector3 Inside { get; private set; }
    /// There is a way to it from the street.
    public bool Reachable { get; private set; }
    /// 0 shut, 1 wide open.
    public float Openness { get; private set; }
    public bool Free => isActiveAndEnabled && Reachable && queue.Count == 0;
    public Transform House { get; private set; }
    /// On the cafe island, which has its own people (CoveLife).
    public bool OnCove { get; private set; }

    readonly List<Guest> queue = new List<Guest>();
    Transform hinge;
    Light lamp;
    float wall, speed;
    bool wide;

    /// Every house in the scene that has such a door gets one of these.
    public static void Install()
    {
        foreach (var f in FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude))
            if (f.name.StartsWith("House") && f.name.EndsWith("_Door") && f.sharedMesh && !f.GetComponentInParent<HouseDoor>())
                new GameObject("Front Door").AddComponent<HouseDoor>().Hang(f);
    }

    void OnEnable() => all.Add(this);
    void OnDisable() => all.Remove(this);

    void Hang(MeshFilter leaf)
    {
        House = leaf.transform.parent ? leaf.transform.parent : leaf.transform;
        transform.SetParent(House, false);
        OnCove = House.GetComponentInParent<CafeIsland>();
        var b = leaf.sharedMesh.bounds;
        Vector3 low = House.InverseTransformPoint(leaf.transform.TransformPoint(b.min)), high = House.InverseTransformPoint(leaf.transform.TransformPoint(b.max));
        (low, high) = (Vector3.Min(low, high), Vector3.Max(low, high));
        wall = low.z + .05f;
        hinge = new GameObject("Hinge").transform;
        hinge.SetParent(transform, false);
        hinge.localPosition = new Vector3(low.x, 0, low.z);       // the handle is on the other side, and it opens inwards
        leaf.transform.SetParent(hinge, true);

        // the leaf itself has no body, or people and the tray would get caught in it
        foreach (var c in leaf.GetComponents<Collider>()) Destroy(c);
        var shut = new GameObject("Shut") { layer = leaf.gameObject.layer };
        shut.transform.SetParent(transform, false);
        var box = shut.AddComponent<BoxCollider>();
        box.center = new Vector3((low.x + high.x) / 2, (low.y + high.y) / 2, wall);
        box.size = new Vector3(high.x - low.x + .02f, high.y - low.y + .02f, .1f);

        lamp = new GameObject("Room Lamp").AddComponent<Light>();
        lamp.transform.SetParent(transform, false);
        lamp.transform.localPosition = new Vector3(0, 2.05f, wall - 1);
        lamp.type = LightType.Point;
        lamp.color = new Color(1, .86f, .64f);
        lamp.intensity = 1.5f;
        lamp.range = 3;
        lamp.shadows = LightShadows.None;
        lamp.enabled = false;

        Inside = House.TransformPoint(-.05f, .2f, wall - RoomDepth);
        Reachable = UnityEngine.AI.NavMesh.SamplePosition(House.TransformPoint(0, 0, wall + 1.1f), out var hit, 1.2f, UnityEngine.AI.NavMesh.AllAreas);
        Spot = Reachable ? hit.position : House.TransformPoint(0, 0, wall + 1.1f);
    }

    /// How far somebody is in front of the wall; negative inside.
    public float Out(Vector3 p) => House.InverseTransformPoint(p).z - wall;

    /// Asks for the door, and says whether it is this one's turn.
    public bool Turn(Guest g)
    {
        if (!queue.Contains(g)) queue.Add(g);
        return queue[0] == g;
    }

    public void Leave(Guest g) => queue.Remove(g);

    /// How far it is open at the host of a co-op game.
    public float Told { get; set; }

    void Update()
    {
        if (Coop.IsGuest)
        {
            if (Openness == Told) return;
            Openness = Mathf.Abs(Openness - Told) < .004f ? Told : Mathf.Lerp(Openness, Told, 1 - Mathf.Exp(-14 * Time.deltaTime));
            hinge.localRotation = Quaternion.Euler(0, Swing * Openness, 0);
            lamp.enabled = Openness > 0;
            return;
        }
        queue.RemoveAll(g => !g || !g.isActiveAndEnabled || g.House != this);
        if (queue.Count == 0 && Openness <= 0) return;
        bool want = queue.Count > 0 && !queue[0].ShutsDoor;
        if (want != wide)
        {
            wide = want;
            if (want) GameAudio.Play(Sfx.Lock, Spot + Vector3.up);
        }
        Openness = Mathf.SmoothDamp(Openness, want ? 1 : 0, ref speed, want ? .2f : .16f);
        if (!want && Openness < .012f)
        {
            Openness = speed = 0;
            GameAudio.Play(Sfx.Place, Spot + Vector3.up);
        }
        hinge.localRotation = Quaternion.Euler(0, Swing * Openness, 0);
        lamp.enabled = Openness > 0;
    }
}
