using UnityEngine;

/// A lamp that comes on when it gets dark, for places SkyLight doesn't know.
public class EveningLamp : MonoBehaviour
{
    public Light lamp;

    SkyLight sky;
    float power;

    void Start()
    {
        sky = FindAnyObjectByType<SkyLight>();
        power = lamp.intensity;
    }

    void Update()
    {
        float on = sky ? Mathf.Clamp01((sky.Dark - .45f) * 8) : 0;
        lamp.enabled = on > 0;
        lamp.intensity = power * on;
    }
}
