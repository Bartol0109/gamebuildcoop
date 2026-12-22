using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// What belongs to the restaurant besides the food, and how it gets there: everything that was bought, the van with the delivery,
/// boxes and kegs, the robot. All of it is the host's; the others see it and can buy with the same money.
public partial class CoopCast
{
    bool started;
    float untilGoods;
    byte[] goods;
    RobotShopDisplay[] robots;
    ScooterShopDisplay[] scooters;
    Shopkeeper[] keepers;
    DeliveryVan van;
    bool vanThere;
    CoopTrack vanTrack;

    void StartGoods()
    {
        robots = Every<RobotShopDisplay>();
        scooters = Every<ScooterShopDisplay>();
        keepers = Every<Shopkeeper>();
        van = DeliveryManager.Instance ? DeliveryManager.Instance.van : null;
    }

    // ------------------------------------------------------------------ what is owned
    void TellGoods()
    {
        if ((untilGoods -= Time.unscaledDeltaTime) > 0) return;
        untilGoods = .3f;
        var now = Coop.Instance.Pack(Coop.Kind.Goods, WriteGoods);
        if (goods != null && now.AsSpan().SequenceEqual(goods)) return;
        goods = now;
        Coop.Instance.Tell(now, true);
    }

    static void WriteList(BinaryWriter w, IEnumerable<KeyValuePair<string, int>> all)
    {
        var list = all.ToArray();
        w.Write((byte)list.Length);
        foreach (var p in list) { w.Write(p.Key); w.Write(p.Value); }
    }

    static List<SaveGame.Stock> ReadList(BinaryReader r)
    {
        var list = new List<SaveGame.Stock>();
        for (int n = r.ReadByte(); n > 0; n--) list.Add(new SaveGame.Stock { supply = r.ReadString(), pieces = r.ReadInt32() });
        return list;
    }

    void WriteGoods(BinaryWriter w)
    {
        w.Write(FishIsland.Instance && FishIsland.Instance.boat.Owned);
        var beach = BeachClub.Instance;
        w.Write(beach && beach.Owned);
        w.Write(beach ? beach.Rented : 0);
        w.Write(beach ? beach.Earned : 0f);
        var cove = CoveBar.Instance;
        w.Write(cove && cove.Owned);
        w.Write(cove ? cove.From : 0f);
        w.Write((byte)robots.Length);
        foreach (var x in robots) w.Write(x && x.Sold);
        w.Write((byte)scooters.Length);
        foreach (var x in scooters) w.Write(x && x.Sold);
        var bay = KegBay.Instance;
        w.Write(bay && bay.SeatedKeg);
        w.Write(bay && bay.Connected);
        w.Write((byte)(bay && bay.SeatedKeg ? bay.SeatedKeg.pours : 0));
        w.Write((byte)(bay && bay.SeatedKeg ? bay.SeatedKeg.capacity : BeerKeg.DefaultCapacity));
        var d = DeliveryManager.Instance;
        w.Write(d && d.Busy);
        w.Write(d ? d.Status : "");
        w.Write((byte)(d ? d.FreePlaces : 0));
        var gear = FishingGear.Instance;
        w.Write(gear != null);
        if (gear)
        {
            w.Write((byte)gear.Rods.Count());
            foreach (var rod in gear.Rods) w.Write(rod);
            WriteList(w, gear.Baits);
            WriteList(w, gear.Fish);
        }
        var zones = HotZones.Instance ? HotZones.Instance.All : null;
        w.Write((byte)(zones?.Count ?? 0));
        if (zones != null) foreach (var z in zones) { w.Write(z.at.x); w.Write(z.at.y); w.Write((byte)Mathf.Clamp(z.left, 0, 255)); }
    }

    void ReadGoods(BinaryReader r)
    {
        bool boat = r.ReadBoolean();
        if (boat && FishIsland.Instance && !FishIsland.Instance.boat.Owned) FishIsland.Instance.boat.Own();
        bool beach = r.ReadBoolean();
        int rented = r.ReadInt32();
        float earned = r.ReadSingle();
        if (BeachClub.Instance) BeachClub.Instance.Restore(beach, rented, earned);
        bool cove = r.ReadBoolean();
        float from = r.ReadSingle();
        if (CoveBar.Instance) CoveBar.Instance.Restore(cove, from);
        for (int i = 0, n = r.ReadByte(); i < n; i++) if (r.ReadBoolean() && i < robots.Length && robots[i] && !robots[i].Sold) robots[i].MarkSold();
        for (int i = 0, n = r.ReadByte(); i < n; i++) if (r.ReadBoolean() && i < scooters.Length && scooters[i] && !scooters[i].Sold) scooters[i].MarkSold();
        bool seated = r.ReadBoolean(), connected = r.ReadBoolean();
        int pours = r.ReadByte(), holds = r.ReadByte();
        if (KegBay.Instance) KegBay.Instance.Told(seated, connected, pours, holds);
        bool busy = r.ReadBoolean();
        string status = r.ReadString();
        int places = r.ReadByte();
        if (DeliveryManager.Instance) DeliveryManager.Instance.Told(busy, status, places);
        if (r.ReadBoolean())
        {
            var rods = new List<string>();
            for (int n = r.ReadByte(); n > 0; n--) rods.Add(r.ReadString());
            List<SaveGame.Stock> baits = ReadList(r), fish = ReadList(r);
            if (FishingGear.Instance) FishingGear.Instance.Told(rods, baits, fish);
        }
        for (int i = 0, n = r.ReadByte(); i < n; i++)
        {
            var at = new Vector2(r.ReadSingle(), r.ReadSingle());
            int left = r.ReadByte();
            if (HotZones.Instance) HotZones.Instance.Told(i, at, left);
        }
    }

    // ------------------------------------------------------------------ a friend on the boat with a rod
    public enum Fishy : byte { Bait, Fish, Zone }

    /// Bait used, a fish caught, or one less in a hot zone.
    public static void Fished(Fishy what, string name, int n = 0)
    {
        if (Coop.IsGuest) Coop.Instance.Tell(Coop.Kind.Fished, w => { w.Write((byte)what); w.Write(name); w.Write((byte)n); }, true);
    }

    static void HasFished(BinaryReader r)
    {
        var what = (Fishy)r.ReadByte();
        string name = r.ReadString();
        int n = r.ReadByte();
        var gear = FishingGear.Instance;
        if (!gear) return;
        if (what == Fishy.Bait) gear.UseBait(name);
        else if (what == Fishy.Fish && gear.species.FirstOrDefault(s => s.name == name) is { } fish && fish) gear.AddCatch(fish);
        else if (what == Fishy.Zone && HotZones.Instance && n < HotZones.Instance.All.Count) HotZones.Instance.Caught(HotZones.Instance.All[n]);
    }

    // ------------------------------------------------------------------ an order from the computer
    /// A friend at the computer. False: it is ordered here.
    public static bool Order(List<Cargo> cart)
    {
        if (!Coop.IsGuest) return false;
        Coop.Instance.Tell(Coop.Kind.Order, w => { w.Write((byte)cart.Count); foreach (var c in cart) { w.Write(c.supply.name); w.Write((byte)c.packs); } }, true);
        return true;
    }

    void Ordered(RemoteHands who, BinaryReader r)
    {
        var cart = new List<Cargo>();
        for (int n = r.ReadByte(); n > 0; n--)
        {
            string name = r.ReadString();
            int packs = r.ReadByte();
            var s = StockManager.Instance.Pieces.Keys.FirstOrDefault(x => x.name == name);
            if (s && packs > 0) cart.Add(new Cargo { supply = s, packs = packs });
        }
        var d = DeliveryManager.Instance;
        string no = WebShop.Refusal(cart, d);
        if (no != null) { who.Proxy.Hear(no); return; }
        RestaurantEconomy.Instance.Add(-(Cargo.Price(cart) + d.fee));
        d.Order(cart);
    }

    // ------------------------------------------------------------------ the van
    void TellVan()
    {
        if (!van || !van.Here && !vanThere) return;
        vanThere = van.Here;
        van.transform.GetPositionAndRotation(out var at, out var turn);
        Coop.Instance.Tell(Coop.Kind.Van, w =>
        {
            w.Write(Time.unscaledTime);
            w.Write(vanThere);
            w.Write(at);
            w.Turn(turn);
            w.Write(van.Speed);
            w.Write(van.Open);
        }, !vanThere);
    }

    void ReadVan(BinaryReader r)
    {
        float time = r.ReadSingle();
        bool there = r.ReadBoolean();
        if (!van) return;
        vanTrack ??= new CoopTrack(0);
        if (!there) { vanTrack.Clear(); van.Told(false, 0, 0); return; }
        var s = vanTrack.Next();
        (s.at, s.turn) = (r.Vector(), r.Turn());
        vanTrack.Add(time, Tick);
        van.Told(true, r.ReadSingle(), r.ReadSingle());
    }

    void ShowVan(float now)
    {
        if (vanTrack == null || vanTrack.Empty) return;
        vanTrack.Where(now, out var at, out var turn);
        van.transform.SetPositionAndRotation(at, turn);
    }

    // ------------------------------------------------------------------ the people in the shops
    /// They are not part of the cast, everybody has his own; but what they answer to a friend is said at the host.
    void KeeperSays(Transform head, string words)
    {
        int i = Array.FindIndex(keepers, k => k && head.IsChildOf(k.transform));
        if (i >= 0 && RemotePlayer.All.Exists(p => (p.transform.position - keepers[i].transform.position).sqrMagnitude < 12 * 12))
            Coop.Instance.Tell(Coop.Kind.Keeps, w => { w.Write((byte)i); w.Write(words); }, true);
    }

    void ReadKeeps(BinaryReader r)
    {
        int i = r.ReadByte();
        string words = r.ReadString();
        if (i < keepers.Length && keepers[i] && keepers[i].isActiveAndEnabled) keepers[i].Tell(words);
    }

    // ------------------------------------------------------------------ boxes, kegs, baskets and the robot
    const byte Box = 1, Keg = 2, Basket = 3;

    static byte KindOf(Carryable c) => c.GetComponent<SupplyBox>() ? Box : c.GetComponent<BeerKeg>() ? Keg : c.GetComponent<ShoppingBasket>() ? Basket : (byte)0;

    static string WordsOf(Carryable c) => c.TryGetComponent(out SupplyBox b) ? "Carry " + b.Contents : c.TryGetComponent(out BeerKeg k) ? "Pick up " + c.displayName
        : c.TryGetComponent(out ShoppingBasket s) ? string.Join("\n", s.cargo.Select(x => $"{x.packs} x {x.supply.displayName}")) : "";

    static void WriteGood(BinaryWriter w, Carryable c)
    {
        w.Write(c.carry);
        byte kind = KindOf(c);
        w.Write(kind);
        if (kind == 0) return;
        w.Write(WordsOf(c));
        var s = c.GetComponent<ShoppingBasket>();
        if (kind != Basket) return;
        w.Write((byte)(s.Packs + s.Kegs));
        w.Write((byte)s.cargo.Count);
        w.Write($"{s.Packs}/{s.holds}");
        w.Write(s.Total);
    }

    static void ReadGood(BinaryReader r, Prop p)
    {
        var c = p.item;
        c.carry = r.Vector();
        byte kind = r.ReadByte();
        if (kind == 0) return;
        string words = r.ReadString();
        if (kind == Basket)
        {
            c.ToldBasket = new Carryable.Shopping { packs = r.ReadByte(), kinds = r.ReadByte(), lines = words, full = r.ReadString(), total = r.ReadSingle() };
            return;
        }
        var stand = p.root.TryGetComponent(out CoopStand has) ? has : p.root.gameObject.AddComponent<CoopStand>();
        stand.Be(c, words);
        stand.glowing = p.parts.Where(x => x.go.activeSelf).Select(x => x.filter).ToArray();
    }

    /// The robot can be bought in the middle of the game: its place in the list is kept free for it.
    int robotPlace = -1;

    void SeatRobot(Interactable robot)
    {
        if (Shared == null || !robot || robotPlace < 0 || shared[robotPlace] == robot) return;
        shared[robotPlace] = robot;
        places[robot] = robotPlace;
    }

    void ReadRobot(Prop p)
    {
        var stand = p.root.TryGetComponent(out CoopStand has) ? has : p.root.gameObject.AddComponent<CoopStand>();
        stand.BeRobot();
        SeatRobot(stand);
    }
}
