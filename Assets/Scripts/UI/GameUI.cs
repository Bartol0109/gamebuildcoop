using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// The interface of the game: opens and closes the windows, decides what Escape does, shows short notices.
[DefaultExecutionOrder(-60)]
public class GameUI : MonoBehaviour
{
    public static GameUI Instance { get; private set; }

    public OrderPanel order;
    public PauseMenu pause;
    public CommentBubbles comments;
    public CustomerStatusTexts statuses;
    public DeveloperReadout readout;
    public UIPanel toast;
    public Text toastText;
    public float toastTime = 2.4f;

    /// The cursor is over a button or a window.
    public static bool PointerOverUI => EventSystem.current && EventSystem.current.IsPointerOverGameObject();

    WaiterInput input;
    float toastLeft;

    void Awake()
    {
        Instance = this;
        input = FindAnyObjectByType<WaiterInput>();
        Prepare(GetComponentInChildren<InputSystemUIInputModule>(true));
    }

    /// Gives the menu its standard mouse, keyboard and gamepad controls.
    public static void Prepare(InputSystemUIInputModule module)
    {
        if (module && !module.actionsAsset) module.AssignDefaultActions();
    }

    /// A short notice at the top of the screen.
    public static void Say(string text)
    {
        if (Coop.Whisper(text)) return;
        if (!Instance) return;
        Instance.toastText.text = text;
        Instance.toast.Show(true);
        Instance.toastLeft = Instance.toastTime;
    }

    public void ShowOrder(Order o) => order.Show(o);

    void Update()
    {
        if (toastLeft > 0 && (toastLeft -= Time.unscaledDeltaTime) <= 0) toast.Show(false);
        if (input && input.CancelPressed) Escape();
    }

    /// Always closes whatever is on top first.
    public void Escape()
    {
        if (pause.IsOpen) pause.Back();
        else if (MapScreen.Instance && MapScreen.Instance.IsOpen) MapScreen.Instance.Close();
        else if (order.IsOpen) order.Close();
        else if (Station.Active) Station.Active.Leave();
        else if (FishIsland.Instance && FishIsland.Instance.boat.fishing.Now == Fishing.Step.Baits) FishIsland.Instance.boat.fishing.Stop();
        else pause.Open();
    }
}
