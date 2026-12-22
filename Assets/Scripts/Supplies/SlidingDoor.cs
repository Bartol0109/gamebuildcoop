using UnityEngine;

/// Opens by itself for whoever comes near.
public class SlidingDoor : MonoBehaviour
{
    public Transform left, right;
    public float near = 2.3f, slides = .88f;

    public bool Open { get; private set; }

    Transform player;
    Vector3 leftHome, rightHome;
    float open, speed;

    void Awake() { leftHome = left.localPosition; rightHome = right.localPosition; }
    void Start() => player = FindAnyObjectByType<WaiterMotor>()?.transform;

    void Update()
    {
        if (!player) return;
        Vector3 d = player.position - transform.position;
        d.y = 0;
        bool want = d.magnitude < near + (Open ? .4f : 0);
        if (want != Open) { Open = want; GameAudio.Play(want ? Sfx.Bell : Sfx.Rope, transform.position); }
        open = Mathf.SmoothDamp(open, Open ? 1 : 0, ref speed, .16f);
        left.localPosition = leftHome + Vector3.left * (slides * open);
        right.localPosition = rightHome + Vector3.right * (slides * open);
    }
}