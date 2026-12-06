using System.Collections.Generic;
using UnityEngine;

// Seamless procedural stick figure.
//
// Pipeline each frame:
//   1. A state pose is computed (locomotion blend, sit, lie, use, look, climb, or a
//      keyframed reaction). Locomotion is ONE continuous blend of idle / walk / sneak /
//      run driven by the measured ground speed, so there is never a pose snap.
//   2. Whenever the state changes, the previous output is snapshotted and crossfaded
//      into the new pose with smoothstep easing (Rosen's "blending is the animation
//      system's real job").
//   3. Secondary motion on top: an underdamped lean spring (follow-through / settle),
//      head lag spring, hand drag springs with elbow re-solve (overlapping action), and a
//      squash spring for landings and stomps.
//   4. The mesh is drawn as overlapping round-capped capsules in ONE colour, with the
//      facing applied to joint positions only, so turning narrows the figure (front-on
//      read) while the head stays round and the strokes keep their thickness.
//
// References:
// - Richard Williams, The Animator's Survival Kit: walking as controlled falls,
//   contact / down / passing / up, weight from the up-and-down, hips and shoulders in
//   opposition, widest arm swing on the down position, "breaking" the elbow, overlap.
// - Alan Becker, "Animating Walk Cycles" (contact / passing / down / up, arm opposition).
// - David Rosen, GDC 2014 "An Indie Approach to Procedural Animation": few key poses,
//   gait phase from distance travelled (no foot sliding), spring secondary motion.
// - Ryan Juckett, damped springs (critically damped for pose follow, underdamped
//   for bouncy settle).
// - Little Polygon "Procedural Locomotion": planted feet, step targets ahead of the body.
public class StickMan : MonoBehaviour
{
    public const float HeadR = .22f, Thick = .049f, Body = .58f, BodyTh = Thick;
    public const float NeckLen = .09f, NeckGap = .03f;
    public const float UArm = .44f, FArm = .42f, ULeg = .56f, Shin = .56f;
    public static float HipY => ULeg + Shin - .08f;
    public static float HeadLift => NeckLen + NeckGap + HeadR;
    public static float Height => HipY + Body + HeadLift + HeadR;

    public float seatY = .62f;
    public float facing = 1;            // -1..1, set by World; passes through 0 when turning
    public float scaleMul = 1;
    public float AirLift { get; private set; }
    public float Extent { get; private set; } = .5f;

    Mesh mesh; MeshRenderer mr;
    readonly List<Vector3> verts = new List<Vector3>(512);
    readonly List<int> tris = new List<int>(1024);
    readonly List<Color32> cols = new List<Color32>(512);

    // working joints (local, facing +X)
    Vector2 hip, neck, head, sh, elF, hdF, elB, hdB, knF, ftF, knB, ftB;
    const int NJ = 12;
    readonly Vector2[] outP = new Vector2[NJ], fromP = new Vector2[NJ], tgtP = new Vector2[NJ];
    readonly Vector2[] kA = new Vector2[NJ], kB = new Vector2[NJ];
    int stateKey = -999; float blendT = 1, blendDur = .3f; bool hasOut;

    // locomotion + secondary
    float spd, spdV, prevSpd, acc, phase, moveW, runW, sneakW, breath;
    float lean, leanV, headAng, headV;
    float legOff = .055f, armOff = .06f, legOffT = .055f, armOffT = .06f;
    Vector2 hFs, hFv, hBs, hBv; bool springsInit;
    float squash = 1, squashV, wantSquash = 1;
    float lastU; bool landed;

    static Material _mat;
    public static Material Mat
    {
        get
        {
            if (_mat == null)
            {
                _mat = new Material(Shader.Find("Sprites/Default"));
                var t = new Texture2D(1, 1, TextureFormat.RGBA32, false);
                t.SetPixel(0, 0, Color.white); t.Apply(); t.filterMode = FilterMode.Point;
                _mat.mainTexture = t;
            }
            return _mat;
        }
    }

    public void Init(int sorting, float scale)
    {
        scaleMul = scale;
        mesh = new Mesh { name = "stick" }; mesh.MarkDynamic();
        var mf = gameObject.AddComponent<MeshFilter>(); mf.sharedMesh = mesh;
        mr = gameObject.AddComponent<MeshRenderer>();
        mr.sharedMaterial = Mat; mr.sortingOrder = sorting;
        Stance(); Pack(outP); hasOut = true;
        Rebuild();
    }
    public void SetOrder(int o) { if (mr != null) mr.sortingOrder = o; }

    // speed: measured ground speed in LOCAL units/s (world speed / scale).
    public void Tick(float dt, float speed, bool sneak, bool chase, bool onStairs, Pose pose, bool rage, Fx fx, float rageT, int faceDir)
    {
        if (dt <= 0) return;
        breath += dt;
        Spring(ref spd, ref spdV, speed, 16f, 1f, dt); if (spd < 0) spd = 0;
        float a = (spd - prevSpd) / dt; prevSpd = spd; acc = Mathf.Lerp(acc, a, 1 - Mathf.Exp(-dt * 8));
        runW = Exp(runW, chase ? 1 : 0, 5, dt);
        sneakW = Exp(sneakW, sneak ? 1 : 0, 5, dt);
        moveW = Exp(moveW, Mathf.Clamp01(spd / .6f), 9, dt);

        int key = rage ? 100 + (int)fx : pose == Pose.Stand ? (onStairs && speed > .05f ? 6 : 0) : (int)pose;
        if (key != stateKey)
        {
            if (hasOut) System.Array.Copy(outP, fromP, NJ);
            blendDur = key >= 100 ? .07f : stateKey >= 100 ? .5f : .32f;
            blendT = 0; stateKey = key; landed = false; lastU = 0;
        }
        wantSquash = 1; legOffT = .055f; armOffT = .06f;

        switch (key)
        {
            case 0: Loco(dt); break;
            case 6: Climb(dt); break;
            case (int)Pose.Sit: Sit(false); break;
            case (int)Pose.Bath: Sit(true); break;
            case (int)Pose.Lie: Lie(); break;
            case (int)Pose.Use: Reach(dt); break;
            case (int)Pose.Look: Look(dt); break;
            default: React(fx, rageT, dt); break;
        }
        if (key != 0) Spring(ref lean, ref leanV, 0, 9f, .6f, dt);
        legOff = Exp(legOff, legOffT, 18, dt); armOff = Exp(armOff, armOffT, 18, dt);

        Pack(tgtP);
        blendT += dt;
        float k = Mathf.Clamp01(blendT / blendDur); k = k * k * (3 - 2 * k);
        for (int i = 0; i < NJ; i++) outP[i] = k >= 1 ? tgtP[i] : Vector2.Lerp(fromP[i], tgtP[i], k);
        hasOut = true;
        Unpack(outP);
        Secondary(dt);
        Spring(ref squash, ref squashV, wantSquash, 20f, .32f, dt);
        Rebuild();
    }

    // ------------------------------------------------------------------ secondary motion
    void Secondary(float dt)
    {
        // Head lags the torso (drag) and overshoots a touch.
        Vector2 hn = head - neck; float len = hn.magnitude;
        float tgt = Mathf.Atan2(hn.x, hn.y) * Mathf.Rad2Deg;
        if (!springsInit) headAng = tgt;
        Spring(ref headAng, ref headV, tgt, 15f, .5f, dt);
        float hr = headAng * Mathf.Deg2Rad;
        head = neck + new Vector2(Mathf.Sin(hr), Mathf.Cos(hr)) * len;

        // Hands drag behind the arm, elbows re-solved so limb lengths stay exact.
        Vector2 rF = hdF - hip, rB = hdB - hip;
        if (!springsInit) { hFs = rF; hBs = rB; springsInit = true; }
        Spring2(ref hFs, ref hFv, rF, 19f, .72f, dt);
        Spring2(ref hBs, ref hBv, rB, 19f, .72f, dt);
        SolveArm(ArmRoot(1), ref elF, ref hdF, hip + hFs);
        SolveArm(ArmRoot(-1), ref elB, ref hdB, hip + hBs);

        float lo = Mathf.Min(Mathf.Min(ftF.y, ftB.y), Mathf.Min(hip.y - .25f, head.y - HeadR));
        AirLift = Mathf.Clamp01(lo / 1.2f);
        float minX = Mathf.Min(Mathf.Min(ftF.x, ftB.x), Mathf.Min(head.x, hip.x)), maxX = Mathf.Max(Mathf.Max(ftF.x, ftB.x), Mathf.Max(head.x, hip.x));
        Extent = Mathf.Max(.35f, maxX - minX);
    }
    static void SolveArm(Vector2 root, ref Vector2 el, ref Vector2 hd, Vector2 target)
    {
        Vector2 d = hd - root, e = el - root;
        float side = d.x * e.y - d.y * e.x >= 0 ? 1 : -1;
        el = IK(root, target, UArm, FArm, side);
        Vector2 f = target - el; if (f.sqrMagnitude < 1e-6f) f = Vector2.down;
        hd = el + f.normalized * FArm;
    }

    // ------------------------------------------------------------------ locomotion blend
    void Loco(float dt)
    {
        const float TAU = Mathf.PI * 2f;
        float sn = sneakW, rn = runW * (1 - sn);
        float stride = Mathf.Lerp(Mathf.Lerp(.46f, .46f, rn), .30f, sn);
        float duty = Mathf.Lerp(Mathf.Lerp(.62f, .40f, rn), .60f, sn);
        float lift = Mathf.Lerp(Mathf.Lerp(.20f, .42f, rn), .13f, sn);
        float bobA = Mathf.Lerp(Mathf.Lerp(.045f, .10f, rn), .022f, sn);
        // Phase advances with distance travelled: planted foot speed == ground speed.
        phase = Mathf.Repeat(phase + spd * duty / (2f * stride) * dt, 1f);
        float m = moveW * moveW * (3 - 2 * moveW);

        float br = Mathf.Sin(breath * 1.9f);       // breathing
        float sway = Mathf.Sin(breath * .55f);     // slow idle weight shift
        float c = Mathf.Lerp(.2f, .45f, rn);
        float bob = -Mathf.Cos(TAU * (2f * phase - c)) * bobA;   // low just after contact, high on passing
        float crouch = sn * .07f + rn * .05f;
        float tip = sn * .045f * m;
        float hipY = HipY - crouch + (bob - bobA * .3f) * m + br * .010f * (1 - m) + .035f * (1 - m) * (1 - sn);   // idle: near-straight legs

        float leanT = (Mathf.Lerp(3f, 17f, rn) + sn * 13f) * Mathf.Clamp01(spd / 1.2f) + Mathf.Clamp(acc * 1.5f, -9f, 12f) + sn * 4f * (1 - m);
        Spring(ref lean, ref leanV, leanT, 8.5f, .42f, dt);
        hip = new Vector2(lean * .006f + sway * .018f * (1 - m), hipY + tip);
        neck = hip + Rot(V(0, Body), -lean * .6f);
        head = neck + Rot(V(0, HeadLift), -lean * .2f + br * 1.2f * (1 - m) - sn * 6f);
        sh = neck + V(0, -.035f + br * .006f * (1 - m));

        // Hips and shoulders in opposition (counter-rotation seen from the side).
        float cr = Mathf.Cos(TAU * phase) * m;
        legOffT = .055f * (1 - m) + .035f * cr;
        armOffT = .055f - .035f * cr;

        Foot(phase, stride, lift, duty, out var gF);
        Foot(phase + .5f, stride, lift, duty, out var gB);
        gF.y += tip; gB.y += tip;
        Vector2 iF = new Vector2(.17f + sway * .025f, 0), iB = new Vector2(-.15f + sway * .025f, 0);
        if (sn > 0) { iF.x += sn * .05f; iB.x -= sn * .04f; }
        ftF = Vector2.Lerp(iF, gF, m); ftB = Vector2.Lerp(iB, gB, m);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1);
        knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);

        // Arms oppose the legs; widest swing on the down position (slightly after contact).
        float sw = Mathf.Cos(TAU * (phase - .07f));
        float armA = Mathf.Lerp(Mathf.Lerp(30f, 60f, rn), 12f, sn);
        float baseFlex = Mathf.Lerp(Mathf.Lerp(16f, 88f, rn), 75f, sn);
        float aF = -sw * armA, aB = sw * armA;
        float flexF = baseFlex + Mathf.Max(0, aF) * .65f, flexB = baseFlex + Mathf.Max(0, aB) * .65f;
        float idleFlex = 10f + sn * 70f;
        float uF = Mathf.Lerp(7f + br * 1.5f + sn * 30f, aF + sn * 34f, m);
        float uB = Mathf.Lerp(-6f + br * 1.5f + sn * 22f, aB + sn * 26f, m);
        float fF = Mathf.Lerp(idleFlex, flexF, m), fB = Mathf.Lerp(idleFlex, flexB, m);
        elF = FKd(ArmRoot(1), uF, UArm); hdF = FKd(elF, uF + fF, FArm);
        elB = FKd(ArmRoot(-1), uB, UArm); hdB = FKd(elB, uB + fB, FArm);
    }

    void Climb(float dt)
    {
        phase = Mathf.Repeat(phase + Mathf.Max(spd, .8f) * .9f * dt, 1f);
        float sw = Mathf.Sin(phase * Mathf.PI * 2f);
        Spine(new Vector2(.03f, HipY - .03f + Mathf.Abs(sw) * .05f), -9, -4);
        ftF = new Vector2(.16f, Mathf.Max(0, sw) * .34f);
        ftB = new Vector2(-.12f, Mathf.Max(0, -sw) * .34f);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1);
        knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);
        float aF = -sw * 28f, aB = sw * 28f;
        elF = FKd(ArmRoot(1), aF, UArm); hdF = FKd(elF, aF + 30f, FArm);
        elB = FKd(ArmRoot(-1), aB, UArm); hdB = FKd(elB, aB + 30f, FArm);
    }

    void Sit(bool bath)
    {
        float br = Mathf.Sin(breath * 1.7f);
        float seat = bath ? Mathf.Min(seatY, .62f) : seatY;
        Spine(new Vector2(bath ? .10f : .14f, seat), 7 + br * 1.2f, 3 + br * 2f);
        sh.y += br * .006f;
        knF = new Vector2(hip.x + ULeg * .95f, hip.y + .01f);
        ftF = new Vector2(knF.x + .03f, 0);
        knB = new Vector2(hip.x + ULeg * .78f, hip.y - .02f);
        ftB = new Vector2(knB.x - .04f, 0);
        if (bath)
        {
            elF = FKd(ArmRoot(1), 72, UArm); hdF = FKd(elF, 90, FArm);
            elB = FKd(ArmRoot(-1), 66, UArm); hdB = FKd(elB, 84, FArm);
        }
        else
        {
            hdF = new Vector2(hip.x + .30f, hip.y + .05f);
            elF = IK(ArmRoot(1), hdF, UArm, FArm, -1);
            hdB = new Vector2(hip.x + .18f, hip.y + .04f);
            elB = IK(ArmRoot(-1), hdB, UArm, FArm, -1);
        }
    }

    void Lie()
    {
        float br = Mathf.Sin(breath * 1.4f);
        hip = new Vector2(-.05f, .25f);
        neck = hip + V(-Body, .03f + br * .02f);
        head = neck + V(-HeadLift, .04f + br * .01f);
        sh = neck + V(.03f, 0);
        knF = new Vector2(.36f, .52f); ftF = new Vector2(.70f, .06f);      // one knee up, relaxed
        knB = new Vector2(.48f, .15f); ftB = new Vector2(1.02f, .07f);
        // one hand resting on the belly (rises with the breath), the other on the floor beside the body
        elF = sh + V(.40f, .06f + br * .012f); hdF = elF + V(.30f, .05f + br * .01f);
        elB = sh + V(.42f, -.08f); hdB = elB + V(.40f, -.05f);
    }

    void Reach(float dt)
    {
        float w = Mathf.Sin(breath * 8.5f), w2 = Mathf.Cos(breath * 8.5f);
        Spine(new Vector2(.05f, HipY - .06f), -14, -10);
        ftF = new Vector2(.24f, 0); ftB = new Vector2(-.17f, 0);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1);
        knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);
        hdF = sh + V(.56f + w * .04f, -.42f + w2 * .03f);
        elF = IK(ArmRoot(1), hdF, UArm, FArm, -1);
        hdB = sh + V(.42f - w2 * .03f, -.52f);
        elB = IK(ArmRoot(-1), hdB, UArm, FArm, -1);
    }

    void Look(float dt)
    {
        Loco(dt);
        float scan = Mathf.Sin(breath * 1.3f) * 14f;
        head = neck + Rot(V(0, HeadLift), scan);
        hdF = head + V(.20f, .02f);                 // hand shading the eyes
        elF = IK(ArmRoot(1), hdF, UArm, FArm, -1);
    }

    // ------------------------------------------------------------------ reactions
    void React(Fx fx, float t, float dt)
    {
        switch (fx)
        {
            case Fx.Slip: case Fx.Fall: SlipReact(t); break;
            case Fx.Burn: HotHop(t); break;
            case Fx.Zap: ZapReact(t); break;
            case Fx.Itch: ItchReact(t); break;
            case Fx.Scare: case Fx.Boom: LeapReact(t); break;
            case Fx.Soak: case Fx.Freeze: Shiver(t, fx == Fx.Soak); break;
            case Fx.Gas: GasReact(t); break;
            case Fx.Sneeze: SneezeReact(t); break;
            case Fx.Sticky: StickyReact(t); break;
            default: Stomp(t); break;
        }
    }

    void SlipReact(float t)
    {
        // A: foot shoots forward, arms fly up (anticipation of the fall)
        hip = new Vector2(-.06f, HipY - .10f);
        neck = hip + Rot(V(0, Body), 20); head = neck + Rot(V(0, HeadLift), 26); sh = neck + V(0, -.03f);
        ftF = new Vector2(.78f, .10f); ftB = new Vector2(-.08f, 0);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1); knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);
        hdF = sh + V(.30f, .62f); elF = IK(ArmRoot(1), hdF, UArm, FArm, -1);
        hdB = sh + V(-.45f, .50f); elB = IK(ArmRoot(-1), hdB, UArm, FArm, -1);
        Pack(kA);
        // B: airborne apex, body tipping back, legs up
        hip = new Vector2(-.08f, 1.02f);
        neck = hip + Rot(V(0, Body), 72); head = neck + Rot(V(0, HeadLift), 84); sh = neck;
        ftF = hip + V(.58f, .74f); ftB = hip + V(.22f, .98f);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, -1); knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, -1);
        hdF = sh + V(.15f, .72f); elF = IK(ArmRoot(1), hdF, UArm, FArm, 1);
        hdB = sh + V(-.70f, .20f); elB = IK(ArmRoot(-1), hdB, UArm, FArm, 1);
        Pack(kB);
        if (t < .12f) { Unpack(kA); return; }
        if (t < .32f) { Mix(kA, kB, Ease((t - .12f) / .20f, 0)); return; }
        // C: on the floor, on the back, legs kicking in the air
        float kick = t > .52f ? Mathf.Sin(t * 15f) * .07f * Mathf.Clamp01(1.6f - t) : 0;
        hip = new Vector2(0, .24f);
        neck = hip + V(-Body, .04f); head = neck + V(-HeadLift, .03f); sh = neck + V(.03f, 0);
        ftF = hip + V(.52f + kick, .64f - kick); ftB = hip + V(.28f - kick, .82f + kick);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, -1); knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, -1);
        hdF = sh + V(.05f, .52f + kick); elF = IK(ArmRoot(1), hdF, UArm, FArm, 1);
        hdB = sh + V(-.52f, .05f); elB = IK(ArmRoot(-1), hdB, UArm, FArm, 1);
        if (t < .52f) { Pack(kA); Mix(kB, kA, Ease((t - .32f) / .20f, 1)); return; }
        if (!landed) { landed = true; squashV -= 4.5f; }
        if (t > 1.85f)
        {
            // D: sits up rubbing his head before getting back to his feet
            Pack(kA);
            hip = new Vector2(0, .26f);
            neck = hip + Rot(V(0, Body), 14); head = neck + Rot(V(0, HeadLift), 10); sh = neck + V(0, -.03f);
            ftF = new Vector2(.72f, 0); ftB = new Vector2(.52f, .02f);
            knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1); knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);
            hdF = head + V(.05f, .22f + Mathf.Sin(t * 14f) * .03f); elF = IK(ArmRoot(1), hdF, UArm, FArm, 1);
            hdB = hip + V(-.30f, .02f); elB = IK(ArmRoot(-1), hdB, UArm, FArm, 1);
            Pack(kB); Mix(kA, kB, Ease((t - 1.85f) / .4f, 2));
        }
    }

    void HotHop(float t)
    {
        float hop = t < .1f ? 0 : Mathf.Abs(Mathf.Sin((t - .1f) * 9f)) * .30f;
        Spine(new Vector2(0, HipY - .06f + hop), -10, -16);
        ftF = new Vector2(.14f, hop * .7f); ftB = new Vector2(-.12f, hop * .55f);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1); knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);
        float fan = Mathf.Sin(t * 32f) * .07f;
        hdF = head + V(.28f, -.08f + fan); elF = IK(ArmRoot(1), hdF, UArm, FArm, -1);
        hdB = head + V(.16f, -.20f - fan); elB = IK(ArmRoot(-1), hdB, UArm, FArm, -1);
        wantSquash = .88f + .12f * Mathf.Clamp01(hop / .1f);
    }

    void ZapReact(float t)
    {
        float j = ((int)(t * 30f) % 2 == 0 ? .05f : -.05f) * Mathf.Clamp01(1.3f - t);
        float slump = Mathf.Clamp01((t - 1.2f) / .4f);
        Spine(new Vector2(j, HipY + .06f - slump * .14f), j * 40f + slump * 12f, -j * 60f + slump * 18f);
        ftF = new Vector2(.36f - slump * .16f, 0); ftB = new Vector2(-.34f + slump * .14f, 0);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1); knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);
        float up = Mathf.Lerp(125f, 10f, slump);
        elF = FKd(ArmRoot(1), up, UArm); hdF = FKd(elF, up + 10f, FArm);
        elB = FKd(ArmRoot(-1), -up, UArm); hdB = FKd(elB, -up - 10f, FArm);
    }

    void ItchReact(float t)
    {
        float w = Mathf.Sin(t * 13f);
        Spine(new Vector2(w * .04f, HipY - .05f - Mathf.Abs(w) * .03f), w * 6f, -w * 8f);
        ftF = new Vector2(.18f, Mathf.Max(0, w) * .06f); ftB = new Vector2(-.16f, Mathf.Max(0, -w) * .06f);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1); knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);
        float s = Mathf.Sin(t * 26f) * .06f;
        hdB = sh + V(-.12f, -.24f + s); elB = IK(ArmRoot(-1), hdB, UArm, FArm, 1);
        hdF = head + V(.06f + s, .20f); elF = IK(ArmRoot(1), hdF, UArm, FArm, -1);
    }

    void LeapReact(float t)
    {
        float y; float spread;
        if (t < .1f) { y = -.16f * Ease(t / .1f, 0); spread = 0; wantSquash = .86f; }
        else if (t < .34f) { float u = (t - .1f) / .24f; y = Mathf.Lerp(-.16f, .55f, Ease(u, 1)); spread = u; }
        else if (t < .58f) { float u = (t - .34f) / .24f; y = Mathf.Lerp(.55f, -.12f, u * u); spread = 1 - u; }
        else { y = -.12f; spread = 0; if (!landed) { landed = true; squashV -= 4f; } }
        bool cower = t >= .58f;
        float tr = cower ? Mathf.Sin(t * 50f) * .015f : 0;
        Spine(new Vector2(tr, HipY + y), cower ? 16 : -6, cower ? 22 : -10);
        float fy = Mathf.Max(0, y) * .7f;
        ftF = new Vector2(.18f + spread * .2f, fy); ftB = new Vector2(-.18f - spread * .2f, fy * .8f);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1); knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);
        if (!cower)
        {
            float up = Mathf.Lerp(30f, 160f, Mathf.Clamp01(spread * 1.4f + (t > .1f ? .3f : 0)));
            elF = FKd(ArmRoot(1), up, UArm); hdF = FKd(elF, up + 12f, FArm);
            elB = FKd(ArmRoot(-1), -up * .85f, UArm); hdB = FKd(elB, -up * .85f - 12f, FArm);
        }
        else
        {
            hdF = head + V(.24f, -.02f + tr); elF = IK(ArmRoot(1), hdF, UArm, FArm, -1);
            hdB = head + V(.14f, -.16f); elB = IK(ArmRoot(-1), hdB, UArm, FArm, -1);
        }
    }

    void Shiver(float t, bool soak)
    {
        float j = Mathf.Sin(t * 48f) * .016f;
        Spine(new Vector2(j, HipY - .07f), 16 + j * 60f, 14);
        ftF = new Vector2(.08f, 0); ftB = new Vector2(-.07f, 0);
        knF = IK(hip + V(legOff * .5f, 0), ftF, ULeg, Shin, 1); knB = IK(hip - V(legOff * .5f, 0), ftB, ULeg, Shin, 1);
        legOffT = .02f;
        if (soak)
        {
            float shake = Mathf.Sin(t * 22f) * 8f;
            elF = FKd(ArmRoot(1), 38 + shake, UArm); hdF = FKd(elF, 20 + shake, FArm);
            elB = FKd(ArmRoot(-1), -34 - shake, UArm); hdB = FKd(elB, -20 - shake, FArm);
        }
        else
        {
            hdF = sh + V(-.06f, -.20f); elF = IK(ArmRoot(1), hdF, UArm, FArm, -1);
            hdB = sh + V(.16f, -.16f); elB = IK(ArmRoot(-1), hdB, UArm, FArm, -1);
        }
    }

    void GasReact(float t)
    {
        float hop = t < .15f ? 0 : Mathf.Abs(Mathf.Sin((t - .15f) * 6f)) * .12f;
        Spine(new Vector2(-.06f, HipY - .04f + hop), 14, 26);
        ftF = new Vector2(.12f, hop * .6f); ftB = new Vector2(-.24f, 0);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1); knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);
        float fan = Mathf.Sin(t * 20f) * .10f;
        hdF = head + V(.34f + fan, -.04f); elF = IK(ArmRoot(1), hdF, UArm, FArm, -1);
        hdB = head + V(-.02f, -.30f); elB = IK(ArmRoot(-1), hdB, UArm, FArm, -1);
    }

    void SneezeReact(float t)
    {
        float u = Mathf.Repeat(t, .8f) / .8f;
        float bend = u < .55f ? Mathf.Lerp(0, -14f, Ease(u / .55f, 2)) : u < .64f ? Mathf.Lerp(-14f, 34f, (u - .55f) / .09f) : Mathf.Lerp(34f, 0, Ease((u - .64f) / .36f, 2));
        if (u > .55f && lastU <= .55f) squashV -= 2.5f;
        lastU = u;
        Spine(new Vector2(bend * .004f, HipY - .03f), -bend, -bend * 1.2f);
        ftF = new Vector2(.18f, 0); ftB = new Vector2(-.16f, 0);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1); knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);
        hdF = head + V(.20f, -.10f); elF = IK(ArmRoot(1), hdF, UArm, FArm, -1);
        hdB = head + V(.10f, -.22f); elB = IK(ArmRoot(-1), hdB, UArm, FArm, -1);
    }

    void StickyReact(float t)
    {
        float y = Mathf.Sin(t * 5.5f);
        Spine(new Vector2(y * .16f, HipY - .05f - Mathf.Abs(y) * .05f), -y * 20f, -y * 14f);
        ftF = new Vector2(.20f, 0); ftB = new Vector2(-.20f, 0);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1); knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);
        float a = 60f + y * 50f;
        elF = FKd(ArmRoot(1), a, UArm); hdF = FKd(elF, a + 25f, FArm);
        elB = FKd(ArmRoot(-1), a - 30f, UArm); hdB = FKd(elB, a - 10f, FArm);
        wantSquash = 1f + y * .05f;
    }

    void Stomp(float t)
    {
        const float P = .40f;
        float u = Mathf.Repeat(t, P) / P; int side = ((int)(t / P)) % 2;
        float lift = u < .55f ? Mathf.Sin(u / .55f * Mathf.PI * .5f) * .30f : u < .7f ? (1 - (u - .55f) / .15f) * .30f : 0;
        if (u >= .7f && lastU < .7f) squashV -= 3.2f;
        lastU = u;
        float dip = u >= .7f ? Mathf.Sin((u - .7f) / .3f * Mathf.PI) * .06f : 0;
        float shake = Mathf.Sin(t * 18f) * 4f;
        Spine(new Vector2(.04f, HipY - .05f - dip), -13, -14 + shake);
        Vector2 a = new Vector2(.20f, side == 0 ? lift : 0), b = new Vector2(-.16f, side == 1 ? lift : 0);
        ftF = a; ftB = b;
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1); knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);
        // Fists clenched down by the sides, elbows bent, pumping with each stomp.
        float pump = lift * 40f;
        elF = FKd(ArmRoot(1), -18f + pump, UArm); hdF = FKd(elF, 80f + pump, FArm);
        elB = FKd(ArmRoot(-1), -26f - pump * .5f, UArm); hdB = FKd(elB, 70f, FArm);
    }

    void Stance()
    {
        Spine(new Vector2(0, HipY), 0, 0);
        ftF = new Vector2(.17f, 0); ftB = new Vector2(-.15f, 0);
        knF = IK(hip + V(legOff, 0), ftF, ULeg, Shin, 1);
        knB = IK(hip - V(legOff, 0), ftB, ULeg, Shin, 1);
        elF = FKd(ArmRoot(1), 7, UArm); hdF = FKd(elF, 17, FArm);
        elB = FKd(ArmRoot(-1), -6, UArm); hdB = FKd(elB, 4, FArm);
    }

    void Spine(Vector2 hipPos, float bodyTilt, float headTilt)
    {
        hip = hipPos;
        neck = hip + Rot(V(0, Body), bodyTilt);
        head = neck + Rot(V(0, HeadLift), headTilt);
        sh = neck + V(0, -.03f);
    }

    static void Foot(float ph, float stride, float lift, float duty, out Vector2 ft)
    {
        ph = Mathf.Repeat(ph, 1f);
        if (ph < duty) { float u = ph / duty; ft = new Vector2(Mathf.Lerp(stride, -stride, u), 0); return; }
        float s = (ph - duty) / (1f - duty);
        float e = s * s * (3 - 2 * s);                          // foot accelerates off, eases into contact
        ft = new Vector2(Mathf.Lerp(-stride, stride, e), lift * Mathf.Sin(Mathf.PI * Mathf.Pow(s, .8f)));
    }

    // ------------------------------------------------------------------ math
    static void Spring(ref float x, ref float v, float target, float w, float z, float dt)
    {
        int n = Mathf.Max(1, Mathf.CeilToInt(dt * 120f)); float h = dt / n;
        for (int i = 0; i < n; i++) { v += (-2f * z * w * v - w * w * (x - target)) * h; x += v * h; }
    }
    static void Spring2(ref Vector2 x, ref Vector2 v, Vector2 target, float w, float z, float dt)
    {
        Spring(ref x.x, ref v.x, target.x, w, z, dt); Spring(ref x.y, ref v.y, target.y, w, z, dt);
    }
    static float Exp(float x, float t, float k, float dt) => Mathf.Lerp(x, t, 1 - Mathf.Exp(-dt * k));
    // mode 0 ease-out, 1 ease-in (gravity), 2 smoothstep
    static float Ease(float u, int mode)
    {
        u = Mathf.Clamp01(u);
        return mode == 0 ? 1 - (1 - u) * (1 - u) : mode == 1 ? u * u : u * u * (3 - 2 * u);
    }
    static Vector2 IK(Vector2 root, Vector2 target, float l1, float l2, float sign)
    {
        Vector2 d = target - root; float dist = d.magnitude;
        float min = Mathf.Abs(l1 - l2) + .02f, max = l1 + l2 - .01f;
        if (dist < 1e-5f) d = Vector2.right;
        dist = Mathf.Clamp(dist, min, max); d = d.normalized * dist;
        float bas = Mathf.Atan2(d.y, d.x);
        float ca = Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f);
        float ang = bas + sign * Mathf.Acos(ca);
        return root + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * l1;
    }
    // 0 deg = straight down, positive swings forward (+X).
    static Vector2 FKd(Vector2 root, float downDeg, float len)
    {
        float a = (-90f + downDeg) * Mathf.Deg2Rad;
        return root + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * len;
    }
    static Vector2 V(float x, float y) => new Vector2(x, y);
    static Vector2 Rot(Vector2 v, float deg)
    {
        float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }
    Vector2 ArmRoot(int side) => sh + V(side * armOff, 0);

    void Pack(Vector2[] a) { a[0] = hip; a[1] = neck; a[2] = head; a[3] = sh; a[4] = elF; a[5] = hdF; a[6] = elB; a[7] = hdB; a[8] = knF; a[9] = ftF; a[10] = knB; a[11] = ftB; }
    void Unpack(Vector2[] a) { hip = a[0]; neck = a[1]; head = a[2]; sh = a[3]; elF = a[4]; hdF = a[5]; elB = a[6]; hdB = a[7]; knF = a[8]; ftF = a[9]; knB = a[10]; ftB = a[11]; }
    void Mix(Vector2[] a, Vector2[] b, float k) { for (int i = 0; i < NJ; i++) tgtP[i] = Vector2.Lerp(a[i], b[i], k); Unpack(tgtP); }

    // ------------------------------------------------------------------ mesh
    void Rebuild()
    {
        verts.Clear(); tris.Clear(); cols.Clear();
        float th = Thick;
        Vector2 lf = hip + V(legOff, 0), lb = hip - V(legOff, 0);
        Capsule(ArmRoot(-1), elB, th); Capsule(elB, hdB, th);
        Capsule(lb, knB, th); Capsule(knB, ftB, th);
        Capsule(lf, knF, th); Capsule(knF, ftF, th);
        Capsule(hip, neck, BodyTh);
        Vector2 nd = head - neck;
        Vector2 neckEnd = nd.sqrMagnitude > 1e-6f ? neck + nd.normalized * NeckLen : neck + V(0, NeckLen);
        Capsule(neck, neckEnd, th);
        Circle(X(head), HeadR, 22);
        Capsule(ArmRoot(1), elF, th); Capsule(elF, hdF, th);

        if (mesh == null) return;
        mesh.Clear();
        mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.SetColors(cols);
        mesh.RecalculateBounds();
    }
    // Facing + squash applied to joint positions, never to stroke width or head radius.
    Vector2 X(Vector2 p)
    {
        float sy = squash, sx = 1f + (1f - squash) * .6f;
        float y = hip.y + (p.y - hip.y) * sy;
        float x = (hip.x + (p.x - hip.x) * sx) * facing;
        return new Vector2(x, y);
    }
    void Capsule(Vector2 a0, Vector2 b0, float r)
    {
        Vector2 a = X(a0), b = X(b0);
        Vector2 d = b - a; float len = d.magnitude;
        if (len < 1e-4f) { Circle(a, r, 10); return; }
        Vector2 n = new Vector2(-d.y, d.x) / len * r;
        Quad(a + n, a - n, b - n, b + n);
        Circle(a, r, 10); Circle(b, r, 10);
    }
    void Circle(Vector2 c, float r, int n)
    {
        int i0 = verts.Count; Push(c);
        for (int i = 0; i <= n; i++) { float a = i * Mathf.PI * 2f / n; Push(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r); }
        for (int i = 0; i < n; i++) { tris.Add(i0); tris.Add(i0 + 1 + i); tris.Add(i0 + 2 + i); }
    }
    void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        int i = verts.Count; Push(a); Push(b); Push(c); Push(d);
        tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
    }
    void Push(Vector2 p) { verts.Add(new Vector3(p.x, p.y, 0)); cols.Add(new Color32(0xf4, 0xf4, 0xf4, 0xff)); }
}
