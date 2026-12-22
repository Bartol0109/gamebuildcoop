using System.Collections;
using UnityEngine;

/// One ingredient taken out of its box, a patty that became part of the stack, or sauce that is still in its bottle.
public class IngredientPiece : MonoBehaviour
{
    const float Tip = .2f;      // from the bottom of the bottle to the nozzle

    public Ingredient ingredient;
    public Patty patty;

    /// Done just right; everything but meat always is.
    public bool Ready => !patty || patty.State == PattyState.Cooked;
    public DishLayer Layer => new DishLayer { ingredient = ingredient, heat = patty ? patty.Heat : 0, yaw = transform.localEulerAngles.y };
    /// Still has to be squeezed out.
    public bool InBottle => bottle;

    /// Every loose one, and the bottles that are being held over the burger.
    public static readonly System.Collections.Generic.List<IngredientPiece> All = new System.Collections.Generic.List<IngredientPiece>();
    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);
    public Transform Bottle => bottle;

    float squash, speed, grow = 1;
    Transform bottle;
    GameObject standing;
    bool upright, squeezing;

    public void Squash(float amount)
    {
        if (patty) patty.Item.Squash(amount); else speed -= amount;
    }

    /// Nothing of the sauce can be seen yet; the bottle goes wherever this goes.
    public void FromBottle(GameObject model, GameObject prop)
    {
        standing = prop;
        bottle = Instantiate(model, prop.transform.position, prop.transform.rotation).transform;
        prop.SetActive(false);
        Show(false);
    }

    void Show(bool on) { foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = on; }

    public void PutAway() => upright = true;

    public void Squeeze() => StartCoroutine(Squeezing());

    IEnumerator Squeezing()
    {
        squeezing = true;
        GameAudio.Play(Sfx.Squeeze, transform.position);
        Vector3 size = bottle.localScale;
        for (float k = 0; k < 1; k += Time.deltaTime / .5f)
        {
            grow = Mathf.Max(.15f, k);
            if (k > .05f) Show(true);
            float a = k * 15, r = .07f * k;
            Place(transform.position + new Vector3(Mathf.Cos(a) * r, .03f, Mathf.Sin(a) * r), 180, 22);
            float press = Mathf.Sin(k * Mathf.PI);
            bottle.localScale = Vector3.Scale(size, new Vector3(1 - .22f * press, 1 + .06f * press, 1 + .08f * press));
            yield return null;
        }
        grow = 1;
        speed -= 1.2f;
        bottle.localScale = size;
        Vector3 from = bottle.position, home = standing.transform.position;
        Quaternion turn = bottle.rotation;
        for (float k = 0; k < 1; k += Time.deltaTime / .3f)
        {
            float s = Mathf.SmoothStep(0, 1, k);
            bottle.SetPositionAndRotation(Vector3.Lerp(from, home, s) + Vector3.up * (.06f * Mathf.Sin(k * Mathf.PI)), Quaternion.Slerp(turn, standing.transform.rotation, s));
            yield return null;
        }
        GameAudio.Play(Sfx.Place, home);
        squeezing = false;
        DropBottle();
    }

    /// The nozzle goes to that point.
    void Place(Vector3 tip, float turn, float quick)
    {
        Quaternion to = transform.rotation * Quaternion.Euler(turn, 0, 0);
        float k = 1 - Mathf.Exp(-quick * Time.deltaTime);
        bottle.SetPositionAndRotation(Vector3.Lerp(bottle.position, turn == 0 ? tip : tip - to * Vector3.up * Tip, k), Quaternion.Slerp(bottle.rotation, to, k));
    }

    void DropBottle()
    {
        if (bottle) Destroy(bottle.gameObject);
        bottle = null;
        if (standing) standing.SetActive(true);
        standing = null;
    }

    void OnDestroy() => DropBottle();

    void Update()
    {
        if (patty) return;      // it already does this by itself
        float dt = Mathf.Min(Time.deltaTime, .033f);
        speed += (-squash * 420 - speed * 17) * dt;
        squash = Mathf.Clamp(squash + speed * dt, -.4f, .3f);
        float y = 1 + squash, side = 1 / Mathf.Sqrt(y);
        transform.localScale = new Vector3(side * grow, y, side * grow);
    }

    void LateUpdate()
    {
        if (!bottle || squeezing) return;
        if (upright) Place(transform.position, 0, 16); else Place(transform.position + Vector3.up * .03f, 180, 16);
    }
}
