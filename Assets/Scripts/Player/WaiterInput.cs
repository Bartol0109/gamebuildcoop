using UnityEngine;
using UnityEngine.InputSystem;

/// Keyboard/mouse and gamepad input. Nothing else in the player reads devices directly.
[DefaultExecutionOrder(-100)]
public class WaiterInput : MonoBehaviour
{
    [Tooltip("Degrees per pixel of mouse movement.")]
    public float mouseSensitivity = 0.09f;
    [Tooltip("Degrees per second at full stick.")]
    public float stickSensitivity = 170f;

    public Vector2 Move { get; set; }
    /// Degrees this frame.
    public Vector2 Look { get; set; }
    public bool Sprint { get; set; }
    public bool Balance { get; set; }
    public bool JumpPressed { get; set; }
    public bool GrabPressed { get; set; }
    public bool TrayPressed { get; set; }
    public bool TrayHeld { get; set; }
    public bool SwapPressed { get; set; }
    public bool SlowPressed { get; set; }
    /// Up and down while flying: 1 with the jump key held, -1 with the slow key or Ctrl.
    public float Rise { get; set; }
    /// The grab button is down, for reeling in.
    public bool GrabHeld { get; set; }

    /// The mouse on the screen, for menus and stations. These work even while walking is blocked.
    public Vector2 PointerPosition { get; set; }
    public bool PointerPressed { get; set; }
    public bool PointerHeld { get; set; }
    public bool CancelPressed { get; set; }
    public bool FishPressed { get; set; }

    InputAction move, mouseLook, stickLook, sprint, balance, jump, grab, trayKey, swap, slow, fish;

    void Awake()
    {
        move = new InputAction("Move", InputActionType.Value);
        move.AddCompositeBinding("2DVector")
            .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
            .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
        move.AddBinding("<Gamepad>/leftStick");
        mouseLook = new InputAction("MouseLook", InputActionType.Value, "<Mouse>/delta");
        stickLook = new InputAction("StickLook", InputActionType.Value, "<Gamepad>/rightStick");
        sprint = Button("Sprint", "<Keyboard>/leftShift", "<Gamepad>/leftStickPress");
        balance = Button("Balance", "<Mouse>/rightButton", "<Gamepad>/leftTrigger");
        jump = Button("Jump", "<Keyboard>/space", "<Gamepad>/buttonSouth");
        grab = Button("Grab", "<Mouse>/leftButton", "<Gamepad>/rightTrigger");
        trayKey = Button("Tray", "<Keyboard>/e", "<Gamepad>/buttonWest");
        swap = Button("Swap", "<Keyboard>/q", "<Gamepad>/buttonNorth");
        slow = Button("Slow", "<Keyboard>/c", "<Gamepad>/rightStickPress");
        fish = Button("Fish", "<Keyboard>/f", "<Gamepad>/dpad/up");
    }

    static InputAction Button(string name, string desktop, string pad)
    {
        var a = new InputAction(name, InputActionType.Button, desktop);
        a.AddBinding(pad);
        return a;
    }

    InputAction[] All => new[] { move, mouseLook, stickLook, sprint, balance, jump, grab, trayKey, swap, slow, fish };
    void OnEnable() { foreach (var a in All) a.Enable(); PlayControl.ApplyCursor(); }
    void OnDisable() { foreach (var a in All) a.Disable(); SetCursor(false); }

    static void SetCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    void ReadPointer()
    {
        FishPressed = fish.WasPressedThisFrame();
        var mouse = Mouse.current;
        PointerPosition = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
        PointerPressed = mouse != null && mouse.leftButton.wasPressedThisFrame;
        PointerHeld = mouse != null && mouse.leftButton.isPressed;
        CancelPressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame || Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame;
    }

    /// Lets go of everything, so nothing keeps running while a menu is open.
    public void Clear()
    {
        Move = Look = Vector2.zero;
        Rise = 0;
        Sprint = Balance = JumpPressed = GrabPressed = TrayPressed = TrayHeld = SwapPressed = SlowPressed = GrabHeld = false;
    }

    void Update()
    {
        ReadPointer();
        if (!PlayControl.Walking) { Clear(); return; }
        bool locked = Cursor.lockState == CursorLockMode.Locked;
        // the editor lets go of the cursor on Escape by itself
        if (!locked && Keyboard.current != null && Keyboard.current.escapeKey.wasReleasedThisFrame && GameUI.Instance) PlayControl.ApplyCursor();
        if (CancelPressed && !GameUI.Instance) SetCursor(false);       // with a menu in the scene, it takes care of the cursor
        else if (!locked && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            SetCursor(true);
            GrabPressed = false;   // that click only returned focus to the game
            return;
        }

        Move = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1);
        Look = (locked ? mouseLook.ReadValue<Vector2>() * (mouseSensitivity * GameSettings.Sensitivity) : Vector2.zero)
               + stickLook.ReadValue<Vector2>() * (stickSensitivity * Time.deltaTime);
        Sprint = sprint.IsPressed();
        Balance = balance.IsPressed();
        JumpPressed = jump.WasPressedThisFrame();
        GrabPressed = grab.WasPressedThisFrame();
        GrabHeld = grab.IsPressed();
        TrayPressed = trayKey.WasPressedThisFrame();
        TrayHeld = trayKey.IsPressed();
        SwapPressed = swap.WasPressedThisFrame();
        SlowPressed = slow.WasPressedThisFrame();
        Rise = (jump.IsPressed() ? 1 : 0) - (slow.IsPressed() || Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed ? 1 : 0);
    }
}
