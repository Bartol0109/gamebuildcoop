using UnityEngine;

/// One layer of a dish.
[CreateAssetMenu(menuName = "Restaurant/Ingredient")]
public class Ingredient : ScriptableObject
{
    public string displayName = "Cheese";
    public Sprite icon;
    [Tooltip("Model with its origin at the bottom.")]
    public GameObject model;
    [Tooltip("How much higher the stack gets, in metres.")]
    public float height = .02f;
    [Tooltip("For sauces: squeezed out of this, instead of taken from a box.")]
    public GameObject bottle;
    [Tooltip("Comes from the grill, so it can't be taken from a box.")]
    public bool needsCooking;
    public CookingProfile cooking;
    [Tooltip("Comes out of the fryer, in a carton.")]
    public bool fried;
    /// Cooked whole on the fish grill: it brings its own colours and is turned once.
    public bool IsFish => cooking && !needsCooking && !fried;
    [Tooltip("A single one, for things that are poured, dropped and eaten one by one.")]
    public GameObject piece;

    [Tooltip("What it adds to the price of a dish. Below zero = not set yet.")]
    public float price = -1;

    [Header("Quality")]
    [Tooltip("Points lost when the recipe asks for it and it isn't there. Below zero = not set yet.")]
    public float importance = -1;
    [Tooltip("What a guest says when it is missing.")]
    public string whenMissing = "";
}
