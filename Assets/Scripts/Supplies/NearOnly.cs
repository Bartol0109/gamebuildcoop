using UnityEngine;

/// Small things that nobody can make out from far away are only there while the player is close.
public class NearOnly : MonoBehaviour
{
    public GameObject[] things = new GameObject[0];
    public float near = 24;

    Transform player;
    bool shown = true;

    void Start() => player = FindAnyObjectByType<WaiterMotor>()?.transform;

    void Update()
    {
        if (!player) return;
        bool want = (player.position - transform.position).sqrMagnitude < (shown ? (near + 2) * (near + 2) : near * near);
        if (want == shown) return;
        shown = want;
        foreach (var t in things) t.SetActive(want);
    }
}
