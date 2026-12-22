using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// One card in the corner: a table and everything it is still waiting for, all its guests together.
public class OrderTicket : MonoBehaviour
{
    public Text table;
    public OrderLine line;
    [Tooltip("Room for one product, and for all of them.")]
    public float lineWidth = 66, width = 222;
    [Tooltip("The card is as wide as its products need: this much for the table number, and this much at the end. 0 = always the same width.")]
    public float head, tail = 10;

    public int Table { get; private set; }
    public int Orders => orders.Count;
    public bool Leaving { get; private set; }
    public bool Gone => Leaving && slide <= 0;
    /// Where it hangs, counted from the top.
    public float Height { get; set; }
    /// Smaller when many tables are waiting.
    public float Scale { get; set; } = 1;

    class Sum { public OrderLine line; public Sprite icon; public int served, count; }

    readonly List<Order> orders = new List<Order>();
    readonly List<Sum> sums = new List<Sum>();
    RectTransform rect;
    Vector2 first;
    float slide, height, stay = 1.1f, swing, small = 1, wide;

    public void Set(int number, float at)
    {
        Table = number;
        Height = height = at;
        rect = (RectTransform)transform;
        table.text = number.ToString();
        first = ((RectTransform)line.transform).anchoredPosition;
        line.gameObject.SetActive(false);
        Place();
    }

    public void Add(Order order)
    {
        if (orders.Contains(order)) return;
        orders.Add(order);
        Draw();
    }

    /// A finished order stays, ticked off, until the whole table has everything. One that was given up is taken away.
    public void Refresh(IEnumerable<Order> active)
    {
        if (Leaving) return;
        orders.RemoveAll(o => o.table != Table);      // moved out of the rain
        bool waiting = orders.Any(active.Contains);
        if (waiting) orders.RemoveAll(o => !active.Contains(o) && !o.lines.All(l => l.Done));
        else Leaving = true;        // a moment later, so that the last tick can be seen
        Draw();
    }

    void Draw()
    {
        var all = orders.SelectMany(o => o.lines).GroupBy(l => l.product).ToList();
        bool changed = all.Count != sums.Count;
        while (sums.Count < all.Count)
        {
            var l = Instantiate(line, line.transform.parent);
            l.gameObject.SetActive(true);
            sums.Add(new Sum { line = l });
        }
        while (sums.Count > all.Count) { Destroy(sums[^1].line.gameObject); sums.RemoveAt(sums.Count - 1); }
        float step = Mathf.Min(lineWidth, width / Mathf.Max(1, all.Count));
        for (int i = 0; i < all.Count; i++)
        {
            var s = sums[i];
            int served = all[i].Sum(l => Mathf.Min(l.served, l.count)), count = all[i].Sum(l => l.count);
            changed |= s.icon != all[i].Key.icon || s.served != served || s.count != count;
            (s.icon, s.served, s.count) = (all[i].Key.icon, served, count);
            s.line.Show(s.icon, served, count);
            s.line.transform.localScale = Vector3.one * Mathf.Min(1, step / lineWidth * 1.05f);
            ((RectTransform)s.line.transform).anchoredPosition = first + Vector2.right * (head > 0 ? head + (i + .5f) * step : (i - (all.Count - 1) / 2f) * step);
        }
        if (changed) swing = 1;
        if (head <= 0) return;
        float needs = head + Mathf.Max(1, all.Count) * step + tail;
        if (wide == 0) rect.sizeDelta = new Vector2(needs, rect.sizeDelta.y);
        wide = needs;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (Leaving) stay -= dt;
        slide = Mathf.MoveTowards(slide, Leaving && stay < 0 ? 0 : 1, dt / .35f);
        height = Mathf.Lerp(height, Height, 1 - Mathf.Exp(-9 * dt));
        swing = Mathf.MoveTowards(swing, 0, dt / .7f);
        small = Mathf.Lerp(small, Scale, 1 - Mathf.Exp(-9 * dt));
        if (wide > 0) rect.sizeDelta = new Vector2(Mathf.Lerp(rect.sizeDelta.x, wide, 1 - Mathf.Exp(-14 * dt)), rect.sizeDelta.y);
        Place();
    }

    void Place()
    {
        float k = 1 - Mathf.Pow(1 - slide, 3);
        rect.anchoredPosition = new Vector2(Mathf.Lerp(rect.sizeDelta.x + 40, -24, k), -height);
        rect.localScale = Vector3.one * (small * (1 + .05f * Mathf.Sin(swing * Mathf.PI)));
    }
}
