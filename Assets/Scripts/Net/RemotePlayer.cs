using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// Another player, as the others see him: the same body with its head on, and every joint where it is in his own game.
/// It has no will of its own and pushes nobody.
[DefaultExecutionOrder(55)]
public class RemotePlayer : MonoBehaviour
{
    struct Shot { public float time; public Vector3 at; public Vector3[] places; public Quaternion[] turns; public bool tray, far; public byte ride; }

    /// How far behind he is shown, so that there is always a next pose to go to.
    const float Behind = .12f;

    /// This player's own body, ready to be described to the others.
    public class Source
    {
        public WaiterBody body;
        public PlayerRoles roles;
        public ServingTray tray;
        public Transform[] joints;

        public void Write(BinaryWriter w)
        {
            Vector3 at = body.motor.transform.position;
            w.Write(Time.unscaledTime);
            w.Write((byte)(roles ? roles.Current : PlayerRole.DefaultPlayer));
            // on a vehicle: as seen from it, so that he stays on it however late it is shown
            var back = Quaternion.identity;
            byte ride = CoopCast.RideOf(body.motor.Ride);
            w.Write(ride);
            if (ride != CoopCast.NoRide)
            {
                var frame = body.motor.Ride.Frame;
                back = Quaternion.Inverse(frame.rotation);
                w.Write(back * (at - frame.position));
            }
            else w.Write(at);
            w.Write((byte)joints.Length);
            foreach (var j in joints) Joint(w, j, j.parent == body.transform, at, back);
            bool shown = tray && tray.gameObject.activeInHierarchy, far = shown && (tray.Loose || (tray.transform.position - at).sqrMagnitude > 49);
            w.Write((byte)(!shown ? 0 : far ? 2 : 1));
            if (far) { w.Write(tray.transform.position); w.Turn(tray.transform.rotation); }
            else if (shown) Joint(w, tray.transform, true, at, back);
        }

        static void Joint(BinaryWriter w, Transform t, bool free, Vector3 at, Quaternion back)
        {
            w.Near(free ? back * (t.position - at) : t.localPosition);
            w.Turn(free ? back * t.rotation : t.localRotation);
        }
    }

    static Source mine;

    static Transform[] JointsOf(Transform body) => body.GetComponentsInChildren<Transform>(true).Where(t => t != body).ToArray();

    public static bool Local(out Source me)
    {
        if (mine == null || !mine.body)
        {
            mine = null;
            var body = FindAnyObjectByType<WaiterBody>();
            if (body) mine = new Source { body = body, roles = body.motor.GetComponent<PlayerRoles>(), tray = body.tray, joints = JointsOf(body.transform) };
        }
        return (me = mine) != null;
    }

    public static RemotePlayer Create(string name)
    {
        if (!Local(out var me)) return null;
        // put together switched off, so that nothing in the copy ever wakes up
        var o = new GameObject("Coop " + name);
        o.SetActive(false);
        var r = o.AddComponent<RemotePlayer>();
        r.like = me.body;
        r.body = Instantiate(me.body.gameObject, o.transform).transform;
        r.body.name = "Body";
        foreach (var b in r.body.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(b);
        r.body.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        r.joints = JointsOf(r.body);
        foreach (var t in r.joints) t.gameObject.layer = GameLayers.World;
        r.tray = new GameObject("Tray").transform;
        r.tray.SetParent(o.transform, false);
        foreach (var f in me.tray.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (!f.TryGetComponent<MeshFilter>(out var mesh) || f.GetComponentInParent<Carryable>()) continue;
            var part = new GameObject(f.name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
            part.SetParent(r.tray, false);
            part.SetLocalPositionAndRotation(me.tray.transform.InverseTransformPoint(f.transform.position), Quaternion.Inverse(me.tray.transform.rotation) * f.transform.rotation);
            part.localScale = f.transform.lossyScale;
            part.GetComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
            part.GetComponent<MeshRenderer>().sharedMaterials = f.sharedMaterials;
        }
        foreach (var m in o.GetComponentsInChildren<Renderer>(true))
        {
            m.enabled = true;
            m.forceRenderingOff = false;
            m.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        r.head = r.joints.FirstOrDefault(t => t.name == "Head");
        r.label = name;
        return r;
    }

    public PlayerRole Role { get; private set; }

    WaiterBody like;
    Transform body, tray, head;
    Transform[] joints;
    string label;
    RectTransform tag;
    readonly List<Shot> shots = new List<Shot>();
    float late = float.MaxValue;
    bool dressed;
    /// From the head to the top of the hat.
    float hat = -1;

    public void Read(BinaryReader r)
    {
        var s = new Shot { time = r.ReadSingle() };
        var role = (PlayerRole)r.ReadByte();
        s.ride = r.ReadByte();
        s.at = r.Vector();
        int n = r.ReadByte();
        s.places = new Vector3[n + 1];
        s.turns = new Quaternion[n + 1];
        for (int i = 0; i < n; i++) (s.places[i], s.turns[i]) = (r.Near(), r.Turn());
        int tells = r.ReadByte();
        (s.tray, s.far) = (tells > 0, tells == 2);
        if (s.tray) (s.places[n], s.turns[n]) = (s.far ? r.Vector() : r.Near(), r.Turn());
        if (n != joints.Length || shots.Count > 0 && s.time <= shots[shots.Count - 1].time) return;

        if (role != Role || !dressed) { dressed = true; hat = -1; like.Dress(body, Role = role); }
        // his clock and mine: the quickest message tells best, and a slow change of the line is followed
        float delay = Time.unscaledTime - s.time;
        late = Mathf.Min(delay, late == float.MaxValue ? delay : late + .002f);
        shots.Add(s);
        if (shots.Count > 40) shots.RemoveAt(0);
        if (!gameObject.activeSelf) { gameObject.SetActive(true); Show(s, s, 0); }
    }

    void LateUpdate()
    {
        if (shots.Count == 0) return;
        float now = Time.unscaledTime - late - Behind;
        while (shots.Count > 2 && shots[1].time <= now) shots.RemoveAt(0);
        var a = shots[0];
        var b = shots.Count > 1 ? shots[1] : a;
        // moved to somewhere else at once: no sliding across the island
        bool jump = (b.at - a.at).sqrMagnitude > 16;
        Show(a, b, jump ? (now >= b.time ? 1 : 0) : Mathf.InverseLerp(a.time, b.time, now));
        Label();
    }

    void Show(Shot a, Shot b, float t)
    {
        if (a.ride != b.ride) a = b;
        Vector3 at = Vector3.Lerp(a.at, b.at, t);
        var frame = CoopCast.FrameOf(b.ride);
        Riding = frame;
        if (frame) transform.SetPositionAndRotation(frame.position + frame.rotation * at, frame.rotation);
        else transform.SetPositionAndRotation(at, Quaternion.identity);
        for (int i = 0; i < joints.Length; i++)
            joints[i].SetLocalPositionAndRotation(Vector3.Lerp(a.places[i], b.places[i], t), Quaternion.Slerp(a.turns[i], b.turns[i], t));
        bool there = a.tray && b.tray;
        if (tray.gameObject.activeSelf != there) tray.gameObject.SetActive(there);
        int n = joints.Length;
        if (!there) return;
        if (a.far != b.far) a = b;
        Vector3 place = Vector3.Lerp(a.places[n], b.places[n], t);
        Quaternion turn = Quaternion.Slerp(a.turns[n], b.turns[n], t);
        if (b.far) tray.SetPositionAndRotation(place, turn); else tray.SetLocalPositionAndRotation(place, turn);
    }

    /// His name above his head, like what the guests are waiting for.
    void Label()
    {
        var ui = GameUI.Instance;
        var eye = Camera.main;
        if (!ui || !ui.statuses || !ui.statuses.label || !eye || !head) return;
        if (!tag)
        {
            tag = Instantiate(ui.statuses.label, ui.statuses.transform);
            tag.name = "Player Name";
            if (tag.Find("Face") is { } face) face.gameObject.SetActive(false);
            tag.gameObject.SetActive(true);
            foreach (var g in tag.GetComponentsInChildren<CanvasGroup>(true)) g.alpha = 1;
        }
        if (hat < 0)
        {
            hat = 0;
            foreach (var m in head.GetComponentsInChildren<MeshRenderer>()) hat = Mathf.Max(hat, m.bounds.max.y - head.position.y);
        }
        Vector3 p = head.position + Vector3.up * (hat + .16f), v = p - eye.transform.position;
        bool seen = v.magnitude < 30 && Vector3.Dot(v, eye.transform.forward) > .3f && PlayControl.Walking
            && !Physics.Linecast(eye.transform.position, p, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
        if (tag.gameObject.activeSelf != seen) tag.gameObject.SetActive(seen);
        if (!seen) return;
        var text = tag.GetComponentInChildren<Text>(true);
        string says = $"{label}  -  {PlayerRoles.Name(Role)}";
        if (text.text != says)
        {
            text.text = says;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (tag.Find("Pill") is RectTransform pill) pill.sizeDelta = new Vector2(text.preferredWidth + 36, pill.sizeDelta.y);
        }
        tag.position = eye.WorldToScreenPoint(p);
    }

    /// On a scooter or in the boat.
    public bool Riding { get; private set; }

    /// Another player's tray is standing here.
    public static bool TrayAt(Vector3 spot, float radius) => All.Exists(p => p.tray.gameObject.activeSelf && Mathf.Abs(p.tray.position.y - spot.y) < .3f
        && new Vector2(p.tray.position.x - spot.x, p.tray.position.z - spot.z).magnitude < radius);

    /// How far the nearest player is, whichever game he plays in.
    public static float Nearest(Vector3 p)
    {
        float near = Camera.main ? (Camera.main.transform.position - p).magnitude : 999;
        foreach (var other in All) near = Mathf.Min(near, (other.Eye - p).magnitude);
        return near;
    }

    /// Everybody who is here.
    public static readonly List<RemotePlayer> All = new List<RemotePlayer>();
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);
    public Vector3 Eye => head ? head.position : transform.position + Vector3.up * 1.5f;

    void OnDestroy() { if (tag) Destroy(tag.gameObject); }
}
