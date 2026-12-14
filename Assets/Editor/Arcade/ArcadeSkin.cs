using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using static ArcadeAssets;

/// <summary>
/// Tools > Ping Pong > Apply Arcade Skin. Restyles every screen (menu, HUD, pause,
/// settings, match end) as Retro Arcade Pop: discs and pills in flat colour, Bagel Fat One
/// and a single dotted ball trajectory per screen. Only visuals change: it works by
/// object name, never touches game logic, and can be run again at any time.
/// Design coordinates are the 640x360 mockup scaled x3 to the 1920x1080 canvas.
/// </summary>
public static class ArcadeSkin
{
    const string MenuScene = "Assets/Scenes/Menu.unity";
    const string GameScene = "Assets/Scenes/Game.unity";
    const float PrimaryH = 168f;
    const float SecondaryH = 126f;

    static Kit K;
    static readonly List<System.Action> Later = new List<System.Action>();

    [MenuItem("Tools/Ping Pong/Apply Arcade Skin")]
    public static void ApplyMenuItem() => ApplyBatch();

    public static void ApplyBatch()
    {
        K = Build();
        ArcadeAvatars.Run();

        foreach (var path in new[] { "Assets/Prefabs/UI/Button.prefab", "Assets/Prefabs/UI/Player.prefab", "Assets/Prefabs/UI/OptionsScreen.prefab" })
        {
            var root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (path.EndsWith("Button.prefab")) StylePill(root.transform, false, 0, 0);
                else if (path.EndsWith("Player.prefab")) StyleHudCard(root.transform, Coral, "YOU");
                else StyleOptions(root.transform);
                CleanLegacy(root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        SkinMenu();
        SkinGame();
        ApplyFx();
        TintGameMaterials();
        AssetDatabase.SaveAssets();
        MenuBackdrop();                      // needs the finished table materials, so it goes last
        Debug.Log("Arcade skin applied.");
    }

    // ================================================================ scenes

    static void SkinMenu()
    {
        var scene = EditorSceneManager.OpenScene(MenuScene, OpenSceneMode.Single);
        var canvas = FindRoot(scene, "Canvas");

        var cam = Camera.main;
        if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Night; }
        foreach (var sceneLight in Object.FindObjectsOfType<Light>(true)) sceneLight.color = Lilac;     // the cream light tinted everything warm
        var bg = FindInScene(scene, "menu");
        if (bg != null) bg.gameObject.SetActive(false);

        var screen = canvas.Find("MenuScreen");
        Stretch((RectTransform)screen, 0, 0, 0, 0);        // it was a small off-centre box; buttons anchor to the screen now

        DeleteChild(canvas, "MenuArt");

        // ---- logo: two stacked words, the second one returned to the left of the first
        var title = screen.Find("Title");
        var titleImg = title.GetComponent<Image>();
        if (titleImg != null) titleImg.enabled = false;
        title.localRotation = Quaternion.identity;
        DeleteChild(title, "Text"); DeleteChild(title, "Ping"); DeleteChild(title, "Pong"); DeleteChild(title, "Tagline");

        // ---- title in one line at the top, a small bounce arc over it, the game's own table underneath
        var art = Fresh(canvas, "ArcadeArt");
        art.SetSiblingIndex(0);
        var ping = LogoWord(art, "Ping", "PING", Sun);
        var pong = LogoWord(art, "Pong", "PONG", Coral);
        ping.alignment = TextAlignmentOptions.MidlineRight;
        Place(ping.rectTransform, TitleAnchor, TitleAnchor, new Vector2(1f, 0.5f), new Vector2(-85f, 0f), new Vector2(900, 270));
        Place(pong.rectTransform, TitleAnchor, TitleAnchor, new Vector2(0f, 0.5f), new Vector2(-21f, 0f), new Vector2(900, 270));

        // ---- Play: a wide pill on the table; Settings: a smaller one under it
        var play = screen.Find("Play Button");
        play.localRotation = Quaternion.identity; play.localScale = Vector3.one;
        var playButton = play.GetComponentInChildren<Button>(true);
        DeleteChild(playButton.transform, "Paddle");                      // the previous layout's paddle
        foreach (Transform child in playButton.transform) child.gameObject.SetActive(true);
        var oldPress = playButton.GetComponent<UIPressFeedback>();
        if (oldPress != null)
        {
            var fresh = new GameObject("tmp", typeof(RectTransform));
            EditorUtility.CopySerialized(fresh.AddComponent<UIPressFeedback>(), oldPress);
            Object.DestroyImmediate(fresh);
        }
        Place(play, PlayAnchor, PlayAnchor, C, Vector2.zero, new Vector2(620, 180));
        StylePill(play, true, 620, 180, "PLAY");
        playButton.transition = Selectable.Transition.ColorTint;
        playButton.GetComponent<Image>().color = Sun;
        var playText = playButton.GetComponentInChildren<TMP_Text>(true);
        if (playText != null) { playText.fontSize = 112; playText.gameObject.SetActive(true); }

        // ---- the ball and its effects live above the paddle (they fly in front of it)
        DeleteChild(canvas, "ArcadeFx");
        var fx = NewRect("ArcadeFx", canvas);
        Stretch(fx, 0, 0, 0, 0);
        fx.SetSiblingIndex(screen.GetSiblingIndex() + 1);
        var trail = new Image[36];
        for (var i = 0; i < trail.Length; i++)
        {
            var d = NewImage("Trail" + i, fx);
            d.sprite = K.Disc; d.type = Image.Type.Simple; d.color = Cyan; d.enabled = false; d.raycastTarget = false;
            Place(d.rectTransform, C, C, C, Vector2.zero, new Vector2(18, 18));
            trail[i] = d;
        }
        var ball = NewImage("Ball", fx);
        ball.sprite = K.Disc; ball.type = Image.Type.Simple; ball.preserveAspect = true; ball.color = Sun;
        Place(ball.rectTransform, C, C, C, Vector2.zero, new Vector2(66, 66));
        ball.gameObject.SetActive(false);

        var intro = fx.gameObject.GetComponent<ArcadeMenuIntro>();
        if (intro == null) intro = fx.gameObject.AddComponent<ArcadeMenuIntro>();
        var introRef = intro;
        Later.Add(() =>
        {
            var iso = new SerializedObject(introRef);
            SetRects(iso.FindProperty("_logoWords"), new[] { ping.rectTransform, pong.rectTransform });   // PING first
            iso.FindProperty("_ball").objectReferenceValue = ball.rectTransform;
            var tr = iso.FindProperty("_trail");
            tr.arraySize = trail.Length;
            for (var i = 0; i < trail.Length; i++) tr.GetArrayElementAtIndex(i).objectReferenceValue = trail[i];
            iso.ApplyModifiedPropertiesWithoutUndo();
        });

        var settings = screen.Find("Settings Button");
        settings.localRotation = Quaternion.identity; settings.localScale = Vector3.one;
        Place(settings, SettingsAnchor, SettingsAnchor, C, Vector2.zero, new Vector2(360, 80));
        StylePill(settings, false, 360, 80, "SETTINGS");
        var settingsText = settings.GetComponentInChildren<TMP_Text>(true);
        if (settingsText != null) settingsText.fontSize = 36;

        StyleOptions(canvas.Find("OptionsScreen"));
        CleanLegacy(canvas);
        FlushPlacements();
        Save(scene);
    }

    static readonly Vector2 TitleAnchor = new Vector2(0.5f, 0.722f), PlayAnchor = new Vector2(0.5f, 0.285f), SettingsAnchor = new Vector2(0.5f, 0.13f);
    const string BackdropPath = "Assets/Art/UI/Arcade/MenuTable.png";

    // The menu stands on the very table you play on: a picture of the Game scene's table, taken with the
    // game's own camera, on a transparent background.
    static void MenuBackdrop()
    {
        if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null) RenderTableBackdrop();
        if (!System.IO.File.Exists(BackdropPath)) { Debug.LogWarning("Arcade skin: no table picture for the menu (needs graphics)."); return; }

        var scene = EditorSceneManager.OpenScene(MenuScene, OpenSceneMode.Single);
        var art = FindRoot(scene, "Canvas").transform.Find("ArcadeArt");
        var img = NewImage("TableBackdrop", art);
        img.transform.SetAsFirstSibling();
        img.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(BackdropPath);
        img.type = Image.Type.Simple; img.color = Color.white; img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = new Vector2(0.5f, 0f); rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = C;
        rt.anchoredPosition = Vector2.zero; rt.sizeDelta = new Vector2(1920f, 0f);
        var fit = img.GetComponent<AspectRatioFitter>();                 // scales with screen height, like the game camera
        if (fit == null) fit = img.gameObject.AddComponent<AspectRatioFitter>();
        fit.aspectMode = AspectRatioFitter.AspectMode.HeightControlsWidth;
        fit.aspectRatio = 16f / 9f;
        Save(scene);
    }

    static void RenderTableBackdrop()
    {
        var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
        var cam = Camera.main;
        if (cam == null) return;
        foreach (var r in Object.FindObjectsOfType<Renderer>(true))
        {
            var isTable = false;
            for (var t = r.transform; t != null; t = t.parent) if (t.name == "Table") isTable = true;
            if (!isTable) r.enabled = false;                             // never saved: the scene is discarded
        }

        const int w = 1920, h = 1080;
        var rtex = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
        Color[] Shot(Color background)
        {
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = background;
            cam.targetTexture = rtex; cam.Render();
            RenderTexture.active = rtex;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0); t.Apply();
            var px = t.GetPixels();
            Object.DestroyImmediate(t);
            RenderTexture.active = null; cam.targetTexture = null;
            return px;
        }
        // Drawn over black and over white: what differs is see-through, whatever the shaders do with alpha.
        var onBlack = Shot(Color.black);
        var onWhite = Shot(Color.white);
        rtex.Release();
        for (var i = 0; i < onBlack.Length; i++)
        {
            var b = onBlack[i]; var wc = onWhite[i];
            var a = Mathf.Clamp01(1f - ((wc.r - b.r) + (wc.g - b.g) + (wc.b - b.b)) / 3f);
            var c = a > 0.001f ? new Color(onBlack[i].r, onBlack[i].g, onBlack[i].b) : Color.clear;
            if (a > 0.001f && a < 0.999f) { c.r /= a; c.g /= a; c.b /= a; }
            c.a = a;
            onBlack[i] = c;
        }
        var outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        outTex.SetPixels(onBlack); outTex.Apply();
        System.IO.File.WriteAllBytes(BackdropPath, outTex.EncodeToPNG());
        Object.DestroyImmediate(outTex);

        AssetDatabase.ImportAsset(BackdropPath, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(BackdropPath);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.maxTextureSize = 2048;
        imp.SaveAndReimport();
    }

    static void SkinGame()
    {
        var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
        var ui = FindRoot(scene, "UI");

        // 3D: the painted room stays off (renderers, not objects: the walls are colliders).
        var cam = Camera.main;
        if (cam != null) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Night; }
        foreach (var sceneLight in Object.FindObjectsOfType<Light>(true)) sceneLight.color = Lilac;     // the cream light tinted everything warm
        var painted = FindInScene(scene, "Background");
        if (painted != null && painted.GetComponent<MeshRenderer>() != null) painted.gameObject.SetActive(false);
        var env = FindInScene(scene, "Environment");
        if (env != null)
            foreach (var r in env.GetComponentsInChildren<Renderer>(true)) r.enabled = false;

        var panel = ui.Find("GamePanel");
        var oldBg = panel.Find("bg");
        if (oldBg != null && oldBg.GetComponent<Image>() != null) oldBg.GetComponent<Image>().sprite = null;

        // ---- HUD: avatar + name + score per side, nothing boxed
        var scores = panel.Find("Match Panel/ScoresMainPanel");
        StyleHudCard(scores.Find("Player"), Coral, "YOU");
        StyleHudCard(scores.Find("Opponent"), Cyan, "CPU");
        var matchCtl = Object.FindObjectOfType<MatchController>(true);
        AddPips(scores.Find("Player"), matchCtl, true, Coral, 100f);
        AddPips(scores.Find("Opponent"), matchCtl, false, Cyan, -100f);

        var rule = panel.Find("FirstTo5");
        PillImage(rule.GetComponent<Image>(), Violet, 84f);
        ((RectTransform)rule).sizeDelta = new Vector2(336, 84);
        rule.localRotation = Quaternion.identity;
        var ruleText = rule.Find("FirstTo5Text").GetComponent<TMP_Text>();
        Stretch(ruleText.rectTransform, 0, 0, 0, 0);
        T(ruleText, Lilac, 39, null, K.Label, 6f);
        ruleText.alignment = TextAlignmentOptions.Center;
        ruleText.enableWordWrapping = false;

        var info = panel.Find("Server Info");
        info.GetComponent<Image>().enabled = false;
        var infoGroup = info.GetComponent<CanvasGroup>();           // an earlier version hid it in the editor
        if (infoGroup != null && infoGroup.alpha == 0f) infoGroup.alpha = 1f;
        var server = info.Find("Server");
        PillImage(server.GetComponent<Image>(), Coral, 150f);    // UIManager tints it per server
        Stretch(server.GetComponent<RectTransform>(), 0, 0, 0, 0);
        var serverText = server.Find("Server Text").GetComponent<TMP_Text>();
        T(serverText, Night, 72, null, K.Display, 2f);
        serverText.enableAutoSizing = true;
        serverText.fontSizeMin = 36;
        serverText.fontSizeMax = 72;
        serverText.alignment = TextAlignmentOptions.MidlineLeft;
        serverText.enableWordWrapping = false;
        serverText.rectTransform.anchorMin = Vector2.zero;
        serverText.rectTransform.anchorMax = Vector2.one;
        serverText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        serverText.rectTransform.offsetMin = new Vector2(170, 8);
        serverText.rectTransform.offsetMax = new Vector2(-24, -8);
        var serveBall = server.Find("Ball").GetComponent<Image>();
        serveBall.sprite = K.Disc; serveBall.type = Image.Type.Simple; serveBall.color = Sun; serveBall.preserveAspect = true;
        Place(serveBall.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(86, 0), new Vector2(72, 72));

        var scored = panel.Find("Scored");
        if (scored != null) T(scored.GetComponent<TMP_Text>(), Lilac, 70, null, K.Display, 0f);

        // ---- the big "POINT!" after a rally; it sits under the pause and results screens in the UI order
        var bannerRt = NewRect("PointBanner", ui);
        Stretch(bannerRt, 0, 0, 0, 0);
        bannerRt.SetSiblingIndex(ui.Find("Countdown").GetSiblingIndex());
        var pointLabel = NewText("Label", bannerRt);
        T(pointLabel, Coral, 300, "POINT!", K.Display, 0f);
        pointLabel.fontSharedMaterial = K.Display.material;
        pointLabel.alignment = TextAlignmentOptions.Center;
        pointLabel.enableWordWrapping = false;
        pointLabel.overflowMode = TextOverflowModes.Overflow;
        pointLabel.raycastTarget = false;
        Place(pointLabel.rectTransform, C, C, C, new Vector2(0f, 100f), new Vector2(1400, 400));
        pointLabel.enabled = false;                                // shown only for a moment after a point
        var banner = bannerRt.GetComponent<PointBanner>();
        if (banner == null) banner = bannerRt.gameObject.AddComponent<PointBanner>();
        var bannerSo = new SerializedObject(banner);
        bannerSo.FindProperty("_matchController").objectReferenceValue = matchCtl;
        bannerSo.FindProperty("_label").objectReferenceValue = pointLabel;
        bannerSo.FindProperty("_playerColor").colorValue = Coral;
        bannerSo.FindProperty("_opponentColor").colorValue = Cyan;
        bannerSo.ApplyModifiedPropertiesWithoutUndo();

        // ---- countdown: a big number that bounces in like a ping-pong ball
        var countdown = ui.Find("Countdown");
        var cdImage = countdown.GetComponent<Image>();
        cdImage.sprite = null;
        cdImage.enabled = false;
        DeleteChild(countdown, "Serve");            // an earlier version put its own serve line here
        DeleteChild(countdown, "ServeAccent");
        var cdLabel = NewText("Label", countdown);
        T(cdLabel, Sun, 500, "3", K.Display, 0f);                  // plain Bagel: no outline
        cdLabel.fontSharedMaterial = K.Display.material;
        cdLabel.alignment = TextAlignmentOptions.Center;
        cdLabel.enableWordWrapping = false;
        cdLabel.overflowMode = TextOverflowModes.Overflow;
        cdLabel.raycastTarget = false;
        Place(cdLabel.rectTransform, C, C, C, new Vector2(0f, 100f), new Vector2(1000, 620));   // raised, clear of the paddle
        var cdSo = new SerializedObject(countdown.GetComponent<StartCountdown>());
        cdSo.FindProperty("_label").objectReferenceValue = cdLabel;
        cdSo.FindProperty("_popIn").floatValue = 0.56f;           // the bounce; in + hold + out still add up to the original 1.16 s a step
        cdSo.FindProperty("_hold").floatValue = 0.4f;
        cdSo.FindProperty("_popOut").floatValue = 0.2f;
        cdSo.ApplyModifiedPropertiesWithoutUndo();

        GiveBluePaddleItsOwnMaterial();

        // The serve pill is tinted per server by the game: coral for the player, cyan for the CPU.
        var uiMgr = Object.FindObjectOfType<UIManager>(true);
        if (uiMgr != null)
        {
            var uo = new SerializedObject(uiMgr);
            uo.FindProperty("_redColor").colorValue = Coral;
            uo.FindProperty("_blueColor").colorValue = Cyan;
            uo.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- pause
        var pause = ui.Find("Pause");
        var pauseBg = pause.GetComponent<Image>();
        pauseBg.sprite = K.Solid; pauseBg.type = Image.Type.Simple; pauseBg.color = new Color(Night.r, Night.g, Night.b, 0.97f);
        pauseBg.preserveAspect = false;

        var pauseTitle = pause.Find("Pause");
        var pauseTitleImg = pauseTitle.GetComponent<Image>();
        if (pauseTitleImg != null) pauseTitleImg.enabled = false;
        pauseTitle.localRotation = Quaternion.identity;
        DeleteChild(pauseTitle, "Text");
        var pauseArt = Fresh(pause, "ArcadeArt");
        pauseArt.SetSiblingIndex(0);
        var pauseText = NewText("Title", pauseArt);
        T(pauseText, Sun, 180, "PAUSED", K.Display, 0f);
        pauseText.alignment = TextAlignmentOptions.MidlineLeft;
        pauseText.enableWordWrapping = false;
        Place(pauseText.rectTransform, C, C, new Vector2(0f, 0.5f), ToLocal(120, 216), new Vector2(1100, 240));
        // Score card on the right: CURRENT SCORE, the two discs and the ball frozen at the top of its arc.
        var score = Fresh(pauseArt, "Score");
        var heading = NewRect("Heading", score);
        Place(heading, C, C, C, ToLocal(1412, 220), new Vector2(1000, 80));
        var headText = NewText("Text", heading);
        T(headText, Lilac, 44, "CURRENT SCORE", K.Label, 10f);
        headText.alignment = TextAlignmentOptions.Center; headText.enableWordWrapping = false; headText.raycastTarget = false;
        Place(headText.rectTransform, C, C, C, Vector2.zero, new Vector2(700, 80));
        foreach (var lx in new[] { -324f, 333f })
        {
            var line = NewImage(lx < 0 ? "LineL" : "LineR", heading);
            line.sprite = K.Pill; line.type = Image.Type.Sliced; line.color = H("8E80C9");
            line.pixelsPerUnitMultiplier = 128f / 8f;
            Place(line.rectTransform, C, C, C, new Vector2(lx, 0f), new Vector2(110, 8));
        }
        TMP_Text[] numbers = new TMP_Text[2]; RectTransform[] discs = new RectTransform[2];
        for (var k = 0; k < 2; k++)
        {
            var group = NewRect(k == 0 ? "You" : "Cpu", score);
            Place(group, C, C, C, k == 0 ? ToLocal(1203, 552) : ToLocal(1602, 556), new Vector2(292, 292));
            var disc = NewImage("Disc", group);
            disc.sprite = K.Disc; disc.color = k == 0 ? Coral : Cyan;
            Stretch(disc.rectTransform, 0, 0, 0, 0);
            var num = NewText("Number", group);
            T(num, Night, 200, "0", K.Display, 0f);
            num.alignment = TextAlignmentOptions.Center; num.enableWordWrapping = false; num.raycastTarget = false;
            num.overflowMode = TextOverflowModes.Overflow;
            Stretch(num.rectTransform, 0, 0, 0, 0);
            var lab = NewText("Label", group);
            T(lab, Lilac, 46, k == 0 ? "YOU" : "CPU", K.Label, 7f);
            lab.alignment = TextAlignmentOptions.Center; lab.enableWordWrapping = false; lab.raycastTarget = false;
            Place(lab.rectTransform, C, C, C, new Vector2(0f, -193f), new Vector2(320, 70));
            numbers[k] = num; discs[k] = group;
        }
        var trail = NewRect("Trail", score); Stretch(trail, 0, 0, 0, 0);
        var dotRects = new RectTransform[26];
        for (var d = 0; d < dotRects.Length; d++)
        {
            var dot = NewImage("Dot" + d, trail);
            dot.sprite = K.Disc; dot.color = Cyan;
            Place(dot.rectTransform, C, C, C, Vector2.zero, new Vector2(12, 12));
            dotRects[d] = dot.rectTransform;
        }
        var ball = NewImage("Ball", score);
        ball.sprite = K.Disc; ball.color = Sun;
        Place(ball.rectTransform, C, C, C, Vector2.zero, new Vector2(55, 55));

        var ps = pause.GetComponent<ArcadePauseScore>();
        if (ps == null) ps = pause.gameObject.AddComponent<ArcadePauseScore>();
        var pso = new SerializedObject(ps);
        pso.FindProperty("_heading").objectReferenceValue = heading;
        pso.FindProperty("_you").objectReferenceValue = discs[0];
        pso.FindProperty("_cpu").objectReferenceValue = discs[1];
        pso.FindProperty("_youNumber").objectReferenceValue = numbers[0];
        pso.FindProperty("_cpuNumber").objectReferenceValue = numbers[1];
        pso.FindProperty("_ball").objectReferenceValue = ball.rectTransform;
        SetRects(pso.FindProperty("_dots"), dotRects);
        pso.FindProperty("_arcHeight").floatValue = 100f;
        pso.ApplyModifiedPropertiesWithoutUndo();

        var buttons = pause.Find("Buttons");
        StyleColumn(ui, buttons, 120, 372, 720, 24, new[]
        {
            Col("ResumeButton", true, "RESUME"),
            Col("RestartButton", false, "RESTART"),
            Col("SettingsButton", false, "SETTINGS"),
            Col("MenuButton", false, "QUIT TO MENU"),
        });

        // Entrance: the title drops in, then the buttons slide in one after another.
        var stagger = pause.gameObject.GetComponent<ArcadeStagger>();
        if (stagger == null) stagger = pause.gameObject.AddComponent<ArcadeStagger>();
        var staggerRef = stagger;
        Later.Add(() =>
        {
            var names = new[] { "ResumeButton", "RestartButton", "SettingsButton", "MenuButton" };
            var so2 = new SerializedObject(staggerRef);
            var items = so2.FindProperty("_items");
            items.arraySize = names.Length + 1;
            SetItem(items.GetArrayElementAtIndex(0), pauseText.rectTransform, new Vector2(0f, 220f));
            for (var i = 0; i < names.Length; i++)
                SetItem(items.GetArrayElementAtIndex(i + 1), (RectTransform)buttons.Find(names[i]), new Vector2(-520f, 0f));
            so2.ApplyModifiedPropertiesWithoutUndo();
        });

        StyleOptions(ui.Find("OptionsScreen"));
        StyleMatchEnd(ui.Find("MatchEndScreen"), ui);
        CleanLegacy(ui);
        FlushPlacements();
        Save(scene);
    }

    // ============================================================== match end

    static void StyleMatchEnd(Transform end, Transform ui)
    {
        var bg = end.GetComponent<Image>();
        bg.sprite = K.Solid; bg.type = Image.Type.Simple; bg.preserveAspect = false;
        bg.color = Night;

        var card = end.Find("Card");
        var title = card.Find("Title");
        var titleImg = title.GetComponent<Image>();
        if (titleImg != null) titleImg.enabled = false;
        title.localRotation = Quaternion.identity;
        DeleteChild(title, "Label");
        var art = Fresh(end, "ArcadeArt");
        art.SetSiblingIndex(0);
        var titleText = NewText("Label", art);
        T(titleText, Lilac, 216, "<color=#FFC93C>YOU</color>\n<color=#FF5A4F>WIN!</color>", K.Display, 0f);
        titleText.lineSpacing = -22f;
        titleText.alignment = TextAlignmentOptions.TopLeft;
        titleText.enableWordWrapping = false;
        titleText.overflowMode = TextOverflowModes.Overflow;
        Place(titleText.rectTransform, C, C, new Vector2(0f, 1f), ToLocal(1176, 108), new Vector2(700, 560));

        // fixed labels and the rally between both scores (neutral: it fits a win and a loss)
        var heading = NewText("Heading", art);
        T(heading, Lilac, 39, "FINAL SCORE", K.Label, 9f);
        heading.alignment = TextAlignmentOptions.MidlineLeft;
        Place(heading.rectTransform, C, C, new Vector2(0f, 0.5f), ToLocal(120, 144), new Vector2(600, 60));
        // trail dots (a pool, faded by ArcadeResultScreen) + the ball that bounces in from off-screen
        var rallyHolder = NewRect("Rally", art);
        Stretch(rallyHolder, 0, 0, 0, 0);
        var rallyDots = new Image[44];
        for (var i = 0; i < rallyDots.Length; i++)
        {
            var dot = NewImage("Dot" + i, rallyHolder);
            dot.sprite = K.Disc; dot.type = Image.Type.Simple; dot.preserveAspect = true; dot.color = Cyan; dot.enabled = false;
            Place(dot.rectTransform, C, C, C, Vector2.zero, new Vector2(12, 12));
            rallyDots[i] = dot;
        }
        var ball = NewImage("Ball", art);
        ball.sprite = K.Disc; ball.type = Image.Type.Simple; ball.preserveAspect = true; ball.color = Sun;
        Place(ball.rectTransform, C, C, C, Vector2.zero, new Vector2(72, 72));
        ball.gameObject.SetActive(false);

        var scores = card.Find("Scores");
        foreach (var lg in scores.GetComponents<LayoutGroup>()) lg.enabled = false;
        foreach (var f in scores.GetComponents<ContentSizeFitter>()) f.enabled = false;
        var vs = scores.Find("Vs");
        if (vs != null && vs.GetComponent<TMP_Text>() != null) vs.GetComponent<TMP_Text>().enabled = false;
        // Authored for a loss (scores left, text right); ArcadeResultScreen swaps the sides on a win.
        StyleEndDisc(ui, scores.Find("PlayerScore"), Coral, 300, 930, "YOU");
        StyleEndDisc(ui, scores.Find("OpponentScore"), Cyan, 760, 930, "CPU");

        var buttons = card.Find("Buttons");
        StyleColumn(ui, buttons, 1176, 672, 660, 24, new[]
        {
            Col("RematchButton", true, "REMATCH"),
            Col("MenuButton", false, "MENU"),
        });

        var results = art.gameObject.GetComponent<ArcadeResultScreen>();
        if (results == null) results = art.gameObject.AddComponent<ArcadeResultScreen>();
        // Registered to run after the placements, which are applied at the end of the pass.
        var resultsRef = results;
        Later.Add(() =>
        {
            var rso = new SerializedObject(resultsRef);
            rso.FindProperty("_playerDisc").objectReferenceValue = scores.Find("PlayerScore");
            rso.FindProperty("_opponentDisc").objectReferenceValue = scores.Find("OpponentScore");
            rso.FindProperty("_playerValue").objectReferenceValue = scores.Find("PlayerScore/Value").GetComponent<TMP_Text>();
            rso.FindProperty("_opponentValue").objectReferenceValue = scores.Find("OpponentScore/Value").GetComponent<TMP_Text>();
            SetRects(rso.FindProperty("_textGroup"), new[] { (RectTransform)titleText.rectTransform, (RectTransform)buttons });
            SetRects(rso.FindProperty("_scoreGroup"), new[] { (RectTransform)heading.rectTransform, (RectTransform)scores.Find("PlayerScore"), (RectTransform)scores.Find("OpponentScore") });
            rso.FindProperty("_ball").objectReferenceValue = ball.rectTransform;
            rso.FindProperty("_dotsRoot").objectReferenceValue = rallyHolder;
            var rdots = rso.FindProperty("_dots");
            rdots.arraySize = rallyDots.Length;
            for (var i = 0; i < rallyDots.Length; i++) rdots.GetArrayElementAtIndex(i).objectReferenceValue = rallyDots[i];
            rso.ApplyModifiedPropertiesWithoutUndo();
            var uso = new SerializedObject(ui.GetComponent<UIManager>());
            uso.FindProperty("_resultScreen").objectReferenceValue = resultsRef;
            uso.ApplyModifiedPropertiesWithoutUndo();
        });

        var so = new SerializedObject(ui.GetComponent<UIManager>());
        so.FindProperty("_matchEndTitleLabel").objectReferenceValue = titleText;
        so.FindProperty("_matchEndWinnerScale").floatValue = 1.35f;   // winner swells, loser shrinks, as in the mockup
        so.FindProperty("_matchEndLoserScale").floatValue = 0.68f;
        so.FindProperty("_winTitleColor").colorValue = Color.white;
        so.FindProperty("_loseTitleColor").colorValue = Color.white;
        so.FindProperty("_winTitleText").stringValue = "<color=#FFC93C>YOU</color>\n<color=#FF5A4F>WIN!</color>";
        so.FindProperty("_loseTitleText").stringValue = "<color=#FFC93C>YOU</color>\n<color=#8FBFFF>LOSE</color>";
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetItem(SerializedProperty item, RectTransform rect, Vector2 from)
    {
        item.FindPropertyRelative("rect").objectReferenceValue = rect;
        item.FindPropertyRelative("from").vector2Value = from;
    }

    static void SetRects(SerializedProperty list, RectTransform[] rects)
    {
        list.arraySize = rects.Length;
        for (var i = 0; i < rects.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = rects[i];
    }

    static void StyleEndDisc(Transform canvas, Transform card, Color fill, float cx, float cy, string who)
    {
        var img = card.GetComponent<Image>();
        img.sprite = K.Disc; img.type = Image.Type.Simple; img.color = fill; img.enabled = true; img.preserveAspect = true;
        Place(card, C, C, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(372, 372));
        PlaceAtCanvas(canvas, (RectTransform)card, cx, cy);
        var value = card.Find("Value").GetComponent<TMP_Text>();
        Stretch(value.rectTransform, 0, 0, 0, 0);
        T(value, Night, 216, null, K.Display, 0f);
        value.alignment = TextAlignmentOptions.Center;
        value.enableWordWrapping = false;
        var crown = card.Find("Crown");
        if (crown != null)
        {
            crown.gameObject.SetActive(false);
            // UIManager still turns it on for the winner; the ball on the disc is the arcade mark instead.
            foreach (var g in crown.GetComponentsInChildren<Graphic>(true)) g.enabled = false;
        }

        var label = NewText("Who", card);
        T(label, Lilac, 39, who, K.Label, 6f);
        label.alignment = TextAlignmentOptions.Center;
        Place(label.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0, -16), new Vector2(300, 60));
    }

    // ============================================================== HUD cards

    static void StyleHudCard(Transform card, Color team, string nameText)
    {
        var bg = card.GetComponent<Image>();
        if (bg != null) bg.enabled = false;

        var nameT = card.Find("Name").GetComponent<TMP_Text>();
        T(nameT, Lilac, 39, nameText, K.Label, 6f);
        nameT.enableAutoSizing = false;
        nameT.enableWordWrapping = false;
        nameT.rectTransform.sizeDelta = new Vector2(180, 50);
        nameT.rectTransform.anchoredPosition = new Vector2(nameT.rectTransform.anchoredPosition.x, 26f);

        var score = card.Find("Score").GetComponent<TMP_Text>();
        T(score, team, 110, null, K.Display, 0f);
        score.enableWordWrapping = false;
        score.alignment = TextAlignmentOptions.Center;
        score.rectTransform.sizeDelta = new Vector2(150, 130);
        // The pips show the score now: the number stays (UIManager animates it, sparkles burst from it) but is invisible.
        var sr = score.rectTransform;
        sr.anchorMin = sr.anchorMax = new Vector2(0.5f, 0.5f); sr.pivot = new Vector2(0.5f, 0.5f);
        sr.anchoredPosition = new Vector2(team == Coral ? 100f : -100f, -28f);
        var sg = score.GetComponent<CanvasGroup>(); if (sg == null) sg = score.gameObject.AddComponent<CanvasGroup>();
        sg.alpha = 0f; sg.interactable = false; sg.blocksRaycasts = false;

        var avatar = card.Find("Avatar");
        avatar.GetComponent<RectTransform>().sizeDelta = new Vector2(150, 150);
        var ring = avatar.Find("Border").GetComponent<Image>();
        ring.sprite = K.Disc; ring.type = Image.Type.Simple; ring.color = team; ring.enabled = true;
        Stretch(avatar.Find("Background").GetComponent<RectTransform>(), 9, 9, 9, 9);
        var face = avatar.Find("Face");
        if (face != null) Stretch(face.GetComponent<RectTransform>(), 14, 14, 14, 14);
    }

    // ================================================================== buttons

    struct ColumnItem { public string name; public bool primary; public string label; }
    static ColumnItem Col(string name, bool primary, string label) =>
        new ColumnItem { name = name, primary = primary, label = label };

    // A left-aligned stack of buttons. Layout groups on the container are turned off: every
    // button is placed in canvas space so the column looks the same on any resolution.
    static void StyleColumn(Transform canvas, Transform column, float x, float yTop, float width, float gap, ColumnItem[] items)
    {
        if (column == null) return;
        foreach (var lg in column.GetComponents<LayoutGroup>()) lg.enabled = false;
        foreach (var f in column.GetComponents<ContentSizeFitter>()) f.enabled = false;

        var y = yTop;
        foreach (var item in items)
        {
            var group = column.Find(item.name);
            if (group == null) continue;
            var h = item.primary ? PrimaryH : SecondaryH;
            Place(group, C, C, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(width, h));
            StylePill(group, item.primary, width, h, item.label);
            PlaceAtCanvas(canvas, (RectTransform)group, x, y + h * 0.5f);
            y += h + gap;
        }
    }

    // group = the object holding "Border" + the Button face. A width/height of 0 keeps the existing rect.
    static void StylePill(Transform group, bool primary, float width, float height, string label = null)
    {
        var button = group.GetComponentInChildren<Button>(true);
        if (button == null) return;

        var rt = (RectTransform)group;
        var h = height > 0 ? height : rt.rect.height > 1 ? rt.rect.height : (primary ? PrimaryH : SecondaryH);
        if (width > 0) rt.sizeDelta = new Vector2(width, h);

        var border = group.Find("Border");
        if (border != null && border.GetComponent<Image>() != null) border.GetComponent<Image>().enabled = false;

        var face = (RectTransform)button.transform;
        var img = button.GetComponent<Image>();
        PillImage(img, primary ? Coral : Violet, h);
        face.anchorMin = Vector2.zero; face.anchorMax = Vector2.one;
        face.offsetMin = Vector2.zero; face.offsetMax = Vector2.zero;
        face.localScale = Vector3.one;
        face.pivot = new Vector2(0.5f, 0.5f);
        button.targetGraphic = img;
        img.raycastTarget = true;
        DeleteChild(face, "Handle");       // left by an earlier version

        // Pills are text only. Earlier runs added icons; remove those, and hide any other icon the button had.
        for (var i = face.childCount - 1; i >= 0; i--)
        {
            var child = face.GetChild(i);
            if (child.name != "Icon") continue;
            var go = child.gameObject;
            var im = child.GetComponent<Image>();
            var added = im != null && (im.sprite == K.IconPlay || im.sprite == K.IconRestart || im.sprite == K.IconSettings || im.sprite == K.IconBack);
            if (added && (!PrefabUtility.IsPartOfPrefabInstance(go) || PrefabUtility.IsAddedGameObjectOverride(go))) Object.DestroyImmediate(go);
            else go.SetActive(false);
        }

        var text = face.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            text.rectTransform.offsetMin = new Vector2(24f, 4f);
            text.rectTransform.offsetMax = new Vector2(-24f, -4f);
            if (primary) T(text, Night, 72, label, K.Display, 0f);
            else T(text, Lilac, 45, label, K.Label, 6f);
            text.alignment = TextAlignmentOptions.Center;
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
        }

        StyleSelectable(button);
        EnsurePress(img.gameObject);
        EditorUtility.SetDirty(button);
    }

    // The play paddle. The Button (and its invisible hit area) stays still; everything you see lives under
    // "Paddle", whose pivot is the tip of the handle, so scale, tilt and tint act on one piece and swing like a grip.
    const float PlayScale = 0.82f, PlayTilt = 12f;

    static void StylePlayDisc(Transform group, out RectTransform disc, out RectTransform paddle)
    {
        disc = null; paddle = null;
        var button = group.GetComponentInChildren<Button>(true);
        if (button == null) return;
        var border = group.Find("Border");
        if (border != null && border.GetComponent<Image>() != null) border.GetComponent<Image>().enabled = false;
        DeleteChild(group, "Handle");

        // group: disc (420) on top of a 132 px stub of handle; pivot at the tip, a little smaller and leaning back
        var grt = (RectTransform)group;
        Place(grt, C, C, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(420, 552));
        grt.localScale = new Vector3(PlayScale, PlayScale, 1f);
        grt.localRotation = Quaternion.Euler(0f, 0f, PlayTilt);

        var face = (RectTransform)button.transform;
        Stretch(face, 0, 0, 0, 0);
        face.pivot = new Vector2(0.5f, 0f);
        face.localScale = Vector3.one; face.localRotation = Quaternion.identity;
        foreach (Transform child in face)
            if (child.name != "Paddle") child.gameObject.SetActive(false);     // the prefab's own icon and label
        DeleteChild(face, "Paddle");

        // invisible hit area covering disc and handle
        var hit = button.GetComponent<Image>();
        hit.sprite = K.Solid; hit.type = Image.Type.Simple; hit.color = new Color(1f, 1f, 1f, 0f); hit.enabled = true;
        hit.raycastTarget = true;
        button.targetGraphic = hit;

        paddle = NewRect("Paddle", face);
        Stretch(paddle, 0, 0, 0, 0);
        paddle.pivot = new Vector2(0.5f, 0f);

        var handle = NewImage("Handle", paddle);
        handle.sprite = K.Pill; handle.type = Image.Type.Sliced; handle.color = Coral;
        handle.pixelsPerUnitMultiplier = 128f / 84f;
        Place(handle.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(84, 162));

        var d = NewImage("Disc", paddle);
        d.sprite = K.Disc; d.type = Image.Type.Simple; d.preserveAspect = true; d.color = Coral;
        Place(d.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(420, 420));
        disc = d.rectTransform;

        var icon = NewImage("Icon", d.transform);
        icon.sprite = K.IconPlay; icon.type = Image.Type.Simple; icon.preserveAspect = true; icon.color = Sun;
        Place(icon.rectTransform, C, C, C, new Vector2(0, 60), new Vector2(110, 110));

        var text = NewText("Label", d.transform);
        T(text, Night, 120, "PLAY", K.Display, 0f);
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.overflowMode = TextOverflowModes.Overflow;
        Stretch(text.rectTransform, 0, 0, 0, 0);
        text.rectTransform.offsetMax = new Vector2(0, -150);
        text.raycastTarget = false;

        StyleSelectable(button);
        button.transition = Selectable.Transition.None;      // UIPressFeedback tints disc and handle together
        EnsurePress(face.gameObject);
        var press = face.gameObject.GetComponent<UIPressFeedback>();
        var pso = new SerializedObject(press);
        pso.FindProperty("_visual").objectReferenceValue = paddle;
        pso.FindProperty("_hoverScale").floatValue = 1.04f;
        pso.FindProperty("_pressScale").vector2Value = new Vector2(1.04f, 0.93f);
        pso.FindProperty("_hoverAngle").floatValue = -5f;        // leans back, as if getting ready to hit
        pso.FindProperty("_pressAngle").floatValue = -9f;
        pso.FindProperty("_releaseKick").floatValue = 520f;      // and swings through on release
        pso.FindProperty("_releaseShove").vector2Value = new Vector2(-220f, 170f);
        pso.FindProperty("_breathAngle").floatValue = 1.8f;      // idle: a slow sway and a tiny swell
        pso.FindProperty("_breathScale").floatValue = 0.012f;
        pso.FindProperty("_breathPeriod").floatValue = 3.6f;
        var tint = pso.FindProperty("_tint");
        tint.arraySize = 2;
        tint.GetArrayElementAtIndex(0).objectReferenceValue = d;
        tint.GetArrayElementAtIndex(1).objectReferenceValue = handle;
        pso.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(button);
    }

    static void StyleSelectable(Button button)
    {
        button.transition = Selectable.Transition.ColorTint;
        var colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = Color.white;
        colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.88f, 0.88f, 0.88f);
        colors.disabledColor = new Color(1f, 1f, 1f, 0.4f);
        colors.fadeDuration = 0.05f;
        button.colors = colors;
    }

    static void EnsurePress(GameObject go)
    {
        var old = go.GetComponent("BrutalistPress");
        if (old != null) Object.DestroyImmediate(old);
        if (go.GetComponent<UIPressFeedback>() == null) go.AddComponent<UIPressFeedback>();
    }

    // ================================================================== options

    static void StyleOptions(Transform screen)
    {
        if (screen == null) return;
        var dim = screen.GetComponent<Image>();
        if (dim != null)
        {
            dim.sprite = K.Solid; dim.type = Image.Type.Simple; dim.preserveAspect = false;
            dim.color = Night; dim.enabled = true;
        }

        var panel = screen.Find("Panel");
        HideImage(panel.GetComponent<Image>());
        HideImage(panel.Find("Panel2")?.GetComponent<Image>());
        HideImage(panel.Find("Divider")?.GetComponent<Image>());

        var settings = panel.Find("Settings");
        HideImage(settings.GetComponent<Image>());
        settings.localRotation = Quaternion.identity;
        var settingsText = NewText("Label", settings);
        Stretch(settingsText.rectTransform, 0, 0, 0, 0);
        T(settingsText, Sun, 132, "SETTINGS", K.Display, 0f);
        settingsText.alignment = TextAlignmentOptions.MidlineLeft;
        settingsText.enableWordWrapping = false;
        settings.GetComponent<RectTransform>().sizeDelta = new Vector2(900, 170);

        var audio = panel.Find("AudioColumn");
        StyleHeader(audio.Find("Header"), "AUDIO");
        foreach (var rowName in new[] { "MasterVolumeRow", "MusicVolumeRow", "SFXVolumeRow" })
            StyleVolumeRow(audio.Find("Sliders/" + rowName));

        var avatar = panel.Find("AvatarColumn");
        StyleHeader(avatar.Find("Header"), "AVATAR");

        var preview = avatar.Find("Preview");
        foreach (Transform child in preview)
            if (child.name.StartsWith("Confetti") && child.GetComponent<Image>() != null)
                child.GetComponent<Image>().enabled = false;
        var ring = preview.Find("Border") != null ? preview.Find("Border").GetComponent<Image>() : null;     // the ring is optional
        if (ring != null) { ring.sprite = K.Disc; ring.type = Image.Type.Simple; ring.color = Coral; ring.enabled = true; }
        Stretch(preview.Find("Body").GetComponent<RectTransform>(), 12, 12, 12, 12);
        var previewFace = preview.Find("Face");
        if (previewFace != null) Stretch(previewFace.GetComponent<RectTransform>(), 16, 16, 16, 16);

        foreach (var labelName in new[] { "Skin Text", "Expression Text" })
        {
            var t = avatar.Find(labelName);
            var tmp = t.GetComponent<TMP_Text>();
            T(tmp, Lilac, 33, null, K.Label, 6f);
            tmp.alignment = TextAlignmentOptions.MidlineLeft;
            tmp.enableWordWrapping = false;
            var rt = tmp.rectTransform;
            rt.sizeDelta = new Vector2(400, 50);
        }

        foreach (var scrollName in new[] { "Skin Scroll View", "Face Scroll View" })
        {
            var scroll = avatar.Find(scrollName);
            var sImg = scroll.GetComponent<Image>();
            sImg.sprite = K.Pill; sImg.type = Image.Type.Sliced; sImg.color = Violet; sImg.enabled = true;
            sImg.pixelsPerUnitMultiplier = 128f / Mathf.Max(((RectTransform)scroll).rect.height, 64f);
            foreach (var swatch in scroll.GetComponentsInChildren<Image>(true))
            {
                if (swatch.sprite != null && swatch.sprite.name.StartsWith("selection ring"))
                {
                    swatch.sprite = K.Ring;
                    swatch.type = Image.Type.Simple;
                    swatch.color = Sun;
                }
            }
        }

        StylePill(panel.Find("BackButton"), false, 0, 0, "BACK");
        // Changes are saved the moment they are made, so there is nothing left to "apply".
        var applyBtn = panel.Find("ApplyButton");
        if (applyBtn != null) applyBtn.gameObject.SetActive(false);

        LayoutOptions(panel, audio, avatar, preview);
        StyleOptionsLife(screen, avatar, preview);

        // Entrance: the columns rise one after another. Only pieces that are not placed by a layout group.
        var st = screen.gameObject.GetComponent<ArcadeStagger>();
        if (st == null) st = screen.gameObject.AddComponent<ArcadeStagger>();
        var picks = new List<RectTransform>(); var froms = new List<Vector2>();
        foreach (var n in new[] { "AvatarColumn", "AudioColumn", "BackButton" })
        {
            var t = panel.Find(n) as RectTransform;
            if (t == null) continue;
            var lg = panel.GetComponent<LayoutGroup>();
            if (lg != null && lg.enabled) continue;
            picks.Add(t); froms.Add(n.EndsWith("Button") ? new Vector2(0f, -90f) : new Vector2(0f, -150f));
        }
        var sso = new SerializedObject(st);
        var sitems = sso.FindProperty("_items");
        sitems.arraySize = picks.Count;
        for (var i = 0; i < picks.Count; i++) SetItem(sitems.GetArrayElementAtIndex(i), picks[i], froms[i]);
        sso.ApplyModifiedPropertiesWithoutUndo();
    }

    // Motion for the options screen: living avatar, one sliding selector ring per swatch row, slider handles.
    static void StyleOptionsLife(Transform screen, Transform avatar, Transform preview)
    {
        var menu = screen.GetComponentInChildren<OptionsMenu>(true);

        // Avatar preview.
        var fx = preview.GetComponent<AvatarPreviewFx>();
        if (fx == null) fx = preview.gameObject.AddComponent<AvatarPreviewFx>();
        var fxo = new SerializedObject(fx);
        // The face is not necessarily called "Face": take the images the options menu itself already drives.
        Image bodyImg = preview.Find("Body")?.GetComponent<Image>(), faceImg = null;
        if (menu != null)
        {
            var po = new SerializedObject(menu);
            bodyImg = po.FindProperty("_previewBody").objectReferenceValue as Image ?? bodyImg;
            faceImg = po.FindProperty("_previewFace").objectReferenceValue as Image;
        }
        fxo.FindProperty("_body").objectReferenceValue = bodyImg;
        fxo.FindProperty("_face").objectReferenceValue = faceImg;
        fxo.ApplyModifiedPropertiesWithoutUndo();
        if (menu != null)
        {
            var mo = new SerializedObject(menu);
            mo.FindProperty("_previewFx").objectReferenceValue = fx;
            mo.ApplyModifiedPropertiesWithoutUndo();
        }

        // One round selector ring that slides, instead of a ring per swatch.
        foreach (var group in avatar.GetComponentsInChildren<OptionSwatchGroup>(true))
        {
            var go2 = new SerializedObject(group);
            var container = go2.FindProperty("_container").objectReferenceValue as Transform ?? group.transform;

            // The swatch prefab's own ring sprite is gone (it showed as a red square): give every slot a proper
            // ring and keep it hidden; the single Selector below is what the player sees.
            RectTransform slot = null;
            foreach (Transform child in container)
            {
                var slotImg = child.GetComponent<Image>();
                if (slotImg == null || child.name == "Selector") continue;
                slotImg.sprite = K.Ring; slotImg.type = Image.Type.Simple; slotImg.color = Sun; slotImg.enabled = false;
                if (slot == null) slot = slotImg.rectTransform;
            }
            if (slot == null) continue;
            slot.sizeDelta = new Vector2(107f, 107f);

            // Reuse the ring if the swatch prefab already carries one (a scene instance cannot delete it): two would show.
            var existing = container.Find("Selector");
            var sel = existing != null ? existing.gameObject : new GameObject("Selector", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            if (sel.GetComponent<Image>() == null) sel.AddComponent<Image>();
            if (sel.GetComponent<LayoutElement>() == null) sel.AddComponent<LayoutElement>();
            var rt = (RectTransform)sel.transform;
            rt.SetParent(container, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(107f, 107f);
            sel.GetComponent<LayoutElement>().ignoreLayout = true;
            var img2 = sel.GetComponent<Image>();
            img2.sprite = K.Ring; img2.type = Image.Type.Simple; img2.preserveAspect = true;
            img2.color = Sun; img2.raycastTarget = false;
            rt.SetAsLastSibling();
            go2.FindProperty("_selector").objectReferenceValue = rt;
            go2.ApplyModifiedPropertiesWithoutUndo();
        }

        // Slider handles swell while held; the SFX slider also plays a ball hit when released.
        foreach (var slider in screen.GetComponentsInChildren<Slider>(true))
        {
            var feel = slider.GetComponent<SliderFeel>();
            if (feel == null) feel = slider.gameObject.AddComponent<SliderFeel>();
            var so = new SerializedObject(feel);
            so.FindProperty("_soundOnRelease").boolValue = slider.transform.parent != null && slider.transform.parent.name.StartsWith("SFX");
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void StyleHeader(Transform header, string text)
    {
        HideImage(header.GetComponent<Image>());
        header.GetComponent<RectTransform>().sizeDelta = new Vector2(420, 70);
        var label = header.Find("Label").GetComponent<TMP_Text>();
        Stretch(label.rectTransform, 0, 0, 0, 0);
        T(label, Cyan, 39, text, K.Label, 9f);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.enableWordWrapping = false;
    }

    static void StyleVolumeRow(Transform row)
    {
        HideImage(row.GetComponent<Image>());

        var label = row.Find("Label").GetComponent<TMP_Text>();
        var lr = label.rectTransform;
        lr.anchorMin = lr.anchorMax = new Vector2(0, 1);
        lr.pivot = new Vector2(0, 1);
        lr.anchoredPosition = new Vector2(0, 0);
        lr.sizeDelta = new Vector2(440, 50);
        T(label, Lilac, 36, null, K.Label, 5f);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.enableWordWrapping = false;

        var icon = row.Find("Icon");
        if (icon != null && icon.GetComponent<Image>() != null) icon.GetComponent<Image>().enabled = false;

        var slider = row.Find("Slider");
        var sr = (RectTransform)slider;
        sr.anchorMin = new Vector2(0f, 0f); sr.anchorMax = new Vector2(1f, 0f);    // as wide as the row
        sr.pivot = new Vector2(0.5f, 0.5f);
        sr.anchoredPosition = new Vector2(0, 28);
        sr.sizeDelta = new Vector2(0, 24);

        var back = slider.Find("Background").GetComponent<Image>();
        PillImage(back, Violet, 24f);

        var fillArea = (RectTransform)slider.Find("Fill Area");
        fillArea.offsetMin = new Vector2(0, 0);
        fillArea.offsetMax = new Vector2(0, 0);
        var fill = fillArea.Find("Fill").GetComponent<Image>();
        PillImage(fill, Coral, 24f);

        var slide = (RectTransform)slider.Find("Handle Slide Area");
        slide.offsetMin = new Vector2(27, 0);
        slide.offsetMax = new Vector2(-27, 0);
        var handle = slide.Find("Handle");
        var hImg = handle.GetComponent<Image>();
        hImg.sprite = K.Disc; hImg.type = Image.Type.Simple; hImg.color = Sun; hImg.enabled = true;
        var hr = (RectTransform)handle;
        hr.anchorMin = new Vector2(hr.anchorMin.x, 0f);
        hr.anchorMax = new Vector2(hr.anchorMax.x, 1f);
        hr.sizeDelta = new Vector2(54, 54f - 24f); // Slider stretches the handle over its 24 px area

        // "70%" at the right end of the label line.
        var oldPct = row.Find("Percent");
        if (oldPct != null) Object.DestroyImmediate(oldPct.gameObject);
        var pct = NewText("Percent", row);
        T(pct, Lilac, 36, "100%", K.Label, 3f);
        pct.alignment = TextAlignmentOptions.TopRight;
        pct.enableWordWrapping = false;
        pct.raycastTarget = false;
        var pr = pct.rectTransform;
        pr.anchorMin = pr.anchorMax = new Vector2(1, 1); pr.pivot = new Vector2(1, 1);
        pr.anchoredPosition = Vector2.zero; pr.sizeDelta = new Vector2(220, 50);
        var sp = pct.gameObject.AddComponent<SliderPercent>();
        var spo = new SerializedObject(sp);
        spo.FindProperty("_slider").objectReferenceValue = slider.GetComponent<Slider>();
        spo.FindProperty("_text").objectReferenceValue = pct;
        spo.ApplyModifiedPropertiesWithoutUndo();
    }

    // Canvas-pixel placement for a child of a full-screen parent: anchors at the point, so it holds at any size.
    static void AtCanvas(RectTransform rt, float x, float y, Vector2 pivot, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(x / 1920f, 1f - y / 1080f);
        rt.pivot = pivot;
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = size;
    }

    static void FullScreen(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    // The settings layout: title top-left, audio on the left, avatar on the right, all with room to breathe.
    static void LayoutOptions(Transform panel, Transform audio, Transform avatar, Transform preview)
    {
        var left = new Vector2(0f, 0.5f); var mid = new Vector2(0.5f, 0.5f);
        FullScreen((RectTransform)panel);
        FullScreen((RectTransform)audio);
        FullScreen((RectTransform)avatar);
        AtCanvas((RectTransform)panel.Find("Settings"), 117, 137, left, new Vector2(900, 170));

        // Audio
        AtCanvas((RectTransform)audio.Find("Header"), 125, 304, left, new Vector2(420, 70));
        var sliders = (RectTransform)audio.Find("Sliders");
        FullScreen(sliders);
        var vlg = sliders.GetComponent<VerticalLayoutGroup>();
        if (vlg != null) vlg.enabled = false;
        var rowY = new[] { 426f, 598f, 773f };
        var rowNames = new[] { "MasterVolumeRow", "MusicVolumeRow", "SFXVolumeRow" };
        for (var i = 0; i < 3; i++)
        {
            var row = (RectTransform)sliders.Find(rowNames[i]);
            if (row != null) AtCanvas(row, 125, rowY[i], left, new Vector2(680, 120));
        }

        // Avatar
        AtCanvas((RectTransform)avatar.Find("Header"), 1088, 304, left, new Vector2(420, 70));
        AtCanvas((RectTransform)preview, 1444, 468, mid, new Vector2(180, 180));
        preview.localScale = new Vector3(1.256f, 1.256f, 1f);
        AtCanvas((RectTransform)avatar.Find("Skin Text"), 1088, 620, left, new Vector2(400, 50));
        AtCanvas((RectTransform)avatar.Find("Expression Text"), 1088, 785, left, new Vector2(400, 50));

        const float slot = 107f, gap = 16f, viewW = 734f;
        // Five whole swatches a page, centred, with the neighbours peeking in at the sides under a soft edge.
        const int sidePad = (int)((viewW - (5f * slot + 4f * gap)) * 0.5f);
        var edge = EdgeFadeSprite();
        var rows = new[] { ("Skin Scroll View", 690f), ("Face Scroll View", 856f) };
        foreach (var (scrollName, y) in rows)
        {
            var scroll = (RectTransform)avatar.Find(scrollName);
            AtCanvas(scroll, 1088, y, left, new Vector2(viewW, 120));
            var track = scroll.GetComponent<Image>(); if (track != null) track.enabled = false;    // no pill track behind the row
            var viewport = (RectTransform)scroll.Find("Viewport");
            viewport.anchorMin = Vector2.zero; viewport.anchorMax = Vector2.one;
            viewport.offsetMin = Vector2.zero; viewport.offsetMax = Vector2.zero;

            var content = (RectTransform)viewport.Find("Content");
            var hlg = content.GetComponent<HorizontalLayoutGroup>();
            if (hlg != null)
            {
                hlg.spacing = gap; hlg.padding = new RectOffset(sidePad, sidePad, 0, 0);
                hlg.childAlignment = TextAnchor.MiddleLeft;
                hlg.childControlWidth = true; hlg.childControlHeight = true;
                hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            }
            content.sizeDelta = new Vector2(content.sizeDelta.x, 120f);
            foreach (Transform child in content)
            {
                if (child.name == "Selector") continue;
                var le = child.GetComponent<LayoutElement>();
                if (le == null) le = child.gameObject.AddComponent<LayoutElement>();
                le.minWidth = le.preferredWidth = slot; le.minHeight = le.preferredHeight = slot;
                var fill = child.Find("Image") as RectTransform;
                if (fill != null) fill.sizeDelta = new Vector2(-27f, -27f);              // an 80 px face inside the 107 px slot
            }

            // Arrows: only visible when the row has more than fits.
            var sr = scroll.GetComponent<ScrollRect>();
            Button MakeArrow(string name, float x, bool flip)
            {
                var kept = RemoveCopies(avatar, scrollName + " " + name);
                if (kept != null) return kept.GetComponent<Button>();        // inherited from the prefab, already skinned
                var go = new GameObject(scrollName + " " + name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(UIPressFeedback));
                var rt = (RectTransform)go.transform;
                rt.SetParent(avatar, false);
                AtCanvas(rt, x, y, mid, new Vector2(84, 84));            // a roomy hit area around a 56 px arrow
                var hit = go.GetComponent<Image>(); hit.sprite = K.Solid; hit.color = new Color(1, 1, 1, 0);
                var iconGo = new GameObject("Icon", typeof(RectTransform));
                var ir = (RectTransform)iconGo.transform; ir.SetParent(rt, false);
                ir.anchorMin = ir.anchorMax = mid; ir.pivot = mid; ir.sizeDelta = new Vector2(56, 56);
                var glyph = new GameObject("Glyph", typeof(RectTransform), typeof(Image));
                var gr = (RectTransform)glyph.transform; gr.SetParent(ir, false);
                gr.anchorMin = Vector2.zero; gr.anchorMax = Vector2.one; gr.offsetMin = gr.offsetMax = Vector2.zero;
                if (flip) gr.localScale = new Vector3(-1f, 1f, 1f);       // the press feedback owns the Icon's scale, so the glyph carries the flip
                var img = glyph.GetComponent<Image>();
                img.sprite = K.IconBack; img.preserveAspect = true; img.color = Cyan; img.raycastTarget = false;
                var btn = go.GetComponent<Button>(); btn.targetGraphic = hit; btn.transition = Selectable.Transition.None;
                var pf = go.GetComponent<UIPressFeedback>();
                var pfo = new SerializedObject(pf);
                pfo.FindProperty("_visual").objectReferenceValue = ir;
                pfo.ApplyModifiedPropertiesWithoutUndo();
                return btn;
            }
            var bl = MakeArrow("Left", 1088 - 44, false);
            var br = MakeArrow("Right", 1088 + viewW + 44, true);
            GameObject Fade(string name, bool right)
            {
                var kept = RemoveCopies(scroll, name);
                if (kept != null) return kept.gameObject;
                var f = NewImage(name, scroll);
                f.sprite = edge; f.type = Image.Type.Simple; f.preserveAspect = false; f.color = Night; f.raycastTarget = false;
                var x = right ? 1f : 0f;
                Place(f.rectTransform, new Vector2(x, 0.5f), new Vector2(x, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(sidePad + 8f, 90f));    // swatch height, clear of the label above
                f.rectTransform.localScale = new Vector3(right ? -1f : 1f, 1f, 1f);     // mirrored about its outer edge
                f.transform.SetAsLastSibling();
                return f.gameObject;
            }
            var fadeLeft = Fade("FadeLeft", false);
            var fadeRight = Fade("FadeRight", true);

            var pager = scroll.GetComponent<SwatchPager>();
            if (pager == null) pager = scroll.gameObject.AddComponent<SwatchPager>();
            var po = new SerializedObject(pager);
            po.FindProperty("_scroll").objectReferenceValue = sr;
            po.FindProperty("_group").objectReferenceValue = content.GetComponent<OptionSwatchGroup>();
            po.FindProperty("_left").objectReferenceValue = bl;
            po.FindProperty("_right").objectReferenceValue = br;
            po.FindProperty("_leftFade").objectReferenceValue = fadeLeft;
            po.FindProperty("_rightFade").objectReferenceValue = fadeRight;
            po.ApplyModifiedPropertiesWithoutUndo();
        }

        // Back: bottom-left, nothing at the right now that Apply is gone.
        var back = (RectTransform)panel.Find("BackButton");
        AtCanvas(back, 115, 974, left, new Vector2(300, 100));
    }

    // ================================================================ helpers

    // Removes every child with this name that this object owns, however many earlier runs left behind. A child
    // inherited from the prefab cannot be removed from an instance; it is returned so the caller can use it.
    static Transform RemoveCopies(Transform parent, string name)
    {
        Transform inherited = null;
        for (var i = parent.childCount - 1; i >= 0; i--)
        {
            var child = parent.GetChild(i);
            if (child.name != name) continue;
            var go = child.gameObject;
            if (PrefabUtility.IsPartOfPrefabInstance(go) && !PrefabUtility.IsAddedGameObjectOverride(go)) inherited = child;
            else Object.DestroyImmediate(go);
        }
        return inherited;
    }

    // White, opaque on the left and clear on the right; tinted with the background colour where it is used.
    static Sprite EdgeFadeSprite()
    {
        const string path = "Assets/Art/UI/Arcade/EdgeFade.png";
        const int w = 128, h = 8;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (var x = 0; x < w; x++)
        {
            var t = Mathf.InverseLerp(0.15f, 1f, x / (w - 1f));
            var a = 1f - t * t * (3f - 2f * t);
            for (var y = 0; y < h; y++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
        }
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.alphaIsTransparency = true;
        imp.mipmapEnabled = false;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    static TextMeshProUGUI LogoWord(Transform parent, string name, string text, Color color)
    {
        var t = NewText(name, parent);
        T(t, color, 252, text, ArcadeSkin.K.Display, 0f);
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.enableWordWrapping = false;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    // A pill-looking Image whose corners are exactly half its height.
    static void PillImage(Image img, Color fill, float height)
    {
        img.sprite = K.Pill;
        img.type = Image.Type.Sliced;
        img.color = fill;
        img.enabled = true;
        img.preserveAspect = false;
        img.fillCenter = true;
        img.pixelsPerUnitMultiplier = 128f / Mathf.Max(height, 1f);
        EditorUtility.SetDirty(img);
    }

    static void Solid(Image img, Color color)
    {
        img.sprite = K.Solid; img.type = Image.Type.Simple; img.color = color;
    }

    static void HideImage(Image img)
    {
        if (img != null) img.enabled = false;
    }

    static void T(TMP_Text t, Color color, float size, string text, TMP_FontAsset font, float spacing)
    {
        t.font = font;
        t.fontSharedMaterial = font.material;
        t.color = color;
        t.fontSize = size;
        t.fontStyle = FontStyles.UpperCase;
        t.characterSpacing = spacing;
        t.enableAutoSizing = false;
        t.richText = true;
        if (text != null) t.text = text;
        EditorUtility.SetDirty(t);
    }

    // The previous skin left Shadow components and a press script behind: switch them off.
    static void CleanLegacy(Transform root)
    {
        foreach (var s in root.GetComponentsInChildren<Shadow>(true))
            if (s.GetType() == typeof(Shadow)) s.enabled = false;
        foreach (var c in root.GetComponentsInChildren<Component>(true))
            if (c != null && c.GetType().Name == "BrutalistPress") Object.DestroyImmediate(c);
    }

    static void DeleteChild(Transform parent, string name)
    {
        var c = parent.Find(name);
        if (c != null) Object.DestroyImmediate(c.gameObject);
    }

    // Recreate an art container from scratch, so the skin is safe to run again.
    static RectTransform Fresh(Transform parent, string name)
    {
        DeleteChild(parent, name);
        var rt = NewRect(name, parent);
        Stretch(rt, 0, 0, 0, 0);
        return rt;
    }

    // ----- canvas-space helpers (design px, origin top-left, 1920x1080)

    static Vector2 P(float x, float y) => new Vector2(x, y);
    static Vector2 ToLocal(float x, float y) => new Vector2(x - 960f, 540f - y);

    // Centre-anchored free element: anchors centre, given pivot and size.
    static void PrepareFree(RectTransform rt, Vector2 pivot, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = C;
        rt.pivot = pivot;
        rt.sizeDelta = size;
    }

    // Puts the element's pivot at a canvas position whatever its parents' offsets are.
    static void PlaceAtCanvas(Transform canvas, RectTransform rt, float x, float y)
    {
        // Applied at the end of the scene's pass, after every restyle that could touch the rect.
        Later.Add(() =>
        {
            var world = canvas.TransformPoint(new Vector3(x - 960f, 540f - y, 0f));
            rt.position = world;
            if (Vector3.Distance(rt.position, world) > 0.01f) Debug.LogWarning("ARCADE placement failed: " + rt.name);
            Debug.Log("ARCADE placed " + rt.name + " at " + rt.anchoredPosition);
        });
    }

    static void FlushPlacements()
    {
        foreach (var a in Later) a();
        Later.Clear();
    }

    static void Dots(Transform parent, string name, Vector2[][] cubics, Color color, float diameter, float pitch, float alpha = 1f)
    {
        var holder = NewRect(name, parent);
        Stretch(holder, 0, 0, 0, 0);
        var samples = new List<Vector2>();
        foreach (var c in cubics)
            for (var i = 0; i <= 240; i++)
            {
                var t = i / 240f;
                var u = 1f - t;
                samples.Add(u * u * u * c[0] + 3f * u * u * t * c[1] + 3f * u * t * t * c[2] + t * t * t * c[3]);
            }

        var carried = 0f;
        var index = 0;
        for (var i = 1; i < samples.Count; i++)
        {
            carried += Vector2.Distance(samples[i], samples[i - 1]);
            if (carried < pitch) continue;
            carried -= pitch;
            var dot = NewImage("Dot" + index++, holder);
            dot.sprite = K.Disc;
            dot.color = new Color(color.r, color.g, color.b, alpha);
            Place(dot.rectTransform, C, C, C, ToLocal(samples[i].x, samples[i].y), new Vector2(diameter, diameter));
        }
    }

    // ----- ball and trail colours (materials only)

    // Colours the game scripts carry in their own fields (hit flashes, landing marker, serve pill):
    // they were a red, a blue and a green that belong to no other screen.
    static void TintGameColors()
    {
        var ballPath = "Assets/Prefabs/Ball.prefab";
        var root = PrefabUtility.LoadPrefabContents(ballPath);
        try
        {
            var ctl = root.GetComponentInChildren<BallController>(true);
            if (ctl != null)
            {
                var so = new SerializedObject(ctl);
                void Set(string n, Color c) { var p = so.FindProperty(n); if (p != null) p.colorValue = c; }
                Set("_playerHitColor", Coral);
                Set("_aiHitColor", Cyan);
                Set("_landingMarkerColor", new Color(Cyan.r, Cyan.g, Cyan.b, 0.8f));
                Set("_landingAlignedColor", new Color(Sun.r, Sun.g, Sun.b, 0.9f));
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, ballPath);
            }
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    // The opponent's paddle shares the table's atlas, so its colour only appeared in Play Mode. A flat
    // cyan material of its own (like the player's coral one) looks the same in the editor and in the game.
    static void GiveBluePaddleItsOwnMaterial()
    {
        const string red = "Assets/Art/Materials/RedPaddle_Mat.mat", blue = "Assets/Art/Materials/BluePaddle_Mat.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(blue) == null) AssetDatabase.CopyAsset(red, blue);
        var m = AssetDatabase.LoadAssetAtPath<Material>(blue);
        if (m == null) return;
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", null);
        var c = new Color(Cyan.r, Cyan.g, Cyan.b, 1f);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        EditorUtility.SetDirty(m);
        foreach (var r in Object.FindObjectsOfType<Renderer>(true))
            if (r.gameObject.name == "Blue paddle") r.sharedMaterial = m;
    }

    // PaletteSkin recolours the table only while playing, so in the editor (and in any view that is not
    // running that script) the table kept the original blue atlas. Bake the same colours into a real texture
    // and point the shared toon material at it, so the table is violet everywhere.
    static void BakeTableAtlas()
    {
        const string matPath = "Assets/Art/Materials/Toon/Toon_Atlas.mat";
        const string pngPath = "Assets/Art/Materials/Toon/TableAtlas_Violet.png";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) return;
        var current = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
        if (current == null || current.name != "low poly vhs textures 2") current = FindOriginalAtlas();
        if (current == null) return;

        var go = new GameObject("PaletteBake") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var skin = go.AddComponent<PaletteSkin>();
            var baked = skin.Bake(current);
            System.IO.File.WriteAllBytes(pngPath, baked.EncodeToPNG());
            Object.DestroyImmediate(baked);
        }
        finally { Object.DestroyImmediate(go); }

        AssetDatabase.ImportAsset(pngPath, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(pngPath);
        imp.mipmapEnabled = false;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.filterMode = FilterMode.Bilinear;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        EditorUtility.SetDirty(mat);
    }

    static Texture FindOriginalAtlas()
    {
        foreach (var g in AssetDatabase.FindAssets("\"low poly vhs textures 2\" t:Texture2D"))
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture>(AssetDatabase.GUIDToAssetPath(g));
            if (t != null && t.name == "low poly vhs textures 2") return t;
        }
        return null;
    }

    static void TintGameMaterials()
    {
        BakeTableAtlas();
        TintGameColors();
        TintMaterial("Assets/Art/Materials/Toon/Toon_Ball.mat", Sun, 1f);
        // The shared toon material was warm (cream light, brown shadow): that greyed the violet table.
        // Make it a neutral white light with a cool violet shadow, so the swatch colours read as painted.
        var atlas = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/Toon/Toon_Atlas.mat");
        if (atlas != null)
        {
            atlas.SetColor("_LitColor", Color.white);
            atlas.SetColor("_ShadowColor", H("CDB0F4").linear);
            atlas.SetColor("_AmbientColor", H("1A1040").linear);
            atlas.SetColor("_RimColor", H("1A1040").linear);
            EditorUtility.SetDirty(atlas);
        }
        TintMaterial("Assets/Art/Materials/BallTrail_Mat.mat", Cyan, 0.5f);

        // Every toon material shared the same warm lighting (cream light, brown shadow and ambient), which
        // muddied the coral paddle and the yellow ball into brown-reds. One cool, neutral set for all of them.
        foreach (var p in new[] { "Assets/Art/Materials/RedPaddle_Mat.mat", "Assets/Art/Materials/BluePaddle_Mat.mat", "Assets/Art/Materials/Toon/Toon_Ball.mat",
                                  "Assets/Art/Materials/Floor_Mat.mat", "Assets/Art/Materials/Wall_Mat.mat" })
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) continue;
            if (m.HasProperty("_LitColor")) m.SetColor("_LitColor", Color.white);
            if (m.HasProperty("_ShadowColor")) m.SetColor("_ShadowColor", H("CDBDF2").linear);
            if (m.HasProperty("_AmbientColor")) m.SetColor("_AmbientColor", H("1A1040").linear);
            if (m.HasProperty("_RimColor")) m.SetColor("_RimColor", H("1A1040").linear);
            EditorUtility.SetDirty(m);
        }
        var red = AssetDatabase.LoadAssetAtPath<Material>("Assets/Art/Materials/RedPaddle_Mat.mat");
        if (red != null)
        {
            // This paddle has its own dark-red texture: a flat coral reads better than tinting it.
            if (red.HasProperty("_BaseMap")) red.SetTexture("_BaseMap", null);
            if (red.HasProperty("_MainTex")) red.SetTexture("_MainTex", null);
            TintMaterial("Assets/Art/Materials/RedPaddle_Mat.mat", Coral, 1f);
        }
    }

    static void TintMaterial(string path, Color color, float alpha)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) return;
        var c = new Color(color.r, color.g, color.b, alpha);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        EditorUtility.SetDirty(m);
    }

    // ----- scene helpers

    static readonly Vector2 C = new Vector2(0.5f, 0.5f);

    static RectTransform NewRect(string name, Transform parent)
    {
        var existing = parent.Find(name);
        if (existing != null) return (RectTransform)existing;
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    static Image NewImage(string name, Transform parent)
    {
        var rt = NewRect(name, parent);
        var img = rt.GetComponent<Image>();
        if (img == null) img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        return img;
    }

    static ArcadeArc NewArc(string name, Transform parent, Vector2 centre, float radius, float thickness, float from, float to, Color color)
    {
        var rt = NewRect(name, parent);
        Stretch(rt, 0, 0, 0, 0);
        var arc = rt.GetComponent<ArcadeArc>();
        if (arc == null) arc = rt.gameObject.AddComponent<ArcadeArc>();
        arc.raycastTarget = false;
        arc.color = color;
        arc.Set(centre, radius, thickness, from, to);
        return arc;
    }

    static TextMeshProUGUI NewText(string name, Transform parent)
    {
        var rt = NewRect(name, parent);
        var t = rt.GetComponent<TextMeshProUGUI>();
        if (t == null) t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.raycastTarget = false;
        return t;
    }

    static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    static void Place(Transform t, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var rt = (RectTransform)t;
        rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
        rt.anchoredPosition = pos; rt.sizeDelta = size;
    }

    static Transform FindRoot(UnityEngine.SceneManagement.Scene scene, string name)
    {
        foreach (var go in scene.GetRootGameObjects())
            if (go.name == name) return go.transform;
        return null;
    }

    static Transform FindInScene(UnityEngine.SceneManagement.Scene scene, string name)
    {
        foreach (var go in scene.GetRootGameObjects())
        {
            var f = Deep(go.transform, name);
            if (f != null) return f;
        }
        return null;
    }

    static Transform Deep(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform c in root)
        {
            var f = Deep(c, name);
            if (f != null) return f;
        }
        return null;
    }

    // The scene's serialized swatch list outlives edits to the script's defaults: refresh it.
    static void FixPalette(UnityEngine.SceneManagement.Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var ps in root.GetComponentsInChildren<PaletteSkin>(true))
            {
                var tmp = new GameObject("_tmp").AddComponent<PaletteSkin>();
                var f = typeof(PaletteSkin).GetField("_overrides", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                f.SetValue(ps, f.GetValue(tmp));
                Object.DestroyImmediate(tmp.gameObject);
                EditorUtility.SetDirty(ps);
            }
    }

    static void ApplyFx()
    {
        var scene = EditorSceneManager.OpenScene(GameScene, OpenSceneMode.Single);
        ArcadeFx.ApplyToOpenScene();
        Save(scene);
    }

    // Five dots under the name: they fill with each point. Fill runs outward-in on both sides.
    static void AddPips(Transform card, MatchController ctl, bool player, Color team, float x)
    {
        var old = card.Find("Pips");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var row = NewRect("Pips", card);
        Place(row, C, C, C, new Vector2(x, -28f), new Vector2(177f, 30f));
        var dots = new Image[5];
        for (var i = 0; i < 5; i++)
        {
            var d = NewImage("Pip" + i, row);
            d.sprite = K.Disc; d.color = Violet;
            Place(d.rectTransform, C, C, C, new Vector2(-76f + i * 38f, 0f), new Vector2(25f, 25f));
            dots[i] = d;
        }
        var pips = row.gameObject.GetComponent<ScorePips>(); if (pips == null) pips = row.gameObject.AddComponent<ScorePips>();
        var so = new SerializedObject(pips);
        so.FindProperty("_matchController").objectReferenceValue = ctl;
        so.FindProperty("_player").boolValue = player;
        so.FindProperty("_on").colorValue = team;
        so.FindProperty("_off").colorValue = Violet;
        so.FindProperty("_fillFromEnd").boolValue = !player;
        var arr = so.FindProperty("_pips");
        arr.arraySize = 5;
        for (var i = 0; i < 5; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = dots[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Only things the player can interact with should catch the pointer. Art and labels never block a click.
    // Kept: anything inside a Selectable (buttons, sliders, swatches) or a ScrollRect, and the full-screen
    // overlays that sit directly under the canvas (pause, options, results), which block the game behind.
    static void TrimRaycasts(UnityEngine.SceneManagement.Scene scene)
    {
        var turnedOff = 0;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var g in root.GetComponentsInChildren<Graphic>(true))
            {
                if (!g.raycastTarget) continue;
                if (g.GetComponentInParent<Selectable>(true) != null) continue;
                if (g.GetComponentInParent<ScrollRect>(true) != null) continue;
                if (g.transform.parent != null && g.transform.parent.GetComponent<Canvas>() != null) continue;
                var gr = g.rectTransform;
                var full = gr.anchorMin == Vector2.zero && gr.anchorMax == Vector2.one;
                var depth = 0;
                for (var p = g.transform; p != null && p.GetComponent<Canvas>() == null; p = p.parent) depth++;
                if (full && depth <= 2 && g.name != "Countdown" && g.name != "GamePanel") continue;      // a full-screen screen background: it blocks what is behind
                g.raycastTarget = false;
                turnedOff++;
            }
        Debug.Log("ARCADE raycasts turned off: " + turnedOff);
    }

    static void Save(UnityEngine.SceneManagement.Scene scene)
    {
        // Scene instances can carry stale size overrides from earlier skins: re-apply the handle rect.
        foreach (var root in scene.GetRootGameObjects())
            foreach (var sl in root.GetComponentsInChildren<Slider>(true))
                if (sl.handleRect != null)
                {
                    var hr = sl.handleRect;
                    hr.anchorMin = new Vector2(hr.anchorMin.x, 0f);
                    hr.anchorMax = new Vector2(hr.anchorMax.x, 1f);
                    hr.sizeDelta = new Vector2(60, 60f - ((RectTransform)hr.parent).rect.height);
                    hr.anchoredPosition = new Vector2(0, 0);
                    Debug.Log("ARCADE handle " + hr.name + " size=" + hr.rect.size + " scale=" + hr.localScale + " parent=" + ((RectTransform)hr.parent).rect.size + " comps=" + string.Join(",", System.Array.ConvertAll(hr.GetComponents<Component>(), c => c.GetType().Name)));
                }
        FixPalette(scene);
        // The arcade look has no drop shadows: a stray one doubles a disc into an oval.
        foreach (var root in scene.GetRootGameObjects())
            foreach (var sh in root.GetComponentsInChildren<Shadow>(true))
                if (sh.GetType() == typeof(Shadow)) sh.enabled = false;
        TrimRaycasts(scene);
        // Compositions are designed on 1920x1080: Expand scales by the smaller side, so nothing is ever cropped
        // on ultra-wide or 4:3 screens (the extra room just shows the background).
        foreach (var root in scene.GetRootGameObjects())
            foreach (var cs in root.GetComponentsInChildren<CanvasScaler>(true))
                if (cs.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize) cs.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        // Edits made straight on prefab-instance components are only kept if recorded as overrides.
        foreach (var root in scene.GetRootGameObjects())
            foreach (var c in root.GetComponentsInChildren<Component>(true))
                if (c != null && !(c is Transform && !(c is RectTransform)) && PrefabUtility.IsPartOfPrefabInstance(c))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(c);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }
}
