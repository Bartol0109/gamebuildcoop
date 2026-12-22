using UnityEngine;

/// Baskets by the door of the shop. Bringing one back puts everything in it back on the shelves, and so does walking out without paying.
public class BasketStack : Interactable
{
    public Carryable basket;
    [Tooltip("Metres from here, in the direction of the street, to just outside the door.")]
    public float outside = .75f;

    PlayerInteractor player;
    WaiterMotor motor;

    void Start()
    {
        player = FindAnyObjectByType<PlayerInteractor>();
        motor = FindAnyObjectByType<WaiterMotor>();
    }

    bool Outside(Vector3 p) => transform.InverseTransformPoint(p).z > outside;

    void Update()
    {
        for (int i = ShoppingBasket.All.Count - 1; i >= 0; i--)
        {
            var b = ShoppingBasket.All[i];
            if (b.Home != this) continue;
            bool mine = player && player.Holds<ShoppingBasket>() == b;
            // whoever carries it counts, not where it hangs
            var friend = b.Item.Owner > 0 ? Coop.Instance.Mates.Find(m => m.id == b.Item.Owner)?.body : null;
            if (!Outside(mine && motor ? motor.transform.position : friend ? friend.transform.position : b.transform.position)) continue;
            bool full = b.cargo.Count > 0;
            int owner = b.Item.Owner;
            if (mine) player.Take(b.Item);
            b.gameObject.SetActive(false);
            Destroy(b.gameObject);
            GameAudio.Play(Sfx.Basket, transform.position);
            Coop.SayTo(owner, full ? "Not paid: everything is back on the shelves" : "The basket stays in the shop");
        }
    }

    public override string Prompt(PlayerInteractor p)
    {
        if (p.Holds<ShoppingBasket>() is { } b && b) return b.cargo.Count > 0 ? "Put Everything Back" : "Return Basket";
        return p.HandFree ? "Take Basket" : "Free a hand for a basket";
    }

    public override bool Usable(PlayerInteractor p) => p.HandFree || p.Holds<ShoppingBasket>();
    public override bool ClickToo => true;
    public override bool Takes(Carryable item) => item.GetComponent<ShoppingBasket>();

    public override void Interact(PlayerInteractor p)
    {
        if (p.Holds<ShoppingBasket>() is { } b && b)
        {
            p.Take(b.Item);
            Destroy(b.gameObject);
            GameAudio.Play(Sfx.Basket, transform.position);
            return;
        }
        if (!p.HandFree) return;
        foreach (var old in ShoppingBasket.All.ToArray()) if (old.Item.IsFree) Destroy(old.gameObject);      // left lying about somewhere
        var fresh = Instantiate(basket, Focus, transform.rotation);
        fresh.name = basket.name;
        fresh.GetComponent<ShoppingBasket>().Home = this;
        p.Give(fresh);
        GameAudio.Play(Sfx.Basket, transform.position);
    }
}