using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// The guest's body. Nothing is a recorded clip: feet stay where they were put down until the next
/// step, arms and legs are solved to reach their targets, everything else follows on soft springs.
public partial class Guest
{
    [Serializable]
    public class Limb
    {
        public Transform upper, lower, end, tip;
        [Tooltip("Joint, measured from the bone it hangs on (hips or chest).")]
        public Vector3 root;
        public float upperLength, lowerLength, side;
        public float Length => upperLength + lowerLength;
        /// Which way the elbow or knee points right now; it swings round, never flips.
        [NonSerialized] public Vector3 bend;
    }

    [Header("Rig, filled in by GuestBuilder")]
    public Transform hips;
    public Transform chest, head, jaw, pupilR, pupilL, lidR, lidL, browR, browL, dorsalFin;
    public Limb armR, armL, legR, legL;
    public Vector3 jawRest, chin, temple;
    public float lidOpen = 60, lidTilt, hipHeight = .7f;
    [Header("Angry face, in degrees")]
    [Tooltip("How far the lids stay open.")]
    public float angryLids = 20;
    [Tooltip("How far lids and brows slant down towards the nose.")]
    public float angryLidTilt = 26, angryBrowTilt = 27;
    [Tooltip("How far the brows come down over the eyes.")]
    public float angryBrows = 34;
    [Tooltip("How far the front of a happy brow goes up.")]
    public float happyBrows = 9;
    [Tooltip("How far in front of the middle of the chair the hips are: a round back needs more room.")]
    public float seatForward = .02f;
    public Rigidbody solid;
    [Tooltip("How far the wrist stays below the tray, and where the elbow points, so that the arm never goes through it.")]
    public float trayPalm = .06f;
    [Tooltip("Where the wrist is under the tray, from its middle: to the right and forward. Too far forward and the arm cannot reach it.")]
    public Vector2 trayGrip = new Vector2(-.06f, -.16f);
    public Vector3 trayElbow = new Vector3(-.35f, -1, -.1f);

    const float Ankle = .065f;
    /// Where the hips are when seated.
    const float SeatHip = Seat.Cushion + .085f;
    float SeatForward => seatForward;
    /// The wider the guest, the less the chair goes back under the table.
    float Tucked => Seat.Used + seatForward - .02f;
    /// From the middle of the pulled-out chair to where the guest stands in front of it.
    const float Step = .31f;

    enum Hold { Swing, Lap, Table, Talk, Chin, Scratch, Wave, Chair, Hips, Food, Point, Tray, Wipe, Umbrella, Cutlery }

    struct HandPose
    {
        public Vector3 position;
        public Quaternion rotation;
        public float curl;
        /// Both joints of the fingers, and how much they pinch something small or make a fist.
        public Vector2 bend;
        public float pinch, fist, point;
    }

    class Arm { public Hold hold; public HandPose from, local; public float time = 1, length = .5f, curl, arch = .05f, look; public bool posed, lap, held; public Vector3 spot; }

    class Foot
    {
        public Vector3 at, from;       // ankle's spot on the floor
        public float yaw, fromYaw, t, seated, pitch, shift, shiftVelocity, shiftGoal;
        public bool moving;
        public float cycle;
    }

    struct Soft
    {
        public float value;
        float speed;
        public float To(float target, float time, float dt) => value = Mathf.SmoothDamp(value, target, ref speed, time, 9999, dt);
    }

    readonly Arm right = new Arm(), left = new Arm();
    readonly Foot footR = new Foot(), footL = new Foot();
    Soft height, stride, chestYaw, chestPitch, chestRoll, headYaw, headPitch, headRoll, eyeYaw, eyePitch, jawOpen, squint, laughing, slump, floor, anger, joy;
    Feeling feeling = Feeling.Neutral;
    float helloTime;
    float sit, seatFeet, hop, hopLean, phase, clock, seed;
    float blink = 2, blinkTime = 1, gazeTime, talkTime, nodTime = 9, refuseTime = 9, laughTime, armsTime, legsTime, attention;
    Vector3 gaze;
    bool hasGaze, poseKnown;

    Vector3 Right => Quaternion.Euler(0, yaw, 0) * Vector3.right;
    Vector3 Forward => Quaternion.Euler(0, yaw, 0) * Vector3.forward;
    public Vector3 EyePosition => (lidR.position + lidL.position) / 2;
    public bool Talking => talkTime > 0;

    // ------------------------------------------------------------------ what it is busy with
    public void LookAt(Vector3 point, float seconds) { gaze = point; gazeTime = seconds; hasGaze = true; }

    public void Talk(Vector3 listener, float seconds)
    {
        talkTime = seconds;
        LookAt(listener, seconds + .5f);
        if (Current != State.Seated) return;
        bool both = Random.value < .35f, rightHand = Random.value < .5f;
        Arms(both || rightHand ? Hold.Talk : Hold.Table, both || !rightHand ? Hold.Talk : Hold.Table);
        armsTime = seconds;
    }

    public void Listen(Vector3 speaker, float seconds)
    {
        LookAt(speaker, seconds);
        if (Random.value < .7f) nodTime = -Random.Range(.4f, seconds * .6f);
    }

    public void Laugh(float seconds) => laughTime = seconds;

    /// Sits up, raises a hand and waves until the waiter looks.
    public void CallWaiter(Vector3 waiter, float seconds)
    {
        LookAt(waiter, seconds + .6f);
        bool rightHand = Vector3.Dot(waiter - position, Right) > 0 == Random.value < .8f;      // mostly the nearer hand
        Arms(rightHand ? Hold.Wave : Hold.Table, rightHand ? Hold.Table : Hold.Wave);
        armsTime = seconds;
        attention = -1;
    }

    /// Shows in the face and in how they sit.
    public void Feel(Feeling f)
    {
        if (feeling == f) return;
        feeling = f;
        armsTime = Mathf.Min(armsTime, .6f);
        legsTime = Mathf.Min(legsTime, .3f);
    }

    /// A short wave and a look, without slowing down.
    public void Hello(Vector3 who)
    {
        LookAt(who, 1.5f);
        nodTime = -.15f;
        if (Current != State.Walking) return;
        bool rightHand = !brollyOut && Vector3.Dot(who - position, Right) > 0;
        Arms(rightHand ? Hold.Wave : Hold.Swing, rightHand ? Hold.Swing : Hold.Wave);
        helloTime = 1.35f;
    }

    public void Nod() => nodTime = 0;
    /// No, thank you.
    public void ShakeHead() => refuseTime = 0;
    public void LowerArms() => RestArms(false);

    /// Standing inside the door: which table shall it be?
    public void LookAround(float seconds)
    {
        Vector3 d = Quaternion.Euler(0, yaw + Random.Range(25f, 70f) * (Random.value < .5f ? -1 : 1), 0) * Vector3.forward;
        LookAt(position + d * 5 + Vector3.up, seconds);
    }

    void Arms(Hold r, Hold l) { Change(right, r); Change(left, l); }

    void Change(Arm arm, Hold hold)
    {
        if (arm == right && brollyOut && (hold == Hold.Swing || hold == Hold.Hips)) hold = Hold.Umbrella;
        if (fork && hold != Hold.Cutlery) return;        // both hands are full
        if (arm.hold == hold && arm.posed) return;
        arm.look = 0;
        arm.held = arm.hold == Hold.Food;
        arm.arch = hold == Hold.Wipe || arm.hold == Hold.Wipe ? .3f : .05f;      // over the edge of the worktop, not through it
        arm.hold = hold;
        arm.from = arm.local;
        arm.time = arm.posed ? 0 : 1;
        arm.length = hold == Hold.Swing ? .5f : Random.Range(.5f, .75f);
    }

    void RestArms(bool now)
    {
        float pick = Random.value;
        if (feeling == Feeling.Angry) pick = pick < .75f ? 0 : .8f;       // fingers on the table, or the chin in the hand
        if (pick < .4f) Arms(Hold.Table, Hold.Table);
        else if (pick < .58f) Arms(Hold.Lap, Hold.Lap);
        else if (pick < .72f) Arms(Hold.Table, Hold.Lap);
        else if (pick < .84f) Arms(Hold.Chin, Hold.Table);
        else if (pick < .95f) Arms(Hold.Table, Hold.Chin);
        else Arms(Hold.Scratch, Hold.Table);
        armsTime = right.hold == Hold.Scratch ? 1.8f : Random.Range(4f, 11f);
        if (now) right.time = left.time = 1;
    }

    /// Small changes of posture while sitting.
    void Fidget()
    {
        float dt = Time.deltaTime;
        armsTime -= dt;
        if (armsTime <= 0) RestArms(false);
        legsTime -= dt;
        if (legsTime <= 0)
        {
            legsTime = Random.Range(5f, 14f);
            footR.shiftGoal = Random.Range(-.08f, .02f);
            footL.shiftGoal = Random.Range(-.08f, .02f);
            attention = feeling == Feeling.Angry ? Random.Range(-1f, -.5f) : feeling == Feeling.Happy ? Random.Range(0, 1f) : Random.Range(-1f, 1f);      // sits up or sinks back a little
            if (feeling == Feeling.Angry) { legsTime *= .5f; if (Random.value < .3f) ShakeHead(); }
        }
        if (gazeTime <= 0)
        {
            // somebody is to blame
            if (feeling == Feeling.Angry && room && Random.value < .45f) { LookAt(room.WaiterEye, Random.Range(1.5f, 3)); return; }
            // nobody to look at: the sea, the street, the table
            float a = Random.value < .4f ? Random.Range(-12f, 12f) : Random.Range(-65f, 65f);
            Vector3 d = Quaternion.Euler(0, yaw + a, 0) * Vector3.forward;
            LookAt(position + d * 3 + Vector3.up * (Mathf.Abs(a) < 12 ? .55f : Random.Range(.9f, 1.5f)), Random.Range(1.5f, 4.5f));
        }
    }

    // ------------------------------------------------------------------ pose
    void Plant() => Plant(position, yaw);

    void Plant(Vector3 p, float heading)
    {
        Quaternion q = Quaternion.Euler(0, heading, 0);
        foreach (var (foot, leg) in Feet)
        {
            foot.at = foot.from = Ground(p + q * new Vector3(leg.root.x * 1.05f, 0, .03f));
            foot.yaw = foot.fromYaw = heading + leg.side * 8;
            foot.moving = false;
            foot.t = 1;
        }
    }

    (Foot, Limb)[] feet;
    (Foot, Limb)[] Feet => feet ??= new[] { (footR, legR), (footL, legL) };

    void Awake()
    {
        GrowFingers();
        RememberJoints();
        seed = Random.value * 100;
        clock = Random.value * 10;
        footL.cycle = .5f;
        blink = Random.Range(.5f, 5f);
        legsTime = Random.Range(0f, 8f);
    }

    void Pose(float dt)
    {
        clock += dt;
        Quaternion turn = Quaternion.Euler(0, yaw, 0);
        float speed = velocity.magnitude;
        if (!poseKnown) { floor.value = Ground(position).y; stride.value = 0; slump.value = 0; }
        stride.To(Mathf.Clamp01(speed / .85f), .12f, dt);
        MoveFeet(dt, speed, turn);
        position.y = floor.To((footR.at.y + footL.at.y) / 2, .09f, dt);

        // ---- the hips: they carry the weight from one foot to the other
        float s = stride.value, beat = 2 * Mathf.PI * (phase - .21f), swing = Mathf.Cos(2 * Mathf.PI * (phase - .44f)) * s;
        float idle = (1 - s) * (1 - sit);
        float weight = Mathf.Sin(clock * .45f + seed) * idle;
        float standing = hipHeight - .014f - .04f * s + Mathf.Cos(beat * 2) * .015f * s - Mathf.Abs(weight) * .006f;
        float y = Mathf.Lerp(standing, SeatHip, sit) + hop * .022f;
        height.To(y, poseKnown ? .035f : .0001f, dt);
        Vector3 sway = turn * new Vector3(-Mathf.Cos(beat) * .02f * s + weight * .022f, 0, 0);
        transform.SetPositionAndRotation(position, turn);
        // whoever bends over a worktop sticks their bottom out, so the belly stays on this side of the edge
        Vector3 back = Nimble ? turn * Vector3.back * (Mathf.Sin(Mathf.Max(0, leanIn.value) * Mathf.Deg2Rad) * .24f) : Vector3.zero;
        hips.position = position + sway + back + Vector3.up * height.value;

        // ---- gaze: eyes first, then the head, the chest last and least
        gazeTime -= dt;
        Vector3 ahead = position + turn * new Vector3(0, hipHeight + .5f, 4);
        Vector3 look = hasGaze && gazeTime > 0 ? gaze : ahead;
        Vector3 to = Quaternion.Inverse(turn) * (look - (position + Vector3.up * (height.value + .62f)));
        float wantYaw = Mathf.Clamp(Mathf.Atan2(to.x, Mathf.Max(to.z, .05f)) * Mathf.Rad2Deg, -88, 88);
        float wantPitch = Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -30, 32);
        float drift = (Mathf.PerlinNoise(clock * .35f, seed) - .5f) * 5;

        talkTime -= dt;
        laughTime -= dt;
        anger.To(feeling == Feeling.Angry ? 1 : 0, .3f, dt);
        joy.To(feeling == Feeling.Happy ? 1 : 0, .4f, dt);
        if (helloTime > 0 && (helloTime -= dt) <= 0 && Current == State.Walking) Arms(Hold.Swing, Hold.Swing);
        nodTime += dt;
        laughing.To(laughTime > 0 ? 1 : 0, .18f, dt);
        float shake = Mathf.Sin(clock * 21) * laughing.value;
        float nod = nodTime > 0 && nodTime < 1.1f ? Mathf.Sin(nodTime / 1.1f * Mathf.PI * 4) * 7 * Mathf.Sin(nodTime / 1.1f * Mathf.PI) : 0;
        refuseTime += dt;
        float no = refuseTime < 1.7f ? Mathf.Sin(refuseTime / 1.7f * Mathf.PI * 6) * 19 * Mathf.Sin(refuseTime / 1.7f * Mathf.PI) : 0;
        float talking = talkTime > 0 ? 1 : 0;
        float stress = talking * (Mathf.PerlinNoise(clock * 1.7f, seed + 7) - .5f);
        float breath = Mathf.Sin(clock * 1.7f + seed);

        slump.To(attention * sit, .9f, dt);
        chestYaw.To(wantYaw * .3f, .34f, dt);
        leanIn.To(wantLean, .22f, dt);
        tipBack.To(wantTip, .2f, dt);
        chestPitch.To(Mathf.Sin(sit * Mathf.PI) * 30 + s * 3 + sit * 2 + laughing.value * 6 + stress * 9 + leanIn.value - tipBack.value * .3f, .13f, dt);
        chestRoll.To(stress * 5 + drift * .4f, .3f, dt);
        headYaw.To(wantYaw * .42f + drift, .2f, dt);
        headPitch.To(wantPitch * .55f - Mathf.Sin(sit * Mathf.PI) * 14 - laughing.value * 10 + stress * 10 - tipBack.value + leanIn.value * .4f + anger.value * 5 - joy.value * 2, .18f, dt);
        headRoll.To(wantYaw * .05f + stress * 12 + drift * .5f, .28f, dt);

        hips.rotation = turn * Quaternion.Euler(hopLean * 5 - sit * 3 + slump.value * -1.5f, -swing * 3, Mathf.Cos(beat) * 3.2f * s - weight * 2);
        chest.localRotation = Quaternion.Euler(chestPitch.value + breath * .9f + slump.value * 3.5f - hopLean * 4 + shake * 1.3f, chestYaw.value + swing * 7, chestRoll.value - Mathf.Cos(beat) * 1.6f * s + weight * 2.5f);
        chest.localScale = new Vector3(1 + breath * .006f, 1, 1 + breath * .011f);
        head.localRotation = Quaternion.Euler(headPitch.value + nod - s * 2 - slump.value * 3 + shake * .9f, headYaw.value + no - swing * 3.5f, headRoll.value - Mathf.Cos(beat) * 1.2f * s);

        Face(dt, wantYaw, wantPitch, talking);
        PlaceLeg(footR, legR, dt, turn);
        PlaceLeg(footL, legL, dt, turn);
        Reach(right, armR, dt, turn, swing);
        Reach(left, armL, dt, turn, -swing);
        if (solid) solid.transform.position = hips.position;
        poseKnown = true;
    }

    void Face(float dt, float wantYaw, float wantPitch, float talking)
    {
        float restYaw = wantYaw - chestYaw.value - headYaw.value, restPitch = wantPitch - headPitch.value;
        eyeYaw.To(Mathf.Clamp(restYaw, -24, 24), .045f, dt);
        eyePitch.To(Mathf.Clamp(restPitch, -16, 18), .045f, dt);
        pupilR.localRotation = pupilL.localRotation = Quaternion.Euler(eyePitch.value, eyeYaw.value, 0);

        blink -= dt;
        if (blink <= 0) { blinkTime = 0; blink = Random.value < .18f ? .28f : Random.Range(1.8f, 5.5f); }
        blinkTime += dt;
        float shut = blinkTime < .2f ? Mathf.Sin(Mathf.Clamp01(blinkTime / .2f) * Mathf.PI) : 0;
        squint.To(laughing.value * .55f, .12f, dt);
        shut = Mathf.Max(shut, squint.value);
        float mad = anger.value * (1 - laughing.value), open = Mathf.Lerp(lidOpen, Mathf.Min(lidOpen, angryLids), mad) - eyePitch.value * .8f;
        float slant = Mathf.Lerp(-lidTilt, angryLidTilt, mad) * (1 - shut);
        lidR.localRotation = Quaternion.Euler(0, 0, slant) * Quaternion.Euler(Mathf.Lerp(-open, 64, shut), 0, 0);
        lidL.localRotation = Quaternion.Euler(0, 0, -slant) * Quaternion.Euler(Mathf.Lerp(-open, 64, shut), 0, 0);
        if (browR)
        {
            // they slide over the eyeball: down and together when angry, up when happy
            float down = mad * angryBrows - Mathf.Max(joy.value, laughing.value) * (1 - mad) * happyBrows + Mathf.Max(0, shut - squint.value) * 4;
            browR.localRotation = Quaternion.Euler(0, 0, mad * angryBrowTilt) * Quaternion.Euler(down, 0, 0);
            browL.localRotation = Quaternion.Euler(0, 0, -mad * angryBrowTilt) * Quaternion.Euler(down, 0, 0);
        }

        // syllables, with gaps between the sentences
        float words = Mathf.Clamp01(Mathf.PerlinNoise(clock * .8f, seed + 30) * 2.4f - .45f);
        float syllable = Mathf.Abs(Mathf.Sin(clock * 11.5f + Mathf.Sin(clock * 3.1f) * 2));
        float wide = Mathf.Max(talking * words * (.25f + syllable * .75f), laughing.value * (.75f + .25f * Mathf.Sin(clock * 21)));
        chew -= dt;
        if (chew > 0) wide = Mathf.Max(wide, .22f + .2f * Mathf.Sin(clock * 13));
        jawOpen.To(Mathf.Max(wide, bite), .035f, dt);
        jaw.localPosition = jawRest + new Vector3(0, -.042f, -.008f) * jawOpen.value;
        jaw.localRotation = Quaternion.Euler(jawOpen.value * 9, 0, 0);
    }

    // ------------------------------------------------------------------ legs
    void MoveFeet(float dt, float speed, Quaternion turn)
    {
        bool walking = speed > .1f && sit < .05f;
        float cycleLength = hipHeight * (.7f + .62f * speed), cadence = Mathf.Max(.85f, speed / cycleLength);
        const float air = .42f;
        float before = phase;
        if (walking) phase = Mathf.Repeat(phase + cadence * dt, 1);
        foreach (var (foot, leg) in Feet)
        {
            var other = foot == footR ? footL : footR;
            Vector3 home = position + turn * new Vector3(leg.root.x * 1.05f, 0, .03f);
            float toes = yaw + leg.side * 8;
            float was = Mathf.Repeat(before + foot.cycle, 1), now = Mathf.Repeat(phase + foot.cycle, 1);
            bool start = false;
            if (walking) start = now < air * .5f && (now < was || Flat(foot.at - home).magnitude > .05f);
            else if (sit < .05f) start = !other.moving && (Flat(foot.at - home).magnitude > .06f || Mathf.Abs(Mathf.DeltaAngle(foot.yaw, toes)) > 16);
            if (start && !foot.moving)
            {
                foot.moving = true;
                foot.t = 0;
                foot.from = foot.at;
                foot.fromYaw = foot.yaw;
            }
            if (foot.moving)
            {
                foot.t = Mathf.Min(1, foot.t + dt * (walking ? cadence / air : 3.2f));
                Vector3 landing = home + velocity * ((1 - foot.t) * air / cadence + .5f * (1 - air) / cadence);
                landing.y = Ground(landing).y;
                float k = foot.t * foot.t * (3 - 2 * foot.t);
                foot.at = Vector3.Lerp(foot.from, landing, k);
                foot.yaw = Mathf.LerpAngle(foot.fromYaw, toes + yawVelocity * .1f, k);
                if (foot.t >= 1) { foot.moving = false; foot.at = landing; }
            }
            float pitch = 0;
            if (walking)
            {
                if (now < air) pitch = Mathf.Lerp(30, -13, Mathf.SmoothStep(0, 1, now / air));
                else if (now < air + .1f) pitch = Mathf.Lerp(-13, 0, (now - air) / .1f);
                else if (now > .78f) pitch = Mathf.Lerp(0, 30, Mathf.Pow((now - .78f) / .22f, 1.5f));
            }
            foot.pitch = Mathf.Lerp(foot.pitch, pitch * stride.value, 1 - Mathf.Exp(-30 * dt));
            foot.seated = Mathf.MoveTowards(foot.seated, sit > .5f ? seatFeet : 0, dt * (foot == footR ? 2.1f : 1.6f));
        }
    }

    void PlaceLeg(Foot foot, Limb leg, float dt, Quaternion turn)
    {
        Vector3 hip = hips.TransformPoint(leg.root);
        float lift = foot.moving ? Mathf.Sin(foot.t * Mathf.PI) * Mathf.Lerp(.045f, .075f, stride.value) : 0;
        float tip = Mathf.Sin(Mathf.Abs(foot.pitch) * Mathf.Deg2Rad) * (foot.pitch > 0 ? .13f : .05f);
        Vector3 ankle = foot.at + Vector3.up * (Ankle + lift + tip);
        Quaternion sole = Quaternion.Euler(foot.pitch, foot.yaw, 0);

        float k = Mathf.SmoothStep(0, 1, foot.seated);
        if (k > 0)
        {
            // thigh along the cushion, shin down; short legs end on tiptoe or dangle
            foot.shift = Mathf.SmoothDamp(foot.shift, foot.shiftGoal, ref foot.shiftVelocity, .45f, 9, dt);
            float ground = position.y + Ankle, hang = hip.y - leg.upperLength * .13f - leg.lowerLength;
            float gap = hang - ground;
            float dangle = Mathf.InverseLerp(.11f, .2f, gap);
            float kick = Mathf.Sin(clock * 3.6f + (leg.side > 0 ? 0 : Mathf.PI)) * .07f * dangle + foot.shift;
            Vector3 down = hip + turn * new Vector3(leg.side * .015f, 0, leg.upperLength * .97f + kick);
            down.y = Mathf.Max(ground, hang + Mathf.Abs(kick) * .3f);
            float toe = Mathf.Lerp(Mathf.Asin(Mathf.Clamp01((down.y - ground) / .2f)) * Mathf.Rad2Deg, 16, dangle);
            ankle = Vector3.Lerp(ankle, down, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .03f;
            sole = Quaternion.Slerp(sole, turn * Quaternion.Euler(toe, leg.side * 7, 0), k);
        }
        Vector3 pole = turn * new Vector3(leg.side * .12f, sit * .9f, 1);
        Vector3 reached = Bend(leg, hip, ankle, pole, 1, dt);
        leg.end.SetPositionAndRotation(reached, sole);
    }

    // ------------------------------------------------------------------ arms
    void Reach(Arm arm, Limb limb, float dt, Quaternion turn, float swing)
    {
        arm.time += dt / arm.length;
        if (arm.hold == Hold.Table) FindRest(arm, limb, turn, dt);
        HandPose want = Target(arm.hold, limb, turn, swing, arm), result = want;
        if (arm.posed && arm.time < 1)
        {
            float k = Mathf.SmoothStep(0, 1, arm.time);
            Vector3 from = position + turn * arm.from.position;
            result.position = Vector3.Lerp(from, want.position, k) + turn * new Vector3(limb.side * .05f, arm.arch, .02f) * Mathf.Sin(arm.time * Mathf.PI);
            result.rotation = Quaternion.Slerp(turn * arm.from.rotation, want.rotation, k);
            result.curl = Mathf.Lerp(arm.from.curl, want.curl, k);
            result.bend = Vector2.Lerp(arm.from.bend, want.bend, k);
            result.pinch = Mathf.Lerp(arm.from.pinch, want.pinch, Mathf.InverseLerp(.6f, 1, k));
            result.fist = Mathf.Lerp(arm.from.fist, want.fist, k);
            result.point = Mathf.Lerp(arm.from.point, want.point, k);
            if (AtTable)
            {
                RoundTheEdge(ref result, from.y, want.position.y, arm.time, limb.side, turn);
                // to a glass a little from above and from its side, with open fingers, not through it; and away from it the same way
                if (arm.hold == Hold.Food || arm.held)
                {
                    float near = arm.hold == Hold.Food ? arm.time : 1 - arm.time;
                    Quaternion grip = arm.hold == Hold.Food ? want.rotation : turn * arm.from.rotation;
                    result.position += (grip * Vector3.right * (limb.side * .05f) + Vector3.up * (broad ? .02f : .1f)) * Mathf.Sin(Mathf.Pow(near, 1.6f) * Mathf.PI);
                    result.rotation = Quaternion.Slerp(result.rotation, grip, Mathf.InverseLerp(.35f, .7f, near));
                    float shut = Mathf.InverseLerp(.72f, 1, near);
                    result.bend = Vector2.Lerp(new Vector2(-3, 8), arm.hold == Hold.Food ? want.bend : arm.from.bend, shut);
                    result.fist *= shut;
                }
            }
        }
        if (AtTable) OverThings(ref result, arm, limb);
        Vector3 shoulder = chest.TransformPoint(limb.root);
        bool above = arm.hold == Hold.Wipe || arm.arch > .1f && arm.time < .7f;       // the elbow out to the side, over the worktop
        Vector3 pole = chest.rotation * (arm.hold == Hold.Tray ? trayElbow : above ? new Vector3(limb.side, .75f, -.3f) : new Vector3(limb.side * .8f, -1, -.5f));
        // whoever works here has rubber arms: rather a little longer than not quite there
        float longer = Nimble || AtTable && arm.hold is Hold.Food or Hold.Table or Hold.Cutlery ? Mathf.Clamp((result.position - shoulder).magnitude / (limb.Length * .93f), 1, Nimble ? 1.5f : 1.3f) : 1;
        if (AtTable) pole = FreeElbow(limb, shoulder, result.position, pole, longer);
        limb.upper.localScale = limb.lower.localScale = new Vector3(1, longer, 1);
        Vector3 wrist = Bend(limb, shoulder, result.position, pole, -1, dt, longer);

        // the forearm takes part of the hand's twist
        Vector3 along = -limb.lower.up, twisted = Vector3.ProjectOnPlane(result.rotation * Vector3.forward, along);
        if (twisted.sqrMagnitude > .01f) limb.lower.rotation = Quaternion.Slerp(limb.lower.rotation, Quaternion.LookRotation(twisted, -along), .5f);
        limb.end.SetPositionAndRotation(wrist, result.rotation);
        MoveTool(arm, limb, wrist, result.rotation);
        MoveFingers(limb, result, dt);
        if (arm == right) PlaceUmbrella(wrist, limb, turn, dt);
        if (arm.hold == Hold.Wipe) MoveCloth(arm.time >= 1, wrist - limb.end.up * (PalmLength * limb.Length / .57f), dt);

        arm.posed = true;
        arm.local.position = Quaternion.Inverse(turn) * (result.position - position);
        arm.local.rotation = Quaternion.Inverse(turn) * result.rotation;
        arm.local.curl = result.curl;
        arm.local.bend = result.bend;
        arm.local.pinch = result.pinch;
        arm.local.fist = result.fist;
        arm.local.point = result.point;
    }

    HandPose Target(Hold hold, Limb limb, Quaternion turn, float swing, Arm arm)
    {
        float side = limb.side, size = limb.Length / .57f, beat = clock * 2 * Mathf.PI;
        Vector3 shoulder = chest.TransformPoint(limb.root);
        Vector3 At(float x, float y, float z) => turn * new Vector3(x * side, y, z);
        HandPose Make(Vector3 p, Vector3 fingers, Vector3 palm, float curl, float round = -1, float along = .085f)
        {
            Vector3 up = -fingers.normalized, r = Vector3.ProjectOnPlane(palm * -side, up).normalized;
            if (round >= 0) return new HandPose { position = p, rotation = Quaternion.LookRotation(Vector3.Cross(r, up), up), curl = curl, bend = Wrap(round, along), fist = Mathf.InverseLerp(.045f, .02f, round) };
            return new HandPose { position = p, rotation = Quaternion.LookRotation(Vector3.Cross(r, up), up), curl = curl, bend = Loose(curl) };
        }
        switch (hold)
        {
            case Hold.Lap:
            case Hold.Table when arm.lap:
                return Make(hips.TransformPoint(limb.root.x * .42f, 0, 0) + turn * new Vector3(0, .115f, .21f * size), At(-.45f, -.12f, 1), Vector3.down, 12);
            case Hold.Table:
            {
                Vector3 p = position + turn * new Vector3(arm.spot.x, 0, TableEdge + arm.spot.z);
                p.y = position.y + Seat.TableTop + .046f;
                float tap = Mathf.Max(0, Mathf.Sin(beat * 1.6f)) * Mathf.Max(Mathf.Clamp01(Mathf.PerlinNoise(clock * .3f, seed + side * 9) * 5 - 3), side > 0 ? anger.value * 1.3f : 0);
                return Make(p, Quaternion.Euler(0, arm.spot.y, 0) * turn * Vector3.forward, Vector3.down, 4 - tap * 14);
            }
            case Hold.Talk:
            {
                float a = clock * 2.3f + side, b = clock * 3.4f + side * 2;
                Vector3 p = shoulder + At(.02f + Mathf.Sin(a) * .06f, -.1f + Mathf.Sin(b) * .06f, .37f + Mathf.Sin(a * .7f) * .04f) * size;
                return Make(p, At(-.2f + Mathf.Sin(a) * .25f, .75f + Mathf.Sin(b) * .3f, .75f), At(-.8f, .45f, -.1f), 14 + Mathf.Sin(b) * 12);
            }
            case Hold.Chin:
                return Make(head.TransformPoint(Vector3.Scale(chin, new Vector3(side, 1, 1))) , At(-.5f, .85f, -.25f), At(-.35f, 0, -1), 46);
            case Hold.Scratch:
            {
                float rub = Mathf.Sin(beat * 2.4f);
                return Make(head.TransformPoint(Vector3.Scale(temple, new Vector3(side, 1, 1)) + Vector3.up * rub * .015f), At(-.4f, 1, -.1f), At(-1, 0, 0), 28 + rub * 14);
            }
            case Hold.Wave:
            {
                float wave = Mathf.Sin(beat * 1.9f);
                return Make(shoulder + At(.29f + wave * .06f, .33f, .14f) * size, At(wave * .4f, 1, .05f), At(-.15f, 0, 1), -4);
            }
            case Hold.Food when dish || side < 0 && inLeft:
            {
                // fingers round the sides, thumbs underneath
                bool other = side < 0 && inLeft;
                Transform thing = other ? inLeft : dish;
                float thick = other ? leftRadius : dishRadius;
                Vector3 middle = thing.position + thing.up * (other ? leftHeight : dishHeight);
                if (thick < 0 && AtTable && looseFry) return Pinch(middle, side, turn);
                if (thick > .02f && thick < .1f)
                {
                    // a cup, a bottle or a glass: the arm goes straight to it, the palm lies against its side and the fingers close until they touch
                    Vector3 to = Vector3.ProjectOnPlane(middle - shoulder, Vector3.up);
                    float way = to.sqrMagnitude > .001f ? Mathf.Clamp(Vector3.SignedAngle(turn * Vector3.forward, to, Vector3.up) * side, -48, 34) : 0;
                    Quaternion tipped = Quaternion.FromToRotation(Vector3.up, thing.up) * turn;
                    Vector3 fingers = tipped * (Quaternion.Euler(0, way * side, 0) * Vector3.forward), away = tipped * (Quaternion.Euler(0, way * side, 0) * new Vector3(side, 0, 0));
                    return Make(middle + away * (thick + PalmFlesh) - fingers * .055f, fingers, -away, 60, thick, .055f);
                }
                if (AtTable && thick > .1f && dishHeight < .05f)      // a fish: by both ends, from above
                    return Make(middle + turn * new Vector3((thick + .02f) * side, .065f, -.13f), At(-.3f, -.2f, 1), At(-.5f, -.85f, 0), 20);
                if (AtTable && thick > .1f)      // a burger: a hand flat on each side, the fingers bent round it
                    return Make(middle + turn * new Vector3((thick + PalmFlesh) * side, 0, -.08f), At(-.04f, .3f, 1), At(-1, .1f, 0), 20, thick, .08f);
                Vector3 p = middle + turn * new Vector3((thick + .03f) * side, -.01f, -.1f * size);
                return thick < .02f && !broad ? Make(p, At(-.22f, .12f, 1), At(-1, .25f, 0), 60, .012f) : Make(p, At(-.22f, .12f, 1), At(-1, .25f, 0), 24);
            }
            case Hold.Cutlery when fork && knife:
                return side < 0 ? GripTool(forkAt, forkTurn, side) : GripTool(knifeAt, knifeTurn, side);
            case Hold.Tray when tray:
            {
                // flat on the palm
                return Make(tray.position - tray.up * trayPalm + Right * trayGrip.x + Forward * trayGrip.y, At(.25f, 0, 1), Vector3.up, -6);
            }
            case Hold.Wipe:
            {
                Vector3 fingers = At(-.3f, 0, 1).normalized;
                return Make(reachPoint - fingers * (PalmLength * size) + Vector3.up * .045f, fingers - Vector3.up * .06f, Vector3.down, 2);
            }
            case Hold.Umbrella:
                return Make(shoulder + At(.09f, -.22f, .28f) * size, At(-.3f, .15f, 1), At(-1, 0, -.25f), 58, .012f);
            case Hold.Point:
                return Make(reachPoint, At(-.15f, -.55f, 1), Vector3.down, 12);
            case Hold.Chair when Seat:
                return Make(Seat.Middle + Seat.Forward * -.28f + Seat.Outward * .13f + Vector3.up * .87f, Seat.Forward * .75f - Seat.Outward * .5f - Vector3.up * .55f, Vector3.down, 36);
            case Hold.Hips:
                return Make(hips.TransformPoint(limb.root.x * 1.02f, .12f, .1f), At(-.55f, -.35f, .65f), At(-1, 0, -.3f), 26);
            default:
                return Make(shoulder + At(.045f, -.545f + Mathf.Abs(swing) * .03f, .035f - swing * .2f) * size, At(-.06f, -1, .12f - swing * .4f), At(-1, 0, 0), 18);
        }
    }

    // ------------------------------------------------------------------ hands at a table
    /// Half as thick as the palm.
    const float PalmFlesh = .03f;

    bool broad => dishRadius > .1f;
    bool AtTable => Seat && Seat.table && sit > .6f;
    float TableEdge => Seat.Edge + (Seat ? Seat.Out : Tucked) - SeatForward;

    /// To the side, the way the fingers point, and from the edge of the table: where a hand may rest, the best place first.
    static readonly Vector3[] rests =
    {
        new Vector3(.62f, -27, .05f), new Vector3(.8f, -20, .05f), new Vector3(1, -8, .05f), new Vector3(1.2f, 0, .03f), new Vector3(1.4f, 8, .03f),
        new Vector3(.8f, -20, -.02f), new Vector3(1, -5, -.02f), new Vector3(1.25f, 4, -.03f), new Vector3(1.45f, 10, -.03f),
        new Vector3(.95f, 0, -.09f), new Vector3(1.15f, 5, -.09f), new Vector3(1.35f, 12, -.1f),
    };

    /// The hand lies where there is nothing else; with no room at all it stays in the lap. When something is put there it moves away.
    void FindRest(Arm arm, Limb limb, Quaternion turn, float dt)
    {
        if ((arm.look -= dt) > 0) return;
        bool first = arm.spot == Vector3.zero || arm.time <= dt / arm.length + .001f;
        arm.look = .2f;
        if (!Seat || !Seat.table) { arm.lap = false; arm.spot = new Vector3(limb.root.x * .62f, -27 * limb.side, .05f); return; }
        var things = TableTop.On(Seat.table);
        if (!first && (arm.lap || Fits(arm.spot))) return;
        bool wasLap = arm.lap;
        Vector3 was = arm.spot;
        arm.lap = true;
        foreach (var r in rests)
        {
            var s = new Vector3(limb.root.x * r.x, r.y * limb.side, r.z);
            if (!Fits(s)) continue;
            arm.spot = s;
            arm.lap = false;
            break;
        }
        if (first || wasLap == arm.lap && was == arm.spot) return;
        arm.from = arm.local;
        arm.time = 0;
        arm.length = .4f;

        bool Fits(Vector3 s)
        {
            Quaternion q = Quaternion.Euler(0, s.y, 0) * turn;
            Vector3 wrist = position + turn * new Vector3(s.x, 0, TableEdge + s.z);
            wrist.y = position.y + Seat.TableTop + .02f;
            // on the table, not beside it
            if (Mathf.Abs(Seat.table.InverseTransformPoint(wrist + q * Vector3.forward * .16f).z) > TableTop.Half.y - .045f) return false;
            Vector3 shoulder = chest.TransformPoint(limb.root);
            Vector3 elbow = Vector3.Lerp(wrist, shoulder, .5f) + turn * new Vector3(limb.side * .1f, 0, -.05f);
            elbow.y = wrist.y + .03f;
            for (float a = .2f; a < 1.1f; a += .2f) if (TableTop.Inside(things, Vector3.Lerp(wrist, elbow, a), .05f, null) > 0) return false;
            for (float a = .03f; a < .23f; a += .045f) if (TableTop.Inside(things, wrist + q * Vector3.forward * a, a < .12f ? .062f : .048f, null) > 0) return false;
            return true;
        }
    }

    /// From the lap onto the table and back: round its edge, with the fingers turned aside, never through the top.
    void RoundTheEdge(ref HandPose hand, float from, float to, float time, float side, Quaternion turn)
    {
        float top = position.y + Seat.TableTop;
        if (from < top - .02f == to < top - .02f) return;
        float s = Mathf.Sin(time * Mathf.PI), wide = Mathf.Min(1, s * 1.5f);
        hand.position.y = Mathf.Lerp(from, to, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.28f, .72f, time)));
        Vector3 local = Quaternion.Inverse(turn) * (hand.position - position);
        local.z = Mathf.Lerp(local.z, Mathf.Min(local.z, TableEdge - .1f), wide);
        hand.position = position + turn * local;
        hand.rotation = Quaternion.AngleAxis(-side * 62 * wide, Vector3.up) * hand.rotation;
    }

    /// On its way a hand goes over whatever stands there.
    void OverThings(ref HandPose hand, Arm arm, Limb limb)
    {
        if (arm.hold == Hold.Lap || hand.position.y < position.y + Seat.TableTop - .02f) return;
        bool free = arm.hold is Hold.Talk or Hold.Wave;
        float weight = free ? 1 : arm.time < 1 ? Mathf.Clamp01(Mathf.Min(arm.time * 5, (1 - arm.time) * 4)) : 0;
        if (weight <= 0) return;
        var things = TableTop.On(Seat.table);
        Vector3 fingers = -(hand.rotation * Vector3.up);
        float rise = 0;
        for (float a = 0; a < .21f; a += .05f) rise = Mathf.Max(rise, TableTop.Rise(things, hand.position + fingers * a, .045f, biting && lifted == biting.transform ? biting.Item : null));
        hand.position += Vector3.up * (Mathf.Min(rise, .3f) * weight);
    }

    static readonly Vector3[] elbows = { new Vector3(1, -.35f, -.4f), new Vector3(1, .15f, -.35f), new Vector3(.9f, .7f, -.3f), new Vector3(.35f, 1, -.3f), new Vector3(.1f, -1, -.9f) };

    /// The elbow points wherever neither the upper arm nor the forearm goes through the table or what stands on it.
    Vector3 FreeElbow(Limb limb, Vector3 shoulder, Vector3 wrist, Vector3 usual, float longer)
    {
        var things = TableTop.On(Seat.table);
        float a = limb.upperLength * longer, b = limb.lowerLength * longer, far = Mathf.Clamp((wrist - shoulder).magnitude, Mathf.Abs(a - b) + .08f, (a + b) * .99f), top = position.y + Seat.TableTop, edge = TableEdge;
        Vector3 way = (wrist - shoulder).normalized, best = usual;
        Quaternion back = Quaternion.Euler(0, -yaw, 0);
        float cos = Mathf.Clamp((a * a + far * far - b * b) / (2 * a * far), -1, 1), least = Cost(usual);
        if (least < .004f) return usual;
        for (int i = 0; i < elbows.Length; i++)
        {
            Vector3 pole = chest.rotation * Vector3.Scale(elbows[i], new Vector3(limb.side, 1, 1));
            float cost = Cost(pole) + .004f + i * .001f;
            if (cost >= least) continue;
            least = cost;
            best = pole;
        }
        return best;

        float Cost(Vector3 pole)
        {
            Vector3 joint = shoulder + way * (cos * a) + Vector3.ProjectOnPlane(pole, way).normalized * (Mathf.Sqrt(1 - cos * cos) * a);
            float sum = 0;
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = i < 2 ? Vector3.Lerp(shoulder, joint, .6f + i * .4f) : Vector3.Lerp(joint, wrist, (i - 1) * .22f);
                sum += TableTop.Inside(things, p, .04f, biting ? biting.Item : null);
                Vector3 l = back * (p - position);
                float into = Mathf.Min(l.z - edge + .02f, Mathf.Min(top + .022f - p.y, p.y - top + .12f));      // an arm lying on the table is fine
                if (into > 0) sum += into;
            }
            return sum;
        }
    }

    /// Two bones from a joint to a target, bending toward the pole. Returns the point that was reached.
    static Vector3 Bend(Limb limb, Vector3 from, Vector3 target, Vector3 pole, float front, float dt, float longer = 1)
    {
        float a = limb.upperLength * longer, b = limb.lowerLength * longer;
        Vector3 to = target - from;
        Vector3 direction = to.sqrMagnitude > .000001f ? to.normalized : Vector3.down;
        float distance = Mathf.Max(to.magnitude, Mathf.Abs(a - b) + .08f), soft = (a + b) * .96f;
        // the last bit before fully stretched comes gently, or the joint would snap straight
        if (distance > soft) distance = soft + (a + b) * .038f * (1 - Mathf.Exp((soft - distance) / ((a + b) * .038f)));
        Vector3 wanted = Vector3.ProjectOnPlane(pole, direction).normalized;
        Vector3 bend = limb.bend == Vector3.zero ? wanted : Vector3.ProjectOnPlane(limb.bend, direction).normalized;
        float away = Vector3.SignedAngle(bend, wanted, direction);
        bend = limb.bend = Quaternion.AngleAxis(away * (1 - Mathf.Exp(-9 * dt)), direction) * bend;
        float cos = Mathf.Clamp((a * a + distance * distance - b * b) / (2 * a * distance), -1, 1);
        Vector3 joint = from + direction * (cos * a) + bend * (Mathf.Sqrt(1 - cos * cos) * a), end = from + direction * distance;
        Place(limb.upper, from, joint, bend * front);
        Place(limb.lower, joint, end, bend * front);
        return end;
    }

    static void Place(Transform bone, Vector3 from, Vector3 to, Vector3 front)
    {
        Vector3 along = (to - from).normalized;
        bone.SetPositionAndRotation(from, Quaternion.LookRotation(Vector3.ProjectOnPlane(front, along).normalized, -along));
    }
}
