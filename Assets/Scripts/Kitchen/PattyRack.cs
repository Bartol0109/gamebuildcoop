using System.Collections.Generic;
using UnityEngine;

/// The board beside the grill with room for a few low stacks of meat. Every piece stays the same object all the way,
/// with its own doneness. Used by the grill, by the burger table, by hand and by the AI chef.
public class PattyRack : Interactable
{
    [Tooltip("The bottom of each stack.")]
    public Transform[] places;
    public int perPlace = 3;
    [Tooltip("How much higher each piece lies, in metres.")]
    public float thickness = .045f;

    List<Patty>[] stacks;
    readonly HashSet<Patty> landing = new HashSet<Patty>();

    public int Capacity => places.Length * perPlace;
    public int Count { get { int n = 0; foreach (var s in stacks) n += s.Count; return n; } }
    public bool HasRoom => Count < Capacity;
    public int Height(int place) => stacks[place].Count;
    public Patty Top(int place) => stacks[place].Count > 0 ? stacks[place][stacks[place].Count - 1] : null;

    void Awake()
    {
        stacks = new List<Patty>[places.Length];
        for (int i = 0; i < stacks.Length; i++) stacks[i] = new List<Patty>();
    }

    public IEnumerable<Patty> Patties { get { foreach (var s in stacks) foreach (var p in s) if (p) yield return p; } }
    public bool Has(Patty p) { foreach (var s in stacks) if (s.Contains(p)) return true; return false; }

    /// Where the next piece on this stack would lie.
    public bool Next(int place, out Vector3 spot)
    {
        spot = Spot(place, stacks[place].Count);
        return stacks[place].Count < perPlace;
    }

    Vector3 Spot(int place, int level) => places[place].position + Vector3.up * (level * thickness);

    /// The first stack is filled before the second is begun, unless one is asked for.
    public bool Add(Patty p, int prefer = -1)
    {
        if (Has(p)) return true;
        int at = prefer >= 0 && stacks[prefer].Count < perPlace ? prefer : -1;
        for (int i = 0; i < stacks.Length && at < 0; i++) if (stacks[i].Count < perPlace) at = i;
        if (at < 0) return false;
        p.Item.Pin(true);
        stacks[at].Add(p);
        landing.Add(p);
        return true;
    }

    /// Takes a piece out, also from the middle; what lay above it comes down. It stays pinned for whoever took it.
    public void Remove(Patty p)
    {
        foreach (var s in stacks) s.Remove(p);
        landing.Remove(p);
    }

    /// A well done piece, from the top if possible; or null.
    public Patty Best()
    {
        for (int i = 0; i < stacks.Length; i++) if (Top(i) && Top(i).State == PattyState.Cooked) return Top(i);
        foreach (var p in Patties) if (p.State == PattyState.Cooked) return p;
        return null;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt == 0) return;
        if (Coop.IsGuest) { Mirror(); return; }
        for (int i = 0; i < stacks.Length; i++)
        {
            stacks[i].RemoveAll(p => !p);
            for (int k = 0; k < stacks[i].Count; k++)
            {
                var p = stacks[i][k];
                Vector3 to = Spot(i, k);
                p.transform.position = Vector3.MoveTowards(Vector3.Lerp(p.transform.position, to, 1 - Mathf.Exp(-16 * dt)), to, dt * .12f);
                p.transform.rotation = Quaternion.Slerp(p.transform.rotation, Quaternion.Euler(0, p.transform.eulerAngles.y, 0), 1 - Mathf.Exp(-14 * dt));
                if ((p.transform.position - to).sqrMagnitude > .00002f || !landing.Remove(p)) continue;
                GameAudio.Play(Sfx.Place, to);
                for (int j = 0; j <= k; j++) stacks[i][j].Item.Squash(1.8f * (j + 1) / (k + 1));
            }
        }
    }

    /// In the game of a friend: whatever the host has put there.
    void Mirror()
    {
        for (int i = 0; i < stacks.Length; i++)
        {
            stacks[i].Clear();
            foreach (var p in Patty.All)
            {
                Vector3 d = p.transform.position - places[i].position;
                if (p.Item && p.Item.Distant && d.y > -.03f && d.y < perPlace * thickness && new Vector2(d.x, d.z).magnitude < .05f) stacks[i].Add(p);
            }
            stacks[i].Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));
        }
    }

    public void Clear()
    {
        foreach (var s in stacks) { foreach (var p in s) if (p) Destroy(p.gameObject); s.Clear(); }
        landing.Clear();
    }

    // ------------------------------------------------------------------ by hand
    Patty LookedAt(PlayerInteractor p)
    {
        Patty best = null;
        float least = 99;
        for (int i = 0; i < stacks.Length; i++)
        {
            var top = Top(i);
            if (!top) continue;
            float a = Vector3.Angle(p.view.forward, top.transform.position - p.Eye);
            if (a < least) { least = a; best = top; }
        }
        return best;
    }

    static Patty Mine(PlayerInteractor p) => p.Holds<Patty>();

    public override bool ClickToo => true;
    public override string Prompt(PlayerInteractor p)
    {
        if (Mine(p)) return HasRoom ? "Stack Patty" : "Both patty stacks are full";
        var top = p.HandFree ? LookedAt(p) : null;
        return top ? $"Take Patty ({top.Description})" : null;
    }

    public override bool Usable(PlayerInteractor p) => !Mine(p) || HasRoom;

    public override void Interact(PlayerInteractor p)
    {
        var mine = Mine(p);
        if (mine)
        {
            if (!HasRoom) return;
            p.Take(mine.Item);
            Add(mine);
            return;
        }
        var top = LookedAt(p);
        if (!top || !p.HandFree) return;
        Remove(top);
        top.Item.Pin(false);
        p.Give(top.Item);
        GameAudio.Play(Sfx.Pick, top.transform.position);
    }

    public override void Glow(Material material, float strength)
    {
        for (int i = 0; i < stacks.Length; i++)
            if (Top(i)) foreach (var f in Top(i).GetComponentsInChildren<MeshFilter>()) Draw(f.sharedMesh, f.transform.localToWorldMatrix, material, strength);
    }
}
