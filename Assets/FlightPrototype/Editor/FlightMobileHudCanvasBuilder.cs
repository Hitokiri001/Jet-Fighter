using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public static class FlightMobileHudCanvasBuilder
{
    const string ScenePath = "Assets/Scenes/SampleScene.unity";
    const string PrefabPath = "Assets/FlightPrototype/UI/MobileFlightControlsCanvas.prefab";
    const string CanvasName = "MobileFlightControlsCanvas";

    static readonly Color PanelFill = new Color(0.035f, 0.052f, 0.078f, 0.94f);
    static readonly Color ButtonFill = new Color(0.055f, 0.085f, 0.12f, 0.98f);
    static readonly Color ButtonEdge = new Color(0.20f, 0.30f, 0.39f, 0.90f);
    static readonly Color TextMain = new Color(0.89f, 0.94f, 0.98f, 1f);
    static readonly Color TextMuted = new Color(0.52f, 0.63f, 0.72f, 1f);
    static readonly Color Accent = new Color(0.30f, 0.86f, 0.89f, 1f);
    static readonly Color Warning = new Color(1f, 0.48f, 0.31f, 1f);
    static readonly Color TurnIconColor = new Color(0.80f, 0.89f, 0.97f, 1f);

    static Sprite uiSprite;
    static Sprite circleSprite;
    static Font uiFont;

    [InitializeOnLoadMethod]
    static void ScheduleCanvasRendererRepair()
    {
        EditorApplication.update += RepairSavedHudCanvasRenderers;
    }

    static void RepairSavedHudCanvasRenderers()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode)
            return;

        EditorApplication.update -= RepairSavedHudCanvasRenderers;
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) == null)
            return;

        GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            int repaired = 0;
            foreach (Graphic graphic in contents.GetComponentsInChildren<Graphic>(true))
            {
                if (graphic != null && graphic.GetComponent<CanvasRenderer>() == null)
                {
                    graphic.gameObject.AddComponent<CanvasRenderer>();
                    repaired++;
                }
            }

            // Saving also persists renderers Unity may have supplied automatically
            // for RequireComponent while loading the prefab contents.
            PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"Saved mobile HUD CanvasRenderer repair ({repaired} added explicitly).");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    [MenuItem("Jet Fighter/Rebuild Mobile Flight HUD")]
    public static void BuildAndApply()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        circleSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        if (circleSprite == null) circleSprite = uiSprite;
        uiFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/FlightPrototype/UI/Fonts/FlightHudFont.ttf");
        if (uiFont == null) throw new System.Exception("The HUD font asset could not be loaded.");

        GameObject oldCanvas = GameObject.Find(CanvasName);
        if (oldCanvas != null) Object.DestroyImmediate(oldCanvas);

        EnsureInputSystemEventSystem(scene);
        GameObject root = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        canvas.sortingOrder = 30;

        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 100f;

        AircraftMobileHud hud = root.AddComponent<AircraftMobileHud>();
        BuildFullScreenTouchSurface(root.GetComponent<RectTransform>());
        BuildStatusPanel(root.GetComponent<RectTransform>(), hud);
        BuildControls(root.GetComponent<RectTransform>(), hud);
        BuildSettings(root.GetComponent<RectTransform>(), hud);
        BuildProfiler(root.GetComponent<RectTransform>(), hud);
        hud.layoutItems = root.GetComponentsInChildren<AircraftHudLayoutItem>(true);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        if (prefab == null) throw new System.Exception("Could not save the mobile flight controls prefab.");
        Object.DestroyImmediate(root);

        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        AircraftFlightController aircraft = Object.FindObjectOfType<AircraftFlightController>();
        AircraftMobileHud sceneHud = instance.GetComponent<AircraftMobileHud>();
        if (sceneHud != null)
        {
            sceneHud.aircraft = aircraft;
            EditorUtility.SetDirty(sceneHud);
            PrefabUtility.RecordPrefabInstancePropertyModifications(sceneHud);
        }

        foreach (AircraftHudHoldButton hold in instance.GetComponentsInChildren<AircraftHudHoldButton>(true))
        {
            MobileFlightControl control = hold.gameObject.name.Contains("Throttle Up") ? MobileFlightControl.ThrottleUp
                : hold.gameObject.name.Contains("Throttle Down") ? MobileFlightControl.ThrottleDown
                : hold.gameObject.name.Contains("Turn Left") ? MobileFlightControl.TurnLeft
                : MobileFlightControl.TurnRight;
            hold.Bind(aircraft, control);
            EditorUtility.SetDirty(hold);
            PrefabUtility.RecordPrefabInstancePropertyModifications(hold);
        }

        AircraftScreenTouchInput screenInput = instance.GetComponentInChildren<AircraftScreenTouchInput>(true);
        if (screenInput != null)
        {
            screenInput.Bind(aircraft);
            EditorUtility.SetDirty(screenInput);
            PrefabUtility.RecordPrefabInstancePropertyModifications(screenInput);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Rebuilt and wired the mobile flight HUD with original vector controls, settings, and persistent layout editing.");
    }

    static void EnsureInputSystemEventSystem(Scene scene)
    {
        EventSystem eventSystem = Object.FindObjectOfType<EventSystem>();
        if (eventSystem == null)
        {
            GameObject go = new GameObject("Flight UI EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            SceneManager.MoveGameObjectToScene(go, scene);
            return;
        }

        StandaloneInputModule legacy = eventSystem.GetComponent<StandaloneInputModule>();
        if (legacy != null) Object.DestroyImmediate(legacy);
        if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
            eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
    }

    static void BuildStatusPanel(RectTransform canvas, AircraftMobileHud hud)
    {
        RectTransform panel = CreatePanel(canvas, "Flight Status Panel", new Vector2(34f, -30f),
            new Vector2(510f, 198f), PanelFill, ButtonEdge);

        hud.speedText = CreateText(panel, "Airspeed", "000 <size=16>m/s</size>", new Vector2(-128f, 66f), new Vector2(230f, 48f),
            31, TextMain, FontStyle.Bold, TextAnchor.MiddleLeft);
        hud.altitudeText = CreateText(panel, "Altitude", "ALT  0000 m", new Vector2(132f, 62f), new Vector2(215f, 32f),
            16, TextMain, FontStyle.Bold, TextAnchor.MiddleRight);
        hud.speedFill = CreateBar(panel, "Airspeed Bar", new Vector2(20f, -66f), new Vector2(470f, 10f), Accent);

        hud.throttleText = CreateText(panel, "Throttle", "THR  000%", new Vector2(-170f, 7f), new Vector2(132f, 28f),
            14, TextMain, FontStyle.Bold, TextAnchor.MiddleLeft);
        hud.engineStatusText = CreateText(panel, "Flight Status", "ENGINE OFF  •  PARKED", new Vector2(82f, 7f), new Vector2(326f, 28f),
            13, TextMuted, FontStyle.Bold, TextAnchor.MiddleRight);

        hud.healthText = CreateText(panel, "Hull Health", "HULL  100/100", new Vector2(-170f, -36f), new Vector2(150f, 28f),
            13, TextMain, FontStyle.Bold, TextAnchor.MiddleLeft);
        hud.healthFill = CreateBar(panel, "Hull Health Bar", new Vector2(155f, -136f), new Vector2(335f, 10f), new Color(0.30f, 0.82f, 0.53f, 1f));
        hud.sonicStatusText = CreateText(panel, "Sonic Boom Status", "SONIC  READY", new Vector2(-132f, -72f), new Vector2(220f, 24f),
            12, TextMuted, FontStyle.Bold, TextAnchor.MiddleLeft);
        hud.sonicCooldownFill = CreateBar(panel, "Sonic Recharge Bar", new Vector2(244f, -167f), new Vector2(246f, 7f), Warning);
        AddLayoutItem(panel, false);
    }

    static void BuildControls(RectTransform canvas, AircraftMobileHud hud)
    {
        CreateHoldButton(canvas, "Throttle Up Button", MobileFlightControl.ThrottleUp, AircraftHudIconKind.ThrottleUp,
            Accent, new Vector2(112f, 158f), new Vector2(116f, 116f));
        CreateHoldButton(canvas, "Throttle Down Button", MobileFlightControl.ThrottleDown, AircraftHudIconKind.ThrottleDown,
            Warning, new Vector2(112f, 34f), new Vector2(116f, 116f));
        CreateHoldButton(canvas, "Turn Left Button", MobileFlightControl.TurnLeft, AircraftHudIconKind.TurnLeft,
            TurnIconColor, new Vector2(240f, 34f), new Vector2(116f, 116f));
        CreateHoldButton(canvas, "Turn Right Button", MobileFlightControl.TurnRight, AircraftHudIconKind.TurnRight,
            TurnIconColor, new Vector2(368f, 34f), new Vector2(116f, 116f));

        RectTransform engineRect = CreateIconButton(canvas, "Engine Button", new Vector2(758f, 74f), new Vector2(116f, 116f),
            true, AircraftHudIconKind.Power, Accent, out hud.engineButton);
        AddLayoutItem(engineRect, true);

        RectTransform sonicRect = CreateIconButton(canvas, "Sonic Boom Button", new Vector2(888f, 74f), new Vector2(116f, 116f),
            true, AircraftHudIconKind.Boost, Warning, out hud.sonicBoomButton);
        AddLayoutItem(sonicRect, true);
    }

    static void BuildFullScreenTouchSurface(RectTransform canvas)
    {
        RectTransform surface = CreateRect(canvas, "Full Screen Touch Input", Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
        Image image = surface.gameObject.AddComponent<Image>();
        image.sprite = uiSprite;
        image.type = uiSprite == null ? Image.Type.Simple : Image.Type.Sliced;
        image.color = new Color(1f, 1f, 1f, 0f);
        image.raycastTarget = true;
        surface.gameObject.AddComponent<AircraftScreenTouchInput>();
    }

    static void BuildSettings(RectTransform canvas, AircraftMobileHud hud)
    {
        RectTransform settingsRect = CreateIconButton(canvas, "Settings Button", new Vector2(-38f, -36f), new Vector2(86f, 86f),
            true, AircraftHudIconKind.Settings, TurnIconColor, out hud.settingsButton, true);
        AddLayoutItem(settingsRect, true);

        RectTransform profilerButtonRect = CreateIconButton(canvas, "Mini Profiler Button", new Vector2(-138f, -36f),
            new Vector2(86f, 86f), false, AircraftHudIconKind.Profiler, Accent, out hud.profilerButton, true);
        AddLayoutItem(profilerButtonRect, true);

        RectTransform modal = CreateRect(canvas, "Settings Panel", Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
        Image backdrop = modal.gameObject.AddComponent<Image>();
        backdrop.sprite = uiSprite;
        backdrop.type = Image.Type.Sliced;
        backdrop.color = new Color(0.008f, 0.014f, 0.025f, 0.82f);
        backdrop.raycastTarget = true;

        RectTransform card = CreateRect(modal, "Settings Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(560f, 470f), new Vector2(0.5f, 0.5f));
        AddImage(card.gameObject, new Color(0.045f, 0.068f, 0.095f, 0.99f), ButtonEdge, 1f, false);
        CreateText(card, "Settings Title", "SETTINGS", new Vector2(0f, 177f), new Vector2(450f, 48f),
            28, TextMain, FontStyle.Bold, TextAnchor.MiddleCenter);
        CreateText(card, "Settings Subtitle", "Flight controls and display", new Vector2(0f, 139f), new Vector2(450f, 26f),
            14, TextMuted, FontStyle.Normal, TextAnchor.MiddleCenter);

        CreateSettingsAction(card, "Edit Layout Button", "EDIT CONTROL LAYOUT", new Vector2(0f, 70f), new Vector2(410f, 62f),
            ButtonFill, Accent, out hud.editLayoutButton, AircraftHudIconKind.Layout);
        CreateSettingsAction(card, "Reset Layout Button", "RESET LAYOUT", new Vector2(0f, -2f), new Vector2(410f, 56f),
            ButtonFill, ButtonEdge, out hud.resetLayoutButton, AircraftHudIconKind.Reset);
        CreateSettingsAction(card, "Resume Button", "RESUME FLIGHT", new Vector2(0f, -76f), new Vector2(410f, 56f),
            ButtonFill, ButtonEdge, out hud.resumeButton, AircraftHudIconKind.Resume);
        CreateSettingsAction(card, "Exit Button", "EXIT GAME", new Vector2(0f, -156f), new Vector2(410f, 56f),
            new Color(0.11f, 0.045f, 0.055f, 0.98f), Warning, out hud.exitButton, AircraftHudIconKind.Exit);

        hud.settingsPanel = modal.gameObject;
        hud.settingsPanel.SetActive(false);

        RectTransform toolbar = CreateRect(canvas, "Layout Edit Toolbar", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0f, -24f), new Vector2(560f, 72f), new Vector2(0.5f, 1f));
        AddImage(toolbar.gameObject, PanelFill, new Color(Accent.r, Accent.g, Accent.b, 0.86f), 1f, false);
        CreateText(toolbar, "Layout Instructions", "DRAG TO MOVE  •  DRAG CORNER TO RESIZE", new Vector2(-48f, 0f),
            new Vector2(400f, 40f), 14, TextMain, FontStyle.Bold, TextAnchor.MiddleCenter);
        CreateSettingsAction(toolbar, "Done Layout Button", "DONE", new Vector2(220f, 0f), new Vector2(94f, 52f),
            ButtonFill, Accent, out hud.layoutDoneButton, AircraftHudIconKind.Confirm);
        hud.layoutToolbar = toolbar.gameObject;
        hud.layoutToolbar.SetActive(false);
    }

    static void BuildProfiler(RectTransform canvas, AircraftMobileHud hud)
    {
        RectTransform panel = CreateRect(canvas, "Mini Profiler Overlay", new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-30f, -115f), new Vector2(550f, 390f), new Vector2(1f, 1f));
        AddImage(panel.gameObject, new Color(0.035f, 0.052f, 0.078f, 0.98f), ButtonEdge, 1f, false);
        CreateText(panel, "Mini Profiler Title", "MINI PROFILER", new Vector2(-45f, 162f), new Vector2(400f, 38f),
            22, TextMain, FontStyle.Bold, TextAnchor.MiddleCenter);
        CreateText(panel, "Mini Profiler Note", "LIVE FRAME AND MEMORY TELEMETRY", new Vector2(-20f, 130f), new Vector2(430f, 24f),
            11, TextMuted, FontStyle.Bold, TextAnchor.MiddleCenter);

        AircraftRuntimeProfiler profiler = panel.gameObject.AddComponent<AircraftRuntimeProfiler>();
        profiler.fpsText = CreateText(panel, "Profiler FPS", "FPS  --", new Vector2(-115f, 87f), new Vector2(250f, 28f),
            15, Accent, FontStyle.Bold, TextAnchor.MiddleLeft);
        profiler.frameTimeText = CreateText(panel, "Profiler Frame Time", "FRAME  -- ms", new Vector2(145f, 87f), new Vector2(250f, 28f),
            14, TextMain, FontStyle.Bold, TextAnchor.MiddleRight);
        profiler.cpuText = CreateText(panel, "Profiler CPU", "CPU MAIN  --", new Vector2(0f, 46f), new Vector2(460f, 28f),
            14, TextMain, FontStyle.Normal, TextAnchor.MiddleLeft);
        profiler.gpuText = CreateText(panel, "Profiler GPU", "GPU  N/A", new Vector2(0f, 10f), new Vector2(460f, 28f),
            14, TextMain, FontStyle.Normal, TextAnchor.MiddleLeft);
        profiler.memoryText = CreateText(panel, "Profiler Memory", "UNITY -- MB    MANAGED -- MB", new Vector2(0f, -34f), new Vector2(460f, 28f),
            13, TextMain, FontStyle.Normal, TextAnchor.MiddleLeft);
        profiler.graphicsMemoryText = CreateText(panel, "Profiler Graphics Memory", "GRAPHICS MEMORY N/A", new Vector2(0f, -70f), new Vector2(460f, 28f),
            13, TextMain, FontStyle.Normal, TextAnchor.MiddleLeft);
        profiler.bottleneckText = CreateText(panel, "Profiler Bottleneck", "BOTTLENECK  TIMING DATA UNAVAILABLE", new Vector2(0f, -122f), new Vector2(460f, 32f),
            13, Warning, FontStyle.Bold, TextAnchor.MiddleLeft);
        CreateText(panel, "Profiler Scope Note", "MEMORY TOTALS ARE SCENE-WIDE; USE UNITY PROFILER FOR ASSET ATTRIBUTION", new Vector2(0f, -168f), new Vector2(500f, 20f),
            9, TextMuted, FontStyle.Normal, TextAnchor.MiddleCenter);

        CreateSettingsAction(panel, "Close Mini Profiler Button", string.Empty, new Vector2(238f, 160f), new Vector2(48f, 42f),
            ButtonFill, ButtonEdge, out hud.profilerCloseButton, AircraftHudIconKind.Close);
        hud.profilerPanel = panel.gameObject;
        hud.profilerPanel.SetActive(false);
    }

    static void CreateSettingsAction(RectTransform parent, string name, string label, Vector2 position, Vector2 size,
        Color fill, Color edge, out Button button, AircraftHudIconKind? iconKind = null)
    {
        RectTransform rect = CreateRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            position, size, new Vector2(0.5f, 0.5f));
        AircraftHudButtonPlate plate = CreatePlate(rect.gameObject, fill, edge, false);
        button = rect.gameObject.AddComponent<Button>();
        ConfigureButton(button, plate, edge);

        if (iconKind.HasValue && string.IsNullOrEmpty(label))
            CreateVectorIcon(rect, name + " Icon", iconKind.Value, TextMain, new Vector2(0.18f, 0.12f), new Vector2(0.82f, 0.88f));
        else if (iconKind.HasValue)
        {
            CreateVectorIcon(rect, name + " Icon", iconKind.Value, TextMain, new Vector2(0.07f, 0.16f), new Vector2(0.22f, 0.84f));
            CreateAnchoredText(rect, name + " Label", label, new Vector2(0.25f, 0.12f), new Vector2(0.94f, 0.88f),
                16, TextMain, FontStyle.Bold, TextAnchor.MiddleCenter);
        }
        else
        {
            CreateText(rect, name + " Label", label, Vector2.zero, new Vector2(size.x - 28f, size.y - 12f),
                16, TextMain, FontStyle.Bold, TextAnchor.MiddleCenter);
        }
    }

    static void CreateHoldButton(RectTransform canvas, string name, MobileFlightControl control, AircraftHudIconKind iconKind,
        Color iconColor, Vector2 position, Vector2 size)
    {
        RectTransform rect = CreateIconButton(canvas, name, position, size, false, iconKind, iconColor, out Button button);
        AircraftHudHoldButton hold = rect.gameObject.AddComponent<AircraftHudHoldButton>();
        hold.Bind(null, control);
        AddLayoutItem(rect, true);
    }

    static RectTransform CreateIconButton(RectTransform canvas, string name, Vector2 position, Vector2 size, bool circular,
        AircraftHudIconKind iconKind, Color iconColor, out Button button, bool topRightAnchored = false)
    {
        Vector2 anchor = topRightAnchored ? Vector2.one : Vector2.zero;
        Vector2 pivot = topRightAnchored ? Vector2.one : new Vector2(0.5f, 0.5f);
        RectTransform rect = CreateRect(canvas, name, anchor, anchor, position, size, pivot);
        AircraftHudButtonPlate plate = CreatePlate(rect.gameObject, ButtonFill, ButtonEdge, circular);
        button = rect.gameObject.AddComponent<Button>();
        AircraftHudVectorIcon icon = CreateVectorIcon(rect, name + " Icon", iconKind, iconColor,
            new Vector2(0.19f, 0.19f), new Vector2(0.81f, 0.81f));
        ConfigureButton(button, icon, iconColor);
        return rect;
    }

    static AircraftHudButtonPlate CreatePlate(GameObject go, Color fill, Color edge, bool circular)
    {
        if (go.GetComponent<CanvasRenderer>() == null)
            go.AddComponent<CanvasRenderer>();
        AircraftHudButtonPlate plate = go.AddComponent<AircraftHudButtonPlate>();
        plate.SetStyle(fill, edge, circular);
        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = edge;
        outline.effectDistance = new Vector2(1f, -1f);
        outline.useGraphicAlpha = true;
        return plate;
    }

    static AircraftHudVectorIcon CreateVectorIcon(RectTransform parent, string name, AircraftHudIconKind iconKind,
        Color tint, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(AircraftHudVectorIcon));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        AircraftHudVectorIcon icon = go.GetComponent<AircraftHudVectorIcon>();
        icon.SetIcon(iconKind, tint);
        return icon;
    }

    static void ConfigureButton(Button button, Graphic graphic, Color accent)
    {
        button.targetGraphic = graphic;
        button.transition = Selectable.Transition.ColorTint;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.normalColor = graphic.color;
        colors.highlightedColor = Color.Lerp(graphic.color, Color.white, 0.18f);
        colors.pressedColor = new Color(Mathf.Lerp(accent.r, 1f, 0.34f), Mathf.Lerp(accent.g, 1f, 0.34f),
            Mathf.Lerp(accent.b, 1f, 0.34f), 1f);
        colors.selectedColor = graphic.color;
        colors.disabledColor = new Color(graphic.color.r, graphic.color.g, graphic.color.b, 0.42f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.07f;
        button.colors = colors;
    }

    static RectTransform CreatePanel(RectTransform parent, string name, Vector2 position, Vector2 size, Color fill, Color outline)
    {
        RectTransform rect = CreateRect(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), position, size, new Vector2(0f, 1f));
        AddImage(rect.gameObject, fill, outline, 1f, false);
        return rect;
    }

    static Image CreateBar(RectTransform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        RectTransform trackRect = CreateRect(parent, name, new Vector2(0f, 1f), new Vector2(0f, 1f), position, size, new Vector2(0f, 0.5f));
        Image track = AddImage(trackRect.gameObject, new Color(ButtonEdge.r, ButtonEdge.g, ButtonEdge.b, 0.30f),
            new Color(ButtonEdge.r, ButtonEdge.g, ButtonEdge.b, 0.24f), 0.5f, false);
        GameObject fillObject = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.SetParent(trackRect, false);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        Image fill = fillObject.GetComponent<Image>();
        fill.sprite = uiSprite;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 1f;
        fill.color = color;
        fill.raycastTarget = false;
        return fill;
    }

    static Image AddImage(GameObject go, Color fill, Color outline, float outlineWidth, bool circle)
    {
        Image image = go.AddComponent<Image>();
        image.sprite = circle ? circleSprite : uiSprite;
        image.type = Image.Type.Sliced;
        image.color = fill;
        image.raycastTarget = true;
        Outline edge = go.AddComponent<Outline>();
        edge.effectColor = outline;
        edge.effectDistance = new Vector2(outlineWidth, -outlineWidth);
        edge.useGraphicAlpha = true;
        return image;
    }

    static AircraftHudLayoutItem AddLayoutItem(RectTransform rect, bool preserveAspectRatio = false)
    {
        AircraftHudLayoutItem item = rect.gameObject.AddComponent<AircraftHudLayoutItem>();
        item.CaptureDefaultLayout();
        item.SetPreserveAspectRatio(preserveAspectRatio);

        GameObject handleObject = new GameObject("Layout Resize Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform handleRect = handleObject.GetComponent<RectTransform>();
        handleRect.SetParent(rect, false);
        handleRect.anchorMin = new Vector2(1f, 0f);
        handleRect.anchorMax = new Vector2(1f, 0f);
        handleRect.pivot = new Vector2(1f, 0f);
        handleRect.anchoredPosition = Vector2.zero;
        handleRect.sizeDelta = new Vector2(34f, 34f);
        Image handleImage = handleObject.GetComponent<Image>();
        handleImage.sprite = uiSprite;
        handleImage.type = Image.Type.Sliced;
        handleImage.color = Accent;
        handleImage.raycastTarget = true;
        AircraftHudResizeHandle resizeHandle = handleObject.AddComponent<AircraftHudResizeHandle>();
        resizeHandle.Bind(item);
        handleObject.SetActive(false);
        item.BindResizeHandle(handleObject);
        return item;
    }

    static RectTransform CreateRect(RectTransform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 position,
        Vector2 size, Vector2 pivot)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    static Text CreateText(RectTransform parent, string name, string content, Vector2 position, Vector2 size, int fontSize,
        Color color, FontStyle style, TextAnchor alignment)
    {
        RectTransform rect = CreateRect(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), position, size, new Vector2(0.5f, 0.5f));
        return ConfigureText(rect, content, fontSize, color, style, alignment);
    }

    static Text CreateAnchoredText(RectTransform parent, string name, string content, Vector2 anchorMin, Vector2 anchorMax,
        int fontSize, Color color, FontStyle style, TextAnchor alignment)
    {
        RectTransform rect = CreateRect(parent, name, anchorMin, anchorMax, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f));
        return ConfigureText(rect, content, fontSize, color, style, alignment);
    }

    static Text ConfigureText(RectTransform rect, string content, int fontSize, Color color, FontStyle style, TextAnchor alignment)
    {
        GameObject go = rect.gameObject;
        go.AddComponent<CanvasRenderer>();
        Text text = go.AddComponent<Text>();
        text.font = uiFont;
        text.text = content;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.color = color;
        text.alignment = alignment;
        text.supportRichText = true;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }
}
