using System.Collections.Generic;
using UnityEngine;

// Seamless stick figure: joints are computed first (2-bone IK + gait), then drawn
// as one solid-coloured mesh of overlapping capsules with round caps so the
// silhouette has no seams, outlines or "bone" gaps.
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
    // Proportions, unscaled local units. Hip is a hair shorter than thigh+shin.
    public const float HeadR = .32f, Thick = .10f, Body = .60f, BodyTh = .13f;
    public const float UArm = .46f, FArm = .44f, ULeg = .54f, Shin = .54f;
    public static float HipY => ULeg + Shin - .08f;
    public static float Height => HipY + Body + HeadR * 1.7f;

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

    // ------------------------------------------------------------------ gaits
    void Idle(float dt)
    {
        EaseLean(dt, 0, 8);
        float b = Mathf.Sin(breath * 2.2f) * .03f;
        hip = new Vector2(0, HipY + b);
        neck = hip + V(0, Body);
        head = neck + V(0, HeadR * 1.05f);
        float stance = .22f;
        ftF = new Vector2(stance, 0); ftB = new Vector2(-stance, 0);
        knF = IK(hip + V(.07f, 0), ftF, ULeg, Shin, 1);
        knB = IK(hip + V(-.07f, 0), ftB, ULeg, Shin, 1);
        sh = neck + V(0, -.02f);
        elF = FK(sh + V(.08f, 0), 10f, 14f);
        hdF = FK(elF, 8f, 10f, FArm);
        elB = FK(sh + V(-.08f, 0), -8f, 14f);
        hdB = FK(elB, -8f, 10f, FArm);
        squashY = Mathf.Lerp(squashY, 1, 1 - Mathf.Exp(-dt * 10));
        squashX = Mathf.Lerp(squashX, 1, 1 - Mathf.Exp(-dt * 10));
    }

    // gait 0 = walk, 1 = run. sneak = tiptoe walk (small stride, higher hip, tucked arms).
    void Walk(float dt, float gait, bool sneak)
    {
        float cadence = Mathf.Lerp(1.7f, 2.6f, gait);
        if (sneak) cadence = 2.2f;
        phase = Mathf.Repeat(phase + dt * cadence, 1f);
        float stride = sneak ? .30f : Mathf.Lerp(.46f, .62f, gait);
        float lift = sneak ? .18f : Mathf.Lerp(.22f, .38f, gait);
        float duty = sneak ? .58f : Mathf.Lerp(.62f, .40f, gait);
        float bobAmp = sneak ? .03f : Mathf.Lerp(.05f, .12f, gait);
        // Alan Becker: hip lowest just after contact, highest after passing.
        float bob = -Mathf.Abs(Mathf.Sin(phase * Mathf.PI * 2f)) * bobAmp;
        float tip = sneak ? .07f : 0f; // tiptoe: whole figure slightly up
        float wantLean = sneak ? 10f : Mathf.Lerp(4f, 16f, gait);
        EaseLean(dt, wantLean, 10);

        hip = new Vector2(lean * .004f, HipY + bob + tip);
        neck = hip + Rot(V(0, Body), -lean * .35f);
        head = neck + Rot(V(0, HeadR * 1.05f), -lean * .2f);
        sh = neck + V(0, -.04f);

        Foot(phase, stride, lift, duty, tip, out ftF, out var swF);
        Foot(phase + .5f, stride, lift, duty, tip, out ftB, out var swB);
        knF = IK(hip + V(.07f, 0), ftF, ULeg, Shin, 1);
        knB = IK(hip + V(-.07f, 0), ftB, ULeg, Shin, 1);

        // Arms swing opposite the same-side leg (Alan Becker / classical walk).
        // Elbow bends more on the forward swing so it isn't a rigid pendulum.
        float armSwing = sneak ? 12f : Mathf.Lerp(26f, 40f, gait);
        float aF = -Mathf.Sin(phase * Mathf.PI * 2f) * armSwing;         // opposite to front leg
        float aB = Mathf.Sin(phase * Mathf.PI * 2f) * armSwing;
        float flexF = sneak ? 40f : (18f + Mathf.Max(0, -Mathf.Sin(phase * Mathf.PI * 2f)) * 28f);
        float flexB = sneak ? 40f : (18f + Mathf.Max(0, Mathf.Sin(phase * Mathf.PI * 2f)) * 28f);
        if (sneak) { aF = 50; aB = 46; }
        elF = FK(sh + V(.05f, 0), aF, flexF * .15f);
        hdF = FK(elF, aF, flexF, FArm);
        elB = FK(sh + V(-.05f, 0), aB, flexB * .15f);
        hdB = FK(elB, aB, flexB, FArm);
        squashY = 1; squashX = 1;
    }

    void Climb(float dt)
    {
        phase = Mathf.Repeat(phase + dt * 2.2f, 1f);
        EaseLean(dt, 6, 8);
        float sw = Mathf.Sin(phase * Mathf.PI * 2f);
        hip = new Vector2(0, HipY + Mathf.Abs(sw) * .04f);
        neck = hip + V(0, Body); head = neck + V(0, HeadR * 1.05f); sh = neck + V(0, -.04f);
        ftF = new Vector2(.12f, Mathf.Max(0, sw) * .35f);
        ftB = new Vector2(-.12f, Mathf.Max(0, -sw) * .35f);
        knF = IK(hip + V(.04f, 0), ftF, ULeg, Shin, 1);
        knB = IK(hip + V(-.04f, 0), ftB, ULeg, Shin, 1);
        elF = FK(sh, 40 + sw * 30, 30); hdF = FK(elF, 40 + sw * 30, 40, FArm);
        elB = FK(sh, 40 - sw * 30, 30); hdB = FK(elB, 40 - sw * 30, 40, FArm);
    }

    void Sit(float dt, bool bath)
    {
        EaseLean(dt, bath ? -2 : -4, 8);
        float seat = bath ? .50f : .58f;
        hip = new Vector2(bath ? .10f : .16f, seat);
        neck = hip + Rot(V(0, Body), 6);
        head = neck + V(0, HeadR * 1.05f);
        sh = neck + V(0, -.02f);
        // Forced L-pose so thighs read as horizontal and shins as vertical.
        knF = new Vector2(hip.x + .52f, hip.y);
        ftF = new Vector2(knF.x + .04f, 0);
        knB = new Vector2(hip.x + .36f, hip.y - .02f);
        ftB = new Vector2(knB.x - .02f, 0);
        if (bath)
        {
            elF = FK(sh, 70, 16); hdF = FK(elF, 85, 8, FArm);
            elB = FK(sh, 65, 16); hdB = FK(elB, 80, 8, FArm);
        }
        else
        {
            elF = FK(sh, 20, 50); hdF = new Vector2(hip.x + .28f, hip.y + .02f);
            elB = IK(sh + V(-.06f, 0), hdF + V(-.12f, 0), UArm, FArm, -1);
            hdB = hdF + V(-.12f, 0);
        }
    }

    void Lie(float dt)
    {
        // Horizontal rest in local space (head to the -X side, like the approved split-view).
        EaseLean(dt, 0, 8);
        hip = new Vector2(-.05f, .30f);
        neck = hip + V(-Body, .02f);
        head = neck + V(-HeadR * 1.05f, .06f);
        sh = neck + V(.02f, 0);
        knF = new Vector2(.40f, .38f); ftF = new Vector2(.86f, .26f);
        knB = new Vector2(.36f, .20f); ftB = new Vector2(.82f, .14f);
        elF = sh + V(.10f, .16f); hdF = elF + V(.28f, .04f);
        elB = sh + V(.10f, -.14f); hdB = elB + V(.26f, -.08f);
    }

    void Reach(float dt, bool moving)
    {
        if (moving) Walk(dt, 0, false);
        EaseLean(dt, 14, 10);
        hip = new Vector2(.04f, HipY - .04f);
        neck = hip + Rot(V(0, Body), -12);
        head = neck + Rot(V(0, HeadR * 1.05f), -8);
        sh = neck + V(0, -.04f);
        ftF = new Vector2(.22f, 0); ftB = new Vector2(-.18f, 0);
        knF = IK(hip, ftF, ULeg, Shin, 1);
        knB = IK(hip, ftB, ULeg, Shin, 1);
        // Front arm reaches down-forward (IK-style target).
        var handT = sh + Rot(V(.55f, -.55f), 0);
        elF = IK(sh, handT, UArm, FArm, -1);
        hdF = handT;
        elB = FK(sh, -12, 20); hdB = FK(elB, -8, 16, FArm);
    }

    void Look(float dt)
    {
        EaseLean(dt, 4, 8);
        Idle(dt);
        float snap = Mathf.Sin(breath * 3f) > 0 ? 12f : -8f;
        head = neck + Rot(V(0, HeadR * 1.05f), snap);
        elF = FK(sh, 8, 14); hdF = FK(elF, 8, 10, FArm);
    }

    // Anticipation squash, then a held slapstick pose. Pivot may also be rotated by World.RageFx.
    void React(Fx fx, float t, float dt)
    {
        float ant = Mathf.Clamp01(t / .08f);
        if (t < .08f)
        {
            // anticipation crouch
            squashY = Mathf.Lerp(1, .85f, ant); squashX = Mathf.Lerp(1, 1.12f, ant);
            Idle(0);
            hip.y -= .12f * ant;
            return;
        }
        float k = Mathf.Clamp01((t - .08f) / .12f);
        squashY = Mathf.Lerp(squashY, fx == Fx.Sticky ? 1.12f : 1f, 1 - Mathf.Exp(-dt * 8));
        squashX = Mathf.Lerp(squashX, fx == Fx.Sticky ? .9f : 1f, 1 - Mathf.Exp(-dt * 8));
        switch (fx)
        {
            case Fx.Slip:
            case Fx.Fall:
                // Legs in the air, arms out — matches the approved "whoopee / banana slip" pose.
                hip = new Vector2(0, HipY + .2f * k);
                neck = hip + Rot(V(0, Body), fx == Fx.Slip ? 20 : -15);
                head = neck + V(0, HeadR);
                sh = neck;
                ftF = hip + V(.45f, .7f); ftB = hip + V(-.35f, .85f);
                knF = IK(hip, ftF, ULeg, Shin, -1);
                knB = IK(hip, ftB, ULeg, Shin, -1);
                elF = FK(sh, -50, 10); hdF = FK(elF, -70, 10, FArm);
                elB = FK(sh, 60, 10); hdB = FK(elB, 80, 10, FArm);
                break;
            case Fx.Freeze:
                Stance();
                hip.y = HipY - .02f;
                elF = FK(sh, 80, 20); hdF = FK(elF, 90, 8, FArm);
                elB = FK(sh, 75, 20); hdB = FK(elB, 85, 8, FArm);
                break;
            case Fx.Soak:
            case Fx.Gas:
                hip = new Vector2(0, HipY - .06f);
                neck = hip + Rot(V(0, Body), 8);
                head = neck + V(0, HeadR);
                sh = neck;
                ftF = new Vector2(.2f, 0); ftB = new Vector2(-.2f, 0);
                knF = IK(hip, ftF, ULeg, Shin, 1); knB = IK(hip, ftB, ULeg, Shin, 1);
                elF = FK(sh, 8, 50); hdF = FK(elF, 0, 40, FArm);
                elB = FK(sh, -8, 50); hdB = FK(elB, 0, 40, FArm);
                break;
            case Fx.Scare:
            case Fx.Boom:
                hip = new Vector2(0, HipY + .15f * Mathf.Clamp01(1 - t * 1.6f));
                neck = hip + V(0, Body); head = neck + V(0, HeadR); sh = neck;
                ftF = new Vector2(.25f, 0); ftB = new Vector2(-.22f, 0);
                knF = IK(hip, ftF, ULeg, Shin, 1); knB = IK(hip, ftB, ULeg, Shin, 1);
                elF = FK(sh, -80, 10); hdF = FK(elF, -100, 8, FArm);
                elB = FK(sh, 80, 10); hdB = FK(elB, 100, 8, FArm);
                break;
            case Fx.Zap:
            case Fx.Itch:
                Stance();
                hip.x = ((int)(t * (fx == Fx.Zap ? 16 : 10)) % 2 == 0 ? .07f : -.07f);
                elF = FK(sh, 70, 20); hdF = FK(elF, 90, 15, FArm);
                elB = FK(sh, -20, 30); hdB = FK(elB, -10, 20, FArm);
                break;
            default:
                Stance();
                elF = FK(sh, 70, 20); hdF = FK(elF, 50, 20, FArm);
                elB = FK(sh, 60, 20); hdB = FK(elB, 40, 20, FArm);
                break;
        }
    }

    void Stance()
    {
        hip = new Vector2(0, HipY);
        neck = hip + V(0, Body);
        head = neck + V(0, HeadR * 1.05f);
        sh = neck + V(0, -.04f);
        ftF = new Vector2(.16f, 0); ftB = new Vector2(-.16f, 0);
        knF = IK(hip, ftF, ULeg, Shin, 1);
        knB = IK(hip, ftB, ULeg, Shin, 1);
        elF = FK(sh, 6, 16); hdF = FK(elF, 6, 12, FArm);
        elB = FK(sh, -6, 16); hdB = FK(elB, -6, 12, FArm);
        lean = 0; squashX = squashY = 1;
    }

    void Foot(float ph, float stride, float lift, float duty, float tip, out Vector2 ft, out bool swing)
    {
        ph = Mathf.Repeat(ph, 1f);
        // 0 = front contact, 0.5 = back contact. Duty is the planted fraction.
        float plant = duty;
        // Linear plant (no ease mid-stride — avoids foot skating; Keyframe guide).
        float x, y;
        if (ph < plant)
        {
            swing = false;
            float u = ph / plant;                 // 0..1 planted, sliding from front to back
            x = Mathf.Lerp(stride, -stride, u);
            y = tip;
        }
        else
        {
            swing = true;
            float u = (ph - plant) / (1f - plant); // 0..1 swing, back to front
            x = Mathf.Lerp(-stride, stride, u);
            y = tip + Mathf.Sin(u * Mathf.PI) * lift;
        }
        ft = new Vector2(x, y);
    }

    // ------------------------------------------------------------------ IK / FK
    // sign > 0 bends the joint toward +X in local space (knees forward when facing right,
    // before the pivot's X flip). Elbows use the opposite sign so they fold back.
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
        float a = (270f + downDeg) * Mathf.Deg2Rad; // 270° is down in atan2 space? 
        // 0° = +X, 90° = +Y, so straight down is -90° or 270°.
        // "0 points straight down, positive swings forward": angle = -90 + downDeg.
        a = (-90f + downDeg) * Mathf.Deg2Rad;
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

    // ------------------------------------------------------------------ mesh (overlapping capsules, one colour, round caps)
    void Rebuild()
    {
        verts.Clear(); tris.Clear(); cols.Clear();
        float th = Thick, hr = HeadR;
        Vector2 hipB = hip + V(-.06f, 0), hipF = hip + V(.06f, 0);
        // Legs first (behind), then torso, then arms, then the head on top.
        Capsule(hipB, knB, th); Capsule(knB, ftB, th);
        Capsule(hipF, knF, th); Capsule(knF, ftF, th);
        Capsule(hip, neck, BodyTh);
        Capsule(neck, head, th * .7f); // smooth neck, thinner than the head
        Circle(head, hr);
        Capsule(sh, elB, th * .95f); Capsule(elB, hdB, th * .92f);
        Capsule(sh, elF, th * .95f); Capsule(elF, hdF, th * .92f);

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
    void Circle(Vector2 c, float r, int n = 14)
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
        // Face is applied by the pivot's X scale; squash around the hip.
        float y = hip.y + (p.y - hip.y) * squashY;
        float x = hip.x + (p.x - hip.x) * squashX;
        verts.Add(new Vector3(x, y, 0));
        cols.Add(new Color32(0xf4, 0xf4, 0xf4, 0xff));
    }
}
