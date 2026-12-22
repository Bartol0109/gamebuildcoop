using System.Collections;
using System.Linq;
using UnityEngine;

/// Pay here. The shopping comes out of the basket into a cardboard box, kegs stand beside the counter.
public class ShopTill : Interactable
{
    public CashRegister register;
    public Shopkeeper keeper;
    public SupplyBox box, keg;
    [Tooltip("Where the basket goes, and where the box is packed.")]
    public Transform basketPlace, boxPlace;
    public Transform[] kegPlaces;
    public string whereTo = "Carry it to the racks in the store room";

    bool busy;
    public bool Busy => busy;

    static bool Taken(Transform place) => Carryable.All.Any(c => !c.IsHeld && (c.transform.position - place.position).sqrMagnitude < .09f);

    string Problem(ShoppingBasket b)
    {
        float money = RestaurantEconomy.Instance.Balance;
        if (b.cargo.Count == 0) return "The basket is still empty";
        if (b.Total > money + .001f) return $"That is {RestaurantEconomy.Text(b.Total)}, you only have {RestaurantEconomy.Text(money)}";
        if (b.Packs > 0 && Taken(boxPlace) || b.Kegs > kegPlaces.Count(k => !Taken(k))) return "Take your last shopping first";
        return null;
    }

    public override string Prompt(PlayerInteractor p)
    {
        if (busy) return "One moment...";
        var b = p.Holds<ShoppingBasket>();
        return !b ? "Take a basket and pick what you need" : Problem(b) ?? "Pay " + RestaurantEconomy.Text(b.Total);
    }

    public override bool Usable(PlayerInteractor p) => !busy && p.Holds<ShoppingBasket>() is { } b && b && Problem(b) == null;
    public override bool Takes(Carryable item) => !busy && item.TryGetComponent(out ShoppingBasket b) && Problem(b) == null;

    public override void Interact(PlayerInteractor p)
    {
        if (Usable(p)) StartCoroutine(Serve(p, p.Holds<ShoppingBasket>()));
    }

    IEnumerator Serve(PlayerInteractor p, ShoppingBasket basket)
    {
        SaveGame.Now();
        busy = true;
        float total = basket.Total;
        RestaurantEconomy.Instance.Add(-total);
        register.Ring(RestaurantEconomy.Text(total));
        p.Take(basket.Item);
        basket.Item.Pin(true);
        keeper.Work(basketPlace.position, 2.5f);
        yield return StartCoroutine(SupplyBox.Hop(basket.transform, basketPlace.position, basketPlace.rotation, 1, .1f, .35f));
        GameAudio.Play(Sfx.Place, basketPlace.position);

        var kegs = basket.cargo.FirstOrDefault(c => c.supply.keg);
        for (int i = 0, n = 0; kegs != null && i < kegPlaces.Length && n < kegs.packs; i++)
        {
            if (Taken(kegPlaces[i])) continue;
            var k = Instantiate(keg, kegPlaces[i].position, kegPlaces[i].rotation);
            k.cargo.Add(new Cargo { supply = kegs.supply, packs = 1 });
            k.Item.Squash(1.5f);
            GameAudio.Play(Sfx.Keg, kegPlaces[i].position);
            n++;
            yield return new WaitForSeconds(.3f);
        }
        if (basket.Packs > 0)
        {
            var bought = basket.cargo.Where(c => !c.supply.keg).ToList();
            bool drinks = SupplyBox.Drinks(bought) && DrinksBar.Instance;
            var b = Instantiate(drinks ? DrinksBar.Instance.crate : box, boxPlace.position, boxPlace.rotation);
            b.Item.Pin(true);
            b.Open(true);
            GameAudio.Play(Sfx.Box, boxPlace.position);
            foreach (var c in basket.cargo) if (!c.supply.keg) Cargo.Add(b.cargo, c.supply, c.packs);
            yield return new WaitForSeconds(.25f);
            foreach (var pack in basket.Inside.Reverse().ToArray())
            {
                pack.SetParent(null, true);
                StartCoroutine(Pack(pack));
                yield return new WaitForSeconds(.17f);
            }
            yield return new WaitForSeconds(.35f);
            b.Open(false);
            b.Item.Pin(false);
            b.Item.Squash(1.5f);
            GameAudio.Play(Sfx.Box, boxPlace.position);
        }
        Destroy(basket.gameObject);
        keeper.Thank();
        if (p) p.Hear(SupplyBox.Drinks(basket.cargo) ? "Carry it to the big fridges by the bar" : whereTo);
        busy = false;
    }

    IEnumerator Pack(Transform pack)
    {
        Vector3 spot = boxPlace.position + boxPlace.rotation * new Vector3(Random.Range(-.1f, .1f), .05f, Random.Range(-.06f, .06f));
        yield return StartCoroutine(SupplyBox.Hop(pack, spot, boxPlace.rotation, .6f, .3f, .34f));
        GameAudio.Play(Sfx.Pick, spot);
        Destroy(pack.gameObject, .5f);
    }
}