using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

public enum PrepStatus { Pending, InProgress, Ready, Delivered }

/// What one guest wants.
public class Order
{
    public class Line
    {
        public Order order;
        public Product product;
        /// Exactly how this guest wants it; empty for drinks.
        public Recipe recipe;
        public Recipe Recipe => recipe ? recipe : RecipeManager.Instance.For(product);
        public int count, served;
        /// Finished pieces that are waiting for this guest.
        public readonly List<Servable> ready = new List<Servable>();
        /// Who is making it at the moment: a player or the AI chef. Only OrderManager changes this.
        public Object worker;

        /// For one.
        public float Price => product.price >= 0 || !recipe ? Mathf.Max(0, product.price) : recipe.Price;

        public bool Done => served >= count;
        /// Pieces nobody has made yet.
        public int Unmade => count - served - ready.Count - toldReady;
        /// In the game of a friend, who only hears how many there are.
        public int toldReady;
        /// Follows from what is really there, so it can never get out of step with the food.
        public PrepStatus Status => Done ? PrepStatus.Delivered : Unmade <= 0 ? PrepStatus.Ready : worker ? PrepStatus.InProgress : PrepStatus.Pending;
        /// Drinks are made at the bar.
        public bool InKitchen => product.kind == Product.Kind.Food;
    }

    public int id;
    public CustomerController customer;
    public int table;
    public bool accepted;
    public float acceptedAt;
    public readonly List<Line> lines = new List<Line>();

    public float Total { get { float sum = 0; foreach (var l in lines) sum += l.Price * l.count; return sum; } }
    public bool Complete => lines.TrueForAll(l => l.Done);
    public Line Find(Product p) => lines.Find(l => l.product == p);
    public bool Wants(Product p) => Find(p) is { Done: false };
}

/// Makes up orders and keeps the accepted ones until everything has been served. Everybody who cooks, player or AI,
/// claims work here and reports finished food here; the order board, the pass and the guests only look.
public class OrderManager : MonoBehaviour
{
    [Serializable]
    public class MenuItem
    {
        public Product product;
        [Range(0, 1), Tooltip("How likely a guest is to want it.")]
        public float chance = .85f;
        public int most = 1;
    }

    public static OrderManager Instance { get; private set; }

    public MenuItem[] menu;
    [Tooltip("Nobody orders more drinks than this; there is no room for them on the table.")]
    public int mostDrinks = 2;
    [Range(0, 1), Tooltip("Somebody who comes with a friend has one thing to eat, and a drink only this often.")]
    public float coupleDrink = .5f;
    [Range(0, 1), Tooltip("How many guests want fish instead of a burger, as long as there is any.")]
    public float fishChance = .45f;

    readonly List<Order> active = new List<Order>();
    /// Finished food that nobody has ordered (any more). It goes to the next order that wants it.
    readonly List<Servable> spare = new List<Servable>();
    /// Accepted and not finished yet, oldest first.
    public IReadOnlyList<Order> Active => active;
    public event Action Changed;

    int lastId;

    /// At a guest of a co-op game: exactly the orders the host has.
    public void Mirror(List<Order> open)
    {
        active.Clear();
        active.AddRange(open);
        Changed?.Invoke();
    }

    void Awake() => Instance = this;

    public Order Create(CustomerController customer, int table, bool small = false)
    {
        var order = new Order { id = ++lastId, customer = customer, table = table };
        foreach (var m in menu)
            if (!m.product.fish && Random.value < m.chance) Add(m.product, Random.value < .75f ? 1 : Random.Range(1, m.most + 1));
        // fish comes instead of a burger, and one is enough
        var fish = Array.FindAll(menu, m => m.product.fish && StockManager.Left(m.product) > 0);
        if (fish.Length > 0 && Random.value < fishChance)
        {
            order.lines.RemoveAll(l => l.InKitchen && !l.product.fried);
            Add(fish[Random.Range(0, fish.Length)].product, 1);
        }
        var drinks = order.lines.FindAll(l => !l.InKitchen);
        int Count() { int n = 0; foreach (var l in drinks) n += l.count; return n; }
        while (Count() > mostDrinks)
        {
            var l = drinks[Random.Range(0, drinks.Count)];
            if (--l.count > 0) continue;
            drinks.Remove(l);
            order.lines.Remove(l);
        }
        if (small)
        {
            bool eats = order.lines.Exists(l => l.InKitchen), drinksToo = !eats || Random.value < coupleDrink;
            foreach (var l in order.lines) l.count = 1;
            OneOf(true);
            if (drinksToo) OneOf(false); else order.lines.RemoveAll(l => !l.InKitchen);
        }
        void OneOf(bool food)
        {
            var kind = order.lines.FindAll(l => l.InKitchen == food);
            if (kind.Count < 2) return;
            var keep = kind.Find(l => l.product.fish) ?? kind[Random.Range(0, kind.Count)];
            order.lines.RemoveAll(l => l.InKitchen == food && l != keep);
        }
        if (order.lines.Count == 0)
        {
            var left = Array.FindAll(menu, m => StockManager.Left(m.product) > 0);
            if (left.Length > 0) Add(left[Random.Range(0, left.Length)].product, 1);
            else        // nothing left at all: they will have to wait for the shopping
            {
                var bought = Array.FindAll(menu, m => !m.product.fish);
                Put(bought[Random.Range(0, bought.Length)].product, 1);
            }
        }
        return order;

        // only what there is enough of
        void Add(Product p, int count) { count = Mathf.Min(count, StockManager.Left(p)); if (count > 0) Put(p, count); }
        void Put(Product p, int count) => order.lines.Add(new Order.Line { order = order, product = p, count = count, recipe = RecipeManager.Instance.ToOrder(p) });
    }

    /// Something on the menu can still be made.
    public bool AnythingLeft => Array.Exists(menu, m => StockManager.Left(m.product) > 0);

    /// Returns false if it had been accepted already.
    public bool Accept(Order order)
    {
        if (order == null || order.accepted || active.Contains(order)) return false;
        order.accepted = true;
        order.acceptedAt = Time.time;
        active.Add(order);
        ShareOut();
        Changed?.Invoke();
        return true;
    }

    /// Somebody sits at another table now.
    public void Moved() => Changed?.Invoke();

    // ------------------------------------------------------------------ the kitchen
    /// Everything the kitchen has to make, oldest order first.
    public IEnumerable<Order.Line> Kitchen
    {
        get { foreach (var o in active) foreach (var l in o.lines) if (l.InKitchen) yield return l; }
    }

    /// Everything anybody has to make, drinks too.
    IEnumerable<Order.Line> Lines
    {
        get { foreach (var o in active) foreach (var l in o.lines) yield return l; }
    }

    /// How many of these nobody has made yet.
    public int Missing(Product p)
    {
        int n = 0;
        foreach (var l in Lines) if (l.product == p) n += Mathf.Max(0, l.Unmade);
        return n;
    }

    /// One cook can have a burger and a portion of fries on the go at the same time.
    public Order.Line TaskOf(Object who, bool fried = false)
    {
        foreach (var l in Kitchen) if (l.worker == who && l.Unmade > 0 && l.product.fried == fried && !l.product.fish) return l;
        return null;
    }

    /// The oldest order nobody is working on, reserved for this cook. Whoever already has one keeps it.
    public Order.Line Claim(Object who, bool fried = false)
    {
        var mine = TaskOf(who, fried);
        if (mine != null) return mine;
        foreach (var l in Kitchen)
        {
            if (l.worker || l.Unmade <= 0 || l.product.fried != fried || l.product.fish) continue;
            l.worker = who;
            Changed?.Invoke();
            return l;
        }
        return null;
    }

    /// Gives unfinished work back, for somebody else to take.
    public void Release(Object who)
    {
        bool any = false;
        foreach (var l in Kitchen) if (l.worker == who) { l.worker = null; any = true; }
        if (!any) return;
        ShareOut();
        Changed?.Invoke();
    }

    /// A finished dish: it belongs to the cook's own order, or else to the oldest one that still needs it.
    public Order.Line Prepared(Servable food, Order.Line task)
    {
        if (task != null && active.Contains(task.order) && task.product == food.product && task.Unmade > 0) Link(food, task);
        else { spare.Add(food); ShareOut(); }
        Changed?.Invoke();
        return food.For;
    }

    /// Something that was made for somebody else has to be exactly what this guest asked for.
    static bool Suits(Servable food, Order.Line l) => food.product == l.product && (!l.recipe || !food.Dish || l.recipe.SameAs(food.Dish.Layers));

    static void Link(Servable food, Order.Line line)
    {
        food.For = line;
        line.ready.Add(food);
        if (line.Unmade <= 0) line.worker = null;
    }

    /// Thrown away, dropped on the floor or eaten: the order has to be made again if it was still waiting for this.
    public void Gone(Servable food)
    {
        bool known = spare.Remove(food);
        if (food.For != null) { food.For.ready.Remove(food); food.For = null; known = true; ShareOut(); }
        if (known) Changed?.Invoke();
    }

    void ShareOut()
    {
        for (int i = spare.Count - 1; i >= 0; i--)
        {
            if (!spare[i]) { spare.RemoveAt(i); continue; }
            foreach (var l in Lines)
            {
                if (l.Unmade <= 0 || l.worker || !Suits(spare[i], l)) continue;     // somebody is already on it
                Link(spare[i], l);
                spare.RemoveAt(i);
                break;
            }
        }
    }

    void SetFree(Order.Line l, int keep)
    {
        while (l.ready.Count > keep)
        {
            var f = l.ready[l.ready.Count - 1];
            l.ready.RemoveAt(l.ready.Count - 1);
            if (!f) continue;
            f.For = null;
            spare.Add(f);
        }
    }

    // ------------------------------------------------------------------ the dining room
    /// Ticks off one piece, whoever it was made for. Returns false if this order has no use for it.
    public bool Deliver(Order order, Servable food)
    {
        if (!active.Contains(order) || !order.Wants(food.product)) return false;
        spare.Remove(food);
        if (food.For != null) { food.For.ready.Remove(food); food.For = null; }
        var line = order.Find(food.product);
        line.served++;
        SetFree(line, Mathf.Max(0, line.count - line.served));      // its own one is now for somebody else
        if (line.Unmade <= 0) line.worker = null;
        if (order.Complete) active.Remove(order);
        ShareOut();
        Changed?.Invoke();
        return true;
    }

    public void Remove(Order order)
    {
        if (!active.Remove(order)) return;
        foreach (var l in order.lines) { l.worker = null; SetFree(l, 0); }
        ShareOut();
        Changed?.Invoke();
    }

    /// Every guest who was waiting for food will have to be asked again.
    public void Clear()
    {
        var all = active.ToArray();
        foreach (var o in all) Remove(o);
        foreach (var o in all) o.customer.AskAgain();
    }
}
