using System.Linq;

/// The fishmonger buys the exotic fish, which no guest of the restaurant can order.
public class FishBuyer : Interactable
{
    public Shopkeeper keeper;

    static FishingGear Gear => FishingGear.Instance;
    static int Count => Gear ? Gear.species.Where(s => s.Exotic).Sum(Gear.Catch) : 0;
    static float Worth => Gear.species.Where(s => s.Exotic).Sum(s => s.price * Gear.Catch(s));

    public override string Prompt(PlayerInteractor p) =>
        !Gear || p.Holds<ShoppingBasket>() ? null : Count > 0 ? $"Sell {Count} exotic fish - {BeachClub.Whole(Worth)}" : "He buys exotic fish. They take shrimp and lures";

    public override bool Usable(PlayerInteractor p) => Count > 0 && !p.Holds<ShoppingBasket>();

    public override void Interact(PlayerInteractor p)
    {
        if (!Usable(p)) return;
        int n = Count;
        float money = Worth;
        foreach (var s in Gear.species) if (s.Exotic) Gear.TakeCatch(s);
        RestaurantEconomy.Instance.Add(money);
        GameAudio.Play(Sfx.Cash, Focus);
        GameUI.Say($"{n} exotic fish sold for {BeachClub.Whole(money)}");
        keeper.Tell(n > 2 ? "What a catch! The city will love these!" : "A real beauty! Bring me more!");
    }
}
