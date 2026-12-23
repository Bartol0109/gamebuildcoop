using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using UnityEngine;
using UnityEngine.SceneManagement;

/// A game together. One player is the host: the world is his, he keeps the clock, the guests and the money, and his game is saved.
/// The others join him and are told what happens there. Lives from the main menu until the session ends.
public class Coop : MonoBehaviour
{
    public enum Kind : byte
    {
        Hello, Welcome, Refused, Joined, Left, Started, Place, Pose, World,
        /// A guest has loaded the restaurant and wants to know everything.
        Ready,
        Ask, WhatIs, Bodies, Props, Stage, Customer, Look, Shape, PropGone, Words, Sound, Paid,
        // ---- a friend about what he carries and does
        Mine, Claim, Release, Broke, Use, Point, Button, Wants, Struck, Fished, Order, Moves,
        // ---- the host about that, and about the kitchen
        Given, Taken, Freed, Shards, Prompt, At, Drag, Bench, Gears, Fryer, Stock, Say, Tone,
        // ---- the host about what is ridden, bought and delivered
        Scooter, Keeper, Along, Goods, Van, Keeps,
    }

    /// What a guest can ask the host to do.
    public enum Wish : byte { Greet, Attend, Accept, Hello, Rope }

    public class Mate
    {
        public int id;
        public string name;
        /// Known by the host only, so that he finds him in the saved game again.
        public string key;
        /// The last place where he stood on his own feet.
        public Vector3? foot;
        public float yaw;
        public PlayerRole role;
        public RemotePlayer body;
        /// Has loaded the restaurant.
        public bool ready;
    }

    /// Only tests use another one.
    public static ushort Port = 7777;
    public const int MostPlayers = 4;
    /// Goes up whenever the messages change, so that two different versions never talk past each other.
    const int Version = 5;
    const float PosesPerSecond = 20, WorldPerSecond = 2;

    public static Coop Instance { get; private set; }
    public static bool Active => Instance;
    public static bool IsHost => Instance && Instance.host;
    /// Plays in somebody else's world: nothing is decided or saved here.
    public static bool IsGuest => Instance && !Instance.host;
    /// Why the last session ended, for the main menu.
    public static string Notice { get; set; }

    /// 0 for the host.
    public int Me { get; private set; }
    /// A guest has been let in.
    public bool Welcomed { get; private set; }
    /// The host is in the restaurant, so a guest can come along.
    public bool HostPlays { get; private set; }
    public readonly List<Mate> Mates = new List<Mate>();
    public int Players => Mates.Count + 1;

    NetLink link;
    public long Sent => link.Sent;
    bool host, leaving;
    float untilPose, untilWorld;
    CoopWorld world;
    readonly MemoryStream buffer = new MemoryStream();
    BinaryWriter pen;

    static bool Playing => SceneManager.GetActiveScene().name == SceneLoader.Restaurant;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Forget() { Instance = null; Notice = null; Speaker = null; }

    // ------------------------------------------------------------------ beginning and end
    public static bool HostGame()
    {
        Leave(null);
        var c = Create(true);
        if (c.link.Listen(Port)) return true;
        Leave("Port " + Port + " is already in use on this computer");
        return false;
    }

    /// An invite code, or an address with or without a port.
    public static bool Join(string where)
    {
        Leave(null);
        where = where.Trim();
        ushort port = Port, key = 0;
        if (Invite.Looks(where))
        {
            if (!Invite.Read(where, out where, out port, out key)) { Leave("There is a mistake in that invite code"); return false; }
        }
        else if (where.LastIndexOf(':') is var at && at > 0 && ushort.TryParse(where.Substring(at + 1), out ushort own)) (where, port) = (where.Substring(0, at), own);
        var c = Create(false);
        c.key = key;
        if (RelayWay.Ready && RelayWay.Looks(where)) { c.Follow(where); return true; }
        if (c.link.Connect(where, port)) return true;
        Leave("That address doesn't work");
        return false;
    }

    // ------------------------------------------------------------------ friends from the internet
    IWay router;
    ushort key;
    /// Null while the game is only open for the same house.
    public IWay Way => router;

    /// To the host with this code of the relay.
    async void Follow(string code)
    {
        try
        {
            var place = await RelayWay.Find(code);
            if (Instance == this && !link.Connect(place)) End("The connection could not be opened");
        }
        catch (Exception e) { if (Instance == this) End(RelayWay.Words(e)); }
    }

    /// Lets friends from the internet in, until the session ends. They need the code.
    public void OpenWay()
    {
        if (!host || router != null && router.Now != Router.Step.Failed) return;
        if (RelayWay.Ready) { router = new RelayWay(MostPlayers - 1, link.Listen); return; }
        if (router == null) key = Invite.NewKey();
        router = new Router(Port, key);
    }

    // ------------------------------------------------------------------ who is who
    const string NameKey = "coop.name", IdKey = "coop.id";
    const int NameLength = 16;

    /// What the others see above the head. Empty = a number.
    public static string MyName { get => Clean(PlayerPrefs.GetString(NameKey, "")); set => PlayerPrefs.SetString(NameKey, Clean(value)); }

    /// Made up once on every computer; only the host is told.
    public static string MyId
    {
        get
        {
            if (id != null) return id;
            id = PlayerPrefs.GetString(IdKey, "");
            if (id == "") PlayerPrefs.SetString(IdKey, id = Guid.NewGuid().ToString("N"));
            return id;
        }
        set => id = value;
    }
    static string id;

    static string Clean(string s)
    {
        s = new string((s ?? "").Where(c => !char.IsControl(c) && c != '<' && c != '>').ToArray()).Trim();
        return s.Length > NameLength ? s.Substring(0, NameLength).Trim() : s;
    }

    /// The job this friend had in the game of the host; null when he is new there.
    public PlayerRole? Before { get; private set; }

    static byte RoleOf(Mate m) => SaveGame.Known(m.key) is { } f ? (byte)f.role : byte.MaxValue;
    void ReadRole(byte r) { if (r < 3) PlayerRoles.Chosen = Before = (PlayerRole)r; }

    /// The host is just doing something for this friend: what would be said on the screen is for him.
    public static Mate Speaker { get; set; }

    public static bool Whisper(string text)
    {
        if (!IsHost || Speaker == null) return false;
        Instance.Tell(Kind.Say, w => w.Write(text), true, Speaker.id);
        return true;
    }

    public static bool Whisper(Sfx name)
    {
        if (!IsHost || Speaker == null) return false;
        Instance.Tell(Kind.Tone, w => w.Write((byte)name), true, Speaker.id);
        return true;
    }

    /// Something everybody in the restaurant should know.
    public static void SayToAll(string text, Sfx? sound = null)
    {
        var before = Speaker;
        Speaker = null;
        GameUI.Say(text);
        if (sound != null) GameAudio.Play(sound.Value);
        Speaker = before;
        if (!IsHost) return;
        Instance.Tell(Kind.Say, w => w.Write(text), true);
        if (sound != null) Instance.Tell(Kind.Tone, w => w.Write((byte)sound.Value), true);
    }

    /// For the player who carries something: the one here, or a friend.
    public static void SayTo(int owner, string text)
    {
        if (IsHost && owner > 0) Instance.Tell(Kind.Say, w => w.Write(text), true, owner); else GameUI.Say(text);
    }

    public static void Broken(Carryable what, Vector3 velocity, float speed) { if (IsHost && Instance.world && Instance.AnyReady) Instance.world.Cast.TellBroken(what, velocity, speed); }
    public CoopCast Cast => world ? world.Cast : null;

    static Coop Create(bool host)
    {
        Notice = null;
        var c = new GameObject("Coop").AddComponent<Coop>();
        DontDestroyOnLoad(c.gameObject);
        Instance = c;
        c.host = c.Welcomed = host;
        c.pen = new BinaryWriter(c.buffer);
        c.link = new NetLink();
        c.link.Connected += c.Opened;
        c.link.Lost += c.Lost;
        c.link.Got += c.Read;
        c.link.RelayLost += () => (c.router as RelayWay)?.Lost();
        Application.runInBackground = true;      // the others go on while this window is not in front
        SceneManager.sceneLoaded += c.Loaded;
        return c;
    }

    public static void Leave(string why)
    {
        Notice = why;
        if (!Instance) return;
        var c = Instance;
        Instance = null;
        c.leaving = true;
        c.router?.Dispose();
        if (c.host) foreach (var m in c.Mates) SaveGame.Remember(m);
        SceneManager.sceneLoaded -= c.Loaded;
        // until the main menu is there, nobody starts to live on their own
        if (!c.host && Playing) foreach (var who in FindObjectsByType<CustomerController>(FindObjectsSortMode.None)) who.enabled = false;
        c.link.Dispose();
        foreach (var m in c.Mates) if (m.body) Destroy(m.body.gameObject);
        Application.runInBackground = false;
        Destroy(c.gameObject);
    }

    void OnApplicationQuit() { SaveGame.Now(); Leave(null); Router.Finish(); }
    void OnDestroy() { if (!leaving && link != null) { SceneManager.sceneLoaded -= Loaded; link.Dispose(); } }

    /// What to tell a friend in the same house. Empty without a network.
    public static string Address()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .OrderByDescending(n => n.GetIPProperties().GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
                .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => a.Address)
                .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)?.ToString() ?? "";
        }
        catch (Exception) { return ""; }
    }

    // ------------------------------------------------------------------ sending
    public byte[] Pack(Kind kind, Action<BinaryWriter> what = null)
    {
        buffer.SetLength(0);
        pen.Write((byte)kind);
        what?.Invoke(pen);
        pen.Flush();
        return buffer.ToArray();
    }

    void ToMates(byte[] bytes, bool surely, int except = -1)
    {
        foreach (var m in Mates.ToArray()) if (m.id != except) link.Send(m.id, bytes, surely);
    }

    // ---- for CoopCast: the host speaks to everybody who is there, or to one; a guest to the host
    public bool AnyReady => Mates.Exists(m => m.ready);
    public void Tell(byte[] bytes, bool surely, int only = -1, int except = -1)
    {
        if (!host) { link.Send(NetLink.HostEnd, bytes, surely); return; }
        foreach (var m in Mates.ToArray()) if (m.ready && m.id != except && (only < 0 || m.id == only)) link.Send(m.id, bytes, surely);
    }
    public void Tell(Kind kind, Action<BinaryWriter> what, bool surely, int only = -1) { if (!host || AnyReady) Tell(Pack(kind, what), surely, only); }

    public static void Ask(Wish wish, CustomerController about = null)
    {
        if (!IsGuest || !Instance.world) return;
        int who = about ? Instance.world.Cast.IndexOf(about) : 0;
        if (who >= 0) Instance.Tell(Kind.Ask, w => { w.Write((byte)wish); w.Write((byte)who); w.Write(about ? about.Id : 0); }, true);
    }

    public static void Heard(Transform head, float above, string words) { if (IsHost && Instance.world && Instance.AnyReady) Instance.world.Cast.Heard(head, above, words); }

    /// The rope is heard in every game anyway.
    public static void Sounded(Sfx name, Vector3 at)
    {
        if (!IsHost || name == Sfx.Rope || !RemotePlayer.All.Exists(r => (r.transform.position - at).sqrMagnitude < 28 * 28)) return;
        Instance.Tell(Kind.Sound, w => { w.Write((byte)name); w.Write(at); }, false);
    }

    void Grant(Mate who, BinaryReader r)
    {
        var wish = (Wish)r.ReadByte();
        var c = world.Cast.Customer(r.ReadByte());
        int visit = r.ReadInt32();
        Vector3 eye = who.body ? who.body.Eye : Vector3.zero;
        if (wish == Wish.Rope)
        {
            var place = RestaurantManager.Instance;
            if (place.IsOpen) place.Close(); else if (!DayCycle.Instance.Over) place.Open();
            return;
        }
        if (!c) return;
        if (wish == Wish.Hello) { if (c.TryGetComponent(out StreetTalk talk)) talk.SayHello(eye); return; }
        if (c.Id != visit) return;       // somebody else by now
        if (wish == Wish.Greet) c.Greet(eye);
        else if (wish == Wish.Attend) c.Attend(eye);
        else if (c.CanOrder) { c.Attend(eye); c.Accept(); }
    }

    void Opened(int end) { if (!host) link.Send(end, Pack(Kind.Hello, w => { w.Write(Version); w.Write(key); w.Write(MyName); w.Write(MyId); }), true); }

    void Lost(int end)
    {
        if (leaving) return;
        if (!host) { End(Welcomed ? "The host has left the game" : Notice ?? "Nobody answers at that address"); return; }
        var m = Mates.Find(x => x.id == end);
        if (m == null) return;
        Gone(m);
        ToMates(Pack(Kind.Left, w => w.Write((byte)end)), true);
    }

    /// Back to the main menu, which says why.
    void End(string why)
    {
        bool playing = Playing;
        Leave(why);
        if (playing) SceneLoader.Load(SceneLoader.MainMenu);
    }

    void Gone(Mate m)
    {
        if (host) SaveGame.Remember(m);
        Mates.Remove(m);
        if (host && world) world.Cast.Left(m);
        if (m.body) Destroy(m.body.gameObject);
        GameUI.Say(m.name + " has left");
        if (host) SaveGame.Now();
    }

    static string NameOf(int id) => id == 0 ? "Host" : "Player " + (id + 1);

    Mate Add(int id, string name)
    {
        var m = Mates.Find(x => x.id == id);
        if (m != null) return m;
        Mates.Add(m = new Mate { id = id, name = Clean(name) is { Length: > 0 } own ? own : NameOf(id) });
        return m;
    }

    // ------------------------------------------------------------------ receiving
    void Read(int from, BinaryReader r)
    {
        var kind = (Kind)r.ReadByte();
        if (host) FromGuest(from, kind, r); else FromHost(kind, r);
    }

    void FromGuest(int from, Kind kind, BinaryReader r)
    {
        var mate = Mates.Find(x => x.id == from);
        if (kind == Kind.Hello)
        {
            if (mate != null) return;
            string no = r.ReadInt32() != Version ? "The host has a different version of the game" : null, name = "", who = "";
            if (no == null)
            {
                ushort code = r.ReadUInt16();
                (name, who) = (r.ReadString(), r.ReadString());
                no = Players >= MostPlayers ? "The game is full" : router != null && code != key && link.FromOutside(from) ? "Ask the host for a new invite code" : null;
            }
            if (no != null) { link.Send(from, Pack(Kind.Refused, w => w.Write(no)), true); return; }
            var others = Mates.ToArray();
            mate = Add(from, name);
            // two games on one computer are two people
            if (who.Length > 0 && who.Length <= 40) mate.key = Array.Exists(others, m => m.key == who) ? who + "#" + from : who;
            link.Send(from, Pack(Kind.Welcome, w =>
            {
                w.Write((byte)from);
                w.Write(MyName);
                w.Write((byte)others.Length);
                foreach (var m in others) { w.Write((byte)m.id); w.Write(m.name); }
                w.Write(Playing);
                w.Write(RoleOf(mate));
            }), true);
            ToMates(Pack(Kind.Joined, w => { w.Write((byte)from); w.Write(mate.name); }), true, from);
            GameUI.Say(mate.name + " is joining");
            return;
        }
        if (mate == null) return;
        if (kind == Kind.Ready) { if (world) { mate.ready = true; world.Cast.TellAll(from); PutBack(mate); } return; }
        if (kind == Kind.Ask) { if (world) Grant(mate, r); return; }
        if (kind == Kind.WhatIs) { if (world) world.Cast.Explain(from, r.ReadUInt32(), r.ReadBoolean()); return; }
        if (kind >= Kind.Mine && kind <= Kind.Moves) { if (world && mate.ready) world.Cast.FromMate(mate, kind, r); return; }
        if (kind != Kind.Pose) return;
        // the others see him through the host
        byte[] rest = r.ReadBytes((int)(r.BaseStream.Length - r.BaseStream.Position));
        ToMates(Pack(Kind.Pose, w => { w.Write((byte)from); w.Write(rest); }), false, from);
        Pose(mate, new BinaryReader(new MemoryStream(rest)));
    }

    /// Where he was when he left, unless he couldn't get away from there.
    void PutBack(Mate m)
    {
        if (SaveGame.Known(m.key) is not { placed: true } f) return;
        int island = SeaSurface.Nearest(new Vector2(f.position.x, f.position.z));
        var boat = FishIsland.Instance ? FishIsland.Instance.boat.transform.position : default;
        if (island == 0 || FishIsland.Instance && island == SeaSurface.Nearest(new Vector2(boat.x, boat.z)))
            Tell(Kind.Place, w => { w.Write(f.position); w.Write(f.yaw); }, true, m.id);
    }

    static void StandAt(Vector3 at, float yaw)
    {
        if (!RemotePlayer.Local(out var me)) return;
        me.body.motor.Teleport(at + Vector3.up * .03f);
        me.body.motor.SetView(yaw, 0);
        me.tray.Snap();
    }

    void FromHost(Kind kind, BinaryReader r)
    {
        switch (kind)
        {
            case Kind.Welcome:
                Me = r.ReadByte();
                Add(0, r.ReadString());
                for (int n = r.ReadByte(); n > 0; n--) { int id = r.ReadByte(); Add(id, r.ReadString()); }
                HostPlays = r.ReadBoolean();
                ReadRole(r.ReadByte());
                Welcomed = true;
                break;
            case Kind.Refused: End(r.ReadString()); break;
            case Kind.Joined: { int id = r.ReadByte(); GameUI.Say(Add(id, r.ReadString()).name + " is joining"); break; }
            case Kind.Place: if (Playing) StandAt(r.Vector(), r.ReadSingle()); break;
            case Kind.Left: { int id = r.ReadByte(); if (Mates.Find(x => x.id == id) is { } m) Gone(m); break; }
            case Kind.Started:
                HostPlays = true;
                ReadRole(r.ReadByte());
                if (Playing) SceneLoader.Load(SceneLoader.Restaurant);       // he has loaded another game
                break;
            case Kind.Sound: { var name = (Sfx)r.ReadByte(); GameAudio.Echo(name, r.Vector()); break; }
            case Kind.Say: GameUI.Say(r.ReadString()); break;
            case Kind.Tone: GameAudio.Play((Sfx)r.ReadByte()); break;
            case Kind.Paid: if (Playing) RestaurantEconomy.Instance.Told(r.ReadSingle(), r.ReadSingle()); break;
            case Kind.World: if (world) world.Read(r); break;
            case Kind.Pose: { int id = r.ReadByte(); if (Mates.Find(x => x.id == id) is { } m) Pose(m, r); break; }
            default: if (world && world.Cast) world.Cast.Read(kind, r); break;
        }
    }

    void Pose(Mate m, BinaryReader r)
    {
        if (!Playing) return;
        if (!m.body && !(m.body = RemotePlayer.Create(m.name))) return;
        m.body.Read(r);
        m.role = m.body.Role;
        if (host && world && world.Cast) world.Cast.HandsOf(m).Work();
    }

    // ------------------------------------------------------------------ every frame
    void Loaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != SceneLoader.Restaurant) return;
        world = new GameObject("Coop World").AddComponent<CoopWorld>();
        foreach (var m in Mates) m.ready = false;
        if (host) foreach (var m in Mates) link.Send(m.id, Pack(Kind.Started, w => w.Write(RoleOf(m))), true); else Tell(Pack(Kind.Ready), true);
    }

    /// Said once in the restaurant.
    string news;

    /// Opens the game that is running right now. It is saved and loaded again, so that everything begins the same way for everybody.
    /// Null when it worked, otherwise why not.
    public static string HostFromHere()
    {
        if (!SaveGame.Now()) return "Not right now, try again in a moment";
        if (!HostGame())
        {
            string why = Notice;
            Notice = null;
            return why;
        }
        Instance.news = "Friends can join now! Press Esc to invite them";
        SaveGame.Open(0);
        SceneLoader.Load(SceneLoader.Restaurant);
        return null;
    }

    void Update()
    {
        link.Poll();
        if (news != null && world && GameUI.Instance && Time.timeSinceLevelLoad > 1.5f) { GameUI.Say(news); news = null; }
        if (Instance != this || !Playing || !Welcomed) return;
        float dt = Time.unscaledDeltaTime;
        if ((untilPose -= dt) <= 0)
        {
            untilPose = Mathf.Max(0, untilPose + 1 / PosesPerSecond);
            if (Mates.Count > 0 && RemotePlayer.Local(out var me))
                ToMates(host ? Pack(Kind.Pose, w => { w.Write((byte)0); me.Write(w); }) : Pack(Kind.Pose, me.Write), false, -1);
        }
        if (host && world)
            foreach (var m in Mates)
            {
                if (!m.ready || !m.body || m.body.Riding) continue;
                m.foot = m.body.transform.position;
                m.yaw = world.Cast.YawOf(m);
            }
        if (!host || !world || (untilWorld -= dt) > 0) return;
        untilWorld = 1 / WorldPerSecond;
        if (Mates.Count > 0) ToMates(Pack(Kind.World, world.Write), false);
    }
}
