using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// All recipes the kitchen knows. A new dish is a new Recipe asset added to this list.
public class RecipeManager : MonoBehaviour
{
    public static RecipeManager Instance { get; private set; }

    public Recipe[] recipes;
    [Tooltip("This many orders in a row are all different.")]
    public int allDifferent = 8;

    readonly List<Recipe> last = new List<Recipe>();

    void Awake() => Instance = this;

    public Recipe For(Product product)
    {
        foreach (var r in recipes) if (r.result == product) return r;
        return null;
    }

    /// What one guest wants; null for things without a recipe, such as drinks.
    public Recipe ToOrder(Product product)
    {
        var book = For(product);
        if (!book || book.everything.Length == 0) return book;
        var r = book.MadeToOrder();
        for (int i = 0; i < 30 && last.Any(l => l.SameAs(r)); i++) { Destroy(r); r = book.MadeToOrder(); }
        last.Add(r);
        if (last.Count > allDifferent) last.RemoveAt(0);
        return r;
    }
}
