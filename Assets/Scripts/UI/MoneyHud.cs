using UnityEngine;
using UnityEngine.UI;

/// All the money, top right. It counts up, hops a little, and what the last guest left is shown beside it for a moment.
public class MoneyHud : MonoBehaviour
{
    public RectTransform icon;
    public Text amount, change, note;
    public Color up = new Color(.6f, .9f, .4f), down = new Color(1, .5f, .38f), tip = new Color(1, .82f, .3f);
    public float showChange = 3.5f;

    RestaurantEconomy money;
    float shown, left, hop, sum;

    void Start()
    {
        money = RestaurantEconomy.Instance;
        shown = money.Balance;
        money.Changed += Moved;
        amount.text = RestaurantEconomy.Text(shown);
        Fade();
    }

    void OnDestroy() { if (money) money.Changed -= Moved; }

    void Moved(float by, OrderRecord from)
    {
        sum = by;
        change.text = (by > 0 ? "+" : "") + RestaurantEconomy.Text(by);
        change.color = by < 0 ? down : up;
        bool cheated = from != null && from.paid < from.bill - .004f, tipped = from != null && from.tip > 0;
        note.text = tipped ? $"tip {RestaurantEconomy.Text(from.tip)}" : cheated ? $"{RestaurantEconomy.Text(from.bill - from.paid)} short" : "";
        note.color = cheated ? down : tip;
        left = showChange;
        hop = 1;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (hop > 0)
        {
            hop = Mathf.Max(0, hop - dt / .6f);
            icon.localScale = Vector3.one * (1 + Mathf.Sin(hop * Mathf.PI) * .28f);
            icon.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(hop * 16) * hop * 12);
        }
        if (left > 0) { left -= dt; Fade(); }
        if (shown == money.Balance) return;
        shown = Mathf.MoveTowards(shown, money.Balance, dt * Mathf.Max(4, Mathf.Abs(sum) * 1.4f));
        amount.text = RestaurantEconomy.Text(shown);
    }

    void Fade()
    {
        foreach (var t in new[] { change, note })
        {
            var c = t.color;
            c.a = Mathf.Clamp01(left * 2);
            t.color = c;
        }
    }
}
