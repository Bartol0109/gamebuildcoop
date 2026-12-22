using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// What a dish should be made of, from the bottom up. Nothing forces the cook to follow it.
[CreateAssetMenu(menuName = "Restaurant/Recipe")]
public class Recipe : ScriptableObject
{
    public Product result;
    public Ingredient[] steps;

    [Header("Every guest wants it differently")]
    [Tooltip("Everything that can be in it, from the bottom up. The first, the last and the meat always are. Empty = always the same.")]
    public Ingredient[] everything = new Ingredient[0];
    [Range(0, 1), Tooltip("How likely a guest wants each of the rest.")]
    public float chance = .55f;
    [Range(0, 1), Tooltip("How likely they want two patties.")]
    public float twoPatties = .12f;
    [Tooltip("Every second helping of an ingredient costs this, whatever it is.")]
    public float extraPrice = 1;

    /// All ingredients with their own price, anything that is in it again as an extra.
    public float Price => steps.Distinct().Sum(i => Mathf.Max(0, i.price)) + (steps.Length - steps.Distinct().Count()) * extraPrice;

    /// What is between the buns.
    public IEnumerable<Ingredient> Filling => steps.Skip(1).Take(Mathf.Max(0, steps.Length - 2));

    /// Is this the right ingredient for that layer?
    public bool Fits(Ingredient ingredient, int layer) => layer < steps.Length && ingredient == steps[layer];

    public bool SameAs(IReadOnlyList<DishLayer> layers) => layers.Count == steps.Length && !steps.Where((s, i) => layers[i].ingredient != s).Any();
    public bool SameAs(Recipe other) => steps.SequenceEqual(other.steps);

    /// The meat and the bread are never left out.
    public bool Always(Ingredient i) => i.needsCooking || everything.Length > 0 && (i == everything[0] || i == everything[everything.Length - 1]);

    /// The wish of one guest: a recipe of its own, with at least one extra. Nobody asks for what has run out.
    public Recipe MadeToOrder()
    {
        var r = CreateInstance<Recipe>();
        r.name = name + " (to order)";
        r.result = result;
        r.extraPrice = extraPrice;
        var extras = everything.Where(i => !Always(i) && StockManager.Offers(i)).ToList();
        var wanted = extras.Where(_ => Random.value < chance).ToList();
        if (wanted.Count == 0 && extras.Count > 0) wanted.Add(extras[Random.Range(0, extras.Count)]);
        var list = new List<Ingredient>();
        foreach (var i in everything)
        {
            if (!Always(i) && !wanted.Contains(i)) continue;
            list.Add(i);
            if (i.needsCooking && Random.value < twoPatties && StockManager.Offers(i, 2)) list.Add(i);
        }
        r.steps = list.ToArray();
        return r;
    }

    /// The dish as it should be, with the meat just done.
    public List<DishLayer> ByTheBook()
    {
        var list = new List<DishLayer>();
        foreach (var s in steps) list.Add(new DishLayer { ingredient = s, heat = s.cooking ? s.cooking.cookedAt + 1 : 0, yaw = Random.Range(-12f, 12f) });
        return list;
    }
}
