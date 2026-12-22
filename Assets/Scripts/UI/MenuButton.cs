using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// What makes a button of the menus feel alive: it comes in after the one above it, fills with orange under the cursor, and its picture gives a little shake.
/// UIButton does the swelling, the sinking and the sounds.
public class MenuButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public Image fill, badge, glyph;
    public Text label;
    [Tooltip("Smaller words under the label, if there are any.")]
    public Text more;
    public Color moreInk, moreOver;
    public Vector2 moreAt;
    public Vector2 labelMin, labelMax;
    public Color ink, inkOver, plate, plateOver, mark, markOver;
    public bool primary;
    [Tooltip("Fades the button in. Empty where something else already decides how clear it is.")]
    public CanvasGroup group;

    UIButton button;
    Selectable selectable;
    bool over;
    float light, shake, age, wait, flash;

    void Awake()
    {
        button = GetComponent<UIButton>();
        selectable = GetComponent<Selectable>();
    }

    void OnEnable()
    {
        int before = 0;
        foreach (Transform t in transform.parent)
        {
            if (t == transform) break;
            if (t.gameObject.activeSelf && t.GetComponent<MenuButton>()) before++;
        }
        wait = .07f + Mathf.Min(before, 14) * .045f;
        age = light = shake = flash = 0;
        over = false;
        if (label) Draw();
    }

    public void OnPointerEnter(PointerEventData e) { over = true; if (selectable.IsInteractable()) shake = 1; }
    public void OnPointerExit(PointerEventData e) => over = false;
    public void OnPointerClick(PointerEventData e) { if (selectable.IsInteractable()) flash = 1; }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
        age += dt;
        shake = Mathf.MoveTowards(shake, 0, dt / .5f);
        flash = Mathf.MoveTowards(flash, 0, dt / .3f);
        light = Mathf.Lerp(light, over && selectable.IsInteractable() ? 1 : 0, 1 - Mathf.Exp(-16 * dt));
        Draw();
    }

    void Draw()
    {
        float t = Mathf.Clamp01((age - wait) / .24f), u = t - 1;
        if (button) button.entrance = Mathf.LerpUnclamped(.8f, 1, 1 + 2.7f * u * u * u + 1.7f * u * u);
        if (group) group.alpha = t;
        if (fill) fill.color = new Color(1, 1, 1, primary ? Mathf.Max(light * .06f, flash * .4f) : light);
        if (label)
        {
            label.color = Color.Lerp(ink, inkOver, light);
            Vector2 step = badge ? Vector2.right * (7 * light) : Vector2.zero;
            label.rectTransform.offsetMin = labelMin + step;
            label.rectTransform.offsetMax = labelMax + step;
        }
        if (more)
        {
            more.color = Color.Lerp(moreInk, moreOver, light);
            more.rectTransform.anchoredPosition = moreAt + Vector2.right * (7 * light);
        }
        if (!badge) return;
        badge.color = Color.Lerp(plate, plateOver, light);
        glyph.color = Color.Lerp(mark, markOver, light);
        badge.rectTransform.localScale = Vector3.one * (1 + .1f * light + .18f * flash);
        glyph.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(shake * 17) * shake * 16);
    }
}
