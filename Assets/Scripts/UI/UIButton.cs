using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Makes a button swell under the cursor, sink when pressed, and click.
[RequireComponent(typeof(Selectable))]
public class UIButton : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public float hover = 1.055f, pressed = .96f;
    /// For whoever lets it pop in; 1 is there.
    [System.NonSerialized] public float entrance = 1;

    Selectable selectable;
    Graphic face;
    bool over, down;
    float size = 1, light;

    void Awake()
    {
        selectable = GetComponent<Selectable>();
        face = selectable.targetGraphic;
    }

    void OnDisable() { over = down = false; size = 1; transform.localScale = Vector3.one; }

    public void OnPointerEnter(PointerEventData e)
    {
        over = true;
        if (selectable.IsInteractable()) GameAudio.Play(Sfx.Hover);
    }
    public void OnPointerExit(PointerEventData e) => over = down = false;
    public void OnPointerDown(PointerEventData e) => down = true;
    public void OnPointerUp(PointerEventData e)
    {
        if (down && over && selectable.IsInteractable()) GameAudio.Play(Sfx.Click);
        down = false;
    }

    void Update()
    {
        bool on = selectable.IsInteractable();
        float k = 1 - Mathf.Exp(-20 * Time.unscaledDeltaTime);
        size = Mathf.Lerp(size, !on ? 1 : down ? pressed : over ? hover : 1, k);
        light = Mathf.Lerp(light, !on ? -1 : over ? 1 : 0, k);
        transform.localScale = new Vector3(size * entrance, size * entrance, 1);
        if (face) face.color = light < 0 ? Color.Lerp(Color.white, new Color(.62f, .6f, .58f, .75f), -light) : Color.Lerp(new Color(.94f, .94f, .94f), Color.white, light);
    }
}
