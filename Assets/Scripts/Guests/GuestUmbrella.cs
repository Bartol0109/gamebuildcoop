using UnityEngine;

/// Whoever walks in the rain opens an umbrella, and closes it under a roof.
public partial class Guest
{
    [Tooltip("From the head's joint to the top of hair or hat.")]
    public float crown = .5f;

    Brolly brolly;
    bool brollyOut, brollyUp;
    float wetFor, dryFor, roofCheck, brollyTop;
    bool roofed;
    Soft leanX, leanZ;

    /// Walking about with a hand free for it.
    bool WantsUmbrella => Weather.Raining && !Nimble && !House && Current == State.Walking && !IsLounging && sit < .05f && room && room.brolly
        && (right.hold is Hold.Swing or Hold.Hips or Hold.Umbrella || right.hold == Hold.Wave && brollyOut);

    void Umbrella(float dt)
    {
        if (Nimble || !Weather.Raining && !brollyOut) return;
        if ((roofCheck -= dt) < 0) { roofCheck = .25f; roofed = SeatingManager.UnderRoof(position); }
        bool want = WantsUmbrella && !roofed;
        wetFor = want ? wetFor + dt : 0;
        dryFor = want ? 0 : dryFor + dt;
        if (!brollyOut && wetFor > .3f + seed % 1 * 1.6f) TakeUmbrella(false);
        if (!brollyOut) return;
        // the hand comes up first, then it opens
        bool up = want || brollyUp && dryFor < .4f && Current == State.Walking && right.hold == Hold.Umbrella;
        if (up && !brollyUp && right.hold == Hold.Umbrella && right.time > .8f) { brollyUp = true; GameAudio.Play(Sfx.Snap, position); }
        if (!up) brollyUp = false;
        if (!up && brolly.Open <= 0) PutUmbrellaAway();
    }

    void TakeUmbrella(bool open)
    {
        if (!brolly)
        {
            brolly = Instantiate(room.brolly, transform);
            brolly.Dye(Mathf.FloorToInt(seed * 7));
        }
        brolly.gameObject.SetActive(true);
        brolly.transform.localScale = Vector3.one * .01f;      // until the hand has it
        if (open) brolly.Snap(true);
        brollyOut = true;
        brollyUp = open;
        brollyTop = 0;
        Change(right, Hold.Umbrella);
    }

    void PutUmbrellaAway()
    {
        brollyOut = brollyUp = false;
        if (brolly) brolly.Hide();
        if (right.hold == Hold.Umbrella) Change(right, Hold.Swing);
    }

    /// Upright, a little over the head, and it lags behind when they set off or stop. Called once the hand is where it is.
    void PlaceUmbrella(Vector3 wrist, Limb limb, Quaternion turn, float dt)
    {
        if (!brollyOut) return;
        float size = limb.Length / .57f;
        Vector3 hand = wrist - limb.end.up * (.085f * size) - turn * Vector3.right * (limb.side * .03f);
        float top = head.position.y + crown + .25f - hand.y;
        brollyTop = brollyTop == 0 ? top : Mathf.Lerp(brollyTop, top, 1 - Mathf.Exp(-5 * dt));
        Vector3 over = Quaternion.Inverse(turn) * (head.position - hand) * .4f, pace = Quaternion.Inverse(turn) * velocity;
        leanX.To(over.x, .12f, dt);
        leanZ.To(over.z + pace.z * .06f + Mathf.Sin(2 * Mathf.PI * phase * 2) * .012f * stride.value, .16f, dt);
        var lean = turn * Quaternion.FromToRotation(Vector3.up, new Vector3(leanX.value, brollyTop, leanZ.value));
        brolly.Hold(hand, lean, brollyTop, brollyUp, dt);
    }
}
