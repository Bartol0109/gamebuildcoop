using UnityEngine;
using UnityEngine.UI;

/// A small fridge under the bar with one kind of bottled drink. What is in it is the stock of the whole restaurant, like the boxes at the burger table.
/// A bottle that is taken out is a finished drink.
public class BottleFridge : Interactable
{
    public Supply supply;
    [Tooltip("Shown as long as there are that many; the last one here is taken first.")]
    public Transform[] bottles;
    public Transform door, hand;
    public Text label;
    public float angle = 105;

    float open, until;

    public Product Drink => supply.drink;
    public int Left => StockManager.Instance.Portions(supply);

    void Start()
    {
        StockManager.Instance.Changed += Refresh;
        Refresh();
    }

    void OnDestroy() { if (StockManager.Instance) StockManager.Instance.Changed -= Refresh; }

    void Refresh()
    {
        int left = Left;
        for (int i = 0; i < bottles.Length; i++) if (bottles[i].gameObject.activeSelf != i < left) bottles[i].gameObject.SetActive(i < left);
        label.text = $"{supply.displayName}  {left}";
    }

    /// One of these in the hand that nobody has drunk from.
    Cup Mine(PlayerInteractor p) => p.Holds<Cup>() is { } c && c && c.bottled && c.Full && c.GetComponent<Servable>().product == Drink ? c : null;

    public override bool ClickToo => true;
    public override string Prompt(PlayerInteractor p) => p.HandFree && Left > 0 ? $"Take {supply.displayName}  ({Left} left)" : Mine(p) ? "Put Back " + supply.displayName : Left == 0 ? supply.displayName + ": nothing left" : "Free your hand first";
    public override bool Usable(PlayerInteractor p) => p.HandFree && Left > 0 || Mine(p);

    public override void Interact(PlayerInteractor p)
    {
        if (p.HandFree && Left > 0) { p.Give(Take()); return; }
        var c = Mine(p);
        if (!c) return;
        p.Take(c.Item);
        PutBack(c.Item);
    }

    public void Open(float seconds)
    {
        if (open <= 0) GameAudio.Play(Sfx.Snap, hand.position);
        until = Mathf.Max(until, Time.time + seconds);
    }

    /// Opened and ready to be served, for whoever asks. Null when there is none left.
    public Carryable Take()
    {
        if (!StockManager.Use(supply, supply.pieces)) return null;
        Open(.8f);
        var item = Instantiate(Drink.prefab, hand.position, transform.rotation);
        item.name = Drink.displayName;
        GameAudio.Play(Sfx.Cup, hand.position);
        OrderManager.Instance.Prepared(item.GetComponent<Servable>(), null);      // for the oldest order that wants one
        return item;
    }

    public void PutBack(Carryable item)
    {
        Open(.5f);
        GameAudio.Play(Sfx.Cup, hand.position);
        StockManager.Return(Drink, supply.pieces);
        Destroy(item.gameObject);
    }

    void Update()
    {
        bool want = Time.time < until;
        if (!want && open <= 0) return;
        open = Mathf.MoveTowards(open, want ? 1 : 0, Time.deltaTime / .28f);
        door.localRotation = Quaternion.Euler(0, angle * Mathf.SmoothStep(0, 1, open), 0);
        if (open <= 0) GameAudio.Play(Sfx.Place, hand.position);
    }
}
