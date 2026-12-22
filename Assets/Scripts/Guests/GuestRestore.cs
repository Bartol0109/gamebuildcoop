using UnityEngine;

/// Straight onto a chair, for a game that is being loaded: no walk to the table, no chair pulled out.
public partial class Guest
{
    /// Whatever they were doing stops at once, off the lounger too.
    public void Halt()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
        loungePhase = LoungePhase.None;
        loungerTarget = null;
        pendingRestaurantGetUp = false;
        SetDorsalFinTuck(0);
    }

    public void SitNow(Seat seat)
    {
        Halt();
        Appear(seat.Point(0, -Seat.Open + Step), seat.Point(0, 1));
        PutUmbrellaAway();
        Seat = seat;
        seat.Taken = this;
        seat.Slide(Tucked);
        Vector3 p = seat.Middle + seat.Forward * SeatForward;
        position = new Vector3(p.x, position.y, p.z);
        yaw = seat.Yaw;
        sit = seatFeet = 1;
        velocity = push = Vector3.zero;
        poseKnown = false;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        Set(State.Seated);
        RestArms(true);
        Pose(.02f);
    }
}
