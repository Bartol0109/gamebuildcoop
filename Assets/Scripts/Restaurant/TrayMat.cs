using UnityEngine;

/// The place on the bar where the waiter leaves the tray to have it loaded. Anywhere else on the bar top is just as good.
public class TrayMat : Interactable
{
    [Tooltip("Size of the bar top; its middle is 'counter'.")]
    public Transform counter;
    public Vector2 size = new Vector2(5.35f, .72f);

    public ServingTray Tray { get; private set; }

    static TrayMat mat;

    void Awake() { mat = this; Tray = FindAnyObjectByType<ServingTray>(); }

    /// The tray in the hand is empty and there is room for it here.
    public static bool Free(ServingTray tray) => mat && tray.IsCarried && !tray.IsSwapping && tray.ItemCount == 0 && mat.Room(tray, out _);

    public static void Stow(ServingTray tray)
    {
        if (!mat.Room(tray, out var spot)) return;
        Puffs.Play(tray.transform.position, 6, .6f);
        tray.Rest(spot + Vector3.up * .011f);
        GameUI.Say("Your tray waits on the bar");
    }

    /// Back to the bar with it, from anywhere and with everything on it. Next to its own place if something stands there.
    public static void SendBack(ServingTray tray)
    {
        if (!mat || tray.Current == ServingTray.State.Resting) return;
        mat.Room(tray, out var spot);
        Puffs.Play(tray.transform.position, 6, .6f);
        tray.RestWithLoad(spot + Vector3.up * .011f);
        GameUI.Say("Your tray waits on the bar");
    }

    /// The mat itself, or the nearest place along the bar where nothing stands, not even the tray of a friend.
    bool Room(ServingTray tray, out Vector3 spot)
    {
        Vector3 along = counter.right;
        spot = transform.position;
        float home = counter.InverseTransformPoint(spot).x, most = size.x / 2 - tray.radius;
        for (int i = 0; ; i++)
        {
            if (Clear(tray, spot)) return true;
            if (i == 40) return false;
            float by = (i / 2 + 1) * .12f * (i % 2 == 0 ? 1 : -1);
            if (Mathf.Abs(home + by) < most) spot = transform.position + along * by;
        }
    }

    /// A tray stands on the bar.
    public bool Here
    {
        get
        {
            if (!Tray || Tray.Current != ServingTray.State.Resting) return false;
            Vector3 p = counter.InverseTransformPoint(Tray.transform.position);
            return Mathf.Abs(p.x) < size.x / 2 && Mathf.Abs(p.z) < size.y / 2 && Mathf.Abs(p.y) < .15f;
        }
    }

    bool Clear(ServingTray tray) => Clear(tray, transform.position);

    bool Clear(ServingTray tray, Vector3 spot)
    {
        foreach (var c in Carryable.All)
        {
            if (!c.IsFree || c.IsOnTray) continue;
            Vector3 d = c.transform.position - spot;
            if (Mathf.Abs(d.y) < .3f && new Vector2(d.x, d.z).magnitude < tray.radius + c.radius + .01f) return false;
        }
        return !RemotePlayer.TrayAt(spot, tray.radius * 2);
    }

    public override string Prompt(PlayerInteractor p) => !p.tray.IsCarried ? null : Clear(p.tray) ? "Leave Tray" : "Something is standing there";
    public override bool Usable(PlayerInteractor p) => p.tray.IsCarried && !p.tray.IsSwapping && Clear(p.tray);
    public override void Interact(PlayerInteractor p) { if (Usable(p)) p.tray.PutDown(transform.position + Vector3.up * .011f, Vector3.up); }
}
