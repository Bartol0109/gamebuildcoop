using UnityEngine;

/// The man at the lounger stand. First he tells what he wants for his business, then one can buy it; afterwards he works for the player.
public class BeachSeller : Interactable
{
    public BeachClub club;
    public Shopkeeper keeper;

    bool asked;
    float askedAt;

    bool Rich => RestaurantEconomy.Instance.Balance >= club.price;

    public override bool ClickToo => true;

    public override string Prompt(PlayerInteractor player) =>
        club.Owned ? "Ask how business is going"
        : !asked ? "Talk about the beach business"
        : Rich ? $"Buy the beach business — {BeachClub.Whole(club.price)}"
        : $"Need {BeachClub.Whole(club.price)} to buy the beach business";

    /// Right after the offer a second click must not buy already.
    public override bool Usable(PlayerInteractor player) => club.Owned || !asked || Rich && Time.time > askedAt + .8f;

    public override void Interact(PlayerInteractor player)
    {
        if (club.Owned)
        {
            GameAudio.Play(Sfx.Click);
            keeper.Tell(club.Rented >= club.perDay ? "Sold out for today, boss!" : $"{club.Rented} rented today, boss!");
            GameUI.Say($"Beach today: {club.Rented} of {club.perDay} rented, {BeachClub.Whole(club.Earned)} for you");
            return;
        }
        if (!asked)
        {
            asked = true;
            askedAt = Time.time;
            GameAudio.Play(Sfx.Click);
            keeper.Tell($"Buy my business! {BeachClub.Whole(club.price)} and it's yours.");
            GameUI.Say($"{club.loungers.Length} loungers, {BeachClub.Whole(club.fee)} each, up to {BeachClub.Whole(club.fee * club.perDay)} a day");
            return;
        }
        if (!club.Buy()) { GameAudio.Play(Sfx.No, Focus); return; }
        GameAudio.Play(Sfx.Cash, Focus);
        keeper.Thank();
        GameUI.Say($"The beach is yours! Every lounger brings you {BeachClub.Whole(club.fee)}");
    }

    /// Who walks away hears the offer again next time.
    void Update()
    {
        if (!asked || club.Owned) return;
        if (RemotePlayer.Nearest(Focus) > 8) asked = false;
    }
}
