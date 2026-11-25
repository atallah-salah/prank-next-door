using System;
using System.Collections.Generic;
using UnityEngine;

// One episode: house, props, the player (Ziggy), the neighbour (Grumbold), pets, pranks, scoring. Pure gameplay, no UI.
public class World
{
    public readonly LevelDef def; public readonly int season; public readonly bool demo;
    public Transform root; public float width; public int floors;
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
        public PropDef d; public Transform tr; public SpriteRenderer sr, icon, eyes; public Art.PropArt art; public bool taken; public Prank prank;
        public float wobble; public float lureCd;
    }
    public class Prank { public PrankDef d; public Prop prop; public bool armed, done; }
    public class Actor
    {
        public Transform root, pivot, head, body, armF, armB, legF, legB; public SpriteRenderer headSr, bodySr; public Art.Rig rig;
        public Vector2 pos; public int face = 1; public Pose pose = Pose.Stand; public float phase, speed, scaleMul = 1; public bool moving;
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
        nb = MakeActor(Art.Neighbour, "Grumbold", 11, 1.0f); nb.speed = 2.3f;
        var first = props.Find(q => q.d.id == d.routine[0].prop); nb.pos = new Vector2(first.d.x, FloorY(first.d.floor)); StartAct();
        if (!demo) { pl = MakeActor(Art.Player, "Ziggy", 12, .82f); pl.pos = new Vector2(d.startX, 0); pl.speed = 2.7f; }
        cone = SR("cone", ConeSprite(), Color.white, 6, root); cone.color = new Color(1, .95f, .5f, .14f);
        bubble = SR("bubble", Art.Bubble, Color.white, 45, root); bubble.transform.localScale = Vector3.one * .9f;
        bubbleIcon = SR("bicon", Art.White, Color.white, 46, bubble.transform); bubble.enabled = false; bubbleIcon.enabled = false;
        var mg = new GameObject("mark"); mg.transform.SetParent(root); markT = mg.AddComponent<TextMesh>(); markT.font = Art.Font; markT.fontSize = 64; markT.characterSize = .09f; markT.anchor = TextAnchor.LowerCenter; markT.fontStyle = FontStyle.Bold;
        mg.GetComponent<MeshRenderer>().material = Art.Font.material; mg.GetComponent<MeshRenderer>().sortingOrder = 47;
        progBg = SR("progbg", Art.Circle, new Color(0, 0, 0, .5f), 48, root); progBg.transform.localScale = Vector3.one * .55f; progBg.enabled = false;
        progFill = SR("progfill", Art.Circle, Art.Green, 49, root); progFill.enabled = false;
        tapMark = SR("tap", Art.Ring, new Color(1, 1, 1, 0), 9, root);
        brawl = SR("brawl", Art.Puff, Color.white, 170, root); brawl.enabled = false;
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
        // sky + scenery
        var sky = SR("sky", Art.SkyGradient(season), Color.white, -100, root); sky.transform.position = new Vector3(width / 2, top / 2 + 2); sky.transform.localScale = new Vector3(120, 40f / 32f * 1, 1) ; sky.transform.localScale = new Vector3(width + 120, 40, 1);
        // sky sprite is 4x128 px at ppu 4 -> 1x32 units; scale to cover
        sky.transform.localScale = new Vector3(width + 160, 1.6f, 1);
        Color hill = season == 0 ? Paint.Hex("7cc776") : season == 1 ? Paint.Hex("2aa7c9") : Paint.Hex("2a2048");
        Color ground = season == 0 ? Paint.Hex("5aa45a") : season == 1 ? Paint.Hex("f5d48a") : Paint.Hex("1d1530");
        for (int i = -4; i < 8; i++) { var h = SR("hill", Art.Circle, hill, -90, root); float hx = i * 7 + 3; h.transform.position = new Vector3(hx, -1.0f); h.transform.localScale = new Vector3(14, 6 + (i % 3) * 1.5f, 1); }
        if (season == 1) Box("sea", -60, -1, width + 120, 1.4f, Paint.Hex("1f8fb8"), -89);
        Box("ground", -60, -12, width + 120, 12, ground, -80);
        var cel = SR("celestial", Art.Circle, season == 0 ? Paint.Hex("fff3b0") : season == 1 ? Paint.Hex("ffd34e") : Paint.Hex("fff6d8"), -95, root);
        cel.transform.position = new Vector3(width * .8f, top + 3.2f); cel.transform.localScale = Vector3.one * (season == 1 ? 3.2f : 2.2f);
        var glow = SR("glow", Art.Glow, Paint.A(cel.color, .5f), -96, root); glow.transform.position = cel.transform.position; glow.transform.localScale = Vector3.one * 7;
        if (season != 2) for (int i = 0; i < 4; i++) { var c = SR("cloud", Art.Puff, Paint.A(Color.white, .85f), -94, root); c.transform.position = new Vector3(-6 + i * (width + 12) / 4f, top + 2.2f + (i % 2) * 1.3f); c.transform.localScale = new Vector3(3.2f, 1.8f, 1); }
        else for (int i = 0; i < 30; i++) { var s = SR("st", Art.Star, Paint.A(Color.white, .5f + (i % 3) * .15f), -97, root); s.transform.position = new Vector3(-10 + (i * 37 % 61) * (width + 20) / 61f, top + 1 + (i * 13 % 7) * .7f); s.transform.localScale = Vector3.one * .25f; }

        // rooms
        for (int f = 0; f < floors; f++)
        {
            var rooms = f == 0 ? d.rooms0 : d.rooms1;
            for (int r = 0; r < rooms.Length; r++)
            {
                var parts_ = rooms[r].Split('|');
                var rs = SR("room", Art.Room(season, parts_[1], "room_" + season + "_" + parts_[1]), Color.white, -50, root);
                rs.transform.position = new Vector3(r * Art.RoomW, FloorY(f));
                Label(parts_[0].ToUpper(), new Vector2(r * Art.RoomW + .25f, FloorY(f) + FH - Art.Slab - .15f), .055f, Paint.A(season == 2 ? Color.white : Art.Ink, .45f), -40);
                if (r > 0) Box("part", r * Art.RoomW - .1f, FloorY(f) + 2.9f, .2f, FH - Art.Slab - 2.9f, Paint.Dk(SlabCol, .1f), -30);
            }
        }
        // slabs (with stair hole) + outer walls + roof
        for (int f = 1; f <= floors; f++)
        {
            float y = FloorY(f) - Art.Slab;
            if (f == 1 && d.HasUpper && d.stairBottom >= 0) { Box("slab", -.25f, y, d.stairTop - 2.0f + .25f, Art.Slab, SlabCol, -20); Box("slab", d.stairTop + .3f, y, width - d.stairTop - .3f + .25f, Art.Slab, SlabCol, -20); }
            else Box("slab", -.25f, y, width + .5f, Art.Slab, SlabCol, -20);
        }
        Box("wallL", -.3f, 0, .3f, top, SlabCol, -20); Box("wallR", width, 0, .3f, top, SlabCol, -20);
        Box("base", -.6f, -.35f, width + 1.2f, .35f, Paint.Dk(SlabCol, .2f), -20);
        var roof = SR("roof", RoofSprite(), Color.white, -21, root); roof.transform.position = new Vector3(width / 2, top);
        if (d.HasUpper && d.stairBottom >= 0)
        {
            var st = SR("stairs", Icons.Stairs(d.stairTop - d.stairBottom, FH, season), Color.white, -10, root);
            st.transform.position = new Vector3(d.stairBottom - .05f, 0);
        }
    }
    Color SlabCol => season == 0 ? Paint.Hex("8a4f3a") : season == 1 ? Paint.Hex("f1e3c6") : Paint.Hex("2d2440");

    Sprite RoofSprite()
    {
        string key = "roof" + season + "_" + width; if (Paint.Has(key)) return Paint.Get(key);
        float w = width + 2.0f, h = 2.6f; var u = new Art.U(w, h + .8f, 2);
        Color c = season == 0 ? Paint.Hex("d9534f") : season == 1 ? Paint.Hex("e3c16f") : Paint.Hex("3d3359"), c2 = Paint.Dk(c, .2f);
        u.Pg(c, 0, 0, w, 0, w - 2.2f, h, 2.2f, h);
        for (float y = .35f; y < h; y += .45f) { float inset = 2.2f * y / h; u.L(inset, y, w - inset, y, .05f, c2); }
        if (season == 0) u.R(w - 4.5f, h - .6f, .7f, 1.4f, Paint.Hex("b04a3a"), .05f).R(w - 4.6f, h + .7f, .9f, .2f, Paint.Hex("8a3a2e"), .05f);
        if (season == 2) { u.Pg(c2, 1.4f, h - .7f, 2.4f, h - .7f, 1.9f, h + .8f).Pg(c2, w - 2.4f, h - .7f, w - 1.4f, h - .7f, w - 1.9f, h + .8f); }
        if (season == 1) for (float x = 2.6f; x < w - 2.6f; x += .6f) u.L(x, h, x - .1f, h - .35f, .05f, c2);
        // sign: the show's name on the roof
        return u.Done(key, .5f, 0);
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
        var p = new Prop { d = pd, art = Art.Prop(pd.kind) };
        p.tr = new GameObject("prop_" + pd.id).transform; p.tr.SetParent(root);
        p.tr.position = new Vector3(pd.x, FloorY(pd.floor) + p.art.y);
        p.sr = SR("spr", p.art.sprite, Color.white, pd.front ? 20 : 2, p.tr); if (pd.flip) p.sr.flipX = true;
        p.icon = SR("icon", Icons.Get("hand"), Color.white, 40, p.tr); p.icon.transform.localScale = Vector3.one * .8f; p.icon.enabled = false;
        p.eyes = SR("eyes", EyesSprite(), Color.white, 21, p.tr); p.eyes.enabled = false;
        props.Add(p);
    }
    Sprite EyesSprite()
    {
        if (Paint.Has("eyes")) return Paint.Get("eyes");
        var u = new Art.U(.5f, .25f, 2); u.E(.12f, .12f, .1f, .1f, Color.white).E(.38f, .12f, .1f, .1f, Color.white).C(.15f, .11f, .05f, Art.Ink).C(.41f, .11f, .05f, Art.Ink); return u.Done("eyes", .5f, .12f);
    }
    void AddPet(PetDef d)
    {
        var p = new Pet { d = d, pos = new Vector2(d.x, FloorY(d.floor)) };
        p.sr = SR("pet_" + d.kind, Art.Pet(d.kind, false), Color.white, 8, root);
        float y = d.kind == "parrot" ? 1.62f : d.kind == "bat" ? FH - Art.Slab - .9f : d.kind == "gull" ? 0 : 0;
        p.sr.transform.position = new Vector3(d.x, FloorY(d.floor) + y);
        pets.Add(p);
    }

    Actor MakeActor(Art.Rig rig, string name, int order, float scale)
    {
        var a = new Actor { rig = rig, scaleMul = scale };
        a.root = new GameObject(name).transform; a.root.SetParent(root);
        a.pivot = new GameObject("pivot").transform; a.pivot.SetParent(a.root, false); a.pivot.localScale = Vector3.one * scale;
        bool big = rig == Art.Neighbour; float hip = big ? .66f : .5f, bodyH = big ? .98f : .7f;
        Transform T(string n, Sprite s, Vector3 lp, int o, out SpriteRenderer r) { r = SR(n, s, Color.white, order * 10 + o, a.pivot); r.transform.localPosition = lp; return r.transform; }
        a.legB = T("legB", rig.leg, new Vector3(-.08f, hip, 0), 0, out var lb); lb.color = new Color(.85f, .85f, .85f);
        a.armB = T("armB", rig.arm, new Vector3(-.12f, hip + bodyH - .12f, 0), 1, out var ab); ab.color = new Color(.85f, .85f, .85f);
        a.body = T("body", rig.body, new Vector3(0, hip - .06f, 0), 2, out a.bodySr);
        a.legF = T("legF", rig.leg, new Vector3(.08f, hip, 0), 3, out _);
        a.head = T("head", rig.head, new Vector3(big ? .05f : .02f, hip + bodyH - .14f, 0), 4, out a.headSr);
        a.armF = T("armF", rig.arm, new Vector3(.1f, hip + bodyH - .12f, 0), 5, out _);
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
    bool StepPath(Actor a, float speed, float dt)
    {
        a.moving = false;
        while (a.path.Count > 0)
        {
            var t = a.path[0]; var dlt = t - a.pos; float dist = dlt.magnitude;
            if (dist < .02f) { a.pos = t; a.path.RemoveAt(0); continue; }
            float sp = speed * (Mathf.Abs(dlt.y) > .01f ? .75f : 1f); float mv = sp * dt;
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
            progBg.enabled = progFill.enabled = true; var pp = pl.pos + new Vector2(0, 2.0f);
            progBg.transform.position = pp; progFill.transform.position = pp; float k = setupT / setupDur; progFill.transform.localScale = Vector3.one * (.12f + .38f * k);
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
            caughtT += dt; nb.moving = false; nb.root.gameObject.SetActive(caughtT > 1.6f);
            brawl.enabled = caughtT < 1.6f; foreach (Transform l in brawl.transform) l.gameObject.SetActive(brawl.enabled);
            brawl.transform.position = nb.pos + new Vector2(0, 1.1f) + Random2(.08f); brawl.transform.localScale = new Vector3(2.8f + Mathf.Sin(caughtT * 31) * .25f, 2.3f + Mathf.Cos(caughtT * 27) * .2f, 1); brawl.transform.localRotation = Quaternion.Euler(0, 0, caughtT * 400);
            if (UnityEngine.Random.value < dt * 14) Burst(nb.pos + new Vector2(nb.face * .4f, 1.2f), 1, Color.white, 2.5f, .5f, Art.Puff, .9f);
            if (UnityEngine.Random.value < dt * 8) Burst(nb.pos + new Vector2(nb.face * .4f, 1.6f), 1, Art.Yellow, 3f, .5f, Art.Star, .35f);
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
                if (sus >= 1) { ns = NS.Chase; sus = 1; nb.pose = Pose.Stand; nb.pivot.localRotation = Quaternion.identity; Sfx.Play("spot"); slowmo?.Invoke(.35f); shake?.Invoke(.25f); popup?.Invoke(nb.pos + new Vector2(0, 2.8f), "HEY!", Art.Red); CancelSetup(); }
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
                if (StepPath(nb, nb.speed, dt)) { nb.pose = Pose.Look; nT -= dt; nT2 -= dt; if (nT2 <= 0) { nT2 = .7f; nb.face = -nb.face; } if (nT <= 0) { sus = 0; popup?.Invoke(nb.pos + new Vector2(0, 2.6f), "Hmph.", Color.white); StartAct(); } }
                break;
        }
        // vision cone + thought bubble + marks
        bool showCone = !Blind && ns != NS.Caught && !demo;
        cone.enabled = showCone;
        if (showCone)
        {
            float roomEdge = nb.face > 0 ? (RoomOf(nb.pos) + 1) * Art.RoomW : RoomOf(nb.pos) * Art.RoomW; float len = Mathf.Max(.3f, Mathf.Abs(roomEdge - nb.pos.x));
            cone.transform.position = nb.pos + new Vector2(nb.face * .25f, 1.75f); cone.transform.localScale = new Vector3(nb.face * len / (256f / 48f), 1.1f, 1);
            cone.color = Color.Lerp(new Color(1, .95f, .5f, .13f), new Color(1, .25f, .2f, .3f), ns == NS.Chase ? 1 : sus);
        }
        string m = ns == NS.Chase ? "!" : sus > 0.05f ? "?" : ns == NS.Search ? "?" : ns == NS.Act && curAct.pose == Pose.Lie && curAct.blind ? "z" : "";
        markT.text = m; markT.color = m == "!" ? Art.Red : m == "z" ? Color.white : Art.Yellow;
        markT.transform.position = nb.pos + new Vector2(0, 2.45f + Mathf.Sin(Time.time * 6) * .05f + (nb.pose == Pose.Lie ? -.8f : 0));
        markT.characterSize = m == "!" ? .12f : .09f + sus * .03f;
        bool showBubble = ns == NS.Walk && !demo;
        bubble.enabled = bubbleIcon.enabled = showBubble;
        if (showBubble)
        {
            bubble.transform.position = nb.pos + new Vector2(nb.face * -.9f, 2.9f); var art = curProp.art;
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

    bool rageFromWalk;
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
        popup?.Invoke(pos + new Vector2(0, 3.1f), k.d.name.ToUpper() + "!", Art.Yellow);
        if (combo) popup?.Invoke(pos + new Vector2(0, 3.8f), "COMBO x" + combos + "  +" + Levels.ComboBonus, Art.Pink);
        Color c = FxCol(k.d.fx);
        Burst(pos + new Vector2(0, 1.2f), 16, c, 4f, .8f, k.d.fx == Fx.Soak || k.d.fx == Fx.Freeze ? Art.Drop : k.d.fx == Fx.Gas || k.d.fx == Fx.Boom || k.d.fx == Fx.Burn ? Art.Puff : Art.Star, .35f);
    }
    static Color FxCol(Fx f) => f switch { Fx.Soak => Paint.Hex("4d96ff"), Fx.Freeze => Paint.Hex("bfefff"), Fx.Burn => Paint.Hex("555566"), Fx.Boom => Paint.Hex("ff9f43"), Fx.Zap => Paint.Hex("ffe74e"), Fx.Sneeze => Color.white, Fx.Sticky => Paint.Hex("7cff6b"), Fx.Gas => Paint.Hex("9be564"), Fx.Itch => Paint.Hex("ff7eb6"), Fx.Scare => Color.white, _ => Paint.Hex("ffd34e") };

    void RageFx(float dt)
    {
        var fx = curPrank.d.fx; float t = rageTotal - nT; var pv = nb.pivot; float k = Mathf.Clamp01(t / .25f);
        pv.localRotation = Quaternion.identity; pv.localPosition = Vector3.zero; nbTint = Color.white;
        switch (fx)
        {
            case Fx.Slip: case Fx.Fall:
                pv.localRotation = Quaternion.Euler(0, 0, (fx == Fx.Slip ? 82 : -80) * nb.face * k * (nT < .4f ? nT / .4f : 1)); pv.localPosition = new Vector3(0, fx == Fx.Slip ? Mathf.Abs(Mathf.Sin(t * 9)) * .3f * (1 - k * .5f) : -.15f * k, 0);
                if (UnityEngine.Random.value < dt * 10) Burst(nb.pos + new Vector2(0, .8f), 1, Art.Yellow, 1.5f, .6f, Art.Star, .25f, 0); break;
            case Fx.Soak: nbTint = Color.Lerp(Color.white, Paint.Hex("8fb8ff"), k); if (UnityEngine.Random.value < dt * 25) Burst(nb.pos + new Vector2(UnityEngine.Random.Range(-.6f, .6f), 2.6f), 1, Paint.Hex("4d96ff"), .5f, .6f, Art.Drop, .18f, -8); break;
            case Fx.Freeze: nbTint = Color.Lerp(Color.white, Paint.Hex("bfefff"), k); pv.localPosition = new Vector3(Mathf.Sin(t * 70) * .04f, 0, 0); if (UnityEngine.Random.value < dt * 10) Burst(nb.pos + new Vector2(0, 1.5f), 1, Color.white, 1.5f, .8f, Art.Star, .2f, 0); break;
            case Fx.Burn: case Fx.Boom: nbTint = Color.Lerp(Color.white, Paint.Hex("4a4a55"), k); if (UnityEngine.Random.value < dt * 12) Burst(nb.pos + new Vector2(0, 2.2f), 1, Paint.Hex("777788"), 1.2f, 1.2f, Art.Puff, .45f, -1.5f); if (fx == Fx.Boom) pv.localPosition = new Vector3(0, Mathf.Max(0, Mathf.Sin(Mathf.Min(t, .5f) * 6.28f)) * .6f, 0); break;
            case Fx.Zap: nbTint = ((int)(t * 14) % 2 == 0) ? Paint.Hex("fff36b") : Paint.Hex("3a3a4a"); pv.localPosition = new Vector3(Mathf.Sin(t * 90) * .05f, 0, 0); if (t > 1.2f) nbTint = Paint.Hex("666677"); if (UnityEngine.Random.value < dt * 15) Burst(nb.pos + new Vector2(0, 1.4f), 1, Paint.Hex("ffe74e"), 3f, .3f, Art.Star, .2f, 0); break;
            case Fx.Sneeze: { float s = (t * 1.6f) % 1; pv.localRotation = Quaternion.Euler(0, 0, s < .7f ? 10 * nb.face * s : -18 * nb.face); if (s > .7f && UnityEngine.Random.value < dt * 30) Burst(nb.pos + new Vector2(nb.face * .9f, 1.9f), 1, Color.white, 2.5f, .5f, Art.Puff, .3f, 0); } break;
            case Fx.Sticky: pv.localScale = new Vector3(1, 1 + Mathf.Sin(t * 10) * .12f, 1) * nb.scaleMul; nbTint = Color.Lerp(Color.white, Paint.Hex("b8ff9e"), k * .6f); break;
            case Fx.Scare: pv.localPosition = new Vector3(0, Mathf.Max(0, Mathf.Sin(Mathf.Min(t, .6f) / .6f * Mathf.PI)) * 1.4f, 0); if (t > .6f) pv.localPosition = new Vector3(Mathf.Sin(t * 50) * .05f, 0, 0); break;
            case Fx.Itch: pv.localPosition = new Vector3(Mathf.Sin(t * 60) * .07f, Mathf.Abs(Mathf.Sin(t * 30)) * .05f, 0); nbTint = Color.Lerp(Color.white, Paint.Hex("ffb3c8"), .5f); break;
            case Fx.Gas: if (UnityEngine.Random.value < dt * 14) Burst(nb.pos + new Vector2(UnityEngine.Random.Range(-.7f, .7f), .8f), 1, Paint.Hex("9be564"), 1f, 1f, Art.Puff, .5f, -1); pv.localPosition = new Vector3(Mathf.Sin(t * 20) * .04f, 0, 0); break;
            default: pv.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(t * 12)) * .15f, 0); nbTint = Color.Lerp(Color.white, Paint.Hex("ff8a7a"), .6f); break;
        }
        if (fx != Fx.Sticky) pv.localScale = Vector3.one * nb.scaleMul;
        if (UnityEngine.Random.value < dt * 6) Burst(nb.pos + new Vector2(nb.face * -.2f, 2.3f), 1, Color.white, 1f, .7f, Art.Puff, .25f, -2f);
    }

    static Vector2 Random2(float r) => new Vector2(UnityEngine.Random.Range(-r, r), UnityEngine.Random.Range(-r, r));
    void Caught()
    {
        if (ns == NS.Caught) return;
        ns = NS.Caught; caughtT = 0; nb.path.Clear(); nb.pose = Pose.Stand; nb.pivot.localRotation = Quaternion.identity; nb.pivot.localPosition = Vector3.zero; CancelSetup(); pendingProp = null; if (pl != null) pl.path.Clear();
        if (pl != null) pl.root.gameObject.SetActive(false);
        nb.pos = new Vector2(pl.pos.x - nb.face * .3f, nb.pos.y);
        Sfx.Play("caught"); Sfx.Play("grumble", 1, 1.2f); shake?.Invoke(.6f); slowmo?.Invoke(.5f);
        popup?.Invoke(nb.pos + new Vector2(0, 3.6f), "GOTCHA!", Art.Red);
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
            if (p.wobble > 0) { p.wobble -= dt; float w = Mathf.Sin(p.wobble * 30) * p.wobble * .12f; p.sr.transform.localScale = new Vector3(1 + w, 1 - w, 1); } else p.sr.transform.localScale = Vector3.one;
            if (p.eyes.enabled) p.eyes.transform.localPosition = new Vector3(Mathf.Sin(t * 1.3f) * .1f, p.art.h * .62f, 0);
            string ic = null; Color col = Color.white;
            if (demo) ic = null;
            else if (p.d.exit) ic = pranksDone >= def.min ? "exit" : "exitno";
            else if (p.prank != null && p.prank.armed) ic = "armed";
            else if (p.prank != null && !p.prank.done) { ic = p.prank.d.item == null || inventory.Contains(p.prank.d.item) ? "wrench" : "need"; }
            else if (p.d.gives != null && !p.taken) ic = "give";
            else if (p.d.lure) ic = "lure";
            else if (p.d.hide) ic = hidden && hideProp == p ? null : "hide";
            p.icon.enabled = ic != null;
            if (ic == null) continue;
            if (ic == "need") { p.icon.sprite = Art.Item(p.prank.d.item); col = new Color(1, 1, 1, .45f); }
            else if (ic == "give") p.icon.sprite = Art.Item(p.d.gives);
            else p.icon.sprite = Icons.Get(ic);
            float sc = ic == "need" || ic == "give" ? .45f : .7f; if (ic == "wrench" || ic == "exit") sc *= 1 + Mathf.Sin(t * 6) * .08f;
            if (ic == "hide" || ic == "lure" || ic == "exitno") col.a = .7f;
            p.icon.color = col; p.icon.transform.localScale = Vector3.one * sc;
            float top = p.d.kind == "stairspot" ? 2.6f : p.art.h + .35f; if (p.d.kind == "rug") top = .9f;
            p.icon.transform.localPosition = new Vector3(0, top + Mathf.Sin(t * 3 + p.d.x) * .06f, 0);
        }
    }

    // --------------------------------------------------- animation of the paper-doll rigs
    void Animate(Actor a, float dt)
    {
        if (a == null) return;
        bool big = a == nb; float sp = a.moving ? (a == pl && sneak ? 8 : 11) : 0;
        a.phase += dt * (a.moving ? sp : 0);
        a.root.position = new Vector3(a.pos.x, a.pos.y, 0);
        var s = a.pivot.localScale; float sx = Mathf.Abs(s.x) * a.face; a.pivot.localScale = new Vector3(sx, s.y, 1);
        float sw = a.moving ? Mathf.Sin(a.phase) : 0, bob = a.moving ? Mathf.Abs(Mathf.Cos(a.phase)) * .06f : Mathf.Sin(Time.time * 2.2f) * .012f;
        float legA = 0, legB = 0, armA = 0, armB = 0, bodyY = 0, headRot = 0, bodyRot = 0; float hip = big ? .66f : .5f;
        switch (a.pose)
        {
            case Pose.Stand:
                legA = sw * 32; legB = -sw * 32; armA = -sw * 30; armB = sw * 30; bodyY = bob;
                if (a == pl && sneak) { bodyY -= .12f; armA = 60 + sw * 10; armB = 50 - sw * 10; headRot = -6; }
                break;
            case Pose.Sit: legA = 80; legB = 75; armA = 25; armB = 20; bodyY = -.32f; break;
            case Pose.Use: { float u = Mathf.Sin(Time.time * 9); armA = 75 + u * 15; armB = 60 - u * 12; bodyY = bob; } break;
            case Pose.Look: legA = 0; legB = 0; armA = 10; armB = -10; headRot = Mathf.Sin(Time.time * 4) * 10; break;
            case Pose.Bath: legA = 80; legB = 80; armA = 120; armB = 110; bodyY = -.55f; break;
            case Pose.Lie: legA = 0; legB = 0; armA = 0; armB = 0; break;
        }
        if (a == nb && ns == NS.Chase) { armA = 120 + sw * 20; armB = 110 - sw * 20; }
        a.legF.localRotation = Quaternion.Euler(0, 0, legA); a.legB.localRotation = Quaternion.Euler(0, 0, legB);
        a.armF.localRotation = Quaternion.Euler(0, 0, armA); a.armB.localRotation = Quaternion.Euler(0, 0, armB);
        float bodyH = big ? .98f : .7f;
        a.body.localPosition = new Vector3(0, hip - .06f + bodyY, 0); a.head.localPosition = new Vector3(big ? .05f : .02f, hip + bodyH - .14f + bodyY, 0);
        a.armF.localPosition = new Vector3(.1f, hip + bodyH - .12f + bodyY, 0); a.armB.localPosition = new Vector3(-.12f, hip + bodyH - .12f + bodyY, 0);
        a.legF.localPosition = new Vector3(.08f, hip + bodyY * .3f, 0); a.legB.localPosition = new Vector3(-.08f, hip + bodyY * .3f, 0);
        a.head.localRotation = Quaternion.Euler(0, 0, headRot);
        if (a.pose == Pose.Lie && !(a == nb && ns == NS.Rage)) { a.pivot.localRotation = Quaternion.Euler(0, 0, 90 * a.face); a.pivot.localPosition = new Vector3(a.face * 1.0f * a.scaleMul, .62f, 0); }
        else if (!(a == nb && ns == NS.Rage)) { a.pivot.localRotation = Quaternion.Euler(0, 0, bodyRot); a.pivot.localPosition = Vector3.zero; }
        if (a == nb)
        {
            bool angry = ns == NS.Rage || ns == NS.Chase || ns == NS.Caught || anger > .3f;
            a.headSr.sprite = angry ? a.rig.headAngry : a.rig.head;
            var tint = nbTint; foreach (var r in a.pivot.GetComponentsInChildren<SpriteRenderer>()) r.color = r.name.EndsWith("B") ? tint * new Color(.85f, .85f, .85f) : tint;
            // sorting: behind front props in the bath / in bed
            int baseOrder = (a.pose == Pose.Bath) ? 15 : 110;
            SetOrder(a, baseOrder);
        }
    }
    void SetOrder(Actor a, int b)
    {
        a.legB.GetComponent<SpriteRenderer>().sortingOrder = b; a.armB.GetComponent<SpriteRenderer>().sortingOrder = b + 1; a.bodySr.sortingOrder = b + 2;
        a.legF.GetComponent<SpriteRenderer>().sortingOrder = b + 3; a.headSr.sortingOrder = b + 4; a.armF.GetComponent<SpriteRenderer>().sortingOrder = b + 5;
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
