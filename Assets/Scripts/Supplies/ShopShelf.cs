using UnityEngine;

/// One kind of goods in the shop, as many as anybody wants.
public class ShopShelf : Interactable
{
    public Supply supply;
    [Tooltip("The front row; what is taken comes from here and is filled up again.")]
    public Transform[] front = new Transform[0];

    int next;
    float[] grown;

    void Awake()
    {
        grown = new float[front.Length];
        for (int i = 0; i < grown.Length; i++) grown[i] = 1;
    }

    string Price => $"{supply.displayName}, {supply.perPack} for {RestaurantEconomy.Text(supply.price)}";

    public override string Prompt(PlayerInteractor p)
    {
        var basket = p.Holds<ShoppingBasket>();
        if (!basket) return Price + "  (take a basket)";
        return basket.RoomFor(supply) ? "Take " + Price : supply.keg ? "Two kegs are enough for one trip" : "The basket is full";
    }

    public override bool Usable(PlayerInteractor p) => p.Holds<ShoppingBasket>() is { } b && b && b.RoomFor(supply);
    public override bool Takes(Carryable item) => item.TryGetComponent(out ShoppingBasket b) && b.RoomFor(supply);

    public override void Interact(PlayerInteractor p)
    {
        if (!Usable(p)) return;
        var from = front[next];
        p.Holds<ShoppingBasket>().Add(supply, from.position);
        if (supply.keg) GameUI.Say("The keg waits for you at the till");
        GameAudio.Play(supply.keg ? Sfx.Keg : Sfx.Pick, from.position);
        grown[next] = 0;
        next = (next + 1) % front.Length;
    }

    void Update()
    {
        for (int i = 0; i < grown.Length; i++)
        {
            if (grown[i] >= 1) continue;
            grown[i] = Mathf.Min(1, grown[i] + Time.deltaTime / 1.1f);
            front[i].localScale = Vector3.one * Mathf.SmoothStep(0, 1, Mathf.Clamp01(grown[i] * 2 - 1));
        }
    }
}