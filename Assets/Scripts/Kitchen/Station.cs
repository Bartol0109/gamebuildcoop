using System.Collections.Generic;
using UnityEngine;

/// A place to work at with the mouse. The camera glides over the worktop, the cursor is free, and things are
/// picked up, dragged and dropped with it. What can be taken and where it fits is up to each station.
public abstract class Station : Interactable
{
    /// The one the player at this screen is working at.
    public static Station Active { get; private set; }

    /// Whoever has it to themselves at the moment: a player or the AI chef. One that is gone counts as nobody.
    public Object User { get; private set; }

    public bool Reserve(Object who)
    {
        if (User && User != who) return false;
        User = who;
        return true;
    }

    public void Release(Object who) { if (User == who) User = null; }

    /// Something under the cursor that could be picked up. 'box' is above zero for a supply that never runs out.
    protected struct Offer { public Vector3 centre; public float radius; public Component what; public int box; }

    [Header("Working here")]
    public string prompt = "Use Cooking Station";
    public PlayerRole role = PlayerRole.Chef;
    public Transform viewPoint;
    public float fieldOfView = 48;
    [Tooltip("The worktop: its middle at the height things lie on, and its size.")]
    public Transform worktop;
    public Vector2 worktopSize = new Vector2(1.3f, .75f);
    [Tooltip("How high things are carried over the worktop.")]
    public float carryHeight = .13f;
    [Tooltip("Shown at the bottom of the screen.")]
    public string hint = "";
    [Tooltip("Draws the preview of where something will land.")]
    public Material ghost;

    /// Somebody works here, at this screen or at a friend's.
    protected bool Engaged { get; private set; }
    /// In the game of a friend: the work itself is done at the host, here it is only seen and the mouse is passed on.
    public bool Viewing { get; private set; }

    // ---- the mouse of whoever works here
    protected bool Focused => Player.IsRemote ? Player.Remote.Focused : Player.Camera.IsFocused;
    protected Ray PointerRay => Player.IsRemote ? Player.Remote.Ray : Player.Camera.PointerRay(Player.Input.PointerPosition);
    /// From 0 at the bottom of the screen to 1 at the top.
    protected float PointerHeight => Player.IsRemote ? Player.Remote.Height : Player.Input.PointerPosition.y / Screen.height;
    protected bool PointerDown => Player.IsRemote ? Player.Remote.Down : Player.Input.PointerHeld;
    protected bool PointerPressed => Player.IsRemote ? Player.Remote.TakePress() : Player.Input.PointerPressed && !GameUI.PointerOverUI;

    /// What is being dragged, and where it would land, for the friend who drags it.
    public Transform Dragged => Held;
    public bool Snaps { get; private set; }
    /// Moved by the station in its own way, such as a basket on its rail.
    public bool Steered { get; private set; }
    public Vector3 SnapSpot { get; private set; }
    public Quaternion SnapTurn => heldTurn;

    protected Transform Held { get; private set; }
    protected Carryable HeldItem { get; private set; }
    protected PlayerInteractor Player { get; private set; }
    public bool Dragging => Held;

    readonly List<Offer> offers = new List<Offer>();
    Offer hovered;
    Carryable hoveredItem;
    Vector3 speed, lastPosition;
    Quaternion heldTurn;

    // ------------------------------------------------------------------ coming and going
    public override string Prompt(PlayerInteractor p)
    {
        if (!p.Roles.Can(role)) return $"{PlayerRoles.Name(role)} only";
        if (User && User != p) return $"{User.name} is working here";
        return AcceptsAll(p) ? prompt : "Free your hands first";
    }

    bool AcceptsAll(PlayerInteractor p)
    {
        foreach (var item in p.Hands) if (!Accepts(item)) return false;
        return true;
    }

    public override bool Usable(PlayerInteractor p) => p.Roles.Can(role) && (!User || User == p) && AcceptsAll(p) && !(p.IsRemote ? p.Remote.At : Active);

    public override void Interact(PlayerInteractor p)
    {
        if (Engaged || (p.IsRemote ? (bool)p.Remote.At : Active || !PlayControl.Walking) || !Reserve(p)) return;
        while (p.InHand)        // from both hands
        {
            var item = p.InHand;
            if (!HasRoom(item)) { Release(p); GameUI.Say(NoRoom); GameAudio.Play(Sfx.No); return; }
            p.Take(item);
            PutAway(item);
        }
        Engaged = true;
        Player = p;
        if (p.IsRemote) p.Remote.Enter(this); else Look(p);
        GameAudio.Play(Sfx.Click);
        Entered();
    }

    void Look(PlayerInteractor p)
    {
        Active = this;
        Player = p;
        PlayControl.Hold(this);
        p.Camera.FocusOn(viewPoint, fieldOfView);
    }

    /// The host let the player here work at this.
    public void View(PlayerInteractor p) { if (Active) return; Viewing = true; Look(p); }

    public void EndView()
    {
        if (!Viewing) return;
        Viewing = false;
        Hover(default);
        Active = null;
        Player.Camera.FocusOff();
        PlayControl.Release(this);
    }

    public void Leave()
    {
        if (Viewing) { CoopCast.Press(CoopCast.Button.Leave); EndView(); return; }
        if (!Engaged) return;
        if (Held) Drop(true);
        Hover(default);
        Engaged = false;
        if (Active == this) Active = null;
        Left();
        Release(Player);
        if (Player.IsRemote) { Player.Remote.Exit(); return; }
        Player.Camera.FocusOff();
        PlayControl.Release(this);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        User = null;
        if (Engaged && Player && Player.IsRemote) Player.Remote.Exit();
        Engaged = Viewing = false;
        if (Active != this) return;
        Active = null;
        PlayControl.Release(this);
    }

    protected virtual void Entered() { }
    protected virtual void Left() { }

    // ------------------------------------------------------------------ what each station decides
    /// May the player walk up with this in hand?
    protected abstract bool Accepts(Carryable item);
    protected abstract void Offers(List<Offer> list);
    /// Put what was chosen into the cursor's hand, with Grip.
    protected abstract void PickUp(Offer offer);
    /// A place the held thing would jump to if it were let go here.
    protected abstract bool Snap(Vector3 point, out Vector3 spot);
    protected abstract void Released(Transform thing, Carryable item, bool snapped, Vector3 spot);
    /// What the player walks up with is put away first.
    protected abstract bool HasRoom(Carryable item);
    protected abstract void PutAway(Carryable item);
    protected virtual string NoRoom => "There is no room for it";
    /// Throw everything away and start clean.
    public abstract void Clear();

    // ------------------------------------------------------------------ the worktop
    public bool Over(Vector3 p, float margin = 0)
    {
        Vector3 q = worktop.InverseTransformPoint(p);
        return Mathf.Abs(q.x) < worktopSize.x / 2 + margin && Mathf.Abs(q.z) < worktopSize.y / 2 + margin && q.y > -.12f && q.y < .45f;
    }

    /// Nothing else lies there.
    protected static bool IsFree(Vector3 spot, float radius, Carryable except = null)
    {
        foreach (var c in Carryable.All)
        {
            if (c == except || !c.IsFree) continue;
            Vector3 d = c.transform.position - spot;
            if (Mathf.Abs(d.y) < .25f && Flat(d) < radius + c.radius - .01f) return false;
        }
        return true;
    }

    protected static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;

    protected void OfferItems(List<Offer> list)
    {
        foreach (var c in Carryable.All)
            if (c.IsFree && !c.IsOnTray && Over(c.transform.position)) list.Add(new Offer { what = c, centre = c.transform.position + Vector3.up * c.height / 2, radius = c.radius });
    }

    /// The top piece of each stack of meat.
    protected static void OfferStacks(List<Offer> list, PattyRack rack)
    {
        for (int i = 0; i < rack.places.Length; i++)
            if (rack.Top(i) is { } top && top) list.Add(new Offer { what = top.Item, centre = top.transform.position + Vector3.up * .02f, radius = .13f });
    }

    protected static void LayDown(Carryable item, Vector3 spot)
    {
        item.Pin(true);
        item.transform.SetPositionAndRotation(spot + Vector3.up * .012f, Quaternion.Euler(0, item.transform.eulerAngles.y, 0));
        item.Pin(false);
        item.Squash(1.6f);
        GameAudio.Play(Sfx.Place, spot);
    }

    // ------------------------------------------------------------------ the mouse
    protected void Grip(Transform thing, Carryable item)
    {
        Held = thing;
        HeldItem = item;
        speed = Vector3.zero;
        heldTurn = Quaternion.Euler(0, thing.eulerAngles.y, 0);
        lastPosition = thing.position;
        if (item) { item.Pin(true); item.Squash(1); }
        GameAudio.Play(Sfx.Pick, thing.position);
    }

    protected virtual void Update()
    {
        if (!Engaged && !Viewing || Time.timeScale == 0) return;
        if (Viewing) { CoopCast.Point(Focused, PointerRay, PointerHeight, PointerDown, PointerPressed); if (CoopCast.Dragging || !Focused) Hover(default); else Hover(Nearest(PointerRay)); return; }
        if (!Focused) return;
        if (!Player.IsRemote) { Work(PointerRay); return; }
        Coop.Speaker = Player.Remote.Mate;
        try { Work(PointerRay); } finally { Coop.Speaker = null; }
    }

    void Work(Ray ray)
    {
        if (Held) { Drag(ray); return; }
        var best = Nearest(ray);
        Hover(best);
        if (best.what && PointerPressed) { Hover(default); PickUp(best); }
    }

    Offer Nearest(Ray ray)
    {
        offers.Clear();
        Offers(offers);
        Offer best = default;
        float nearest = 99;
        foreach (var o in offers)
        {
            Vector3 to = o.centre - ray.origin;
            float along = Vector3.Dot(to, ray.direction), miss = (to - ray.direction * along).magnitude / o.radius;
            if (miss < 1 && along * .4f + miss < nearest) { nearest = along * .4f + miss; best = o; }
        }
        return best;
    }

    void Hover(Offer o)
    {
        hovered = o;
        var item = o.what as Carryable;
        if (hoveredItem == item) return;
        if (hoveredItem) hoveredItem.SetHovered(false);
        hoveredItem = item;
        if (item) item.SetHovered(true);
    }

    void LateUpdate()
    {
        if (Active != this || !hovered.what || Held) return;       // a friend sees it in his own game
        foreach (var f in hovered.what.GetComponentsInChildren<MeshFilter>()) Draw(f.sharedMesh, f.transform.localToWorldMatrix, ghost, .55f);
    }

    /// Stations that move something in their own way do it here and return true.
    protected virtual bool Steer(Ray ray, float dt) => false;

    /// The point on the worktop under the mouse.
    Vector3 Aim(Ray ray, Vector3 otherwise)
    {
        if (new Plane(Vector3.up, worktop.position).Raycast(ray, out float along)) otherwise = ray.GetPoint(along);
        Vector3 q = worktop.InverseTransformPoint(otherwise);
        q.x = Mathf.Clamp(q.x, -worktopSize.x / 2 + .06f, worktopSize.x / 2 - .06f);
        q.z = Mathf.Clamp(q.z, -worktopSize.y / 2 + .06f, worktopSize.y / 2 - .06f);
        return worktop.TransformPoint(q);
    }

    Vector3 Above(Vector3 aim, bool snaps, Vector3 spot) => snaps ? Vector3.Lerp(new Vector3(aim.x, spot.y, aim.z), spot, .8f) + Vector3.up * .055f : aim + Vector3.up * carryHeight;

    /// Where a thing in the hand would be now, for the friend who holds it.
    public Vector3 CarryTo(Ray ray, bool snaps, Vector3 spot) => Above(Aim(ray, worktop.position), snaps, spot);

    /// Shows where it would land.
    public void Preview(Transform thing, Vector3 spot, Quaternion turn)
    {
        foreach (var f in thing.GetComponentsInChildren<MeshFilter>())
            Draw(f.sharedMesh, Matrix4x4.TRS(spot, turn, Vector3.one) * thing.worldToLocalMatrix * f.transform.localToWorldMatrix, ghost, .9f);
    }

    void Drag(Ray ray)
    {
        float dt = Time.deltaTime;
        Snaps = false;
        if (Steered = Steer(ray, dt)) { if (!PointerDown) Drop(false); return; }
        Vector3 aim = Aim(ray, Held.position);

        bool snaps = Snap(aim, out Vector3 spot);
        Vector3 target = Above(aim, snaps, spot);
        (Snaps, SnapSpot) = (snaps, spot);
        if (snaps && !Player.IsRemote) Preview(Held, spot, heldTurn);

        Held.position = Vector3.SmoothDamp(Held.position, target, ref speed, .055f, 12, dt);
        Vector3 v = (Held.position - lastPosition) / Mathf.Max(dt, .001f);
        lastPosition = Held.position;
        Quaternion hang = Quaternion.AngleAxis(Mathf.Min(v.magnitude * 9, 24), Vector3.Cross(Vector3.up, new Vector3(v.x, 0, v.z)));
        Held.rotation = Quaternion.Slerp(Held.rotation, hang * heldTurn, 1 - Mathf.Exp(-14 * dt));
        if (!PointerDown) Drop(false);
    }

    void Drop(bool leaving)
    {
        var thing = Held;
        var item = HeldItem;
        Vector3 at = new Vector3(thing.position.x, worktop.position.y, thing.position.z), spot = at;
        bool snapped = !leaving && Snap(at, out spot);
        Held = null;
        HeldItem = null;
        thing.rotation = heldTurn;
        Released(thing, item, snapped, snapped ? spot : at);
    }
}
