using System;
using UnityEngine;

public enum Sfx { Pick, Place, Snap, Cup, Click, Hover, Accept, Served, Done, No, Bell, Rope, Bite, Sip, Trash, Lock, Squeeze, Fries, Basket, Break, Squeak, Bubble, Cash, Boot, Box, Keg, Horn }

/// Plays every sound of the game. Replace a clip here and it changes everywhere.
public class GameAudio : MonoBehaviour
{
    [Serializable]
    public class Sound { public Sfx name; public AudioClip clip; [Range(0, 1)] public float volume = 1; }

    public Sound[] sounds;
    public AudioClip music, ambience;
    [Range(0, 1)] public float ambienceVolume = .3f;

    [Tooltip("The old music is switched off: only the island is heard.")]
    public bool playMusic;
    /// How close the sea sounds, 0 - 1.
    public static float Shore = 1;

    static GameAudio instance;
    AudioSource musicSource, ambienceSource;
    AudioSource[] voices;
    int next;

    void Awake()
    {
        instance = this;
        musicSource = Loop(gameObject, playMusic ? music : null, 0);
        musicSource.ignoreListenerPause = true;
        var sea = Resources.Load<AudioClip>("Audio/Ambience_Sea");
        ambienceSource = Loop(gameObject, sea ? sea : ambience, 0);
        voices = new AudioSource[10];
        for (int i = 0; i < voices.Length; i++)
        {
            voices[i] = new GameObject("Voice").AddComponent<AudioSource>();
            voices[i].transform.SetParent(transform, false);
            voices[i].playOnAwake = false;
            voices[i].minDistance = 1.5f;
            voices[i].maxDistance = 25;
        }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        musicSource.volume = Mathf.MoveTowards(musicSource.volume, GameSettings.Music * (Time.timeScale == 0 ? .5f : 1), dt);
        ambienceSource.volume = Mathf.MoveTowards(ambienceSource.volume, GameSettings.Effects * ambienceVolume * Shore, dt);
    }

    /// A looping source on something in the world; the owner sets its volume every frame.
    public static AudioSource Loop(GameObject on, AudioClip clip, float space = 1)
    {
        var s = on.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.volume = 0;
        s.spatialBlend = space;
        s.minDistance = 1.2f;
        s.maxDistance = 18;
        if (clip) s.Play();
        return s;
    }

    /// In the player's ears, for the interface.
    public static void Play(Sfx name) { if (!Coop.Whisper(name)) Emit(name, Vector3.zero, 0); }
    public static void Play(Sfx name, Vector3 at) { Emit(name, at, 1); Coop.Sounded(name, at); }
    /// Heard in the game of the host.
    public static void Echo(Sfx name, Vector3 at) => Emit(name, at, 1);

    static void Emit(Sfx name, Vector3 at, float space)
    {
        if (!instance) return;
        foreach (var s in instance.sounds)
        {
            if (s.name != name || !s.clip) continue;
            var v = instance.voices[instance.next++ % instance.voices.Length];
            v.transform.position = at;
            v.spatialBlend = space;
            v.ignoreListenerPause = space == 0;      // the menu can be heard while the world is paused
            v.pitch = space > 0 ? UnityEngine.Random.Range(.94f, 1.06f) : 1;
            v.PlayOneShot(s.clip, s.volume * GameSettings.Effects);
            return;
        }
    }
}
