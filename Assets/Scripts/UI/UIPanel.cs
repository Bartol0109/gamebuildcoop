using UnityEngine;

/// A window that pops in and out. Uses real time, so it also moves while the game is paused.
[RequireComponent(typeof(CanvasGroup))]
public class UIPanel : MonoBehaviour
{
    [Tooltip("Where it comes from, in pixels, and how small it starts.")]
    public Vector2 from = new Vector2(0, -50);
    public float smallest = .92f;
    public float time = .2f;

    public bool IsOpen { get; private set; }

    CanvasGroup group;
    RectTransform rect;
    Vector2 home;
    float shown;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        rect = (RectTransform)transform;
        home = rect.anchoredPosition;
        Apply();
    }

    public void Show(bool value)
    {
        IsOpen = value;
        if (value) gameObject.SetActive(true);
        if (group) group.interactable = group.blocksRaycasts = value;
    }

    void Update()
    {
        shown = Mathf.MoveTowards(shown, IsOpen ? 1 : 0, Mathf.Min(Time.unscaledDeltaTime, .05f) / time);
        Apply();
        if (shown == 0 && !IsOpen) gameObject.SetActive(false);
    }

    void Apply()
    {
        float u = shown - 1, ease = IsOpen ? 1 + 2.2f * u * u * u + 1.2f * u * u : shown * shown;    // a little overshoot on the way in
        group.alpha = Mathf.Clamp01(shown * 1.6f);
        rect.anchoredPosition = home + from * (1 - ease);
        rect.localScale = Vector3.one * Mathf.LerpUnclamped(smallest, 1, ease);
        group.interactable = group.blocksRaycasts = IsOpen;
    }
}
