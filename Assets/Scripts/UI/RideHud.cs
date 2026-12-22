using UnityEngine;
using UnityEngine.UI;

/// The brown line at the bottom of the screen while riding something: the keys and the speed.
public class RideHud
{
    readonly GameObject root;
    readonly Text text;
    readonly RectTransform pill;

    public RideHud(string name)
    {
        root = new GameObject(name);
        var canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 25;
        var scaler = root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        pill = new GameObject("Pill").AddComponent<RectTransform>();
        pill.SetParent(root.transform, false);
        pill.anchorMin = pill.anchorMax = pill.pivot = new Vector2(.5f, 0f);
        pill.anchoredPosition = new Vector2(0f, 36f);
        pill.sizeDelta = new Vector2(780f, 46f);
        pill.gameObject.AddComponent<Image>().color = new Color(.24f, .14f, .08f, .9f);

        var label = new GameObject("Label").AddComponent<RectTransform>();
        label.SetParent(pill, false);
        label.anchorMin = Vector2.zero;
        label.anchorMax = Vector2.one;
        label.offsetMin = new Vector2(16f, 0f);
        label.offsetMax = new Vector2(-16f, 0f);
        text = label.gameObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 22;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.color = new Color(.96f, .92f, .82f, 1f);
    }

    public void Show(bool on) { if (root && root.activeSelf != on) root.SetActive(on); }
    public void Write(string words)
    {
        if (!text) return;
        text.text = words;
        pill.sizeDelta = new Vector2(Mathf.Max(420f, text.preferredWidth + 56f), pill.sizeDelta.y);
    }
    public void Destroy() { if (root) Object.Destroy(root); }
}
