using System.Collections;
using UnityEngine;

/// Anything edible can go in here, and nothing else.
public class TrashBin : Interactable
{
    [Tooltip("Turns on its own origin, the hinge.")]
    public Transform lid;
    public float lidAngle = 78;

    float open, speed, hold;

    /// The working hand first, so what is thrown away is what was taken last.
    static Carryable Rubbish(PlayerInteractor p)
    {
        foreach (var item in p.Hands) if (item.disposable) return item;
        return null;
    }

    public override string Prompt(PlayerInteractor p) => !p.InHand ? null : Rubbish(p) is { } item ? $"Dispose {item.displayName}" : "That doesn't go in the trash";
    public override bool Usable(PlayerInteractor p) => p.InHand && Rubbish(p);

    public override void Interact(PlayerInteractor p)
    {
        if (!Usable(p)) return;
        var item = Rubbish(p);
        p.Take(item);
        Throw(item);
    }

    /// Opens the lid for a moment.
    public void Open(float seconds) => hold = Mathf.Max(hold, seconds);

    /// From now on it belongs to nobody: an order that was waiting for it has to be made again.
    public void Throw(Carryable item)
    {
        item.Pin(true);
        if (item.TryGetComponent(out Servable s)) OrderManager.Instance.Gone(s);
        StartCoroutine(Fall(item));
    }

    IEnumerator Fall(Carryable item)
    {
        Open(.75f);
        Vector3 from = item.transform.position, over = transform.position + Vector3.up * 1.05f, inside = transform.position + Vector3.up * .3f;
        Quaternion turn = item.transform.rotation, tipped = turn * Quaternion.Euler(70, 0, 40);
        for (float t = 0; t < 1; t += Time.deltaTime / .5f)
        {
            if (!item) yield break;
            Vector3 a = Vector3.Lerp(from, over, t), b = Vector3.Lerp(over, inside, t);
            item.transform.SetPositionAndRotation(Vector3.Lerp(a, b, t), Quaternion.Slerp(turn, tipped, t));
            yield return null;
        }
        if (item) Destroy(item.gameObject);
        GameAudio.Play(Sfx.Trash, transform.position);
    }

    void Update()
    {
        if (Coop.IsGuest) return;       // the host shows it
        float dt = Mathf.Min(Time.deltaTime, .033f);
        hold -= dt;
        speed += ((hold > 0 ? 1 : 0) - open) * 190 * dt - speed * 15 * dt;
        open = Mathf.Max(0, open + speed * dt);
        if (open == 0 && speed < 0) speed *= -.3f;      // it bounces shut
        lid.localRotation = Quaternion.Euler(-lidAngle * open, 0, 0) * rest;
    }

    Quaternion rest;
    void Awake() => rest = lid.localRotation;
}
