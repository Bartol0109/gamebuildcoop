using UnityEngine;
using UnityEngine.UI;

/// Small movements of the HUD: the day runs round its number, the card opens when the reputation moves, what has run out keeps beating.
public class HudMotion : MonoBehaviour
{
    public RectTransform card, purse;
    public Image ring, purseBack;
    public ReputationHud reputation;
    public MoneyHud money;
    public StockHud stock;

    Vector2 cardHome, purseHome;
    RectTransform star;
    float age, high, hop;
    string lastChange = "";

    void Start()
    {
        if (card) { cardHome = card.anchoredPosition; high = card.sizeDelta.y; star = card.Find("Star") as RectTransform; }
        if (purse) purseHome = purse.anchoredPosition;
        Slide(0);
    }

    void Slide(float t)
    {
        float u = t - 1, off = 1 - (1 + 2.2f * u * u * u + 1.2f * u * u);
        if (card) card.anchoredPosition = cardHome + Vector2.left * (380 * off);
        if (purse) purse.anchoredPosition = purseHome + Vector2.right * (280 * off);
    }

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f), k = 1 - Mathf.Exp(-11 * dt);
        if (age < 1) Slide(age = Mathf.Min(1, age + dt / .7f));
        var d = DayCycle.Instance;
        if (ring && d) ring.fillAmount = Mathf.Lerp(ring.fillAmount, Mathf.InverseLerp(d.opens, d.closes, d.Hour), k);
        if (card && reputation && reputation.change)
        {
            bool news = reputation.change.color.a > .01f && reputation.change.text != "";
            card.sizeDelta = new Vector2(card.sizeDelta.x, Mathf.Lerp(card.sizeDelta.y, news ? high : high - 26, k));
            string now = news ? reputation.change.text : "";
            if (now != lastChange) { lastChange = now; if (news) hop = 1; }
            hop = Mathf.Max(0, hop - dt / .6f);
            if (star)
            {
                star.localScale = Vector3.one * (1 + .4f * Mathf.Sin(hop * Mathf.PI));
                star.localRotation = Quaternion.Euler(0, 0, 72 * hop * hop);
            }
        }
        if (purseBack && money && money.change)
        {
            var c = money.change.color;
            purseBack.color = Color.Lerp(purseBack.color, Color.Lerp(Color.white, new Color(c.r, c.g, c.b, 1), money.change.text == "" ? 0 : c.a * .28f), k);
        }
        if (!stock) return;
        foreach (var r in stock.rows)
            if (r != null && r.badge && r.left) r.badge.transform.localScale = Vector3.one * (r.left.text == "0" ? 1 + .14f * Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.6f)), 4) : 1);
    }
}
