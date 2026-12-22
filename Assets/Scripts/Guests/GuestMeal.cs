using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Eating and drinking: both hands take the burger, or one the cup, lift it to the mouth and put it back.
public partial class Guest
{
    Transform dish;
    float dishRadius, dishHeight, bite, chew, wantLean, wantTip;
    Soft leanIn, tipBack;

    const int Mouthfuls = 4;

    /// The middle of the lips.
    Vector3 Mouth => head.TransformPoint(new Vector3(0, jawRest.y + .015f, chin.z - .04f));

    public void Eat(List<Servable> dishes, float seconds) => Run(Eating(dishes, seconds));

    IEnumerator Eating(List<Servable> dishes, float seconds)
    {
        // a bite of this, a sip of that, until nothing is left
        var plan = new List<Servable>();
        var left = new Dictionary<Servable, int>();
        foreach (var d in dishes) if (d) left[d] = BitesLeft(d);
        for (bool more = true; more;)
        {
            more = false;
            foreach (var d in dishes)
                for (int i = 0; d && i < (d.Cup ? 1 : Random.Range(1, 3)) && left[d] > 0; i++) { left[d]--; plan.Add(d); more = true; }
        }
        if (plan.Count == 0) { yield return Pause(1.2f); yield break; }
        float pause = Mathf.Max(.5f, seconds / (dishes.Count * Mouthfuls) - 2.35f);
        foreach (var d in dishes) if (d) left[d] = BitesLeft(d);

        for (int i = 0; i < plan.Count; i++)
        {
            var d = plan[i];
            if (!d) continue;
            biting = d;
            lifted = d.Cup ? d.Cup.Sip : d.transform;
            biteAt = lifted.position;
            biteTurn = lifted.rotation;
            float eaten = 1 - (--left[d]) / (float)Mouthfuls;
            if (AtTable && d.Dish && d.Dish.IsFish && d.Dish.Fork) yield return Carve(d, eaten, i + 1 < plan.Count && plan[i + 1] == d);
            else yield return Mouthful(d, eaten);
            biting = null;
            remaining[d] = left[d];
            if (!fork) RestArms(false);
            if (!d) continue;
            chew = d.Cup ? .3f : pause + .5f;
            for (float t = 0; t < pause * Random.Range(.75f, 1.25f); t += Time.deltaTime) yield return null;
        }
        dish = null;
    }

    /// What is left on every plate, for whoever goes on somewhere else.
    readonly Dictionary<Servable, int> remaining = new Dictionary<Servable, int>();
    int BitesLeft(Servable d) => remaining.TryGetValue(d, out int n) ? n : Mouthfuls;
    Servable biting;
    /// What is in the hands: the dish, or one of the glasses beside the wine.
    Transform lifted;
    Vector3 biteAt;
    Quaternion biteTurn;
    Transform looseFry, tweezers;

    /// Puts down whatever is in the hands.
    public IEnumerator StopEating()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        bite = chew = wantLean = wantTip = 0;
        if (looseFry) Destroy(looseFry.gameObject);
        if (morsel) Destroy(morsel.gameObject);
        if (fork) yield return LayDown(.35f);
        if (biting && !(biting.Dish && biting.Dish.IsFries))
        {
            Transform t = lifted ? lifted : biting.transform;
            Vector3 from = t.position;
            Quaternion turn = t.rotation;
            if ((from - biteAt).magnitude > .01f)
                for (float k = 0; k < 1 && t; k += Time.deltaTime / .35f)
                {
                    t.SetPositionAndRotation(Vector3.Lerp(from, biteAt, Mathf.SmoothStep(0, 1, k)), Quaternion.Slerp(turn, biteTurn, k));
                    yield return null;
                }
            if (t) t.SetPositionAndRotation(biteAt, biteTurn);
        }
        biting = null;
        dish = null;
    }

    /// Two or three fries, one after the other, with the hand on that side.
    IEnumerator Nibble(Servable what, float eaten)
    {
        Vector3 top = what.transform.position + Vector3.up * (what.Item.height * .85f);
        bool withRight = Vector3.Dot(top - position, Right) >= 0;
        LookAt(top, 1);
        wantLean = 5;
        int fries = Random.Range(2, 4);
        for (int i = 0; i < fries && what; i++)
        {
            var fry = looseFry = what.Dish.OneFry();
            // held by its end, between thumb and finger; the rest of it points away from the palm
            var piece = fry.GetComponentInChildren<MeshFilter>();
            Vector3 size = piece ? Vector3.Scale(piece.sharedMesh.bounds.size, piece.transform.lossyScale) : Vector3.up * .08f, middle = piece ? fry.InverseTransformPoint(piece.transform.TransformPoint(piece.sharedMesh.bounds.center)) : Vector3.zero;
            Vector3 lengthwise = size.x > size.y && size.x > size.z ? Vector3.right : size.y > size.z ? Vector3.up : Vector3.forward;
            if (piece) lengthwise = fry.InverseTransformDirection(piece.transform.TransformDirection(lengthwise));
            float half = Mathf.Max(size.x, size.y, size.z) / 2;
            var pinched = tweezers ? tweezers : tweezers = new GameObject("Pinched").transform;
            pinched.SetParent(transform, true);
            dish = pinched;
            dishRadius = -.012f;
            Point(top, Vector3.down);
            dishHeight = 0;
            if (withRight) Arms(Hold.Food, Hold.Table); else Arms(Hold.Table, Hold.Food);
            armsTime = 9;
            for (float s = 0; s < (i == 0 ? .5f : .28f); s += Time.deltaTime) yield return null;
            for (float k = 0; k < 1; k += Time.deltaTime / .42f)
            {
                float s = Mathf.SmoothStep(0, 1, k);
                // straight up out of the carton first, then it turns towards the mouth
                Vector3 to = (-Forward - Vector3.up * .12f).normalized, goal = Mouth - to * (half * 2 + .012f);
                Vector3 p = Vector3.Lerp(top, goal, Mathf.Pow(s, 1.5f));
                p.y = Mathf.Lerp(top.y, goal.y, Mathf.Pow(s, .65f)) + .03f * Mathf.Sin(k * Mathf.PI);
                Point(p, Vector3.Slerp(Vector3.down, to, Mathf.InverseLerp(.2f, .85f, s)));
                bite = Mathf.InverseLerp(.6f, 1, k) * .6f;
                yield return null;
            }
            GameAudio.Play(Sfx.Bite, top);
            if (what) what.SetEaten(Mathf.Lerp(eaten - 1f / Mouthfuls, eaten, (i + 1f) / fries));
            for (float k = 0; k < 1; k += Time.deltaTime / .2f)
            {
                // eaten from its end, while the fingers push it in
                Vector3 to = (-Forward - Vector3.up * .12f).normalized;
                Point(Mouth - to * (Mathf.Lerp(half * 2, .02f, k) + .012f), to);
                fry.localScale = Vector3.one * (1 - k * .75f);
                bite = .6f * (1 - k);
                yield return null;
            }
            Destroy(fry.gameObject);
            chew = .4f;

            void Point(Vector3 end, Vector3 points)
            {
                pinchWay = points;
                pinched.position = end;
                fry.rotation = Quaternion.FromToRotation(fry.rotation * lengthwise, points) * fry.rotation;
                fry.position = end + points * (half * .72f * fry.localScale.x) - fry.TransformVector(middle);
            }
        }
        bite = 0;
        wantLean = 0;
        RestArms(false);
        for (float s = 0; s < .3f; s += Time.deltaTime) yield return null;
    }

    IEnumerator Mouthful(Servable what, float eaten)
    {
        if (what.Dish && what.Dish.IsFries) { yield return Nibble(what, eaten); yield break; }
        bool cup = what.Cup;
        Transform t = cup ? lifted : what.transform;
        bool glass = cup && t != what.transform;
        Vector3 rest = t.position;
        Quaternion flat = t.rotation;
        if (what.Dish) what.Dish.LeavePlate();
        dish = t;
        float tall = glass ? what.Cup.glassHeight : what.Item.height, rim = tall - .004f, grip = glass ? what.Cup.glassRadius : what.Item.Girth - .0065f;
        float wide = cup && what.Cup.lip > 0 ? what.Cup.lip : grip;
        dishRadius = !cup ? .134f : glass || what.Cup.lip > 0 ? grip : (what.Cup.radius.x + what.Cup.radius.y) / 2 + .005f;
        dishHeight = cup ? tall * .49f : Mathf.Clamp(TableTop.Tall(what.Item) / 2, .015f, .17f);
        bool withRight = Vector3.Dot(rest - position, Right) >= 0;
        LookAt(rest, 1.1f);
        wantLean = cup ? 3 : 9;
        if (!cup) Arms(Hold.Food, Hold.Food); else if (withRight) Arms(Hold.Food, Hold.Table); else Arms(Hold.Table, Hold.Food);
        armsTime = 9;
        for (float s = 0; s < .62f; s += Time.deltaTime) yield return null;

        float side = withRight ? 1 : -1;
        for (float k = 0; k < 1; k += Time.deltaTime / .6f) { Carry(Mathf.SmoothStep(0, 1, k), 0); bite = cup ? .12f : Mathf.InverseLerp(.55f, 1, k); yield return null; }
        GameAudio.Play(cup ? Sfx.Sip : Sfx.Bite, rest);
        if (cup)
        {
            wantTip = 13;
            for (float k = 0; k < 1; k += Time.deltaTime / .95f)
            {
                Carry(1, Mathf.Sin(k * Mathf.PI));
                what.SetEaten(Mathf.Lerp(eaten - 1f / Mouthfuls, eaten, k));
                yield return null;
            }
            wantTip = 0;
        }
        else
        {
            for (float k = 0; k < 1; k += Time.deltaTime / .16f) { Carry(1, 0); bite = 1 - k; yield return null; }
        }
        bite = 0;
        what.SetEaten(eaten);
        wantLean = 0;
        LookAt(rest + Forward * .6f + Vector3.up * .5f, 1.2f);
        for (float k = 0; k < 1; k += Time.deltaTime / .55f) { Carry(1 - Mathf.SmoothStep(0, 1, k), 0); yield return null; }
        t.SetPositionAndRotation(rest, flat);
        if (!glass) what.Item.Squash(.8f);
        GameAudio.Play(cup ? Sfx.Cup : Sfx.Place, rest);

        // 'up' is the way from the table to the mouth, 'pour' how far the cup is tipped
        void Carry(float up, float pour)
        {
            Quaternion tip = Quaternion.AngleAxis(-(cup ? 16 + pour * 34 : 14), Right);
            Vector3 lips = Mouth;
            Vector3 at = cup ? lips - tip * (Vector3.up * rim - Forward * wide) + Forward * .004f
                : lips + Forward * .085f - tip * (Vector3.up * dishHeight);
            // first up, away from everything else on the table, then to the mouth
            Vector3 p = Vector3.Lerp(rest, at, Mathf.Pow(up, 1.5f)) + (Vector3.up * .05f + Forward * .02f + (cup ? Right * (side * .09f) : Vector3.zero)) * Mathf.Sin(up * Mathf.PI);
            p.y = Mathf.Lerp(rest.y, at.y, Mathf.Pow(up, .6f)) + .05f * Mathf.Sin(up * Mathf.PI);
            t.SetPositionAndRotation(p, Quaternion.Slerp(flat, tip * flat, up));
        }
    }
}
