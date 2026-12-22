using UnityEngine;

/// Little bursts: sand for footsteps and landings, drops for spilled drinks.
[RequireComponent(typeof(ParticleSystem))]
public class Puffs : MonoBehaviour
{
    [Tooltip("Drops of drink instead of sand.")]
    public bool liquid;

    static Puffs sand, drops;
    ParticleSystem particles;

    void Awake()
    {
        if (liquid) drops = this; else sand = this;
        particles = GetComponent<ParticleSystem>();
    }

    public static void Play(Vector3 position, int count, float strength = 1)
    {
        if (sand) sand.Burst(position, count, 1.1f * strength, .8f * strength, .05f * Mathf.Sqrt(strength), .45f);
    }

    public static void Splash(Vector3 position, int count)
    {
        if (drops) drops.Burst(position, count, 1.5f, 2.1f, .032f, .6f);
    }

    void Burst(Vector3 position, int count, float outward, float upward, float size, float life)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 side = Random.insideUnitCircle;
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = position + new Vector3(side.x, .1f, side.y) * .07f,
                velocity = new Vector3(side.x * outward, Random.Range(.6f, 1.4f) * upward, side.y * outward),
                startSize = size * Random.Range(.6f, 1.4f),
                startLifetime = life * Random.Range(.7f, 1.2f),
                rotation3D = Random.insideUnitSphere * 180,
            }, 1);
        }
    }
}
