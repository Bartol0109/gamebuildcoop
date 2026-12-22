using UnityEngine;
using UnityEngine.SceneManagement;

/// Cute animated beach crabs that scuttle sideways along the sandy shoreline near the sea
/// and are strictly clamped well clear of the road (>= 5.5 m seaward of the road edge).
/// Automatically populates 5 crabs spread along the sandy beach strip on scene load.
public class BeachCrab : MonoBehaviour
{
    // Exact restaurant-beach road (beach-side edge) and shoreline curves from Tools/make_map.py
    // World space: Plan(x, y) => worldX = (x - 960) * 0.0225f, worldZ = (540 - y) * 0.0225f
    static readonly Vector2[] RoadBeachEdge =
    {
        new(-19.800f, -3.375f), // Plan(80, 690)
        new(-18.450f, -1.350f), // Plan(140, 600)
        new(-17.438f,  0.900f), // Plan(185, 500)
        new(-16.313f,  3.150f), // Plan(235, 400)
        new(-14.850f,  6.300f), // Plan(300, 260)
        new(-13.725f,  9.225f), // Plan(350, 130)
        new(-13.005f, 12.150f), // Plan(382, 0)
    };

    static readonly Vector2[] ShoreWaterline =
    {
        new(-37.125f, -3.150f), // Plan(-690, 680)
        new(-36.000f,  1.350f), // Plan(-640, 480)
        new(-32.400f,  4.725f), // Plan(-480, 330)
        new(-26.775f,  9.225f), // Plan(-230, 130)
        new(-22.950f, 15.525f), // Plan(-60, -150)
    };

    const int TotalCrabs = 5;
    const float GlobalMinZ = -2.5f;
    const float GlobalMaxZ = 9.0f;
    const float RoadSafetyMargin = 5.5f;  // never closer than 5.5m to the beach-side road edge
    const float SeaWaterMargin = 1.3f;    // stays on the sandy shore near the water
    const float MaxInlandFromSea = 11.5f; // stays in the shoreline half of the beach near the sea
    const float SandY = -0.03f;

    [Header("Movement")]
    public float scuttleSpeed = 1.05f;
    public float fleeSpeed = 1.75f;
    public float fleeDistance = 2.4f;

    // Each crab gets its own preferred Z band along the beach so all 5 stay nicely spread out
    float zoneMinZ = GlobalMinZ;
    float zoneMaxZ = GlobalMaxZ;

    Transform body, legsA, legsB, clawL, clawR, eyeL, eyeR;
    Vector3 bodyPos, legsAPos, legsBPos, clawLPos, clawRPos, eyeLPos, eyeRPos;
    Quaternion bodyRot, legsARot, legsBRot, clawLRot, clawRRot, eyeLRot, eyeRRot;

    enum State { Scuttle, Pause, Wave }
    State state = State.Scuttle;
    Vector3 target;
    float stateTimer;
    float walkPhase;
    float idlePhase;
    float wavePhase;
    float hopTimer;
    float fleeCooldown;
    int sideSign = 1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void HookSceneLoad()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        AttachToSceneCrab();
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => AttachToSceneCrab();

    static void AttachToSceneCrab()
    {
        var beach = GameObject.Find("Beach");
        if (!beach) return;
        var crabTf = beach.transform.Find("Crab");
        if (!crabTf) return;

        var original = crabTf.gameObject;
        if (original.GetComponent<BeachCrab>()) return; // already initialized

        float bandStep = (GlobalMaxZ - GlobalMinZ) / TotalCrabs;

        // Spawn 4 extra crabs spread across the sandy shoreline before initializing the original
        for (int i = 1; i < TotalCrabs; i++)
        {
            if (beach.transform.Find($"Crab {i + 1}")) continue;
            var clone = Instantiate(original, beach.transform);
            clone.name = $"Crab {i + 1}";
            foreach (var t in clone.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
            float scale = Random.Range(0.86f, 1.14f);
            clone.transform.localScale = original.transform.localScale * scale;

            var c = clone.AddComponent<BeachCrab>();
            c.ConfigureBand(i, bandStep);
        }

        var first = original.AddComponent<BeachCrab>();
        first.ConfigureBand(0, bandStep);
    }

    void ConfigureBand(int index, float bandStep)
    {
        // Slightly overlapping bands along the shoreline so each crab owns a distinct stretch
        zoneMinZ = Mathf.Max(GlobalMinZ, GlobalMinZ + index * bandStep - 0.6f);
        zoneMaxZ = Mathf.Min(GlobalMaxZ, GlobalMinZ + (index + 1) * bandStep + 0.6f);
        scuttleSpeed = Random.Range(0.88f, 1.22f);
        idlePhase = Random.Range(0f, 10f);
        walkPhase = Random.Range(0f, 6.28f);

        if (index > 0)
        {
            float z = Mathf.Lerp(zoneMinZ, zoneMaxZ, Random.Range(0.25f, 0.75f));
            float x = Mathf.Lerp(MinShoreX(z), MaxInlandX(z), Random.Range(0.15f, 0.65f));
            transform.position = new Vector3(x, SandY, z);
            transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        }
    }

    void Start()
    {
        foreach (var mc in GetComponentsInChildren<MeshCollider>())
            Destroy(mc);

        body  = transform.Find("Body");
        legsA = transform.Find("LegsA");
        legsB = transform.Find("LegsB");
        clawL = transform.Find("ClawL");
        clawR = transform.Find("ClawR");
        eyeL  = transform.Find("EyeL");
        eyeR  = transform.Find("EyeR");

        if (body)  { bodyPos  = body.localPosition;  bodyRot  = body.localRotation; }
        if (legsA) { legsAPos = legsA.localPosition; legsARot = legsA.localRotation; }
        if (legsB) { legsBPos = legsB.localPosition; legsBRot = legsB.localRotation; }
        if (clawL) { clawLPos = clawL.localPosition; clawLRot = clawL.localRotation; }
        if (clawR) { clawRPos = clawR.localPosition; clawRRot = clawR.localRotation; }
        if (eyeL)  { eyeLPos  = eyeL.localPosition;  eyeLRot  = eyeL.localRotation; }
        if (eyeR)  { eyeRPos  = eyeR.localPosition;  eyeRRot  = eyeR.localRotation; }

        transform.position = ClampToBeach(transform.position);
        // Stagger initial state so all 5 crabs don't move in lockstep
        if (Random.value < 0.4f)
        {
            state = State.Pause;
            stateTimer = Random.Range(0.4f, 1.8f);
        }
        else
        {
            PickNextTarget(false);
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        idlePhase += dt;
        if (fleeCooldown > 0f) fleeCooldown -= dt;
        if (hopTimer > 0f) hopTimer = Mathf.Max(0f, hopTimer - dt);

        var cam = Camera.main;
        if (cam && fleeCooldown <= 0f)
        {
            Vector3 flatDelta = transform.position - cam.transform.position;
            flatDelta.y = 0f;
            if (flatDelta.sqrMagnitude < fleeDistance * fleeDistance)
            {
                fleeCooldown = 3.5f;
                hopTimer = 0.28f;
                PickNextTarget(true);
            }
        }

        bool moving = false;
        float speedFactor = 0f;

        if (state == State.Scuttle)
        {
            Vector3 pos = transform.position;
            Vector3 toTarget = target - pos;
            toTarget.y = 0f;
            float dist = toTarget.magnitude;
            float spd = fleeCooldown > 1.8f ? fleeSpeed : scuttleSpeed;

            if (dist < 0.22f || stateTimer <= 0f)
            {
                state = Random.value < 0.45f ? State.Wave : State.Pause;
                stateTimer = state == State.Wave ? Random.Range(1.1f, 1.8f) : Random.Range(1.0f, 2.5f);
                wavePhase = 0f;
            }
            else
            {
                moving = true;
                speedFactor = spd / scuttleSpeed;
                Vector3 dir = toTarget / dist;
                pos += dir * (spd * dt);
                transform.position = ClampToBeach(pos);

                Vector3 faceDir = new Vector3(-dir.z * sideSign, 0f, dir.x * sideSign);
                if (faceDir.sqrMagnitude > 0.001f)
                {
                    Quaternion goalRot = Quaternion.LookRotation(faceDir, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, goalRot, dt * 8f);
                }

                walkPhase += dt * (15f * speedFactor);
                stateTimer -= dt;
            }
        }
        else
        {
            stateTimer -= dt;
            if (state == State.Wave) wavePhase += dt * 7.5f;
            if (stateTimer <= 0f)
                PickNextTarget(false);
        }

        Vector3 clamped = ClampToBeach(transform.position);
        float hopOffset = hopTimer > 0f ? Mathf.Sin((hopTimer / 0.28f) * Mathf.PI) * 0.14f : 0f;
        clamped.y = SandY + hopOffset;
        transform.position = clamped;

        AnimateParts(moving, speedFactor);
    }

    void PickNextTarget(bool fleeSeaward)
    {
        state = State.Scuttle;
        stateTimer = Random.Range(1.8f, 3.8f);
        sideSign = Random.value < 0.5f ? 1 : -1;

        Vector3 cur = transform.position;
        float z;
        float x;

        if (fleeSeaward)
        {
            z = Mathf.Clamp(cur.z + Random.Range(-1.8f, 1.8f), zoneMinZ, zoneMaxZ);
            float minX = MinShoreX(z);
            float maxX = MaxInlandX(z);
            x = Mathf.Clamp(Mathf.Lerp(minX, Mathf.Min(cur.x - 1.5f, maxX), 0.7f), minX, maxX);
        }
        else
        {
            z = Random.Range(zoneMinZ, zoneMaxZ);
            float minX = MinShoreX(z);
            float maxX = MaxInlandX(z);
            x = Mathf.Lerp(minX, maxX, Random.Range(0.05f, 0.80f));
        }

        target = new Vector3(x, SandY, z);
    }

    void AnimateParts(bool moving, float speedFactor)
    {
        float stepA = moving ? Mathf.Sin(walkPhase) : 0f;
        float stepB = moving ? -stepA : 0f;
        float breathe = Mathf.Sin(idlePhase * 3.0f);

        if (body)
        {
            float bob = moving ? Mathf.Abs(Mathf.Sin(walkPhase)) * 0.022f : breathe * 0.006f;
            float roll = moving ? Mathf.Sin(walkPhase) * 6.5f : breathe * 1.2f;
            float pitch = state == State.Wave ? -10f : (hopTimer > 0f ? -14f : 0f);
            body.localPosition = bodyPos + new Vector3(0f, bob, 0f);
            body.localRotation = bodyRot * Quaternion.Euler(pitch, 0f, roll);
        }

        if (legsA)
        {
            float liftA = moving ? Mathf.Max(0f, stepA) * 0.032f : 0f;
            legsA.localPosition = legsAPos + new Vector3(stepA * 0.014f, liftA, 0f);
            legsA.localRotation = legsARot * Quaternion.Euler(stepA * 8f, stepA * 10f, stepA * 9f);
        }
        if (legsB)
        {
            float liftB = moving ? Mathf.Max(0f, stepB) * 0.032f : 0f;
            legsB.localPosition = legsBPos + new Vector3(stepB * 0.014f, liftB, 0f);
            legsB.localRotation = legsBRot * Quaternion.Euler(stepB * 8f, stepB * 10f, stepB * 9f);
        }

        float clawLift = 0f, clawSwingL = 0f, clawSwingR = 0f;
        if (hopTimer > 0f)
        {
            clawLift = -38f; clawSwingL = 14f; clawSwingR = -14f;
        }
        else if (state == State.Wave)
        {
            clawLift = -26f - Mathf.Sin(wavePhase) * 14f;
            clawSwingL = Mathf.Sin(wavePhase * 1.3f) * 14f;
            clawSwingR = -Mathf.Sin(wavePhase * 1.3f + 0.8f) * 14f;
        }
        else if (moving)
        {
            clawLift = -8f - Mathf.Abs(Mathf.Sin(walkPhase)) * 7f;
            clawSwingL = Mathf.Sin(walkPhase) * 8f;
            clawSwingR = -Mathf.Sin(walkPhase) * 8f;
        }
        else
        {
            clawLift = -4f + breathe * 4f;
        }

        if (clawL) clawL.localRotation = clawLRot * Quaternion.Euler(clawLift, clawSwingL, 0f);
        if (clawR) clawR.localRotation = clawRRot * Quaternion.Euler(clawLift, clawSwingR, 0f);

        if (eyeL)
        {
            eyeL.localRotation = eyeLRot * Quaternion.Euler(Mathf.Sin(idlePhase * 2.3f) * 7f, 0f, Mathf.Cos(idlePhase * 1.7f) * 8f);
        }
        if (eyeR)
        {
            eyeR.localRotation = eyeRRot * Quaternion.Euler(Mathf.Sin(idlePhase * 2.3f + 0.9f) * 7f, 0f, Mathf.Cos(idlePhase * 1.9f + 0.4f) * 8f);
        }
    }

    static float SampleCurveX(Vector2[] curve, float z)
    {
        if (z <= curve[0].y) return curve[0].x;
        for (int i = 0; i < curve.Length - 1; i++)
        {
            if (z <= curve[i + 1].y)
            {
                float t = Mathf.InverseLerp(curve[i].y, curve[i + 1].y, z);
                return Mathf.Lerp(curve[i].x, curve[i + 1].x, t);
            }
        }
        return curve[^1].x;
    }

    static float MinShoreX(float z) => SampleCurveX(ShoreWaterline, z) + SeaWaterMargin;

    static float MaxInlandX(float z)
    {
        float roadLimit = SampleCurveX(RoadBeachEdge, z) - RoadSafetyMargin;
        float seaLimit  = SampleCurveX(ShoreWaterline, z) + MaxInlandFromSea;
        return Mathf.Min(roadLimit, seaLimit);
    }

    static Vector3 ClampToBeach(Vector3 p)
    {
        p.z = Mathf.Clamp(p.z, GlobalMinZ, GlobalMaxZ);
        float minX = MinShoreX(p.z);
        float maxX = MaxInlandX(p.z);
        if (maxX < minX) maxX = minX;
        p.x = Mathf.Clamp(p.x, minX, maxX);
        p.y = SandY;
        return p;
    }
}
