using System;
using System.Collections.Generic;
using UnityEngine;

// One episode: house, props, the player (Ziggy), the neighbour (Grumbold), pets, pranks, scoring. Pure gameplay, no UI.
public class World
{
    public readonly LevelDef def; public readonly int season; public readonly bool demo;
    public Transform root, parallax; public float width; public int floors;
    public void Parallax(float camX) { if (parallax != null) parallax.localPosition = new Vector3(camX * .55f, 0, 0); }
    public float timeLeft; public int score, combos, pranksDone; public float anger;
    public bool over; public string result = ""; // "", "win", "caught", "time"
    public readonly List<string> inventory = new List<string>();
    public Action<string> toast; public Action<Vector2, string, Color> popup; public Action<float> shake; public Action<float> slowmo;
    public Action<PrankDef, bool> pranked; public Action<string> finished;

    const float FH = Art.FloorH;
    static float FloorY(int f) => f * FH;

    // ------------------------------------------------------------------ entities
    public class Prop
    {
        public PropDef d; public Transform tr; public SpriteRenderer sr, icon, eyes, glow, bait; public Art.PropArt art; public bool taken; public Prank prank;
        public float wobble; public float lureCd;
    }
    public class Prank { public PrankDef d; public Prop prop; public bool armed, done; }
    public class Actor
    {
        public Transform root, pivot; public StickMan stick;
        public Vector2 pos; public int face = 1; public Pose pose = Pose.Stand; public float phase, speed, scaleMul = 1; public bool moving;
        public float vel, faceT = 1, dustT; public int moveDir = 1; public Vector2 lastPos; public bool animInit; public SpriteRenderer shadow;
        public List<Vector2> path = new List<Vector2>();
        public int Floor => pos.y > FH * .5f ? 1 : 0;
        public bool OnStairs(World w) => w.def.stairBottom >= 0 && pos.y > .15f && pos.y < FH - .15f;
    }
    public class Pet { public PetDef d; public SpriteRenderer sr; public float cd, loud; public Vector2 pos; }

    public readonly List<Prop> props = new List<Prop>(); public readonly List<Prank> pranks = new List<Prank>(); public readonly List<Pet> pets = new List<Pet>();
    public Actor pl, nb;
    // player state
    public bool hidden, sneak; public Prop hideProp, pendingProp, setupProp; public float setupT, setupDur; SpriteRenderer progBg, progFill, tapMark; float tapMarkT;
    float stepT;
    // neighbour state
    public enum NS { Walk, Act, Rage, Detour, Investigate, Chase, Search, Caught, Lure }
    public NS ns = NS.Walk; int ri; float nT, nT2; public float sus; Prank curPrank; Vector2 lastSeen; Prop detourProp; float detourDur; Pose detourPose;
    public ActDef curAct; Prop curProp; SpriteRenderer cone, bubble, bubbleIcon, mark; TextMesh markT; float rageTotal;
    Color nbTint = Color.white; float caughtT; SpriteRenderer brawl;

    // particles
    class Part { public SpriteRenderer sr; public Vector2 v; public float life, max, s0, s1, grav, spin; public Color c; }
    readonly List<Part> parts = new List<Part>(); Transform fxRoot;

    public World(LevelDef d, bool demo)
    {
        def = d; season = d.season; this.demo = demo;
        root = new GameObject("World").transform; fxRoot = new GameObject("fx").transform; fxRoot.SetParent(root);
        width = Mathf.Max(d.rooms0.Length, d.rooms1.Length) * Art.RoomW; floors = d.HasUpper ? 2 : 1; timeLeft = d.time;
        BuildHouse();
        foreach (var pd in d.props) AddProp(pd);
        foreach (var k in d.pranks) { var p = props.Find(q => q.d.id == k.prop); var pr = new Prank { d = k, prop = p }; p.prank = pr; pranks.Add(pr); }
        foreach (var pd in d.pets) AddPet(pd);
        nb = MakeActor("Grumbold", 12, 1.22f); nb.speed = 2.3f;
        var first = props.Find(q => q.d.id == d.routine[0].prop); nb.pos = new Vector2(first.d.x, FloorY(first.d.floor)); StartAct();
        if (!demo) { pl = MakeActor("Ziggy", 14, 1.05f); pl.pos = new Vector2(d.startX, 0); pl.speed = 2.7f; }
        cone = SR("cone", ConeSprite(), Color.white, 6, root); cone.color = new Color(.88f, .12f, .12f, .28f);
        bubble = SR("bubble", Art.Bubble, Color.white, 45, root); bubble.transform.localScale = Vector3.one * .9f;
        bubbleIcon = SR("bicon", Art.White, Color.white, 46, bubble.transform); bubble.enabled = false; bubbleIcon.enabled = false;
        var mg = new GameObject("mark"); mg.transform.SetParent(root); markT = mg.AddComponent<TextMesh>(); markT.font = Art.Font; markT.fontSize = 64; markT.characterSize = .09f; markT.anchor = TextAnchor.LowerCenter; markT.fontStyle = FontStyle.Bold;
        mg.GetComponent<MeshRenderer>().material = Art.Font.material; mg.GetComponent<MeshRenderer>().sortingOrder = 47;
        progBg = SR("progbg", Art.Ring, new Color(1, 1, 1, .12f), 48, root); progBg.transform.localScale = Vector3.one * 1.15f; progBg.enabled = false;
        progFill = SR("progfill", Art.Ring, Art.Red, 49, root); progFill.enabled = false;
        tapMark = SR("tap", Art.Ring, new Color(1, 1, 1, 0), 9, root);
        brawl = SR("brawl", Art.Impact, Art.Red, 170, root); brawl.enabled = false;
        for (int i = 0; i < 4; i++) { var limb = SR("limb", i % 2 == 0 ? Art.Neighbour.arm : Art.Player.leg, Color.white, 169, brawl.transform); limb.transform.localPosition = new Vector3(Mathf.Cos(i * 1.57f) * .45f, Mathf.Sin(i * 1.57f) * .4f, 0); limb.transform.localRotation = Quaternion.Euler(0, 0, i * 90 + 45); limb.transform.localScale = Vector3.one * .45f; limb.gameObject.SetActive(false); }
    }

    public void Destroy() { if (root != null) UnityEngine.Object.Destroy(root.gameObject); }

    // ------------------------------------------------------------------ build
    SpriteRenderer SR(string n, Sprite s, Color c, int order, Transform parent)
    {
        var g = new GameObject(n); g.transform.SetParent(parent, false); var r = g.AddComponent<SpriteRenderer>(); r.sprite = s; r.color = c; r.sortingOrder = order; r.sharedMaterial = Art.Mat; return r;
    }
    SpriteRenderer Box(string n, float x, float y, float w, float h, Color c, int order)
    {
        var r = SR(n, Art.White, c, order, root); r.transform.position = new Vector3(x + w / 2, y + h / 2); r.transform.localScale = new Vector3(w, h, 1); return r;
    }
    TextMesh Label(string s, Vector2 p, float size, Color c, int order, Transform parent = null)
    {
        var g = new GameObject("lbl"); g.transform.SetParent(parent ?? root, false); g.transform.position = p; var t = g.AddComponent<TextMesh>();
        t.text = s; t.font = Art.Font; t.fontSize = 48; t.characterSize = size; t.color = c; t.anchor = TextAnchor.UpperLeft;
        var mr = g.GetComponent<MeshRenderer>(); mr.sharedMaterial = Art.Font.material; mr.sortingOrder = order; return t;
    }

    void BuildHouse()
    {
        var d = def; float top = floors * FH;
        // Near-black void, no house frame / roof / thick slab — only a thin floor line and floating windows.
        Box("bg", -80, -20, width + 160, 48, Art.Char, -100);
        if (season == 1)
        {
            Box("sea", -80, -2.0f, width + 160, 2.0f, Art.Sea, -92);
            for (int i = 0; i < 2; i++)
            {
                float ux = 2.2f + i * 11.5f;
                Box("umb", ux, 0, .08f, 2.1f, Art.Grey, -15);
                var cap = SR("umbc", Art.White, Art.Grey, -14, root);
                cap.transform.position = new Vector3(ux + .04f, 2.15f);
                cap.transform.localScale = new Vector3(1.8f, .16f, 1);
            }
        }
        else
        {
            var line = SR("skyline", Art.Skyline(season), Color.white, -90, root);
            line.color = new Color(1, 1, 1, .35f);
            line.transform.position = new Vector3(width / 2, -0.08f);
            line.transform.localScale = new Vector3((width + 40) / (512f / 48f), 1.0f, 1);
        }
        for (int f = 0; f < floors; f++)
        {
            var rooms = f == 0 ? d.rooms0 : d.rooms1;
            for (int r = 0; r < rooms.Length; r++)
            {
                var parts_ = rooms[r].Split('|');
                var rs = SR("room", Art.Room(season, parts_[1], "room_" + season + "_" + parts_[1]), Color.white, -50, root);
                rs.transform.position = new Vector3(r * Art.RoomW, FloorY(f));
            }
        }
        // ---- depth: parallax night city seen through the windows, lamp pools, moonlight, floor plane
        parallax = new GameObject("parallax").transform; parallax.SetParent(root, false);
        var sky = SR("sky", Art.NightSky(season), Color.white, -66, parallax);
        sky.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        sky.transform.localPosition = new Vector3(width * .5f, 4.6f, 0); sky.transform.localScale = new Vector3(width + 60f, 1f, 1);
        var moon = SR("moon", Art.Moon, Color.white, -65, parallax);
        moon.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
        moon.transform.localPosition = new Vector3(width * .28f, 6.2f, 0);
        for (int i = -1; i * 16f < width * .6f + 18f; i++)
        {
            var city = SR("city", Art.NightCity(season), Color.white, -64, parallax);
            city.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            city.transform.localPosition = new Vector3(i * 16f, -.2f, 0);
        }
        for (int f = 0; f < floors; f++)
        {
            float fy = FloorY(f);
            var rooms = f == 0 ? d.rooms0 : d.rooms1;
            // floor plane: a faint lit band under the line, fading into the dark
            var fp = SR("floorplane", Art.FadeDown, new Color(1, 1, 1, .045f), -30, root);
            fp.transform.position = new Vector3(width * .5f, fy - .02f - .475f); fp.transform.localScale = new Vector3(width + 4f, .95f, 1);
            var bl = SR("bounce", Art.FadeUp, new Color(1, 1, 1, .022f), -48, root);
            bl.transform.position = new Vector3(width * .5f, fy + .45f); bl.transform.localScale = new Vector3(width + 4f, .9f, 1);
            for (int r = 0; r < rooms.Length; r++)
            {
                var style = rooms[r].Split('|')[1];
                if (style == "beach" || style == "pool" || style == "balcony") continue;
                float rx = r * Art.RoomW;
                // window mask (glass is semi-transparent in the room sprite)
                var mg = new GameObject("winmask"); mg.transform.SetParent(root, false);
                var sm = mg.AddComponent<SpriteMask>(); sm.sprite = Art.White;
                mg.transform.position = new Vector3(rx + 4.06f + .975f, fy + 1.748f + .9f); mg.transform.localScale = new Vector3(1.95f, 1.8f, 1);
                // moonlight through the window onto the floor
                var beam = SR("beam", Art.MoonBeam, new Color(.72f, .80f, 1f, .07f), -47, root);
                beam.transform.position = new Vector3(rx + 5.03f, fy + 1.75f); beam.transform.localScale = new Vector3(1, 1, 1);
                var wg = SR("winglow", Art.Glow, new Color(.6f, .7f, 1f, .05f), -49, root);
                wg.transform.position = new Vector3(rx + 5.03f, fy + 2.65f); wg.transform.localScale = new Vector3(3.6f, 3.2f, 1);
                // pendant lamp with a warm-white pool (neutral, crimson stays the only accent)
                float lx = rx + 1.8f;
                Box("cord", lx - .012f, fy + 3.72f, .024f, FH - 3.72f, Art.GreyDk, -44);
                var shade = SR("lampshade", Art.LampShade, Color.white, -43, root);
                shade.transform.position = new Vector3(lx, fy + 3.5f);
                var bulb = SR("bulb", Art.Glow, new Color(1f, .95f, .82f, .55f), -42, root);
                bulb.transform.position = new Vector3(lx, fy + 3.5f); bulb.transform.localScale = new Vector3(.32f, .2f, 1);
                var cone = SR("lampcone", Art.LightCone, new Color(1f, .95f, .85f, .075f), -46, root);
                cone.transform.position = new Vector3(lx, fy + 3.5f); cone.transform.localScale = new Vector3(1f, 1f, 1);
                var halo = SR("halo", Art.Glow, new Color(1f, .95f, .85f, .06f), -49, root);
                halo.transform.position = new Vector3(lx, fy + 3.4f); halo.transform.localScale = new Vector3(2.6f, 2.0f, 1);
                var pool = SR("pool", Art.Glow, new Color(1f, .95f, .85f, .14f), -29, root);
                pool.transform.position = new Vector3(lx, fy + .02f); pool.transform.localScale = new Vector3(3.6f, .5f, 1);
            }
        }
        // Thin grey floor lines (gap at the stairs on the upper floor).
        for (int f = 0; f < floors; f++)
        {
            float y = FloorY(f) - .035f;
            float th = .07f;
            if (f == 1 && d.HasUpper && d.stairBottom >= 0)
            {
                Box("fl", -.4f, y, d.stairTop - 2.0f + .4f, th, Art.Grey, -20);
                Box("fl", d.stairTop + .3f, y, width - d.stairTop - .3f + .4f, th, Art.Grey, -20);
            }
            else Box("fl", -.4f, y, width + .8f, th, Art.Grey, -20);
        }
        if (d.HasUpper && d.stairBottom >= 0)
        {
            var st = SR("stairs", Icons.Stairs(d.stairTop - d.stairBottom, FH, season), Color.white, -10, root);
            st.transform.position = new Vector3(d.stairBottom - .05f, 0);
        }
    }


    Sprite ConeSprite()
    {
        if (Paint.Has("cone")) return Paint.Get("cone");
        var p = new Paint(256, 96);
        for (int x = 0; x < 256; x++) { float a = (1 - x / 256f) * .9f; float hh = 10 + x * .3f; p.Rect(x, 48 - hh / 2 - 2, 1, hh, new Color(1, 1, 1, a)); }
        return p.Done("cone", new Vector2(0, .5f), 48);
    }

    void AddProp(PropDef pd)
    {
        var src = Art.Prop(pd.kind);
        var p = new Prop { d = pd, art = new Art.PropArt { sprite = src.sprite, w = src.w * Art.PropS, h = src.h * Art.PropS, y = src.y * Art.PropS } };
        p.tr = new GameObject("prop_" + pd.id).transform; p.tr.SetParent(root);
        p.tr.position = new Vector3(pd.x, FloorY(pd.floor) + p.art.y);
        p.sr = SR("spr", p.art.sprite, Color.white, pd.front ? 20 : 2, p.tr); p.sr.transform.localScale = Vector3.one * Art.PropS; if (pd.flip) p.sr.flipX = true;
        p.icon = SR("icon", Icons.Get("hand"), Color.white, 40, p.tr); p.icon.transform.localScale = Vector3.one * .8f; p.icon.enabled = false;
        p.eyes = SR("eyes", Art.Player.head, Color.white, 21, p.tr); p.eyes.transform.localScale = Vector3.one * 1.15f; p.eyes.enabled = false;
        p.glow = SR("glow", Art.Glow, new Color(.88f, .12f, .12f, 0), 1, p.tr); p.glow.enabled = false;
        p.bait = SR("bait", Art.White, Color.white, 104, p.tr); p.bait.enabled = false;
        if (pd.kind != "rug" && pd.kind != "stairspot" && src.y <= 0.01f && p.art.w > .3f)
        {
            var shd = SR("pshadow", Art.Glow, new Color(0, 0, 0, .5f), 1, root);
            shd.transform.position = new Vector3(pd.x, FloorY(pd.floor) + .03f);
            shd.transform.localScale = new Vector3(p.art.w * 1.15f, .26f, 1);
        }
        props.Add(p);
    }
    void AddPet(PetDef d)
    {
        var p = new Pet { d = d, pos = new Vector2(d.x, FloorY(d.floor)) };
        p.sr = SR("pet_" + d.kind, Art.Pet(d.kind, false), Color.white, 8, root);
        float y = d.kind == "parrot" ? 1.62f : d.kind == "bat" ? FH - Art.Slab - .9f : d.kind == "gull" ? 0 : 0;
        p.sr.transform.position = new Vector3(d.x, FloorY(d.floor) + y);
        pets.Add(p);
    }

    Actor MakeActor(string name, int order, float scale)
    {
        var a = new Actor { scaleMul = scale };
        a.root = new GameObject(name).transform; a.root.SetParent(root);
        a.pivot = new GameObject("pivot").transform; a.pivot.SetParent(a.root, false);
        a.pivot.localScale = new Vector3(scale, scale, 1);
        a.stick = a.pivot.gameObject.AddComponent<StickMan>();
        a.stick.Init(order * 10, scale);
        a.shadow = SR("shadow", Art.Glow, new Color(0, 0, 0, .55f), 4, a.root);
        a.shadow.transform.localPosition = new Vector3(0, .03f, 0);
        return a;
    }

    // ------------------------------------------------------------------ helpers
    public int RoomOf(Vector2 p) => Mathf.Clamp(Mathf.FloorToInt(p.x / Art.RoomW), 0, 9);
    List<Vector2> PathTo(Vector2 from, float tx, int tf)
    {
        var l = new List<Vector2>(); int ff = from.y > FH * .5f ? 1 : 0;
        bool onSt = def.stairBottom >= 0 && from.y > .05f && from.y < FH - .05f;
        if (onSt)
        {   // finish the stair walk in the direction of the target floor
            if (tf == 1) l.Add(new Vector2(def.stairTop, FH)); else l.Add(new Vector2(def.stairBottom, 0));
            ff = tf;
        }
        if (ff != tf && def.stairBottom >= 0)
        {
            if (ff == 0) { l.Add(new Vector2(def.stairBottom, 0)); l.Add(new Vector2(def.stairTop, FH)); }
            else { l.Add(new Vector2(def.stairTop, FH)); l.Add(new Vector2(def.stairBottom, 0)); }
        }
        l.Add(new Vector2(Mathf.Clamp(tx, .45f, width - .45f), FloorY(tf)));
        return l;
    }
    // Eased acceleration / deceleration: actors ramp up, brake into their target and
    // plant-and-turn when the path reverses, instead of starting and stopping instantly.
    const float Accel = 10f, Decel = 12f;
    bool StepPath(Actor a, float speed, float dt)
    {
        a.moving = false;
        if (a.path.Count == 0) { a.vel = 0; return true; }
        float remain = 0; Vector2 p0 = a.pos; foreach (var q in a.path) { remain += (q - p0).magnitude; p0 = q; }
        var first = a.path[0] - a.pos;
        int dir = Mathf.Abs(first.x) > .01f ? (first.x > 0 ? 1 : -1) : a.moveDir;
        if (dir != a.moveDir && a.vel > .3f) a.vel *= .25f;
        a.moveDir = dir;
        float target = speed * (Mathf.Abs(first.y) > .01f ? .75f : 1f);
        float want = Mathf.Min(target, Mathf.Sqrt(2f * Decel * remain) + .45f);
        a.vel = a.vel < want ? Mathf.Min(want, a.vel + Accel * dt) : Mathf.Max(want, a.vel - Decel * dt);
        float spd = Mathf.Max(.35f, a.vel);
        while (a.path.Count > 0)
        {
            var t = a.path[0]; var dlt = t - a.pos; float dist = dlt.magnitude;
            if (dist < .02f) { a.pos = t; a.path.RemoveAt(0); continue; }
            float sp = spd; float mv = sp * dt;
            if (Mathf.Abs(dlt.x) > .01f) a.face = dlt.x > 0 ? 1 : -1;
            a.moving = true;
            if (mv >= dist) { a.pos = t; a.path.RemoveAt(0); dt -= dist / sp; if (dt <= 0) break; continue; }
            a.pos += dlt / dist * mv; break;
        }
        return a.path.Count == 0;
    }

    public Prop PropAt(Vector2 w)
    {
        Prop best = null; float bd = 99;
        foreach (var p in props)
        {
            if (p.d.kind == "stairspot" && p.prank == null) continue;
            float hw = Mathf.Max(.55f, p.art.w / 2 + .15f), y0 = FloorY(p.d.floor) + p.art.y - .2f, y1 = FloorY(p.d.floor) + p.art.y + Mathf.Max(.8f, p.art.h) + .5f;
            if (p.d.kind == "stairspot") { hw = .7f; y0 = 1.2f; y1 = 3.6f; }
            if (Mathf.Abs(w.x - p.d.x) < hw && w.y > y0 && w.y < y1)
            {
                float d = Mathf.Abs(w.x - p.d.x) - (Interactive(p) ? 1 : 0);
                if (d < bd) { bd = d; best = p; }
            }
        }
        return best;
    }
    bool Interactive(Prop p) => p.d.exit || p.d.hide || p.d.lure || (p.d.gives != null && !p.taken) || (p.prank != null && !p.prank.done && !p.prank.armed);

    // ------------------------------------------------------------------ input
    public void Tap(Vector2 w)
    {
        if (demo || over || pl == null || ns == NS.Caught) return;
        var p = PropAt(w);
        if (hidden)
        {
            Unhide();
            if (p == hideProp) return;
        }
        CancelSetup();
        if (p != null && (Interactive(p) || p.d.exit))
        {
            pendingProp = p; float tx = p.d.kind == "stairspot" ? p.d.x : p.d.x;
            int tf = p.d.floor;
            if (p.d.kind == "stairspot") { pl.path.Clear(); pl.path.Add(new Vector2(p.d.x, (p.d.x - def.stairBottom) / (def.stairTop - def.stairBottom) * FH)); if (pl.pos.y > FH * .5f) pl.path.Insert(0, new Vector2(def.stairTop, FH)); else if (pl.pos.y < .05f) pl.path.Insert(0, new Vector2(def.stairBottom, 0)); }
            else pl.path = PathTo(pl.pos, tx, tf);
            MarkTap(new Vector2(tx, FloorY(tf)));
            return;
        }
        pendingProp = null;
        int f = (floors > 1 && w.y > FH - .2f) ? 1 : 0;
        pl.path = PathTo(pl.pos, w.x, f);
        MarkTap(new Vector2(Mathf.Clamp(w.x, .45f, width - .45f), FloorY(f)));
    }
    void MarkTap(Vector2 p) { tapMark.transform.position = p + new Vector2(0, .05f); tapMarkT = 1; Sfx.Play("click", .5f); }

    void Arrive(Prop p)
    {
        pendingProp = null;
        if (p.d.exit)
        {
            if (pranksDone >= def.min) { Finish("win"); return; }
            toast?.Invoke("Pull at least " + def.min + " pranks before you leave! (" + pranksDone + "/" + def.min + ")"); return;
        }
        var k = p.prank;
        if (k != null && !k.done && !k.armed)
        {
            if (k.d.item == null || inventory.Contains(k.d.item)) { StartSetup(p); return; }
            if (p.d.gives != null && !p.taken) { Take(p); return; }
            toast?.Invoke("You need: " + Levels.Items[k.d.item]); popup?.Invoke(pl.pos + new Vector2(0, 2.2f), "Need " + Levels.Items[k.d.item] + "!", Art.Yellow); return;
        }
        if (p.d.gives != null && !p.taken) { Take(p); return; }
        if (p.d.lure) { UseLure(p); return; }
        if (p.d.hide) { Hide(p); return; }
    }
    void Take(Prop p)
    {
        p.taken = true; inventory.Add(p.d.gives); Sfx.Play("pickup"); pl.pose = Pose.Use; nT2 = .4f;
        popup?.Invoke(new Vector2(p.d.x, FloorY(p.d.floor) + p.art.y + p.art.h + .3f), "+ " + Levels.Items[p.d.gives], Color.white);
        Burst(new Vector2(p.d.x, FloorY(p.d.floor) + p.art.y + p.art.h * .6f), 8, Art.Yellow, 2.5f, .5f, Art.Star, .25f);
        p.wobble = .4f;
    }
    void StartSetup(Prop p) { setupProp = p; setupT = 0; setupDur = p.prank.d.setup; pl.pose = Pose.Use; pl.face = p.d.x >= pl.pos.x ? 1 : -1; }
    void CancelSetup() { if (setupProp != null) { setupProp = null; progBg.enabled = progFill.enabled = false; } }
    void FinishSetup()
    {
        var p = setupProp; setupProp = null; progBg.enabled = progFill.enabled = false; pl.pose = Pose.Stand;
        p.prank.armed = true; if (p.prank.d.item != null) inventory.Remove(p.prank.d.item);
        Sfx.Play("armed"); Burst(new Vector2(p.d.x, FloorY(p.d.floor) + p.art.y + p.art.h * .5f), 10, Art.Green, 2.5f, .6f, Art.Star, .22f);
        popup?.Invoke(new Vector2(p.d.x, FloorY(p.d.floor) + p.art.y + p.art.h + .4f), "PRANK SET!", Art.Green); p.wobble = .5f;
        if (pranks.TrueForAll(q => q.armed || q.done)) toast?.Invoke("Every prank is set! Now stay out of sight and enjoy the show.");
    }
    void Hide(Prop p) { hidden = true; hideProp = p; pl.root.gameObject.SetActive(false); p.eyes.enabled = true; p.wobble = .4f; Sfx.Play("hide"); }
    void Unhide() { if (!hidden) return; hidden = false; pl.root.gameObject.SetActive(true); if (hideProp != null) { hideProp.eyes.enabled = false; hideProp.wobble = .3f; } hideProp = null; Sfx.Play("hide", .6f); }
    void UseLure(Prop p)
    {
        if (p.lureCd > 0) { toast?.Invoke("Give it a moment before you use that again."); return; }
        p.lureCd = 14; p.wobble = 1.2f; Sfx.Play(p.d.kind == "phone" ? "squawk" : "radio", .8f, p.d.kind == "phone" ? 1.6f : 1);
        popup?.Invoke(new Vector2(p.d.x, FloorY(p.d.floor) + p.art.h + .4f), p.d.kind == "phone" ? "RING RING!" : p.d.kind == "organ" ? "DUM DUM DUMMM!" : "LOUD MUSIC!", Art.Yellow);
        for (int i = 0; i < 6; i++) Burst(new Vector2(p.d.x, FloorY(p.d.floor) + p.art.h * .8f), 1, Art.Yellow, 1.6f, 1.4f, Icons.Get("lure"), .35f, -1.5f);
        if (ns == NS.Walk || ns == NS.Act || ns == NS.Search || ns == NS.Investigate) GoDetour(p, 4f, Pose.Use, NS.Lure);
    }

    // ------------------------------------------------------------------ update
    public void Update(float dt)
    {
        if (root == null) return;
        if (!over && !demo)
        {
            timeLeft -= dt;
            if (timeLeft <= 0) { timeLeft = 0; Finish(pranksDone >= def.min ? "win" : "time"); }
        }
        if (!demo && pl != null && ns != NS.Caught) UpdatePlayer(dt);
        UpdateNeighbour(dt);
        UpdatePets(dt);
        UpdateProps(dt);
        Animate(nb, dt); if (pl != null) Animate(pl, dt);
        UpdateParts(dt);
        if (!over && ns != NS.Rage) anger = Mathf.Max(0, anger - dt * .075f);
        tapMarkT = Mathf.Max(0, tapMarkT - dt * 2); tapMark.color = new Color(1, 1, 1, tapMarkT * .8f); tapMark.transform.localScale = Vector3.one * (.25f + (1 - tapMarkT) * .35f) * new Vector3(1, .45f, 1).x; tapMark.transform.localScale = new Vector3(.3f + (1 - tapMarkT) * .4f, (.3f + (1 - tapMarkT) * .4f) * .4f, 1);
    }

    void UpdatePlayer(float dt)
    {
        if (over) { pl.moving = false; return; }
        nT2 -= dt;
        if (setupProp != null)
        {
            setupT += dt; pl.moving = false; pl.pose = Pose.Use;
            progBg.enabled = progFill.enabled = true; var pp = pl.pos + new Vector2(0, 2.35f);
            progBg.transform.position = pp; progFill.transform.position = pp; float k = setupT / setupDur; progBg.transform.localScale = Vector3.one * 1.2f; progFill.transform.localScale = Vector3.one * (.35f + .85f * k);
            stepT -= dt; if (stepT <= 0) { stepT = .5f; Sfx.Play("setup", .5f); }
            if (setupT >= setupDur) FinishSetup();
            return;
        }
        if (hidden) return;
        bool wasMoving = pl.path.Count > 0;
        bool done = StepPath(pl, pl.speed * (sneak ? .55f : 1f), dt);
        if (pl.moving) { pl.pose = Pose.Stand; stepT -= dt; if (stepT <= 0) { stepT = sneak ? .5f : .3f; Sfx.Play("step", sneak ? .15f : .4f, UnityEngine.Random.Range(.9f, 1.1f)); } }
        else if (nT2 <= 0) pl.pose = Pose.Stand;
        if (wasMoving && done && pendingProp != null) Arrive(pendingProp);
        else if (!wasMoving && pendingProp != null && Mathf.Abs(pl.pos.x - pendingProp.d.x) < .1f) Arrive(pendingProp);
    }

    // --------------------------------------------------- neighbour AI
    void StartAct()
    {
        curAct = def.routine[ri % def.routine.Count]; curProp = props.Find(q => q.d.id == curAct.prop);
        ns = NS.Walk; nb.path = PathTo(nb.pos, curProp.d.x, curProp.d.floor); nb.pose = Pose.Stand;
    }
    public ActDef NextAct => def.routine[(ri + (ns == NS.Act ? 1 : 0)) % def.routine.Count];
    public Prop PropOf(string id) => props.Find(q => q.d.id == id);
    void GoDetour(Prop p, float dur, Pose pose, NS kind)
    {
        detourProp = p; detourDur = dur; detourPose = pose; ns = kind; nT = -1; nb.path = PathTo(nb.pos, p.d.x + (kind == NS.Investigate ? -nb.face * .9f : 0), p.d.floor); nb.pose = Pose.Stand;
    }
    void Resume() { StartAct(); }

    bool Blind => (ns == NS.Act && curAct != null && curAct.blind) || ns == NS.Rage || ns == NS.Caught || (ns == NS.Detour && detourPose == Pose.Bath);
    public bool Sees()
    {
        if (pl == null || hidden || over || Blind) return false;
        if (Mathf.Abs(pl.pos.y - nb.pos.y) > 1.3f) return false;
        if (RoomOf(pl.pos) != RoomOf(nb.pos) && Mathf.Abs(pl.pos.x - nb.pos.x) > .8f) return false;
        float dx = pl.pos.x - nb.pos.x;
        return Mathf.Abs(dx) < .7f || Mathf.Sign(dx) == nb.face;
    }

    void UpdateNeighbour(float dt)
    {
        if (ns == NS.Caught)
        {
            caughtT += dt; nb.moving = false;
            // No spinning starburst or leftover limb-segment "bones" — clean streaks were
            // spawned in Caught(), and both figures stay visible under GOTCHA.
            brawl.enabled = false; foreach (Transform l in brawl.transform) l.gameObject.SetActive(false);
            if (pl != null) { pl.root.gameObject.SetActive(true); pl.moving = false; pl.path.Clear(); }
            nb.root.gameObject.SetActive(true);
            if (caughtT > 1.8f && !over) Finish("caught");
            return;
        }
        float speed = nb.speed * (ns == NS.Chase ? 1.55f : 1f);
        if (anger > .5f && ns == NS.Walk) speed *= 1.15f;
        // detection (not during demo)
        if (!demo && pl != null)
        {
            bool sees = Sees();
            if (ns != NS.Chase)
            {
                if (sees) { if (sus <= 0) Sfx.Play("huh", .7f); sus += dt / .45f; lastSeen = pl.pos; }
                else sus = Mathf.Max(0, sus - dt * 1.2f);
                if (sus >= 1) { ns = NS.Chase; sus = 1; nb.pose = Pose.Stand; nb.pivot.localRotation = Quaternion.identity; Sfx.Play("spot"); slowmo?.Invoke(.35f); shake?.Invoke(.25f); popup?.Invoke(new Vector2(nb.pos.x + nb.face * .85f, ActorTop(nb) + .22f), "HEY!", Color.white); CancelSetup(); }
            }
            else
            {
                if (sees) lastSeen = pl.pos;
                if (hidden && !sees) { ns = NS.Search; nT = 3f; nb.path = PathTo(nb.pos, lastSeen.x, lastSeen.y > FH * .5f ? 1 : 0); popup?.Invoke(nb.pos + new Vector2(0, 2.6f), "Where'd he go?!", Color.white); }
            }
        }
        switch (ns)
        {
            case NS.Walk:
                { var prev = nb.pos; bool arrived = StepPath(nb, speed, dt); CheckPass(prev); if (ns != NS.Walk) break;
                if (arrived)
                {
                    ns = NS.Act; nT = curAct.dur; nb.pose = curAct.pose; if (curAct.face != 0) nb.face = curAct.face;
                    var k = curProp.prank; if (k != null && k.armed) Trigger(k);
                    else if (curProp.d.link != null) { var lk = PropOf(curProp.d.link)?.prank; if (lk != null && lk.armed) Trigger(lk); }
                } }
                break;
            case NS.Act:
                nT -= dt; if (nT <= 0) { ri++; StartAct(); }
                break;
            case NS.Detour: case NS.Lure: case NS.Investigate:
                if (nT < 0)
                {
                    var prev = nb.pos; bool arrived = StepPath(nb, speed, dt); CheckPass(prev); if (ns == NS.Rage) break;
                    if (arrived)
                    {
                        nT = detourDur; nb.pose = detourPose; nT2 = 0;
                        if (ns == NS.Lure || ns == NS.Detour) nb.face = detourProp.d.x >= nb.pos.x ? 1 : -1;
                        if (ns == NS.Lure && detourProp.prank != null && detourProp.prank.armed) Trigger(detourProp.prank);
                    }
                }
                else
                {
                    nT -= dt;
                    if (ns == NS.Investigate) { nT2 -= dt; if (nT2 <= 0) { nT2 = .8f; nb.face = -nb.face; } }
                    if (nT <= 0) { if (ns == NS.Detour) ri++; Resume(); }
                }
                break;
            case NS.Rage:
                nT -= dt; RageFx(dt);
                if (nT <= 0)
                {
                    nb.pivot.localRotation = Quaternion.identity; nb.pivot.localPosition = Vector3.zero; nbTint = Color.white;
                    var after = curPrank != null && curPrank.d.after != null ? PropOf(curPrank.d.after) : null;
                    var linked = curProp != null && curProp.d.link != null ? PropOf(curProp.d.link)?.prank : null;
                    if (after != null) GoDetour(after, curPrank.d.afterDur, Pose.Use, NS.Detour);
                    else if (rageFromWalk) StartAct();                                   // tripped on the way: carry on to the same activity
                    else if (linked != null && linked.armed && curPrank.prop == curProp) StartAct(); // sits back down -> linked prank (combo!)
                    else { ri++; StartAct(); }
                }
                break;
            case NS.Chase:
                nb.path = PathTo(nb.pos, lastSeen.x, lastSeen.y > FH * .5f ? 1 : 0);
                StepPath(nb, speed, dt);
                if (!hidden && (pl.pos - nb.pos).magnitude < .65f) Caught();
                else if (hidden && (hideProp.d.x - nb.pos.x) * nb.face > -0.2f && Mathf.Abs(hideProp.d.x - nb.pos.x) < .65f && Mathf.Abs(FloorY(hideProp.d.floor) - nb.pos.y) < .5f) { Unhide(); Caught(); }
                else if (nb.path.Count == 0 && hidden) { ns = NS.Search; nT = 3f; }
                break;
            case NS.Search:
                if (StepPath(nb, nb.speed, dt)) { nb.pose = Pose.Look; nT -= dt; nT2 -= dt; if (nT2 <= 0) { nT2 = .7f; nb.face = -nb.face; } if (nT <= 0) { sus = 0; popup?.Invoke(new Vector2(nb.pos.x, ActorTop(nb) + .2f), "Hmph.", Color.white); StartAct(); } }
                break;
        }
        // vision cone + thought bubble + marks
        bool showCone = !Blind && ns != NS.Caught && !demo;
        cone.enabled = showCone;
        if (showCone)
        {
            float roomEdge = nb.face > 0 ? (RoomOf(nb.pos) + 1) * Art.RoomW : RoomOf(nb.pos) * Art.RoomW; float len = Mathf.Max(.3f, Mathf.Abs(roomEdge - nb.pos.x));
            float headY = StickMan.HipY * nb.scaleMul + StickMan.Body * nb.scaleMul + StickMan.HeadLift * nb.scaleMul;
            cone.transform.position = nb.pos + new Vector2(nb.face * .28f * nb.scaleMul, headY); cone.transform.localScale = new Vector3(nb.face * len / (256f / 48f) * 1.15f, 1.2f, 1);
            cone.color = Color.Lerp(new Color(.88f, .12f, .12f, .22f), new Color(.88f, .12f, .12f, .7f), ns == NS.Chase ? 1 : sus);
        }
        string m = ns == NS.Chase ? "!" : sus > 0.05f ? "?" : ns == NS.Search ? "?" : ns == NS.Act && curAct.pose == Pose.Lie && curAct.blind ? "z" : "";
        markT.text = m; markT.color = m == "!" ? Art.Red : Color.white;
        float markY = ActorTop(nb) + (m == "!" ? .28f : .10f) + Mathf.Sin(Time.time * 6) * .05f;
        float markX = nb.pos.x + (m == "!" ? -nb.face * .15f - .35f : nb.face * .12f);
        markT.transform.position = new Vector3(markX, markY, 0);
        markT.characterSize = m == "!" ? .12f : .055f + sus * .02f;
        bool showBubble = ns == NS.Walk && !demo;
        bubble.enabled = bubbleIcon.enabled = showBubble;
        if (showBubble)
        {
            bubble.transform.position = nb.pos + new Vector2(nb.face * -.9f, ActorTop(nb) + .15f); var art = curProp.art;
            bubbleIcon.sprite = art.sprite; float s = .8f / Mathf.Max(art.w, art.h); bubbleIcon.transform.localScale = Vector3.one * s / .9f;
            bubbleIcon.transform.localPosition = new Vector3(.05f, .1f - art.h * s / .9f / 2f + .05f, 0);
        }
    }

    void CheckPass(Vector2 prev)
    {
        foreach (var k in pranks)
        {
            if (!k.armed) continue; var p = k.prop; if (!p.d.pass) continue;
            if (p.d.kind == "stairspot") { float mid = FH * .5f; if ((nb.pos.y > 1.2f && nb.pos.y < FH - 1.2f) || (prev.y - mid) * (nb.pos.y - mid) < 0) Trigger(k); }
            else if (Mathf.Abs(nb.pos.y - FloorY(p.d.floor)) < .1f && (Mathf.Abs(nb.pos.x - p.d.x) < .35f || (prev.x - p.d.x) * (nb.pos.x - p.d.x) < 0)) Trigger(k);
            if (ns == NS.Rage) return;
        }
    }

    bool rageFromWalk, slipDust;
    void Trigger(Prank k)
    {
        rageFromWalk = ns == NS.Walk || ns == NS.Detour || ns == NS.Lure || ns == NS.Investigate;
        if (ns == NS.Detour || ns == NS.Lure || ns == NS.Investigate) rageFromWalk = nT < 0 || ns == NS.Lure;
        k.armed = false; k.done = true; pranksDone++; curPrank = k;
        bool combo = anger > .12f; score += k.d.pts; if (combo) { combos++; score += Levels.ComboBonus; }
        anger = Mathf.Min(1, anger + .62f);
        ns = NS.Rage; nT = rageTotal = 2.6f; nb.path.Clear(); nb.pose = k.d.fx == Fx.Slip || k.d.fx == Fx.Fall ? Pose.Stand : nb.pose == Pose.Lie || nb.pose == Pose.Bath ? nb.pose : Pose.Stand;
        nb.moving = false; nT2 = 0;
        var pos = nb.pos;
        string snd = k.d.fx switch { Fx.Slip => "boing", Fx.Fall => "crash", Fx.Soak => "splash", Fx.Freeze => "splash", Fx.Burn => "boom", Fx.Boom => "boom", Fx.Zap => "zap", Fx.Sneeze => "sneeze", Fx.Scare => "scream", Fx.Gas => "fart", Fx.Sticky => "boing", _ => "grumble" };
        Sfx.Play(snd); Sfx.Play("grumble", .7f, .9f); Sfx.Play("laugh", .8f);
        shake?.Invoke(k.d.fx == Fx.Boom || k.d.fx == Fx.Fall ? .5f : .3f); slowmo?.Invoke(.25f);
        k.prop.wobble = 1;
        pranked?.Invoke(k.d, combo);
        if (combo) popup?.Invoke(pos + new Vector2(0, 1.85f), "COMBO x" + combos + "\n+" + Levels.ComboBonus, Color.white);
        else popup?.Invoke(pos + new Vector2(0, 1.7f), k.d.name.ToUpper() + "!", Color.white);
        ImpactStreaks(pos + new Vector2(0, .85f));
        RingFlash(pos + new Vector2(0, .85f));
        slipDust = false;
        // Held red '!' next to the action, like concept 2.
        HeldBang(pos + new Vector2(.55f, 1.15f));
    }
    static Color FxCol(Fx f) => Art.Red;

    void RageFx(float dt)
    {
        var fx = curPrank.d.fx; float t = rageTotal - nT;
        switch (fx)
        {
            case Fx.Slip: case Fx.Fall:
                if (!slipDust && t > .52f) { slipDust = true; Burst(nb.pos + new Vector2(0, .08f), 7, new Color(1, 1, 1, .28f), 1.8f, .55f, Art.Puff, .32f, -.8f); shake?.Invoke(.25f); }
                break;
            case Fx.Soak: case Fx.Freeze:
                if (UnityEngine.Random.value < dt * 14) Burst(nb.pos + new Vector2(UnityEngine.Random.Range(-.5f, .5f), 2.3f), 1, Art.Red, .4f, .5f, Art.Drop, .16f, -7); break;
            case Fx.Burn: case Fx.Boom:
                if (UnityEngine.Random.value < dt * 10) Burst(nb.pos + new Vector2(0, 1.6f), 1, Art.Red, 1.4f, .45f, Art.Impact, .35f, 0); break;
            case Fx.Zap:
                if (UnityEngine.Random.value < dt * 12) Burst(nb.pos + new Vector2(0, 1.4f), 1, Art.Red, 2.5f, .3f, Art.Bang, .2f, 0); break;
            case Fx.Sneeze:
                if (UnityEngine.Random.value < dt * 10) Burst(nb.pos + new Vector2(nb.face * .9f, 1.9f), 1, Color.white, 2f, .4f, Art.Puff, .25f, 0); break;
            case Fx.Gas:
                if (UnityEngine.Random.value < dt * 10) Burst(nb.pos + new Vector2(UnityEngine.Random.Range(-.5f, .5f), .7f), 1, new Color(1, 1, 1, .5f), .8f, .8f, Art.Puff, .35f, -1); break;
        }
    }

    static Vector2 Random2(float r) => new Vector2(UnityEngine.Random.Range(-r, r), UnityEngine.Random.Range(-r, r));
    void Caught()
    {
        if (ns == NS.Caught) return;
        ns = NS.Caught; caughtT = 0; nb.path.Clear(); nb.pose = Pose.Stand; nb.pivot.localRotation = Quaternion.identity; nb.pivot.localPosition = Vector3.zero; CancelSetup(); pendingProp = null; if (pl != null) pl.path.Clear();
        if (pl != null) pl.root.gameObject.SetActive(false);
        nb.pos = new Vector2(pl.pos.x - nb.face * .3f, nb.pos.y);
        Sfx.Play("caught"); Sfx.Play("grumble", 1, 1.2f); shake?.Invoke(.6f); slowmo?.Invoke(.5f);
        popup?.Invoke(new Vector2(nb.pos.x, ActorTop(nb) + .35f), "GOTCHA!", Art.Red); ImpactStreaks(nb.pos + new Vector2(0, .9f)); HeldBang(nb.pos + new Vector2(.45f, 1.35f));
    }

    void Finish(string r)
    {
        if (over) return; over = true; result = r; CancelSetup();
        if (r == "win") { Sfx.Play("win"); Sfx.Play("cheer", .8f); }
        else if (r == "time") Sfx.Play("fail");
        finished?.Invoke(r);
    }

    void UpdatePets(float dt)
    {
        foreach (var p in pets)
        {
            p.cd -= dt; p.loud -= dt;
            bool near = pl != null && !hidden && !sneak && pl.moving && Mathf.Abs(pl.pos.y - p.pos.y) < 1.2f && Mathf.Abs(pl.pos.x - p.pos.x) < 2.0f;
            if (near && p.cd <= 0 && !demo && !over)
            {
                p.cd = 6; p.loud = 1.4f;
                string snd = p.d.kind == "dog" ? "bark" : "squawk"; Sfx.Play(snd, 1, p.d.kind == "bat" ? 1.8f : p.d.kind == "gull" ? 1.3f : p.d.kind == "cat" ? .7f : 1);
                string word = p.d.kind == "dog" ? "WOOF! WOOF!" : p.d.kind == "parrot" ? "SQUAWK! INTRUDER!" : p.d.kind == "gull" ? "SKRAAA!" : p.d.kind == "bat" ? "EEEEK!" : "MRRROWW!";
                popup?.Invoke(p.pos + new Vector2(0, 2.2f), word, Color.white);
                if (ns == NS.Walk || ns == NS.Act || ns == NS.Search) { GoDetour(new Prop { d = new PropDef { x = p.d.x, floor = p.d.floor } }, 3f, Pose.Look, NS.Investigate); nT2 = .8f; toast?.Invoke("The noise woke him up! Grumbold is coming to check. Use SNEAK near pets."); }
            }
            p.sr.sprite = Art.Pet(p.d.kind, p.loud > 0);
            float bob = p.loud > 0 ? Mathf.Abs(Mathf.Sin(Time.time * 18)) * .12f : Mathf.Sin(Time.time * 2 + p.d.x) * .02f;
            float y = p.d.kind == "parrot" ? 1.62f : p.d.kind == "bat" ? FH - Art.Slab - .9f : 0;
            p.sr.transform.position = new Vector3(p.d.x, FloorY(p.d.floor) + y + bob);
            if (p.d.kind == "bat") p.sr.flipY = p.loud <= 0;
            if (pl != null) p.sr.flipX = p.d.kind != "bat" && pl.pos.x < p.pos.x;
        }
    }

    void UpdateProps(float dt)
    {
        float t = Time.time;
        foreach (var p in props)
        {
            p.lureCd -= dt;
            if (p.wobble > 0) { p.wobble -= dt; float w = Mathf.Sin(p.wobble * 24) * p.wobble * .08f; p.sr.transform.localScale = new Vector3(Art.PropS * (1 + w), Art.PropS * (1 - w), 1); } else p.sr.transform.localScale = Vector3.one * Art.PropS;
            if (p.eyes.enabled) p.eyes.transform.localPosition = new Vector3(0, p.art.h * .62f, 0);
            bool armed = p.prank != null && p.prank.armed;
            bool hideGlow = p.d.hide && (ns == NS.Chase || (hidden && hideProp == p));
            if (p.glow != null)
            {
                p.glow.enabled = armed || hideGlow;
                if (p.glow.enabled)
                {
                    float pulse = .45f + Mathf.Sin(t * 5) * .12f;
                    p.glow.color = new Color(.88f, .12f, .12f, hideGlow ? pulse : .55f);
                    float gy = p.d.kind == "rug" ? .16f : (p.prank != null && p.prank.d.item != null ? SeatY(p) : p.art.h * .4f);
                    float gx = hideGlow || p.d.kind == "rug" ? 0 : (p.prank != null && p.prank.d.item != null ? .35f : 0);
                    p.glow.transform.localPosition = new Vector3(gx, hideGlow ? p.art.h * .5f : gy, 0);
                    if (!hideGlow && p.prank != null && p.prank.d.item != null) p.glow.sortingOrder = 124;
                    float gs = hideGlow ? Mathf.Max(p.art.w, p.art.h) * 1.12f : .95f;
                    p.glow.transform.localScale = Vector3.one * gs;
                }
            }
            if (p.bait != null)
            {
                bool showBait = armed && p.prank.d.item != null;
                p.bait.enabled = showBait;
                if (showBait)
                {
                    p.bait.sprite = Art.Item(p.prank.d.item);
                    p.bait.transform.localPosition = new Vector3(p.d.kind == "rug" ? 0 : .35f, p.d.kind == "rug" ? .20f : SeatY(p), 0);
                    p.bait.transform.localScale = Vector3.one * .95f;
                }
            }
            string ic = null; Color col = Color.white;
            if (demo) ic = null;
            else if (p.d.exit) ic = pranksDone >= def.min ? "exit" : "exitno";
            else if (armed) ic = (p.prank.d.item != null) ? null : "armed";
            else if (p.prank != null && !p.prank.done) { ic = p.prank.d.item == null || inventory.Contains(p.prank.d.item) ? "wrench" : "need"; }
            else if (p.d.gives != null && !p.taken) ic = "give";
            else if (p.d.lure) ic = "lure";
            else if (p.d.hide) ic = hidden && hideProp == p ? null : "hide";
            p.icon.enabled = ic != null;
            if (ic == null) continue;
            if (ic == "need") { p.icon.sprite = Art.Item(p.prank.d.item); col = new Color(1, 1, 1, .45f); }
            else if (ic == "give") p.icon.sprite = Art.Item(p.d.gives);
            else p.icon.sprite = Icons.Get(ic);
            float sc = ic == "need" || ic == "give" ? .5f : .55f;
            if (ic == "hide" || ic == "exitno") col.a = .6f;
            if (ic == "need") col.a = .35f;
            p.icon.color = col; p.icon.transform.localScale = Vector3.one * sc;
            float top = p.d.kind == "stairspot" ? 2.6f : p.art.h + .32f; if (p.d.kind == "rug") top = .9f;
            p.icon.transform.localPosition = new Vector3(0, top + Mathf.Sin(t * 2.2f + p.d.x) * .05f, 0);
        }
    }

    // --------------------------------------------------- stick-figure animation (IK mesh, see Stick.cs)
    void Animate(Actor a, float dt)
    {
        if (a == null || a.stick == null || dt <= 0) return;
        if (!a.animInit) { a.lastPos = a.pos; a.faceT = a.face; a.animInit = true; }
        Vector2 dlt = a.pos - a.lastPos; a.lastPos = a.pos;
        float meas = dlt.magnitude / dt; if (meas > 9f) meas = 0;   // teleports (level reset / debug)
        a.root.position = new Vector3(a.pos.x, a.pos.y, 0);
        a.pivot.localScale = new Vector3(a.scaleMul, a.scaleMul, 1);
        a.pivot.localRotation = Quaternion.identity; a.pivot.localPosition = Vector3.zero;
        // Smooth turn: facing eases through 0 so the figure narrows to a front-on read.
        a.faceT = Mathf.MoveTowards(a.faceT, a.face, dt / .17f);
        a.stick.facing = Mathf.Sin(a.faceT * Mathf.PI * .5f);
        bool chase = a == nb && ns == NS.Chase;
        bool rage = a == nb && ns == NS.Rage;
        var fx = rage && curPrank != null ? curPrank.d.fx : Fx.Rage;
        float rageT = rage ? (rageTotal - nT) : 0;
        bool sneakNow = a == pl && sneak;
        if ((a.pose == Pose.Sit || a.pose == Pose.Bath) && a == nb && curProp != null)
            a.stick.seatY = Mathf.Clamp(SeatY(curProp) / Mathf.Max(.01f, a.scaleMul), .45f, 1.15f);
        a.stick.Tick(dt, meas / a.scaleMul, sneakNow, chase, a.OnStairs(this), a.pose, rage, fx, rageT, a.face);
        if (a == nb) a.stick.SetOrder(a.pose == Pose.Bath ? 15 : 110);
        // Contact shadow: widens with the pose, shrinks and fades when airborne.
        float lift = a.stick.AirLift;
        float w = (a.stick.Extent * 1.05f + .35f) * a.scaleMul * (1 - .45f * lift);
        a.shadow.transform.localScale = new Vector3(w, .2f * a.scaleMul * (1 - .3f * lift), 1);
        a.shadow.color = new Color(0, 0, 0, .55f * (1 - .55f * lift));
        a.shadow.enabled = !a.OnStairs(this);
        // Run dust.
        if (chase && meas > 1f) { a.dustT -= dt; if (a.dustT <= 0) { a.dustT = .2f; Burst(a.pos + new Vector2(-a.face * .25f, .06f), 1, new Color(1, 1, 1, .22f), .5f, .5f, Art.Puff, .2f, -.3f); } }
    }

    static float SeatY(Prop p)
    {
        if (p == null) return .7f;
        if (p.d.kind == "rug") return .18f;
        // Seat / cushion height is about half the furniture's visual back.
        return Mathf.Clamp(p.art.h * .48f, .45f, 1.35f);
    }
    float ActorTop(Actor a)
    {
        if (a == null) return 2f;
        if (a.pose == Pose.Lie) return a.pos.y + 1.05f * a.scaleMul;
        if (a.pose == Pose.Sit || a.pose == Pose.Bath)
            return a.pos.y + (a.stick.seatY + StickMan.Body + StickMan.HeadLift + StickMan.HeadR) * a.scaleMul;
        return a.pos.y + StickMan.Height * a.scaleMul;
    }

    // --------------------------------------------------- particles
    public void Burst(Vector2 at, int n, Color c, float spd, float life, Sprite s, float size, float grav = -5)
    {
        for (int i = 0; i < n; i++)
        {
            Part p = parts.Find(q => q.life <= 0);
            if (p == null) { if (parts.Count > 260) return; p = new Part { sr = SR("p", s, c, 150, fxRoot) }; parts.Add(p); }
            p.sr.enabled = true; p.sr.sprite = s; p.c = c; float a = UnityEngine.Random.value * Mathf.PI * 2; float v = spd * UnityEngine.Random.Range(.4f, 1f);
            p.v = new Vector2(Mathf.Cos(a) * v, Mathf.Abs(Mathf.Sin(a)) * v * .9f + (grav < 0 ? spd * .3f : 0)); if (n == 1) p.v *= .5f;
            p.life = p.max = life * UnityEngine.Random.Range(.7f, 1.2f); p.s0 = size; p.s1 = size * .4f; p.grav = grav; p.spin = UnityEngine.Random.Range(-200f, 200f);
            p.sr.transform.position = at;
        }
    }
    void ImpactStreaks(Vector2 at)
    {
        // Straight tapered red strokes radiating from the hit, no spin, no starburst sprites.
        int n = 6;
        for (int i = 0; i < n; i++)
        {
            float ang = 15f + i * (360f / n) + UnityEngine.Random.Range(-8f, 8f);
            Part p = parts.Find(q => q.life <= 0);
            if (p == null) { if (parts.Count > 260) return; p = new Part { sr = SR("p", Art.Streak, Art.Red, 150, fxRoot) }; parts.Add(p); }
            p.sr.enabled = true; p.sr.sprite = Art.Streak; p.c = Art.Red;
            float rad = ang * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            p.v = dir * UnityEngine.Random.Range(.08f, .18f);
            p.life = p.max = UnityEngine.Random.Range(.65f, .9f); p.s0 = UnityEngine.Random.Range(.55f, .75f); p.s1 = p.s0 * .9f; p.grav = 0; p.spin = 0;
            p.sr.transform.position = at + dir * .22f;
            p.sr.transform.localRotation = Quaternion.Euler(0, 0, ang - 90f);
            p.sr.transform.localScale = Vector3.one * p.s0;
            p.sr.color = Art.Red;
        }
    }
    void RingFlash(Vector2 at)
    {
        for (int i = 0; i < 2; i++)
        {
            Part p = parts.Find(q => q.life <= 0);
            if (p == null) { if (parts.Count > 260) return; p = new Part { sr = SR("p", Art.Ring, Art.Red, 149, fxRoot) }; parts.Add(p); }
            p.sr.enabled = true; p.sr.sprite = i == 0 ? Art.Ring : Art.Glow; p.c = i == 0 ? new Color(.88f, .12f, .12f, .75f) : new Color(1f, 1f, 1f, .16f);
            p.v = Vector2.zero; p.life = p.max = i == 0 ? .45f : .35f; p.s0 = i == 0 ? .3f : .8f; p.s1 = i == 0 ? 1.7f : 2.0f; p.grav = 0; p.spin = 0;
            p.sr.transform.position = at; p.sr.transform.localRotation = Quaternion.identity;
        }
    }
    void HeldBang(Vector2 at)
    {
        Part p = parts.Find(q => q.life <= 0);
        if (p == null) { if (parts.Count > 260) return; p = new Part { sr = SR("p", Art.Bang, Art.Red, 160, fxRoot) }; parts.Add(p); }
        p.sr.enabled = true; p.sr.sprite = Art.Bang; p.c = Art.Red;
        p.v = Vector2.zero; p.life = p.max = 1.15f; p.s0 = .48f; p.s1 = .48f; p.grav = 0; p.spin = 0;
        p.sr.transform.position = at; p.sr.transform.localRotation = Quaternion.identity; p.sr.color = Art.Red;
    }
    void UpdateParts(float dt)
    {
        foreach (var p in parts)
        {
            if (p.life <= 0) continue; p.life -= dt; if (p.life <= 0) { p.sr.enabled = false; continue; }
            p.v.y += p.grav * dt; p.sr.transform.position += (Vector3)(p.v * dt); p.sr.transform.Rotate(0, 0, p.spin * dt);
            float k = p.life / p.max; p.sr.transform.localScale = Vector3.one * Mathf.Lerp(p.s1, p.s0, k); p.sr.color = Paint.A(p.c, p.c.a * Mathf.Clamp01(k * 2));
        }
    }

    // --------------------------------------------------- debug / test hooks
    public void Cheat(string c, string arg)
    {
        if (c == "arm") foreach (var k in pranks) if (!k.done) k.armed = true;
        if (c == "prank") { int i = int.Parse(arg); if (i < pranks.Count && !pranks[i].done) { pranks[i].armed = true; Trigger(pranks[i]); } }
        if (c == "give") foreach (var k in pranks) if (k.d.item != null && !inventory.Contains(k.d.item)) inventory.Add(k.d.item);
        if (c == "catch" && pl != null) { Unhide(); Caught(); }
        if (c == "complete") { foreach (var k in pranks) if (!k.done) { k.done = true; pranksDone++; score += k.d.pts; } score += (pranks.Count - 1) * Levels.ComboBonus; combos = pranks.Count - 1; Finish("win"); }
        if (c == "pos" && pl != null) { var a = arg.Split(','); pl.pos = new Vector2(float.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture), FloorY(int.Parse(a[1]))); pl.path.Clear(); }
        if (c == "nbpos") { var a = arg.Split(','); nb.pos = new Vector2(float.Parse(a[0], System.Globalization.CultureInfo.InvariantCulture), FloorY(int.Parse(a[1]))); StartAct(); }
        if (c == "ghost" && pl != null) { hidden = true; pl.root.gameObject.SetActive(false); }
        if (c == "time") timeLeft = float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
    }
    public string Dump() => $"DUMP ns={ns} ri={ri} nb={nb.pos} pl={(pl != null ? pl.pos.ToString() : "-")} hidden={hidden} pranks={pranksDone}/{pranks.Count} score={score} anger={anger:0.00} inv={string.Join(",", inventory)} t={timeLeft:0}";
}
