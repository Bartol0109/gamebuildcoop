using UnityEngine;
using UnityEngine.UI;

/// Sliders and switches for GameSettings. The same page serves the pause menu and the main menu.
public class SettingsPage : MonoBehaviour
{
    public Slider master, music, effects, sensitivity;
    public Text masterText, musicText, effectsText, sensitivityText;
    public Button qualityLess, qualityMore, sizeLess, sizeMore, fullscreenLess, fullscreenMore;
    public Text qualityText, sizeText, fullscreenText;

    bool full;

    void Awake()
    {
        Tie(master, masterText, () => GameSettings.Master, v => GameSettings.Master = v, false);
        Tie(music, musicText, () => GameSettings.Music, v => GameSettings.Music = v, false);
        Tie(effects, effectsText, () => GameSettings.Effects, v => GameSettings.Effects = v, false);
        sensitivity.minValue = .2f;
        sensitivity.maxValue = 3;
        Tie(sensitivity, sensitivityText, () => GameSettings.Sensitivity, v => GameSettings.Sensitivity = v, true);
        qualityLess.onClick.AddListener(() => GameSettings.Quality--);
        qualityMore.onClick.AddListener(() => GameSettings.Quality++);
        sizeLess.onClick.AddListener(() => GameSettings.Size--);
        sizeMore.onClick.AddListener(() => GameSettings.Size++);
        full = GameSettings.Fullscreen;
        void Flip() { full = !full; GameSettings.Fullscreen = full; }
        fullscreenLess.onClick.AddListener(Flip);
        fullscreenMore.onClick.AddListener(Flip);
    }

    static void Tie(Slider slider, Text text, System.Func<float> get, System.Action<float> set, bool times)
    {
        void Write(float v) => text.text = times ? $"{v:0.0}x" : $"{Mathf.RoundToInt(v * 100)}%";
        slider.SetValueWithoutNotify(get());
        Write(get());
        slider.onValueChanged.AddListener(v => { set(v); Write(v); });
    }

    void OnEnable() { GameSettings.Changed += Refresh; Refresh(); }
    void OnDisable() { GameSettings.Changed -= Refresh; PlayerPrefs.Save(); }

    void Refresh()
    {
        qualityText.text = GameSettings.QualityNames[GameSettings.Quality];
        qualityLess.interactable = GameSettings.Quality > 0;
        qualityMore.interactable = GameSettings.Quality < GameSettings.QualityNames.Length - 1;
        int i = GameSettings.Size;
        sizeText.text = $"{GameSettings.Sizes[i].x} x {GameSettings.Sizes[i].y}";
        sizeLess.interactable = i > 0;
        sizeMore.interactable = i < GameSettings.Sizes.Count - 1;
        fullscreenText.text = full ? "On" : "Off";
    }
}
