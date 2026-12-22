using System;
using UnityEngine;

/// The money of the restaurant. Guests pay here when they have finished; nothing can be bought with it yet.
/// Amounts are whole cents, so adding up many small tips never goes wrong.
public class RestaurantEconomy : MonoBehaviour
{
    public static RestaurantEconomy Instance { get; private set; }

    public float start = 0;

    [Header("Tips of happy guests")]
    [Tooltip("Part of the bill: just happy, very happy, delighted.")]
    public Vector3 tipParts = new Vector3(.1f, .2f, .3f);
    [Tooltip("The highest tip is only left in a restaurant with a reputation above this.")]
    public float topTipAbove = 90;
    [Tooltip("Satisfaction from which a guest is very happy and delighted.")]
    public Vector2 tipsFrom = new Vector2(80, 90);

    [Header("Angry guests")]
    [Range(0, 1), Tooltip("How often they pay less than they should.")]
    public float shortChance = .5f;
    [Tooltip("The part of the bill they leave then.")]
    public Vector2 shortPart = new Vector2(.6f, .95f);

    int cents, tipCents;

    public float Balance => cents / 100f;
    /// Part of the balance.
    public float Tips => tipCents / 100f;
    /// For saving: both in cents.
    public int Cash => cents;
    public int TipCash => tipCents;
    public void Restore(int cash, int tipCash) { cents = cash; tipCents = tipCash; }
    /// The record of the guest who paid, or nothing when the money changed in another way.
    public event Action<float, OrderRecord> Changed;

    public static string Text(float amount) => (amount < 0 ? "-€" : "€") + Mathf.Abs(amount).ToString("#,0.00", System.Globalization.CultureInfo.InvariantCulture);

    void Awake()
    {
        Instance = this;
        cents = Cents(start);
    }

    void Start() => OrderHistory.Instance.Finished += Take;
    void OnDestroy() { if (OrderHistory.Instance) OrderHistory.Instance.Finished -= Take; }

    static int Cents(float amount) => Mathf.RoundToInt(amount * 100);

    /// Part of the bill a happy guest leaves. A busy evening makes them more generous, but never beyond what the reputation allows.
    public float TipPart(float satisfaction)
    {
        float most = RestaurantReputation.Instance && RestaurantReputation.Instance.Score > topTipAbove ? tipParts.z : tipParts.y;
        float part = satisfaction >= tipsFrom.y ? tipParts.z : satisfaction >= tipsFrom.x ? tipParts.y : tipParts.x;
        return Mathf.Min(part + RestaurantManager.ExtraTip, most);
    }

    /// Works out what a guest leaves for this bill and writes it into the record.
    public void Settle(OrderRecord r, float bill)
    {
        r.bill = bill;
        r.tip = r.feeling == Feeling.Happy && bill > 0 ? Mathf.Max(1, Cents(bill * TipPart(r.satisfaction))) / 100f : 0;
        r.paid = r.feeling == Feeling.Angry && UnityEngine.Random.value < shortChance ? Cents(bill * UnityEngine.Random.Range(shortPart.x, shortPart.y)) / 100f : bill + r.tip;
    }

    void Take(OrderRecord r)
    {
        if (r.paid <= 0) return;
        tipCents += Cents(r.tip);
        Add(r.paid, r);
    }

    /// The host's money changed; how much there is comes with the rest of the world.
    public void Told(float amount, float tip) => Changed?.Invoke(amount, tip > 0 ? new OrderRecord { tip = tip, paid = amount, bill = amount - tip } : null);

    public void Add(float amount, OrderRecord from = null)
    {
        if (Coop.IsGuest) return;       // it is the host's money
        cents += Cents(amount);
        Changed?.Invoke(amount, from);
    }

    public void Restart()
    {
        float change = start - Balance;
        cents = Cents(start);
        tipCents = 0;
        Changed?.Invoke(change, null);
    }
}
