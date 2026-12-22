using UnityEngine;

/// One thing of the beach café's menu. At the bar it goes straight into a free hand; a picture on the window menu
/// sends the dish to the cook, and it comes out on the sill.
public class CafeStation : Interactable
{
    public Product product;
    [Tooltip("Poured into the cup; empty for what comes in a bottle or on a plate.")]
    public Drink drink;
    public bool kitchen;
    public string verb = "Take";

    public override string Prompt(PlayerInteractor p)
    {
        string price = $"€{CafeService.Price(product):0.##}";
        if (kitchen) return $"Order {product.displayName}  {price}";
        return p.HandFree ? $"{verb} {product.displayName}" : "Hands are full";
    }

    public override bool Usable(PlayerInteractor p) => kitchen || p.HandFree;

    public override void Interact(PlayerInteractor p)
    {
        if (kitchen) { CafeService.Instance.Order(product); return; }
        var item = CafeService.Make(product, Focus, Quaternion.identity, drink);
        if (!p.Give(item)) item.transform.position = Focus + Vector3.up * .1f;
        GameAudio.Play(drink ? Sfx.Cup : Sfx.Pick);
    }
}
