using UnityEngine;
using UnityEngine.UI;

/// Stops the game and its clocks while it is open.
public class PauseMenu : MonoBehaviour
{
    public CanvasGroup shade;
    public UIPanel main, settings, developer;
    public Button resume, openSettings, openDeveloper, mainMenu, quit, settingsBack, developerBack;

    [System.NonSerialized] public Button save, load, invite;
    float copied, sorry;
    string home = "", trouble;
    SavePage saves;

    public bool IsOpen { get; private set; }

    void Awake()
    {
        resume.onClick.AddListener(Close);
        openSettings.onClick.AddListener(() => Turn(settings));
        openDeveloper.onClick.AddListener(() => Turn(developer));
        settingsBack.onClick.AddListener(Back);
        developerBack.onClick.AddListener(Back);
        mainMenu.onClick.AddListener(() => { Close(); SceneLoader.Load(SceneLoader.MainMenu); });
        quit.onClick.AddListener(SceneLoader.Quit);
        save = Another("Save Game", () => Saves(true));
        load = Another("Load Game", () => Saves(false));
        invite = Another("Invite Friends", Invite);
        mainMenu.GetComponentInChildren<Text>(true).text = "Save & Main Menu";
        quit.GetComponentInChildren<Text>(true).text = "Save & Quit";
        shade.alpha = 0;
        shade.blocksRaycasts = false;
    }

    Button Another(string name, UnityEngine.Events.UnityAction what)
    {
        var b = Instantiate(openSettings, openSettings.transform.parent);
        b.name = name;
        b.GetComponentInChildren<Text>(true).text = name;
        b.onClick.AddListener(what);
        return b;
    }

    /// First the game is opened for friends in the house, then for the internet, and after that a click copies the code.
    void Invite()
    {
        if (Coop.IsGuest) return;
        if (!Coop.Active)
        {
            trouble = Coop.HostFromHere();
            sorry = 4;
            if (trouble == null) Close();
            return;
        }
        if (Coop.Instance.Way?.Code is { } code) { GUIUtility.systemCopyBuffer = code; copied = 2; }
        else Coop.Instance.OpenWay();
    }

    void ShowInvite()
    {
        if (Coop.IsGuest) return;
        var way = Coop.IsHost ? Coop.Instance.Way : null;
        copied -= Time.unscaledDeltaTime;
        sorry -= Time.unscaledDeltaTime;
        var text = invite.GetComponentInChildren<Text>(true);
        text.lineSpacing = .72f;
        string big = "Invite over the Internet", small = "Same house: " + home;
        if (!Coop.Active) (big, small) = ("Host Game", sorry > 0 && trouble != null ? trouble : "Let friends join this game");
        else if (way != null && way.Now == Router.Step.Looking) big = RelayWay.Ready ? "Getting a code..." : "Asking the router...";
        else if (way?.Code != null) (big, small) = (way.Code, copied > 0 ? "Copied!" : "Click to copy the invite code");
        else if (way != null) (big, small) = ("No internet invite", way.Problem);
        text.text = $"{big}\n<size={(way?.Problem != null ? 18 : 23)}>{small}</size>";
    }

    void Saves(bool toSave)
    {
        if (!saves) saves = SavePage.Create(settings, true, Back, (slot, _) =>
        {
            SaveGame.Open(slot);
            Close();
            SceneLoader.Load(SceneLoader.Restaurant);
        });
        saves.Open(toSave);
        Turn(saves.Panel);
    }

    void OnDestroy()
    {
        if (!IsOpen) return;
        Time.timeScale = 1;
        AudioListener.pause = false;
        PlayControl.Release(this);
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        // the world doesn't stop for the others
        if (!Coop.Active) { Time.timeScale = 0; AudioListener.pause = true; }
        PlayControl.Hold(this);
        openDeveloper.gameObject.SetActive(DeveloperTools.Available);
        save.gameObject.SetActive(SaveGame.Running);
        load.gameObject.SetActive(SaveGame.Running);
        invite.gameObject.SetActive(SaveGame.Running);
        if (Coop.IsHost) home = Coop.Address();
        mainMenu.GetComponentInChildren<Text>(true).text = Coop.IsGuest ? "Leave Game" : "Save & Main Menu";
        quit.GetComponentInChildren<Text>(true).text = Coop.IsGuest ? "Quit" : "Save & Quit";
        if (main.TryGetComponent<MenuStack>(out var stack)) stack.Lay();
        Turn(main);
        GameAudio.Play(Sfx.Pick);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        Turn(null);
        Time.timeScale = 1;
        AudioListener.pause = false;
        PlayControl.Release(this);
    }

    /// From a page to the menu, from the menu to the game.
    public void Back()
    {
        if (main.IsOpen) Close(); else Turn(main);
    }

    void Turn(UIPanel page)
    {
        foreach (var p in new[] { main, settings, developer }) if (p.IsOpen != (p == page)) p.Show(p == page);
        if (saves && saves.Panel.IsOpen != (saves.Panel == page)) saves.Panel.Show(saves.Panel == page);
    }

    void Update()
    {
        if (IsOpen) ShowInvite();
        shade.alpha = Mathf.MoveTowards(shade.alpha, IsOpen ? 1 : 0, Time.unscaledDeltaTime / .18f);
        shade.blocksRaycasts = IsOpen;
    }
}
