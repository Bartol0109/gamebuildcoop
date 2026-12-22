using UnityEngine;

/// The loose pieces left behind when food hits the floor, plus a puddle if there was drink in it.
public class Debris : MonoBehaviour
{
    public float lifetime = 8;
    [Tooltip("How hard the pieces fly apart.")]
    public float scatter = 1;
    [Tooltip("Optional flat mesh that spreads out where it landed.")]
    public Transform puddle;
    public float puddleSize = .42f;

    Rigidbody[] pieces;
    Vector3[] sizes;
    float age;
    bool apart;

    public void Launch(Vector3 velocity, float impact)
    {
        pieces = GetComponentsInChildren<Rigidbody>();
        sizes = new Vector3[pieces.Length];
        float kick = Mathf.Clamp(impact * .28f, .5f, 1.5f) * scatter;
        float turn = Random.value * 360;
        for (int i = 0; i < pieces.Length; i++)
        {
            var p = pieces[i];
            sizes[i] = p.transform.localScale;
            // each piece its own way, so a stack never lands as a stack
            Vector3 away = Quaternion.Euler(0, turn + i * 137.5f, 0) * Vector3.forward * Random.Range(.5f, 1);
            // pieces from the top of the stack have further to go
            float height = Mathf.Clamp01(Vector3.Dot(p.worldCenterOfMass - transform.position, transform.up) / .25f);
            p.maxDepenetrationVelocity = .6f;
            p.linearVelocity = velocity * .5f + away * kick + Vector3.up * (kick * (.5f + height * 1.3f));
            p.angularVelocity = Random.insideUnitSphere * (9 * kick);
        }
        IgnoreEachOther(true);
        if (!puddle) return;
        puddle.gameObject.SetActive(false);
        if (!Physics.Raycast(transform.position + Vector3.up * .3f, Vector3.down, out var hit, 2, GameLayers.WorldMask, QueryTriggerInteraction.Ignore)) return;
        puddle.SetPositionAndRotation(hit.point + hit.normal * .006f,
            Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0, Random.value * 360, 0));
        puddle.localScale = Vector3.one * .01f;
        puddle.gameObject.SetActive(true);
        Puffs.Splash(hit.point, 22);
    }

    /// The pieces start inside one another, so they only begin to collide once they have separated.
    void IgnoreEachOther(bool ignore)
    {
        var all = GetComponentsInChildren<Collider>();
        for (int a = 0; a < all.Length; a++)
            for (int b = a + 1; b < all.Length; b++) Physics.IgnoreCollision(all[a], all[b], ignore);
    }

    void Update()
    {
        age += Time.deltaTime;
        if (!apart && age > .3f) { apart = true; IgnoreEachOther(false); }
        float left = Mathf.Clamp01((lifetime - age) / .5f);
        if (puddle)
        {
            float spread = 1 - Mathf.Exp(-age * 4.5f);
            puddle.localScale = new Vector3(puddleSize * spread * left, 1, puddleSize * spread * left) + Vector3.one * .001f;
        }
        if (left < 1)
            for (int i = 0; i < pieces.Length; i++) pieces[i].transform.localScale = sizes[i] * Mathf.Max(left, .01f);
        if (left <= 0) Destroy(gameObject);
    }
}
