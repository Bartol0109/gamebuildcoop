using UnityEngine;
using UnityEngine.UI;

/// Makes one button for every tool in DeveloperTools.
public class DeveloperPage : MonoBehaviour
{
    public Button button;
    public Text status;
    public int columns = 3;
    public Vector2 spacing = new Vector2(300, 92);

    void Start()
    {
        button.gameObject.SetActive(false);
        var tools = FindAnyObjectByType<DeveloperTools>();
        if (!tools) return;
        int n = 0;
        foreach (var (name, use) in tools.Tools)
        {
            var b = Instantiate(button, button.transform.parent);
            b.gameObject.SetActive(true);
            b.name = name;
            b.GetComponentInChildren<Text>().text = name;
            ((RectTransform)b.transform).anchoredPosition += new Vector2(n % columns * spacing.x, -(n / columns) * spacing.y);
            b.onClick.AddListener(() => status.text = use());
            n++;
        }
    }

    void OnEnable() => status.text = "For testing only";
}
