using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// The window in which an order is taken, and later looked at again.
[RequireComponent(typeof(UIPanel))]
public class OrderPanel : MonoBehaviour
{
    public Text title, subtitle, total;
    public OrderLine line;
    public float lineHeight = 120;
    public Button accept, close;
    [Tooltip("The window is only as high as the order needs: these move towards its middle.")]
    public RectTransform board;
    public RectTransform[] upper, lower;

    public bool IsOpen => panel && panel.IsOpen;
    public Order Shown { get; private set; }

    UIPanel panel;
    bool taken;
    float saved;
    readonly List<OrderLine> lines = new List<OrderLine>();

    void Awake()
    {
        panel = GetComponent<UIPanel>();
        line.gameObject.SetActive(false);
        accept.onClick.AddListener(Accept);
        close.onClick.AddListener(Close);
    }

    void OnDestroy() => PlayControl.Release(this);

    public void Show(Order order)
    {
        if (order == null || IsOpen) return;
        Shown = order;
        taken = order.accepted;
        gameObject.SetActive(true);
        panel.Show(true);
        title.text = $"TABLE {order.table}";
        subtitle.text = order.accepted ? "Waiting for:" : "I would like:";
        total.text = RestaurantEconomy.Text(order.Total);
        foreach (var l in lines) Destroy(l.gameObject);
        lines.Clear();
        float less = lineHeight * Mathf.Max(0, 3 - order.lines.Count) - saved;
        saved += less;
        board.sizeDelta += Vector2.down * less;
        foreach (var r in upper) r.anchoredPosition += Vector2.down * (less / 2);
        foreach (var r in lower) r.anchoredPosition += Vector2.up * (less / 2);
        float size = Mathf.Min(1, 3f / order.lines.Count);      // there is room for three, more of them get smaller
        for (int i = 0; i < order.lines.Count; i++)
        {
            var l = Instantiate(line, line.transform.parent);
            l.gameObject.SetActive(true);
            l.transform.localScale = Vector3.one * size;
            ((RectTransform)l.transform).anchoredPosition += Vector2.down * (i * lineHeight * size - (1 - size) * lineHeight / 2);
            l.Show(order.lines[i], order.accepted);
            lines.Add(l);
        }
        accept.gameObject.SetActive(!order.accepted);
        var c = (RectTransform)close.transform;
        c.anchoredPosition = new Vector2(order.accepted ? 0 : -((RectTransform)accept.transform).anchoredPosition.x, c.anchoredPosition.y);
        PlayControl.Hold(this);
        GameAudio.Play(Sfx.Pick);
    }

    /// Somebody else was quicker, or the guest has gone.
    void Update()
    {
        if (IsOpen && Coop.Active && (Shown.accepted != taken || !Shown.customer || Shown.customer.Order != Shown)) Close();
    }

    void Accept()
    {
        if (!IsOpen) return;
        Shown.customer.Accept();
        Close();
    }

    public void Close()
    {
        if (!IsOpen) return;
        panel.Show(false);
        PlayControl.Release(this);
    }
}
