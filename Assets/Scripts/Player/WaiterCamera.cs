using UnityEngine;

/// First-person view: step bob, landing dip, a slight roll when strafing and wider view when sprinting.
[RequireComponent(typeof(Camera)), DefaultExecutionOrder(40)]
public class WaiterCamera : MonoBehaviour
{
    public WaiterMotor motor;
    public WaiterInput input;
    public float eyeHeight = 1.62f;
    public float bob = .022f;
    public float fieldOfView = 68;
    public float sprintFieldOfView = 5;

    [Header("Working at a station")]
    public float focusTime = .65f;
    [Tooltip("Hidden while the camera is over a worktop, or they would be in the way.")]
    public Transform[] hideWhenFocused = new Transform[0];
    public ServingTray tray;

    /// The camera has arrived over the worktop.
    public bool IsFocused => focusing && focus > .8f;

    Transform focusPoint;
    float focus, focusFov;
    bool focusing, hidden;
    readonly System.Collections.Generic.List<Renderer> unseen = new System.Collections.Generic.List<Renderer>();

    public void FocusOn(Transform point, float fov) { focusPoint = point; focusFov = fov; focusing = true; }
    public void FocusOff() => focusing = false;
    public Ray PointerRay(Vector2 screen) => view.ScreenPointToRay(screen);

    void Hide(bool value)
    {
        if (hidden == value) return;
        hidden = value;
        if (value)
        {
            unseen.Clear();
            foreach (var t in hideWhenFocused) unseen.AddRange(t.GetComponentsInChildren<Renderer>());
            foreach (var i in tray.Items) unseen.AddRange(i.GetComponentsInChildren<Renderer>());
        }
        foreach (var r in unseen) if (r) r.forceRenderingOff = value;
    }

    Camera view;
    float dip, dipVelocity, roll, wide;
    Vector3 knock, knockVelocity;

    void Awake()
    {
        view = GetComponent<Camera>();
        motor.Landed += fall => dipVelocity -= Mathf.Min(fall * .35f, 1.8f);
        motor.Bumped += lost => knockVelocity += Vector3.ClampMagnitude(lost, 4) * .35f;
    }

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, .033f);
        dipVelocity += (-dip * 190 - dipVelocity * 19) * dt;
        dip += dipVelocity * dt;

        knockVelocity += (-knock * 260 - knockVelocity * 20) * dt;
        knock += knockVelocity * dt;

        Quaternion yaw = motor.YawRotation;
        Vector3 local = Quaternion.Inverse(yaw) * motor.Velocity;
        roll = Mathf.Lerp(roll, -local.x * .45f, 1 - Mathf.Exp(-9 * dt));
        wide = Mathf.Lerp(wide, Mathf.InverseLerp(motor.walkSpeed, motor.sprintSpeed, motor.HorizontalSpeed), 1 - Mathf.Exp(-6 * dt));
        view.fieldOfView = fieldOfView + wide * sprintFieldOfView;

        // lean out over the apron when looking down, so the feet are visible
        float down = Mathf.Clamp01(motor.Pitch / 80);
        float s = motor.Stride;
        Vector3 offset = new Vector3(Mathf.Sin(motor.Phase) * bob * .7f * s, eyeHeight + dip - Mathf.Abs(Mathf.Sin(motor.Phase)) * bob * s, .1f + .2f * down);
        // never let the eyes lean into a wall
        Vector3 neck = motor.transform.position + Vector3.up * offset.y;
        Vector3 lean = yaw * new Vector3(offset.x, 0, offset.z) + knock;
        if (Physics.SphereCast(neck, .1f, lean.normalized, out var wall, lean.magnitude, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))
            lean = lean.normalized * wall.distance;
        Vector3 nod = Quaternion.Inverse(yaw) * knock;
        transform.SetPositionAndRotation(neck + lean,
            yaw * Quaternion.Euler(motor.Pitch - dip * 25 + nod.z * 90, 0, -nod.x * 90 + roll + Mathf.Sin(motor.Phase) * .25f * s));

        // glide over to the worktop and back
        focus = Mathf.MoveTowards(focus, focusing ? 1 : 0, dt / focusTime);
        Hide(focus > .3f);
        if (focus == 0 || !focusPoint) return;
        float k = focus * focus * focus * (focus * (focus * 6 - 15) + 10);
        transform.SetPositionAndRotation(Vector3.Lerp(transform.position, focusPoint.position, k), Quaternion.Slerp(transform.rotation, focusPoint.rotation, k));
        view.fieldOfView = Mathf.Lerp(view.fieldOfView, focusFov, k);
    }
}
