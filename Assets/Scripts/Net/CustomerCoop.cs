using System.IO;
using System.Linq;
using UnityEngine;

/// What the other players know about a guest: what they are waiting for, their mood and their order. The host tells it; a friend can greet
/// them and take their order, and asks the host to do it.
public partial class CustomerController
{
    string toldStatus = "";
    Feeling toldFeeling = Feeling.Neutral;
    bool toldGreet;

    public void Tell(BinaryWriter w)
    {
        bool here = isActiveAndEnabled && State != CustomerState.Despawned;
        w.Write(here);
        if (!here) return;
        w.Write((byte)State);
        w.Write(Id);
        w.Write((byte)Feeling);
        w.Write(CanGreet);
        w.Write(StatusText);
        w.Write(Order != null);
        if (Order == null) return;
        w.Write(Order.id);
        w.Write((byte)Order.table);
        w.Write(Order.accepted);
        w.Write(Order.acceptedAt);
        w.Write((byte)Order.lines.Count);
        var menu = OrderManager.Instance.menu;
        foreach (var l in Order.lines)
        {
            w.Write((byte)System.Array.FindIndex(menu, m => m.product == l.product));
            w.Write((byte)l.count);
            w.Write((byte)l.served);
            w.Write((byte)l.ready.Count);
            w.Write(l.worker != null);
            var steps = l.recipe && l.recipe.steps != null ? l.recipe.steps : new Ingredient[0];
            w.Write((byte)steps.Length);
            foreach (var i in steps) w.Write(i ? i.name : "");
        }
    }

    public void Told(BinaryReader r)
    {
        bool here = r.ReadBoolean();
        if (enabled != here) enabled = here;
        if (!here)
        {
            Order = null;
            toldStatus = "";
            toldGreet = false;
            Set(CustomerState.Despawned);
            return;
        }
        var state = (CustomerState)r.ReadByte();
        if (state != State) Set(state);
        Id = r.ReadInt32();
        toldFeeling = (Feeling)r.ReadByte();
        toldGreet = r.ReadBoolean();
        toldStatus = r.ReadString();
        if (!r.ReadBoolean()) { Order = null; return; }
        int id = r.ReadInt32();
        // the same order stays the same thing, because the tickets and the window hold on to it
        bool known = Order != null && Order.id == id;
        if (!known) Order = new Order { id = id, customer = this };
        Order.table = r.ReadByte();
        Order.accepted = r.ReadBoolean();
        Order.acceptedAt = r.ReadSingle();
        int n = r.ReadByte();
        for (int i = 0; i < n; i++)
        {
            var product = OrderManager.Instance.menu[r.ReadByte()].product;
            int count = r.ReadByte(), served = r.ReadByte(), ready = r.ReadByte();
            bool busy = r.ReadBoolean();
            var steps = new string[r.ReadByte()];
            for (int k = 0; k < steps.Length; k++) steps[k] = r.ReadString();
            var line = Order.Find(product);
            if (line == null) Order.lines.Add(line = new Order.Line { order = Order, product = product, recipe = steps.Length > 0 ? MadeAgain(product, steps.ToList()) : null });
            (line.count, line.served, line.toldReady, line.worker) = (count, served, ready, busy ? OrderManager.Instance : null);
        }
    }

    /// A friend is talking to them, so they don't walk out in the middle of it.
    public void Attend(Vector3 eye)
    {
        fuse = Mathf.Max(fuse, 9);
        Body.LookAt(eye, 3);
    }

    /// The same as Interact, in somebody else's restaurant.
    void AskHost(PlayerInteractor p)
    {
        if (toldGreet)
        {
            toldGreet = false;       // until the host says otherwise
            Coop.Ask(Coop.Wish.Greet, this);
            GameAudio.Play(Sfx.Accept);
            return;
        }
        if (CanOrder) Coop.Ask(Coop.Wish.Attend, this);
        GameUI.Instance.ShowOrder(Order);
    }
}
