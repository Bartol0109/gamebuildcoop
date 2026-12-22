using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum FoodGrade { Terrible, Poor, Average, Good, Excellent }
public enum FoodProblem { Missing, Extra, WrongOrder, RawMeat, UndercookedMeat, OvercookedMeat, BurntMeat, Cold, Greasy }

/// One thing that is wrong with the food.
public class FoodIssue
{
    public FoodProblem problem;
    public Ingredient ingredient;
    public int count = 1;
    public float penalty;

    public override string ToString()
    {
        string many = count > 1 ? $" x{count}" : "", what = ingredient && ingredient.fried ? "fries" : ingredient && ingredient.IsFish ? "fish" : "meat";
        return problem switch
        {
            FoodProblem.Missing => $"Missing {ingredient.displayName}{many}",
            FoodProblem.Extra => $"Extra {ingredient.displayName}{many}",
            FoodProblem.WrongOrder => $"Wrong order ({count} out of place)",
            FoodProblem.RawMeat => $"Raw {what}{many}",
            FoodProblem.UndercookedMeat => $"Undercooked {what}{many}",
            FoodProblem.OvercookedMeat => $"Overcooked {what}{many}",
            FoodProblem.BurntMeat => $"Burnt {what}{many}",
            FoodProblem.Greasy => $"Greasy {what}",
            _ => "Gone cold",
        };
    }
}

/// The verdict on one piece of food.
public class FoodReport
{
    public Product product;
    public float score;
    public FoodGrade grade;
    public readonly List<FoodIssue> issues = new List<FoodIssue>();
    public readonly List<string> ingredients = new List<string>();

    public FoodIssue Find(FoodProblem p) => issues.Find(i => i.problem == p);
    /// The most serious one, or null.
    public FoodIssue Worst => issues.Count == 0 ? null : issues.OrderByDescending(i => i.penalty).First();
}

/// Compares what was really made with what the recipe says. All penalties and limits are set here;
/// how much a missing ingredient costs is set on the ingredient.
[CreateAssetMenu(menuName = "Restaurant/Food Quality Rules")]
public class FoodQuality : ScriptableObject
{
    [Header("Grades: at least this many points out of 100")]
    public float excellent = 90;
    public float good = 72, average = 50, poor = 25;

    [Header("Ingredients")]
    public float extraIngredient = 7;
    public float outOfPlace = 9;

    [Header("Meat")]
    [Tooltip("Below this share of the cooking time it counts as raw.")]
    [Range(0, 1)] public float rawBelow = .4f;
    public float raw = 55;
    [Tooltip("From nearly raw to nearly done.")]
    public Vector2 undercooked = new Vector2(34, 12);
    [Tooltip("From just past done to nearly burnt.")]
    public Vector2 overcooked = new Vector2(8, 24);
    public float burnt = 45;

    [Header("Fries")]
    [Tooltip("Straight out of the oil, not drained at all.")]
    public float greasy = 22;

    [Header("Condition")]
    [Tooltip("Seconds it stays fresh, and when it is as cold as it gets.")]
    public Vector2 cooling = new Vector2(120, 300);
    public float cold = 15;

    public FoodGrade Grade(float score) => score >= excellent ? FoodGrade.Excellent : score >= good ? FoodGrade.Good : score >= average ? FoodGrade.Average
        : score >= poor ? FoodGrade.Poor : FoodGrade.Terrible;

    /// 'wanted' is what the guest asked for; without it, what the cook was trying to make.
    public FoodReport Evaluate(Servable food, Recipe wanted = null) => food.Dish ? Evaluate(wanted ? wanted : food.Dish.recipe, food.Dish.Layers, Time.time - food.ReadyAt, food.product) : Evaluate(null, null, 0, food.product);

    public FoodReport Evaluate(Recipe recipe, IReadOnlyList<DishLayer> layers, float age = 0, Product product = null)
    {
        var r = new FoodReport { product = product };
        void Add(FoodProblem p, float penalty, Ingredient i = null, int count = 1) { if (penalty > 0) r.issues.Add(new FoodIssue { problem = p, penalty = penalty, ingredient = i, count = count }); }

        if (recipe)
        {
            foreach (var l in layers) r.ingredients.Add(l.Description);
            int wanted = 0;
            foreach (var i in recipe.steps.Concat(layers.Select(l => l.ingredient)).Distinct())
            {
                int should = recipe.steps.Count(s => s == i), has = layers.Count(l => l.ingredient == i);
                wanted += Mathf.Min(should, has);
                if (has < should) Add(FoodProblem.Missing, i.importance * (should - has), i, should - has);
                else if (has > should) Add(FoodProblem.Extra, extraIngredient * (has - should), i, has - should);
            }
            int lost = wanted - InOrder(recipe.steps, layers);
            if (lost > 0) Add(FoodProblem.WrongOrder, outOfPlace * lost, null, lost);

            // the worst piece of each kind counts
            foreach (var group in layers.Where(l => l.ingredient.cooking).Select(l => (meat: Meat(l), l.ingredient)).Where(m => m.meat.penalty > 0).GroupBy(m => (m.meat.problem, m.ingredient)))
                Add(group.Key.problem, group.Max(m => m.meat.penalty), group.Key.ingredient, group.Count());
            foreach (var l in layers) if (l.ingredient.fried && l.grease > .15f) Add(FoodProblem.Greasy, greasy * l.grease, l.ingredient);
        }
        Add(FoodProblem.Cold, cold * Mathf.InverseLerp(cooling.x, cooling.y, age));

        r.score = Mathf.Clamp(100 - r.issues.Sum(i => i.penalty), 0, 100);
        r.grade = Grade(r.score);
        return r;
    }

    (FoodProblem problem, float penalty) Meat(DishLayer l)
    {
        var c = l.ingredient.cooking;
        float done = l.heat / c.cookedAt;
        if (done < rawBelow) return (FoodProblem.RawMeat, raw);
        return l.Doneness switch
        {
            PattyState.Cooking => (FoodProblem.UndercookedMeat, Mathf.Lerp(undercooked.x, undercooked.y, Mathf.InverseLerp(rawBelow, 1, done))),
            PattyState.Overcooked => (FoodProblem.OvercookedMeat, Mathf.Lerp(overcooked.x, overcooked.y, Mathf.InverseLerp(c.overcookedAt, c.burntAt, l.heat))),
            PattyState.Burnt => (FoodProblem.BurntMeat, burnt),
            _ => (FoodProblem.Cold, 0),
        };
    }

    /// How many layers follow each other the way the recipe has them.
    static int InOrder(Ingredient[] a, IReadOnlyList<DishLayer> b)
    {
        var n = new int[a.Length + 1, b.Count + 1];
        for (int i = 1; i <= a.Length; i++)
            for (int j = 1; j <= b.Count; j++)
                n[i, j] = a[i - 1] == b[j - 1].ingredient ? n[i - 1, j - 1] + 1 : Mathf.Max(n[i - 1, j], n[i, j - 1]);
        return n[a.Length, b.Count];
    }
}
