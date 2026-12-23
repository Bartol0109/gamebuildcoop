using UnityEngine;

/// Decides who does which job. A player always comes first; a job no player has may be done by an AI employee.
/// Only asks who is here right now, so a player who joins, leaves or changes jobs needs nothing special.
public class StaffManager : MonoBehaviour
{
    public static StaffManager Instance { get; private set; }

    [Tooltip("The AI chef cooks whenever no player is the chef.")]
    public bool aiChef = true;
    [Tooltip("The AI bartender makes the drinks whenever no player is the bartender.")]
    public bool aiBartender = true;
    [Tooltip("The AI waiter looks after the guests whenever no player is a waiter.")]
    public bool aiWaiter = true;
    public ChefAI chef;
    public BartenderAI bartender;
    public WaiterAI waiter;

    StaffAI[] employees;
    public StaffAI[] Employees => employees ??= new StaffAI[] { chef, bartender, waiter };

    void Awake() => Instance = this;

    /// A player who chose a job in the main menu starts where the work is, and nobody else is standing there.
    void Start()
    {
        if (waiter && HasPlayer(waiter.Role)) waiter.gameObject.SetActive(false);       // players who wait on tables start at the beach, as always
        if (PlayerRoles.Chosen == null || PlayerRoles.All.Count == 0) return;
        var player = PlayerRoles.All[0];
        foreach (var ai in Employees)
        {
            if (!ai || ai == waiter || ai.Role != player.Current) continue;
            ai.gameObject.SetActive(false);
            var motor = player.GetComponent<WaiterMotor>();
            motor.Teleport(ai.idleSpot.position + Vector3.up * .02f);
            motor.SetView(ai is ChefAI ? 0 : ai.idleSpot.eulerAngles.y, 6);       // the bartender looks out, the chef at the stoves
            player.GetComponent<PlayerInteractor>().tray.Snap();
        }
    }

    readonly float[] since = new float[3];
    /// What somebody is in the middle of is finished first, but not for longer than this.
    const float Last = 6;

    /// Whoever's job a player has taken goes; back to work as soon as the job is free again.
    void Update()
    {
        // in a friend's game the host says who is there
        for (int i = 0; i < Employees.Length && !Coop.IsGuest; i++)
        {
            var ai = Employees[i];
            if (!ai || !ai.gameObject.activeSelf || ai == waiter && waiter.Robot || !HasPlayer(ai.Role)) { since[i] = 0; continue; }
            since[i] += Time.deltaTime;
            if (since[i] > Last || since[i] > .1f && !ai.Holding && (ai.Doing is "Idle" or "ReturningToIdle")) ai.GoHome();
        }
        foreach (var ai in Employees) if (ai && !ai.gameObject.activeSelf && AiMayWork(ai.Role)) ai.Restart();
    }

    public bool HasPlayer(PlayerRole role)
    {
        foreach (var p in PlayerRoles.All) if (p.Current == role) return true;
        return false;
    }

    public bool AiMayWork(PlayerRole role) => role switch
    {
        PlayerRole.Chef => aiChef && !HasPlayer(role),
        PlayerRole.Bartender => aiBartender && !HasPlayer(role),
        // a robot also helps a player who is the waiter
        _ => aiWaiter && waiter && (waiter.Robot ? waiter.Robot.Works : !HasPlayer(role)),
    };
}
