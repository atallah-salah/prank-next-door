using System;
using System.Collections.Generic;
using UnityEngine;

// Procedural stick-man art: faceless white figures, flat grey props, charcoal rooms, crimson accent only.
public static class Art
{
    public const float PPU = 48f;
    public const float RoomW = 7f, FloorH = 4.6f, Slab = .22f, PropS = 1.28f;
    // Stick-figure proportions (world units, unscaled). Neighbour is scaled up in World.
    public const float StickBody = .58f, StickHeadR = .22f, StickUArm = .44f, StickFArm = .42f, StickULeg = .56f, StickShin = .56f, StickThick = .10f;
    public static float StickHip => StickULeg + StickShin;

    static Material _mat; public static Material Mat { get { if (_mat == null) _mat = new Material(Shader.Find("Sprites/Default")); return _mat; } }
    static Font _font; public static Font Font { get { if (_font == null) _font = Resources.Load<Font>("Fredoka"); if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); return _font; } }
    static Color H(string h) => Paint.Hex(h);

    // ---------------------------------------------------------------- palette (keep legacy names so Game/World keep compiling; they now map to the stick-man palette)
    public static readonly Color Ink = H("141416"), Cream = H("f4f4f4"), Red = H("e02020"), Orange = H("e02020"), Yellow = H("f4f4f4"),
        Green = H("e02020"), Teal = H("5a5a5e"), Blue = H("3a3a3e"), Purple = H("3a3a3e"), Pink = H("e02020"), Wood = H("5a5a5e"), WoodDk = H("3a3a3e"),
        Steel = H("6e6e74"), Skin = H("f4f4f4"), Skin2 = H("f4f4f4"), OnAir = H("e02020"),
        Char = H("141416"), Grey = H("5a5a5e"), GreyLt = H("6e6e74"), GreyDk = H("3a3a3e"), Win = H("152038"), Stick = H("f4f4f4"),
        Sea = H("14343c"), ManorTint = H("121018");
    public static readonly Color[] SeasonCol = { H("3a3a3e"), H("2a3a3c"), H("32283a") };
    public static readonly Color[] SeasonDark = { H("141416"), H("121618"), H("16141a") };

    public class U
    {
        public Paint p; public float k, ox, oy;
        public U(float w, float h, float pad = 4) { k = PPU; ox = oy = pad; p = new Paint(Mathf.CeilToInt(w * k + pad * 2), Mathf.CeilToInt(h * k + pad * 2)); }
        public U R(float x, float y, float w, float h, Color c, float r = 0) { p.Rect(ox + x * k, oy + y * k, w * k, h * k, c, r * k); return this; }
        public U C(float x, float y, float r, Color c) { p.Circle(ox + x * k, oy + y * k, r * k, c); return this; }
        public U E(float x, float y, float rx, float ry, Color c) { p.Ellipse(ox + x * k, oy + y * k, rx * k, ry * k, c); return this; }
        public U L(float x0, float y0, float x1, float y1, float th, Color c) { p.Line(ox + x0 * k, oy + y0 * k, ox + x1 * k, oy + y1 * k, th * k, c); return this; }
        public U Pg(Color c, params float[] xy) { var a = new float[xy.Length]; for (int i = 0; i < xy.Length; i++) a[i] = (i % 2 == 0 ? ox : oy) + xy[i] * k; p.Poly(c, a); return this; }
        public Sprite Done(string key, float pivotX = .5f, float pivotYUnits = 0) { return p.Done(key, new Vector2(pivotX, (oy + pivotYUnits * k) / p.H), PPU); }
    }

    public class PropArt { public Sprite sprite; public float w, h, y; }
    static readonly Dictionary<string, PropArt> props = new Dictionary<string, PropArt>();
    public static float PropY(string kind) => Prop(kind).y;

    public static PropArt Prop(string kind)
    {
        if (props.TryGetValue(kind, out var pa)) return pa;
        float w = 1.4f, h = 1.4f, y = 0; U u = null;
        Color g = Grey, gl = GreyLt, gd = GreyDk;
        void N(float W, float Hh, float Y = 0) { w = W; h = Hh; y = Y; u = new U(W, Hh); }
        switch (kind)
        {
            case "door": N(1.15f, 2.6f); u.R(0, 0, 1.15f, 2.6f, g, .04f).C(.95f, 1.2f, .06f, gd); break;
            case "gate": N(1.1f, 2.0f); for (int i = 0; i < 5; i++) u.R(.05f + i * .22f, 0, .12f, 1.7f + (i % 2) * .2f, g, .04f); u.R(0, .5f, 1.1f, .1f, gl).R(0, 1.2f, 1.1f, .1f, gl); break;
            case "bigdoor": N(1.4f, 2.8f); u.R(0, 0, 1.4f, 2.8f, g, .04f).L(.7f, 0, .7f, 2.8f, .04f, gd).C(.5f, 1.3f, .07f, gd).C(.9f, 1.3f, .07f, gd); break;
            case "rug": N(2.0f, .12f); u.E(1.0f, .06f, 1.0f, .06f, gd); break;
            case "stairspot": N(.2f, .2f); u.p = new Paint(4, 4); break;
            case "coatrack": N(.9f, 2.5f); u.R(.38f, 0, .14f, 2.2f, g, .07f).R(.1f, 0, .7f, .1f, g, .04f).L(.45f, 2.15f, .08f, 2.45f, .12f, g).L(.45f, 2.15f, .82f, 2.45f, .12f, g).L(.45f, 2.15f, .45f, 2.5f, .12f, g); break;
            case "tv": N(1.2f, 1.5f); u.R(.1f, 0, 1.0f, .12f, gd, .04f).R(.45f, .12f, .3f, .2f, gd).R(0, .32f, 1.2f, .9f, g, .04f).R(.08f, .4f, 1.04f, .74f, Win, .02f).R(.58f, .4f, .04f, .74f, g).R(.08f, .75f, 1.04f, .04f, g); break;
            case "sofa": N(2.4f, 1.25f); u.R(.15f, 0, .14f, .2f, gd).R(2.11f, 0, .14f, .2f, gd).R(0, .18f, 2.4f, .55f, g, .12f).R(.15f, .55f, 2.1f, .55f, g, .14f).R(0, .18f, .28f, .9f, gl, .1f).R(2.12f, .18f, .28f, .9f, gl, .1f); break;
            case "armchair": N(1.4f, 1.3f); u.R(.15f, 0, .14f, .2f, gd).R(1.11f, 0, .14f, .2f, gd).R(0, .18f, 1.4f, .5f, g, .1f).R(.12f, .5f, 1.16f, .6f, g, .14f).R(0, .18f, .25f, .95f, gl, .1f).R(1.15f, .18f, .25f, .95f, gl, .1f); break;
            case "plant": N(.7f, 1.4f); u.R(.22f, 0, .26f, .35f, g, .04f).C(.35f, .85f, .28f, gd).C(.18f, .7f, .16f, g).C(.52f, .75f, .16f, g); break;
            case "palm": N(1.2f, 2.3f); u.R(.5f, 0, .2f, 1.5f, g, .08f).C(.6f, 1.85f, .18f, gd); for (int i = 0; i < 5; i++) { float a = -1.1f + i * .55f; u.L(.6f, 1.85f, .6f + Mathf.Sin(a) * .55f, 1.85f + Mathf.Cos(a) * .4f, .12f, g); } break;
            case "bookshelf": case "oldshelf": N(1.15f, 2.3f); u.R(0, 0, 1.15f, 2.3f, g, .04f); for (int s = 0; s < 4; s++) { u.R(.08f, .12f + s * .55f, .99f, .06f, gd); for (int b = 0; b < 5; b++) u.R(.12f + b * .19f, .18f + s * .55f, .14f, .38f, (b + s) % 2 == 0 ? gd : GreyLt, .02f); } break;
            case "table": N(1.7f, 1.05f); u.R(0, .85f, 1.7f, .12f, g, .04f).R(.12f, 0, .1f, .85f, gd).R(1.48f, 0, .1f, .85f, gd); break;
            case "caketable": N(1.7f, 1.5f); u.R(0, .85f, 1.7f, .12f, g, .04f).R(.12f, 0, .1f, .85f, gd).R(1.48f, 0, .1f, .85f, gd).R(.5f, .97f, .7f, .28f, gl, .08f).R(.6f, 1.25f, .5f, .18f, g, .08f); break;
            case "fridge": N(1.05f, 2.2f); u.R(0, 0, 1.05f, 2.2f, g, .08f).R(0, 1.2f, 1.05f, .04f, gd).R(.86f, 1.4f, .08f, .45f, gd, .03f).R(.86f, .5f, .08f, .4f, gd, .03f); break;
            case "stove": N(1.2f, 1.35f); u.R(0, 0, 1.2f, .95f, g, .06f).C(.35f, 1.15f, .16f, gd).C(.85f, 1.15f, .16f, gd).C(.35f, 1.15f, .08f, GreyDk).C(.85f, 1.15f, .08f, GreyDk).R(.15f, .2f, .9f, .5f, gd, .04f); break;
            case "cupboard": N(1.05f, .85f, 1.7f); u.R(0, 0, 1.05f, .85f, g, .04f).R(.08f, .08f, .42f, .7f, gd, .03f).R(.55f, .08f, .42f, .7f, gd, .03f); break;
            case "cabinet": N(.85f, .95f, 1.55f); u.R(0, 0, .85f, .95f, g, .04f).R(.08f, .08f, .69f, .8f, gd, .03f); break;
            case "lamp": N(.55f, 2.0f); u.C(.27f, .06f, .2f, gd).R(.22f, .06f, .1f, 1.4f, g).R(.08f, 1.46f, .4f, .4f, gl, .04f); break;
            case "wardrobe": N(1.4f, 2.5f); u.R(0, 0, 1.4f, 2.5f, g, .04f).R(.68f, .1f, .04f, 2.3f, gd).R(.55f, 1.15f, .08f, .3f, gd, .03f).R(.77f, 1.15f, .08f, .3f, gd, .03f); break;
            case "picture": N(.85f, .7f, 1.7f); u.R(0, 0, .85f, .7f, g, .03f).R(.08f, .08f, .69f, .54f, gd, .02f); break;
            case "portrait": N(1.0f, 1.25f, 1.3f); u.R(0, 0, 1.0f, 1.25f, g, .04f).R(.1f, .1f, .8f, 1.05f, gd, .03f).C(.5f, .7f, .18f, gl); break;
            case "bed": N(2.5f, 1.15f); u.R(0, .15f, .1f, 1.0f, g).R(0, .95f, .55f, .08f, g).R(.05f, .2f, 2.4f, .22f, g, .04f).R(.15f, .4f, .7f, .16f, gl, .08f).R(.9f, .4f, 1.5f, .2f, g, .06f); break;
            case "coffin": N(2.3f, .85f); u.Pg(g, 0, .2f, .4f, 0, 2.1f, .05f, 2.3f, .35f, 2.1f, .7f, .4f, .75f).L(1.05f, .2f, 1.05f, .55f, .05f, gl).L(.9f, .38f, 1.2f, .38f, .05f, gl); break;
            case "nightstand": N(.7f, 1.1f); u.R(0, 0, .7f, .7f, g, .04f).R(.08f, .4f, .54f, .22f, gd, .03f).C(.35f, .95f, .12f, gl); break;
            case "drawer": N(.95f, .9f); u.R(0, 0, .95f, .9f, g, .04f).R(.08f, .48f, .79f, .32f, gd, .03f).R(.08f, .1f, .79f, .3f, gd, .03f); break;
            case "toybox": N(.95f, .8f); u.R(0, 0, .95f, .7f, g, .05f).R(0, .55f, .95f, .12f, gd, .04f); break;
            case "bathtub": N(2.2f, 1.0f); u.R(.08f, 0, .12f, .12f, gd).R(2.0f, 0, .12f, .12f, gd).R(0, .1f, 2.2f, .7f, g, .28f).R(1.95f, .75f, .08f, .25f, gl); break;
            case "toilet": N(.9f, 1.3f); u.R(.5f, .5f, .32f, .8f, g, .06f).E(.4f, .4f, .38f, .18f, g).R(.05f, .5f, .75f, .08f, gl, .04f); break;
            case "bathsink": N(1.0f, 2.2f); u.R(.4f, 0, .2f, .7f, g).E(.5f, .75f, .42f, .12f, g).R(.35f, .82f, .06f, .18f, gl).R(.1f, 1.15f, .8f, .9f, g, .04f).R(.18f, 1.23f, .64f, .74f, Win, .02f).R(.48f, 1.23f, .04f, .74f, g).R(.18f, 1.58f, .64f, .04f, g); break;
            case "magicmirror": N(1.05f, 2.3f); u.R(.15f, 0, .75f, .8f, g, .04f).E(.52f, 1.6f, .48f, .62f, g).E(.52f, 1.6f, .38f, .52f, Win); break;
            case "radio": N(.9f, 1.1f); u.R(.15f, 0, .6f, .4f, gd, .04f).R(0, .4f, .9f, .5f, g, .1f).C(.28f, .65f, .14f, gd).R(.5f, .52f, .3f, .22f, gd, .03f); break;
            case "boombox": N(1.2f, .9f); u.R(0, .1f, 1.2f, .65f, g, .1f).C(.28f, .42f, .2f, gd).C(.92f, .42f, .2f, gd).R(.5f, .32f, .2f, .2f, gd, .03f); break;
            case "phone": N(.75f, 1.15f); u.R(.1f, 0, .55f, .75f, g, .04f).R(.15f, .75f, .45f, .22f, gl, .06f).R(.08f, .93f, .6f, .1f, g, .04f); break;
            case "desk": N(1.9f, 1.5f); u.R(0, .7f, 1.9f, .1f, g, .04f).R(.1f, 0, .12f, .7f, gd).R(1.68f, 0, .12f, .7f, gd).R(.55f, .8f, .85f, .55f, g, .04f).R(.62f, .88f, .71f, .4f, Win, .02f); break;
            case "fishbucket": N(.8f, .9f); u.Pg(g, .1f, .65f, .7f, .65f, .62f, 0, .18f, 0).R(.05f, .6f, .7f, .1f, gl, .04f); break;
            case "rockpool": N(1.3f, .55f); u.E(.65f, .22f, .65f, .22f, gd).E(.65f, .25f, .45f, .12f, Win); break;
            case "lounger": N(2.3f, .9f); u.R(.15f, 0, .1f, .25f, gd).R(1.9f, 0, .1f, .25f, gd).R(0, .25f, 1.7f, .12f, g, .04f).Pg(g, 1.55f, .3f, 2.25f, .9f, 2.1f, .95f, 1.45f, .4f); break;
            case "cabana": N(1.5f, 2.5f); u.R(.15f, 0, .12f, 2.0f, g).R(1.23f, 0, .12f, 2.0f, g).Pg(gl, 0, 1.95f, 1.5f, 1.95f, .75f, 2.5f).R(.4f, 0, .7f, 1.7f, gd, .04f); break;
            case "tikibar": N(2.1f, 2.3f); u.R(0, 0, 2.1f, 1.0f, g, .04f).R(-.05f, 1.0f, 2.2f, .1f, gl, .03f).R(.1f, 1.1f, .1f, .85f, g).R(1.9f, 1.1f, .1f, .85f, g).Pg(g, 0, 1.9f, 2.1f, 1.9f, 1.05f, 2.3f); break;
            case "cooler": N(1.0f, .8f); u.R(0, 0, 1.0f, .6f, g, .08f).R(0, .55f, 1.0f, .16f, gl, .06f).R(.32f, .7f, .36f, .08f, gd, .03f); break;
            case "postcards": N(.7f, 1.6f); u.R(.3f, 0, .1f, 1.4f, g).R(.05f, .5f, .35f, .25f, gl, .02f).R(.3f, .85f, .35f, .25f, gd, .02f).R(.05f, 1.15f, .35f, .25f, gl, .02f); break;
            case "poolside": N(2.4f, .4f); u.R(0, 0, 2.4f, .22f, g, .04f).R(.2f, .05f, 2.0f, .12f, Win, .04f); break;
            case "shower": N(.85f, 2.4f); u.R(.1f, 0, .65f, .08f, g).R(.38f, 0, .1f, 2.15f, g).L(.43f, 2.15f, .15f, 2.15f, .08f, g).E(.12f, 2.08f, .16f, .06f, g); break;
            case "telescope": N(1.3f, 1.7f); u.L(.65f, 0, .35f, .9f, .07f, g).L(.65f, 0, .95f, .9f, .07f, g).L(.25f, .9f, 1.2f, 1.5f, .22f, gl); break;
            case "hammock": N(2.4f, 1.5f); u.R(0, 0, .12f, 1.5f, g).R(2.28f, 0, .12f, 1.5f, g).Pg(gl, .1f, 1.2f, 2.3f, 1.2f, 1.9f, .5f, 1.2f, .4f, .5f, .5f); break;
            case "jacuzzi": N(2.2f, .85f); u.R(0, 0, 2.2f, .7f, g, .2f).R(.12f, .4f, 1.96f, .22f, Win, .1f); break;
            case "bbq": N(1.2f, 1.4f); u.L(.25f, 0, .4f, .55f, .08f, gd).L(1.0f, 0, .85f, .55f, .08f, gd).E(.62f, .8f, .5f, .25f, g).R(.12f, .8f, 1.0f, .1f, gl); break;
            case "crate": N(1.0f, .9f); u.R(0, 0, 1.0f, .85f, g, .03f).R(0, .38f, 1.0f, .08f, gd); break;
            case "minibar": N(.95f, 1.15f); u.R(0, 0, .95f, .95f, g, .06f).R(.1f, .1f, .75f, .75f, gd, .04f).R(0, .95f, .95f, .08f, gl); break;
            case "armor": N(1.05f, 2.45f); u.R(.28f, 0, .16f, .9f, g, .05f).R(.62f, 0, .16f, .9f, g, .05f).R(.22f, .85f, .62f, .85f, g, .16f).C(.52f, 1.95f, .26f, g).R(.05f, .4f, .1f, 1.7f, gl); break;
            case "throne": N(1.5f, 2.2f); u.R(.15f, 0, .12f, .4f, gd).R(1.23f, 0, .12f, .4f, gd).R(.1f, .4f, 1.3f, .28f, g, .06f).R(.2f, .68f, 1.1f, 1.2f, g, .08f).R(.35f, .8f, .8f, .85f, gd, .06f); break;
            case "fireplace": N(1.9f, 2.0f); u.R(0, 0, 1.9f, 1.55f, g, .04f).R(.3f, 0, 1.3f, 1.05f, Ink, .4f).R(-.08f, 1.5f, 2.06f, .14f, gl, .03f); break;
            case "organ": N(2.2f, 2.4f); u.R(0, 0, 2.2f, .9f, g, .04f); for (int i = 0; i < 7; i++) u.R(.15f + i * .28f, .9f, .18f, .7f + Mathf.Abs(3 - i) * .2f, gl, .08f); u.R(.1f, .7f, 2.0f, .12f, GreyLt); break;
            case "cauldron": N(1.45f, 1.25f); u.E(.72f, .5f, .68f, .48f, g).E(.72f, .9f, .6f, .12f, gd); break;
            case "chest": N(1.15f, .8f); u.R(0, 0, 1.15f, .55f, g, .04f).R(0, .48f, 1.15f, .28f, gl, .12f).R(.48f, .38f, .2f, .18f, gd, .04f); break;
            case "grandclock": N(.9f, 2.6f); u.R(.12f, 0, .66f, 1.95f, g, .04f).R(.22f, .25f, .46f, 1.2f, gd, .03f).R(0, 1.9f, .9f, .7f, g, .1f).C(.45f, 2.25f, .26f, gl).C(.45f, 2.25f, .2f, gd); break;
            case "candelabra": N(.9f, 2.0f); u.C(.45f, .06f, .22f, g).R(.4f, .06f, .1f, 1.3f, g).L(.1f, 1.3f, .8f, 1.3f, .08f, g); for (int i = 0; i < 3; i++) u.R(.08f + i * .32f, 1.3f, .1f, .35f, gl); break;
            case "potiontable": N(1.7f, 1.35f); u.R(0, .7f, 1.7f, .1f, g, .04f).R(.12f, 0, .1f, .7f, gd).R(1.48f, 0, .1f, .7f, gd).C(.4f, 1.0f, .14f, gl).C(.85f, .95f, .12f, gd).R(1.15f, .8f, .28f, .4f, gl, .05f); break;
            case "perch": N(.8f, 1.8f); u.C(.4f, .06f, .22f, gd).R(.35f, .06f, .1f, 1.4f, g).R(.1f, 1.4f, .6f, .08f, g, .04f); break;
            default: N(1, 1); u.R(0, 0, 1, 1, g, .08f); break;
        }
        if (kind != "rug" && kind != "stairspot") u.p.Shade(.10f, -.22f);
        pa = new PropArt { w = w, h = h, y = y, sprite = u.Done("prop_" + kind) };
        props[kind] = pa; return pa;
    }

    // ---------------------------------------------------------------- faceless stick figures (same head for both moods; emotion is pose-only)
    public class Rig { public Sprite head, headAngry, body, arm, forearm, leg, shin; public float scale; }
    static Rig player, neigh;
    public static Rig Player { get { if (player == null) player = MakeStick(); return player; } }
    public static Rig Neighbour { get { if (neigh == null) neigh = MakeStick(); return neigh; } }

    static Sprite Limb(string key, float len, float th, float foot = 0)
    {
        float w = Mathf.Max(th, foot) + .12f;
        var u = new U(w, len + th * .15f, 4);
        float cx = w / 2;
        u.R(cx - th / 2, 0, th, len, Stick, th / 2);
        u.C(cx, 0, th / 2, Stick);
        u.C(cx, len, th / 2 * 1.15f, Stick); // joint at the pivot (shoulder/hip/elbow/knee)
        if (foot > 0) u.R(cx - th * .15f, 0, foot, th * .55f, Stick, th * .25f);
        return u.Done(key, .5f, len);
    }
    static Rig MakeStick()
    {
        var r = new Rig { scale = 1 };
        float d = StickHeadR * 2;
        var u = new U(d, d, 3); u.C(StickHeadR, StickHeadR, StickHeadR, Stick); r.head = r.headAngry = u.Done("stk_head", .5f, 0);
        u = new U(StickThick * 1.15f, StickBody, 3); u.R(0, 0, StickThick * 1.15f, StickBody, Stick, StickThick * .55f); r.body = u.Done("stk_body", .5f, 0);
        r.arm = Limb("stk_arm", StickUArm, StickThick);
        r.forearm = Limb("stk_farm", StickFArm, StickThick * .95f);
        r.leg = Limb("stk_leg", StickULeg, StickThick * 1.05f);
        r.shin = Limb("stk_shin", StickShin, StickThick * 1.05f, StickThick * 1.35f);
        return r;
    }

    public static Sprite Pet(string kind, bool loud)
    {
        string key = "pet_" + kind + (loud ? "1" : "0"); if (Paint.Has(key)) return Paint.Get(key);
        U u; Color w = Stick, g = GreyLt;
        switch (kind)
        {
            case "dog": u = new U(1.3f, .75f); u.E(.7f, .28f, .42f, .2f, w).C(1.05f, .42f, .2f, w).R(.35f, 0, .08f, .2f, w, .04f).R(.55f, 0, .08f, .2f, w, .04f).R(.8f, 0, .08f, .2f, w, .04f).R(.98f, 0, .08f, .2f, w, .04f).L(.3f, .32f, .08f, loud ? .7f : .5f, .07f, w); if (loud) u.C(1.18f, .32f, .05f, g); break;
            case "parrot": u = new U(.55f, .85f); u.E(.28f, .38f, .16f, .26f, w).C(.3f, .68f, .14f, w).Pg(g, .42f, .7f, .55f, .64f, .42f, .6f); if (loud) u.Pg(g, .44f, .64f, .55f, .62f, .44f, .6f); break;
            case "gull": u = new U(.95f, .65f); u.E(.4f, .28f, .26f, .14f, w).C(.68f, .4f, .12f, w).Pg(g, .76f, .42f, .95f, .38f, .76f, .36f).L(.32f, .14f, .32f, 0, .04f, g).L(.48f, .14f, .48f, 0, .04f, g); if (loud) u.L(.2f, .35f, .05f, .6f, .06f, w); break;
            case "bat": u = new U(1.1f, .65f); u.E(.55f, .32f, .12f, .14f, g).Pg(g, .45f, .35f, 0, loud ? .6f : .25f, .2f, .22f).Pg(g, .65f, .35f, 1.1f, loud ? .6f : .25f, .9f, .22f); break;
            default: u = new U(.95f, .65f); u.E(.4f, .22f, .28f, .16f, g).C(.72f, .38f, .16f, g).L(.12f, .22f, 0, loud ? .58f : .35f, .06f, g); break;
        }
        return u.Done(key);
    }

    public static Sprite Item(string id)
    {
        string key = "item_" + id; if (Paint.Has(key)) return Paint.Get(key);
        var u = new U(1.15f, 1.15f, 3); Color r = Red;
        switch (id)
        {
            case "banana": u.Pg(r, .15f, .7f, .35f, .3f, .7f, .15f, 1.05f, .3f, .7f, .32f, .4f, .5f, .3f, .8f).C(.2f, .78f, .06f, r); break;
            case "whoopee": u.E(.58f, .48f, .46f, .28f, r).R(.48f, .7f, .2f, .22f, r, .05f); break;
            case "hotsauce": u.R(.42f, .1f, .32f, .65f, r, .12f).R(.5f, .75f, .16f, .22f, r, .03f); break;
            case "ice": u.R(.2f, .2f, .4f, .4f, r, .06f).R(.5f, .35f, .4f, .4f, r, .06f); break;
            case "itch": u.R(.38f, .12f, .42f, .7f, r, .1f).R(.46f, .82f, .26f, .12f, r, .03f); break;
            case "pepper": u.R(.42f, .12f, .32f, .6f, r, .14f).E(.58f, .82f, .18f, .14f, r); break;
            case "glue": u.R(.35f, .12f, .45f, .55f, r, .1f).Pg(r, .45f, .67f, .7f, .67f, .58f, 1.0f); break;
            case "marbles": u.C(.4f, .4f, .2f, r).C(.75f, .45f, .18f, r).C(.55f, .75f, .18f, r); break;
            case "candles": u.R(.28f, .12f, .12f, .6f, r).R(.52f, .12f, .12f, .7f, r).R(.76f, .12f, .12f, .55f, r); break;
            case "spider": u.C(.58f, .48f, .18f, r).C(.58f, .72f, .1f, r); for (int i = 0; i < 4; i++) { u.L(.58f, .48f, .12f, .2f + i * .18f, .04f, r).L(.58f, .48f, 1.04f, .2f + i * .18f, .04f, r); } break;
            case "soap": u.R(.22f, .32f, .72f, .42f, r, .16f); break;
            case "marker": u.L(.2f, .2f, .95f, .95f, .18f, r); break;
            case "sardines": u.R(.12f, .3f, .92f, .5f, r, .12f); break;
            case "chili": u.Pg(r, .25f, .85f, .5f, .3f, .9f, .12f, .5f, .45f, .4f, .9f); break;
            case "ink": u.R(.32f, .12f, .52f, .5f, r, .14f).R(.46f, .62f, .24f, .18f, r, .03f); break;
            case "bubbles": u.C(.5f, .4f, .22f, r).C(.75f, .7f, .16f, r).C(.3f, .75f, .12f, r); break;
            case "crab": u.E(.58f, .42f, .32f, .2f, r).C(.25f, .7f, .12f, r).C(.9f, .7f, .12f, r); break;
            case "fireworks": u.R(.48f, .12f, .2f, .65f, r, .05f).Pg(r, .4f, .77f, .76f, .77f, .58f, 1.05f); break;
            case "sheet": u.Pg(r, .2f, .12f, .25f, .65f, .58f, 1.0f, .92f, .65f, .98f, .12f); break;
            case "frog": u.E(.58f, .38f, .35f, .24f, r).C(.38f, .65f, .12f, r).C(.78f, .65f, .12f, r); break;
            case "slime": u.Pg(r, .12f, .2f, 1.05f, .2f, .95f, .5f, .7f, .45f, .7f, .8f, .5f, .5f, .35f, .85f); break;
            default: u.C(.58f, .58f, .35f, r); break;
        }
        return u.Done(key, .5f, .5f);
    }

    public static Sprite Circle => P1("circle", p => p.Circle(32, 32, 30, Color.white), 64);
    public static Sprite Glow { get { if (Paint.Has("glow")) return Paint.Get("glow"); var p = new Paint(64, 64); for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f; float a = Mathf.Clamp01(1 - d); p.Rect(x, y, 1, 1, new Color(1, 1, 1, a * a)); } return p.Done("glow", new Vector2(.5f, .5f), 64); } }
    public static Sprite Star => P1("star", p => { var a = new float[20]; for (int i = 0; i < 10; i++) { float r = i % 2 == 0 ? 30 : 13, t = Mathf.PI / 2 + i * Mathf.PI / 5; a[i * 2] = 32 + Mathf.Cos(t) * r; a[i * 2 + 1] = 32 + Mathf.Sin(t) * r; } p.Poly(Color.white, a); }, 64);
    public static Sprite Puff => P1("puff", p => { p.Circle(32, 26, 16, Color.white).Circle(18, 34, 12, Color.white).Circle(46, 34, 12, Color.white).Circle(32, 42, 13, Color.white); }, 64);
    public static Sprite Drop => P1("drop", p => { p.Circle(32, 24, 14, Color.white).Poly(Color.white, 20, 30, 44, 30, 32, 58); }, 64);
    public static Sprite White => P1("white", p => p.Rect(0, 0, 8, 8, Color.white), 8, 8);
    public static Sprite Bubble => P1("bubble", p => { p.Rect(8, 16, 80, 64, Color.white, 14); p.Poly(Color.white, 36, 16, 52, 16, 40, 4); }, 96, 96);
    public static Sprite Ring => P1("ring", p => { p.Circle(64, 64, 58, Color.white); p.Circle(64, 64, 46, Color.clear); }, 128, 128);
    public static Sprite Bang => P1("bang", p => { p.Rect(26, 40, 20, 70, Color.white, 8); p.Circle(36, 18, 12, Color.white); }, 72, 128);
    // Straight tapered stroke, pivot at the inner (thick) end, used as radiating impact lines.
    public static Sprite Streak
    {
        get
        {
            if (Paint.Has("streak")) return Paint.Get("streak");
            var p = new Paint(14, 48);
            p.Poly(Color.white, 7 - 3.2f, 2, 7 + 3.2f, 2, 7 + 0.7f, 46, 7 - 0.7f, 46);
            return p.Done("streak", new Vector2(.5f, 0.02f), 64);
        }
    }
    public static Sprite Impact
    {
        get
        {
            if (Paint.Has("impact")) return Paint.Get("impact");
            var p = new Paint(128, 128);
            for (int i = 0; i < 10; i++)
            {
                float a = i * 36f * Mathf.Deg2Rad, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                p.Line(64 + ca * 18, 64 + sa * 18, 64 + ca * 60, 64 + sa * 60, i % 2 == 0 ? 7 : 4, Color.white);
            }
            return p.Done("impact", new Vector2(.5f, .5f), 128);
        }
    }
    static Sprite P1(string key, Action<Paint> f, int w, int h = -1)
    {
        if (Paint.Has(key)) return Paint.Get(key); var p = new Paint(w, h < 0 ? w : h); f(p); return p.Done(key, new Vector2(.5f, .5f), w);
    }
    public static Sprite Panel(int r = 18)
    {
        string k = "panel" + r; if (Paint.Has(k)) return Paint.Get(k);
        int n = r * 2 + 8; var p = new Paint(n, n); p.Rect(0, 0, n, n, Color.white, r);
        return p.Done(k, new Vector2(.5f, .5f), 100, false, new Vector4(r + 2, r + 2, r + 2, r + 2));
    }

    public static Sprite Room(int season, string style, string key)
    {
        if (Paint.Has(key)) return Paint.Get(key);
        float w = RoomW, h = FloorH; var u = new U(w, h, 0); u.p = new Paint(Mathf.CeilToInt(w * 40), Mathf.CeilToInt(h * 40)); u.k = 40; u.ox = u.oy = 0;
        var p = u.p; int W = p.W, Hh = p.H;
        bool outdoor = style == "beach" || style == "pool" || style == "balcony";
        // No wall fill and no floor slab — the world draws a thin floor line on near-black.
        if (!outdoor)
        {
            float ww = 78, wh = 72, wx = W * .58f, wy = Hh * .38f;
            p.Rect(wx - 4, wy - 4, ww + 8, wh + 8, Grey, 2);          // grey frame
            for (int yy = (int)wy; yy < (int)(wy + wh); yy++) for (int xx = (int)wx; xx < (int)(wx + ww); xx++) p.Set(xx, yy, Color.clear);
            p.Rect(wx, wy, ww, wh, Paint.A(Win, .30f), 1);            // tinted glass: the parallax city shows through
            p.Poly(Paint.A(Color.white, .045f), wx + 8, wy, wx + 30, wy, wx + 58, wy + wh, wx + 36, wy + wh);   // sheen
            p.Rect(wx + ww / 2 - 2.5f, wy, 5, wh, Grey);
            p.Rect(wx, wy + wh / 2 - 2.5f, ww, 5, Grey);
            p.Rect(wx - 8, wy - 9, ww + 16, 5, GreyLt, 2);            // sill
        }
        else if (style == "balcony")
        {
            for (int x = 8; x < W; x += 22) p.Rect(x, 8, 4, 36, Grey);
            p.Rect(0, 40, W, 5, Grey, 2);
        }
        else if (style == "pool")
        {
            p.Rect(8, 8, 5, Hh - 40, Grey);
            p.Rect(W - 14, 8, 5, Hh - 40, Grey);
        }
        return p.Done(key, Vector2.zero, 40);
    }

    public static Sprite SkyGradient(int season)
    {
        string key = "sky" + season; if (Paint.Has(key)) return Paint.Get(key);
        var p = new Paint(4, 128);
        Color a = SeasonDark[season], b = season == 1 ? H("101418") : season == 2 ? H("14101a") : H("121214");
        p.VGrad(0, 0, 4, 128, a, b); return p.Done(key, new Vector2(.5f, .5f), 4);
    }
    public static Sprite Skyline(int season)
    {
        string key = "skyline" + season; if (Paint.Has(key)) return Paint.Get(key);
        var p = new Paint(512, 96); Color c = season == 1 ? H("1a2224") : season == 2 ? H("1c1824") : H("1a1a1e");
        int[] hs = { 40, 70, 55, 88, 48, 75, 62, 90, 44, 80, 58, 72, 50, 85, 60, 78 };
        int x = 0;
        for (int i = 0; i < hs.Length; i++) { int ww = 24 + (i * 7) % 18; p.Rect(x, 0, ww - 2, hs[i], c); if (i % 3 == 0) p.Rect(x + 4, hs[i] - 6, ww - 10, 6, c); x += ww; }
        return p.Done(key, new Vector2(.5f, 0), 48);
    }
    // ---------------------------------------------------------------- lighting / depth sprites
    static Color[] SkyTop = { H("080c18"), H("08121a"), H("0d0914") }, SkyLow = { H("1c2742"), H("1b3438"), H("2a1d3a") };
    public static Sprite NightSky(int s)
    {
        string k = "nightsky" + s; if (Paint.Has(k)) return Paint.Get(k);
        var p = new Paint(4, 96); p.VGrad(0, 0, 4, 96, SkyLow[s], SkyTop[s]);
        return p.Done(k, new Vector2(.5f, .5f), 4);
    }
    public static Sprite Moon => P1("moon", p =>
    {
        for (int y = 0; y < 96; y++) for (int x = 0; x < 96; x++)
        {
            float d = new Vector2(x - 47.5f, y - 47.5f).magnitude;
            float halo = Mathf.Clamp01(1 - d / 47f); p.Set(x, y, new Color(.85f, .88f, .95f, halo * halo * .28f));
        }
        p.Circle(48, 48, 15, H("dfe2ea"));
        p.Circle(43, 52, 4, Paint.A(H("c4c8d2"), .8f)).Circle(53, 43, 3, Paint.A(H("c4c8d2"), .7f));
    }, 96);
    public static Sprite NightCity(int s)
    {
        string k = "nightcity" + s; if (Paint.Has(k)) return Paint.Get(k);
        var p = new Paint(1024, 384); var rnd = new System.Random(7 + s);
        Color far = Color.Lerp(SkyLow[s], SkyTop[s], .55f), near = Color.Lerp(SkyTop[s], Color.black, .25f);
        Color lit = Paint.A(H("d9cfa6"), .55f);
        for (int layer = 0; layer < 2; layer++)
        {
            int x = layer == 0 ? -20 : 0;
            while (x < 1024)
            {
                int bw = rnd.Next(44, 120), bh = layer == 0 ? rnd.Next(110, 260) : rnd.Next(50, 170);
                if (layer == 0 && rnd.NextDouble() < .18) bh = rnd.Next(280, 360);
                var c = layer == 0 ? far : near;
                p.Rect(x, 0, bw - 3, bh, c);
                if (layer == 0 && rnd.NextDouble() < .3) p.Rect(x + bw / 2 - 2, bh, 4, 18, c);
                for (int wy = 14; wy < bh - 10; wy += 15) for (int wx = x + 8; wx < x + bw - 12; wx += 12)
                    if (rnd.NextDouble() < (layer == 0 ? .10 : .16)) p.Rect(wx, wy, 5, 7, layer == 0 ? Paint.A(lit, .3f) : lit);
                x += bw + rnd.Next(0, 10);
            }
        }
        return p.Done(k, new Vector2(0, 0), 64);
    }
    public static Sprite FadeDown => P1("fadedown", p => { for (int y = 0; y < 64; y++) { float a = y / 63f; a = a * a; for (int x = 0; x < 64; x++) p.Set(x, y, new Color(1, 1, 1, a)); } }, 64);
    public static Sprite FadeUp => P1("fadeup", p => { for (int y = 0; y < 64; y++) { float a = 1 - y / 63f; a = a * a; for (int x = 0; x < 64; x++) p.Set(x, y, new Color(1, 1, 1, a)); } }, 64);
    // Light cone from a pendant lamp: narrow at the shade, wide on the floor, soft edges.
    public static Sprite LightCone
    {
        get
        {
            if (Paint.Has("lightcone")) return Paint.Get("lightcone");
            const float k = 40f, top = .45f, bot = 3.4f, hh = 3.5f; int W = (int)(bot * k) + 8, Hh = (int)(hh * k);
            var p = new Paint(W, Hh);
            for (int y = 0; y < Hh; y++)
            {
                float v = 1 - y / (float)(Hh - 1);                 // 0 at the lamp, 1 on the floor
                float half = Mathf.Lerp(top, bot, v) * .5f * k, cx = W * .5f;
                for (int x = 0; x < W; x++)
                {
                    float e = Mathf.Clamp01((half - Mathf.Abs(x + .5f - cx)) / (.35f * k * (.3f + v)));
                    float a = e * e * (3 - 2 * e) * (1 - .55f * v);
                    if (a > 0) p.Set(x, y, new Color(1, 1, 1, a));
                }
            }
            return p.Done("lightcone", new Vector2(.5f, 1f), k);
        }
    }
    // Moonlight falling from a window onto the floor (slants down-left).
    public static Sprite MoonBeam
    {
        get
        {
            if (Paint.Has("moonbeam")) return Paint.Get("moonbeam");
            const float k = 40f, ww = 1.95f, hh = 1.75f, slant = 1.25f, grow = .35f;
            int W = (int)((ww + slant + grow * 2 + .4f) * k), Hh = (int)(hh * k);
            float ox = (slant + grow + .2f) * k;                       // pixel x of the window's left edge at the top
            var p = new Paint(W, Hh);
            for (int y = 0; y < Hh; y++)
            {
                float v = 1 - y / (float)(Hh - 1);
                float l = ox - (slant * v + grow * v) * k, r = ox + ww * k - slant * v * k + grow * v * k;
                for (int x = 0; x < W; x++)
                {
                    float px = x + .5f, edge = Mathf.Min(px - l, r - px) / (.25f * k);
                    float e = Mathf.Clamp01(edge);
                    float a = e * e * (3 - 2 * e) * (1 - .6f * v);
                    if (a > 0) p.Set(x, y, new Color(1, 1, 1, a));
                }
            }
            return p.Done("moonbeam", new Vector2((ox + ww * k * .5f) / W, 1f), k);
        }
    }
    public static Sprite LampShade
    {
        get
        {
            if (Paint.Has("lampshade")) return Paint.Get("lampshade");
            var u = new U(.62f, .32f, 3);
            u.Pg(H("4c4c52"), .02f, .02f, .60f, .02f, .44f, .26f, .18f, .26f).R(.24f, .24f, .14f, .07f, H("3e3e44"), .02f).R(0, 0, .62f, .04f, H("6a6a70"), .02f);
            u.p.Shade(.12f, -.1f);
            return u.Done("lampshade", .5f, 0);
        }
    }
    public static Sprite Vignette => P1("vignette", p =>
    {
        for (int y = 0; y < 256; y++) for (int x = 0; x < 256; x++)
        {
            float dx = (x - 127.5f) / 127.5f, dy = (y - 127.5f) / 127.5f; float r = Mathf.Sqrt(dx * dx * .85f + dy * dy * 1.1f);
            float a = Mathf.Clamp01((r - .55f) / .75f); a = a * a * (3 - 2 * a);
            p.Set(x, y, new Color(0, 0, 0, a * .62f));
        }
    }, 256);

    public static Sprite MenuHero()
    {
        if (Paint.Has("menuhero")) return Paint.Get("menuhero");
        var u = new U(6.4f, 6.2f, 6);
        // grey house
        u.R(2.15f, .6f, 3.9f, 3.4f, Grey, .02f);
        u.Pg(Grey, 1.85f, 4.0f, 6.25f, 4.0f, 4.1f, 5.55f);
        // lit window + neighbour silhouette (pale light, not a second accent colour)
        u.R(4.15f, 1.7f, 1.45f, 1.55f, H("d8d2b8"), .02f);
        u.R(4.85f, 1.7f, .08f, 1.55f, Grey).R(4.15f, 2.42f, 1.45f, .08f, Grey);
        // Neighbour in the window: thin stroke + separate round head, short neck.
        u.C(4.88f, 2.62f, .18f, Stick);
        u.L(4.88f, 2.42f, 4.88f, 1.78f, .09f, Stick);
        // stick man with red bucket, walking left of the house
        float x = 1.15f, fy = .6f;
        u.C(x, fy + 1.92f, .22f, Stick);                         // head
        u.L(x, fy + 1.68f, x, fy + 1.00f, .10f, Stick);          // neck + torso (same thickness)
        u.L(x, fy + 1.55f, x - .55f, fy + .95f, .10f, Stick);     // back arm
        u.L(x, fy + 1.55f, x + .42f, fy + 1.08f, .10f, Stick);    // front arm
        u.L(x, fy + 1.00f, x - .22f, fy, .10f, Stick);            // back leg
        u.L(x, fy + 1.00f, x + .30f, fy, .10f, Stick);            // front leg
        u.C(x - .55f, fy + .95f, .06f, Stick);
        u.C(x - .55f, fy + .55f, .2f, Red); u.R(x - .7f, fy + .55f, .3f, .38f, Red, .04f); // bucket
        u.L(x - .7f, fy + .88f, x - .4f, fy + .88f, .05f, Red);
        return u.Done("menuhero", .5f, 0);
    }

    // Tight vertical banana used as the "O" in the title PRANK NEXT DOOR.
    public static Sprite LogoBanana()
    {
        if (Paint.Has("logobanana")) return Paint.Get("logobanana");
        var u = new U(.7f, 1.25f, 2);
        Color r = Red;
        u.Pg(r, .22f, .12f, .48f, .1f, .58f, .4f, .55f, .85f, .4f, 1.12f, .26f, 1.02f, .2f, .7f, .18f, .35f);
        u.C(.28f, 1.08f, .08f, r);
        return u.Done("logobanana", .5f, .5f);
    }
}

public static class Icons
{
    public static Sprite Get(string name)
    {
        string key = "icon_" + name; if (Paint.Has(key)) return Paint.Get(key);
        var u = new Art.U(.55f, .55f, 3);
        Color bg = name == "armed" || name == "exit" || name == "wrench" || name == "lure" ? Art.Red : name == "exitno" ? Art.GreyDk : name == "hide" ? Art.Grey : Art.GreyLt;
        u.C(.27f, .27f, .27f, bg);
        var ink = name == "hide" || name == "exitno" ? Art.Stick : Color.white;
        switch (name)
        {
            case "armed": u.L(.14f, .27f, .24f, .16f, .06f, Color.white).L(.24f, .16f, .42f, .38f, .06f, Color.white); break;
            case "exit": case "exitno": u.R(.12f, .12f, .18f, .3f, ink, .02f).Pg(Color.white, .28f, .16f, .28f, .38f, .46f, .27f); break;
            case "lure": u.C(.2f, .16f, .06f, Color.white).C(.38f, .2f, .06f, Color.white).L(.26f, .16f, .26f, .42f, .04f, Color.white).L(.44f, .2f, .44f, .44f, .04f, Color.white); break;
            case "hide": u.E(.27f, .27f, .16f, .1f, ink).C(.27f, .27f, .05f, Art.Ink); break;
            case "wrench": u.L(.16f, .16f, .36f, .36f, .07f, Color.white).C(.4f, .4f, .08f, Color.white); break;
            case "hand": u.C(.27f, .24f, .12f, Art.Stick); break;
        }
        return u.Done(key, .5f, .27f);
    }
    public static Sprite Stairs(float run, float rise, int season)
    {
        string key = "stairs" + season + "_" + run; if (Paint.Has(key)) return Paint.Get(key);
        var u = new Art.U(run + .4f, rise + .15f, 2); Color c = Art.Grey, c2 = Art.GreyDk;
        int n = 10; float sw = run / n, sh = rise / n;
        u.Pg(c2, 0, 0, run, rise - sh, run, rise - sh - .2f, .4f, 0);
        for (int i = 0; i < n; i++) u.R(i * sw, i * sh, sw + .02f, sh, c);
        return u.Done(key, 0, 0);
    }
}
