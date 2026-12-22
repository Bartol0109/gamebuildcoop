using UnityEngine;
using UnityEngine.UI;

/// Icon, name, amount and a tick for one product. Used by the order window and by the tickets.
public class OrderLine : MonoBehaviour
{
    public Image icon, check;
    public Text label, amount;
    [Tooltip("Empty = not shown here.")]
    public Text price;
    [Tooltip("One ingredient of a burger, copied to the right. Empty = not shown here.")]
    public Image part;
    [Tooltip("How much room they have.")]
    public float partsWidth = 288;

    float tick, speed;
    bool done;

    void Awake() => check.transform.localScale = Vector3.zero;

    public void Show(Order.Line line, bool accepted)
    {
        icon.sprite = line.product.icon;
        if (label) label.text = line.product.displayName;
        amount.text = accepted ? $"{line.served}/{line.count}" : $"x{line.count}";
        if (price) price.text = RestaurantEconomy.Text(line.Price * line.count);
        done = accepted && line.Done;
        if (!part) return;
        part.gameObject.SetActive(false);
        if (!line.recipe || !System.Linq.Enumerable.Any(line.recipe.Filling)) return;
        label.rectTransform.anchoredPosition += Vector2.up * 26;
        int n = 0, all = System.Linq.Enumerable.Count(line.recipe.Filling);
        float step = Mathf.Min(44, partsWidth / Mathf.Max(1, all));
        foreach (var i in line.recipe.Filling)
        {
            var p = Instantiate(part, part.transform.parent);
            p.gameObject.SetActive(true);
            p.sprite = i.icon;
            p.rectTransform.anchoredPosition += Vector2.right * (step * n++);
        }
    }

    /// Only the picture and how far it is, for several orders together.
    public void Show(Sprite picture, int served, int count)
    {
        icon.sprite = picture;
        amount.text = $"{served}/{count}";
        done = served >= count;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, .033f);
        speed += ((done ? 1 : 0) - tick) * 260 * dt - speed * 15 * dt;
        tick = Mathf.Max(0, tick + speed * dt);
        check.transform.localScale = Vector3.one * tick;
    }
}
