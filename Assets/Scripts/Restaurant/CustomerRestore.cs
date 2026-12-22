using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// A guest in the restaurant as the save file keeps them: where they sit and what they ordered.
/// Whatever was already on their table is counted as eaten and paid for at the end.
public partial class CustomerController
{
    [Serializable]
    public class Saved
    {
        public string who, friend;
        public CustomerState state;
        public Vector3 at, seat;
        public bool seated, invited, accepted, angry;
        public float waited;
        public List<SavedLine> lines = new List<SavedLine>();
    }

    [Serializable]
    public class SavedLine
    {
        public string product;
        public int count, served;
        public List<string> steps = new List<string>();
    }

    /// Paid with the bill: what was served before the game was loaded, and isn't on the table any more.
    float earlier;

    /// Null for those on their way out.
    public Saved Save()
    {
        if (State is CustomerState.Despawned or CustomerState.StandingUp or CustomerState.LeavingRestaurant) return null;
        var s = new Saved
        {
            who = name, friend = Friend ? Friend.name : "", state = State, at = Body.Outdoors, invited = invited,
            seated = Body.Seat && State >= CustomerState.WalkingToSeat, angry = Feeling == Feeling.Angry,
            accepted = Order != null && Order.accepted, waited = satAt < 0 ? 0 : Time.time - satAt,
        };
        if (s.seated) s.seat = Body.Seat.Point(0, 0);
        if (Order != null)
            foreach (var l in Order.lines)
            {
                var line = new SavedLine { product = l.product.name, count = l.count, served = l.served };
                if (l.recipe && l.recipe.steps != null) line.steps.AddRange(l.recipe.steps.Select(i => i ? i.name : ""));
                s.lines.Add(line);
            }
        return s;
    }

    /// Back where they were. Somebody who had no chair yet comes in from there again.
    public void Resume(Saved s, Seat seat)
    {
        Body.Halt();
        Spawn(s.at, s.invited, keepPose: seat);
        earlier = 0;
        if (!seat) return;
        Body.SitNow(seat);
        satAt = Time.time - s.waited;
        Order = Rebuild(s, seat.number);
        if (!s.accepted || Order.lines.Count == 0) Set(CustomerState.WaitingToOrder);
        else
        {
            OrderManager.Instance.Accept(Order);
            orderedAt = Time.time;
            foreach (var l in Order.lines) earlier += l.Price * l.served;
            pause = -1;
            wave = 2;
            Set(Order.Complete ? CustomerState.Eating : CustomerState.WaitingForFood);
        }
        if (s.angry) { mood.ForceAngry("still waiting"); felt = Feeling.Angry; Body.Feel(Feeling.Angry); }
    }

    Order Rebuild(Saved s, int table)
    {
        var order = OrderManager.Instance.Create(this, table, s.friend != "");
        if (s.lines.Count == 0) return order;
        var menu = OrderManager.Instance.menu.Select(m => m.product).Where(p => p).ToList();
        order.lines.Clear();
        foreach (var saved in s.lines)
        {
            var product = menu.FirstOrDefault(p => p.name == saved.product);
            if (!product) continue;
            order.lines.Add(new Order.Line { order = order, product = product, count = saved.count, served = Mathf.Min(saved.served, saved.count), recipe = MadeAgain(product, saved.steps) });
        }
        if (order.lines.Count == 0) order = OrderManager.Instance.Create(this, table, Friend);
        return order;
    }

    /// The same burger as before, layer by layer.
    public static Recipe MadeAgain(Product product, List<string> steps)
    {
        var book = RecipeManager.Instance.For(product);
        if (!book || book.everything.Length == 0 || steps.Count == 0) return RecipeManager.Instance.ToOrder(product);
        var known = book.everything.Concat(book.steps).Where(i => i).GroupBy(i => i.name).ToDictionary(g => g.Key, g => g.First());
        if (steps.Any(n => !known.ContainsKey(n))) return RecipeManager.Instance.ToOrder(product);
        var r = Instantiate(book);
        r.steps = steps.Select(n => known[n]).ToArray();
        return r;
    }
}
