using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Flow + all screens: title, seasons, episodes, intro card, HUD, pause, result. Gameplay lives in World.
public class Game : MonoBehaviour
{
    public static Game I;
    enum St { Menu, Seasons, Episodes, Intro, Play, Pause, Result }
    St st; Camera cam; World W; LevelDef cur; int curIdx; int season;
    RectTransform canvasRT; CanvasScaler scaler;
    GameObject menuRoot, seasonsRoot, episodesRoot, introRoot, hudRoot, pauseRoot, resultRoot, rotateRoot;
    Image fade, flash; float fadeA, flashA, shake, slowT;
    // HUD
    Text timerT, ratingT, pranksT, nextT, toastT, sneakT, introTitle, introSub, introHint, introStats, epTitle, menuStars;
    Image ratingFill, angerFill, nextIcon, sneakImg, onAirDot, toastBg; RectTransform toastRT, angerFace; float toastT0 = -99, shownRating;
    readonly List<Image> invSlots = new List<Image>(); readonly List<Image> invIcons = new List<Image>();
    RectTransform episodesRow; readonly List<GameObject> seasonCards = new List<GameObject>();
    // result
    Text resTitle, resSub, resRating, resStats, resBest, resLine; Image resCard, resBadge; Image[] resStars = new Image[3]; Button resNext; float resT; int resTarget; bool resWin, resRecord; int resStarsN;
    // popups
    class Pop { public TextMesh t, sh; public float life; public Vector3 v; }
    readonly List<Pop> pops = new List<Pop>();
    float dbgSpeed = 1; float lastTouch = -9; Vector3 camPos; float menuT;

    static readonly Dictionary<string, string> PropNames = new Dictionary<string, string> {
        {"tv","TV"},{"sofa","Sofa"},{"fridge","Fridge"},{"door","Front door"},{"stove","Stove"},{"bathtub","Bath"},{"bathsink","Wash-up"},{"bed","Bed"},
        {"armchair","Armchair"},{"table","Dinner"},{"desk","Computer"},{"caketable","Cake"},{"picture","Portrait"},{"toilet","Toilet"},{"lounger","Sunbathing"},
        {"tikibar","Tiki bar"},{"telescope","Telescope"},{"hammock","Hammock"},{"shower","Shower"},{"bbq","BBQ"},{"poolside","Pool"},{"jacuzzi","Hot tub"},
        {"throne","Throne"},{"fireplace","Fireplace"},{"organ","Organ"},{"cauldron","Cauldron"},{"coffin","Coffin nap"},{"portrait","Portrait"},{"magicmirror","Mirror"},{"radio","Radio"},{"boombox","Boom box"},{"phone","Phone"}};

    void Awake()
    {
        I = this; Application.targetFrameRate = 60; QualitySettings.vSyncCount = 0; Input.multiTouchEnabled = true;
        cam = Camera.main; cam.orthographic = true; cam.backgroundColor = Art.SeasonDark[0];
        Sfx.Init(gameObject);
        BuildUI();
        var url = Application.absoluteURL ?? "";
        if (url.Contains("unlock=1")) for (int i = 0; i < Levels.All.Count; i++) if (Stars(i) == 0) PlayerPrefs.SetInt("pnd_stars_" + i, 1);
        ShowMenu();
        var m = System.Text.RegularExpressions.Regex.Match(url, @"[?&]lv=(\d+)");
        if (m.Success) { curIdx = Mathf.Clamp(int.Parse(m.Groups[1].Value) - 1, 0, Levels.All.Count - 1); StartLevel(curIdx); }
    }

    // JS test hook: unityInstance.SendMessage('Game','Cmd','level 3')
    public void Cmd(string c)
    {
        var a = c.Split(' '); string arg = a.Length > 1 ? a[1] : "";
        if (a[0] == "level") StartLevel(int.Parse(arg) - 1);
        else if (a[0] == "go" && st == St.Intro) BeginPlay();
        else if (a[0] == "menu") ShowMenu();
        else if (a[0] == "seasons") ShowSeasons();
        else if (a[0] == "episodes") ShowEpisodes(int.Parse(arg));
        else if (a[0] == "pause") Pause();
        else if (a[0] == "tap" && W != null) { var p = arg.Split(','); W.Tap(new Vector2(float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture), float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture))); }
        else if (a[0] == "sneak") ToggleSneak();
        else if (a[0] == "speed") dbgSpeed = float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
        else if (a[0] == "dump" && W != null) Debug.Log(W.Dump());
        else if (W != null) W.Cheat(a[0], arg);
    }

    // ===================================================================== progress
    int Stars(int i) => PlayerPrefs.GetInt("pnd_stars_" + i, 0);
    int Best(int i) => PlayerPrefs.GetInt("pnd_best_" + i, 0);
    bool SeasonUnlocked(int s) { if (s == 0) return true; var prev = Levels.Season(s - 1); return Stars(Levels.IndexOf(prev[Mathf.Min(1, prev.Count - 1)])) > 0; }
    bool LevelUnlocked(int idx) { var d = Levels.All[idx]; if (!SeasonUnlocked(d.season)) return false; var list = Levels.Season(d.season); int k = list.IndexOf(d); return k == 0 || Stars(Levels.IndexOf(list[k - 1])) > 0; }
    int TotalStars() { int s = 0; for (int i = 0; i < Levels.All.Count; i++) s += Stars(i); return s; }

    // ===================================================================== flow
    void Clear() { foreach (var g in new[] { menuRoot, seasonsRoot, episodesRoot, introRoot, hudRoot, pauseRoot, resultRoot }) g.SetActive(false); Time.timeScale = 1; }
    void LoadWorld(LevelDef d, bool demo)
    {
        if (W != null) W.Destroy(); foreach (var p in pops) { p.life = 0; p.t.gameObject.SetActive(false); p.sh.gameObject.SetActive(false); }
        W = new World(d, demo);
        W.toast = Toast; W.popup = Popup; W.shake = s => shake = Mathf.Max(shake, s); W.slowmo = s => slowT = Mathf.Max(slowT, s);
        W.pranked = OnPrank; W.finished = OnFinished;
        cam.backgroundColor = Art.SeasonDark[d.season]; Sfx.SetSeason(d.season);
        FrameCamera(true);
    }
    void ShowMenu() { Clear(); st = St.Menu; menuRoot.SetActive(true); LoadWorld(Levels.All[0], true); menuStars.text = TotalStars() + " / " + Levels.All.Count * 3 + " STARS"; Fade(); }
    void ShowSeasons()
    {
        Clear(); st = St.Seasons; seasonsRoot.SetActive(true);
        for (int s = 0; s < 3; s++)
        {
            var c = seasonCards[s]; bool un = SeasonUnlocked(s); int got = 0, max = 0; foreach (var d in Levels.Season(s)) { got += Stars(Levels.IndexOf(d)); max += 3; }
            c.transform.Find("lock").gameObject.SetActive(!un);
            c.transform.Find("stars").GetComponent<Text>().text = un ? got + " / " + max + " STARS" : (s == 1 ? "Clear S1 Episode 2" : "Clear S2 Episode 2");
            c.GetComponent<Button>().interactable = un;
        }
    }
    void ShowEpisodes(int s)
    {
        Clear(); st = St.Episodes; season = s; episodesRoot.SetActive(true); epTitle.text = Levels.SeasonTag[s] + " \u00b7 " + Levels.SeasonNames[s].ToUpper();
        if (W == null || W.season != s || !W.demo) LoadWorld(Levels.Season(s)[0], true);
        foreach (Transform t in episodesRow) Destroy(t.gameObject);
        var list = Levels.Season(s); float wCard = 250, gap = 24, x0 = -(list.Count - 1) * (wCard + gap) / 2;
        for (int i = 0; i < list.Count; i++)
        {
            int idx = Levels.IndexOf(list[i]); bool un = LevelUnlocked(idx);
            var b = UI.Btn(episodesRow, "", un ? Art.SeasonCol[s] : new Color(.45f, .42f, .5f), new Vector2(.5f, .5f), new Vector2(x0 + i * (wCard + gap), 0), new Vector2(wCard, 250), () => { if (LevelUnlocked(idx)) StartLevel(idx); });
            UI.Shadowed(UI.Txt(b.transform, "EPISODE " + (i + 1), 22, new Color(1, 1, 1, .85f), TextAnchor.MiddleCenter, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -34), new Vector2(-20, 30), FontStyle.Bold));
            UI.Shadowed(UI.Txt(b.transform, list[i].title, 30, Color.white, TextAnchor.MiddleCenter, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, 18), new Vector2(-24, 80), FontStyle.Bold));
            if (un && Stars(idx) > 0) for (int k = 0; k < 3; k++) UI.Img(b.transform, "star", Art.Star, k < Stars(idx) ? Art.Yellow : new Color(0, 0, 0, .25f), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, .5f), new Vector2((k - 1) * 46, 66), new Vector2(42, 42));
            else UI.Shadowed(UI.Txt(b.transform, un ? "NEW!" : "LOCKED", 34, un ? Art.Yellow : Color.white, TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 66), new Vector2(-20, 40), FontStyle.Bold));
            UI.Txt(b.transform, un && Best(idx) > 0 ? "Best rating " + Best(idx) + "%" : list[i].pranks.Count + " pranks", 20, new Color(1, 1, 1, .85f), TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 28), new Vector2(-20, 26));
        }
    }
    void StartLevel(int idx)
    {
        curIdx = idx; cur = Levels.All[idx]; Clear(); st = St.Intro; LoadWorld(cur, false); introRoot.SetActive(true);
        var list = Levels.Season(cur.season);
        introSub.text = Levels.SeasonTag[cur.season] + " \u00b7 EPISODE " + (list.IndexOf(cur) + 1);
        introTitle.text = cur.title; introHint.text = cur.hint;
        introStats.text = "Pranks needed: " + cur.min + " of " + cur.pranks.Count + "     Time: " + Clock(cur.time);
        Fade();
    }
    void BeginPlay() { Clear(); st = St.Play; hudRoot.SetActive(true); shownRating = 0; Toast(curIdx == 0 ? "Tap the floor to walk. Tap furniture to use it. Icons show what you can do." : "ACTION! We're live.", 4); Sfx.Play("door"); }
    void Pause() { if (st != St.Play) return; st = St.Pause; pauseRoot.SetActive(true); Time.timeScale = 0; }
    void Resume() { pauseRoot.SetActive(false); st = St.Play; Time.timeScale = 1; }
    void ToggleSneak() { if (W == null) return; W.sneak = !W.sneak; sneakImg.color = W.sneak ? Art.Purple : new Color(.25f, .2f, .3f, .85f); sneakT.text = W.sneak ? "SNEAKING" : "SNEAK"; }

    void OnPrank(PrankDef k, bool combo) { flashA = .25f; }
    void OnFinished(string r)
    {
        resWin = r == "win"; float delay = r == "caught" ? .2f : .9f;
        StartCoroutine(ShowResultLater(delay, r));
    }
    System.Collections.IEnumerator ShowResultLater(float d, string r)
    {
        yield return new WaitForSecondsRealtime(d);
        Time.timeScale = 1; st = St.Result; hudRoot.SetActive(false); resultRoot.SetActive(true);
        int rating = cur.MaxScore > 0 ? Mathf.Clamp(Mathf.RoundToInt(W.score * 100f / cur.MaxScore), 0, 100) : 0;
        resTarget = rating; resT = 0; resRecord = false;
        int stars = r == "win" ? (rating >= 90 ? 3 : rating >= 60 ? 2 : 1) : 0; resStarsN = stars;
        if (r == "win")
        {
            if (rating > Best(curIdx)) { resRecord = Best(curIdx) > 0 || true; PlayerPrefs.SetInt("pnd_best_" + curIdx, rating); }
            if (stars > Stars(curIdx)) PlayerPrefs.SetInt("pnd_stars_" + curIdx, stars);
            PlayerPrefs.Save();
        }
        resTitle.text = r == "win" ? "THAT'S A WRAP!" : r == "caught" ? "CAUGHT!" : "TIME'S UP!";
        resTitle.color = r == "win" ? Art.Yellow : Art.Red;
        resSub.text = cur.title;
        resLine.text = r == "win" ? (rating >= 90 ? "Record ratings! The network loves you." : rating >= 60 ? "Solid episode. The audience wants more pranks!" : "It aired... barely. Try chaining pranks for COMBOS.")
            : r == "caught" ? "Grumbold caught Ziggy red-handed. The network wants a reshoot!" : "Not enough pranks before the credits rolled (" + W.pranksDone + "/" + cur.min + ").";
        resStats.text = "Pranks " + W.pranksDone + "/" + cur.pranks.Count + "      Combos " + W.combos + "      Time left " + Clock(W.timeLeft);
        resBest.text = "Best rating: " + Best(curIdx) + "%";
        int next = curIdx + 1; bool hasNext = r == "win" && next < Levels.All.Count && LevelUnlocked(next);
        resNext.gameObject.SetActive(hasNext);
        UI.Label(resNext).text = hasNext && Levels.All[next].season != cur.season ? "NEXT SEASON" : "NEXT";
        for (int i = 0; i < 3; i++) { resStars[i].color = new Color(.3f, .25f, .35f, 1); resStars[i].transform.localScale = Vector3.one; }
        resBadge.gameObject.SetActive(false);
        resCard.transform.localScale = Vector3.one * .6f;
        if (r != "win") Sfx.Play("fail");
    }

    // ===================================================================== update
    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (slowT > 0) { slowT -= dt; Time.timeScale = st == St.Play || st == St.Result ? .35f : Time.timeScale; if (slowT <= 0 && st != St.Pause) Time.timeScale = 1; }
        if (W != null && st != St.Pause) { float wdt = Time.deltaTime * dbgSpeed; while (wdt > 0) { float step = Mathf.Min(wdt, .05f); W.Update(step); wdt -= step; } }
        if (st == St.Play) { HandleInput(); UpdateHUD(dt); }
        if (st == St.Menu) { menuT += dt; }
        if (Input.GetKeyDown(KeyCode.Escape)) { if (st == St.Play) Pause(); else if (st == St.Pause) Resume(); }
        if (st == St.Play && Input.GetKeyDown(KeyCode.S)) ToggleSneak();
        if (st == St.Intro && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))) BeginPlay();
        FrameCamera(false);
        UpdatePops(dt);
        // result animation
        if (st == St.Result) AnimateResult(dt);
        fadeA = Mathf.Max(0, fadeA - dt * 2.5f); fade.color = new Color(0, 0, 0, fadeA); fade.raycastTarget = fadeA > .5f;
        flashA = Mathf.Max(0, flashA - dt * 2); flash.color = new Color(1, 1, 1, flashA);
        bool portrait = Screen.height > Screen.width * 1.05f; rotateRoot.SetActive(portrait);
        if (toastRT != null) { float a = Mathf.Clamp01((toastT0 - Time.unscaledTime) * 2); toastBg.color = new Color(0.12f, .08f, .16f, .85f * a); toastT.color = new Color(1, 1, 1, a); }
    }

    void HandleInput()
    {
        if (W == null || W.over) return;
        for (int i = 0; i < Input.touchCount; i++)
        {
            var t = Input.GetTouch(i); lastTouch = Time.unscaledTime;
            if (t.phase == TouchPhase.Began && !EventSystem.current.IsPointerOverGameObject(t.fingerId)) W.Tap(cam.ScreenToWorldPoint(t.position));
        }
        if (Input.touchCount == 0 && Time.unscaledTime - lastTouch > .6f && Input.GetMouseButtonDown(0) && !EventSystem.current.IsPointerOverGameObject())
            W.Tap(cam.ScreenToWorldPoint(Input.mousePosition));
    }

    void FrameCamera(bool snap)
    {
        if (W == null) return;
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float topPx = 92, botPx = st == St.Play || st == St.Pause ? 104 : 30; float refH = 720;
        float houseBot = -.45f, houseTop = W.floors * Art.FloorH + (W.floors == 1 ? 1.2f : .25f);
        float u = 1 - (topPx + botPx) / refH; float viewH = (houseTop - houseBot) / u;
        if (st == St.Menu || st == St.Seasons || st == St.Episodes) viewH = (houseTop - houseBot + 3.2f);
        float size = viewH / 2; float viewW = viewH * aspect;
        float cy = houseBot - botPx / refH * viewH + viewH / 2;
        if (st == St.Menu || st == St.Seasons || st == St.Episodes) cy = houseBot + viewH / 2 - .4f;
        float cx = W.width / 2;
        if (viewW < W.width + 1.2f)
        {
            float target = W.pl != null ? W.pl.pos.x : W.nb.pos.x;
            if (st == St.Menu || st == St.Seasons || st == St.Episodes) target = W.width / 2 + Mathf.Sin(menuT * .15f) * (W.width - viewW + 1.2f) / 2;
            cx = Mathf.Clamp(target, viewW / 2 - .6f, W.width - viewW / 2 + .6f);
        }
        var want = new Vector3(cx, cy, -10);
        camPos = snap ? want : Vector3.Lerp(camPos, want, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 6));
        cam.orthographicSize = snap ? size : Mathf.Lerp(cam.orthographicSize, size, 1 - Mathf.Exp(-Time.unscaledDeltaTime * 6));
        shake = Mathf.Max(0, shake - Time.unscaledDeltaTime * 1.6f);
        var off = shake > 0 ? (Vector3)(Random.insideUnitCircle * shake * .35f) : Vector3.zero;
        cam.transform.position = camPos + off;
    }

    void UpdateHUD(float dt)
    {
        timerT.text = Clock(W.timeLeft); timerT.color = W.timeLeft < 20 ? Color.Lerp(Color.white, Art.Red, Mathf.PingPong(Time.time * 3, 1)) : Color.white;
        int rating = cur.MaxScore > 0 ? Mathf.RoundToInt(W.score * 100f / cur.MaxScore) : 0;
        shownRating = Mathf.MoveTowards(shownRating, rating, dt * 60); ratingT.text = Mathf.RoundToInt(shownRating) + "%"; ratingFill.fillAmount = shownRating / 100f;
        pranksT.text = "PRANKS  " + W.pranksDone + "/" + cur.pranks.Count + (W.pranksDone < cur.min ? "   (need " + cur.min + ")" : "   EXIT OPEN!");
        pranksT.color = W.pranksDone >= cur.min ? Art.Green : Color.white;
        angerFill.fillAmount = W.anger; angerFill.color = Color.Lerp(Art.Orange, Art.Red, W.anger);
        angerFace.localRotation = Quaternion.Euler(0, 0, W.anger > .3f ? Mathf.Sin(Time.time * 30) * 6 * W.anger : 0);
        var na = W.NextAct; var np = W.PropOf(na.prop);
        nextIcon.sprite = np.art.sprite; nextIcon.preserveAspect = true;
        string verb = na.pose == Pose.Lie ? "Nap" : na.pose == Pose.Bath ? "Soak" : na.pose == Pose.Sit ? "Sit" : "Use";
        nextT.text = "NEXT: " + (PropNames.TryGetValue(np.d.kind, out var nm) ? nm : np.d.kind);
        onAirDot.color = new Color(1, .2f, .28f, .5f + .5f * Mathf.Round(Mathf.PingPong(Time.time * 1.5f, 1)));
        for (int i = 0; i < invSlots.Count; i++)
        {
            bool has = i < W.inventory.Count; invIcons[i].enabled = has;
            if (has) invIcons[i].sprite = Art.Item(W.inventory[i]);
            invSlots[i].color = has ? new Color(1, 1, 1, .95f) : new Color(1, 1, 1, .35f);
        }
    }

    void AnimateResult(float dt)
    {
        resT += dt;
        resCard.transform.localScale = Vector3.one * Mathf.Min(1, .6f + resT * 4f) * (1 + Mathf.Max(0, .25f - resT) * .3f);
        float k = Mathf.Clamp01((resT - .35f) / 1.2f); int shown = Mathf.RoundToInt(resTarget * (1 - Mathf.Pow(1 - k, 3)));
        resRating.text = "AUDIENCE RATING  " + shown + "%";
        for (int i = 0; i < 3; i++)
        {
            float t0 = 1.0f + i * .35f;
            if (i < resStarsN && resT >= t0)
            {
                if (resStars[i].color != Art.Yellow) { resStars[i].color = Art.Yellow; Sfx.Play("star", .8f, 1 + i * .12f); }
                float e = Mathf.Clamp01((resT - t0) * 5); resStars[i].transform.localScale = Vector3.one * (1 + Mathf.Sin(e * Mathf.PI) * .45f);
            }
        }
        if (resWin && resRecord && resT > 2.2f && !resBadge.gameObject.activeSelf) { resBadge.gameObject.SetActive(true); Sfx.Play("armed"); }
        if (resBadge.gameObject.activeSelf) resBadge.transform.localRotation = Quaternion.Euler(0, 0, -12 + Mathf.Sin(Time.time * 4) * 3);
    }

    // ===================================================================== feedback
    void Toast(string s) => Toast(s, 3.2f);
    void Toast(string s, float dur) { toastT.text = s; toastT0 = Time.unscaledTime + dur; }
    void Popup(Vector2 at, string s, Color c)
    {
        Pop p = pops.Find(q => q.life <= 0);
        if (p == null)
        {
            p = new Pop(); p.sh = MkTM(-1); p.t = MkTM(0); pops.Add(p);
        }
        p.t.text = p.sh.text = s; p.t.color = c; p.life = 2.0f; p.v = new Vector3(0, 1.0f, 0);
        p.t.transform.position = new Vector3(at.x, at.y, 0); p.sh.transform.position = p.t.transform.position + new Vector3(.05f, -.05f, 0);
        p.t.gameObject.SetActive(true); p.sh.gameObject.SetActive(true);
    }
    TextMesh MkTM(int o)
    {
        var g = new GameObject("pop"); var t = g.AddComponent<TextMesh>(); t.font = Art.Font; t.fontSize = 64; t.characterSize = .085f; t.anchor = TextAnchor.MiddleCenter; t.fontStyle = FontStyle.Bold;
        var mr = g.GetComponent<MeshRenderer>(); mr.material = Art.Font.material; mr.sortingOrder = 200 + o; if (o < 0) t.color = new Color(0.1f, .05f, .12f, .8f); return t;
    }
    void UpdatePops(float dt)
    {
        foreach (var p in pops)
        {
            if (p.life <= 0) continue; p.life -= dt;
            if (p.life <= 0) { p.t.gameObject.SetActive(false); p.sh.gameObject.SetActive(false); continue; }
            p.t.transform.position += p.v * dt * .6f; p.sh.transform.position = p.t.transform.position + new Vector3(.05f, -.05f, 0);
            float age = 2.0f - p.life; float sc = Mathf.Min(1, age * 8) * (1 + Mathf.Max(0, .15f - age) * 3);
            p.t.transform.localScale = p.sh.transform.localScale = Vector3.one * sc;
            float a = Mathf.Clamp01(p.life * 3); var c = p.t.color; c.a = a; p.t.color = c; p.sh.color = new Color(.1f, .05f, .12f, .8f * a);
        }
    }
    void Fade() { fadeA = 1; }
    static string Clock(float t) { int s = Mathf.Max(0, Mathf.CeilToInt(t)); return (s / 60) + ":" + (s % 60).ToString("00"); }

    // ===================================================================== UI construction
    void BuildUI()
    {
        var cg = new GameObject("Canvas"); var canvas = cg.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
        scaler = cg.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1280, 720); scaler.matchWidthOrHeight = 1;
        cg.AddComponent<GraphicRaycaster>(); canvasRT = (RectTransform)cg.transform;
        var C = canvasRT; Color dark = new Color(.12f, .08f, .16f, .88f);

        // ---------------- MENU
        menuRoot = UI.Full(C, "menu").gameObject;
        var vg = UI.Img(menuRoot.transform, "shade", Art.White, new Color(0.08f, .04f, .12f, .45f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        var tv = UI.Panel(menuRoot.transform, "tvframe", new Color(.16f, .1f, .2f, .92f), new Vector2(.5f, .5f), new Vector2(0, 70), new Vector2(720, 330), 40);
        UI.Img(tv.transform, "tvinner", Art.Panel(30), new Color(1, 1, 1, .06f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(680, 290), true);
        var onair = UI.Panel(tv.transform, "onair", Art.OnAir, new Vector2(.5f, 1), new Vector2(0, -36), new Vector2(170, 44), 20);
        UI.Txt(onair.transform, "ON AIR", 24, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(12, 0), Vector2.zero, FontStyle.Bold);
        UI.Img(onair.transform, "dot", Art.Circle, Color.white, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(30, 0), new Vector2(16, 16));
        UI.Shadowed(UI.Txt(tv.transform, "PRANK", 92, Art.Yellow, TextAnchor.MiddleCenter, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 42), new Vector2(700, 110), FontStyle.Bold), 5);
        UI.Shadowed(UI.Txt(tv.transform, "NEXT DOOR", 64, Art.Orange, TextAnchor.MiddleCenter, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -36), new Vector2(700, 80), FontStyle.Bold), 4);
        UI.Txt(tv.transform, "Sneak in. Set the pranks. Don't get caught. The whole country is watching.", 22, new Color(1, 1, 1, .85f), TextAnchor.MiddleCenter, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 40), new Vector2(660, 40));
        UI.Btn(menuRoot.transform, "PLAY", Art.Green, new Vector2(.5f, .5f), new Vector2(0, -170), new Vector2(300, 92), ShowSeasons, 44);
        menuStars = UI.Shadowed(UI.Txt(menuRoot.transform, "", 28, Art.Yellow, TextAnchor.MiddleCenter, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -248), new Vector2(400, 40), FontStyle.Bold));
        Button snd = null, mus = null;
        snd = UI.Btn(menuRoot.transform, Sfx.SoundOn ? "SOUND ON" : "SOUND OFF", new Color(.3f, .25f, .4f), new Vector2(0, 0), new Vector2(120, 50), new Vector2(200, 64), () => { Sfx.SoundOn = !Sfx.SoundOn; PlayerPrefs.SetInt("pnd_snd", Sfx.SoundOn ? 1 : 0); UI.Label(snd).text = Sfx.SoundOn ? "SOUND ON" : "SOUND OFF"; }, 22);
        mus = UI.Btn(menuRoot.transform, Sfx.MusicOn ? "MUSIC ON" : "MUSIC OFF", new Color(.3f, .25f, .4f), new Vector2(0, 0), new Vector2(334, 50), new Vector2(200, 64), () => { Sfx.MusicOn = !Sfx.MusicOn; PlayerPrefs.SetInt("pnd_mus", Sfx.MusicOn ? 1 : 0); Sfx.ApplyMusic(); UI.Label(mus).text = Sfx.MusicOn ? "MUSIC ON" : "MUSIC OFF"; }, 22);
        UI.Txt(menuRoot.transform, "Tap floor = walk  \u00b7  tap furniture = use  \u00b7  SNEAK past pets", 20, new Color(1, 1, 1, .7f), TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-330, 50), new Vector2(620, 30));

        // ---------------- SEASONS
        seasonsRoot = UI.Full(C, "seasons").gameObject;
        UI.Img(seasonsRoot.transform, "shade", Art.White, new Color(0.08f, .04f, .12f, .55f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        UI.Shadowed(UI.Txt(seasonsRoot.transform, "PICK A SEASON", 46, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -70), new Vector2(800, 60), FontStyle.Bold), 4);
        string[] blurbs = { "A quiet suburb. A very loud neighbour.", "Sun, sand and seagulls. Grumbold's holiday is ruined.", "A creaky manor, a full moon and candles everywhere." };
        for (int s = 0; s < 3; s++)
        {
            int ss = s;
            var b = UI.Btn(seasonsRoot.transform, "", Art.SeasonCol[s], new Vector2(.5f, .5f), new Vector2((s - 1) * 340, -10), new Vector2(310, 380), () => ShowEpisodes(ss));
            var thumb = UI.Img(b.transform, "thumb", Art.Room(s, s == 0 ? "living" : s == 1 ? "bar" : "foyer", "room_" + s + "_" + (s == 0 ? "living" : s == 1 ? "bar" : "foyer")), Color.white, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -16), new Vector2(278, 170));
            var prop = Art.Prop(s == 0 ? "sofa" : s == 1 ? "tikibar" : "throne");
            var pi = UI.Img(thumb.transform, "prop", prop.sprite, Color.white, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 8), new Vector2(prop.sprite.rect.width, prop.sprite.rect.height) * .9f);
            UI.Shadowed(UI.Txt(b.transform, Levels.SeasonTag[s], 22, new Color(1, 1, 1, .9f), TextAnchor.MiddleCenter, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, -16), new Vector2(-20, 30), FontStyle.Bold));
            UI.Shadowed(UI.Txt(b.transform, Levels.SeasonNames[s], 32, Color.white, TextAnchor.MiddleCenter, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, -52), new Vector2(-20, 44), FontStyle.Bold));
            UI.Txt(b.transform, blurbs[s], 18, new Color(1, 1, 1, .9f), TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 80), new Vector2(-36, 50));
            var stt = UI.Shadowed(UI.Txt(b.transform, "", 24, Art.Yellow, TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 32), new Vector2(-20, 34), FontStyle.Bold)); stt.name = "stars"; stt.gameObject.name = "stars";
            var lk = UI.Img(b.transform, "lock", Art.Panel(24), new Color(.1f, .06f, .14f, .7f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero, true); lk.gameObject.name = "lock";
            UI.Shadowed(UI.Txt(lk.transform, "LOCKED", 34, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0, 30), Vector2.zero, FontStyle.Bold));
            seasonCards.Add(b.gameObject);
        }
        UI.Btn(seasonsRoot.transform, "BACK", new Color(.35f, .3f, .45f), new Vector2(0, 1), new Vector2(110, -60), new Vector2(160, 64), ShowMenu, 26);

        // ---------------- EPISODES
        episodesRoot = UI.Full(C, "episodes").gameObject;
        UI.Img(episodesRoot.transform, "shade", Art.White, new Color(0.08f, .04f, .12f, .55f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        epTitle = UI.Shadowed(UI.Txt(episodesRoot.transform, "", 42, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -70), new Vector2(900, 60), FontStyle.Bold), 4);
        episodesRow = UI.Rect(episodesRoot.transform, "row", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -10), new Vector2(1200, 300));
        UI.Btn(episodesRoot.transform, "BACK", new Color(.35f, .3f, .45f), new Vector2(0, 1), new Vector2(110, -60), new Vector2(160, 64), ShowSeasons, 26);

        // ---------------- INTRO CARD (clapperboard)
        introRoot = UI.Full(C, "intro").gameObject;
        UI.Img(introRoot.transform, "shade", Art.White, new Color(0, 0, 0, .45f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        var ic = UI.Panel(introRoot.transform, "card", dark, new Vector2(.5f, .5f), new Vector2(0, 0), new Vector2(720, 430), 30);
        var stripe = UI.Img(ic.transform, "clap", Art.Panel(22), Art.Cream, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -14), new Vector2(690, 46), true);
        for (int i = 0; i < 9; i++) UI.Img(stripe.transform, "s", Art.White, Art.Ink, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(30 + i * 80, 0), new Vector2(34, 46)).rectTransform.localRotation = Quaternion.Euler(0, 0, 25);
        introSub = UI.Txt(ic.transform, "", 24, Art.Orange, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -92), new Vector2(680, 34), FontStyle.Bold);
        introTitle = UI.Shadowed(UI.Txt(ic.transform, "", 52, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -140), new Vector2(680, 64), FontStyle.Bold), 3);
        introHint = UI.Txt(ic.transform, "", 23, new Color(1, 1, 1, .9f), TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -212), new Vector2(620, 80));
        introStats = UI.Txt(ic.transform, "", 22, Art.Yellow, TextAnchor.MiddleCenter, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 118), new Vector2(680, 30), FontStyle.Bold);
        UI.Btn(ic.transform, "ACTION!", Art.Red, new Vector2(.5f, 0), new Vector2(80, 56), new Vector2(240, 72), BeginPlay, 34);
        UI.Btn(ic.transform, "BACK", new Color(.35f, .3f, .45f), new Vector2(.5f, 0), new Vector2(-150, 56), new Vector2(160, 64), () => ShowEpisodes(cur.season), 24);

        // ---------------- HUD
        hudRoot = UI.Full(C, "hud").gameObject; var hr = hudRoot.transform;
        // top-left group, spaced from the screen edges
        UI.Btn(hr, "II", new Color(.3f, .22f, .38f), new Vector2(0, 1), new Vector2(28 + 32, -24 - 32), new Vector2(64, 64), Pause, 28);
        var tp = UI.Panel(hr, "timer", dark, new Vector2(0, 1), new Vector2(108, -24), new Vector2(116, 64)); tp.rectTransform.pivot = new Vector2(0, 1); tp.rectTransform.anchoredPosition = new Vector2(108, -24);
        timerT = UI.Txt(tp.transform, "0:00", 30, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);
        var rp = UI.Panel(hr, "rating", dark, new Vector2(0, 1), Vector2.zero, new Vector2(270, 64)); rp.rectTransform.pivot = new Vector2(0, 1); rp.rectTransform.anchoredPosition = new Vector2(236, -24);
        onAirDot = UI.Img(rp.transform, "dot", Art.Circle, Art.OnAir, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(22, 10), new Vector2(16, 16));
        UI.Txt(rp.transform, "RATING", 16, new Color(1, 1, 1, .8f), TextAnchor.MiddleLeft, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(76, 11), new Vector2(90, 20), FontStyle.Bold);
        var rbg = UI.Img(rp.transform, "bar", Art.Panel(10), new Color(1, 1, 1, .15f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(14, -13), new Vector2(170, 16), true);
        ratingFill = UI.Img(rbg.transform, "fill", Art.White, Art.Yellow, Vector2.zero, Vector2.one, new Vector2(0, .5f), Vector2.zero, Vector2.zero);
        ratingFill.type = Image.Type.Filled; ratingFill.fillMethod = Image.FillMethod.Horizontal; ratingFill.fillAmount = 0;
        ratingT = UI.Txt(rp.transform, "0%", 28, Art.Yellow, TextAnchor.MiddleRight, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-46, 0), new Vector2(80, 50), FontStyle.Bold);
        var pp = UI.Panel(hr, "pranks", dark, new Vector2(0, 1), Vector2.zero, new Vector2(370, 40)); pp.rectTransform.pivot = new Vector2(0, 1); pp.rectTransform.anchoredPosition = new Vector2(28, -100);
        pranksT = UI.Txt(pp.transform, "", 20, Color.white, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(10, 0), new Vector2(-24, 0), FontStyle.Bold);
        // top-right: rage meter + next activity
        var ap = UI.Panel(hr, "anger", dark, new Vector2(1, 1), Vector2.zero, new Vector2(300, 64)); ap.rectTransform.pivot = new Vector2(1, 1); ap.rectTransform.anchoredPosition = new Vector2(-28, -24);
        angerFace = UI.Img(ap.transform, "face", Art.Neighbour.headAngry, Color.white, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(34, 0), new Vector2(50, 50)).rectTransform;
        UI.Txt(ap.transform, "GRUMBOLD'S RAGE", 15, new Color(1, 1, 1, .8f), TextAnchor.MiddleLeft, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(150, 12), new Vector2(200, 20), FontStyle.Bold);
        var abg = UI.Img(ap.transform, "bar", Art.Panel(10), new Color(1, 1, 1, .15f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(66, -12), new Vector2(214, 18), true);
        angerFill = UI.Img(abg.transform, "fill", Art.White, Art.Red, Vector2.zero, Vector2.one, new Vector2(0, .5f), Vector2.zero, Vector2.zero);
        angerFill.type = Image.Type.Filled; angerFill.fillMethod = Image.FillMethod.Horizontal;
        var np = UI.Panel(hr, "next", dark, new Vector2(1, 1), Vector2.zero, new Vector2(300, 48)); np.rectTransform.pivot = new Vector2(1, 1); np.rectTransform.anchoredPosition = new Vector2(-28, -96);
        nextIcon = UI.Img(np.transform, "icon", Art.White, Color.white, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(30, 0), new Vector2(40, 40));
        nextT = UI.Txt(np.transform, "", 20, Color.white, TextAnchor.MiddleLeft, Vector2.zero, Vector2.one, new Vector2(30, 0), new Vector2(-70, 0), FontStyle.Bold);
        // bottom-left: SNEAK toggle
        var sb = UI.Btn(hr, "SNEAK", new Color(.25f, .2f, .3f), new Vector2(0, 0), new Vector2(28 + 90, 24 + 38), new Vector2(180, 76), ToggleSneak, 26);
        sneakImg = sb.GetComponent<Image>(); sneakT = UI.Label(sb);
        // bottom-centre: inventory
        var inv = UI.Panel(hr, "inv", dark, new Vector2(.5f, 0), new Vector2(0, 24 + 38), new Vector2(6 * 74 + 20, 84)); inv.rectTransform.pivot = new Vector2(.5f, .5f);
        for (int i = 0; i < 6; i++)
        {
            var s = UI.Img(inv.transform, "slot", Art.Panel(14), new Color(1, 1, 1, .35f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(47 + i * 74, 0), new Vector2(64, 64), true);
            s.color = new Color(1, 1, 1, .3f); invSlots.Add(s);
            var ii = UI.Img(s.transform, "icon", Art.White, Color.white, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(56, 56)); invIcons.Add(ii);
        }
        UI.Txt(inv.transform, "ITEMS", 14, new Color(1, 1, 1, .6f), TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, 10), new Vector2(100, 20), FontStyle.Bold);
        // toast
        toastBg = UI.Panel(hr, "toast", new Color(0, 0, 0, 0), new Vector2(.5f, 1), new Vector2(0, -170), new Vector2(700, 50), 24); toastRT = toastBg.rectTransform;
        toastT = UI.Txt(toastBg.transform, "", 22, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-30, 0), FontStyle.Bold);

        // ---------------- PAUSE
        pauseRoot = UI.Full(C, "pause").gameObject;
        var ps = UI.Img(pauseRoot.transform, "shade", Art.White, new Color(0, 0, 0, .55f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); ps.raycastTarget = true;
        var pc = UI.Panel(pauseRoot.transform, "card", dark, new Vector2(.5f, .5f), Vector2.zero, new Vector2(460, 470), 30);
        UI.Shadowed(UI.Txt(pc.transform, "COMMERCIAL BREAK", 34, Art.Yellow, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -48), new Vector2(440, 50), FontStyle.Bold), 3);
        UI.Btn(pc.transform, "RESUME", Art.Green, new Vector2(.5f, 1), new Vector2(0, -126), new Vector2(320, 70), Resume, 30);
        UI.Btn(pc.transform, "RESTART", Art.Orange, new Vector2(.5f, 1), new Vector2(0, -210), new Vector2(320, 70), () => StartLevel(curIdx), 30);
        UI.Btn(pc.transform, "EPISODES", Art.Blue, new Vector2(.5f, 1), new Vector2(0, -294), new Vector2(320, 70), () => ShowEpisodes(cur.season), 30);
        Button ps1 = null, pm1 = null;
        ps1 = UI.Btn(pc.transform, Sfx.SoundOn ? "SOUND ON" : "SOUND OFF", new Color(.3f, .25f, .4f), new Vector2(.5f, 1), new Vector2(-82, -380), new Vector2(156, 58), () => { Sfx.SoundOn = !Sfx.SoundOn; PlayerPrefs.SetInt("pnd_snd", Sfx.SoundOn ? 1 : 0); UI.Label(ps1).text = Sfx.SoundOn ? "SOUND ON" : "SOUND OFF"; }, 20);
        pm1 = UI.Btn(pc.transform, Sfx.MusicOn ? "MUSIC ON" : "MUSIC OFF", new Color(.3f, .25f, .4f), new Vector2(.5f, 1), new Vector2(82, -380), new Vector2(156, 58), () => { Sfx.MusicOn = !Sfx.MusicOn; PlayerPrefs.SetInt("pnd_mus", Sfx.MusicOn ? 1 : 0); Sfx.ApplyMusic(); UI.Label(pm1).text = Sfx.MusicOn ? "MUSIC ON" : "MUSIC OFF"; }, 20);

        // ---------------- RESULT CARD
        resultRoot = UI.Full(C, "result").gameObject;
        var rs = UI.Img(resultRoot.transform, "shade", Art.White, new Color(0, 0, 0, .55f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); rs.raycastTarget = true;
        resCard = UI.Panel(resultRoot.transform, "card", dark, new Vector2(.5f, .5f), new Vector2(0, 0), new Vector2(700, 520), 30);
        var rt = resCard.transform;
        resTitle = UI.Shadowed(UI.Txt(rt, "", 54, Art.Yellow, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -54), new Vector2(680, 66), FontStyle.Bold), 4);
        resSub = UI.Txt(rt, "", 24, new Color(1, 1, 1, .8f), TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -104), new Vector2(680, 30), FontStyle.Bold);
        for (int i = 0; i < 3; i++) { resStars[i] = UI.Img(rt, "star", Art.Star, Color.gray, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, .5f), new Vector2((i - 1) * 96, -170 - (i == 1 ? 8 : 0)), new Vector2(i == 1 ? 92 : 78, i == 1 ? 92 : 78)); }
        resRating = UI.Shadowed(UI.Txt(rt, "", 34, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -244), new Vector2(680, 44), FontStyle.Bold));
        resStats = UI.Txt(rt, "", 22, new Color(1, 1, 1, .9f), TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -286), new Vector2(680, 30));
        resLine = UI.Txt(rt, "", 22, Art.Orange, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -336), new Vector2(620, 56), FontStyle.Bold);
        resBest = UI.Txt(rt, "", 20, new Color(1, 1, 1, .7f), TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -384), new Vector2(680, 28));
        resBadge = UI.Panel(rt, "badge", Art.Pink, new Vector2(1, 1), new Vector2(-90, -150), new Vector2(170, 52), 24);
        UI.Shadowed(UI.Txt(resBadge.transform, "NEW RECORD!", 24, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold));
        UI.Btn(rt, "RETRY", Art.Orange, new Vector2(.5f, 0), new Vector2(-220, 64), new Vector2(190, 72), () => StartLevel(curIdx), 28);
        UI.Btn(rt, "EPISODES", Art.Blue, new Vector2(.5f, 0), new Vector2(0, 64), new Vector2(210, 72), () => ShowEpisodes(cur.season), 28);
        resNext = UI.Btn(rt, "NEXT", Art.Green, new Vector2(.5f, 0), new Vector2(220, 64), new Vector2(190, 72), () => StartLevel(curIdx + 1), 28);

        // ---------------- overlays
        flash = UI.Img(C, "flash", Art.White, new Color(1, 1, 1, 0), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        fade = UI.Img(C, "fade", Art.White, Color.black, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        rotateRoot = UI.Full(C, "rotate").gameObject;
        var rr = UI.Img(rotateRoot.transform, "bg", Art.White, new Color(.1f, .06f, .14f, .96f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); rr.raycastTarget = true;
        UI.Shadowed(UI.Txt(rotateRoot.transform, "Rotate your phone\nto landscape", 44, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(600, 400), FontStyle.Bold), 3);
        rotateRoot.SetActive(false);
    }
}
