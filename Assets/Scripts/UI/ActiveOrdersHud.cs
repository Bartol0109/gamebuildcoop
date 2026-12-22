using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Keeps one ticket on the screen for every table that is waiting for something, however many guests sit at it.
public class ActiveOrdersHud : MonoBehaviour
{
    public OrderTicket ticket;
    public float spacing = 106;
    [Tooltip("Room for the clock above the tickets.")]
    public float top = 92;
    [Tooltip("What stays free below them.")]
    public float bottom = 40;
    [Tooltip("They never get smaller than this.")]
    public float smallest = .55f;

    float scale = 1;
    readonly List<OrderTicket> tickets = new List<OrderTicket>();
    public int Count => tickets.Count;
    public IReadOnlyList<OrderTicket> Tickets => tickets;

    void Start()
    {
        ticket.gameObject.SetActive(false);
        OrderManager.Instance.Changed += Refresh;
        Refresh();
    }

    void OnDestroy() { if (OrderManager.Instance) OrderManager.Instance.Changed -= Refresh; }

    void Refresh()
    {
        var active = OrderManager.Instance.Active;
        foreach (var t in tickets) t.Refresh(active);
        foreach (var o in active)
        {
            var t = tickets.FirstOrDefault(q => q.Table == o.table && !q.Leaving);
            if (!t)
            {
                t = Instantiate(ticket, ticket.transform.parent);
                t.gameObject.SetActive(true);
                t.Set(o.table, top + tickets.Count * spacing * scale);
                tickets.Add(t);
            }
            t.Add(o);
        }
    }

    void Update()
    {
        for (int i = tickets.Count - 1; i >= 0; i--)
            if (tickets[i].Gone) { Destroy(tickets[i].gameObject); tickets.RemoveAt(i); }
        // with many tables they get smaller, so that all of them stay on the screen
        float room = ((RectTransform)transform).rect.height - top - bottom;
        scale = Mathf.Clamp(room / Mathf.Max(1, tickets.Count * spacing), smallest, 1);
        for (int i = 0; i < tickets.Count; i++)
        {
            tickets[i].Height = top + i * spacing * scale;
            tickets[i].Scale = scale;
        }
    }
}
