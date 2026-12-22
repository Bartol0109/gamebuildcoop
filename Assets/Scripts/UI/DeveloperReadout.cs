using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// Numbers the player normally never sees. Each part is switched on and off in the developer tools.
public class DeveloperReadout : MonoBehaviour
{
    public GameObject board;
    public Text text;

    public bool Quality { get; set; }
    public bool Ingredients { get; set; }
    public bool Differences { get; set; }
    public bool Satisfaction { get; set; }
    public bool Results { get; set; }
    public bool Employees { get; set; }
    public bool Reservations { get; set; }
    public bool Stacks { get; set; }
    public bool Pass { get; set; }

    PlayerInteractor player;
    PattyRack rack;
    KitchenPass pass;
    Station[] stations;
    GuestRoom guests;
    float next;

    void Awake()
    {
        player = FindAnyObjectByType<PlayerInteractor>();
        guests = FindAnyObjectByType<GuestRoom>();
        rack = FindAnyObjectByType<PattyRack>();
        pass = FindAnyObjectByType<KitchenPass>();
        stations = FindObjectsByType<Station>(FindObjectsInactive.Exclude);
        board.SetActive(false);
    }

    /// The burger in hand, the one being stacked, or the nearest one.
    (string where, Recipe recipe, System.Collections.Generic.IReadOnlyList<DishLayer> layers, float age) Burger()
    {
        if (player.InHand && player.InHand.TryGetComponent(out Dish mine)) return ("in hand", mine.recipe, mine.Layers, Time.time - mine.GetComponent<Servable>().ReadyAt);
        if (Station.Active is AssemblyStation a && a.Stack.Count > 0) return ("being made", a.recipe, a.Layers, 0);
        Dish best = null;
        float near = 4;
        foreach (var d in FindObjectsByType<Dish>(FindObjectsInactive.Exclude))
        {
            float m = Vector3.Distance(d.transform.position, player.Eye);
            if (m < near) { near = m; best = d; }
        }
        return best ? ("nearest", best.recipe, best.Layers, Time.time - best.GetComponent<Servable>().ReadyAt) : ("", null, null, 0);
    }

    void Update()
    {
        bool any = DeveloperTools.Available && (Quality || Ingredients || Differences || Satisfaction || Results || Employees || Reservations || Stacks || Pass);
        if (board.activeSelf != any) board.SetActive(any);
        if (!any || (next -= Time.unscaledDeltaTime) > 0) return;
        next = .2f;
        var s = new StringBuilder();
        if (Employees)
            foreach (var e in StaffManager.Instance.Employees)
            {
                s.AppendLine($"<b>AI {PlayerRoles.Name(e.Role).ToUpperInvariant()}</b>");
                s.AppendLine(!e.isActiveAndEnabled ? "Not here" : $"{Words(e.Doing)}{(e.OnDuty ? "" : " (off duty)")}\nHolding: {(e.Holding ? e.Holding.displayName : "-")}{(e is ChefAI { Task: { } task } ? "   Order: #" + task.order.id : "")}");
            }
        if (Reservations)
        {
            s.AppendLine("<b>WORKSTATIONS</b>");
            foreach (var w in stations) s.AppendLine($"{w.name}: {(w.User ? w.User.name : "free")}");
            foreach (var l in OrderManager.Instance.Kitchen) if (l.worker) s.AppendLine($"Order #{l.order.id}: {l.worker.name}");
        }
        if (Stacks)
        {
            s.AppendLine($"<b>PATTY STACKS</b>  {rack.Count} / {rack.Capacity}");
            s.AppendLine(string.Join("   ", Enumerable.Range(0, rack.places.Length).Select(i => $"{(char)('A' + i)}: {rack.Height(i)} / {rack.perPlace}")));
        }
        if (Pass) s.AppendLine($"<b>KITCHEN PASS</b>  {pass.Taken} / {pass.capacity}");
        if (Quality || Ingredients || Differences)
        {
            var (where, recipe, layers, age) = Burger();
            if (!recipe) s.AppendLine("No burger nearby");
            else
            {
                var r = FoodManager.Instance.quality.Evaluate(recipe, layers, age);
                s.AppendLine($"<b>BURGER</b> ({where})");
                if (Quality) s.AppendLine($"Quality {r.score:0} / 100  {r.grade}");
                if (Ingredients) for (int i = r.ingredients.Count - 1; i >= 0; i--) s.AppendLine("  " + r.ingredients[i]);
                if (Differences) s.AppendLine(r.issues.Count == 0 ? "Just like the recipe" : string.Join("\n", r.issues.Select(i => $"-{i.penalty:0}  {i}")));
            }
        }
        if (Satisfaction)
        {
            s.AppendLine("<b>CUSTOMERS</b>");
            var r = RestaurantReputation.Instance;
            s.AppendLine($"Reputation {r.Score:0.0}   happy {r.Happy}, neutral {r.Neutral}, angry {r.Angry}, walked out {r.WalkedOut}\nGuests {guests.ActiveCount} / {RestaurantManager.Instance.MaxCustomers}");
            foreach (var c in guests.Customers) s.AppendLine($"#{c.Id} {c.name}  {c.Satisfaction:0} {c.Feeling}  {c.State}\n   {c.LastImpression}");
        }
        if (Results)
        {
            s.AppendLine("<b>COMPLETED ORDERS</b>");
            var all = OrderHistory.Instance.Records;
            if (all.Count == 0) s.AppendLine("None yet");
            for (int i = all.Count - 1; i >= Mathf.Max(0, all.Count - 4); i--)
            {
                var o = all[i];
                s.AppendLine($"#{o.orderId} {o.customer}, table {o.table}: {o.result}\n   bill {o.bill:0.00}, tip {o.tip:0.00}, paid {o.paid:0.00}\n   food {o.foodQuality:0}, happy {o.satisfaction:0}, waited {o.secondsToOrder:0}+{o.secondsToComplete:0}s");
                foreach (var d in o.delivered) if (d.problems.Count > 0) s.AppendLine("   " + string.Join(", ", d.problems));
            }
        }
        text.text = s.ToString().TrimEnd();
        var rect = (RectTransform)board.transform;
        // at a station the stacks are bottom right, and the top left is empty
        bool atStation = Station.Active;
        rect.anchorMin = rect.anchorMax = rect.pivot = atStation ? new Vector2(0, 1) : new Vector2(1, 0);
        rect.anchoredPosition = atStation ? new Vector2(24, -16) : new Vector2(-24, 112);
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, text.preferredHeight + 40);
    }

    /// WalkingToCookingStation -> Walking To Cooking Station
    static string Words(string name) => System.Text.RegularExpressions.Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
}
