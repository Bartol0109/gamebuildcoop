using UnityEngine;

/// What comes out of a drink machine.
[CreateAssetMenu(menuName = "Restaurant/Drink")]
public class Drink : ScriptableObject
{
    public Product product;
    public Color color = new Color(1, .62f, .12f);
    [Tooltip("Seconds to fill a cup.")]
    public float fillTime = 3.5f;
}
