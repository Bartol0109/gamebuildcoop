using UnityEngine;

/// The juice machine and the beer tap: put a cup or mug under the tap, start it, wait, take it.
public class DrinkStation : CupMachine
{
    [Header("What it says")]
    public string place = "Place Cup";
    public string missing = "Take an empty cup first";

    [Header("Beer tap")]
    [Tooltip("Pulled forward while it pours. Empty for machines with a button.")]
    public Transform lever;
    public float pulled = 38;

    float pull;
    Quaternion leverRest;

    protected override void Awake()
    {
        base.Awake();
        if (lever) leverRest = lever.localRotation;
    }

    /// Optional physical beer keg bay under the Beer Tap.
    public KegBay Keg { get; set; }

    public override bool Supplied => Keg ? Keg.CanPour : base.Supplied;
    protected override bool Draw() => Keg ? Keg.Draw() : base.Draw();

    public override bool ClickToo => true;
    public override bool Takes(Carryable item) => Supplied && !Busy && !Running && !Cup && Fits(item.GetComponent<Cup>());

    static string Of(CupSize s) => s switch { CupSize.Small => "This cup is for coffee", CupSize.Mug => "This mug is for beer", _ => "This cup is for juice" };

    public override string Prompt(PlayerInteractor p)
    {
        if (Running) return "Pouring...";
        if (Busy) return null;
        string name = drink.product.displayName;
        if (!Supplied && !(Cup && Cup.Full)) return Keg ? Keg.BlockedPrompt : StockManager.Of(drink.product).displayName + ": nothing left";
        if (Cup) return !Cup.Full ? "Pour " + name : p.HandFree ? "Take " + name : "Free your hand first";
        var mine = CupIn(p);
        return mine ? !mine.Empty ? null : mine.size != size ? Of(mine.size) : startsItself ? "Pour " + name : place : p.HandFree ? missing : null;
    }

    public override bool Usable(PlayerInteractor p) => !Busy && !Running && (Cup && Cup.Full ? p.HandFree : Supplied && (Cup || Fits(CupIn(p))));

    public override void Interact(PlayerInteractor p)
    {
        if (!Usable(p)) return;
        if (!Cup) PlaceFrom(p); else if (!Cup.Full) Pour(); else TakeCup(p);
    }

    protected override void Update()
    {
        base.Update();
        if (!lever || Coop.IsGuest) return;
        pull = Mathf.Lerp(pull, Running ? 1 : 0, 1 - Mathf.Exp(-13 * Time.deltaTime));
        lever.localRotation = Quaternion.Euler(-pulled * pull, 0, 0) * leverRest;
    }
}
