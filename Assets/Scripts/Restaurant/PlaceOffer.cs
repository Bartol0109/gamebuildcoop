using UnityEngine;

/// A place the restaurant could have one day. For now they can only be looked at on the computer.
[CreateAssetMenu(menuName = "Restaurant/Place Offer")]
public class PlaceOffer : ScriptableObject
{
    public string displayName = "Old Town";
    [TextArea] public string description = "";
    public Sprite picture;
    public int tables = 10;
    [Tooltip("Zero = not known yet.")]
    public float price;
}
