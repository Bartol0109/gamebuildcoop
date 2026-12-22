using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// What is in the basket and what it costs, while it is carried.
public class BasketHud : MonoBehaviour
{
    public CanvasGroup group;
    public RectTransform board;
    public Text lines, total;
    public float lineHeight = 27;

    PlayerInteractor player;
    int shown = -1;

    void Start() { player = FindAnyObjectByType<PlayerInteractor>(); group.alpha = 0; }

    void Update()
    {
        var b = player ? player.Holds<ShoppingBasket>() : null;
        var told = b || !player || !player.InHand ? null : player.InHand.ToldBasket;       // it is the host's
        group.alpha = Mathf.MoveTowards(group.alpha, b || told != null ? 1 : 0, Time.unscaledDeltaTime * 6);
        if (told != null)
        {
            total.color = told.total <= RestaurantEconomy.Instance.Balance + .001f ? new Color(1, .84f, .35f) : new Color(1, .47f, .36f);
            if (told.packs == shown) return;
            shown = told.packs;
            lines.text = told.packs == 0 ? "Still empty" : told.lines;
            total.text = $"{told.full}      {RestaurantEconomy.Text(told.total)}";
            board.sizeDelta = new Vector2(board.sizeDelta.x, 92 + lineHeight * Mathf.Max(1, told.kinds));
            return;
        }
        if (!b) { shown = -1; return; }
        int count = b.Packs + b.Kegs;
        bool enough = b.Total <= RestaurantEconomy.Instance.Balance + .001f;
        total.color = enough ? new Color(1, .84f, .35f) : new Color(1, .47f, .36f);
        if (count == shown) return;
        shown = count;
        var t = new StringBuilder();
        foreach (var c in b.cargo) t.AppendLine($"{c.packs} x {c.supply.displayName}");
        lines.text = count == 0 ? "Still empty" : t.ToString();
        total.text = $"{b.Packs}/{b.holds}      {RestaurantEconomy.Text(b.Total)}";
        board.sizeDelta = new Vector2(board.sizeDelta.x, 92 + lineHeight * Mathf.Max(1, b.cargo.Count));
    }
}