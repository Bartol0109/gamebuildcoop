using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// What people do on the island when they are not in the restaurant: strolling, stopping to look at the sea, a chat with somebody
/// they meet, and lying on a sun lounger. They walk exactly like the guests of the restaurant: over the navmesh, round each other.
public partial class Guest
{
    enum LoungePhase { None, TurnAtSide, SitOntoBed, Recline, Reclined, SitUpFromBed, StandUp }
    LoungePhase loungePhase = LoungePhase.None;
    Transform loungerTarget;
    int loungeSide = 1;
    int loungeArmStyle;
    float loungeTimer;
    float loungePhaseDur;
    Action onLoungeDone;
    float finTuck;
    bool pendingRestaurantGetUp;

    public bool IsLounging => loungePhase != LoungePhase.None;
    public bool IsReclined => loungePhase == LoungePhase.Reclined;
    public Vector3 WorldPosition => position;

    public static Vector3 LoungerStandPoint(Transform lounger, int side) =>
        lounger.TransformPoint(new Vector3(side * 0.82f, 0f, 0.05f));

    /// The side one can get to; 0 when neither has room.
    public static int FreeLoungerSide(Transform lounger)
    {
        bool Free(int side) => NavMesh.SamplePosition(LoungerStandPoint(lounger, side), out var hit, .3f, NavMesh.AllAreas) && Flat(hit.position - LoungerStandPoint(lounger, side)).magnitude < .16f;
        bool right = Free(1), left = Free(-1);
        return right && left ? (UnityEngine.Random.value < .5f ? 1 : -1) : right ? 1 : left ? -1 : 0;
    }

    public void StartLoungingImmediate(Transform lounger, int armStyle, int side)
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;

        loungerTarget = lounger;
        loungeSide = side >= 0 ? 1 : -1;
        loungeArmStyle = Mathf.Abs(armStyle) % 3;
        loungePhase = LoungePhase.Reclined;
        SetDorsalFinTuck(1f);
        pendingRestaurantGetUp = false;
        velocity = push = Vector3.zero;
        sit = seatFeet = footR.seated = footL.seated = 0;

        position = Ground(lounger.position);
        yaw = lounger.eulerAngles.y;
        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));

        if (!gameObject.activeSelf)
        {
            poseKnown = false;
            gameObject.SetActive(true);
        }
        Set(State.Seated);
    }

    public void BeginLieDown(Transform lounger, int armStyle, int side, Action onReclined = null)
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;

        loungerTarget = lounger;
        loungeSide = side >= 0 ? 1 : -1;
        loungeArmStyle = Mathf.Abs(armStyle) % 3;
        onLoungeDone = onReclined;
        pendingRestaurantGetUp = false;
        velocity = push = Vector3.zero;
        sit = seatFeet = footR.seated = footL.seated = 0;
        Set(State.Settling);

        loungePhase = LoungePhase.TurnAtSide;
        loungeTimer = 0f;
        loungePhaseDur = 0.35f;
    }

    public void BeginGetUp(Action onStoodUp = null)
    {
        if (!IsLounging)
        {
            onStoodUp?.Invoke();
            return;
        }
        if (routine != null) StopCoroutine(routine);
        routine = null;

        onLoungeDone = onStoodUp;
        loungePhase = LoungePhase.SitUpFromBed;
        loungeTimer = 0f;
        loungePhaseDur = 0.85f;
        Set(State.Settling);
    }

    public void ResumeForRestaurant()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;

        if (IsLounging)
        {
            pendingRestaurantGetUp = true;
            if (loungePhase != LoungePhase.SitUpFromBed && loungePhase != LoungePhase.StandUp)
                BeginGetUp(null);
        }
        else
        {
            velocity = push = Vector3.zero;
            Pace = 1f;
            Arms(Hold.Swing, Hold.Swing);
            Set(State.Walking);
        }
    }

    /// Strolls past all these places to the last one.
    public void Stroll(IReadOnlyList<Vector3> places, float pace)
    {
        Pace = pace;
        Arrived = false;
        Run(Strolling(places));
    }

    IEnumerator Strolling(IReadOnlyList<Vector3> places)
    {
        Vector3 goal = places[places.Count - 1];
        yield return Travel(goal, places);
        Arrived = Flat(position - goal).magnitude < .6f;
    }

    /// Goes to the side of a lounger and turns the back to it.
    public void StepTo(Transform lounger, int side, IReadOnlyList<Vector3> places, float pace)
    {
        Pace = pace;
        Arrived = false;
        Run(SteppingTo(LoungerStandPoint(lounger, side), lounger.eulerAngles.y + side * 90, places));
    }

    IEnumerator SteppingTo(Vector3 spot, float face, IReadOnlyList<Vector3> places)
    {
        yield return Travel(spot, places);
        if (Flat(position - spot).magnitude < .6f) yield return Shift(spot, face, .04f);
        for (float t = 0; t < 2 && Mathf.Abs(Mathf.DeltaAngle(yaw, face)) > 4; t += Time.deltaTime) { Advance(Vector3.zero, face); yield return null; }
        Arrived = Flat(position - spot).magnitude < .12f;
    }

    /// Stops and looks at something, now and then with the hands on the hips.
    public void StandAndLook(Vector3 at, float seconds, bool hips)
    {
        Run(Standing(at, seconds, hips));
    }

    IEnumerator Standing(Vector3 at, float seconds, bool hips)
    {
        Set(State.Walking);
        LookAt(at, seconds);
        float face = Heading(at - position);
        for (float t = 0; t < seconds; t += Time.deltaTime)
        {
            if (hips && t > .7f) { hips = false; Arms(Hold.Hips, Hold.Hips); }
            Advance(Vector3.zero, face);
            yield return null;
        }
        Arms(Hold.Swing, Hold.Swing);
    }

    /// Once up from a lounger, one stands on the walkable floor, or a step away from it.
    IEnumerator WalkOntoNavMesh()
    {
        while (IsLounging) yield return null;
        pendingRestaurantGetUp = false;
        if (NavMesh.SamplePosition(position, out _, 1.4f, NavMesh.AllAreas)) yield break;
        if (NavMesh.SamplePosition(position, out var hit, 8, NavMesh.AllAreas)) yield return Shift(hit.position, Heading(hit.position - position), .2f);
    }

    // ------------------------------------------------------------------ Multi-Phase Lie-Down & Get-Up IK
    public static float RecliningAhead = .03f, RecliningBack = -39f;

    void PoseLounging(float dt)
    {
        if (!loungerTarget)
        {
            FinishStandUp();
            return;
        }

        clock += dt;
        Transform L = loungerTarget;

        Vector3 standRoot = Ground(LoungerStandPoint(L, loungeSide));
        Quaternion standFacingOut = L.rotation * Quaternion.Euler(0f, loungeSide * 90f, 0f);
        Vector3 standHip = standRoot + Vector3.up * (hipHeight - 0.015f);
        Vector3 standFootR = standRoot + standFacingOut * new Vector3( 0.11f, Ankle, 0.02f);
        Vector3 standFootL = standRoot + standFacingOut * new Vector3(-0.11f, Ankle, 0.02f);

        Vector3 edgeHip = L.TransformPoint(new Vector3(loungeSide * 0.18f, 0.44f, -0.06f));
        Quaternion edgeHipRot = standFacingOut * Quaternion.Euler(10f, 0f, 0f);
        Vector3 edgeFootR = standRoot + standFacingOut * new Vector3( 0.12f, Ankle, -0.08f);
        Vector3 edgeFootL = standRoot + standFacingOut * new Vector3(-0.12f, Ankle, -0.08f);

        float breath = Mathf.Sin(clock * 1.45f + seed);
        float slowDrift = (Mathf.PerlinNoise(clock * 0.22f, seed + 13f) - 0.5f);
        // the backrest of the loungers rises at about 40 degrees from 0.3 m behind the middle: the back lies against it, not in it
        Vector3 reclinedHip = L.TransformPoint(new Vector3(0f, 0.435f + breath * 0.004f, RecliningAhead));
        Quaternion reclinedHipRot = L.rotation * Quaternion.Euler(RecliningBack, 0f, slowDrift * 2.5f);
        float legRelaxR = Mathf.Sin(clock * 0.52f + seed) * 0.022f;
        float legRelaxL = Mathf.Sin(clock * 0.46f + seed + 2.1f) * 0.022f;
        Vector3 reclinedFootR = L.TransformPoint(new Vector3( 0.135f + legRelaxR * 0.4f, 0.415f, 0.66f + legRelaxR));
        Vector3 reclinedFootL = L.TransformPoint(new Vector3(-0.135f - legRelaxL * 0.4f, 0.415f, 0.64f - legRelaxL));
        Quaternion reclinedFootRotR = L.rotation * Quaternion.Euler(68f,  10f, 0f);
        Quaternion reclinedFootRotL = L.rotation * Quaternion.Euler(68f, -10f, 0f);

        float u = 1f;
        if (loungePhase != LoungePhase.Reclined)
        {
            loungeTimer += dt;
            u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(loungeTimer / Mathf.Max(0.01f, loungePhaseDur)));
        }

        Vector3 curHip = reclinedHip;
        Quaternion curHipRot = reclinedHipRot;
        Vector3 curFootR = reclinedFootR, curFootL = reclinedFootL;
        Quaternion curFootRotR = reclinedFootRotR, curFootRotL = reclinedFootRotL;
        float chestLean = breath * 1.8f;
        float headPitchDeg = 24f;
        float seaLook = 0f;
        float armReclineBlend = 1f;
        float finTarget = 0f;

        switch (loungePhase)
        {
            case LoungePhase.TurnAtSide:
                position = Vector3.MoveTowards(position, standRoot, dt * .3f);
                yaw = Mathf.LerpAngle(yaw, standFacingOut.eulerAngles.y, dt * 10f);
                SetDorsalFinTuck(0f);
                Pose(dt);
                if (loungeTimer >= loungePhaseDur)
                {
                    loungePhase = LoungePhase.SitOntoBed;
                    loungeTimer = 0f;
                    loungePhaseDur = 0.75f;
                }
                return;

            case LoungePhase.SitOntoBed:
                position = standRoot;
                curHip = Vector3.Lerp(standHip, edgeHip, u);
                curHipRot = Quaternion.Slerp(standFacingOut, edgeHipRot, u);
                curFootR = Vector3.Lerp(standFootR, edgeFootR, u);
                curFootL = Vector3.Lerp(standFootL, edgeFootL, u);
                curFootRotR = curFootRotL = standFacingOut;
                chestLean = Mathf.Sin(u * Mathf.PI) * 18f;
                headPitchDeg = 6f;
                armReclineBlend = 0f;
                if (loungeTimer >= loungePhaseDur)
                {
                    loungePhase = LoungePhase.Recline;
                    loungeTimer = 0f;
                    loungePhaseDur = 0.95f;
                }
                break;

            case LoungePhase.Recline:
                position = Ground(L.position);
                curHip = Vector3.Lerp(edgeHip, reclinedHip, u);
                curHipRot = Quaternion.Slerp(edgeHipRot, reclinedHipRot, u);
                float arcUp = Mathf.Sin(u * Mathf.PI) * 0.24f;
                curFootR = Vector3.Lerp(edgeFootR, reclinedFootR, u) + Vector3.up * arcUp;
                curFootL = Vector3.Lerp(edgeFootL, reclinedFootL, u) + Vector3.up * (arcUp * 0.85f);
                curFootRotR = Quaternion.Slerp(standFacingOut, reclinedFootRotR, u);
                curFootRotL = Quaternion.Slerp(standFacingOut, reclinedFootRotL, u);
                chestLean = Mathf.Lerp(10f, breath * 1.8f, u);
                headPitchDeg = Mathf.Lerp(8f, 24f, u);
                armReclineBlend = u;
                finTarget = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 1.4f));
                if (loungeTimer >= loungePhaseDur)
                {
                    loungePhase = LoungePhase.Reclined;
                    Set(State.Seated);
                    var cb = onLoungeDone;
                    onLoungeDone = null;
                    cb?.Invoke();
                }
                break;

            case LoungePhase.Reclined:
                position = Ground(L.position);
                seaLook = Mathf.Sin(clock * 0.35f + seed * 0.7f) * 24f + slowDrift * 18f;
                headPitchDeg = 24f - 8f + Mathf.Sin(clock * 0.27f + seed) * 7f + breath * 1.1f;
                armReclineBlend = 1f;
                finTarget = 1f;
                break;

            case LoungePhase.SitUpFromBed:
                position = Ground(L.position);
                curHip = Vector3.Lerp(reclinedHip, edgeHip, u);
                curHipRot = Quaternion.Slerp(reclinedHipRot, edgeHipRot, u);
                float swingArc = Mathf.Sin(u * Mathf.PI) * 0.22f;
                curFootR = Vector3.Lerp(reclinedFootR, edgeFootR, u) + Vector3.up * swingArc;
                curFootL = Vector3.Lerp(reclinedFootL, edgeFootL, u) + Vector3.up * (swingArc * 0.85f);
                curFootRotR = Quaternion.Slerp(reclinedFootRotR, standFacingOut, u);
                curFootRotL = Quaternion.Slerp(reclinedFootRotL, standFacingOut, u);
                chestLean = Mathf.Lerp(breath * 1.8f, 16f, u);
                headPitchDeg = Mathf.Lerp(24f, 6f, u);
                armReclineBlend = 1f - u;
                finTarget = Mathf.SmoothStep(1f, 0f, Mathf.Clamp01((u - 0.25f) / 0.75f));
                if (loungeTimer >= loungePhaseDur)
                {
                    loungePhase = LoungePhase.StandUp;
                    loungeTimer = 0f;
                    loungePhaseDur = 0.70f;
                }
                break;

            case LoungePhase.StandUp:
                position = standRoot;
                curHip = Vector3.Lerp(edgeHip, standHip, u);
                curHipRot = Quaternion.Slerp(edgeHipRot, standFacingOut, u);
                curFootR = Vector3.Lerp(edgeFootR, standFootR, u);
                curFootL = Vector3.Lerp(edgeFootL, standFootL, u);
                curFootRotR = curFootRotL = standFacingOut;
                chestLean = Mathf.Sin((1f - u) * Mathf.PI * 0.5f) * 18f;
                headPitchDeg = 4f;
                armReclineBlend = 0f;
                if (loungeTimer >= loungePhaseDur)
                {
                    FinishStandUp();
                    return;
                }
                break;
        }

        transform.SetPositionAndRotation(position, Quaternion.Euler(0f, L.eulerAngles.y, 0f));
        hips.SetPositionAndRotation(curHip, curHipRot);
        chest.localRotation = Quaternion.Euler(chestLean, seaLook * 0.14f, slowDrift * 2.0f);
        chest.localScale = new Vector3(1f + breath * 0.008f, 1f, 1f + breath * 0.014f);
        head.localRotation = Quaternion.Euler(headPitchDeg, seaLook * 0.65f, slowDrift * 4.5f);

        anger.To(0f, 0.4f, dt);
        joy.To(0.35f, 0.6f, dt);
        Face(dt, seaLook * 0.5f, headPitchDeg - 20f, 0f);

        PlaceLegWorld(legR, curFootR, curFootRotR, curHipRot * new Vector3( 0.15f, 0.35f, 1f), dt);
        PlaceLegWorld(legL, curFootL, curFootRotL, curHipRot * new Vector3(-0.15f, 0.35f, 1f), dt);
        SetDorsalFinTuck(finTarget);
        PlaceTransitionArms(L, curHipRot, armReclineBlend, breath, slowDrift, dt);

        if (solid) solid.transform.position = hips.position;
        poseKnown = true;
    }

    void FinishStandUp()
    {
        Vector3 standPos = loungerTarget ? Ground(LoungerStandPoint(loungerTarget, loungeSide)) : position;
        float standYaw = loungerTarget ? (loungerTarget.eulerAngles.y + loungeSide * 90f) : yaw;
        loungePhase = LoungePhase.None;
        SetDorsalFinTuck(0f);
        loungerTarget = null;
        position = standPos;
        yaw = standYaw;
        velocity = push = Vector3.zero;
        sit = seatFeet = footR.seated = footL.seated = 0;
        poseKnown = false;
        Plant();
        Arms(Hold.Swing, Hold.Swing);
        Set(State.Walking);
        Pose(0.02f);

        var cb = onLoungeDone;
        onLoungeDone = null;
        cb?.Invoke();
    }

    void PlaceLegWorld(Limb leg, Vector3 ankleWorld, Quaternion footRot, Vector3 kneePole, float dt)
    {
        if (leg == null || !leg.upper || !leg.lower || !leg.end) return;
        Vector3 hip = hips.TransformPoint(leg.root);
        Vector3 reached = Bend(leg, hip, ankleWorld, kneePole, 1, dt);
        leg.end.SetPositionAndRotation(reached, footRot);
    }

    void PlaceTransitionArms(Transform L, Quaternion hipRot, float reclineBlend, float breath, float drift, float dt)
    {
        PlaceTransitionArm(armR, L, hipRot, reclineBlend, breath, drift, dt);
        PlaceTransitionArm(armL, L, hipRot, reclineBlend, breath, drift, dt);
    }

    void PlaceTransitionArm(Limb arm, Transform L, Quaternion hipRot, float reclineBlend, float breath, float drift, float dt)
    {
        if (arm == null || !arm.upper || !arm.lower || !arm.end) return;
        float s = arm.side;
        Vector3 shoulder = chest.TransformPoint(arm.root);

        Vector3 braceWorld = hips.position + hipRot * new Vector3(s * 0.25f, -0.08f, 0.14f);
        Vector3 bracePole = hipRot * new Vector3(s * 0.9f, 0.2f, -0.7f);

        Vector3 sunLocal, sunPoleLocal;
        if (loungeArmStyle == 0)
        {
            sunLocal = new Vector3(s * 0.11f, 0.80f + breath * 0.006f, -0.58f);
            sunPoleLocal = new Vector3(s * 1.0f, 0.35f, -0.2f);
        }
        else if (loungeArmStyle == 1)
        {
            sunLocal = new Vector3(s * 0.08f, 0.56f + breath * 0.012f, -0.10f);
            sunPoleLocal = new Vector3(s * 0.9f, -0.25f, -0.35f);
        }
        else
        {
            sunLocal = new Vector3(s * 0.28f, 0.39f, 0.18f + drift * 0.03f);
            sunPoleLocal = new Vector3(s * 0.85f, -0.2f, -0.4f);
        }
        Vector3 sunWorld = L.TransformPoint(sunLocal);
        Vector3 sunPole = L.TransformDirection(sunPoleLocal);

        Vector3 target = Vector3.Lerp(braceWorld, sunWorld, reclineBlend);
        Vector3 pole = Vector3.Slerp(bracePole.normalized, sunPole.normalized, reclineBlend);
        Vector3 wrist = Bend(arm, shoulder, target, pole, -1, dt);
        arm.end.SetPositionAndRotation(wrist, Quaternion.Slerp(hipRot, L.rotation * Quaternion.Euler(0f, s * 15f, 0f), reclineBlend));
        if (arm.tip) arm.tip.localRotation = Quaternion.Euler(0f, 0f, -s * 14f);
    }

    void SetDorsalFinTuck(float tuck)
    {
        finTuck = Mathf.Clamp01(tuck);
        if (!dorsalFin)
            dorsalFin = (head ? head.Find("DorsalFin") : null) ?? (chest ? chest.Find("DorsalFin") : null);
        if (!dorsalFin) return;
        float s = 1f - finTuck;
        dorsalFin.localScale = s <= 0.02f ? Vector3.zero : new Vector3(s, s, s);
    }

    void OnDisable() => SetDorsalFinTuck(0f);
}
