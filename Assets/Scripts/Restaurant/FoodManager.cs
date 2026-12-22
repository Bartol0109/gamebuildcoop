using UnityEngine;

/// Where everybody finds the rules for food and for guests.
public class FoodManager : MonoBehaviour
{
    public static FoodManager Instance { get; private set; }

    public FoodQuality quality;
    public CustomerTaste taste;

    void Awake() => Instance = this;
}
