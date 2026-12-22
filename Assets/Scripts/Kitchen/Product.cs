using UnityEngine;

/// Something a guest can order.
[CreateAssetMenu(menuName = "Restaurant/Product")]
public class Product : ScriptableObject
{
    public enum Kind { Food, Drink }

    public string displayName = "Classic Burger";
    public Kind kind;
    [Tooltip("Made at the fryer instead of the burger table.")]
    public bool fried;
    [Tooltip("Made at the fish grill.")]
    public bool fish;
    [Tooltip("What a guest pays for one. Below zero = the sum of its ingredients.")]
    public float price = -1;
    public Sprite icon;
    [Tooltip("The finished thing, ready to be carried and served.")]
    public Carryable prefab;
}
