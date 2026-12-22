using UnityEngine;
using UnityEngine.UI;

/// One layer in the list beside the burger.
public class RecipeRow : MonoBehaviour
{
    public Image icon, check, cross, marker;
    public Text label;

    public void Set(bool there, bool right, bool next)
    {
        check.enabled = there && right;
        cross.enabled = there && !right;
        marker.enabled = next;
        var c = icon.color;
        c.a = there || next ? 1 : .55f;
        icon.color = c;
    }
}
