using UnityEngine;

/// Puts the buttons that are there under each other, and makes the card just as high as they need.
public class MenuStack : MonoBehaviour
{
    public RectTransform board;
    public RectTransform[] head, items;
    public float[] headAt;
    public float x, top, height, gap, middle;
    [Tooltip("When set, the card keeps this far from the left edge of the screen, however wide that is.")]
    public RectTransform screen;
    public float edge = 40, furthest = -620;
    float[] beside;
    float seen;

    void OnEnable() { if (board) Lay(); }
    void Update() { if (screen && screen.rect.width != seen) Lay(); }

    public void Lay()
    {
        if (beside == null)
        {
            beside = new float[head.Length];
            for (int i = 0; i < head.Length; i++) beside[i] = head[i].anchoredPosition.x - x;
        }
        if (screen)
        {
            seen = screen.rect.width;
            x = Mathf.Max(furthest, -seen / 2 + edge + board.sizeDelta.x / 2);
        }
        int n = 0;
        foreach (var i in items) if (i.gameObject.activeSelf) n++;
        float all = top + n * (height + gap) - gap + 34, up = middle + all / 2;
        board.sizeDelta = new Vector2(board.sizeDelta.x, all);
        board.anchoredPosition = new Vector2(x, middle);
        for (int i = 0; i < head.Length; i++) head[i].anchoredPosition = new Vector2(x + beside[i], up - headAt[i]);
        float y = up - top - height / 2;
        foreach (var i in items)
        {
            if (!i.gameObject.activeSelf) continue;
            i.anchoredPosition = new Vector2(x, y);
            y -= height + gap;
        }
    }
}
