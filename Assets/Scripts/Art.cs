using System;
using System.Collections.Generic;
using UnityEngine;

// All game art, drawn procedurally at runtime with Paint. Original designs only.
public static class Art
{
    public const float PPU = 48f;           // sprite pixels per world unit
    public const float RoomW = 7f, FloorH = 4.6f, Slab = .35f;
    static Material _mat; public static Material Mat { get { if (_mat == null) _mat = new Material(Shader.Find("Sprites/Default")); return _mat; } }
    static Font _font; public static Font Font { get { if (_font == null) _font = Resources.Load<Font>("Fredoka"); if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); return _font; } }
    static Color H(string h) => Paint.Hex(h);

    // ---------------------------------------------------------------- palette
    public static readonly Color Ink = H("2a1d2e"), Cream = H("fff4dc"), Red = H("ff4f5e"), Orange = H("ff9f43"), Yellow = H("ffd34e"),
        Green = H("4cd187"), Teal = H("2ec4b6"), Blue = H("4d96ff"), Purple = H("9b5de5"), Pink = H("ff7eb6"), Wood = H("a8693f"), WoodDk = H("774427"),
        Steel = H("c9d3dd"), Skin = H("ffcf9e"), Skin2 = H("f2b27e"), OnAir = H("ff3348");
    public static readonly Color[] SeasonCol = { H("ff9f43"), H("2ec4b6"), H("9b5de5") };
    public static readonly Color[] SeasonDark = { H("3b2140"), H("123a52"), H("1c1233") };

    // Small wrapper so prop drawing code can think in world units.
    public class U
    {
        public Paint p; public float k, ox, oy;
        public U(float w, float h, float pad = 4) { k = PPU; ox = oy = pad; p = new Paint(Mathf.CeilToInt(w * k + pad * 2), Mathf.CeilToInt(h * k + pad * 2)); }
        public U R(float x, float y, float w, float h, Color c, float r = 0) { p.Rect(ox + x * k, oy + y * k, w * k, h * k, c, r * k); return this; }
        public U C(float x, float y, float r, Color c) { p.Circle(ox + x * k, oy + y * k, r * k, c); return this; }
        public U E(float x, float y, float rx, float ry, Color c) { p.Ellipse(ox + x * k, oy + y * k, rx * k, ry * k, c); return this; }
        public U L(float x0, float y0, float x1, float y1, float th, Color c) { p.Line(ox + x0 * k, oy + y0 * k, ox + x1 * k, oy + y1 * k, th * k, c); return this; }
        public U Pg(Color c, params float[] xy) { var a = new float[xy.Length]; for (int i = 0; i < xy.Length; i++) a[i] = (i % 2 == 0 ? ox : oy) + xy[i] * k; p.Poly(c, a); return this; }
        public Sprite Done(string key, float pivotX = .5f, float pivotYUnits = 0) { p.Outline(2.2f, Ink); return p.Done(key, new Vector2(pivotX, (oy + pivotYUnits * k) / p.H), PPU); }
    }

    // ---------------------------------------------------------------- props
    public class PropArt { public Sprite sprite; public float w, h, y; }
    static readonly Dictionary<string, PropArt> props = new Dictionary<string, PropArt>();
    public static float PropY(string kind) => Prop(kind).y;

    public static PropArt Prop(string kind)
    {
        if (props.TryGetValue(kind, out var pa)) return pa;
        float w = 1.4f, h = 1.4f, y = 0; U u = null;
        Color wd = Wood, wdd = WoodDk;
        void N(float W, float Hh, float Y = 0) { w = W; h = Hh; y = Y; u = new U(W, Hh); }
        switch (kind)
        {
            case "door": N(1.3f, 2.7f); u.R(0, 0, 1.3f, 2.7f, wdd, .08f).R(.12f, 0, 1.06f, 2.55f, H("c0392b"), .05f).R(.25f, 1.45f, .8f, .9f, Paint.Dk(H("c0392b"), .15f), .06f).R(.25f, .25f, .8f, .95f, Paint.Dk(H("c0392b"), .15f), .06f).C(1.0f, 1.3f, .07f, Yellow).R(.45f, 1.9f, .4f, .12f, Yellow, .04f); break;
            case "gate": N(1.2f, 2.0f); for (int i = 0; i < 5; i++) u.R(.05f + i * .25f, 0, .14f, 1.8f + (i % 2) * .15f, H("f1e3c6"), .05f); u.R(0, .5f, 1.2f, .14f, H("e0cfa8")).R(0, 1.3f, 1.2f, .14f, H("e0cfa8")); break;
            case "bigdoor": N(1.6f, 3.0f); u.Pg(wdd, 0, 0, 1.6f, 0, 1.6f, 2.2f, .8f, 3.0f, 0, 2.2f).Pg(H("5b3a29"), .12f, 0, 1.48f, 0, 1.48f, 2.15f, .8f, 2.85f, .12f, 2.15f).L(.8f, 0, .8f, 2.85f, .05f, wdd).C(.6f, 1.3f, .09f, Yellow).C(1.0f, 1.3f, .09f, Yellow); for (int i = 0; i < 3; i++) u.R(.12f, .4f + i * .8f, 1.36f, .07f, H("3a2a2a")); break;
            case "rug": N(2.2f, .14f); u.E(1.1f, .07f, 1.1f, .09f, H("c0507a")).E(1.1f, .07f, .8f, .06f, H("e8a33d")); break;
            case "stairspot": N(.2f, .2f); u.p = new Paint(4, 4); break;
            case "coatrack": N(1.0f, 2.4f); u.R(.44f, 0, .12f, 2.2f, wdd).E(.5f, .05f, .4f, .06f, wdd).E(.3f, 1.6f, .32f, .55f, H("5e7d6e")).E(.72f, 1.55f, .3f, .5f, H("8b5e83")).C(.5f, 2.25f, .2f, H("3d4e7a")).R(.28f, 2.2f, .44f, .08f, H("3d4e7a")); break;
            case "tv": N(1.4f, 1.6f); u.R(.1f, 0, 1.2f, .7f, wd, .06f).R(.2f, .7f, 1.0f, .1f, wdd).R(.05f, .78f, 1.3f, .82f, H("3a3a4a"), .1f).R(.14f, .86f, 1.12f, .66f, H("7fe3ff"), .06f).R(.16f, 1.3f, 1.08f, .2f, Paint.A(Color.white, .25f), .05f).L(.7f, 1.6f, .45f, 1.9f, .03f, Ink).L(.7f, 1.6f, .95f, 1.85f, .03f, Ink); h = 1.6f; break;
            case "sofa": N(2.6f, 1.3f); { var c = H("4f7cac"); u.R(0, .1f, 2.6f, .6f, Paint.Dk(c, .1f), .12f).R(.1f, .55f, 2.4f, .7f, c, .18f).R(.2f, .45f, 1.1f, .3f, Paint.Lt(c, .15f), .1f).R(1.3f, .45f, 1.1f, .3f, Paint.Lt(c, .15f), .1f).R(-0f, .1f, .35f, .8f, Paint.Dk(c, .2f), .14f).R(2.25f, .1f, .35f, .8f, Paint.Dk(c, .2f), .14f).R(.2f, 0, .12f, .12f, wdd).R(2.28f, 0, .12f, .12f, wdd); } break;
            case "armchair": N(1.5f, 1.4f); { var c = H("c0504d"); u.R(.15f, .5f, 1.2f, .9f, c, .2f).R(0, .1f, 1.5f, .55f, Paint.Dk(c, .1f), .12f).R(.2f, .45f, 1.1f, .28f, Paint.Lt(c, .15f), .1f).R(0, .1f, .3f, .75f, Paint.Dk(c, .22f), .12f).R(1.2f, .1f, .3f, .75f, Paint.Dk(c, .22f), .12f).R(.2f, 0, .1f, .12f, wdd).R(1.2f, 0, .1f, .12f, wdd); } break;
            case "plant": N(.9f, 1.5f); u.R(.2f, 0, .5f, .5f, H("d9774b"), .08f).E(.45f, .9f, .3f, .5f, Green).E(.25f, .8f, .2f, .35f, Paint.Dk(Green, .15f)).E(.66f, .85f, .2f, .38f, Paint.Dk(Green, .1f)); break;
            case "palm": N(1.4f, 2.4f); u.R(.45f, 0, .5f, .5f, H("d9774b"), .08f).L(.7f, .5f, .75f, 1.8f, .14f, H("9c6b3c")); for (int i = 0; i < 5; i++) { float a = -1.2f + i * .6f; u.L(.75f, 1.8f, .75f + Mathf.Sin(a) * .65f, 1.8f + Mathf.Cos(a) * .5f, .2f, Paint.Dk(Green, i % 2 * .15f)); } break;
            case "bookshelf": case "oldshelf": N(1.2f, 2.4f); { var c = kind == "oldshelf" ? H("4a2f3a") : wd; u.R(0, 0, 1.2f, 2.4f, c, .05f).R(.08f, .08f, 1.04f, 2.24f, Paint.Dk(c, .35f)); var bc = new[] { Red, Blue, Yellow, Green, Purple, Orange, Teal };
                for (int s = 0; s < 4; s++) { u.R(.08f, .08f + s * .58f, 1.04f, .06f, c); float x = .12f; int n = 0; while (x < 1.0f) { float bw = .1f + ((s * 7 + n * 3) % 4) * .03f; u.R(x, .14f + s * .58f, bw, .38f + ((s + n) % 3) * .05f, bc[(s * 3 + n) % bc.Length], .02f); x += bw + .02f; n++; } } } break;
            case "table": N(1.8f, 1.2f); u.R(0, .75f, 1.8f, .14f, wd, .05f).R(.15f, 0, .12f, .78f, wdd).R(1.53f, 0, .12f, .78f, wdd).E(.6f, 1.0f, .32f, .14f, H("e8e1d0")).C(.5f, 1.05f, .1f, Yellow).C(.66f, 1.08f, .1f, Red).C(.6f, 1.15f, .09f, Green).R(1.1f, .89f, .3f, .3f, Cream, .05f); break;
            case "caketable": N(1.8f, 1.6f); u.R(0, .75f, 1.8f, .14f, wd, .05f).R(.15f, 0, .12f, .78f, wdd).R(1.53f, 0, .12f, .78f, wdd).R(.45f, .89f, .9f, .35f, Pink, .08f).R(.55f, 1.24f, .7f, .25f, Cream, .08f).R(.45f, 1.05f, .9f, .06f, Cream); for (int i = 0; i < 3; i++) u.R(.68f + i * .2f, 1.49f, .05f, .12f, Yellow); break;
            case "fridge": N(1.1f, 2.3f); u.R(0, 0, 1.1f, 2.3f, H("e6f1f5"), .14f).R(0, 1.4f, 1.1f, .05f, H("b8c9d2")).R(.86f, 1.55f, .08f, .5f, H("9fb3bf"), .03f).R(.86f, .8f, .08f, .45f, H("9fb3bf"), .03f).C(.3f, 1.9f, .08f, Red).C(.5f, 1.7f, .07f, Yellow).R(.2f, 1.1f, .3f, .2f, Pink, .03f); break;
            case "stove": N(1.3f, 1.5f); u.R(0, 0, 1.3f, 1.0f, H("dfe6ea"), .08f).R(.12f, .12f, 1.06f, .6f, H("3a3a4a"), .06f).R(.2f, .2f, .9f, .4f, H("ff9f43"), .05f).R(0, 1.0f, 1.3f, .08f, H("b0bec5")).R(.2f, 1.08f, .9f, .3f, H("8395a0"), .08f).R(.16f, 1.3f, .98f, .06f, H("6b7c86")).C(.3f, .86f, .05f, Ink).C(.5f, .86f, .05f, Ink); break;
            case "cupboard": N(1.1f, .9f, 1.7f); u.R(0, 0, 1.1f, .9f, H("d9b382"), .06f).R(.07f, .07f, .45f, .76f, H("e8c595"), .04f).R(.58f, .07f, .45f, .76f, H("e8c595"), .04f).C(.46f, .45f, .04f, wdd).C(.64f, .45f, .04f, wdd); break;
            case "cabinet": N(.9f, 1.0f, 1.6f); u.R(0, 0, .9f, 1.0f, H("eaf6f6"), .06f).R(.08f, .08f, .74f, .84f, H("a9e5f0"), .05f).R(.12f, .55f, .66f, .3f, Paint.A(Color.white, .6f), .04f).C(.7f, .45f, .04f, Ink); break;
            case "lamp": N(.8f, 2.2f); u.E(.4f, .05f, .3f, .06f, wdd).R(.36f, 0, .08f, 1.7f, wdd).Pg(Yellow, .05f, 1.6f, .75f, 1.6f, .6f, 2.15f, .2f, 2.15f); break;
            case "wardrobe": N(1.5f, 2.6f); u.R(0, 0, 1.5f, 2.6f, wd, .08f).R(.08f, .1f, .64f, 2.3f, Paint.Lt(wd, .12f), .05f).R(.78f, .1f, .64f, 2.3f, Paint.Lt(wd, .12f), .05f).C(.66f, 1.3f, .05f, Yellow).C(.84f, 1.3f, .05f, Yellow).R(-.05f, 2.5f, 1.6f, .12f, wdd, .04f); break;
            case "picture": N(1.0f, .8f, 1.7f); u.R(0, 0, 1.0f, .8f, H("d4a24c"), .04f).R(.08f, .08f, .84f, .64f, H("bfe3ff")).C(.5f, .32f, .18f, Skin).R(.34f, .1f, .32f, .14f, H("7a5c8f")).C(.44f, .36f, .025f, Ink).C(.56f, .36f, .025f, Ink).L(.42f, .27f, .58f, .27f, .02f, Ink); break;
            case "portrait": N(1.1f, 1.4f, 1.3f); u.R(0, 0, 1.1f, 1.4f, H("b8892e"), .06f).R(.1f, .1f, .9f, 1.2f, H("3d2b4f")).C(.55f, .8f, .24f, H("e9d2b8")).R(.3f, .1f, .5f, .45f, H("6b2737"), .1f).C(.47f, .84f, .03f, Red).C(.63f, .84f, .03f, Red).R(.36f, 1.0f, .38f, .1f, Ink, .03f); break;
            case "bed": N(2.6f, 1.2f); u.R(0, 0, .14f, 1.2f, wdd, .04f).R(2.46f, 0, .14f, .8f, wdd, .04f).R(.1f, .25f, 2.4f, .35f, wd, .05f).R(.12f, .55f, 2.36f, .25f, Cream, .1f).R(.2f, .6f, .55f, .3f, H("fffaf0"), .12f).R(.7f, .52f, 1.8f, .36f, H("7b8cde"), .12f).R(.9f, .62f, 1.4f, .08f, Paint.Lt(H("7b8cde"), .2f)); break;
            case "coffin": N(2.4f, 1.0f); u.Pg(H("4a2f3a"), 0, .25f, .5f, 0, 2.2f, .08f, 2.4f, .4f, 2.2f, .72f, .5f, .8f).Pg(H("c0392b"), .15f, .35f, .55f, .18f, 2.1f, .24f, 2.22f, .4f, 2.1f, .58f, .55f, .62f).L(1.1f, .25f, 1.1f, .6f, .05f, Yellow).L(.98f, .48f, 1.22f, .48f, .05f, Yellow); break;
            case "nightstand": N(.8f, 1.2f); u.R(0, 0, .8f, .75f, wd, .05f).R(.08f, .4f, .64f, .26f, Paint.Lt(wd, .12f), .03f).C(.4f, .53f, .04f, Yellow).C(.4f, .95f, .2f, H("ff6b6b")).C(.4f, .95f, .14f, Cream).L(.4f, .95f, .4f, 1.05f, .025f, Ink).L(.4f, .95f, .47f, .95f, .025f, Ink).C(.25f, 1.12f, .07f, Yellow).C(.55f, 1.12f, .07f, Yellow); break;
            case "drawer": N(1.0f, 1.0f); u.R(0, 0, 1.0f, .9f, wd, .05f).R(.08f, .5f, .84f, .3f, Paint.Lt(wd, .12f), .03f).R(.08f, .1f, .84f, .32f, Paint.Lt(wd, .12f), .03f).C(.5f, .65f, .04f, Yellow).C(.5f, .26f, .04f, Yellow).E(.5f, .95f, .25f, .07f, H("8bd3c7")); break;
            case "toybox": N(1.0f, .9f); u.R(0, 0, 1.0f, .65f, H("ffb347"), .06f).R(0, .55f, 1.0f, .15f, H("ff7f50"), .04f).C(.3f, .78f, .13f, Blue).C(.65f, .8f, .1f, Green).R(.12f, .2f, .76f, .2f, H("ff7f50"), .04f); break;
            case "bathtub": N(2.4f, 1.3f); u.R(.1f, 0, .14f, .14f, Steel).R(2.16f, 0, .14f, .14f, Steel).R(0, .1f, 2.4f, .85f, H("f4fbff"), .35f).R(0, .8f, 2.4f, .12f, H("d2e8f2"), .06f).R(2.1f, .92f, .08f, .45f, Steel, .03f).R(1.9f, 1.3f, .3f, .07f, Steel, .03f).C(.6f, .98f, .12f, H("bfefff")).C(.9f, 1.02f, .09f, H("bfefff")); break;
            case "toilet": N(1.0f, 1.5f); u.R(.55f, .6f, .4f, .9f, H("f4fbff"), .08f).R(.1f, 0, .6f, .45f, H("e9f4f8"), .1f).E(.45f, .55f, .45f, .14f, H("f4fbff")).R(.0f, .62f, .9f, .08f, H("bfd8e2"), .04f); break;
            case "bathsink": N(1.1f, 2.4f); u.R(.45f, 0, .2f, .8f, H("e9f4f8")).E(.55f, .85f, .5f, .14f, H("f4fbff")).R(.4f, .95f, .06f, .2f, Steel).R(.1f, 1.3f, .9f, 1.0f, H("d9e7ef"), .4f).R(.18f, 1.38f, .74f, .84f, H("a9d8f0"), .35f).L(.3f, 1.6f, .5f, 1.95f, .05f, Paint.A(Color.white, .8f)); break;
            case "magicmirror": N(1.2f, 2.4f); u.R(.1f, 0, 1.0f, .9f, H("4a2f3a"), .05f).E(.6f, 1.7f, .55f, .7f, H("b8892e")).E(.6f, 1.7f, .45f, .6f, H("2d5a4a")).E(.5f, 1.85f, .1f, .2f, Paint.A(H("a8ffcf"), .6f)).C(.6f, .45f, .08f, Green); break;
            case "radio": N(1.0f, 1.3f); u.R(.1f, 0, .8f, .55f, wd, .04f).R(0, .55f, 1.0f, .55f, H("e85d75"), .1f).C(.3f, .82f, .18f, Ink).C(.3f, .82f, .1f, H("666")).R(.58f, .7f, .32f, .25f, Yellow, .04f).L(.8f, 1.1f, .95f, 1.3f, .03f, Ink); break;
            case "boombox": N(1.3f, 1.0f); u.R(0, .1f, 1.3f, .7f, H("3b3b58"), .1f).C(.3f, .45f, .22f, H("777")).C(1.0f, .45f, .22f, H("777")).C(.3f, .45f, .1f, Ink).C(1.0f, .45f, .1f, Ink).R(.55f, .45f, .2f, .2f, H("7fe3ff"), .03f).R(.2f, .8f, .9f, .08f, Ink, .04f).R(0, 0, .2f, .12f, Ink).R(1.1f, 0, .2f, .12f, Ink); break;
            case "phone": N(.9f, 1.3f); u.R(.1f, 0, .7f, .85f, wd, .05f).R(.15f, .85f, .6f, .25f, H("e74c3c"), .07f).R(.05f, 1.06f, .8f, .14f, H("c0392b"), .06f).C(.45f, .97f, .07f, Cream); break;
            case "desk": N(2.0f, 1.8f); u.R(0, .72f, 2.0f, .12f, wd, .04f).R(.1f, 0, .5f, .74f, wdd, .04f).R(1.82f, 0, .1f, .74f, wdd).R(.6f, .84f, .9f, .62f, H("3a3a4a"), .06f).R(.66f, .9f, .78f, .5f, H("7fe3ff"), .04f).R(1.0f, .84f, .1f, .08f, H("3a3a4a")).R(.55f, .84f, .7f, .05f, H("cfd8dc")).R(.2f, .3f, .3f, .1f, Yellow, .03f); break;
            case "fishbucket": N(.9f, 1.0f); u.Pg(H("4d96ff"), .1f, .7f, .8f, .7f, .7f, 0, .2f, 0).R(.05f, .66f, .8f, .1f, H("2f6fd6"), .04f).Pg(H("9fb3bf"), .2f, .75f, .45f, 1.0f, .5f, .75f).Pg(H("9fb3bf"), .45f, .75f, .62f, .98f, .7f, .75f); break;
            case "rockpool": N(1.4f, .7f); u.E(.7f, .25f, .7f, .26f, H("8d8d9a")).E(.7f, .3f, .55f, .16f, H("53b8e8")).E(.35f, .35f, .2f, .18f, H("a5a5b2")).E(1.1f, .32f, .22f, .2f, H("777786")).C(.75f, .3f, .06f, Red); break;
            case "lounger": N(2.4f, 1.0f); u.R(.2f, 0, .08f, .35f, Steel).R(2.0f, 0, .08f, .35f, Steel).R(0, .3f, 1.9f, .14f, H("ffffff"), .06f).Pg(H("ff6f91"), 1.75f, .35f, 2.4f, 1.0f, 2.3f, 1.05f, 1.65f, .44f).R(0, .44f, 1.85f, .12f, H("ff6f91"), .06f).R(.3f, .44f, .3f, .12f, Cream).R(.9f, .44f, .3f, .12f, Cream); break;
            case "cabana": N(1.6f, 2.8f); u.R(.1f, 0, 1.4f, 2.2f, H("f7e1b5"), .04f); for (int i = 0; i < 4; i++) u.R(.15f + i * .36f, 0, .18f, 2.2f, H("ef8f6b")); u.Pg(H("2ec4b6"), -.1f, 2.15f, 1.7f, 2.15f, .8f, 2.8f).R(.5f, 0, .6f, 1.6f, Paint.A(Ink, .35f), .1f); break;
            case "tikibar": N(2.2f, 2.6f); u.R(0, 0, 2.2f, 1.1f, H("c8955c"), .04f); for (int i = 0; i < 7; i++) u.R(.05f + i * .31f, 0, .08f, 1.1f, H("a87442")); u.R(-.1f, 1.05f, 2.4f, .12f, H("7a4b2a"), .04f).R(.1f, 1.17f, .1f, 1.0f, H("7a4b2a")).R(2.0f, 1.17f, .1f, 1.0f, H("7a4b2a")).Pg(H("e3c16f"), -.25f, 2.1f, 2.45f, 2.1f, 1.1f, 2.6f).R(.5f, 1.17f, .2f, .35f, Paint.A(Teal, .9f), .05f).R(1.4f, 1.17f, .18f, .3f, Paint.A(Orange, .9f), .05f); break;
            case "cooler": N(1.1f, .9f); u.R(0, 0, 1.1f, .65f, H("3fa7d6"), .08f).R(0, .6f, 1.1f, .2f, Cream, .06f).R(.35f, .8f, .4f, .08f, Ink, .04f); break;
            case "postcards": N(.9f, 1.8f); u.R(.4f, 0, .1f, 1.6f, Steel).E(.45f, .03f, .3f, .05f, Steel); for (int i = 0; i < 3; i++) u.R(.05f + (i % 2) * .4f, .5f + i * .35f, .4f, .28f, new[] { Pink, Yellow, Teal }[i], .03f); break;
            case "poolside": N(2.6f, .5f); u.R(0, 0, 2.6f, .3f, H("dfeef2"), .05f).R(.15f, .05f, 2.3f, .2f, H("47c6f0"), .05f).L(.4f, .18f, .8f, .18f, .04f, Paint.A(Color.white, .8f)).L(1.4f, .14f, 1.9f, .14f, .04f, Paint.A(Color.white, .8f)).E(1.9f, .4f, .32f, .12f, H("ff6f91")).E(1.9f, .4f, .16f, .06f, H("47c6f0")); break;
            case "shower": N(1.0f, 2.6f); u.R(.1f, 0, .8f, .08f, Steel).R(.45f, 0, .1f, 2.4f, Steel).L(.5f, 2.4f, .25f, 2.4f, .1f, Steel).E(.22f, 2.3f, .2f, .07f, Steel).R(.6f, 1.2f, .14f, .14f, Red, .07f); break;
            case "telescope": N(1.4f, 1.9f); u.L(.7f, 0, .4f, 1.0f, .06f, Ink).L(.7f, 0, 1.0f, 1.0f, .06f, Ink).L(.7f, 0, .7f, 1.0f, .06f, Ink).L(.3f, 1.0f, 1.3f, 1.65f, .28f, H("d4a24c")).L(1.1f, 1.53f, 1.35f, 1.7f, .34f, H("b8892e")); break;
            case "hammock": N(2.6f, 1.6f); u.R(0, 0, .12f, 1.6f, H("9c6b3c")).R(2.48f, 0, .12f, 1.6f, H("9c6b3c")).Pg(H("ff9f43"), .1f, 1.3f, 2.5f, 1.3f, 2.1f, .6f, 1.3f, .45f, .5f, .6f).L(.1f, 1.3f, 2.5f, 1.3f, .04f, H("c0392b")); for (int i = 0; i < 4; i++) u.L(.5f + i * .5f, .62f, .5f + i * .5f, 1.25f, .05f, H("ffd34e")); break;
            case "jacuzzi": N(2.4f, 1.0f); u.R(0, 0, 2.4f, .8f, H("8fd3e8"), .2f).R(.1f, .55f, 2.2f, .25f, H("47c6f0"), .1f).C(.5f, .78f, .08f, Paint.A(Color.white, .8f)).C(1.3f, .82f, .1f, Paint.A(Color.white, .8f)).C(1.9f, .79f, .07f, Paint.A(Color.white, .8f)).R(0, .7f, 2.4f, .12f, H("e9f7fb"), .06f); break;
            case "bbq": N(1.4f, 1.6f); u.L(.3f, 0, .5f, .7f, .08f, Ink).L(1.1f, 0, .9f, .7f, .08f, Ink).E(.7f, .9f, .55f, .3f, H("3a3a4a")).R(.15f, .9f, 1.1f, .12f, H("555")).R(.2f, 1.02f, .3f, .1f, H("c0392b"), .04f).R(.6f, 1.02f, .35f, .1f, H("a0522d"), .04f).L(.4f, 1.2f, .45f, 1.55f, .04f, Paint.A(Steel, .7f)).L(.8f, 1.2f, .85f, 1.5f, .04f, Paint.A(Steel, .7f)); break;
            case "crate": N(1.1f, 1.0f); u.R(0, 0, 1.1f, .9f, H("c8955c"), .04f).L(.05f, .05f, 1.05f, .85f, .08f, H("a87442")).R(0, .4f, 1.1f, .1f, H("a87442")).R(.25f, .9f, .1f, .25f, Red, .02f).R(.5f, .9f, .1f, .2f, Blue, .02f).R(.75f, .9f, .1f, .28f, Yellow, .02f); break;
            case "minibar": N(1.0f, 1.3f); u.R(0, 0, 1.0f, 1.0f, H("f2f2f2"), .08f).R(.08f, .08f, .84f, .84f, H("2b2b3a"), .05f).R(.15f, .2f, .12f, .3f, Red, .03f).R(.35f, .2f, .12f, .35f, Green, .03f).R(.55f, .2f, .12f, .25f, Yellow, .03f).R(0, 1.0f, 1.0f, .08f, H("ccc")).C(.5f, 1.18f, .1f, H("ffb347")); break;
            case "armor": N(1.2f, 2.6f); u.R(.3f, 0, .2f, 1.0f, Steel, .05f).R(.7f, 0, .2f, 1.0f, Steel, .05f).R(.2f, .95f, .8f, .95f, Steel, .2f).R(.32f, 1.1f, .56f, .1f, H("8a95a0")).C(.6f, 2.15f, .3f, Steel).R(.38f, 2.08f, .44f, .08f, Ink).L(.05f, .3f, .05f, 2.5f, .06f, H("8a95a0")).Pg(Steel, -.08f, 2.4f, .18f, 2.4f, .05f, 2.65f).Pg(Red, .4f, 2.4f, .8f, 2.4f, .6f, 2.62f); break;
            case "throne": N(1.6f, 2.4f); u.R(.2f, 0, .12f, .5f, H("b8892e")).R(1.28f, 0, .12f, .5f, H("b8892e")).R(.1f, .45f, 1.4f, .3f, H("7d1f3a"), .06f).R(.2f, .75f, 1.2f, 1.4f, H("7d1f3a"), .1f).R(.3f, .85f, 1.0f, 1.1f, H("a32b4e"), .08f).Pg(H("e0b23c"), .2f, 2.1f, .5f, 2.4f, .8f, 2.15f, 1.1f, 2.4f, 1.4f, 2.1f).R(0, .45f, .2f, .6f, H("b8892e"), .05f).R(1.4f, .45f, .2f, .6f, H("b8892e"), .05f); break;
            case "fireplace": N(2.0f, 2.2f); u.R(0, 0, 2.0f, 1.7f, H("8b8b9e"), .04f).R(.3f, 0, 1.4f, 1.2f, H("2a1d2e"), .5f).R(-.1f, 1.7f, 2.2f, .15f, H("6d6d80"), .04f).Pg(Orange, .6f, .1f, 1.4f, .1f, 1.2f, .7f, 1.0f, .45f, .85f, .8f).Pg(Yellow, .8f, .1f, 1.2f, .1f, 1.0f, .45f).C(.4f, 1.95f, .1f, H("8bd3c7")).R(1.3f, 1.85f, .3f, .3f, H("e9d2b8"), .05f); break;
            case "organ": N(2.4f, 2.6f); u.R(0, 0, 2.4f, 1.0f, H("4a2f3a"), .05f); for (int i = 0; i < 7; i++) u.R(.15f + i * .31f, 1.0f, .2f, .9f + Mathf.Abs(3 - i) * -.15f + .6f, H("c9b37e"), .1f); u.R(.1f, .75f, 2.2f, .14f, Cream, .02f); for (int i = 0; i < 10; i++) u.R(.18f + i * .21f, .82f, .08f, .07f, Ink); break;
            case "cauldron": N(1.6f, 1.5f); u.E(.8f, .55f, .75f, .55f, H("3a3a4a")).E(.8f, 1.0f, .7f, .14f, H("1f1f2a")).E(.8f, 1.02f, .58f, .1f, H("7cff6b")).C(.5f, 1.15f, .1f, Paint.A(H("b8ff9e"), .8f)).C(1.05f, 1.25f, .07f, Paint.A(H("b8ff9e"), .8f)).Pg(Orange, .4f, 0, 1.2f, 0, .8f, .3f); break;
            case "chest": N(1.2f, .9f); u.R(0, 0, 1.2f, .65f, H("7a4b2a"), .05f).R(0, .55f, 1.2f, .32f, H("8b5a33"), .14f).R(.1f, 0, .1f, .85f, H("b8892e")).R(1.0f, 0, .1f, .85f, H("b8892e")).R(.5f, .45f, .2f, .2f, Yellow, .04f); break;
            case "grandclock": N(1.0f, 2.8f); u.R(.1f, 0, .8f, 2.2f, H("5b3a29"), .05f).R(.25f, .3f, .5f, 1.3f, H("3a2418"), .05f).L(.5f, 1.5f, .5f, .7f, .04f, Yellow).C(.5f, .65f, .1f, Yellow).R(0, 2.1f, 1.0f, .7f, H("5b3a29"), .1f).C(.5f, 2.42f, .27f, Cream).L(.5f, 2.42f, .5f, 2.6f, .03f, Ink).L(.5f, 2.42f, .62f, 2.42f, .03f, Ink); break;
            case "candelabra": N(1.0f, 2.2f); u.E(.5f, .05f, .3f, .06f, H("b8892e")).R(.46f, 0, .08f, 1.5f, H("b8892e")).L(.1f, 1.5f, .9f, 1.5f, .06f, H("b8892e")); for (int i = 0; i < 3; i++) { float x = .12f + i * .38f; u.R(x - .05f, 1.5f, .1f, .35f, Cream).E(x, 1.95f, .06f, .1f, Yellow); } break;
            case "potiontable": N(1.8f, 1.6f); u.R(0, .75f, 1.8f, .12f, H("4a2f3a"), .04f).R(.12f, 0, .1f, .78f, H("4a2f3a")).R(1.58f, 0, .1f, .78f, H("4a2f3a")).C(.4f, 1.05f, .18f, H("7cff6b")).R(.35f, 1.2f, .1f, .2f, Cream).C(.9f, 1.0f, .14f, H("ff6bd6")).R(.85f, 1.12f, .1f, .16f, Cream).R(1.2f, .87f, .3f, .55f, H("6bd6ff"), .06f); break;
            case "perch": N(1.0f, 2.0f); u.E(.5f, .05f, .35f, .06f, wdd).R(.45f, 0, .1f, 1.6f, wdd).R(.1f, 1.55f, .8f, .08f, wdd, .04f).E(.25f, 1.7f, .12f, .05f, H("e8c595")); break;
            default: N(1, 1); u.R(0, 0, 1, 1, Pink, .1f); break;
        }
        pa = new PropArt { w = w, h = h, y = y, sprite = u.Done("prop_" + kind) };
        props[kind] = pa; return pa;
    }

    // ---------------------------------------------------------------- characters (original designs)
    // Ziggy (the prankster): orange hoodie, teal beanie, big sneakers. Grumbold (the neighbour): grey tufts, unibrow, red nose, green vest.
    public class Rig { public Sprite head, headAngry, body, arm, leg; public float scale; }
    static Rig player, neigh;
    public static Rig Player { get { if (player == null) player = MakePlayer(); return player; } }
    public static Rig Neighbour { get { if (neigh == null) neigh = MakeNeighbour(); return neigh; } }

    static Rig MakePlayer()
    {
        var r = new Rig { scale = 1 };
        var u = new U(.7f, .75f); u.C(.35f, .33f, .3f, Skin).C(.6f, .3f, .08f, Skin2).R(.02f, .38f, .66f, .3f, Teal, .14f).R(0, .38f, .7f, .1f, Paint.Dk(Teal, .2f), .05f).C(.35f, .7f, .07f, Yellow)
            .C(.47f, .34f, .045f, Ink).E(.5f, .17f, .1f, .04f, H("c0504d")).C(.62f, .27f, .05f, Paint.A(Pink, .5f)); r.head = u.Done("p_head", .5f, .05f);
        r.headAngry = r.head;
        u = new U(.62f, .72f); u.R(0, 0, .62f, .72f, Orange, .2f).R(.1f, .45f, .42f, .22f, Paint.Dk(Orange, .12f), .1f).L(.3f, .7f, .26f, .45f, .025f, Cream).R(.12f, .1f, .38f, .18f, Paint.Dk(Orange, .15f), .06f); r.body = u.Done("p_body", .5f, .02f);
        u = new U(.18f, .5f); u.R(0, .1f, .18f, .42f, Orange, .09f).C(.09f, .08f, .09f, Skin); r.arm = u.Done("p_arm", .5f, .46f);
        u = new U(.36f, .55f); u.R(.04f, .12f, .18f, .45f, H("3d4e7a"), .06f).R(0, 0, .36f, .16f, Cream, .07f).R(0, 0, .36f, .05f, Red, .02f); r.leg = u.Done("p_leg", .3f, .52f);
        return r;
    }
    static Rig MakeNeighbour()
    {
        var r = new Rig { scale = 1 };
        for (int a = 0; a < 2; a++)
        {
            var u = new U(.95f, .95f); var sk = a == 1 ? H("ff8a7a") : H("ffd0a8");
            u.E(.47f, .45f, .42f, .44f, sk).E(.1f, .55f, .14f, .2f, H("d8d8e0")).E(.84f, .6f, .14f, .18f, H("d8d8e0")).E(.82f, .45f, .08f, .12f, Paint.Dk(sk, .08f))
             .L(.4f, a == 1 ? .66f : .7f, .78f, a == 1 ? .74f : .7f, .09f, H("5b5b6b")).C(.65f, .58f, .06f, Color.white).C(.67f, .57f, .033f, Ink)
             .C(.82f, .42f, .11f, H("ff6b6b")).L(.6f, .22f, .86f, a == 1 ? .26f : .2f, .04f, Ink)
             .E(.47f, .9f, .16f, .06f, Paint.A(H("ffe4cc"), .8f));
            var s = u.Done(a == 1 ? "n_head_a" : "n_head", .45f, .05f); if (a == 1) r.headAngry = s; else r.head = s;
        }
        var b = new U(.95f, 1.0f); b.R(0, 0, .95f, 1.0f, H("f4f4f4"), .3f).R(.05f, .05f, .85f, .82f, H("5f9e6e"), .28f).R(.38f, .35f, .2f, .6f, H("f4f4f4"), .05f).C(.48f, .55f, .04f, Ink).C(.48f, .3f, .04f, Ink).R(0, 0, .95f, .14f, H("7a5230"), .06f); r.body = b.Done("n_body", .5f, .02f);
        var ar = new U(.24f, .7f); ar.R(.02f, .12f, .2f, .6f, H("f4f4f4"), .1f).C(.12f, .1f, .12f, H("ffd0a8")); r.arm = ar.Done("n_arm", .5f, .66f);
        var lg = new U(.42f, .7f); lg.R(.05f, .14f, .24f, .58f, H("7a5230"), .06f).R(0, 0, .42f, .18f, H("6c5ce7"), .09f).C(.36f, .1f, .07f, H("a29bfe")); r.leg = lg.Done("n_leg", .3f, .68f);
        return r;
    }

    // ---------------------------------------------------------------- pets
    public static Sprite Pet(string kind, bool loud)
    {
        string key = "pet_" + kind + (loud ? "1" : "0"); if (Paint.Has(key)) return Paint.Get(key);
        U u;
        switch (kind)
        {
            case "dog": u = new U(1.4f, .9f); u.E(.75f, .3f, .55f, .28f, H("c98b4b")).C(1.15f, .5f, .26f, H("c98b4b")).E(1.0f, .6f, .1f, .2f, H("8a5a2b")).C(1.32f, .52f, .06f, Ink).C(1.18f, .58f, .04f, Ink)
                    .R(.2f, 0, .12f, .2f, H("c98b4b")).R(.9f, 0, .12f, .2f, H("c98b4b")).L(.2f, .4f, .02f, loud ? .8f : .55f, .08f, H("c98b4b")).E(.7f, .25f, .25f, .12f, H("e8b27a"));
                if (loud) u.E(1.28f, .36f, .09f, .07f, H("c0392b")); else u.L(1.12f, .6f, 1.22f, .6f, .03f, Ink); break;
            case "parrot": u = new U(.7f, 1.0f); u.E(.35f, .45f, .22f, .32f, H("2ecc71")).C(.38f, .78f, .17f, H("2ecc71")).Pg(Yellow, .5f, .82f, .7f, .74f, .5f, .68f).C(.42f, .84f, .045f, Ink).Pg(H("e74c3c"), .2f, .3f, .1f, 0, .32f, .2f).E(.25f, .45f, .1f, .2f, H("3498db"));
                if (loud) u.Pg(H("c0392b"), .52f, .74f, .7f, .7f, .52f, .7f); break;
            case "gull": u = new U(1.0f, .8f); u.E(.45f, .35f, .3f, .2f, Color.white).C(.72f, .5f, .14f, Color.white).Pg(Yellow, .82f, .52f, 1.0f, .46f, .82f, .44f).C(.76f, .54f, .03f, Ink).Pg(H("9fb3bf"), .2f, .4f, .55f, .45f, .3f, loud ? .8f : .5f).L(.4f, .15f, .4f, 0, .04f, Orange).L(.55f, .15f, .55f, 0, .04f, Orange); break;
            case "bat": u = new U(1.2f, .8f); u.E(.6f, .4f, .16f, .2f, H("3d2b4f")).Pg(H("5b3a7a"), .5f, .45f, 0, loud ? .8f : .3f, .2f, .3f, .3f, .2f).Pg(H("5b3a7a"), .7f, .45f, 1.2f, loud ? .8f : .3f, 1.0f, .3f, .9f, .2f).C(.54f, .45f, .03f, Red).C(.66f, .45f, .03f, Red); break;
            default: u = new U(1.0f, .8f); u.E(.45f, .25f, .35f, .2f, H("2b2b3a")).C(.8f, .45f, .18f, H("2b2b3a")).Pg(H("2b2b3a"), .68f, .55f, .72f, .75f, .8f, .6f).Pg(H("2b2b3a"), .85f, .6f, .92f, .76f, .95f, .55f).C(.76f, .48f, .04f, Yellow).C(.88f, .48f, .04f, Yellow).L(.12f, .25f, 0, loud ? .7f : .4f, .07f, H("2b2b3a")); break;
        }
        return u.Done(key);
    }

    // ---------------------------------------------------------------- items (UI icons, 64px)
    public static Sprite Item(string id)
    {
        string key = "item_" + id; if (Paint.Has(key)) return Paint.Get(key);
        var u = new U(1.2f, 1.2f, 3);
        switch (id)
        {
            case "banana": u.Pg(Yellow, .15f, .7f, .35f, .3f, .7f, .15f, 1.05f, .3f, .7f, .32f, .4f, .5f, .3f, .8f).C(.2f, .78f, .06f, WoodDk); break;
            case "whoopee": u.E(.6f, .5f, .48f, .32f, Pink).R(.5f, .7f, .2f, .3f, Pink, .05f).E(.6f, .5f, .3f, .15f, Paint.Lt(Pink, .2f)); break;
            case "hotsauce": u.R(.4f, .1f, .4f, .7f, Red, .12f).R(.5f, .8f, .2f, .25f, Green, .04f).Pg(Yellow, .5f, .35f, .7f, .35f, .6f, .6f); break;
            case "ice": u.R(.15f, .15f, .45f, .45f, H("bfefff"), .08f).R(.55f, .3f, .45f, .45f, H("9fe3ff"), .08f).R(.3f, .6f, .4f, .4f, H("dff7ff"), .08f); break;
            case "itch": u.R(.35f, .1f, .5f, .75f, H("c39bd3"), .1f).R(.45f, .85f, .3f, .15f, Ink, .04f).C(.5f, .4f, .05f, Ink).C(.7f, .55f, .05f, Ink).C(.55f, .65f, .05f, Ink); break;
            case "pepper": u.R(.4f, .1f, .4f, .65f, H("dcdcdc"), .15f).E(.6f, .85f, .22f, .16f, H("8a8a8a")).C(.52f, .9f, .03f, Ink).C(.66f, .9f, .03f, Ink); break;
            case "glue": u.R(.3f, .1f, .55f, .6f, Cream, .12f).R(.3f, .3f, .55f, .2f, Blue).Pg(H("ff9f43"), .45f, .7f, .7f, .7f, .58f, 1.05f); break;
            case "marbles": u.C(.4f, .4f, .22f, Blue).C(.8f, .45f, .2f, Red).C(.6f, .8f, .2f, Green).C(.34f, .46f, .06f, Paint.A(Color.white, .7f)); break;
            case "candles": u.R(.25f, .1f, .14f, .6f, Pink).R(.55f, .1f, .14f, .7f, Teal).R(.85f, .1f, .14f, .55f, Yellow).E(.32f, .82f, .06f, .1f, Orange).E(.62f, .92f, .06f, .1f, Orange).E(.92f, .77f, .06f, .1f, Orange); break;
            case "spider": u.C(.6f, .5f, .22f, Ink).C(.6f, .78f, .13f, Ink); for (int i = 0; i < 4; i++) { u.L(.6f, .5f, .1f, .2f + i * .2f, .05f, Ink).L(.6f, .5f, 1.1f, .2f + i * .2f, .05f, Ink); } u.C(.55f, .8f, .03f, Red).C(.65f, .8f, .03f, Red); break;
            case "soap": u.R(.2f, .3f, .8f, .5f, H("ff9ff3"), .2f).C(.9f, .9f, .1f, Paint.A(H("bfefff"), .9f)).C(.75f, 1.0f, .07f, Paint.A(H("bfefff"), .9f)); break;
            case "marker": u.L(.2f, .2f, .95f, .95f, .22f, H("2d3436")).L(.2f, .2f, .35f, .35f, .22f, Red).L(.8f, .8f, .95f, .95f, .24f, Steel); break;
            case "sardines": u.R(.1f, .3f, 1.0f, .55f, Steel, .15f).E(.4f, .58f, .25f, .12f, H("7f8fa6")).E(.75f, .58f, .25f, .12f, H("7f8fa6")); break;
            case "chili": u.Pg(Red, .25f, .85f, .5f, .3f, .9f, .1f, .5f, .45f, .4f, .9f).L(.3f, .85f, .2f, 1.05f, .07f, Green); break;
            case "ink": u.R(.3f, .1f, .6f, .55f, H("2d3436"), .15f).R(.45f, .65f, .3f, .2f, H("2d3436"), .04f).C(.6f, .35f, .12f, Blue); break;
            case "bubbles": u.R(.35f, .1f, .5f, .6f, H("ff9ff3"), .15f).C(.55f, .85f, .14f, Paint.A(H("bfefff"), .9f)).C(.8f, .95f, .1f, Paint.A(H("bfefff"), .9f)).C(.35f, .95f, .08f, Paint.A(H("bfefff"), .9f)); break;
            case "crab": u.E(.6f, .45f, .35f, .22f, Red).C(.25f, .75f, .14f, Red).C(.95f, .75f, .14f, Red).C(.5f, .65f, .05f, Ink).C(.7f, .65f, .05f, Ink).L(.35f, .3f, .2f, .1f, .05f, Red).L(.85f, .3f, 1.0f, .1f, .05f, Red); break;
            case "fireworks": u.R(.45f, .1f, .3f, .7f, Red, .06f).Pg(Yellow, .4f, .8f, .8f, .8f, .6f, 1.05f).L(.6f, .1f, .8f, 0, .04f, Ink); break;
            case "sheet": u.Pg(Cream, .2f, .1f, .25f, .7f, .6f, 1.05f, .95f, .7f, 1.0f, .1f, .8f, .25f, .6f, .1f, .4f, .25f).C(.48f, .65f, .07f, Ink).C(.72f, .65f, .07f, Ink); break;
            case "frog": u.E(.6f, .4f, .4f, .28f, Green).C(.38f, .7f, .14f, Green).C(.82f, .7f, .14f, Green).C(.38f, .72f, .06f, Ink).C(.82f, .72f, .06f, Ink).L(.4f, .35f, .8f, .35f, .04f, Ink); break;
            case "slime": u.Pg(H("7cff6b"), .1f, .2f, 1.1f, .2f, 1.0f, .55f, .8f, .45f, .75f, .8f, .55f, .5f, .4f, .9f, .3f, .45f); break;
            default: u.C(.6f, .6f, .4f, Pink); break;
        }
        return u.Done(key);
    }

    // ---------------------------------------------------------------- simple FX / UI shapes
    public static Sprite Circle => P1("circle", p => p.Circle(32, 32, 30, Color.white), 64);
    public static Sprite Glow { get { if (Paint.Has("glow")) return Paint.Get("glow"); var p = new Paint(64, 64); for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++) { float d = new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f; float a = Mathf.Clamp01(1 - d); p.Rect(x, y, 1, 1, new Color(1, 1, 1, a * a)); } return p.Done("glow", new Vector2(.5f, .5f), 64); } }
    public static Sprite Star => P1("star", p => { var a = new float[20]; for (int i = 0; i < 10; i++) { float r = i % 2 == 0 ? 30 : 13, t = Mathf.PI / 2 + i * Mathf.PI / 5; a[i * 2] = 32 + Mathf.Cos(t) * r; a[i * 2 + 1] = 32 + Mathf.Sin(t) * r; } p.Poly(Color.white, a); }, 64);
    public static Sprite Puff => P1("puff", p => { p.Circle(32, 26, 18, Color.white).Circle(18, 34, 13, Color.white).Circle(46, 34, 13, Color.white).Circle(32, 44, 14, Color.white); }, 64);
    public static Sprite Drop => P1("drop", p => { p.Circle(32, 24, 14, Color.white).Poly(Color.white, 20, 30, 44, 30, 32, 58); }, 64);
    public static Sprite White => P1("white", p => p.Rect(0, 0, 8, 8, Color.white), 8, 8);
    public static Sprite Bubble => P1("bubble", p => { p.Circle(48, 52, 40, Color.white).Circle(20, 12, 8, Color.white).Circle(30, 22, 10, Color.white); p.Outline(3, Ink); }, 96, 96);
    public static Sprite Ring => P1("ring", p => { p.Circle(64, 64, 60, Color.white); p.Circle(64, 64, 50, Color.clear); }, 128, 128);
    static Sprite P1(string key, Action<Paint> f, int w, int h = -1)
    {
        if (Paint.Has(key)) return Paint.Get(key); var p = new Paint(w, h < 0 ? w : h); f(p); return p.Done(key, new Vector2(.5f, .5f), w);
    }
    public static Sprite Panel(int r = 22)
    {
        string k = "panel" + r; if (Paint.Has(k)) return Paint.Get(k);
        int n = r * 2 + 8; var p = new Paint(n, n); p.Rect(0, 0, n, n, Color.white, r);
        return p.Done(k, new Vector2(.5f, .5f), 100, false, new Vector4(r + 2, r + 2, r + 2, r + 2));
    }
    // ring progress segment (radial fill via Image.fillMethod works on any sprite), so just reuse Ring

    // ---------------------------------------------------------------- rooms / house shell
    public static Sprite Room(int season, string style, string key)
    {
        if (Paint.Has(key)) return Paint.Get(key);
        float w = RoomW, h = FloorH - Slab; var u = new U(w, h, 0); u.p = new Paint(Mathf.CeilToInt(w * 40), Mathf.CeilToInt(h * 40)); u.k = 40; u.ox = u.oy = 0;
        Color wall, wall2, floor; int pat = 0; bool outdoor = false;
        switch (style)
        {
            case "hall": wall = H("f3d9a4"); wall2 = H("e8c88a"); floor = H("a8693f"); pat = 1; break;
            case "living": wall = H("b9dfc4"); wall2 = H("a5d1b2"); floor = H("b47b4c"); pat = 2; break;
            case "kitchen": wall = H("fdf3e1"); wall2 = H("9ad0ec"); floor = H("d9d9d9"); pat = 3; break;
            case "landing": wall = H("e7c6d8"); wall2 = H("d9afc6"); floor = H("a8693f"); pat = 1; break;
            case "bed": wall = H("c9c3f0"); wall2 = H("b5aee6"); floor = H("8f5b3a"); pat = 2; break;
            case "bath": wall = H("dff6f5"); wall2 = H("a8e6e2"); floor = H("bfe9f2"); pat = 3; break;
            case "study": wall = H("d8c0a0"); wall2 = H("b78f62"); floor = H("7a4b2a"); pat = 4; break;
            case "beach": case "pool": case "balcony": wall = Color.clear; wall2 = Color.clear; floor = style == "beach" ? H("f5d48a") : style == "pool" ? H("e9f5f7") : H("c8955c"); outdoor = true; break;
            case "bar": wall = H("e8c58c"); wall2 = H("c8955c"); floor = H("a87442"); pat = 5; break;
            case "suite": wall = H("ffe1d6"); wall2 = H("ffcbb8"); floor = H("f2e2c4"); pat = 2; break;
            case "spa": wall = H("d6f5f0"); wall2 = H("a8e6e2"); floor = H("e9f7fb"); pat = 3; break;
            case "foyer": wall = H("5d4a7a"); wall2 = H("4c3b66"); floor = H("3a2d4a"); pat = 6; break;
            case "library": wall = H("6b3f4f"); wall2 = H("4a2f3a"); floor = H("3a2418"); pat = 4; break;
            case "greathall": wall = H("55506e"); wall2 = H("45405c"); floor = H("2f2a40"); pat = 6; break;
            case "gallery": wall = H("7d2b45"); wall2 = H("6b2239"); floor = H("3a2418"); pat = 2; break;
            case "crypt": wall = H("3d3a4f"); wall2 = H("2f2c40"); floor = H("26233a"); pat = 6; break;
            default: wall = H("3f5a4f"); wall2 = H("4f7a5f"); floor = H("26333a"); pat = 3; break; // lab
        }
        var p = u.p; int W = p.W, Hh = p.H; float fl = 14;
        if (!outdoor)
        {
            p.Rect(0, 0, W, Hh, wall);
            switch (pat)
            {
                case 1: for (int x = 0; x < W; x += 24) p.Rect(x, 0, 10, Hh, wall2); break;
                case 2: p.Dots(0, fl, W, Hh, 26, 3.5f, wall2); break;
                case 3: for (int y = (int)fl; y < Hh * .45f; y += 16) for (int x = ((y / 16) % 2) * 8; x < W; x += 16) p.Rect(x + 1, y + 1, 14, 14, wall2, 2); break;
                case 4: for (int x = 0; x < W; x += 36) p.Rect(x + 3, fl + 4, 30, Hh * .45f, wall2, 3); break;
                case 5: for (int x = 0; x < W; x += 14) p.Rect(x, 0, 11, Hh, wall2, 5); break;
                case 6: for (int y = (int)fl; y < Hh; y += 18) for (int x = ((y / 18) % 2) * 18 - 18; x < W; x += 36) p.Rect(x + 1, y + 1, 34, 16, wall2, 3); break;
            }
            // window
            float wx = W * .5f - 28, wy = Hh * .5f; var sky = season == 0 ? H("8fd3ff") : season == 1 ? H("ffb37a") : H("2b2350");
            p.Rect(wx - 4, wy - 4, 64, 58, season == 2 ? H("2a1d2e") : Cream, 5).Rect(wx, wy, 56, 50, sky, 3);
            if (season == 2) p.Circle(wx + 40, wy + 36, 8, H("fff2b3")); else if (season == 1) p.Circle(wx + 28, wy + 8, 12, H("ffd34e")); else p.Circle(wx + 14, wy + 38, 7, Color.white).Circle(wx + 22, wy + 38, 9, Color.white);
            p.Rect(wx + 26, wy, 4, 50, season == 2 ? H("2a1d2e") : Cream).Rect(wx, wy + 23, 56, 4, season == 2 ? H("2a1d2e") : Cream);
            p.Rect(0, fl, W, 6, Paint.Dk(wall, .25f)); // skirting
            p.VGrad(0, Hh - 22, W, 22, Paint.A(Color.black, 0), Paint.A(Color.black, .18f));
        }
        else
        {
            // open air: posts + railing only (sky shows through)
            if (style == "balcony") { for (int x = 6; x < W; x += 22) p.Rect(x, fl, 5, 34, H("f7f0e1")); p.Rect(0, fl + 32, W, 6, H("f7f0e1"), 3); }
            if (style == "pool") { p.Rect(10, fl, 6, Hh - fl - 30, H("f7f0e1")); p.Rect(W - 16, fl, 6, Hh - fl - 30, H("f7f0e1")); for (int i = 0; i < 7; i++) p.Rect(i * 40, Hh - 32, 40, 32, i % 2 == 0 ? H("ff6f91") : Cream, 0); }
        }
        // floor boards
        p.Rect(0, 0, W, fl, floor);
        for (int x = 0; x < W; x += 30) p.Rect(x, 0, 2, fl, Paint.Dk(floor, .15f));
        return p.Done(key, Vector2.zero, 40);
    }

    public static Sprite SkyGradient(int season)
    {
        string key = "sky" + season; if (Paint.Has(key)) return Paint.Get(key);
        var p = new Paint(4, 128);
        Color a = season == 0 ? H("bfe8ff") : season == 1 ? H("ffcf8a") : H("3b2a6b"), b = season == 0 ? H("6fb8ff") : season == 1 ? H("ff6f91") : H("120c26");
        p.VGrad(0, 0, 4, 128, a, b); return p.Done(key, new Vector2(.5f, .5f), 4);
    }
}

public static class Icons
{
    static Color H(string h) => Paint.Hex(h);
    // small round badge icons shown above interactive furniture
    public static Sprite Get(string name)
    {
        string key = "icon_" + name; if (Paint.Has(key)) return Paint.Get(key);
        var u = new Art.U(.6f, .6f, 3);
        Color bg = name == "armed" ? H("4cd187") : name == "exit" ? H("4cd187") : name == "exitno" ? H("9a8fa6") : name == "lure" ? H("ffd34e") : name == "hide" ? H("8fb8ff") : name == "hand" ? H("ffffff") : H("ffffff");
        u.C(.3f, .3f, .3f, bg);
        var ink = Art.Ink;
        switch (name)
        {
            case "armed": u.L(.15f, .3f, .27f, .17f, .07f, Color.white).L(.27f, .17f, .46f, .43f, .07f, Color.white); break;
            case "exit": case "exitno": u.R(.14f, .12f, .22f, .36f, ink, .03f).Pg(Color.white, .3f, .2f, .3f, .42f, .5f, .31f).R(.22f, .27f, .1f, .08f, Color.white); break;
            case "lure": u.C(.22f, .18f, .07f, ink).C(.42f, .22f, .07f, ink).L(.28f, .18f, .28f, .46f, .04f, ink).L(.48f, .22f, .48f, .48f, .04f, ink).L(.28f, .46f, .48f, .48f, .05f, ink); break;
            case "hide": u.E(.3f, .3f, .2f, .12f, Color.white).C(.3f, .3f, .08f, ink).C(.32f, .32f, .025f, Color.white); break;
            case "wrench": u.L(.18f, .18f, .38f, .38f, .07f, H("6b7c86")).C(.42f, .42f, .09f, H("6b7c86")).C(.46f, .46f, .045f, Color.white); break;
            case "hand": u.C(.3f, .26f, .13f, H("ffcf9e")).R(.19f, .3f, .05f, .16f, H("ffcf9e"), .025f).R(.25f, .3f, .05f, .2f, H("ffcf9e"), .025f).R(.31f, .3f, .05f, .19f, H("ffcf9e"), .025f).R(.37f, .28f, .05f, .14f, H("ffcf9e"), .025f); break;
        }
        return u.Done(key, .5f, .3f);
    }
    public static Sprite Stairs(float run, float rise, int season)
    {
        string key = "stairs" + season + "_" + run; if (Paint.Has(key)) return Paint.Get(key);
        var u = new Art.U(run + .6f, rise + .2f, 2); Color c = season == 0 ? H("8f5b3a") : season == 1 ? H("e3c08a") : H("4a3a5a"), c2 = Paint.Dk(c, .25f);
        int n = 12; float sw = run / n, sh = rise / n;
        u.Pg(c2, 0, 0, run, rise - sh, run + .3f, rise - sh, run + .3f, rise - sh - .35f, .5f, 0);
        for (int i = 0; i < n; i++) u.R(i * sw, i * sh, sw + .02f, sh, c).R(i * sw, i * sh + sh - .05f, sw + .04f, .05f, Paint.Lt(c, .2f));
        u.L(.0f, 1.0f, run, rise + .9f, .07f, c2);
        for (int i = 0; i <= n; i += 2) u.L(i * sw + .05f, i * sh, i * sw + .05f, i * sh + 1.0f, .04f, c2);
        return u.Done(key, 0, 0);
    }
}
