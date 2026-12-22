using System;
using UnityEngine;
using UnityEngine.UI;

/// The page of the main menu for playing together: host a game, or join a friend at his address.
/// Put together in code, like the page with the saved games.
public class CoopPage : MonoBehaviour
{
    const float Wide = 700, High = 826;
    const string LastAddress = "coop.address";

    public UIPanel Panel { get; private set; }

    Button host, join, invite, leave;
    Text state, hint;
    InputField address, called;
    float copied;
    Action hosting, joined;
    bool let;
    string home = "";

    /// 'hosting' when the game is open for friends, 'joined' when a host has let this player in and is in the restaurant.
    public static CoopPage Create(UIPanel beside, Action back, Action hosting, Action joined)
    {
        var o = new GameObject("Coop Page", typeof(RectTransform)) { layer = 5 };
        o.SetActive(false);
        o.transform.SetParent(beside.transform.parent, false);
        o.transform.SetSiblingIndex(beside.transform.GetSiblingIndex() + 1);
        var page = o.AddComponent<CoopPage>();
        page.Panel = o.AddComponent<UIPanel>();
        (page.hosting, page.joined) = (hosting, joined);
        page.Build(beside.GetComponentInChildren<Text>(true), back);
        return page;
    }

    void Build(Text like, Action back)
    {
        MinimalMenuTheme.Card(transform, Wide, High);
        float up = High / 2, left = -Wide / 2 + 32;
        MinimalMenuTheme.Sign(transform, "Friends", -Wide / 2 + 66, up - 54, 54);
        MinimalMenuTheme.Line("Heading", transform, like, 34, false, 54, up - 54, Wide - 100, 60).text = "Play Together";

        MinimalMenuTheme.Line("Called", transform, like, 22, false, 0, up - 126, Wide - 84, 30).text = "Your name";
        called = Typing("Name", like, up - 178, 60, "Shown above your head", 16);
        called.text = Coop.MyName;
        called.onEndEdit.AddListener(s => { Coop.MyName = s; called.text = Coop.MyName; });

        host = Big("Host Game", like, up - 262);
        host.onClick.AddListener(Host);
        invite = Big("Invite", like, up - 354);
        invite.onClick.AddListener(Ask);
        hint = MinimalMenuTheme.Line("Hint", transform, like, 19, true, 0, up - 424, Wide - 84, 48);

        MinimalMenuTheme.Line("Where", transform, like, 22, false, 0, up - 480, Wide - 84, 30).text = "Invite code or address of a friend";
        address = Typing("Address", like, up - 532, 60, RelayWay.Ready ? "ABC123" : "ABCD-EFGH-JKMN", 64);
        address.text = PlayerPrefs.GetString(LastAddress, "");
        join = Big("Join Game", like, up - 614);
        join.onClick.AddListener(Join);

        state = MinimalMenuTheme.Line("State", transform, like, 21, false, 0, up - 684, Wide - 84, 32);
        leave = MinimalMenuTheme.Make("Back", transform, like, 28, 0, up - 762, 340, 72);
        leave.onClick.AddListener(() => { Coop.MyName = called.text; if (Coop.IsGuest) Coop.Leave(null); back(); });
    }

    InputField Typing(string name, Text like, float y, float high, string empty, int most)
    {
        var box = MinimalMenuTheme.Field(name, transform, 0, y, Wide - 64, high);
        var words = MinimalMenuTheme.Line("Text", box.transform, like, 26, false, 0, 0, Wide - 112, high - 16);
        var none = MinimalMenuTheme.Line("None", box.transform, like, 22, true, 0, 0, Wide - 112, high - 16);
        none.text = empty;
        none.color = new Color(none.color.r, none.color.g, none.color.b, .45f);
        words.supportRichText = false;
        words.horizontalOverflow = HorizontalWrapMode.Wrap;
        var f = box.gameObject.AddComponent<InputField>();
        (f.textComponent, f.placeholder, f.targetGraphic) = (words, none, box);
        f.characterLimit = most;
        f.caretWidth = 3;
        f.customCaretColor = true;
        f.caretColor = words.color;
        return f;
    }

    /// The first click opens the game for the internet, the next ones copy the code.
    void Ask()
    {
        if (!Coop.IsHost) return;
        if (Coop.Instance.Way?.Code is { } code) { GUIUtility.systemCopyBuffer = code; copied = 2; }
        else Coop.Instance.OpenWay();
    }

    Button Big(string name, Text like, float y)
    {
        var b = MinimalMenuTheme.Make(name, transform, like, 30, 0, y, Wide - 64, 80);
        b.GetComponentInChildren<Text>().text = name;
        return b;
    }

    public void Open() => let = false;

    void Host()
    {
        Coop.MyName = called.text;
        if (Coop.IsHost) { Coop.Leave(null); return; }
        if (!Coop.HostGame()) return;
        home = Coop.Address();
        hosting();
    }

    void Join()
    {
        Coop.MyName = called.text;
        if (Coop.IsGuest || address.text.Trim() == "") return;
        PlayerPrefs.SetString(LastAddress, address.text.Trim());
        Coop.Join(address.text);
    }

    void Update()
    {
        bool guest = Coop.IsGuest;
        host.interactable = !guest;
        join.interactable = address.interactable = !Coop.Active;
        host.GetComponentInChildren<Text>().text = Coop.IsHost ? "Stop Hosting" : "Host Game";
        var way = Coop.IsHost ? Coop.Instance.Way : null;
        copied -= Time.unscaledDeltaTime;
        invite.interactable = Coop.IsHost && way?.Now != Router.Step.Looking;
        called.interactable = !Coop.Active;
        invite.GetComponentInChildren<Text>().text = way == null || way.Now == Router.Step.Failed ? "Invite over the Internet" : way.Code == null ? (RelayWay.Ready ? "Getting a code..." : "Asking your router...") : way.Code + (copied > 0 ? "   Copied!" : "   Copy");
        hint.text = !Coop.IsHost ? "Your restaurant, your save. Up to 3 friends can join"
            : (way == null ? RelayWay.Ready ? "Get a code that friends can join with from anywhere" : "This lets your router open a way into the game while you host" : way.Code != null ? "Give this code only to friends. It works while you host" : way.Problem ?? "") + $"\nIn the same house they join at  {home}";
        leave.GetComponentInChildren<Text>().text = Coop.IsHost ? "Choose a Game" : "Back";
        state.text = guest ? !Coop.Instance.Welcomed ? "Looking for the host..." : !Coop.Instance.HostPlays ? "You're in! Waiting for the host to start..." : "You're in!"
            : Coop.Notice ?? "";
        if (let || !guest || !Coop.Instance.Welcomed || !Coop.Instance.HostPlays) return;
        let = true;
        joined();
    }
}
