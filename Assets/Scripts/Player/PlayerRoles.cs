using System;
using System.Collections.Generic;
using UnityEngine;

/// New jobs are added here; what each may do is asked with PlayerRoles.Can.
/// DefaultPlayer is the waiter.
public enum PlayerRole { DefaultPlayer, Chef, Bartender }

/// Which job one player has at the moment. There is one of these for every player in the game; when a player leaves,
/// the job is free again by itself.
public class PlayerRoles : MonoBehaviour
{
    /// All players who are here.
    public static readonly List<PlayerRoles> All = new List<PlayerRoles>();

    [SerializeField] PlayerRole role = PlayerRole.DefaultPlayer;

    /// What was picked in the main menu; empty when the restaurant was started without it.
    public static PlayerRole? Chosen { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() => Chosen = null;

    public PlayerRole Current => role;
    public event Action<PlayerRole> Changed;

    public static string Name(PlayerRole r) => r == PlayerRole.DefaultPlayer ? "Waiter" : r.ToString();

    void Awake() => role = Chosen ?? role;

    void OnEnable() => All.Add(this);

    void OnDisable()
    {
        All.Remove(this);
        GiveUpWork();
    }

    public void Set(PlayerRole value)
    {
        if (role == value) return;
        GiveUpWork();
        role = value;
        Changed?.Invoke(value);
    }

    /// Whatever was started goes back to whoever has the job next.
    void GiveUpWork()
    {
        if (role == PlayerRole.DefaultPlayer) return;
        var me = GetComponent<PlayerInteractor>();
        if (me && me.IsRemote) { if (me.Remote.At) me.Remote.At.Leave(); }
        else if (Station.Active && (Station.Active.User == me || Station.Active.Viewing)) Station.Active.Leave();
        if (OrderManager.Instance) OrderManager.Instance.Release(me);
    }

    /// DefaultPlayer work is open to everybody.
    public bool Can(PlayerRole work) => work == PlayerRole.DefaultPlayer || role == work;
}
