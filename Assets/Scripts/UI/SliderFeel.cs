using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// The knob of a slider grows under the cursor.
public class SliderFeel : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public RectTransform knob;
    bool over, down;
    float size = 1;

    void OnDisable() { over = down = false; size = 1; if (knob) knob.localScale = Vector3.one; }
    public void OnPointerEnter(PointerEventData e) => over = true;
    public void OnPointerExit(PointerEventData e) => over = false;
    public void OnPointerDown(PointerEventData e) => down = true;
    public void OnPointerUp(PointerEventData e) => down = false;

    void Update()
    {
        size = Mathf.Lerp(size, down ? 1.28f : over ? 1.14f : 1, 1 - Mathf.Exp(-18 * Time.unscaledDeltaTime));
        knob.localScale = Vector3.one * size;
    }
}
