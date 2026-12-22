using System.Collections;
using UnityEngine;

/// Fish is eaten with knife and fork: the fork in the left hand holds it, the knife cuts a bite off, and the fork takes that to the mouth.
public partial class Guest
{
    Transform fork, knife;
    Vector3 forkAt, knifeAt;
    Quaternion forkTurn, knifeTurn;
    bool forkHeld, knifeHeld;
    Dish carved;
    Transform morsel;

    /// Where the handle lies in a hand, from the wrist: under the palm, by the roots of the fingers.
    static readonly Vector3 handleSpot = new Vector3(-(PalmFlesh + .005f), -.084f, .01f);

    /// The palm comes down on the handle, the first finger along its back.
    HandPose GripTool(Vector3 at, Quaternion tool, float side)
    {
        Vector3 back = tool * Vector3.up, fingers = Quaternion.AngleAxis(38 * side, back) * (tool * Vector3.forward), r = back * side;
        Vector3 up = Vector3.ProjectOnPlane(-fingers, r).normalized;
        Quaternion q = Quaternion.LookRotation(Vector3.Cross(r, up), up);
        return new HandPose { position = at - q * Mirror(handleSpot, side), rotation = q, curl = 60, bend = new Vector2(62, 88), fist = .8f, point = 1 };
    }

    /// Once the hand is there, the tool goes wherever the hand really is.
    void MoveTool(Arm arm, Limb limb, Vector3 wrist, Quaternion rotation)
    {
        bool left = limb.side < 0;
        Transform tool = left ? fork : knife;
        if (!tool || arm.hold != Hold.Cutlery) return;
        if (arm.time >= 1) { if (left) forkHeld = true; else knifeHeld = true; }
        if (left ? !forkHeld : !knifeHeld) return;
        tool.SetPositionAndRotation(wrist + rotation * Mirror(handleSpot, limb.side), left ? forkTurn : knifeTurn);
    }

    Vector3 Local(float right, float up, float ahead) => (Right * right + Vector3.up * up + Forward * ahead).normalized;

    static Quaternion Pointing(Vector3 way) => Quaternion.LookRotation(way, Vector3.up);

    IEnumerator Take(Dish d)
    {
        carved = d;
        fork = d.Fork;
        knife = d.Knife;
        fork.SetParent(null, true);
        knife.SetParent(null, true);
        forkAt = fork.position; forkTurn = fork.rotation;
        knifeAt = knife.position; knifeTurn = knife.rotation;
        forkHeld = knifeHeld = false;
        Arms(Hold.Cutlery, Hold.Cutlery);
        for (float t = 0; t < 1.2f && fork && knife && !(forkHeld && knifeHeld); t += Time.deltaTime) yield return null;
    }

    /// Puts both back on the plate.
    IEnumerator LayDown(float seconds)
    {
        if (!fork || !knife || !carved) { DropCutlery(); yield break; }
        Cutlery.Spot(carved.transform, true, out var f, out var fTurn);
        Cutlery.Spot(carved.transform, false, out var k, out var kTurn);
        yield return MoveBoth(f, fTurn, k, kTurn, seconds, .03f, 1, 0);
        if (fork) GameAudio.Play(Sfx.Place, fork.position);
        DropCutlery();
    }

    /// The hands are empty from now on, whatever was going on.
    void DropCutlery()
    {
        if (morsel) Destroy(morsel.gameObject);
        if (carved) carved.TakeCutlery();
        fork = knife = null;
        carved = null;
        forkHeld = knifeHeld = false;
    }

    IEnumerator MoveBoth(Vector3 f, Quaternion fTurn, Vector3 k, Quaternion kTurn, float seconds, float arc, float uprightFrom, float uprightTo)
    {
        Vector3 f0 = forkAt, k0 = knifeAt;
        Quaternion f1 = forkTurn, k1 = knifeTurn;
        for (float t = 0; t < 1 && fork && knife;)
        {
            t = Mathf.Min(1, t + Time.deltaTime / seconds);
            float s = Mathf.SmoothStep(0, 1, t);
            Vector3 over = Vector3.up * (arc * Mathf.Sin(t * Mathf.PI));
            forkAt = Vector3.Lerp(f0, f, s) + over;
            knifeAt = Vector3.Lerp(k0, k, s) + over;
            forkTurn = Quaternion.Slerp(f1, fTurn, s);
            knifeTurn = Quaternion.Slerp(k1, kTurn, s);
            Cutlery.Roll(knife, Mathf.Lerp(uprightFrom, uprightTo, s));
            yield return null;
        }
    }

    /// One bite. With 'more' to come, fork and knife stay in the hands.
    IEnumerator Carve(Servable what, float eaten, bool more)
    {
        var d = what.Dish;
        Vector3 plate = what.transform.position;
        d.CutFrom(-Right);
        LookAt(plate + Vector3.up * .03f, 2);
        wantLean = 6;
        armsTime = 99;
        bool fresh = !fork;
        if (fresh) yield return Take(d);

        // the fork holds the end of the fish, the knife goes beside it
        Vector3 forkDown = Local(.52f, -.62f, .6f), knifeDown = Local(-.5f, -.52f, .72f);
        d.NextBite(eaten - 1f / Mouthfuls, eaten, out Vector3 stab, out Vector3 cut);
        Vector3 forkOn = stab - forkDown * Cutlery.Reach, knifeOn = cut - knifeDown * (Cutlery.Reach * .74f);
        yield return MoveBoth(forkOn - forkDown * .035f, Pointing(forkDown), knifeOn + Vector3.up * .04f, Pointing(knifeDown), .42f, .025f, fresh ? 0 : 1, 1);
        yield return MoveBoth(forkOn, Pointing(forkDown), knifeOn + Vector3.up * .012f, Pointing(knifeDown), .13f, 0, 1, 1);
        for (float t = 0; t < 1 && fork; t += Time.deltaTime / .8f)
        {
            knifeAt = knifeOn + Vector3.up * (.012f * (1 - t)) + Vector3.ProjectOnPlane(knifeDown, Vector3.up).normalized * (Mathf.Sin(t * Mathf.PI * 6) * .017f);
            yield return null;
        }
        if (!what || !fork) { DropCutlery(); wantLean = 0; yield break; }
        what.SetEaten(eaten);
        morsel = Cutlery.Piece(fork, d.Skin);

        // up to the mouth, while the knife waits beside the plate
        Vector3 knifeWait = plate + Right * .175f - Forward * .1f + Vector3.up * .085f, from = forkAt, knifeFrom = knifeAt;
        Quaternion fromTurn = forkTurn, knifeFromTurn = knifeTurn, waitTurn = Pointing(Local(-.6f, -.3f, .72f));
        wantLean = 4;
        for (float t = 0; t < 1 && fork; t += Time.deltaTime / .62f)
        {
            float s = Mathf.SmoothStep(0, 1, t);
            ToMouth(s, 0);
            knifeAt = Vector3.Lerp(knifeFrom, knifeWait, s);
            knifeTurn = Quaternion.Slerp(knifeFromTurn, waitTurn, s);
            bite = Mathf.InverseLerp(.5f, .95f, t) * .75f;
            yield return null;
        }
        for (float t = 0; t < 1 && fork; t += Time.deltaTime / .14f) { ToMouth(1, t * .03f); yield return null; }
        GameAudio.Play(Sfx.Bite, Mouth);
        if (morsel) Destroy(morsel.gameObject);
        for (float t = 0; t < 1 && fork; t += Time.deltaTime / .2f) { ToMouth(1, (1 - t) * .03f); bite = .75f * (1 - t); yield return null; }
        bite = 0;
        chew = .6f;
        wantLean = 0;
        if (!fork || !what) { DropCutlery(); yield break; }
        LookAt(plate + Forward * .6f + Vector3.up * .5f, 1.2f);
        yield return MoveBoth(plate - Right * .175f - Forward * .1f + Vector3.up * .085f, Pointing(Local(.6f, -.3f, .72f)), knifeWait, waitTurn, .5f, .01f, 1, 1);
        if (!more) yield return LayDown(.5f);

        void ToMouth(float s, float into)
        {
            Vector3 way = Local(.74f, .1f, -.62f), at = Mouth - way * (Cutlery.Reach - .012f - into) + Forward * .012f;
            // turned over to the right, never through the chest
            Vector3 p = Vector3.Lerp(from, at, s);
            p.y = Mathf.Lerp(from.y, at.y, Mathf.Pow(s, .75f));
            forkAt = p + (Forward * .06f - Right * .03f) * Mathf.Sin(s * Mathf.PI);
            forkTurn = Quaternion.Slerp(fromTurn, Pointing(way), Mathf.InverseLerp(.1f, .95f, s));
        }
    }
}
