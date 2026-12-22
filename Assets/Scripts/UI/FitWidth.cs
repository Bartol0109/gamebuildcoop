using UnityEngine;
using UnityEngine.UI;

/// A board that is only as wide as the words on it.
public class FitWidth : MonoBehaviour
{
    public Text text;
    [Tooltip("Room beside the words, both sides together.")]
    public float room = 90;
    public float narrowest = 240, widest = 1400;

    string shown;

    void LateUpdate()
    {
        if (shown == text.text) return;
        shown = text.text;
        var r = (RectTransform)transform;
        float w = Mathf.Clamp(text.preferredWidth + 4, narrowest - room, widest - room);
        r.sizeDelta = new Vector2(w + room, r.sizeDelta.y);
        text.rectTransform.sizeDelta = new Vector2(w, text.rectTransform.sizeDelta.y);
    }
}
