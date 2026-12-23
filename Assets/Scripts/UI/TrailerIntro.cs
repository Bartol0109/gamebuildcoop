using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

/// The trailer before the main menu, once each time the game is started. Any key or click skips it.
/// The film is StreamingAssets/Trailer.mp4: a new one only has to take its place, and without it the game starts with the menu.
public class TrailerIntro : MonoBehaviour
{
    const float Fade = .45f, HintAfter = 1;

    VideoPlayer film;
    RawImage picture;
    CanvasGroup all;
    Text hint;
    EventSystem events;
    RenderTexture screen;
    float waited, shown, gone;
    bool over;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Begin()
    {
        if (SceneManager.GetActiveScene().name != SceneLoader.MainMenu) return;
        string path = Path.Combine(Application.streamingAssetsPath, "Trailer.mp4");
        if (File.Exists(path)) new GameObject("Trailer").AddComponent<TrailerIntro>().Show(path);
    }

    void Show(string path)
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scale = gameObject.AddComponent<CanvasScaler>();
        scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution = new Vector2(1920, 1080);
        scale.matchWidthOrHeight = .5f;
        all = gameObject.AddComponent<CanvasGroup>();

        Fill(new GameObject("Black").AddComponent<Image>()).color = Color.black;
        picture = Fill(new GameObject("Film").AddComponent<RawImage>());
        picture.color = Color.black;
        var fit = picture.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        fit.aspectRatio = 16 / 9f;

        hint = Fill(new GameObject("Hint").AddComponent<Text>());
        hint.font = FindObjectsByType<Text>(FindObjectsInactive.Include).Select(t => t.font).FirstOrDefault(f => f);
        hint.fontSize = 26;
        hint.alignment = TextAnchor.LowerRight;
        hint.rectTransform.offsetMax = hint.rectTransform.offsetMin = Vector2.zero;
        hint.rectTransform.offsetMin = new Vector2(48, 36);
        hint.rectTransform.offsetMax = new Vector2(-48, -36);
        hint.text = "Press any key to skip";
        hint.color = Color.clear;
        hint.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .7f);

        // the menu waits quietly behind
        AudioListener.pause = true;
        events = EventSystem.current;
        if (events) events.enabled = false;

        film = gameObject.AddComponent<VideoPlayer>();
        film.playOnAwake = false;
        film.source = VideoSource.Url;
        film.url = path;
        film.renderMode = VideoRenderMode.RenderTexture;
        film.audioOutputMode = VideoAudioOutputMode.Direct;
        film.errorReceived += (_, why) => { Debug.LogWarning("Trailer: " + why); over = true; };
        film.loopPointReached += _ => over = true;
        film.prepareCompleted += p =>
        {
            if (over) return;
            screen = new RenderTexture((int)p.width, (int)p.height, 0);
            p.targetTexture = screen;
            picture.texture = screen;
            fit.aspectRatio = p.width / (float)p.height;
            Loudness(1);
            p.Play();
        };
        film.Prepare();
    }

    T Fill<T>(T g) where T : Graphic
    {
        g.transform.SetParent(transform, false);
        g.rectTransform.anchorMin = Vector2.zero;
        g.rectTransform.anchorMax = Vector2.one;
        g.rectTransform.offsetMin = g.rectTransform.offsetMax = Vector2.zero;
        g.raycastTarget = false;
        return g;
    }

    /// The sound goes past the listener, so the player's volume has to be put on here.
    void Loudness(float k)
    {
        for (ushort i = 0; i < film.audioTrackCount; i++) film.SetDirectAudioVolume(i, GameSettings.Master * k);
    }

    static bool Pressed()
    {
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) return true;
        if (Mouse.current != null && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.wasPressedThisFrame)) return true;
        return Gamepad.current != null && Gamepad.current.allControls.Any(c => c is ButtonControl { synthetic: false } b && b.wasPressedThisFrame);
    }

    void Update()
    {
        float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
        if (film.frame > 0) { shown += dt; picture.color = Color.white; }
        else if ((waited += dt) > 6) over = true;       // a computer that can't play it
        if (Pressed()) over = true;
        hint.color = new Color(1, 1, 1, .8f * Mathf.Clamp01((shown - HintAfter) / .5f));
        if (!over) return;
        gone += dt / Fade;
        all.alpha = 1 - gone;
        Loudness(Mathf.Clamp01(1 - gone));
        // the click that skipped must not press a button of the menu
        if (gone >= 1 && !(Mouse.current != null && Mouse.current.leftButton.isPressed)) Destroy(gameObject);
    }

    void OnDestroy()
    {
        AudioListener.pause = false;
        if (events) events.enabled = true;
        if (screen) { screen.Release(); Destroy(screen); }
    }
}
