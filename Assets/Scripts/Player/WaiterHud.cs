using UnityEngine;
using UnityEngine.UI;

/// A dot in the middle of the screen that grows over things you can take, a short prompt for whatever
/// can be used, and a controls reminder that leaves once the player has got going.
public class WaiterHud : MonoBehaviour
{
    public WaiterGrab grab;
    public WaiterTrayControl trayControl;
    public WaiterInput input;
    public PlayerInteractor interactor;
    public Graphic dot;
    [Header("Prompt")]
    public CanvasGroup promptGroup;
    public RectTransform promptBoard;
    public GameObject key;
    public Text prompt;
    [Header("Notes")]
    public CanvasGroup help;
    [Tooltip("Shown while the careful walk is on.")]
    public CanvasGroup slow;
    public WaiterMotor motor;
    public float helpTime = 18;

    CanvasGroup all;
    [Tooltip("How much lower the prompt hangs at machines, so it doesn't cover the cup.")]
    public float lower = 130;

    float size = 1, shown, pop, home, low;
    bool usable;

    void Awake()
    {
        all = GetComponent<CanvasGroup>();
        home = promptBoard.anchoredPosition.y;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        all.alpha = Mathf.MoveTowards(all.alpha, PlayControl.Walking ? 1 : 0, dt * 7);

        bool holding = grab.Current != WaiterGrab.State.Idle, over = grab.Hovered || interactor.Target && interactor.Usable;
        size = Mathf.Lerp(size, over ? 2.1f : holding ? .7f : 1, 1 - Mathf.Exp(-18 * dt));
        dot.rectTransform.localScale = Vector3.one * size;
        var colour = over ? new Color(1, .86f, .35f) : Color.white;
        float danger = grab.Count > 0 ? Mathf.InverseLerp(.5f, .9f, grab.Risk) : 0;       // a plate is about to slide off
        colour = Color.Lerp(colour, new Color(1, .25f, .18f), danger);
        colour.a = Mathf.Max(input.Balance ? .25f : .85f, danger);
        dot.color = colour;

        string text = interactor.Prompt;
        bool can = interactor.Usable;
        if (trayControl.Aiming) { can = false; text = trayControl.CanPutDown ? "Release E to put the tray down" : "No room here"; }
        else if (trayControl.LookingAtTray) { can = grab.Count < 2 && grab.HasFreeHand; text = can ? "Take Tray" : "Both hands are full"; }
        if (text != "" && (prompt.text != text || usable != can))
        {
            prompt.text = text;
            usable = can;
            key.SetActive(can);
            float w = prompt.preferredWidth;
            promptBoard.sizeDelta = new Vector2(w + (can ? 128 : 70), promptBoard.sizeDelta.y);
            prompt.rectTransform.anchoredPosition = new Vector2(can ? 29 : 0, prompt.rectTransform.anchoredPosition.y);
            pop = 1;
        }
        if (text != "") low = Mathf.Lerp(low, interactor.Target && interactor.Target.ClearView ? lower : 0, promptGroup.alpha == 0 ? 1 : 1 - Mathf.Exp(-14 * dt));
        promptBoard.anchoredPosition = new Vector2(promptBoard.anchoredPosition.x, home - low);
        promptGroup.alpha = Mathf.MoveTowards(promptGroup.alpha, text != "" ? 1 : 0, dt * 9);
        pop = Mathf.MoveTowards(pop, 0, dt * 6);
        promptBoard.localScale = Vector3.one * (1 + .07f * Mathf.Sin(pop * Mathf.PI));

        slow.alpha = Mathf.MoveTowards(slow.alpha, motor.Slow ? 1 : 0, dt * 6);
        if (Time.timeScale > 0) shown += dt;
        help.alpha = Mathf.MoveTowards(help.alpha, shown < helpTime ? 1 : 0, dt * 2);
    }
}
