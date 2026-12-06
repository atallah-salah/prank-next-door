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
    Text timerT, ratingT, pranksT, nextT, toastT, sneakT, introTitle, introSub, introHint, introStats, epTitle, menuStars, episodeT, edgeHint;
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
        I = this;
#if UNITY_WEBGL && !UNITY_EDITOR
        Application.targetFrameRate = -1;   // browser requestAnimationFrame pacing: no setTimeout jitter
#else
        Application.targetFrameRate = 60;
#endif
        QualitySettings.vSyncCount = 0; Input.multiTouchEnabled = true;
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
        else if (a[0] == "adv" && W != null)   // deterministic frame step for motion capture (use with speed 0)
        {
            float d = float.Parse(arg, System.Globalization.CultureInfo.InvariantCulture);
            float wdt = d; while (wdt > 0) { float step = Mathf.Min(wdt, .05f); W.Update(step); wdt -= step; }
            FrameCamera(false, d); UpdatePops(d);
        }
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
    void BeginPlay() { Clear(); st = St.Play; hudRoot.SetActive(true); shownRating = 0; Toast(curIdx == 0 ? "Tap the floor to walk. Tap furniture to use it." : "ACTION! We're live.", 2.0f); Sfx.Play("door"); }
    void Pause() { if (st != St.Play) return; st = St.Pause; pauseRoot.SetActive(true); Time.timeScale = 0; }
    void Resume() { pauseRoot.SetActive(false); st = St.Play; Time.timeScale = 1; }
    void ToggleSneak() { if (W == null) return; W.sneak = !W.sneak; sneakImg.color = W.sneak ? new Color(.88f, .12f, .12f, .85f) : new Color(.18f, .18f, .2f, .55f); sneakT.color = Color.white; sneakT.text = W.sneak ? "SNEAKING" : "SNEAK"; }

    void OnPrank(PrankDef k, bool combo) { flashA = .18f; }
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
        FrameCamera(false, dt * dbgSpeed);
        UpdatePops(dt * dbgSpeed);
        // result animation
        if (st == St.Result) AnimateResult(dt);
        fadeA = Mathf.Max(0, fadeA - dt * 2.5f); fade.color = new Color(0, 0, 0, fadeA); fade.raycastTarget = fadeA > .5f;
        flashA = Mathf.Max(0, flashA - dt * 2); flash.color = new Color(.88f, .12f, .12f, flashA * .7f);
        bool portrait = Screen.height > Screen.width * 1.05f; rotateRoot.SetActive(portrait);
        if (toastRT != null) { float a = Mathf.Clamp01((toastT0 - Time.unscaledTime) * 2); toastBg.color = new Color(0, 0, 0, 0); toastT.color = new Color(1, 1, 1, a); }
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

    Vector3 camVel; float sizeVel, lookAhead, lookVel;
    void FrameCamera(bool snap, float dt = 0)
    {
        if (W == null) return;
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        bool play = st == St.Play || st == St.Pause || st == St.Intro || st == St.Result;
        // ~1.7 rooms wide so a stick figure is ~35–45% of screen height.
        float viewW = play ? Art.RoomW * 1.8f : Mathf.Max(W.width + 1.5f, Art.RoomW * 3f);
        float size = viewW / (2f * Mathf.Max(.5f, aspect));
        Vector2 focus = W.pl != null ? W.pl.pos : W.nb.pos;
        if (st == St.Intro && W.nb != null) focus = Vector2.Lerp(focus, W.nb.pos, .35f);
        float halfW = size * aspect;
        // look-ahead in the walking direction, itself smoothed so a turnaround doesn't whip the view
        if (W.pl != null && play) { float la = W.pl.moving ? W.pl.moveDir * Mathf.Min(1.2f, W.pl.vel * .45f) : lookAhead * .6f; lookAhead = dt > 0 ? Mathf.SmoothDamp(lookAhead, la, ref lookVel, .6f, 99f, dt) : la; }
        float cx = Mathf.Clamp(focus.x + lookAhead, halfW - .5f, Mathf.Max(halfW - .5f, W.width - halfW + .5f));
        float floorY = W.pl != null ? (W.pl.OnStairs(W) ? W.pl.pos.y : W.pl.Floor * Art.FloorH) : (W.nb.Floor * Art.FloorH);
        if (st != St.Play && st != St.Pause && W.nb != null) floorY = W.nb.Floor * Art.FloorH;
        float viewH = size * 2f;
        // Floor sits in the lower third so the figure reads large against the black void.
        float cy = floorY + viewH * .32f;
        if (!play) { cx = W.width / 2f; cy = (W.floors * Art.FloorH) * .45f; size = Mathf.Max(size, (W.floors * Art.FloorH + 1.5f) / 2f); }
        var want = new Vector3(cx, cy, -10);
        // critically-damped follow (SmoothDamp) instead of a frame-rate dependent lerp: no jitter, eases in and out
        if (snap || dt <= 0) { if (snap) { camPos = want; camVel = Vector3.zero; sizeVel = 0; cam.orthographicSize = size; } }
        else
        {
            camPos.x = Mathf.SmoothDamp(camPos.x, want.x, ref camVel.x, .3f, 60f, dt);
            camPos.y = Mathf.SmoothDamp(camPos.y, want.y, ref camVel.y, .38f, 60f, dt);
            camPos.z = -10;
            cam.orthographicSize = Mathf.SmoothDamp(cam.orthographicSize, size, ref sizeVel, .3f, 99f, dt);
        }
        W.Parallax(camPos.x);
        shake = Mathf.Max(0, shake - dt * 1.6f);
        var off = shake > 0 ? (Vector3)(Random.insideUnitCircle * shake * .25f) : Vector3.zero;
        cam.transform.position = camPos + off;

        if (edgeHint != null)
        {
            bool show = play && W.nb != null && st == St.Play;
            if (show)
            {
                var vp = cam.WorldToViewportPoint(W.nb.pos + new Vector2(0, 1.6f));
                show = vp.z > 0 && (vp.x < .07f || vp.x > .93f || vp.y < .1f || vp.y > .9f);
                if (show)
                {
                    float ax = Mathf.Clamp(vp.x, .08f, .92f), ay = Mathf.Clamp(vp.y, .16f, .86f);
                    edgeHint.rectTransform.anchorMin = edgeHint.rectTransform.anchorMax = new Vector2(ax, ay);
                    edgeHint.rectTransform.anchoredPosition = Vector2.zero;
                    edgeHint.text = vp.x < .5f ? "<  Grumbold" : "Grumbold  >";
                    edgeHint.alignment = vp.x < .5f ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight;
                }
            }
            edgeHint.gameObject.SetActive(show);
        }
    }

    void UpdateHUD(float dt)
    {
        timerT.text = Clock(W.timeLeft); timerT.color = W.timeLeft < 20 ? Color.Lerp(Color.white, Art.Red, Mathf.PingPong(Time.time * 3, 1)) : Color.white;
        int rating = cur.MaxScore > 0 ? Mathf.RoundToInt(W.score * 100f / cur.MaxScore) : 0;
        shownRating = Mathf.MoveTowards(shownRating, rating, dt * 60);
        ratingT.text = "Rating " + Mathf.RoundToInt(shownRating) + "%";
        pranksT.text = "Pranks  " + W.pranksDone + "/" + cur.pranks.Count + (W.pranksDone < cur.min ? "  (need " + cur.min + ")" : "  — exit open");
        pranksT.color = W.pranksDone >= cur.min ? Art.Red : new Color(1, 1, 1, .85f);
        angerFill.fillAmount = W.anger; angerFill.color = Art.Red;
        var na = W.NextAct; var np = W.PropOf(na.prop);
        nextT.text = "Next: " + (PropNames.TryGetValue(np.d.kind, out var nm) ? nm : np.d.kind);
        if (episodeT != null)
        {
            var list = Levels.Season(cur.season);
            episodeT.text = "Episode " + (list.IndexOf(cur) + 1);
        }
        for (int i = 0; i < invSlots.Count; i++)
        {
            bool has = i < W.inventory.Count; invIcons[i].enabled = has;
            if (has) invIcons[i].sprite = Art.Item(W.inventory[i]);
            invSlots[i].color = has ? new Color(1, 1, 1, .85f) : new Color(1, 1, 1, .16f);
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
        if (s.Contains("COMBO"))
            foreach (var q in pops) if (q != p && q.life > 0) { q.life = 0; q.t.gameObject.SetActive(false); q.sh.gameObject.SetActive(false); }
        p.t.text = p.sh.text = s; p.t.color = c; p.life = 1.7f; p.v = new Vector3(0, .4f, 0);
        float cs = s.Contains("COMBO") ? .07f : .05f; p.t.characterSize = p.sh.characterSize = cs;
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
            float age = 1.7f - p.life; float sc = Mathf.Min(1, age * 8) * (1 + Mathf.Max(0, .15f - age) * 3);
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
        var C = canvasRT;
        Color dark = new Color(.1f, .1f, .12f, .94f);
        Color chip = new Color(.1f, .1f, .12f, .7f);
        Color greyBtn = new Color(.35f, .35f, .38f, 1);
        Color whiteBtn = Color.white;

        // ---------------- MENU
        menuRoot = UI.Full(C, "menu").gameObject;
        UI.Img(menuRoot.transform, "shade", Art.White, new Color(.055f, .055f, .06f, 1f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        // Txt always uses a centre pivot: "PRANK NEXT D" is ~399px at size 58, left-aligned with the buttons (x=130).
        UI.Txt(menuRoot.transform, "PRANK NEXT D", 58, Color.white, TextAnchor.MiddleLeft, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(330, 150), new Vector2(400, 80), FontStyle.Bold);
        UI.Img(menuRoot.transform, "ban", Art.LogoBanana(), Color.white, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(547, 154), new Vector2(46, 84));
        UI.Txt(menuRoot.transform, "OR", 58, Color.white, TextAnchor.MiddleLeft, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(632, 150), new Vector2(120, 80), FontStyle.Bold);
        UI.Txt(menuRoot.transform, "Sneak in. Set the pranks. Don't get caught.", 20, new Color(1, 1, 1, .55f), TextAnchor.MiddleLeft, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(390, 96), new Vector2(520, 30));
        UI.Btn(menuRoot.transform, "PLAY", whiteBtn, new Vector2(0, .5f), new Vector2(260, 20), new Vector2(260, 64), ShowSeasons, 32);
        UI.Btn(menuRoot.transform, "SEASONS", greyBtn, new Vector2(0, .5f), new Vector2(260, -56), new Vector2(260, 64), ShowSeasons, 28);
        Button snd = null, mus = null;
        snd = UI.Btn(menuRoot.transform, Sfx.SoundOn ? "SOUND ON" : "SOUND OFF", greyBtn, new Vector2(0, .5f), new Vector2(260, -132), new Vector2(260, 56), () => { Sfx.SoundOn = !Sfx.SoundOn; PlayerPrefs.SetInt("pnd_snd", Sfx.SoundOn ? 1 : 0); UI.Label(snd).text = Sfx.SoundOn ? "SOUND ON" : "SOUND OFF"; }, 22);
        mus = UI.Btn(menuRoot.transform, Sfx.MusicOn ? "MUSIC ON" : "MUSIC OFF", greyBtn, new Vector2(0, .5f), new Vector2(260, -198), new Vector2(260, 56), () => { Sfx.MusicOn = !Sfx.MusicOn; PlayerPrefs.SetInt("pnd_mus", Sfx.MusicOn ? 1 : 0); Sfx.ApplyMusic(); UI.Label(mus).text = Sfx.MusicOn ? "MUSIC ON" : "MUSIC OFF"; }, 22);
        menuStars = UI.Txt(menuRoot.transform, "", 22, new Color(1, 1, 1, .7f), TextAnchor.MiddleLeft, new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(260, -258), new Vector2(300, 30), FontStyle.Bold);
        UI.Img(menuRoot.transform, "hero", Art.MenuHero(), Color.white, new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(1, .5f), new Vector2(-40, 10), new Vector2(560, 540));
        UI.Txt(menuRoot.transform, "Tap floor = walk    tap furniture = use    SNEAK past pets", 16, new Color(1, 1, 1, .4f), TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0, 0), new Vector2(530, 28), new Vector2(800, 24));

        // ---------------- SEASONS
        seasonsRoot = UI.Full(C, "seasons").gameObject;
        UI.Img(seasonsRoot.transform, "shade", Art.White, new Color(.055f, .055f, .06f, .72f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        UI.Txt(seasonsRoot.transform, "PICK A SEASON", 42, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -64), new Vector2(800, 56), FontStyle.Bold);
        string[] blurbs = { "A quiet suburb. A very loud neighbour.", "Sun, sand and seagulls. Grumbold's holiday is ruined.", "A creaky manor, a full moon and candles everywhere." };
        for (int s = 0; s < 3; s++)
        {
            int ss = s;
            var b = UI.Btn(seasonsRoot.transform, "", Art.SeasonCol[s], new Vector2(.5f, .5f), new Vector2((s - 1) * 340, -10), new Vector2(310, 380), () => ShowEpisodes(ss));
            var thumb = UI.Img(b.transform, "thumb", Art.Room(s, s == 0 ? "living" : s == 1 ? "bar" : "foyer", "room_" + s + "_" + (s == 0 ? "living" : s == 1 ? "bar" : "foyer")), Color.white, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -16), new Vector2(278, 170));
            var prop = Art.Prop(s == 0 ? "sofa" : s == 1 ? "tikibar" : "throne");
            UI.Img(thumb.transform, "prop", prop.sprite, Color.white, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 8), new Vector2(prop.sprite.rect.width, prop.sprite.rect.height) * .9f);
            UI.Txt(b.transform, Levels.SeasonTag[s], 20, new Color(1, 1, 1, .7f), TextAnchor.MiddleCenter, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, -16), new Vector2(-20, 30), FontStyle.Bold);
            UI.Txt(b.transform, Levels.SeasonNames[s], 30, Color.white, TextAnchor.MiddleCenter, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, -52), new Vector2(-20, 44), FontStyle.Bold);
            UI.Txt(b.transform, blurbs[s], 18, new Color(1, 1, 1, .75f), TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 80), new Vector2(-36, 50));
            var stt = UI.Txt(b.transform, "", 22, Color.white, TextAnchor.MiddleCenter, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 32), new Vector2(-20, 34), FontStyle.Bold); stt.gameObject.name = "stars";
            var lk = UI.Img(b.transform, "lock", Art.Panel(16), new Color(.05f, .05f, .06f, .78f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero, true); lk.gameObject.name = "lock";
            UI.Txt(lk.transform, "LOCKED", 32, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, new Vector2(0, 30), Vector2.zero, FontStyle.Bold);
            seasonCards.Add(b.gameObject);
        }
        UI.Btn(seasonsRoot.transform, "BACK", greyBtn, new Vector2(0, 1), new Vector2(110, -52), new Vector2(160, 56), ShowMenu, 24);

        // ---------------- EPISODES
        episodesRoot = UI.Full(C, "episodes").gameObject;
        UI.Img(episodesRoot.transform, "shade", Art.White, new Color(.055f, .055f, .06f, .72f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        epTitle = UI.Txt(episodesRoot.transform, "", 38, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -64), new Vector2(900, 56), FontStyle.Bold);
        episodesRow = UI.Rect(episodesRoot.transform, "row", new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -10), new Vector2(1200, 300));
        UI.Btn(episodesRoot.transform, "BACK", greyBtn, new Vector2(0, 1), new Vector2(110, -52), new Vector2(160, 56), ShowSeasons, 24);

        // ---------------- INTRO
        introRoot = UI.Full(C, "intro").gameObject;
        UI.Img(introRoot.transform, "shade", Art.White, new Color(0, 0, 0, .5f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        var ic = UI.Panel(introRoot.transform, "card", dark, new Vector2(.5f, .5f), new Vector2(0, 0), new Vector2(680, 360), 20);
        UI.Img(ic.transform, "line", Art.White, Art.Red, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, 0), new Vector2(680, 6));
        introSub = UI.Txt(ic.transform, "", 20, new Color(1, 1, 1, .6f), TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -44), new Vector2(640, 28), FontStyle.Bold);
        introTitle = UI.Txt(ic.transform, "", 46, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -92), new Vector2(640, 58), FontStyle.Bold);
        introHint = UI.Txt(ic.transform, "", 22, new Color(1, 1, 1, .8f), TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -164), new Vector2(600, 72));
        introStats = UI.Txt(ic.transform, "", 20, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 108), new Vector2(640, 28), FontStyle.Bold);
        UI.Btn(ic.transform, "ACTION!", whiteBtn, new Vector2(.5f, 0), new Vector2(80, 50), new Vector2(220, 60), BeginPlay, 28);
        UI.Btn(ic.transform, "BACK", greyBtn, new Vector2(.5f, 0), new Vector2(-150, 50), new Vector2(150, 56), () => ShowEpisodes(cur.season), 22);

        // ---------------- HUD (floating white text, no chip panels)
        hudRoot = UI.Full(C, "hud").gameObject; var hr = hudRoot.transform;
        // small pause, tucked top-left with margin
        UI.Btn(hr, "II", new Color(.2f, .2f, .22f, .45f), new Vector2(0, 1), new Vector2(48, -38), new Vector2(44, 44), Pause, 20);
        // Rage bar + "Rage" on one row (concept 1). Txt uses a centre pivot.
        var abg = UI.Img(hr, "ragebg", Art.Panel(6), new Color(1, 1, 1, .12f), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(86, -32), new Vector2(170, 16), true);
        angerFill = UI.Img(abg.transform, "fill", Art.White, Art.Red, Vector2.zero, Vector2.one, new Vector2(0, .5f), Vector2.zero, Vector2.zero);
        angerFill.type = Image.Type.Filled; angerFill.fillMethod = Image.FillMethod.Horizontal;
        UI.Txt(hr, "Rage", 22, Color.white, TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(310, -40), new Vector2(90, 28), FontStyle.Bold);
        timerT = UI.Txt(hr, "0:00", 22, new Color(1, 1, 1, .85f), TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(130, -72), new Vector2(90, 26), FontStyle.Bold);
        pranksT = UI.Txt(hr, "", 20, new Color(1, 1, 1, .85f), TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(360, -72), new Vector2(280, 26), FontStyle.Bold);
        nextT = UI.Txt(hr, "", 20, new Color(1, 1, 1, .7f), TextAnchor.MiddleLeft, new Vector2(0, 1), new Vector2(0, 1), new Vector2(220, -98), new Vector2(280, 24), FontStyle.Bold);
        episodeT = UI.Txt(hr, "Episode 1", 24, Color.white, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-150, -40), new Vector2(220, 32), FontStyle.Bold);
        ratingT = UI.Txt(hr, "Rating 0%", 24, Color.white, TextAnchor.MiddleRight, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-150, 36), new Vector2(220, 32), FontStyle.Bold);
        // leftover refs (hidden)
        ratingFill = angerFill; onAirDot = angerFill; nextIcon = angerFill; angerFace = angerFill.rectTransform;
        var sb = UI.Btn(hr, "SNEAK", new Color(.18f, .18f, .2f, .55f), new Vector2(0, 0), new Vector2(70, 36), new Vector2(130, 48), ToggleSneak, 20);
        sneakImg = sb.GetComponent<Image>(); sneakT = UI.Label(sb);
        var inv = UI.Panel(hr, "inv", new Color(.12f, .12f, .14f, .4f), new Vector2(.5f, 0), new Vector2(0, 36), new Vector2(6 * 52 + 16, 58), 14);
        for (int i = 0; i < 6; i++)
        {
            var sl = UI.Img(inv.transform, "slot", Art.Panel(10), new Color(1, 1, 1, .14f), new Vector2(0, .5f), new Vector2(0, .5f), new Vector2(.5f, .5f), new Vector2(34 + i * 52, 0), new Vector2(44, 44), true);
            invSlots.Add(sl);
            var ii = UI.Img(sl.transform, "icon", Art.White, Color.white, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(36, 36)); invIcons.Add(ii);
        }
        toastBg = UI.Panel(hr, "toast", new Color(0, 0, 0, 0), new Vector2(.5f, 0), new Vector2(0, 108), new Vector2(680, 30), 8); toastRT = toastBg.rectTransform;
        toastT = UI.Txt(toastBg.transform, "", 16, new Color(1, 1, 1, .88f), TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        edgeHint = UI.Txt(hr, "", 22, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(200, 32), FontStyle.Bold);
        edgeHint.gameObject.SetActive(false);

        // ---------------- PAUSE
        pauseRoot = UI.Full(C, "pause").gameObject;
        var ps = UI.Img(pauseRoot.transform, "shade", Art.White, new Color(0, 0, 0, .55f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); ps.raycastTarget = true;
        var pc = UI.Panel(pauseRoot.transform, "card", dark, new Vector2(.5f, .5f), Vector2.zero, new Vector2(420, 400), 20);
        UI.Txt(pc.transform, "PAUSED", 32, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -40), new Vector2(400, 44), FontStyle.Bold);
        UI.Btn(pc.transform, "RESUME", whiteBtn, new Vector2(.5f, 1), new Vector2(0, -110), new Vector2(280, 60), Resume, 26);
        UI.Btn(pc.transform, "RESTART", greyBtn, new Vector2(.5f, 1), new Vector2(0, -182), new Vector2(280, 60), () => StartLevel(curIdx), 26);
        UI.Btn(pc.transform, "EPISODES", greyBtn, new Vector2(.5f, 1), new Vector2(0, -254), new Vector2(280, 60), () => ShowEpisodes(cur.season), 26);
        Button ps1 = null, pm1 = null;
        ps1 = UI.Btn(pc.transform, Sfx.SoundOn ? "SOUND ON" : "SOUND OFF", greyBtn, new Vector2(.5f, 1), new Vector2(-76, -330), new Vector2(140, 52), () => { Sfx.SoundOn = !Sfx.SoundOn; PlayerPrefs.SetInt("pnd_snd", Sfx.SoundOn ? 1 : 0); UI.Label(ps1).text = Sfx.SoundOn ? "SOUND ON" : "SOUND OFF"; }, 18);
        pm1 = UI.Btn(pc.transform, Sfx.MusicOn ? "MUSIC ON" : "MUSIC OFF", greyBtn, new Vector2(.5f, 1), new Vector2(76, -330), new Vector2(140, 52), () => { Sfx.MusicOn = !Sfx.MusicOn; PlayerPrefs.SetInt("pnd_mus", Sfx.MusicOn ? 1 : 0); Sfx.ApplyMusic(); UI.Label(pm1).text = Sfx.MusicOn ? "MUSIC ON" : "MUSIC OFF"; }, 18);

        // ---------------- RESULT
        resultRoot = UI.Full(C, "result").gameObject;
        var rs = UI.Img(resultRoot.transform, "shade", Art.White, new Color(0, 0, 0, .55f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); rs.raycastTarget = true;
        resCard = UI.Panel(resultRoot.transform, "card", dark, new Vector2(.5f, .5f), new Vector2(0, 0), new Vector2(680, 440), 20);
        var rt = resCard.transform;
        resTitle = UI.Txt(rt, "", 48, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -44), new Vector2(640, 58), FontStyle.Bold);
        resSub = UI.Txt(rt, "", 20, new Color(1, 1, 1, .65f), TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -88), new Vector2(640, 26), FontStyle.Bold);
        for (int i = 0; i < 3; i++) { resStars[i] = UI.Img(rt, "star", Art.Star, new Color(1, 1, 1, .2f), new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(.5f, .5f), new Vector2((i - 1) * 88, -148), new Vector2(i == 1 ? 80 : 68, i == 1 ? 80 : 68)); }
        resRating = UI.Txt(rt, "", 30, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -210), new Vector2(640, 38), FontStyle.Bold);
        resStats = UI.Txt(rt, "", 20, new Color(1, 1, 1, .8f), TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -246), new Vector2(640, 26));
        resLine = UI.Txt(rt, "", 20, new Color(1, 1, 1, .7f), TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -288), new Vector2(600, 48), FontStyle.Bold);
        resBest = UI.Txt(rt, "", 18, new Color(1, 1, 1, .5f), TextAnchor.MiddleCenter, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -328), new Vector2(640, 24));
        resBadge = UI.Panel(rt, "badge", Art.Red, new Vector2(1, 1), new Vector2(-90, -130), new Vector2(160, 44), 16);
        UI.Txt(resBadge.transform, "NEW RECORD!", 20, Color.white, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);
        UI.Btn(rt, "RETRY", greyBtn, new Vector2(.5f, 0), new Vector2(-210, 52), new Vector2(180, 60), () => StartLevel(curIdx), 24);
        UI.Btn(rt, "EPISODES", greyBtn, new Vector2(.5f, 0), new Vector2(0, 52), new Vector2(190, 60), () => ShowEpisodes(cur.season), 24);
        resNext = UI.Btn(rt, "NEXT", whiteBtn, new Vector2(.5f, 0), new Vector2(210, 52), new Vector2(180, 60), () => StartLevel(curIdx + 1), 24);

        var vig = UI.Img(C, "vignette", Art.Vignette, Color.white, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); vig.raycastTarget = false; vig.transform.SetSiblingIndex(0);
        flash = UI.Img(C, "flash", Art.White, new Color(1, 1, 1, 0), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        fade = UI.Img(C, "fade", Art.White, Color.black, Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero);
        rotateRoot = UI.Full(C, "rotate").gameObject;
        var rr = UI.Img(rotateRoot.transform, "bg", Art.White, new Color(.055f, .055f, .06f, 1f), Vector2.zero, Vector2.one, new Vector2(.5f, .5f), Vector2.zero, Vector2.zero); rr.raycastTarget = true;
        UI.Txt(rotateRoot.transform, "Rotate your phone\nto landscape", 40, Color.white, TextAnchor.MiddleCenter, new Vector2(.5f, .5f), new Vector2(.5f, .5f), Vector2.zero, new Vector2(600, 400), FontStyle.Bold);
        rotateRoot.SetActive(false);
    }
}
