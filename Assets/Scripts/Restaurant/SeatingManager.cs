using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Knows every chair and hands each one to a single guest.
public class SeatingManager : MonoBehaviour
{
    public Seat[] seats;

    IGrouping<Transform, Seat>[] tables;

    readonly HashSet<Transform> dry = new HashSet<Transform>();

    /// Which tables have a roof or a parasol over every chair.
    void Start()
    {
        foreach (var t in tables)
            if (t.All(s => Physics.Raycast(s.transform.position + Vector3.up * 1.6f, Vector3.up, 6, GameLayers.WorldMask, QueryTriggerInteraction.Ignore))) dry.Add(t.Key);
    }

    /// 0 under a roof, 1 under a parasol, 2 in the open.
    readonly Dictionary<Transform, int> exposed = new Dictionary<Transform, int>();
    static readonly RaycastHit[] above = new RaycastHit[8];

    /// Is there a roof over this spot? Parasols and trees don't count.
    public static bool UnderRoof(Vector3 p)
    {
        int n = Physics.RaycastNonAlloc(p + Vector3.up * 1.2f, Vector3.up, above, 8, GameLayers.WorldMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
            for (var t = above[i].transform; t; t = t.parent) if (t.name is "Roof" or "Building" or "Cove Bar") return true;
        return false;
    }

    int Exposed(Transform table)
    {
        if (!exposed.TryGetValue(table, out int e)) exposed[table] = e = UnderRoof(table.position) ? 0 : dry.Contains(table) ? 1 : 2;
        return e;
    }

    /// Would it help to move, now that it rains?
    public bool CanBeDrier(Transform table) => Exposed(table) > 0;

    /// A chair under a roof, or at least under a parasol; for two at the same table if there is one.
    public bool ReserveDrier(Guest a, Guest b, Transform than, out Seat seatA, out Seat seatB)
    {
        seatA = seatB = null;
        int now = Exposed(than), need = b ? 2 : 1;
        var better = tables.Where(t => Exposed(t.Key) < now && t.Any(s => !s.Taken)).OrderBy(t => t.Count(s => !s.Taken) < need).ThenBy(t => Exposed(t.Key)).ThenBy(t => t.Count(s => s.Taken)).ThenBy(_ => Random.value).FirstOrDefault();
        if (better == null) return false;
        var chairs = better.Where(s => !s.Taken).OrderBy(_ => Random.value).ToList();
        (seatA = chairs[0]).Taken = a;
        if (b && chairs.Count > 1) (seatB = chairs[1]).Taken = b;
        return true;
    }

    public int DryTables => dry.Count;
    /// In the rain nobody sits down in the open while there is another table.
    int Wet(Transform table) => Weather.Raining ? Exposed(table) : 0;

    public int FreeSeats { get { int n = 0; foreach (var s in seats) if (!s.Taken) n++; return n; } }
    public IReadOnlyList<IGrouping<Transform, Seat>> Tables => tables;

    void Awake()
    {
        tables = seats.GroupBy(s => s.table).ToArray();
        foreach (var t in tables) t.Key.gameObject.AddComponent<TableService>().Set(t.ToArray());
    }

    /// Is there a table where two can sit down together?
    public bool HasTableForTwo => tables.Any(t => t.Count(s => !s.Taken) > 1);

    /// Two chairs at one table, across from each other if possible. An empty table comes first.
    public bool ReservePair(Guest a, Guest b, out Seat seatA, out Seat seatB)
    {
        seatA = seatB = null;
        var free = tables.Where(t => t.Count(s => !s.Taken) > 1).OrderBy(t => Wet(t.Key)).ThenBy(t => t.Count(s => s.Taken)).ThenBy(_ => Random.value).FirstOrDefault();
        if (free == null) return false;
        var chairs = free.Where(s => !s.Taken).OrderBy(_ => Random.value).ToList();
        var first = chairs[0];
        seatA = first;
        seatB = chairs.Skip(1).OrderBy(s => (s.side != first.side ? 0 : 2) + (s.end == first.end ? 0 : 1)).First();
        seatA.Taken = a;
        seatB.Taken = b;
        return true;
    }

    /// Gives the guest a chair and marks it as taken at once. An empty table comes first.
    public bool Reserve(Guest guest, out Seat seat)
    {
        seat = null;
        var free = tables.Where(t => t.Any(s => !s.Taken)).ToList();
        if (free.Count == 0) return false;
        int best = free.Min(t => Wet(t.Key));
        free.RemoveAll(t => Wet(t.Key) > best);
        var empty = free.Where(t => t.All(s => !s.Taken)).ToList();
        var table = (empty.Count > 0 ? empty : free)[Random.Range(0, empty.Count > 0 ? empty.Count : free.Count)];
        var chairs = table.Where(s => !s.Taken).ToList();
        seat = chairs[Random.Range(0, chairs.Count)];
        seat.Taken = guest;
        return true;
    }
}
