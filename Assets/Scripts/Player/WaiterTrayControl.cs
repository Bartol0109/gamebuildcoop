using UnityEngine;

/// What the player does with the tray itself: leave it on a table, take it back, change hands.
/// It also keeps the tray out of the way of whatever the player is looking at.
[RequireComponent(typeof(WaiterInput), typeof(WaiterMotor), typeof(WaiterGrab)), DefaultExecutionOrder(-35)]
public class WaiterTrayControl : MonoBehaviour
{
    public ServingTray tray;
    public Transform view;
    public Renderer marker;
    public float reach = 1.45f;
    [Tooltip("Furthest the tray's near rim may be from the body, flat, so the arm never stretches.")]
    public float bodyReach = 1.1f;
    [Tooltip("Looking down further than this brings the tray to the middle.")]
    public float focusPitch = 34;
    public Color free = new Color(1, .95f, .55f);
    public Color blocked = new Color(.95f, .25f, .2f);

    /// Choosing a spot: the put-down key is held.
    public bool Aiming { get; private set; }
    public bool CanPutDown { get; private set; }
    public bool LookingAtTray { get; private set; }

    WaiterInput input;
    WaiterMotor motor;
    WaiterGrab grab;
    PlayerInteractor interactor;
    MaterialPropertyBlock block;
    Vector3 spot, normal;
    bool hasSpot;

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

    void Awake()
    {
        input = GetComponent<WaiterInput>();
        motor = GetComponent<WaiterMotor>();
        grab = GetComponent<WaiterGrab>();
        interactor = GetComponent<PlayerInteractor>();
        block = new MaterialPropertyBlock();
    }

    void Update()
    {
        LookingAtTray = false;
        if (!PlayControl.Walking) { Aiming = false; DrawMarker(); return; }
        if (tray.IsCarried)
        {
            if (input.TrayPressed) Aiming = true;
            if (Aiming)
            {
                FindSpot();
                if (!input.TrayHeld)
                {
                    Aiming = false;
                    if (hasSpot && CanPutDown) tray.PutDown(spot, normal);
                }
            }
            else if (input.SwapPressed)
            {
                if (grab.Current == WaiterGrab.State.Idle) tray.Swap();
                else grab.Refuse();    // both hands are full
            }
            tray.View = ChooseView();
        }
        else
        {
            Aiming = false;
            LookingAtTray = tray.Current == ServingTray.State.Resting && SeesTray();
            if (LookingAtTray && input.TrayPressed)
            {
                if (grab.Count > 1 || !grab.HasFreeHand) grab.Refuse();
                else tray.PickUp(grab.Held ? -grab.Hand : tray.Side);       // into the hand that has nothing in it
            }
            else if (input.SwapPressed) grab.SwapHands();
        }
        DrawMarker();
    }

    /// Lying on the ground it is further away; the waiter bends down for it.
    bool OnGround => tray.transform.position.y < motor.transform.position.y + .3f;

    bool SeesTray()
    {
        if (!Physics.Raycast(view.position, view.forward, out var hit, OnGround ? reach + 1.1f : reach,
                GameLayers.WorldMask | GameLayers.TrayMask | GameLayers.ItemMask, QueryTriggerInteraction.Ignore)) return false;
        Vector3 d = hit.point - tray.transform.position;
        return d.y > -.05f && d.y < .5f && new Vector2(d.x, d.z).magnitude < tray.radius + .12f
               && Flat(tray.transform.position) < bodyReach + tray.radius + (OnGround ? .25f : 0);
    }

    float Flat(Vector3 p) { Vector3 d = p - motor.transform.position; return new Vector2(d.x, d.z).magnitude; }

    /// A table or counter under the crosshair; the tray and its load are looked straight through.
    bool SeesTable() =>
        Physics.Raycast(view.position, view.forward, out var hit, reach, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)
        && hit.normal.y > .7f && hit.point.y - motor.transform.position.y > .35f;

    ServingTray.Place ChooseView()
    {
        if (Aiming) return ServingTray.Place.Aside;
        if (input.Balance || tray.IsSwapping) return tray.View == ServingTray.Place.Aside ? ServingTray.Place.Carry : tray.View;

        bool focused = tray.View == ServingTray.Place.Focus;
        float pitch = motor.Pitch + (focused ? 7 : 0);    // a little stickiness, so it doesn't flicker
        bool holding = grab.Current != WaiterGrab.State.Idle;
        if (grab.Current == WaiterGrab.State.Reaching || grab.Current == WaiterGrab.State.Placing) return tray.View;

        if (interactor && interactor.Target && interactor.Target.ClearView) return ServingTray.Place.Aside;
        // food just taken from a counter is most likely going onto the tray, so that needs less of a nod
        if (holding && !grab.FromTray && pitch > focusPitch - 5) return ServingTray.Place.Focus;
        if (holding && grab.FromTray && SeesTable()) return ServingTray.Place.Aside;
        if (!holding && grab.Hovered && !grab.Hovered.IsOnTray) return ServingTray.Place.Aside;
        if (pitch > focusPitch) return ServingTray.Place.Focus;
        return SeesTable() ? ServingTray.Place.Aside : ServingTray.Place.Carry;
    }

    void FindSpot()
    {
        CanPutDown = false;
        hasSpot = Physics.Raycast(view.position, view.forward, out var hit, reach, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)
                  && hit.normal.y > .9f && Flat(hit.point) < bodyReach + tray.radius * .5f;
        if (!hasSpot) return;
        spot = hit.point;
        normal = hit.normal;

        // most of the rim needs something under it; near an edge, shift inward
        Vector3 inward = Vector3.zero;
        int missing = 0;
        for (int i = 0; i < 8; i++)
        {
            Vector3 d = Quaternion.Euler(0, i * 45, 0) * Vector3.forward * (tray.radius * .7f);
            if (Physics.Raycast(spot + d + Vector3.up * .1f, Vector3.down, out var under, .14f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore) && under.normal.y > .9f) continue;
            inward -= d;
            missing++;
        }
        if (missing > 0 && missing < 8)
        {
            Vector3 moved = spot + inward.normalized * (tray.radius * .75f * Mathf.Min(1, missing / 4f));
            if (Physics.Raycast(moved + Vector3.up * .1f, Vector3.down, out var better, .14f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) { spot = better.point; missing = 0; }
        }
        CanPutDown = missing < 4;
        foreach (var item in Carryable.All)
        {
            if (!item.IsFree || item.IsOnTray) continue;
            Vector3 d = item.transform.position - spot;
            if (Mathf.Abs(d.y) < .3f && new Vector2(d.x, d.z).magnitude < tray.radius + item.radius + .02f) CanPutDown = false;
        }
        if (Physics.CheckSphere(spot + normal * (tray.radius * .5f + .06f), tray.radius * .5f, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) CanPutDown = false;
    }

    void DrawMarker()
    {
        marker.enabled = Aiming && hasSpot;
        if (!marker.enabled) return;
        marker.transform.SetPositionAndRotation(spot + normal * .006f, Quaternion.FromToRotation(Vector3.up, normal));
        marker.transform.localScale = Vector3.one * (tray.radius * 1.12f);
        block.SetColor(BaseColor, CanPutDown ? free : blocked);
        marker.SetPropertyBlock(block);
    }
}
