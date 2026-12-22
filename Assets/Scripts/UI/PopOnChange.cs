using UnityEngine;
using UnityEngine.UI;

/// A word or number that hops when it changes.
public class PopOnChange : MonoBehaviour
{
    public float by = .22f;
    Text text;
    string last;
    float pop;

    void Awake() => text = GetComponent<Text>();
    void OnEnable() { last = text.text; pop = 0; }
    void OnDisable() => transform.localScale = Vector3.one;

    void LateUpdate()
    {
        if (text.text != last) { last = text.text; pop = 1; }
        if (pop <= 0) return;
        pop = Mathf.Max(0, pop - Time.unscaledDeltaTime / .22f);
        transform.localScale = Vector3.one * (1 + by * Mathf.Sin(pop * Mathf.PI));
    }
}
