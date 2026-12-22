using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// The shopping list on the left: what is running out, the worst first. Nothing is shown while there is enough.
public class StockHud : MonoBehaviour
{
    [System.Serializable]
    public class Row { public CanvasGroup group; public Image icon, badge; public Text left; }

    public Row[] rows = new Row[0];
    public Text more;
    public Color fine = new Color(.36f, .2f, .13f), gone = new Color(.85f, .24f, .17f);

    readonly Dictionary<Supply, float> news = new Dictionary<Supply, float>();
    readonly Dictionary<Supply, int> seen = new Dictionary<Supply, int>();
    readonly Supply[] shown = new Supply[16];

    public int Count { get; private set; }

    void Start()
    {
        StockManager.Instance.Changed += Refresh;
        Refresh();
    }

    void OnDestroy() { if (StockManager.Instance) StockManager.Instance.Changed -= Refresh; }

    void Refresh()
    {
        var stock = StockManager.Instance;
        var low = stock.supplies.Where(stock.IsLow).OrderBy(stock.Portions).ToList();
        Count = low.Count;
        for (int i = 0; i < rows.Length; i++)
        {
            var s = shown[i] = i < low.Count ? low[i] : null;
            rows[i].group.gameObject.SetActive(s);
            if (!s) continue;
            int left = stock.Portions(s);
            if (!seen.TryGetValue(s, out int old) || (old > 0) != (left > 0)) news[s] = Time.unscaledTime;
            seen[s] = left;
            rows[i].icon.sprite = s.icon;
            rows[i].left.text = left.ToString();
            rows[i].badge.color = left == 0 ? gone : fine;
        }
        foreach (var s in seen.Keys.Where(k => !low.Contains(k)).ToList()) seen.Remove(s);
        more.text = low.Count > rows.Length ? $"+{low.Count - rows.Length}" : "";
    }

    /// A new one swells for a moment, so that it is noticed.
    void Update()
    {
        for (int i = 0; i < rows.Length; i++)
        {
            if (!shown[i]) continue;
            float age = news.TryGetValue(shown[i], out float at) ? Time.unscaledTime - at : 9;
            rows[i].group.transform.localScale = Vector3.one * (1 + .12f * Mathf.Max(0, 1 - age / 1.2f) * Mathf.Abs(Mathf.Sin(age * 9)));
        }
    }
}