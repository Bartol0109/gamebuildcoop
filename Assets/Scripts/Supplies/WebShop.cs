using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// The page of the computer where supplies are ordered.
public class WebShop : MonoBehaviour
{
    [Serializable]
    public class Offer { public Supply supply; public Text stock, count; public Button more, less; public GameObject mark; }

    public Offer[] offers = new Offer[0];
    public Text list, sums, state;
    public Button order, clear;
    public int most = 9;

    readonly List<Cargo> cart = new List<Cargo>();
    DeliveryManager delivery;

    public float Total => cart.Count == 0 ? 0 : Cargo.Price(cart) + delivery.fee;
    int Count(Supply s) => cart.Find(c => c.supply == s)?.packs ?? 0;

    void Start()
    {
        delivery = DeliveryManager.Instance;
        started = true;
        foreach (var o in offers)
        {
            var offer = o;
            o.more.onClick.AddListener(() => Change(offer, 1));
            o.less.onClick.AddListener(() => Change(offer, -1));
        }
        order.onClick.AddListener(Order);
        clear.onClick.AddListener(() => { cart.Clear(); Refresh(); });
        StockManager.Instance.Changed += Refresh;
        RestaurantEconomy.Instance.Changed += Moved;
        delivery.Changed += Refresh;
        Refresh();
    }

    /// More than it was built with: copies of the first card, and all of them a little smaller so that they fit. Before Start.
    public void Add(IEnumerable<Supply> more)
    {
        if (started) return;
        var first = offers[0];
        var card = (RectTransform)first.more.transform.parent;
        var page = card.parent;
        var all = offers.ToList();
        foreach (var s in more)
        {
            if (all.Any(o => o.supply == s)) continue;
            var mark = Instantiate(first.mark, page);
            mark.transform.SetSiblingIndex(first.mark.transform.GetSiblingIndex());
            var c = Instantiate(card, page);
            c.SetSiblingIndex(card.GetSiblingIndex() + 1);
            c.name = s.displayName;
            T On<T>(string name) where T : Component => c.Find(name).GetComponent<T>();
            On<Image>("Icon").sprite = s.icon;
            On<Text>("Price").text = "\u20ac" + s.price.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            On<Text>("Pack").text = "for " + s.perPack;
            On<Text>("Name").text = s.displayName;
            all.Add(new Offer { supply = s, stock = On<Text>("Stock"), count = On<Text>("Count"), less = On<Button>("Less"), more = On<Button>("More"), mark = mark });
        }
        offers = all.ToArray();
        if (page.Find("Later") is { } later && later) later.gameObject.SetActive(false);
        for (int i = 0; i < offers.Length; i++)
            foreach (var t in new[] { (RectTransform)offers[i].more.transform.parent, (RectTransform)offers[i].mark.transform })
            {
                t.anchoredPosition = new Vector2(-264 + i % 5 * 79.5f, 83 - i / 5 * 106);
                t.localScale = new Vector3(.82f, .96f, 1);
            }
    }

    bool started;

    void OnDestroy()
    {
        if (StockManager.Instance) StockManager.Instance.Changed -= Refresh;
        if (RestaurantEconomy.Instance) RestaurantEconomy.Instance.Changed -= Moved;
        if (delivery) delivery.Changed -= Refresh;
    }

    void Moved(float by, OrderRecord from) => Refresh();

    void Change(Offer o, int by)
    {
        int n = Mathf.Clamp(Count(o.supply) + by, 0, o.supply.keg ? 3 : most);
        cart.RemoveAll(c => c.supply == o.supply);
        if (n > 0) cart.Add(new Cargo { supply = o.supply, packs = n });
        Refresh();
    }

    void Order()
    {
        string problem = Problem;
        if (problem != null) { GameUI.Say(problem); GameAudio.Play(Sfx.No); return; }
        GameAudio.Play(Sfx.Cash, transform.position);
        if (!CoopCast.Order(cart))       // a friend orders at the host
        {
            RestaurantEconomy.Instance.Add(-Total);
            delivery.Order(cart.ToList());
        }
        cart.Clear();
        Refresh();
    }

    string Problem => Refusal(cart, delivery);

    /// Why this can't be ordered now, or null.
    public static string Refusal(List<Cargo> cart, DeliveryManager delivery) => delivery.Busy ? "The last order is still on its way" : cart.Count == 0 ? "The cart is empty"
        : Cargo.Price(cart) + delivery.fee > RestaurantEconomy.Instance.Balance + .001f ? "Not enough money" : delivery.Parcels(cart) > delivery.FreePlaces ? "The pallets are full, put the old boxes away first" : null;

    void Refresh()
    {
        foreach (var o in offers)
        {
            int n = Count(o.supply), left = StockManager.Instance.Portions(o.supply);
            o.count.text = n.ToString();
            o.stock.text = left == 0 ? "none left" : $"{left} left";
            o.stock.color = left == 0 ? new Color(.82f, .2f, .14f) : StockManager.Instance.IsLow(o.supply) ? new Color(.82f, .45f, .05f) : new Color(.5f, .34f, .22f);
            o.mark.SetActive(n > 0);
        }
        list.text = cart.Count == 0 ? "Nothing yet.\nPick with + and -" : string.Join("\n", cart.Select(c => $"{c.packs} x {c.supply.displayName}"));
        sums.text = cart.Count == 0 ? "" : $"Delivery {RestaurantEconomy.Text(delivery.fee)}\nTotal {RestaurantEconomy.Text(Total)}";
        state.text = delivery.Busy ? delivery.Status : "";
        order.GetComponent<Image>().color = Problem == null ? Color.white : new Color(.72f, .72f, .72f);
    }
}