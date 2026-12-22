using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// The player's own settings. They are kept between runs and applied as soon as they change.
public static class GameSettings
{
    public static readonly string[] QualityNames = { "Low", "Medium", "High" };

    static float master, music, effects, sensitivity = 1;
    static int quality;
    static UniversalRenderPipelineAsset original, adjusted;
    static bool overridden;

    public static event Action Changed;

    public static float Master { get => master; set => Set(ref master, value, "master"); }
    public static float Music { get => music; set => Set(ref music, value, "music"); }
    public static float Effects { get => effects; set => Set(ref effects, value, "effects"); }
    /// 1 is the speed set on the player.
    public static float Sensitivity { get => sensitivity; set => Set(ref sensitivity, value, "sensitivity"); }
    public static int Quality
    {
        get => quality;
        set { quality = Mathf.Clamp(value, 0, QualityNames.Length - 1); PlayerPrefs.SetInt("settings.quality", quality); ApplyQuality(); Changed?.Invoke(); }
    }
    public static bool Fullscreen { get => Screen.fullScreen; set { Screen.fullScreen = value; Changed?.Invoke(); } }

    static List<Vector2Int> sizes;
    /// Screen sizes without the repeats for every refresh rate.
    public static List<Vector2Int> Sizes
    {
        get
        {
            if (sizes != null) return sizes;
            sizes = Screen.resolutions.Select(r => new Vector2Int(r.width, r.height)).Distinct().OrderBy(r => r.x * r.y).ToList();
            if (sizes.Count == 0) sizes.Add(new Vector2Int(Screen.width, Screen.height));
            return sizes;
        }
    }
    static int size = -1;
    public static int Size
    {
        get
        {
            if (size >= 0) return size;
            int i = Sizes.FindIndex(s => s.x == Screen.width && s.y == Screen.height);
            return size = i < 0 ? Sizes.Count - 1 : i;
        }
        set
        {
            size = Mathf.Clamp(value, 0, Sizes.Count - 1);
            Screen.SetResolution(Sizes[size].x, Sizes[size].y, Screen.fullScreenMode);
            Changed?.Invoke();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Load()
    {
        Changed = null;
        sizes = null;
        size = -1;
        master = PlayerPrefs.GetFloat("settings.master", .8f);
        music = PlayerPrefs.GetFloat("settings.music", .35f);
        effects = PlayerPrefs.GetFloat("settings.effects", .8f);
        sensitivity = PlayerPrefs.GetFloat("settings.sensitivity", 1);
        quality = PlayerPrefs.GetInt("settings.quality", 2);
        AudioListener.volume = master;
        ApplyQuality();
        Application.quitting -= Restore;
        Application.quitting += Restore;
    }

    static void Set(ref float field, float value, string key)
    {
        field = value;
        PlayerPrefs.SetFloat("settings." + key, value);
        AudioListener.volume = master;
        Changed?.Invoke();
    }

    /// Works on a copy of the pipeline asset, so the project's own file is never changed by playing.
    static void ApplyQuality()
    {
        if (!adjusted)
        {
            original = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (!original) return;
            overridden = QualitySettings.renderPipeline;
            adjusted = UnityEngine.Object.Instantiate(original);
            adjusted.name = original.name + " (playing)";
        }
        adjusted.renderScale = original.renderScale * (quality == 0 ? .75f : 1);
        adjusted.msaaSampleCount = quality == 0 ? 1 : quality == 1 ? 2 : original.msaaSampleCount;
        adjusted.shadowDistance = original.shadowDistance * (quality == 0 ? .45f : quality == 1 ? .75f : 1);
        adjusted.mainLightShadowmapResolution = quality == 0 ? 1024 : quality == 1 ? 2048 : original.mainLightShadowmapResolution;
        QualitySettings.renderPipeline = adjusted;
    }

    static void Restore()
    {
        PlayerPrefs.Save();
        if (!adjusted) return;
        QualitySettings.renderPipeline = overridden ? original : null;
        UnityEngine.Object.DestroyImmediate(adjusted);
    }
}
