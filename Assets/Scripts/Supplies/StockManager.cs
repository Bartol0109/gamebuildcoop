using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// How much of everything is left in the restaurant. Whoever takes something out of a box, player or AI, takes it from here.
/// Counts in pieces, so half a bun or a single fry is never lost.
[DefaultExecutionOrder(-50)]
public class StockManager : MonoBehaviour
{
    public static StockManager Instance { get; private set; }

    public Supply[] supplies = new Supply[0];
    [Tooltip("Portions of everything on the first day.")]
    public int start = 100;
    [Tooltip("From here on there is a warning.")]
    public int low = 15;

    public event Action Changed;

    readonly Dictionary<Supply, int> pieces = new Dictionary<Supply, int>();
    readonly Dictionary<ScriptableObject, Supply> source = new Dictionary<ScriptableObject, Supply>();
    readonly HashSet<Supply> warned = new HashSet<Supply>(), empty = new HashSet<Supply>();

    void Awake()
    {
        Instance = this;
        foreach (var s in supplies)
        {
            pieces[s] = start * s.pieces;
            foreach (var i in s.ingredients) source[i] = s;
            if (s.drink) source[s.drink] = s;
        }
    }

    /// Something that isn't on the list above, such as fish. Nobody warns when there is none, unless it can be bought like everything else.
    public void AddKind(Supply s, int portions = 0, bool bought = false)
    {
        if (pieces.ContainsKey(s)) return;
        pieces[s] = portions * s.pieces;
        foreach (var i in s.ingredients) source[i] = s;
        if (s.drink) source[s.drink] = s;
        if (bought) supplies = supplies.Append(s).ToArray();
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ asking and taking; what isn't in the list never runs out
    public static Supply Of(ScriptableObject what) => Instance && what && Instance.source.TryGetValue(what, out var s) ? s : null;

    public static bool Has(Supply s, int n = 1) => !Instance || !s || Instance.pieces[s] >= n;
    public static bool Has(ScriptableObject what, int n = 1) => Has(Of(what), n);

    public int Portions(Supply s) => pieces[s] / s.pieces;
    /// Running out, or gone.
    public bool IsLow(Supply s) => Portions(s) <= low;

    /// Takes that many pieces. False, and nothing is taken, if there aren't enough.
    public static bool Use(Supply s, int n = 1)
    {
        if (!Instance || !s) return true;
        if (Instance.pieces[s] < n) return false;
        Instance.Set(s, Instance.pieces[s] - n);
        return true;
    }
    public static bool Use(ScriptableObject what, int n = 1) => Use(Of(what), n);

    /// It wasn't needed after all.
    public static void Return(ScriptableObject what, int n = 1) { if (Of(what) is { } s && s) Instance.Set(s, Instance.pieces[s] + n); }

    public void Add(Supply s, int packs) => Set(s, pieces[s] + packs * s.perPack * s.pieces);
    public void AddPortions(Supply s, int portions) { if (s && portions > 0 && pieces.ContainsKey(s)) Set(s, pieces[s] + portions * s.pieces); }

    void Set(Supply s, int n)
    {
        pieces[s] = n;
        if (Array.IndexOf(supplies, s) < 0) { Changed?.Invoke(); return; }
        int left = Portions(s);
        if (left > low) warned.Remove(s); else if (warned.Add(s) && left > 0) Warn($"Running low: {s.displayName}, {left} left", Sfx.Bell);
        if (left > 0) empty.Remove(s); else if (empty.Add(s)) Warn($"{s.displayName}: nothing left! Buy some more", Sfx.No);
        Changed?.Invoke();
    }

    // ------------------------------------------------------------------ saving
    public IReadOnlyDictionary<Supply, int> Pieces => pieces;

    /// Without warnings; what doesn't exist any more is left out.
    public void Restore(string supply, int n)
    {
        var s = pieces.Keys.FirstOrDefault(x => x.name == supply);
        if (!s) return;
        pieces[s] = n;
        if (IsLow(s)) warned.Add(s);
        if (Portions(s) <= 0) empty.Add(s);
        Changed?.Invoke();
    }

    /// In the game of a friend: exactly what the host has.
    public void Told(string supply, int n)
    {
        foreach (var s in pieces.Keys) if (s.name == supply) { if (pieces[s] != n) { pieces[s] = n; Changed?.Invoke(); } return; }
    }

    static void Warn(string words, Sfx sound) => Coop.SayToAll(words, sound);

    /// How many pieces are there; a lot of whatever never runs out.
    public static int Count(ScriptableObject what) => Of(what) is { } s && s ? Instance.pieces[s] : 9999;

    /// For testing.
    public void SetAll(int portions) { foreach (var s in supplies) Set(s, portions * s.pieces); }

    // ------------------------------------------------------------------ what can still be sold
    /// Pieces nobody who is here has ordered yet.
    int Free(Supply s)
    {
        int n = pieces[s] + KegBay.ConnectedPours(s) * s.pieces;
        var room = RestaurantManager.Instance ? RestaurantManager.Instance.guests : null;
        if (!room) return n;
        foreach (var c in room.Customers)
        {
            if (c.Order == null || c.State == CustomerState.LeavingRestaurant) continue;
            foreach (var l in c.Order.lines) if (l.Unmade > 0) n -= l.Unmade * Needs(l.product, l.Recipe ? l.Recipe.steps : null, s);
        }
        return n;
    }

    static int Needs(Product p, Ingredient[] steps, Supply s)
    {
        if (s.drink) return s.drink == p ? s.pieces : 0;
        int n = 0;
        if (steps != null) foreach (var i in steps) if (Array.IndexOf(s.ingredients, i) >= 0) n += i.fried ? s.pieces : 1;
        return n;
    }

    static Ingredient[] Essential(Recipe book) => !book ? null : book.everything.Length == 0 ? book.steps : book.everything.Where(book.Always).ToArray();

    /// How many more of these can be promised. A burger needs a bun and meat, anything else in it is extra.
    public static int Left(Product p)
    {
        if (!Instance) return 99;
        var steps = Essential(RecipeManager.Instance.For(p));
        int most = 99;
        foreach (var s in Instance.pieces.Keys) { int n = Needs(p, steps, s); if (n > 0) most = Mathf.Min(most, Mathf.Max(0, Instance.Free(s)) / n); }
        return most;
    }

    /// A guest may ask for this extra.
    public static bool Offers(Ingredient i, int n = 1) => Of(i) is not { } s || !s || Instance.Free(s) >= n;

    /// Is there a bun for this burger? The meat may be on the grill already, so that is another question.
    public static bool HasBun(Recipe r)
    {
        if (!Instance || !r) return true;
        var bread = r.steps.Where(i => !i.needsCooking && RecipeManager.Instance.For(r.result).Always(i)).ToArray();
        foreach (var s in Instance.supplies) if (Instance.pieces[s] < Needs(r.result, bread, s)) return false;
        return true;
    }
}