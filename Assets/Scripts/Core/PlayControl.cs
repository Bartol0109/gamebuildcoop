using System.Collections.Generic;
using UnityEngine;

/// Who has the controls. As long as nobody holds them the player walks around with the cursor locked;
/// a menu or a kitchen station holds them while it is open, and everything comes back when the last one lets go.
public static class PlayControl
{
    static readonly HashSet<Object> holders = new HashSet<Object>();

    public static bool Walking => holders.Count == 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => holders.Clear();

    public static void Hold(Object who) { holders.Add(who); ApplyCursor(); }
    public static void Release(Object who) { if (holders.Remove(who)) ApplyCursor(); }

    public static void ApplyCursor()
    {
        Cursor.lockState = Walking ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !Walking;
    }
}
