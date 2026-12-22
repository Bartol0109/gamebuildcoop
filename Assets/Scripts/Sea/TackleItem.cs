using UnityEngine;
using UnityEngine.UI;

/// A fishing rod or a kind of bait in the tackle shop. A rod is bought once, bait as often as one likes.
public class TackleItem : Interactable
{
    [Tooltip("Never change it: the saved game knows it by this name.")]
    public string id;
    public string title;
    public bool rod;
    public float price = 10;
    [Tooltip("How many pieces of bait are in one pack.")]
    public int pieces = 10;
    public FishingGear gear;
    [Tooltip("Goes away once the rod is sold.")]
    public GameObject model;
    public Text money;

    public override bool ClickToo => true;
    bool Sold => rod && gear.Has(id);
    static float Purse => RestaurantEconomy.Instance ? RestaurantEconomy.Instance.Balance : 0;
    bool Enough => Purse + .001f >= price;

    public override string Prompt(PlayerInteractor p) =>
        Sold ? $"You already have the {title}"
        : !Enough ? $"Need {BeachClub.Whole(price)} to buy {(rod ? "the " : "")}{title}"
        : $"Buy {title}{(rod ? "" : $" x{pieces}")} - {BeachClub.Whole(price)}" + (!rod && gear.Bait(id) > 0 ? $" (you have {gear.Bait(id)})" : "");

    public override bool Usable(PlayerInteractor p) => !Sold && Enough;

    public override void Interact(PlayerInteractor p)
    {
        if (!Usable(p)) return;
        gear.Add(this);
        RestaurantEconomy.Instance.Add(-price);
        GameAudio.Play(Sfx.Cash, Focus);
        GameUI.Say(rod ? $"{title} bought!" : $"{title} bought! You have {gear.Bait(id)}");
        if (gear.keeper) gear.keeper.Thank();
    }

    public void ShowSold()
    {
        if (model) model.SetActive(false);
        if (money) money.text = "SOLD";
    }
}
