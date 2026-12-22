using UnityEngine;

/// The little cloud over a guest's head. Always faces the player and keeps a readable size from afar.
[DefaultExecutionOrder(60)]
public class SpeechBubble : MonoBehaviour
{
    public Transform head;
    [Tooltip("From the head bone to just over the hat.")]
    public float above = .8f;

    float size, speed, clock;
    bool shown;
    Renderer picture;
    Camera view;

    void Awake() { picture = GetComponentInChildren<Renderer>(true); picture.enabled = false; }

    void OnDisable() { shown = false; size = speed = 0; if (picture) picture.enabled = false; }

    public void Show(bool value)
    {
        if (value && !shown) clock = 0;
        shown = value;
    }

    void LateUpdate()
    {
        float dt = Mathf.Min(Time.deltaTime, .033f);
        clock += dt;
        speed += ((shown ? 1 : 0) - size) * (shown ? 170 : 320) * dt - speed * (shown ? 11 : 30) * dt;
        size = Mathf.Max(0, size + speed * dt);
        picture.enabled = size > .02f;
        if (!picture.enabled) return;
        if (!view) view = Camera.main;
        if (!view) return;
        // a small hop now and then, when the guest waves again
        float hop = Mathf.Max(0, Mathf.Sin(clock * 2.4f)) * Mathf.Abs(Mathf.Sin(clock * 7)) * .035f;
        transform.position = head.position + Vector3.up * (above + .12f + hop);      // the status text is below it
        float far = Vector3.Distance(view.transform.position, transform.position);
        transform.rotation = Quaternion.LookRotation(transform.position - view.transform.position) * Quaternion.Euler(0, 0, Mathf.Sin(clock * 2.4f) * 4);
        transform.localScale = Vector3.one * (size * Mathf.Clamp(far / 4.5f, .85f, 2.6f));
    }
}
