using System.Collections.Generic;
using UnityEngine;

/// Something the restaurant uses up and has to buy again.
[CreateAssetMenu(menuName = "Restaurant/Supply")]
public class Supply : ScriptableObject
{
    public string displayName = "Cheese";
    public Sprite icon;
    [Tooltip("One pack, as it stands on a shelf.")]
    public GameObject pack;

    [Header("Buying")]
    [Tooltip("Portions in one pack.")]
    public int perPack = 20;
    [Tooltip("What one pack costs.")]
    public float price = 5;
    [Tooltip("Too big for the basket and for a box: a keg.")]
    public bool keg;
    [Tooltip("A drink in bottles: comes in a crate and goes into the fridges by the bar.")]
    public bool bottled;

    [Header("What uses it up")]
    public Ingredient[] ingredients = new Ingredient[0];
    [Tooltip("A whole drink made of this, such as beer.")]
    public Product drink;
    [Tooltip("How many pieces make a portion: two halves of a bun, eighteen fries.")]
    public int pieces = 1;
}

/// Some packs of one kind, on the way from the shop to the store room.
[System.Serializable]
public class Cargo
{
    public Supply supply;
    public int packs;

    public static void Add(List<Cargo> list, Supply s, int packs)
    {
        var c = list.Find(x => x.supply == s);
        if (c == null) list.Add(new Cargo { supply = s, packs = packs }); else c.packs += packs;
    }

    public static float Price(List<Cargo> list) { float sum = 0; foreach (var c in list) sum += c.supply.price * c.packs; return sum; }

    /// How many boxes full, crates of drinks and kegs this is.
    public static List<List<Cargo>> Parcels(List<Cargo> list, int perBox)
    {
        var parcels = new List<List<Cargo>>();
        foreach (bool bottled in new[] { true, false })
        {
            List<Cargo> box = null;
            int room = 0;
            foreach (var c in list)
                for (int i = 0; i < c.packs && c.supply.bottled == bottled; i++)
                {
                    if (c.supply.keg) { parcels.Add(new List<Cargo> { new Cargo { supply = c.supply, packs = 1 } }); continue; }
                    if (room == 0) { parcels.Insert(0, box = new List<Cargo>()); room = perBox; }
                    Add(box, c.supply, 1);
                    room--;
                }
        }
        return parcels;
    }
}