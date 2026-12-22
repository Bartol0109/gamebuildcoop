using System.Collections;
using UnityEngine;

/// Out of a house and back into one: there is no walkable floor behind the door, so these few steps go straight.
public partial class Guest
{
    /// The house they are in, or whose door they are just walking through.
    public HouseDoor House { get; private set; }
    /// The one they came out of last, and the one they are walking home to.
    public HouseDoor CameFrom { get; private set; }
    public HouseDoor HomeTo { get; private set; }
    /// Inside, and the door is shut behind them: nobody sees them any more.
    public bool Home { get; private set; }
    /// Well inside, so the door may close.
    public bool ShutsDoor { get; private set; }
    /// Where they are, or the place in front of the house they are in.
    public Vector3 Outdoors => House ? House.Spot : position;

    /// In the room behind the door from now on. Wherever they are sent next, they walk out first.
    public void AppearIn(HouseDoor door)
    {
        Appear(door.Inside, door.Spot);
        PutUmbrellaAway();
        House = CameFrom = door;
        ShutsDoor = true;           // until they set off
        door.Turn(this);
    }

    public void GoHome(HouseDoor door, float pace)
    {
        Pace = pace;
        HomeTo = door;
        Run(GoingHome(door));
    }

    /// Whatever they had to do with a house is over.
    void ForgetHouse()
    {
        if (House) House.Leave(this);
        House = HomeTo = null;
        Home = ShutsDoor = false;
    }

    IEnumerator GoingHome(HouseDoor door)
    {
        yield return Travel(door.Spot);
        HomeTo = door;
        if (!door || !door.isActiveAndEnabled || Flat(position - door.Spot).magnitude > 1.5f) yield break;
        Set(State.Walking);
        House = door;
        while (!door.Turn(this) || door.Openness < .75f) { Advance(Vector3.zero, Heading(door.Inside - position)); yield return null; }
        for (Vector3 to; (to = Flat(door.Inside - position)).magnitude > .1f;)
        {
            // first to the middle of the door, then through it
            if (door.Out(position) > .35f) to = Flat(door.Inside + (door.Spot - door.Inside).normalized * (door.Out(position) + 1.1f) - position);
            Through(to);
            yield return null;
        }
        ShutsDoor = true;
        while (door.Openness > 0) { Advance(Vector3.zero, yaw); yield return null; }
        Home = true;
    }

    IEnumerator ComeOut()
    {
        var door = House;
        Home = ShutsDoor = false;
        while (door && door.Out(position) < .8f)
        {
            if (!door.Turn(this) || door.Openness < .75f && door.Out(position) < 0) Advance(Vector3.zero, Heading(door.Spot - position));
            else Through(Flat(door.Spot - position));
            yield return null;
        }
        ForgetHouse();
    }

    /// Others waiting outside make way, the player doesn't.
    void Through(Vector3 to)
    {
        patience = 7;
        Advance(to.normalized * (walkSpeed * Mathf.Clamp(Pace, .85f, 1.3f) * Mathf.Clamp(to.magnitude / .3f, .3f, 1)), Heading(to));
        patience = 0;
    }
}
