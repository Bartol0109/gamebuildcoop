using UnityEngine;

/// One kind of fish that can be caught: on which bait, how often, how hard it pulls and what it brings.
[CreateAssetMenu(menuName = "Restaurant/Fish Species")]
public class FishSpecies : ScriptableObject
{
    public string displayName = "Common Fish";
    public Sprite icon;
    [Tooltip("Looks along its X axis, at its real size.")]
    public GameObject model;
    public float length = .32f;

    [Header("Where and on what")]
    [Tooltip("The id of the bait it takes, as in the tackle shop.")]
    public string bait = "bait-worms";
    [Range(0, 100), Tooltip("Out of a hundred fish on this bait, this many are of this kind.")]
    public int share = 70;
    [Range(0, 100), Tooltip("The same in a hot zone.")]
    public int hotShare = 50;

    [Header("On the hook")]
    [Tooltip("How hard it pulls; 1 is a small fish.")]
    public float strength = 1;
    [Tooltip("Seconds of reeling until it is in the boat.")]
    public float fight = 3;

    [Header("What it is worth")]
    [Tooltip("What the fishmonger pays for an exotic one. What guests pay is on the dish.")]
    public float price;
    [Tooltip("How it is kept in the restaurant, and what it becomes there. Empty = only the fishmonger buys it.")]
    public Supply supply;
    public Product dish;
    public Recipe recipe;

    public bool Exotic => !supply;
    public int Share(bool hot) => hot ? hotShare : share;
    public float Worth => dish ? dish.price : price;
}
