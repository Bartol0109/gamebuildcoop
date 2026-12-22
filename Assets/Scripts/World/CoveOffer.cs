using UnityEngine;

/// Talking to the bartender of the bar on the cafe island: first hear what it costs, then buy it; afterwards ask how it is going.
public class CoveOffer : Interactable
{
    public CoveBar bar;

    bool asked;
    float askedAt;

    bool Rich => RestaurantEconomy.Instance.Balance >= bar.price;

    public override bool ClickToo => true;

    public override string Prompt(PlayerInteractor player) =>
        bar.Owned ? "Ask how business is going"
        : !asked ? "Talk about buying the bar"
        : Rich ? $"Buy Cove Bar — {BeachClub.Whole(bar.price)}"
        : $"Need {BeachClub.Whole(bar.price)} to buy Cove Bar";

    /// Right after the offer a second click must not buy already.
    public override bool Usable(PlayerInteractor player) => bar.Owned || !asked || Rich && Time.time > askedAt + .8f;

    public override void Interact(PlayerInteractor player)
    {
        if (bar.Owned)
        {
            GameAudio.Play(Sfx.Click);
            bar.bartender.Tell("Going well, boss!");
            GameUI.Say($"Cove Bar today: {BeachClub.Whole(bar.Today)} so far. Paid out when the day ends, less the wages");
            return;
        }
        if (!asked)
        {
            asked = true;
            askedAt = Time.time;
            GameAudio.Play(Sfx.Click);
            bar.bartender.Tell($"{BeachClub.Whole(bar.price)} and the bar is yours!");
            GameUI.Say($"Brings {BeachClub.Whole(bar.income)} a day. The two who work here cost {BeachClub.Whole(bar.wage)} each a day");
            return;
        }
        if (!bar.Buy()) { GameAudio.Play(Sfx.No, Focus); return; }
        GameAudio.Play(Sfx.Cash, Focus);
        bar.bartender.Tell("Deal! You're the boss now!");
        GameUI.Say($"Cove Bar is yours! It brings {BeachClub.Whole(bar.income)} a day, less {BeachClub.Whole(bar.wage * 2)} wages");
    }

    /// Who walks away hears the offer again next time.
    void Update()
    {
        if (!asked || bar.Owned) return;
        if (RemotePlayer.Nearest(Focus) > 8) asked = false;
    }
}
