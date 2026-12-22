using UnityEngine;
using UnityEngine.SceneManagement;

/// The service bell on the bar: anyone can ring it. Attaches itself to every "Service Bell" in the scene.
public class ServiceBell : Interactable
{
    const float Debounce = .12f;

    static AudioClip clip;
    AudioSource source;
    float lastRing = -1, press = 1;
    Vector3 baseScale;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Hook()
    {
        SceneManager.sceneLoaded -= Loaded;
        SceneManager.sceneLoaded += Loaded;
        AttachAll();
    }

    static void Loaded(Scene scene, LoadSceneMode mode) => AttachAll();

    static void AttachAll()
    {
        foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name == "Service Bell" && !t.GetComponent<ServiceBell>()) t.gameObject.AddComponent<ServiceBell>();
    }

    void Awake()
    {
        focusRadius = .12f;
        reach = 2.4f;
        priority = 1;
        if (!clip) clip = Resources.Load<AudioClip>("Audio/ServiceBell");
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 1;
        source.minDistance = 1.5f;
        source.maxDistance = 25;
        glowing = GetComponentsInChildren<MeshFilter>();
        baseScale = transform.localScale;
    }

    public override Vector3 Focus => transform.position + Vector3.up * .05f;
    public override bool ClickToo => true;
    public override string Prompt(PlayerInteractor player) => "Ring Bell";

    public override void Interact(PlayerInteractor player)
    {
        if (Time.time - lastRing < Debounce) return;
        lastRing = Time.time;
        press = 0;
        if (clip)
        {
            source.pitch = Random.Range(.98f, 1.03f);
            source.PlayOneShot(clip, .55f * GameSettings.Effects);
        }
        else GameAudio.Play(Sfx.Bell, transform.position);
    }

    void Update()
    {
        if (press >= 1) return;
        press = Mathf.Min(1, press + Time.deltaTime / .16f);
        float squash = Mathf.Sin(press * Mathf.PI) * .14f * (1 - press * .4f);
        transform.localScale = new Vector3(baseScale.x * (1 + squash * .35f), baseScale.y * (1 - squash), baseScale.z * (1 + squash * .35f));
    }
}
