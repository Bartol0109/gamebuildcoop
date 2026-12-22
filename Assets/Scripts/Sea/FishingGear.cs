using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// What the player has for fishing: which rods, and how much of each bait. It sits on the bait and tackle shop of the little island.
/// Also what he has caught and not handed over yet. Catching itself is in Fishing.
public class FishingGear : MonoBehaviour
{
    public static FishingGear Instance { get; private set; }

    public Shopkeeper keeper;
    [Tooltip("Everything the shop sells. The rods go from the simplest to the best.")]
    public TackleItem[] goods;

    [Tooltip("Every fish there is, two for each bait.")]
    public FishSpecies[] species;

    readonly HashSet<string> rods = new HashSet<string>();
    readonly Dictionary<string, int> baits = new Dictionary<string, int>(), fish = new Dictionary<string, int>();

    public IEnumerable<string> Rods => rods;
    public IEnumerable<KeyValuePair<string, int>> Baits => baits;
    public TackleItem BestRod => goods.LastOrDefault(g => g.rod && rods.Contains(g.id));

    // ------------------------------------------------------------------ the catch
    public IEnumerable<KeyValuePair<string, int>> Fish => fish;
    public int CatchCount => fish.Values.Sum();
    public int Catch(FishSpecies s) => fish.TryGetValue(s.name, out int n) ? n : 0;
    public void AddCatch(FishSpecies s, int n = 1)
    {
        fish[s.name] = Catch(s) + n;
        CoopCast.Fished(CoopCast.Fishy.Fish, s.name);
    }

    /// Hands over all of this kind.
    public int TakeCatch(FishSpecies s)
    {
        int n = Catch(s);
        fish.Remove(s.name);
        return n;
    }

    // ------------------------------------------------------------------ rods and bait
    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }

    public bool Has(string rod) => rods.Contains(rod);
    public int Bait(string id) => baits.TryGetValue(id, out int n) ? n : 0;

    public void Add(TackleItem item)
    {
        if (item.rod) { rods.Add(item.id); item.ShowSold(); }
        else baits[item.id] = Bait(item.id) + item.pieces;
    }

    /// One piece goes on the hook. False when there is none left.
    public bool UseBait(string id)
    {
        if (Bait(id) <= 0) return false;
        baits[id]--;
        CoopCast.Fished(CoopCast.Fishy.Bait, id);
        return true;
    }

    /// In the game of a friend: exactly what the host has.
    public void Told(IEnumerable<string> hasRods, List<SaveGame.Stock> hasBaits, List<SaveGame.Stock> hasFish)
    {
        baits.Clear();
        fish.Clear();
        Restore(hasRods.Where(r => !rods.Contains(r)).ToList(), hasBaits, hasFish);
    }

    public void Restore(IEnumerable<string> savedRods, IEnumerable<SaveGame.Stock> savedBaits, IEnumerable<SaveGame.Stock> savedFish)
    {
        foreach (var id in savedRods) if (goods.FirstOrDefault(g => g.rod && g.id == id) is { } rod && rod) Add(rod);
        foreach (var b in savedBaits) baits[b.supply] = Mathf.Max(0, b.pieces);
        foreach (var f in savedFish) if (f.pieces > 0 && species.Any(s => s.name == f.supply)) fish[f.supply] = f.pieces;
    }
}
