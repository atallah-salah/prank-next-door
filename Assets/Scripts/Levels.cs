using System.Collections.Generic;

// Level data: 3 seasons with the same mechanics and different looks. Builder style keeps each episode readable.
public enum Fx { Slip, Soak, Freeze, Burn, Zap, Sneeze, Sticky, Scare, Boom, Itch, Fall, Gas, Rage }
public enum Pose { Stand, Sit, Lie, Use, Bath, Look }

public class PropDef
{
    public string id, kind, gives, link; public float x; public int floor;
    public bool hide, exit, pass, lure, front, flip;
}
public class PrankDef { public string prop, item, name; public float setup; public Fx fx; public int pts; public string after; public float afterDur; }
public class ActDef { public string prop; public float dur; public Pose pose; public int face; public bool blind; }
public class PetDef { public string kind; public float x; public int floor; }

public class LevelDef
{
    public string title, hint; public int season; public float time = 180; public int min = 2;
    public string[] rooms0 = new string[0], rooms1 = new string[0];
    public float stairBottom = -1, stairTop = -1; public float startX = .8f;
    public List<PropDef> props = new List<PropDef>(); public List<PrankDef> pranks = new List<PrankDef>();
    public List<ActDef> routine = new List<ActDef>(); public List<PetDef> pets = new List<PetDef>();
    public bool HasUpper => rooms1.Length > 0;
    public int MaxScore { get { int s = 0; foreach (var p in pranks) s += p.pts; return s + System.Math.Max(0, pranks.Count - 1) * Levels.ComboBonus; } }
    public PropDef Prop(string id) => props.Find(p => p.id == id);

    // ---- builder
    public LevelDef R0(params string[] r) { rooms0 = r; return this; }
    public LevelDef R1(params string[] r) { rooms1 = r; return this; }
    public LevelDef Stairs(float b, float t) { stairBottom = b; stairTop = t; return this; }
    public LevelDef P(string id, string kind, float x, int floor = 0, string flags = "")
    {
        var p = new PropDef { id = id, kind = kind, x = x, floor = floor };
        foreach (var f in flags.Split(' '))
        {
            if (f == "hide") p.hide = true; else if (f == "exit") p.exit = true; else if (f == "pass") p.pass = true;
            else if (f == "lure") p.lure = true; else if (f == "front") p.front = true; else if (f == "flip") p.flip = true;
            else if (f.StartsWith("gives:")) p.gives = f.Substring(6);
            else if (f.StartsWith("link:")) p.link = f.Substring(5);
        }
        props.Add(p); return this;
    }
    public LevelDef K(string prop, string item, float setup, Fx fx, string name, int pts = 10, string after = null, float afterDur = 4)
    { pranks.Add(new PrankDef { prop = prop, item = item, setup = setup, fx = fx, name = name, pts = pts, after = after, afterDur = afterDur }); return this; }
    public LevelDef A(string prop, float dur, Pose pose, int face = 0, bool blind = false)
    { routine.Add(new ActDef { prop = prop, dur = dur, pose = pose, face = face, blind = blind }); return this; }
    public LevelDef Pet(string kind, float x, int floor = 0) { pets.Add(new PetDef { kind = kind, x = x, floor = floor }); return this; }
}

public static class Levels
{
    public const int ComboBonus = 5;
    public static readonly string[] SeasonNames = { "Home Sweet Home", "Holiday Havoc", "Spooky Manor" };
    public static readonly string[] SeasonTag = { "SEASON 1", "SEASON 2", "SEASON 3" };

    // item id -> display name
    public static readonly Dictionary<string, string> Items = new Dictionary<string, string> {
        {"banana","Banana"},{"whoopee","Whoopee Cushion"},{"hotsauce","Hot Sauce"},{"ice","Ice Cubes"},{"itch","Itching Powder"},
        {"pepper","Pepper"},{"glue","Superglue"},{"marbles","Marbles"},{"candles","Trick Candles"},{"spider","Rubber Spider"},
        {"soap","Soap"},{"marker","Marker"},{"sardines","Sardines"},{"chili","Chili"},{"ink","Ink"},{"bubbles","Bubble Bath"},
        {"crab","Crab"},{"fireworks","Firecracker"},{"sheet","Ghost Sheet"},{"frog","Frog"},{"slime","Slime"}};

    static List<LevelDef> all;
    public static List<LevelDef> All { get { if (all == null) Build(); return all; } }
    public static List<LevelDef> Season(int s) => All.FindAll(l => l.season == s);
    public static int IndexOf(LevelDef d) => All.IndexOf(d);

    static void Build()
    {
        all = new List<LevelDef>();
        string[] H0 = { "Hall|hall", "Living Room|living", "Kitchen|kitchen" };

        // ================= SEASON 1: HOME SWEET HOME
        all.Add(new LevelDef { title = "Rise and Grump", season = 0, time = 160, min = 2,
            hint = "He can only see the way he's facing. Sneak behind him, grab items, and set pranks where he's going next (top right)." }
            .R0(H0)
            .P("door", "door", .9f, 0, "exit").P("rug", "rug", 3.4f, 0, "pass").P("coats", "coatrack", 5.6f, 0, "hide")
            .P("shelf", "bookshelf", 7.7f, 0, "gives:whoopee").P("sofa", "sofa", 9.9f, 0, "link:tv").P("tv", "tv", 12.2f).P("plant", "plant", 13.4f)
            .P("table", "table", 15.3f, 0, "gives:banana").P("fridge", "fridge", 17.0f).P("stove", "stove", 18.5f).P("cup", "cupboard", 18.5f, 0, "gives:hotsauce")
            .P("closet", "wardrobe", 20.2f, 0, "hide")
            .K("rug", "banana", 1.4f, Fx.Slip, "Banana Rug").K("sofa", "whoopee", 1.4f, Fx.Gas, "Whoopee Cushion")
            .K("tv", null, 2f, Fx.Zap, "Scrambled TV").K("fridge", "hotsauce", 1.8f, Fx.Burn, "Hot Sauce Milk")
            .A("sofa", 10, Pose.Sit, 1).A("fridge", 6, Pose.Use, 1).A("door", 4, Pose.Use, -1));

        all.Add(new LevelDef { title = "Bath Night", season = 0, time = 210, min = 3,
            hint = "Upstairs is open! He can't see you with his eyes shut in the bath or in bed. Hide in wardrobes if he turns your way." }
            .R0(H0).R1("Landing|landing", "Bedroom|bed", "Bathroom|bath").Stairs(3.0f, 6.4f)
            .P("door", "door", .9f, 0, "exit").P("coats", "coatrack", 2.1f, 0, "hide")
            .P("tv", "tv", 8.0f).P("sofa", "sofa", 10.2f).P("lamp", "lamp", 12.1f).P("shelf", "bookshelf", 13.2f)
            .P("fridge", "fridge", 15.8f, 0, "gives:ice").P("stove", "stove", 17.6f).P("table", "table", 19.5f).P("cup", "cupboard", 20.5f, 0, "gives:pepper")
            .P("ward", "wardrobe", 1.5f, 1, "hide").P("pic", "picture", 3.4f, 1)
            .P("bed", "bed", 9.4f, 1, "hide").P("night", "nightstand", 11.6f, 1, "gives:itch").P("ward2", "wardrobe", 13.0f, 1, "hide")
            .P("tub", "bathtub", 15.9f, 1, "front").P("toilet", "toilet", 18.2f, 1).P("bsink", "bathsink", 20.0f, 1)
            .K("tub", "ice", 2f, Fx.Freeze, "Arctic Bath", 10, "bsink", 3).K("bsink", "itch", 1.5f, Fx.Itch, "Itchy Towel")
            .K("bed", null, 2.4f, Fx.Fall, "Collapsing Bed").K("stove", "pepper", 1.6f, Fx.Sneeze, "Pepper Soup")
            .A("sofa", 8, Pose.Sit, -1).A("stove", 6, Pose.Use, 1).A("tub", 8, Pose.Bath, 1, true).A("bsink", 4, Pose.Use, 1).A("bed", 8, Pose.Lie, 1, true));

        all.Add(new LevelDef { title = "Guard Dog Day", season = 0, time = 220, min = 3,
            hint = "Biscuit the dog barks if you walk past. Toggle SNEAK to tiptoe. The radio is a lure: switch it on to drag him over." }
            .R0(H0).R1("Study|study", "Bedroom|bed", "Bathroom|bath").Stairs(3.0f, 6.4f)
            .P("door", "door", .9f, 0, "exit").P("rug", "rug", 4.4f, 0, "pass")
            .P("tv", "tv", 8.0f).P("arm", "armchair", 10.0f).P("radio", "radio", 12.1f, 0, "lure").P("shelf", "bookshelf", 13.3f, 0, "gives:glue")
            .P("table", "table", 15.5f).P("fridge", "fridge", 17.3f).P("stove", "stove", 18.9f).P("cup", "cupboard", 20.4f, 0, "gives:pepper")
            .P("desk", "desk", 1.7f, 1).P("ward", "wardrobe", 4.6f, 1, "hide")
            .P("bed", "bed", 9.4f, 1, "hide").P("toys", "toybox", 11.4f, 1, "gives:marbles").P("ward2", "wardrobe", 13.0f, 1, "hide")
            .P("toilet", "toilet", 15.6f, 1).P("tub", "bathtub", 17.9f, 1, "front").P("bsink", "bathsink", 20.2f, 1)
            .K("arm", "glue", 1.8f, Fx.Sticky, "Superglue Seat").K("desk", null, 2.2f, Fx.Zap, "Keyboard Shock")
            .K("stove", "pepper", 1.6f, Fx.Sneeze, "Pepper Stew").K("rug", "marbles", 1.4f, Fx.Slip, "Marble Run")
            .K("tub", null, 2f, Fx.Burn, "Scalding Bath", 10, "bsink", 3)
            .A("desk", 8, Pose.Use, -1).A("arm", 9, Pose.Sit, -1).A("table", 6, Pose.Sit, 1).A("stove", 5, Pose.Use, 1).A("tub", 8, Pose.Bath, 1, true)
            .Pet("dog", 2.2f, 0));

        all.Add(new LevelDef { title = "Birthday Bash", season = 0, time = 240, min = 4,
            hint = "It's his birthday. Polly the parrot squawks too, so sneak past both pets. Chain pranks while he's still fuming for COMBOS." }
            .R0(H0).R1("Landing|landing", "Bedroom|bed", "Bathroom|bath").Stairs(3.0f, 6.4f)
            .P("door", "door", .9f, 0, "exit").P("coats", "coatrack", 2.1f, 0, "hide")
            .P("tv", "tv", 8.0f).P("sofa", "sofa", 10.2f, 0, "link:tv").P("parrot", "perch", 12.9f)
            .P("cake", "caketable", 15.6f).P("fridge", "fridge", 17.4f).P("stove", "stove", 19.0f).P("cup", "cupboard", 20.4f, 0, "gives:soap")
            .P("phone", "phone", 1.0f, 1, "lure").P("pic", "picture", 2.6f, 1).P("drawer", "drawer", 5.6f, 1, "gives:marker")
            .P("bed", "bed", 9.4f, 1, "hide").P("toys", "toybox", 11.4f, 1, "gives:spider").P("ward2", "wardrobe", 13.0f, 1, "hide")
            .P("tub", "bathtub", 15.9f, 1, "front").P("toilet", "toilet", 18.2f, 1).P("cab", "cabinet", 20.0f, 1, "gives:candles")
            .P("stairs", "stairspot", 4.7f, 0, "pass")
            .K("cake", "candles", 1.6f, Fx.Boom, "Trick Candles", 15).K("tv", null, 2f, Fx.Zap, "Scrambled TV")
            .K("bed", "spider", 1.4f, Fx.Scare, "Spider Pillow").K("stairs", "soap", 1.4f, Fx.Slip, "Soapy Stairs")
            .K("pic", "marker", 1.6f, Fx.Rage, "Moustache Portrait").K("toilet", null, 2f, Fx.Soak, "Cling-film Toilet")
            .A("cake", 6, Pose.Use, 1).A("sofa", 8, Pose.Sit, -1).A("pic", 4, Pose.Use, -1).A("bed", 7, Pose.Lie, 1, true).A("toilet", 5, Pose.Sit, -1)
            .Pet("parrot", 12.9f, 0).Pet("dog", 20.0f, 0));

        // ================= SEASON 2: HOLIDAY HAVOC (beach resort)
        string[] B0 = { "Beach|beach", "Tiki Bar|bar", "Pool Deck|pool" };
        all.Add(new LevelDef { title = "Sunburn Special", season = 1, time = 210, min = 3,
            hint = "Grumbold is on holiday and so is the show! Greedy gulls love sardines, and the gull on the beach squawks." }
            .R0(B0).R1("Balcony|balcony", "Suite|suite", "Spa|spa").Stairs(3.0f, 6.4f)
            .P("door", "gate", .7f, 0, "exit").P("bucket", "fishbucket", 1.7f, 0, "gives:sardines").P("lounger", "lounger", 4.9f)
            .P("hut", "cabana", 6.3f, 0, "hide")
            .P("bar", "tikibar", 9.2f).P("cooler", "cooler", 11.2f, 0, "gives:chili").P("cards", "postcards", 12.9f, 0, "gives:ink")
            .P("pool", "poolside", 16.2f).P("shower", "shower", 19.6f)
            .P("scope", "telescope", 1.6f, 1).P("hammock", "hammock", 4.4f, 1)
            .P("bed", "bed", 9.4f, 1, "hide").P("ward", "wardrobe", 12.6f, 1, "hide")
            .P("jacuzzi", "jacuzzi", 16.2f, 1, "front").P("plant", "palm", 19.8f, 1, "hide")
            .K("lounger", "sardines", 1.6f, Fx.Scare, "Seagull Snack", 15).K("bar", "chili", 1.6f, Fx.Burn, "Volcano Cocktail")
            .K("shower", null, 2f, Fx.Freeze, "Glacier Shower").K("hammock", null, 2.2f, Fx.Fall, "Loose Knots")
            .K("scope", "ink", 1.6f, Fx.Rage, "Panda-Eye Telescope")
            .A("lounger", 9, Pose.Lie, 1, true).A("bar", 6, Pose.Use, 1).A("scope", 5, Pose.Use, -1).A("hammock", 8, Pose.Lie, 1, true).A("shower", 5, Pose.Use, 1)
            .Pet("gull", 3.0f, 0));

        all.Add(new LevelDef { title = "Pool Party Panic", season = 1, time = 230, min = 4,
            hint = "The boom box is a lure. Fizzy bubbles plus a hot tub = foam disaster. Combos make the crowd go wild." }
            .R0(B0).R1("Balcony|balcony", "Suite|suite", "Spa|spa").Stairs(3.0f, 6.4f)
            .P("door", "gate", .7f, 0, "exit").P("rocks", "rockpool", 2.0f, 0, "gives:crab").P("hut", "cabana", 5.8f, 0, "hide")
            .P("grill", "bbq", 8.6f).P("bar", "tikibar", 10.8f).P("box", "boombox", 12.8f, 0, "lure")
            .P("pool", "poolside", 16.0f).P("crate", "crate", 18.4f, 0, "gives:fireworks").P("shower", "shower", 20.0f)
            .P("hammock", "hammock", 2.6f, 1).P("plant0", "palm", 5.4f, 1, "hide")
            .P("bed", "bed", 9.4f, 1, "hide").P("mini", "minibar", 11.6f, 1, "gives:bubbles").P("ward", "wardrobe", 13.0f, 1, "hide")
            .P("jacuzzi", "jacuzzi", 16.2f, 1, "front").P("mirror", "bathsink", 19.8f, 1, "gives:glue")
            .K("grill", "fireworks", 1.6f, Fx.Boom, "Fireworks BBQ", 15).K("pool", null, 2.2f, Fx.Soak, "Leaky Floatie")
            .K("jacuzzi", "bubbles", 1.6f, Fx.Gas, "Foam Party").K("bed", "crab", 1.4f, Fx.Scare, "Crab in the Sheets")
            .K("bar", "glue", 1.6f, Fx.Sticky, "Sticky Stool").K("hammock", null, 2.2f, Fx.Fall, "Loose Knots")
            .A("grill", 6, Pose.Use, 1).A("bar", 6, Pose.Sit, 1).A("pool", 8, Pose.Bath, 1, true).A("jacuzzi", 7, Pose.Bath, 1, true).A("hammock", 6, Pose.Lie, 1, true).A("bed", 6, Pose.Lie, 1, true)
            .Pet("gull", 14.6f, 0));

        all.Add(new LevelDef { title = "Sunset Luau", season = 1, time = 250, min = 4,
            hint = "Two greedy gulls guard the resort. Switch on the boom box to pull him off his route, then rig the spot he walks to next." }
            .R0(B0).R1("Balcony|balcony", "Suite|suite", "Spa|spa").Stairs(3.0f, 6.4f)
            .P("door", "gate", .7f, 0, "exit").P("bucket", "fishbucket", 1.7f, 0, "gives:sardines").P("lounger", "lounger", 4.6f)
            .P("hut", "cabana", 6.3f, 0, "hide")
            .P("bar", "tikibar", 9.0f).P("box", "boombox", 11.4f, 0, "lure").P("cooler", "cooler", 13.0f, 0, "gives:itch")
            .P("pool", "poolside", 16.2f).P("crate", "crate", 18.4f, 0, "gives:fireworks").P("shower", "shower", 20.0f)
            .P("scope", "telescope", 1.6f, 1).P("plant0", "palm", 4.6f, 1, "hide")
            .P("bed", "bed", 9.4f, 1, "hide").P("mini", "minibar", 11.6f, 1, "gives:bubbles").P("ward", "wardrobe", 13.0f, 1, "hide")
            .P("jacuzzi", "jacuzzi", 16.2f, 1, "front").P("plant", "palm", 19.8f, 1, "hide")
            .K("lounger", "sardines", 1.6f, Fx.Scare, "Seagull Snack", 15).K("bar", "fireworks", 1.6f, Fx.Boom, "Fizz-Bang Punch")
            .K("jacuzzi", "bubbles", 1.6f, Fx.Gas, "Foam Party").K("bed", "itch", 1.4f, Fx.Itch, "Itchy Sheets")
            .K("shower", null, 2f, Fx.Freeze, "Glacier Shower").K("scope", null, 2f, Fx.Rage, "Greasy Eyepiece")
            .A("lounger", 7, Pose.Lie, 1, true).A("bar", 6, Pose.Use, 1).A("scope", 5, Pose.Use, -1).A("jacuzzi", 7, Pose.Bath, 1, true).A("bed", 6, Pose.Lie, 1, true).A("shower", 5, Pose.Use, 1)
            .Pet("gull", 3.0f, 0).Pet("gull", 14.6f, 0));

        // ================= SEASON 3: SPOOKY MANOR
        string[] M0 = { "Foyer|foyer", "Library|library", "Great Hall|greathall" };
        all.Add(new LevelDef { title = "Things That Go Bump", season = 2, time = 220, min = 3,
            hint = "Grumbold inherited a creepy manor. Hide in the armour or the grandfather clock. The bat shrieks if you rush past." }
            .R0(M0).R1("Gallery|gallery", "Crypt|crypt", "Lab|lab").Stairs(3.0f, 6.4f)
            .P("door", "bigdoor", .9f, 0, "exit").P("armor", "armor", 2.2f, 0, "hide")
            .P("throne", "throne", 8.6f).P("fire", "fireplace", 10.9f).P("books", "oldshelf", 13.1f, 0, "gives:pepper")
            .P("organ", "organ", 16.0f).P("cauldron", "cauldron", 18.5f).P("chest", "chest", 20.3f, 0, "gives:soap")
            .P("portrait", "portrait", 2.0f, 1).P("clock", "grandclock", 4.6f, 1, "hide")
            .P("coffin", "coffin", 9.4f, 1).P("candle", "candelabra", 11.8f, 1).P("trunk", "chest", 13.0f, 1, "gives:sheet")
            .P("potions", "potiontable", 16.2f, 1, "gives:glue").P("mirror", "magicmirror", 19.6f, 1)
            .K("organ", "glue", 1.6f, Fx.Sticky, "Sticky Keys").K("cauldron", "soap", 1.6f, Fx.Gas, "Bubble Trouble")
            .K("coffin", "sheet", 1.6f, Fx.Scare, "Ghost in the Coffin", 15).K("fire", null, 2.2f, Fx.Burn, "Sooty Chimney")
            .K("throne", "pepper", 1.4f, Fx.Sneeze, "Dusty Throne")
            .A("throne", 8, Pose.Sit, 1).A("fire", 5, Pose.Use, 1).A("organ", 7, Pose.Use, 1).A("cauldron", 6, Pose.Use, 1).A("coffin", 8, Pose.Lie, 1, true)
            .Pet("bat", 1.0f, 1));

        all.Add(new LevelDef { title = "Monster Mash", season = 2, time = 240, min = 4,
            hint = "Full moon party prep! The organ is a lure now. Slime the stairs and frog the cauldron for a monster combo." }
            .R0(M0).R1("Gallery|gallery", "Crypt|crypt", "Lab|lab").Stairs(3.0f, 6.4f)
            .P("door", "bigdoor", .9f, 0, "exit").P("armor", "armor", 2.2f, 0, "hide")
            .P("throne", "throne", 8.6f).P("fire", "fireplace", 10.9f).P("books", "oldshelf", 13.1f, 0, "gives:marker")
            .P("organ", "organ", 16.0f, 0, "lure").P("cauldron", "cauldron", 18.5f).P("chest", "chest", 20.3f, 0, "gives:frog")
            .P("portrait", "portrait", 2.0f, 1).P("clock", "grandclock", 4.6f, 1, "hide")
            .P("coffin", "coffin", 9.4f, 1).P("candle", "candelabra", 11.8f, 1, "gives:candles").P("clock2", "grandclock", 13.1f, 1, "hide")
            .P("potions", "potiontable", 16.2f, 1, "gives:slime").P("mirror", "magicmirror", 19.6f, 1)
            .P("stairs", "stairspot", 4.7f, 0, "pass")
            .K("cauldron", "frog", 1.6f, Fx.Boom, "Frog Soup", 15).K("stairs", "slime", 1.4f, Fx.Slip, "Slime Stairs")
            .K("portrait", "marker", 1.6f, Fx.Rage, "Ancestor Makeover").K("mirror", null, 2f, Fx.Scare, "Haunted Mirror")
            .K("throne", "candles", 1.6f, Fx.Burn, "Hot Seat").K("coffin", null, 2.2f, Fx.Fall, "Wobbly Coffin")
            .A("throne", 7, Pose.Sit, 1).A("cauldron", 6, Pose.Use, 1).A("portrait", 4, Pose.Use, -1).A("mirror", 5, Pose.Use, 1).A("coffin", 7, Pose.Lie, 1, true)
            .Pet("cat", 12.6f, 0).Pet("bat", 1.0f, 1));
        all.Add(new LevelDef { title = "Midnight Feast", season = 2, time = 260, min = 4,
            hint = "The grand finale! Six pranks, a cat AND a bat. Plan a long combo chain around the fireplace and the coffin." }
            .R0(M0).R1("Gallery|gallery", "Crypt|crypt", "Lab|lab").Stairs(3.0f, 6.4f)
            .P("door", "bigdoor", .9f, 0, "exit").P("armor", "armor", 2.2f, 0, "hide")
            .P("throne", "throne", 8.6f).P("fire", "fireplace", 10.9f).P("books", "oldshelf", 13.1f, 0, "gives:itch")
            .P("organ", "organ", 16.0f).P("cauldron", "cauldron", 18.5f).P("chest", "chest", 20.3f, 0, "gives:frog")
            .P("portrait", "portrait", 2.0f, 1).P("clock", "grandclock", 4.6f, 1, "hide")
            .P("coffin", "coffin", 9.4f, 1).P("candle", "candelabra", 11.8f, 1, "gives:fireworks").P("trunk", "chest", 13.0f, 1, "gives:sheet")
            .P("potions", "potiontable", 16.2f, 1, "gives:slime").P("mirror", "magicmirror", 19.6f, 1)
            .P("stairs", "stairspot", 4.7f, 0, "pass")
            .K("fire", "fireworks", 1.6f, Fx.Boom, "Chimney Fireworks", 15).K("coffin", "itch", 1.4f, Fx.Itch, "Itchy Coffin")
            .K("mirror", "sheet", 1.6f, Fx.Scare, "Ghost in the Mirror").K("cauldron", "frog", 1.6f, Fx.Gas, "Toad Stew")
            .K("organ", null, 2.2f, Fx.Zap, "Haunted Organ").K("stairs", "slime", 1.4f, Fx.Slip, "Slime Stairs")
            .A("throne", 6, Pose.Sit, 1).A("fire", 5, Pose.Use, 1).A("organ", 6, Pose.Use, 1).A("cauldron", 5, Pose.Use, 1).A("mirror", 4, Pose.Use, 1).A("coffin", 7, Pose.Lie, 1, true)
            .Pet("cat", 12.6f, 0).Pet("bat", 1.0f, 1));
    }
}
