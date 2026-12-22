using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Random = UnityEngine.Random;

/// What makes a guest happy or unhappy, and what they say about it.
[CreateAssetMenu(menuName = "Restaurant/Customer Taste")]
public class CustomerTaste : ScriptableObject
{
    [Serializable]
    public class Lines { public FoodProblem problem; public string[] lines; }

    /// How a wait slowly eats away at somebody's mood.
    [Serializable]
    public class Patience
    {
        [Tooltip("Seconds that cost nothing.")]
        public float free;
        [Tooltip("Seconds after that until it is at its worst.")]
        public float ramp = 60;
        [Tooltip("Points lost every second at its worst.")]
        public float perSecond = .35f;
        [Tooltip("Never more than this, however long it takes.")]
        public float most = 60;

        public float PerSecond(float waited) => waited <= free ? 0 : perSecond * Mathf.Clamp01((waited - free) / Mathf.Max(ramp, .01f));
    }

    [Serializable]
    public class EventRule { public SatisfactionEvent on; public float points; [Tooltip("What they complain about afterwards, if it costs points.")] public Grievance because; }

    [Header("Satisfaction, 0 - 100")]
    public float start = 60;
    [Tooltip("Happy from here on.")]
    public float happyFrom = 70;
    [Tooltip("Neutral from here on, angry below.")]
    public float neutralFrom = 40;

    [Header("What things are worth")]
    public EventRule[] events =
    {
        new EventRule { on = SatisfactionEvent.Greeted, points = 10 },
        new EventRule { on = SatisfactionEvent.NotGreeted, points = -5, because = Grievance.Welcome },
        new EventRule { on = SatisfactionEvent.OrderTakenFast, points = 10 },
        new EventRule { on = SatisfactionEvent.FoodFast, points = 15 },
        new EventRule { on = SatisfactionEvent.DrinkFast, points = 5 },
        new EventRule { on = SatisfactionEvent.OrderComplete, points = 5 },
        new EventRule { on = SatisfactionEvent.ExcellentFood, points = 15 },
        new EventRule { on = SatisfactionEvent.GoodFood, points = 8 },
        new EventRule { on = SatisfactionEvent.PoorFood, points = -20, because = Grievance.Food },
        new EventRule { on = SatisfactionEvent.TerribleFood, points = -30, because = Grievance.Food },
        new EventRule { on = SatisfactionEvent.FoodRefused, points = -10, because = Grievance.Food },
        new EventRule { on = SatisfactionEvent.OrderIncomplete, points = -8, because = Grievance.Waiting },
        new EventRule { on = SatisfactionEvent.FoodDroppedNearby, points = -5, because = Grievance.Mess },
    };

    [Header("Seconds")]
    [Tooltip("From sitting down; somebody who takes the order within this time is quick.")]
    public float fastOrder = 20;
    [Tooltip("From taking the order; food and drinks within this time are quick. Between this and the free seconds below is all right.")]
    public float fastFood = 90;
    public float fastDrink = 90;
    [Tooltip("Something is on the table and the rest still isn't after this long.")]
    public float incompleteAfter = 60;

    [Header("Waiting too long")]
    public Patience orderPatience = new Patience { free = 30, ramp = 60, perSecond = .35f, most = 40 };
    public Patience foodPatience = new Patience { free = 120, ramp = 60, perSecond = .4f, most = 60 };
    [Tooltip("When only drinks are missing.")]
    public Patience drinkPatience = new Patience { free = 120, ramp = 60, perSecond = .25f, most = 30 };

    public EventRule Rule(SatisfactionEvent e) => Array.Find(events, r => r.on == e);
    public Feeling FeelingAt(float score) => score >= happyFrom ? Feeling.Happy : score >= neutralFrom ? Feeling.Neutral : Feeling.Angry;

    [Header("Refusing to eat: how likely")]
    [Range(0, 1)] public float refuseRaw = .85f;
    [Range(0, 1)] public float refuseBurnt = .25f, refuseTerrible = .35f;

    [Header("What they say about mistakes; everything else is in Customer Dialogue")]
    public string[] disappointed = { "Who made this?", "This is disappointing.", "I expected something better." };
    public string[] unhappy = { "I'm not happy with this.", "I won't be coming back for that.", "That was disappointing." };
    public string[] refuses = { "I can't eat this.", "No way I'm eating that." };
    public string severalMissing = "Is something missing?";
    public Lines[] problems =
    {
        new Lines { problem = FoodProblem.Missing, lines = new[] { "Is something missing?" } },
        new Lines { problem = FoodProblem.Extra, lines = new[] { "That's not what I expected.", "That's a lot of everything..." } },
        new Lines { problem = FoodProblem.WrongOrder, lines = new[] { "This doesn't look right.", "Is it upside down?" } },
        new Lines { problem = FoodProblem.RawMeat, lines = new[] { "This meat is raw!", "Is this still moving?" } },
        new Lines { problem = FoodProblem.UndercookedMeat, lines = new[] { "It's still pink inside.", "The meat needs more time." } },
        new Lines { problem = FoodProblem.OvercookedMeat, lines = new[] { "The meat is a bit dry.", "That was on the grill too long." } },
        new Lines { problem = FoodProblem.BurntMeat, lines = new[] { "This burger is burnt." } },
        new Lines { problem = FoodProblem.Cold, lines = new[] { "It's gone cold." } },
    };

    [Tooltip("The same, when it is about the fries.")]
    public Lines[] fries =
    {
        new Lines { problem = FoodProblem.RawMeat, lines = new[] { "These fries are raw!", "Is this just... potato?" } },
        new Lines { problem = FoodProblem.UndercookedMeat, lines = new[] { "The fries are all soft.", "These needed more time." } },
        new Lines { problem = FoodProblem.OvercookedMeat, lines = new[] { "The fries are a bit dark.", "Crunchy. Very crunchy." } },
        new Lines { problem = FoodProblem.BurntMeat, lines = new[] { "Are these fries or charcoal?", "The fries are burnt!" } },
        new Lines { problem = FoodProblem.Greasy, lines = new[] { "These are swimming in oil.", "I need ten more napkins." } },
        new Lines { problem = FoodProblem.Cold, lines = new[] { "The fries have gone cold." } },
    };

    [Tooltip("The same, when it is about a fish.")]
    public Lines[] fish =
    {
        new Lines { problem = FoodProblem.RawMeat, lines = new[] { "This fish is raw!", "Is it still swimming?" } },
        new Lines { problem = FoodProblem.UndercookedMeat, lines = new[] { "One side isn't done.", "The fish needs more time." } },
        new Lines { problem = FoodProblem.OvercookedMeat, lines = new[] { "The fish is a bit dry.", "That was on the grill too long." } },
        new Lines { problem = FoodProblem.BurntMeat, lines = new[] { "This fish is burnt!", "Is this fish or charcoal?" } },
        new Lines { problem = FoodProblem.Cold, lines = new[] { "The fish has gone cold." } },
    };

    static string Any(string[] from) => from.Length == 0 ? "" : from[Random.Range(0, from.Length)];

    /// What a plate of food means for the mood; null when it is just food.
    public static SatisfactionEvent? Verdict(FoodGrade grade) => grade switch
    {
        FoodGrade.Excellent => SatisfactionEvent.ExcellentFood,
        FoodGrade.Good => SatisfactionEvent.GoodFood,
        FoodGrade.Poor => SatisfactionEvent.PoorFood,
        FoodGrade.Terrible => SatisfactionEvent.TerribleFood,
        _ => null,
    };

    public bool Refuses(FoodReport r) => Random.value < Mathf.Max(r.Find(FoodProblem.RawMeat) != null ? refuseRaw : 0, r.Find(FoodProblem.BurntMeat) != null ? refuseBurnt : 0,
        r.grade == FoodGrade.Terrible ? refuseTerrible : 0);

    /// About one thing that is really wrong with it.
    public string About(FoodIssue issue, FoodReport report)
    {
        if (issue.problem == FoodProblem.Missing)
        {
            if (report.issues.Count(i => i.problem == FoodProblem.Missing) > 2) return severalMissing;
            if (issue.ingredient.whenMissing != "") return issue.ingredient.whenMissing;
        }
        if (issue.problem == FoodProblem.Extra && !issue.ingredient.needsCooking && Random.value < .7f) return $"I didn't ask for {issue.ingredient.displayName.ToLowerInvariant()}.";
        if (issue.ingredient && issue.ingredient.fried) foreach (var p in fries) if (p.problem == issue.problem) return Any(p.lines);
        if (issue.ingredient && issue.ingredient.IsFish) foreach (var p in fish) if (p.problem == issue.problem) return Any(p.lines);
        foreach (var p in problems) if (p.problem == issue.problem) return Any(p.lines);
        return Any(disappointed);
    }

    /// The first look at the plate. Nothing to complain about = empty; small things are forgiven, but not getting what they asked for isn't.
    public string Complaint(FoodReport r) =>
        r.Worst == null || r.Worst.problem is not (FoodProblem.Missing or FoodProblem.Extra) && (r.grade == FoodGrade.Excellent || r.grade == FoodGrade.Good && r.Worst.penalty < 8) ? "" : About(r.Worst, r);

    /// After the meal, if it wasn't good; otherwise empty.
    public string Farewell(Feeling feeling, IReadOnlyList<FoodReport> food) =>
        food.Count > 0 && food.Min(f => f.score) < 50 ? Any(feeling == Feeling.Angry ? unhappy : disappointed) : "";

    /// What is wrong was already said when the plate arrived.
    public string Refusal() => Any(refuses);
}
