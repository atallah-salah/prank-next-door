using System.Collections.Generic;
using UnityEngine;

// Seamless stick figure: joints are computed first (2-bone IK + gait), then drawn
// as one solid-coloured mesh of overlapping capsules with round caps so the
// silhouette has no seams, outlines or "bone" gaps.
//
// Proportions match the approved concepts: the torso is a single stroke the same
// thickness as the limbs; limb thickness is ~1/4–1/5 of the head diameter; the
// head is a clean separate circle on a short neck. Neighbour is bigger by scale,
// not by thickness.
//
// Motion references:
// - Alan Becker, "Animating Walk Cycles": contact / passing / down / up poses,
//   opposite arm swing, hip bob.
// - ShengyuStudio two-bone IK (law of cosines), gait from one phase, duty factor,
//   walk vs run, hip slightly lower than full leg length so knees never lock.
// - Classical animation (SIGGRAPH "Learning to Walk", Keyframe walk-cycle guide):
//   planted-foot contact, eased state changes, squash on land / anticipation on hits.
public class StickMan : MonoBehaviour
{
    // Unscaled local units. Thickness is a RADIUS; full stroke width = 2*Thick.
    // Head diameter = 2*HeadR. 2*Thick ≈ Head diameter / 4.5.
    public const float HeadR = .22f, Thick = .049f, Body = .58f, BodyTh = Thick;
    public const float NeckLen = .09f, NeckGap = .03f;
    public const float UArm = .44f, FArm = .42f, ULeg = .56f, Shin = .56f;
    public static float HipY => ULeg + Shin - .08f;
    public static float HeadLift => NeckLen + NeckGap + HeadR;          // neck joint -> head centre
    public static float Height => HipY + Body + HeadLift + HeadR;       // feet to crown

    public float seatY = .62f;

    Mesh mesh;
    MeshRenderer mr;
    readonly List<Vector3> verts = new List<Vector3>(256);
    readonly List<int> tris = new List<int>(512);
    readonly List<Color32> cols = new List<Color32>(256);

    public int face = 1;
    public float phase, breath;
    public float scaleMul = 1;

    // Current posed joints in local space (y up, x to the right before face flip).
    Vector2 hip, neck, head, sh, elF, hdF, elB, hdB, knF, ftF, knB, ftB;
    float lean, squashY = 1, squashX = 1;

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
        mr.sharedMaterial = Mat;
        mr.sortingOrder = sorting;
        Stance();
        Rebuild();
    }

    public void SetOrder(int o) { if (mr != null) mr.sortingOrder = o; }

    public void Tick(float dt, bool moving, bool sneak, bool chase, bool onStairs, Pose pose, bool rage, Fx fx, float rageT, int faceDir)
    {
        face = faceDir == 0 ? face : faceDir;
        breath += dt;
        if (rage) { React(fx, rageT, dt); Rebuild(); return; }

        switch (pose)
        {
            case Pose.Sit: Sit(dt, false); break;
            case Pose.Bath: Sit(dt, true); break;
            case Pose.Lie: Lie(dt); break;
            case Pose.Use: Reach(dt, moving); break;
            case Pose.Look: Look(dt); break;
            default:
                if (onStairs && moving) Climb(dt);
                else if (moving && sneak) Walk(dt, 0f, true);
                else if (moving && chase) Walk(dt, 1f, false);
                else if (moving) Walk(dt, 0f, false);
                else Idle(dt);
                break;
        }
        Rebuild();
    }

    // Spine: thin torso, short neck, head centre past a small gap so the circle
    // reads as a separate shape rather than melting into the body.
    void Spine(Vector2 hipPos, float bodyTilt, float headTilt)
    {
        hip = hipPos;
        neck = hip + Rot(V(0, Body), bodyTilt);
        head = neck + Rot(V(0, HeadLift), headTilt);
        sh = neck + V(0, -.02f);
    }

    // ------------------------------------------------------------------ gaits
    void Idle(float dt)
    {
        EaseLean(dt, 0, 8);
        float b = Mathf.Sin(breath * 2.2f) * .025f;
        Spine(new Vector2(0, HipY + b), 0, 0);
        float stance = .20f;
        ftF = new Vector2(stance, 0); ftB = new Vector2(-stance, 0);
        knF = IK(hip + V(.06f, 0), ftF, ULeg, Shin, 1);
        knB = IK(hip + V(-.06f, 0), ftB, ULeg, Shin, 1);
        elF = FK(ArmRoot(1), 8f, 12f);
        hdF = FK(elF, 6f, 8f, FArm);
        elB = FK(ArmRoot(-1), -8f, 12f);
        hdB = FK(elB, -6f, 8f, FArm);
        squashY = Mathf.Lerp(squashY, 1, 1 - Mathf.Exp(-dt * 10));
        squashX = Mathf.Lerp(squashX, 1, 1 - Mathf.Exp(-dt * 10));
    }

    // gait 0 = walk, 1 = run. sneak = tiptoe walk (small stride, higher hip, tucked arms).
    void Walk(float dt, float gait, bool sneak)
    {
        float cadence = Mathf.Lerp(1.7f, 2.6f, gait);
        if (sneak) cadence = 2.2f;
        phase = Mathf.Repeat(phase + dt * cadence, 1f);
        float stride = sneak ? .28f : Mathf.Lerp(.44f, .60f, gait);
        float lift = sneak ? .16f : Mathf.Lerp(.20f, .36f, gait);
        float duty = sneak ? .58f : Mathf.Lerp(.62f, .40f, gait);
        float bobAmp = sneak ? .025f : Mathf.Lerp(.045f, .11f, gait);
        // Alan Becker: hip lowest just after contact, highest after passing.
        float bob = -Mathf.Abs(Mathf.Sin(phase * Mathf.PI * 2f)) * bobAmp;
        float tip = sneak ? .06f : 0f;
        float wantLean = sneak ? 10f : Mathf.Lerp(5f, 18f, gait);
        EaseLean(dt, wantLean, 10);

        Spine(new Vector2(lean * .004f, HipY + bob + tip), -lean * .35f, -lean * .2f);

        Foot(phase, stride, lift, duty, tip, out ftF, out _);
        Foot(phase + .5f, stride, lift, duty, tip, out ftB, out _);
        knF = IK(hip + V(.06f, 0), ftF, ULeg, Shin, 1);
        knB = IK(hip + V(-.06f, 0), ftB, ULeg, Shin, 1);

        // Arms swing opposite the same-side leg (Alan Becker / classical walk).
        // Wider swing so the arm silhouette reads clear of the thin torso.
        float armSwing = sneak ? 12f : Mathf.Lerp(32f, 48f, gait);
        float aF = -Mathf.Sin(phase * Mathf.PI * 2f) * armSwing;
        float aB = Mathf.Sin(phase * Mathf.PI * 2f) * armSwing;
        float flexF = sneak ? 40f : (16f + Mathf.Max(0, -Mathf.Sin(phase * Mathf.PI * 2f)) * 30f);
        float flexB = sneak ? 40f : (16f + Mathf.Max(0, Mathf.Sin(phase * Mathf.PI * 2f)) * 30f);
        if (sneak) { aF = 50; aB = 46; }
        elF = FK(ArmRoot(1), aF, flexF * .15f);
        hdF = FK(elF, aF, flexF, FArm);
        elB = FK(ArmRoot(-1), aB, flexB * .15f);
        hdB = FK(elB, aB, flexB, FArm);
        squashY = 1; squashX = 1;
    }

    void Climb(float dt)
    {
        phase = Mathf.Repeat(phase + dt * 2.2f, 1f);
        EaseLean(dt, 6, 8);
        float sw = Mathf.Sin(phase * Mathf.PI * 2f);
        Spine(new Vector2(0, HipY + Mathf.Abs(sw) * .04f), 0, 0);
        ftF = new Vector2(.12f, Mathf.Max(0, sw) * .35f);
        ftB = new Vector2(-.12f, Mathf.Max(0, -sw) * .35f);
        knF = IK(hip + V(.04f, 0), ftF, ULeg, Shin, 1);
        knB = IK(hip + V(-.04f, 0), ftB, ULeg, Shin, 1);
        elF = FK(ArmRoot(1), 40 + sw * 30, 30); hdF = FK(elF, 40 + sw * 30, 40, FArm);
        elB = FK(ArmRoot(-1), 40 - sw * 30, 30); hdB = FK(elB, 40 - sw * 30, 40, FArm);
    }

    void Sit(float dt, bool bath)
    {
        EaseLean(dt, bath ? -2 : -4, 8);
        float seat = bath ? Mathf.Min(seatY, .62f) : seatY;
        Spine(new Vector2(bath ? .10f : .16f, seat), 6, 2);
        // Forced L-pose so thighs read as horizontal and shins as vertical.
        knF = new Vector2(hip.x + ULeg * .95f, hip.y);
        ftF = new Vector2(knF.x + .02f, 0);
        knB = new Vector2(hip.x + ULeg * .75f, hip.y - .02f);
        ftB = new Vector2(knB.x - .02f, 0);
        if (bath)
        {
            elF = FK(ArmRoot(1), 70, 16); hdF = FK(elF, 85, 8, FArm);
            elB = FK(ArmRoot(-1), 65, 16); hdB = FK(elB, 80, 8, FArm);
        }
        else
        {
            elF = FK(ArmRoot(1), 20, 50); hdF = new Vector2(hip.x + .24f, hip.y + .02f);
            elB = IK(ArmRoot(-1), hdF + V(-.12f, 0), UArm, FArm, -1);
            hdB = hdF + V(-.12f, 0);
        }
    }

    void Lie(float dt)
    {
        // Horizontal rest in local space (head to the -X side).
        EaseLean(dt, 0, 8);
        hip = new Vector2(-.05f, .26f);
        neck = hip + V(-Body, .02f);
        head = neck + V(-HeadLift, .04f);
        sh = neck + V(.02f, 0);
        knF = new Vector2(.42f, .34f); ftF = new Vector2(.90f, .24f);
        knB = new Vector2(.38f, .16f); ftB = new Vector2(.86f, .12f);
        elF = sh + V(.10f, .14f); hdF = elF + V(.26f, .04f);
        elB = sh + V(.10f, -.12f); hdB = elB + V(.24f, -.08f);
    }

    void Reach(float dt, bool moving)
    {
        if (moving) Walk(dt, 0, false);
        EaseLean(dt, 14, 10);
        Spine(new Vector2(.04f, HipY - .04f), -12, -8);
        ftF = new Vector2(.22f, 0); ftB = new Vector2(-.18f, 0);
        knF = IK(hip, ftF, ULeg, Shin, 1);
        knB = IK(hip, ftB, ULeg, Shin, 1);
        var handT = sh + Rot(V(.55f, -.55f), 0);
        elF = IK(ArmRoot(1), handT, UArm, FArm, -1);
        hdF = handT;
        elB = FK(ArmRoot(-1), -12, 20); hdB = FK(elB, -8, 16, FArm);
    }

    void Look(float dt)
    {
        EaseLean(dt, 4, 8);
        Idle(dt);
        float snap = Mathf.Sin(breath * 3f) > 0 ? 12f : -8f;
        head = neck + Rot(V(0, HeadLift), snap);
        elF = FK(ArmRoot(1), 8, 14); hdF = FK(elF, 8, 10, FArm);
    }

    // Anticipation squash, then a held slapstick pose.
    void React(Fx fx, float t, float dt)
    {
        float ant = Mathf.Clamp01(t / .08f);
        if (t < .08f)
        {
            squashY = Mathf.Lerp(1, .85f, ant); squashX = Mathf.Lerp(1, 1.12f, ant);
            Idle(0);
            hip.y -= .12f * ant;
            return;
        }
        float k = Mathf.Clamp01((t - .08f) / .14f);
        squashY = Mathf.Lerp(squashY, fx == Fx.Sticky ? 1.12f : 1f, 1 - Mathf.Exp(-dt * 8));
        squashX = Mathf.Lerp(squashX, fx == Fx.Sticky ? .9f : 1f, 1 - Mathf.Exp(-dt * 8));
        switch (fx)
        {
            case Fx.Slip:
            case Fx.Fall:
                // Concept 2: mid-air back-fall, legs fully off the ground, bent,
                // head lower than the hips, arms flung.
                hip = Vector2.Lerp(new Vector2(0, HipY), new Vector2(.08f, 1.22f), k);
                neck = Vector2.Lerp(hip + V(0, Body), hip + V(-.42f, -.28f), k);
                head = Vector2.Lerp(neck + V(0, HeadLift), neck + V(-.28f, -.28f), k);
                sh = neck;
                ftF = Vector2.Lerp(new Vector2(.22f, 0), hip + V(.62f, .72f), k);
                ftB = Vector2.Lerp(new Vector2(-.22f, 0), hip + V(.18f, 1.00f), k);
                knF = IK(hip + V(.05f, 0), ftF, ULeg, Shin, -1);
                knB = IK(hip + V(-.05f, 0), ftB, ULeg, Shin, -1);
                elF = FK(ArmRoot(1), Mathf.Lerp(8, -110, k), 16);
                hdF = FK(elF, Mathf.Lerp(6, -140, k), 12, FArm);
                elB = FK(ArmRoot(-1), Mathf.Lerp(-8, 95, k), 16);
                hdB = FK(elB, Mathf.Lerp(-6, 125, k), 14, FArm);
                break;
            case Fx.Freeze:
                Stance();
                hip.y = HipY - .02f;
                elF = FK(ArmRoot(1), 80, 20); hdF = FK(elF, 90, 8, FArm);
                elB = FK(ArmRoot(-1), 75, 20); hdB = FK(elB, 85, 8, FArm);
                break;
            case Fx.Soak:
            case Fx.Gas:
                Spine(new Vector2(0, HipY - .06f), 8, 4);
                ftF = new Vector2(.2f, 0); ftB = new Vector2(-.2f, 0);
                knF = IK(hip, ftF, ULeg, Shin, 1); knB = IK(hip, ftB, ULeg, Shin, 1);
                elF = FK(ArmRoot(1), 8, 50); hdF = FK(elF, 0, 40, FArm);
                elB = FK(ArmRoot(-1), -8, 50); hdB = FK(elB, 0, 40, FArm);
                break;
            case Fx.Scare:
            case Fx.Boom:
                Spine(new Vector2(0, HipY + .15f * Mathf.Clamp01(1 - t * 1.6f)), 0, 0);
                ftF = new Vector2(.25f, 0); ftB = new Vector2(-.22f, 0);
                knF = IK(hip, ftF, ULeg, Shin, 1); knB = IK(hip, ftB, ULeg, Shin, 1);
                elF = FK(ArmRoot(1), -80, 10); hdF = FK(elF, -100, 8, FArm);
                elB = FK(ArmRoot(-1), 80, 10); hdB = FK(elB, 100, 8, FArm);
                break;
            case Fx.Zap:
            case Fx.Itch:
                Stance();
                hip.x = ((int)(t * (fx == Fx.Zap ? 16 : 10)) % 2 == 0 ? .07f : -.07f);
                elF = FK(ArmRoot(1), 70, 20); hdF = FK(elF, 90, 15, FArm);
                elB = FK(ArmRoot(-1), -20, 30); hdB = FK(elB, -10, 20, FArm);
                break;
            default:
                Stance();
                elF = FK(ArmRoot(1), 70, 20); hdF = FK(elF, 50, 20, FArm);
                elB = FK(ArmRoot(-1), 60, 20); hdB = FK(elB, 40, 20, FArm);
                break;
        }
    }

    void Stance()
    {
        Spine(new Vector2(0, HipY), 0, 0);
        ftF = new Vector2(.16f, 0); ftB = new Vector2(-.16f, 0);
        knF = IK(hip, ftF, ULeg, Shin, 1);
        knB = IK(hip, ftB, ULeg, Shin, 1);
        elF = FK(ArmRoot(1), 6, 14); hdF = FK(elF, 6, 10, FArm);
        elB = FK(ArmRoot(-1), -6, 14); hdB = FK(elB, -6, 10, FArm);
        lean = 0; squashX = squashY = 1;
    }

    void Foot(float ph, float stride, float lift, float duty, float tip, out Vector2 ft, out bool swing)
    {
        ph = Mathf.Repeat(ph, 1f);
        float plant = duty;
        float x, y;
        if (ph < plant)
        {
            swing = false;
            float u = ph / plant;
            x = Mathf.Lerp(stride, -stride, u);
            y = tip;
        }
        else
        {
            swing = true;
            float u = (ph - plant) / (1f - plant);
            x = Mathf.Lerp(-stride, stride, u);
            y = tip + Mathf.Sin(u * Mathf.PI) * lift;
        }
        ft = new Vector2(x, y);
    }

    // ------------------------------------------------------------------ IK / FK
    static Vector2 IK(Vector2 root, Vector2 target, float l1, float l2, float sign)
    {
        Vector2 d = target - root;
        float dist = d.magnitude;
        float min = Mathf.Abs(l1 - l2) + .02f, max = l1 + l2 - .02f;
        if (dist < 1e-5f) d = Vector2.right;
        dist = Mathf.Clamp(dist, min, max);
        d = d.normalized * dist;
        float bas = Mathf.Atan2(d.y, d.x);
        float ca = Mathf.Clamp((l1 * l1 + dist * dist - l2 * l2) / (2f * l1 * dist), -1f, 1f);
        float ang = bas + sign * Mathf.Acos(ca);
        return root + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * l1;
    }

    // Angles in degrees, 0 = straight down, positive = swing forward (+X).
    static Vector2 FK(Vector2 root, float downDeg, float flex, float len)
    {
        float a = (-90f + downDeg) * Mathf.Deg2Rad;
        return root + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * len;
    }
    static Vector2 FK(Vector2 root, float downDeg, float flex) => FK(root, downDeg, flex, UArm);

    static Vector2 V(float x, float y) => new Vector2(x, y);
    static Vector2 Rot(Vector2 v, float deg)
    {
        float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }
    void EaseLean(float dt, float target, float spd) { lean = Mathf.Lerp(lean, target, 1 - Mathf.Exp(-dt * spd)); }
    Vector2 ArmRoot(int side) => sh + V(side * .06f, 0);

    // ------------------------------------------------------------------ mesh (overlapping capsules, one colour, round caps)
    void Rebuild()
    {
        verts.Clear(); tris.Clear(); cols.Clear();
        float th = Thick, hr = HeadR;
        Vector2 hipB = hip + V(-.055f, 0), hipF = hip + V(.055f, 0);
        // Legs first (behind), then the thin torso, a short neck that stops
        // before the head, the head circle, then the arms so a swinging arm
        // reads as its own stroke.
        Capsule(hipB, knB, th); Capsule(knB, ftB, th);
        Capsule(hipF, knF, th); Capsule(knF, ftF, th);
        Capsule(hip, neck, BodyTh);
        Vector2 neckEnd = neck;
        Vector2 nd = head - neck;
        if (nd.sqrMagnitude > 1e-6f) neckEnd = neck + nd.normalized * NeckLen;
        else neckEnd = neck + V(0, NeckLen);
        Capsule(neck, neckEnd, th);
        Circle(head, hr);
        Capsule(ArmRoot(-1), elB, th); Capsule(elB, hdB, th);
        Capsule(ArmRoot(1), elF, th); Capsule(elF, hdF, th);

        if (mesh == null) return;
        mesh.Clear();
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.SetColors(cols);
        mesh.RecalculateBounds();
    }

    void Capsule(Vector2 a, Vector2 b, float r)
    {
        Vector2 d = b - a; float len = d.magnitude;
        if (len < 1e-4f) { Circle(a, r); return; }
        Vector2 n = new Vector2(-d.y, d.x) / len * r;
        Quad(a + n, a - n, b - n, b + n);
        Circle(a, r); Circle(b, r);
    }
    void Circle(Vector2 c, float r, int n = 16)
    {
        int i0 = verts.Count;
        Push(c);
        for (int i = 0; i <= n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            Push(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
        }
        for (int i = 0; i < n; i++) { tris.Add(i0); tris.Add(i0 + 1 + i); tris.Add(i0 + 2 + i); }
    }
    void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        int i = verts.Count;
        Push(a); Push(b); Push(c); Push(d);
        tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
    }
    void Push(Vector2 p)
    {
        float y = hip.y + (p.y - hip.y) * squashY;
        float x = hip.x + (p.x - hip.x) * squashX;
        verts.Add(new Vector3(x, y, 0));
        cols.Add(new Color32(0xf4, 0xf4, 0xf4, 0xff));
    }
}
