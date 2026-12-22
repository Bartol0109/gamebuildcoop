using UnityEngine;

/// Layer numbers and the physics rules between them.
public static class GameLayers
{
    public const int World = 0;
    public const int Player = 8;
    public const int Tray = 9;
    public const int Carryable = 10;
    /// Items resting on the tray. They ignore the player's body so the two can't push each other.
    public const int OnTray = 11;

    /// Pieces of broken food. They never get in the player's or the tray's way.
    public const int Debris = 12;

    /// The local player's own head: their camera leaves it out, every other camera sees it.
    public const int LocalHead = 13;

    /// Cups on a stand, taps, handles: only the tray keeps out of them. They hide nothing and nobody bumps into them.
    public const int TrayOnly = 2;

    /// Invisible walls at the water: they stop only the player himself. The tray and what he looks at go through.
    public const int Edge = 4;

    public const int WorldMask = 1 << World;
    public const int TrayStops = 1 << World | 1 << TrayOnly;
    public const int TrayMask = 1 << Tray;
    public const int ItemMask = 1 << Carryable | 1 << OnTray;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Apply()
    {
        Physics.IgnoreLayerCollision(Player, Tray);
        Physics.IgnoreLayerCollision(Player, OnTray);
        foreach (int other in new[] { Player, Tray, Carryable, OnTray }) Physics.IgnoreLayerCollision(Debris, other);
        foreach (int other in new[] { World, Player, Tray, Carryable, OnTray, Debris }) Physics.IgnoreLayerCollision(TrayOnly, other);
        foreach (int other in new[] { Tray, Carryable, OnTray, Debris }) Physics.IgnoreLayerCollision(Edge, other);
        Time.fixedDeltaTime = 0.01f;            // small items on a moving tray need fine steps
        Physics.defaultContactOffset = 0.004f;
    }
}
