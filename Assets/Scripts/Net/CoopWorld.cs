using System.IO;
using UnityEngine;

/// The restaurant of the host, in every game that is part of the session. At the host it only tells what there is;
/// at a guest it stops everything that would decide for itself and shows what it is told.
[DefaultExecutionOrder(-200)]
public class CoopWorld : MonoBehaviour
{
    float hour, since;
    bool told;

    public GuestRoom Room { get; private set; }
    public CoopCast Cast { get; private set; }

    void Awake()
    {
        Room = FindAnyObjectByType<GuestRoom>();
        if (!Coop.IsGuest)
        {
            Cast = gameObject.AddComponent<CoopCast>();
            RestaurantEconomy.Instance.Changed += Paid;
            return;
        }
        DayCycle.Instance.running = false;
        if (Weather.Instance) Weather.Instance.changing = false;
        if (RestaurantManager.Instance) RestaurantManager.Instance.enabled = false;
        if (IslandLife.Instance) IslandLife.Instance.enabled = false;
        foreach (var c in FindObjectsByType<CoveLife>(FindObjectsInactive.Include)) c.enabled = false;
        if (StaffManager.Instance is { } staff && staff)
        {
            staff.aiChef = staff.aiBartender = staff.aiWaiter = false;
        }
        Cast = gameObject.AddComponent<CoopCast>();
    }

    static void Paid(float by, OrderRecord from) { if (Coop.IsHost) Coop.Instance.Tell(Coop.Kind.Paid, w => { w.Write(by); w.Write(from != null ? from.tip : 0); }, true); }
    void OnDestroy() { SeaSurface.Shift = 0; if (RestaurantEconomy.Instance) RestaurantEconomy.Instance.Changed -= Paid; }

    public void Write(BinaryWriter w)
    {
        var days = DayCycle.Instance;
        var money = RestaurantEconomy.Instance;
        var rep = RestaurantReputation.Instance;
        w.Write(days.Day);
        w.Write(days.Hour);
        w.Write((byte)days.weather.Kind);
        w.Write(RestaurantManager.Instance.IsOpen);
        w.Write(money.Cash);
        w.Write(money.TipCash);
        w.Write(rep.Score);
        w.Write(rep.Happy);
        w.Write(rep.Neutral);
        w.Write(rep.Angry);
        w.Write(rep.WalkedOut);
    }

    public void Read(BinaryReader r)
    {
        var days = DayCycle.Instance;
        int day = r.ReadInt32();
        hour = r.ReadSingle();
        since = 0;
        days.Restore(day, hour, default);
        var kind = (WeatherKind)r.ReadByte();
        if (kind != days.weather.Kind || !told) days.weather.Set(kind, !told);
        bool open = r.ReadBoolean();
        if (open != RestaurantManager.Instance.IsOpen) { if (open) RestaurantManager.Instance.Open(); else RestaurantManager.Instance.Close(); }
        RestaurantEconomy.Instance.Restore(r.ReadInt32(), r.ReadInt32());
        RestaurantReputation.Instance.Restore(r.ReadSingle(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
        told = true;
    }

    /// Between two messages the clock and the sun go on by themselves.
    void Update()
    {
        if (!told || !Coop.IsGuest) return;
        since = Mathf.Min(since + Time.deltaTime, 2);
        DayCycle.Instance.SetHour(hour + since / DayCycle.Instance.secondsPerMinute / 60);
    }
}
