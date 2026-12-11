using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif
using FMODUnity;
using FMOD.Studio;

public class HomeScreenController : MonoBehaviour, ISerializationCallbackReceiver
{
    public static bool IsStageBoosterSelectionOpen { get; private set; } = false;

    [Header("1. Kéo thả Scene màn chơi, Main Screen & Home vào đây")]
#if UNITY_EDITOR
    [Tooltip("Kéo trực tiếp file Scene MainGameplay vào đây")]
    public UnityEditor.SceneAsset gameplayScene;
    [Tooltip("Kéo trực tiếp file Scene MainScene (màn START / OPTIONS / EXIT) vào đây")]
    public UnityEditor.SceneAsset mainMenuScene;
    [Tooltip("Kéo trực tiếp file Scene HomeScene (màn hình tiêu đề mở đầu) vào đây")]
    public UnityEditor.SceneAsset titleHomeScene;
#endif
    [SerializeField, HideInInspector] private string gameplaySceneName = "MainGameplay";
    [SerializeField, HideInInspector] private string gameplayScenePath = "";
    [SerializeField, HideInInspector] private string mainMenuSceneName = "MainScene";
    [SerializeField, HideInInspector] private string mainMenuScenePath = "";
    [SerializeField] private string titleHomeSceneName = "HomeScene";
    [SerializeField, HideInInspector] private string titleHomeScenePath = "";

    [Header("2. Danh sách Level (Stage 1, 2, 3...)")]
    [Tooltip("Kéo các file BossData (Stage_01, Stage_02...) vào đây để chia Level")]
    public List<BossData> stageLevels = new List<BossData>();
    public bool showCupheadStageAndBoosterBar = true;
    public bool unlockAllStagesForTesting = false;

    [Header("3. Nhạc nền (BGM) (FMOD)")]
    public EventReference homeBgmEvent;
    [Range(0f, 1f)] public float homeBgmVolume = 1.0f;
    [Tooltip("Tự động nhân với mức âm lượng BGM đã lưu trong Settings")]
    public bool syncWithSavedBgmVolume = true;

    [Header("4. Chạm màn hình & Khóa ngang Mobile")]
    [Tooltip("Trên HomeScene: bấm phím bất kỳ hoặc chạm màn hình để vào MainScene")]
    public bool tapAnywhereToStart = true;
    [Tooltip("Tự động khóa màn hình xoay ngang trên Android/iOS")]
    public bool forceLandscapeOrientation = true;
    public Button startButton;

    [Header("5. Bật màn hình Loading khi chuyển cảnh")]
    public bool useLoadingScreen = true;

    private bool isStarting = false;
    private bool isTitleHomeScene = false;
    private bool isMainScreenScene = false;
    private bool hasCenterMenuController = false;
    private float enterSceneUnscaledTime = 0f;
    private float unpauseCooldownTimer = 0f;
    private float stageBoosterOpenedTime = -10f;
    private EventInstance homeBgmInstance;
    private readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>();

    // Runtime UI thẻ giấy cổ điển phong cách Settings (chỉ hiện khi bấm START ở MainScene)
    private GameObject stageBoosterCanvasRoot;
    private TextMeshProUGUI stageLabelTmp;
    private TextMeshProUGUI boosterLabelTmp;
    private TextMeshProUGUI playLabelTmp;
    private TextMeshProUGUI backLabelTmp;
    private TMP_FontAsset cachedSceneFont;
    private Sprite cachedParchmentSprite;
    private int selectedModalIndex = 0; // 0: Stage, 1: Booster, 2: PLAY, 3: BACK
    private readonly List<GameObject> hiddenMainMenuObjects = new List<GameObject>();

    // Bảng màu khớp chính xác với thẻ Settings ở ảnh 2
    private static readonly Color OuterCardCream = new Color(0.95f, 0.93f, 0.87f, 1f);
    private static readonly Color InnerBevelShadow = new Color(0.76f, 0.73f, 0.65f, 1f);
    private static readonly Color ParchmentBase = new Color(0.93f, 0.90f, 0.83f, 1f);
    private static readonly Color DarkInkRule = new Color(0.20f, 0.18f, 0.16f, 1f);
    private static readonly Color NormalInkText = new Color(0.23f, 0.21f, 0.19f, 1f);
    private static readonly Color SelectedCrimsonText = new Color(0.76f, 0.22f, 0.17f, 1f);
    private static readonly Color FooterInkText = new Color(0.29f, 0.27f, 0.24f, 0.95f);

    public void SetFallbackGameplayTarget(string sceneName, string scenePath)
    {
        if (!string.IsNullOrEmpty(sceneName)) gameplaySceneName = sceneName;
        if (!string.IsNullOrEmpty(scenePath)) gameplayScenePath = scenePath;
    }

    public void OnBeforeSerialize()
    {
#if UNITY_EDITOR
        if (gameplayScene != null)
        {
            gameplaySceneName = gameplayScene.name;
            gameplayScenePath = UnityEditor.AssetDatabase.GetAssetPath(gameplayScene);
        }
        if (mainMenuScene != null)
        {
            mainMenuSceneName = mainMenuScene.name;
            mainMenuScenePath = UnityEditor.AssetDatabase.GetAssetPath(mainMenuScene);
        }
        if (titleHomeScene != null)
        {
            titleHomeSceneName = titleHomeScene.name;
            titleHomeScenePath = UnityEditor.AssetDatabase.GetAssetPath(titleHomeScene);
        }
#endif
    }

    public void OnAfterDeserialize() { }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (gameplayScene != null)
        {
            gameplaySceneName = gameplayScene.name;
            gameplayScenePath = UnityEditor.AssetDatabase.GetAssetPath(gameplayScene);
            EnsureSceneInBuildSettings(gameplayScenePath);
        }
        if (mainMenuScene != null)
        {
            mainMenuSceneName = mainMenuScene.name;
            mainMenuScenePath = UnityEditor.AssetDatabase.GetAssetPath(mainMenuScene);
            EnsureSceneInBuildSettings(mainMenuScenePath);
        }
        if (titleHomeScene != null)
        {
            titleHomeSceneName = titleHomeScene.name;
            titleHomeScenePath = UnityEditor.AssetDatabase.GetAssetPath(titleHomeScene);
            EnsureSceneInBuildSettings(titleHomeScenePath);
        }
    }

    private static void EnsureSceneInBuildSettings(string scenePath)
    {
        if (string.IsNullOrEmpty(scenePath)) return;

        var scenes = new List<UnityEditor.EditorBuildSettingsScene>(UnityEditor.EditorBuildSettings.scenes);
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path == scenePath)
            {
                if (!scenes[i].enabled)
                {
                    scenes[i].enabled = true;
                    UnityEditor.EditorBuildSettings.scenes = scenes.ToArray();
                }
                return;
            }
        }

        scenes.Add(new UnityEditor.EditorBuildSettingsScene(scenePath, true));
        UnityEditor.EditorBuildSettings.scenes = scenes.ToArray();
    }
#endif

    void Awake()
    {
        IsStageBoosterSelectionOpen = false;
        if (forceLandscapeOrientation)
        {
            ApplyLandscapeLock();
        }
    }

    void Start()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        string targetGameplay = string.IsNullOrEmpty(gameplaySceneName) ? "MainGameplay" : gameplaySceneName;

        if (string.Equals(activeScene, targetGameplay, StringComparison.OrdinalIgnoreCase))
        {
            Destroy(this);
            return;
        }

        if (forceLandscapeOrientation)
        {
            ApplyLandscapeLock();
        }

        string targetMain = string.IsNullOrEmpty(mainMenuSceneName) ? "MainScene" : mainMenuSceneName;
        string targetHome = string.IsNullOrEmpty(titleHomeSceneName) ? "HomeScene" : titleHomeSceneName;

        isTitleHomeScene = string.Equals(activeScene, targetHome, StringComparison.OrdinalIgnoreCase);
        isMainScreenScene = string.Equals(activeScene, targetMain, StringComparison.OrdinalIgnoreCase);
        hasCenterMenuController = FindFirstObjectByType<MainSceneMenuController>() != null;

        LevelSessionState.RegisterStages(stageLevels);

        ResetInteractionState();
        StartHomeBGM();

        if (startButton != null)
        {
            startButton.onClick.RemoveAllListeners();
            startButton.onClick.AddListener(StartGame);
        }

        if (isMainScreenScene)
        {
            HookMainSceneButtons();
        }
    }

    private void HookMainSceneButtons()
    {
        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];
            if (btn == null) continue;

            string objName = btn.gameObject.name.Trim().ToLowerInvariant();
            TextMeshProUGUI tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            string label = tmp != null ? tmp.text.Trim().ToLowerInvariant() : "";

            if (objName == "start" || objName == "startbutton" || objName == "start_button" || label == "start")
            {
                startButton = btn;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(OnStartPressedOnMainScene);
            }
            else if (objName == "exit" || objName == "exitbutton" || objName == "exit_button" || objName == "quit" || label == "exit" || label == "quit")
            {
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(ReturnToTitleHomeScene);
            }
        }
    }

    public void ResetInteractionState()
    {
        isStarting = false;
        IsStageBoosterSelectionOpen = false;
        selectedModalIndex = 0;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;
        enterSceneUnscaledTime = Time.unscaledTime;
        unpauseCooldownTimer = 0f;
    }

    private void ApplyLandscapeLock()
    {
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.LandscapeLeft;
    }

    private TMP_FontAsset ResolveSceneFont()
    {
        if (cachedSceneFont != null) return cachedSceneFont;

        TextMeshProUGUI[] existingTmps = FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < existingTmps.Length; i++)
        {
            if (existingTmps[i] != null && existingTmps[i].font != null)
            {
                cachedSceneFont = existingTmps[i].font;
                return cachedSceneFont;
            }
        }
        return TMP_Settings.defaultFontAsset;
    }

    private Sprite GetVintageParchmentSprite()
    {
        if (cachedParchmentSprite != null) return cachedParchmentSprite;

        int w = 256;
        int h = 160;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float seedX = 13.7f;
        float seedY = 41.2f;

        for (int y = 0; y < h; y++)
        {
            float ny = (float)y / (h - 1);
            float edgeY = Mathf.Abs(ny - 0.5f) * 2f;

            for (int x = 0; x < w; x++)
            {
                float nx = (float)x / (w - 1);
                float edgeX = Mathf.Abs(nx - 0.5f) * 2f;

                float cloud = Mathf.PerlinNoise(nx * 4.5f + seedX, ny * 3.5f + seedY);
                float fineGrain = Mathf.PerlinNoise(nx * 28f + 5.1f, ny * 22f + 9.4f);
                float vignette = Mathf.Clamp01((edgeX * edgeX + edgeY * edgeY) * 0.22f);

                float shade = (cloud - 0.5f) * 0.055f + (fineGrain - 0.5f) * 0.025f - vignette * 0.045f;
                Color c = new Color(
                    Mathf.Clamp01(ParchmentBase.r + shade),
                    Mathf.Clamp01(ParchmentBase.g + shade * 0.95f),
                    Mathf.Clamp01(ParchmentBase.b + shade * 0.85f),
                    1f
                );
                tex.SetPixel(x, y, c);
            }
        }

        tex.Apply();
        cachedParchmentSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return cachedParchmentSprite;
    }

    public void OnStartPressedOnMainScene()
    {
        if (isStarting) return;

        if (!showCupheadStageAndBoosterBar)
        {
            LaunchGameplay();
            return;
        }

        OpenStageBoosterSelection();
    }

    public void OpenStageBoosterSelection()
    {
        if (isStarting) return;

        if (stageBoosterCanvasRoot == null)
        {
            BuildStageAndBoosterModalUI();
        }

        HideMainMenuButtonsForPrep();
        stageBoosterCanvasRoot.SetActive(true);
        stageBoosterCanvasRoot.transform.SetAsLastSibling();
        IsStageBoosterSelectionOpen = true;
        selectedModalIndex = 0;
        stageBoosterOpenedTime = Time.unscaledTime;
        RefreshSelectorLabels();
    }

    public void CloseStageBoosterSelection()
    {
        if (stageBoosterCanvasRoot != null)
        {
            stageBoosterCanvasRoot.SetActive(false);
        }

        IsStageBoosterSelectionOpen = false;
        RestoreMainMenuButtonsAfterPrep();
    }

    private void HideMainMenuButtonsForPrep()
    {
        hiddenMainMenuObjects.Clear();
        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button btn = buttons[i];
            if (btn == null) continue;
            if (stageBoosterCanvasRoot != null && btn.transform.IsChildOf(stageBoosterCanvasRoot.transform)) continue;

            string objName = btn.gameObject.name.Trim().ToLowerInvariant();
            TextMeshProUGUI tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            string label = tmp != null ? tmp.text.Trim().ToLowerInvariant() : "";

            if (objName.Contains("start") || objName.Contains("option") || objName.Contains("exit") ||
                label == "start" || label == "options" || label == "exit")
            {
                if (btn.gameObject.activeSelf)
                {
                    btn.gameObject.SetActive(false);
                    hiddenMainMenuObjects.Add(btn.gameObject);
                }
            }
        }
    }

    private void RestoreMainMenuButtonsAfterPrep()
    {
        for (int i = 0; i < hiddenMainMenuObjects.Count; i++)
        {
            if (hiddenMainMenuObjects[i] != null)
            {
                hiddenMainMenuObjects[i].SetActive(true);
            }
        }
        hiddenMainMenuObjects.Clear();
    }

    private void BuildStageAndBoosterModalUI()
    {
        if (stageBoosterCanvasRoot != null) Destroy(stageBoosterCanvasRoot);

        stageBoosterCanvasRoot = new GameObject("CupheadStageBoosterCanvas");
        Canvas overlayCanvas = stageBoosterCanvasRoot.AddComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.sortingOrder = 80;

        CanvasScaler scaler = stageBoosterCanvasRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        stageBoosterCanvasRoot.AddComponent<GraphicRaycaster>();

        if (EventSystem.current == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esObj.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            esObj.AddComponent<StandaloneInputModule>();
#endif
        }

        // Lớp nền tối phía sau thẻ (giống ảnh 2)
        GameObject dimBg = new GameObject("DimBackdrop");
        dimBg.transform.SetParent(stageBoosterCanvasRoot.transform, false);
        RectTransform dimRect = dimBg.AddComponent<RectTransform>();
        dimRect.anchorMin = Vector2.zero;
        dimRect.anchorMax = Vector2.one;
        dimRect.offsetMin = Vector2.zero;
        dimRect.offsetMax = Vector2.zero;
        Image dimImg = dimBg.AddComponent<Image>();
        dimImg.color = new Color(0f, 0f, 0f, 0.72f);

        // Lớp 1: Khung kem ngoài cùng + bóng đổ mềm
        GameObject outerCard = new GameObject("VintageTitleCard");
        outerCard.transform.SetParent(stageBoosterCanvasRoot.transform, false);
        RectTransform outerRect = outerCard.AddComponent<RectTransform>();
        outerRect.anchorMin = new Vector2(0.5f, 0.5f);
        outerRect.anchorMax = new Vector2(0.5f, 0.5f);
        outerRect.pivot = new Vector2(0.5f, 0.5f);
        outerRect.sizeDelta = new Vector2(840f, 470f);
        outerRect.anchoredPosition = Vector2.zero;

        Image outerImg = outerCard.AddComponent<Image>();
        outerImg.color = OuterCardCream;

        Shadow cardGlow = outerCard.AddComponent<Shadow>();
        cardGlow.effectColor = new Color(0.95f, 0.92f, 0.84f, 0.22f);
        cardGlow.effectDistance = new Vector2(0f, 0f);

        // Lớp 2: Viền mực đen mảnh
        GameObject darkFrame = new GameObject("DarkInkFrame");
        darkFrame.transform.SetParent(outerCard.transform, false);
        RectTransform darkRect = darkFrame.AddComponent<RectTransform>();
        darkRect.anchorMin = Vector2.zero;
        darkRect.anchorMax = Vector2.one;
        darkRect.offsetMin = new Vector2(12f, 12f);
        darkRect.offsetMax = new Vector2(-12f, -12f);
        Image darkImg = darkFrame.AddComponent<Image>();
        darkImg.color = DarkInkRule;

        // Lớp 3: Viền bóng chìm bên trong
        GameObject innerBevel = new GameObject("InnerBevel");
        innerBevel.transform.SetParent(darkFrame.transform, false);
        RectTransform bevelRect = innerBevel.AddComponent<RectTransform>();
        bevelRect.anchorMin = Vector2.zero;
        bevelRect.anchorMax = Vector2.one;
        bevelRect.offsetMin = new Vector2(3f, 3f);
        bevelRect.offsetMax = new Vector2(-3f, -3f);
        Image bevelImg = innerBevel.AddComponent<Image>();
        bevelImg.color = InnerBevelShadow;

        // Lớp 4: Mặt giấy kem có vân cổ điển
        GameObject paperBody = new GameObject("ParchmentSurface");
        paperBody.transform.SetParent(innerBevel.transform, false);
        RectTransform paperRect = paperBody.AddComponent<RectTransform>();
        paperRect.anchorMin = Vector2.zero;
        paperRect.anchorMax = Vector2.one;
        paperRect.offsetMin = new Vector2(7f, 7f);
        paperRect.offsetMax = new Vector2(-7f, -7f);
        Image paperImg = paperBody.AddComponent<Image>();
        paperImg.sprite = GetVintageParchmentSprite();
        paperImg.color = Color.white;

        // Cụm các dòng chữ menu chính giữa (không đóng khung hộp nút)
        GameObject menuContainer = new GameObject("CleanMenuStack");
        menuContainer.transform.SetParent(paperBody.transform, false);
        RectTransform menuRect = menuContainer.AddComponent<RectTransform>();
        menuRect.anchorMin = new Vector2(0.06f, 0.16f);
        menuRect.anchorMax = new Vector2(0.94f, 0.92f);
        menuRect.offsetMin = Vector2.zero;
        menuRect.offsetMax = Vector2.zero;

        VerticalLayoutGroup vLayout = menuContainer.AddComponent<VerticalLayoutGroup>();
        vLayout.spacing = 12f;
        vLayout.childAlignment = TextAnchor.MiddleCenter;
        vLayout.childControlWidth = true;
        vLayout.childControlHeight = true;
        vLayout.childForceExpandWidth = true;
        vLayout.childForceExpandHeight = true;

        stageLabelTmp = CreateCleanMenuTextItem(menuContainer.transform, "StageOption", 0, CycleNextStageOrMode);
        boosterLabelTmp = CreateCleanMenuTextItem(menuContainer.transform, "BoosterOption", 1, CycleNextBooster);
        playLabelTmp = CreateCleanMenuTextItem(menuContainer.transform, "PlayOption", 2, LaunchGameplay);
        backLabelTmp = CreateCleanMenuTextItem(menuContainer.transform, "BackOption", 3, CloseStageBoosterSelection);

        // Đường kẻ ngang chân trang (giống ảnh 2)
        GameObject dividerObj = new GameObject("FooterDividerLine");
        dividerObj.transform.SetParent(paperBody.transform, false);
        RectTransform divRect = dividerObj.AddComponent<RectTransform>();
        divRect.anchorMin = new Vector2(0.02f, 0.115f);
        divRect.anchorMax = new Vector2(0.98f, 0.115f);
        divRect.sizeDelta = new Vector2(0f, 2f);
        divRect.anchoredPosition = Vector2.zero;
        Image divImg = dividerObj.AddComponent<Image>();
        divImg.color = new Color(0.32f, 0.29f, 0.25f, 0.85f);
        divImg.raycastTarget = false;

        // Dải chữ bản quyền cổ điển ở đáy thẻ (© 1954. | KAIJU INC., Stage Select | PRINTED IN U.S.A.)
        TMP_FontAsset font = ResolveSceneFont();
        CreateFooterLabel(paperBody.transform, "FooterLeft", "© 1954.", TextAlignmentOptions.BottomLeft, new Vector2(0.025f, 0.02f), new Vector2(0.33f, 0.105f), font);
        CreateFooterLabel(paperBody.transform, "FooterCenter", "KAIJU INC., Stage Select", TextAlignmentOptions.Bottom, new Vector2(0.30f, 0.02f), new Vector2(0.70f, 0.105f), font);
        CreateFooterLabel(paperBody.transform, "FooterRight", "PRINTED IN U.S.A.", TextAlignmentOptions.BottomRight, new Vector2(0.67f, 0.02f), new Vector2(0.975f, 0.105f), font);

        RefreshSelectorLabels();
    }

    private TextMeshProUGUI CreateCleanMenuTextItem(
        Transform parent,
        string itemName,
        int itemIndex,
        UnityEngine.Events.UnityAction onClickAction)
    {
        GameObject itemObj = new GameObject(itemName);
        itemObj.transform.SetParent(parent, false);

        // Image trong suốt để bắt vùng bấm chuột/chạm mượt trên toàn dòng
        Image hitArea = itemObj.AddComponent<Image>();
        hitArea.color = new Color(1f, 1f, 1f, 0f);

        Button btn = itemObj.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() =>
        {
            selectedModalIndex = itemIndex;
            onClickAction?.Invoke();
            RefreshSelectorLabels();
        });

        EventTrigger trigger = itemObj.AddComponent<EventTrigger>();
        EventTrigger.Entry hoverEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        hoverEntry.callback.AddListener(_ =>
        {
            if (selectedModalIndex != itemIndex)
            {
                selectedModalIndex = itemIndex;
                RefreshSelectorLabels();
            }
        });
        trigger.triggers.Add(hoverEntry);

        GameObject txtObj = new GameObject("Label");
        txtObj.transform.SetParent(itemObj.transform, false);
        RectTransform txtRect = txtObj.AddComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = new Vector2(16f, 2f);
        txtRect.offsetMax = new Vector2(-16f, -2f);

        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        TMP_FontAsset font = ResolveSceneFont();
        if (font != null) tmp.font = font;

        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = 3f;
        tmp.enableAutoSizing = true;
        tmp.fontSizeMin = 20f;
        tmp.fontSizeMax = 34f;
        tmp.color = NormalInkText;
        tmp.raycastTarget = false;

        return tmp;
    }

    private void CreateFooterLabel(
        Transform parent,
        string objName,
        string content,
        TextAlignmentOptions align,
        Vector2 anchorMin,
        Vector2 anchorMax,
        TMP_FontAsset font)
    {
        GameObject obj = new GameObject(objName);
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = content;
        tmp.fontSize = 14.5f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = 1f;
        tmp.alignment = align;
        tmp.color = FooterInkText;
        tmp.raycastTarget = false;
    }

    public void CycleNextStageOrMode()
    {
        int totalStages = LevelSessionState.RegisteredStages.Count;
        if (totalStages == 0)
        {
            LevelSessionState.IsStageMode = false;
            RefreshSelectorLabels();
            return;
        }

        if (!LevelSessionState.IsStageMode)
        {
            LevelSessionState.IsStageMode = true;
            LevelSessionState.SelectedStageIndex = 0;
        }
        else
        {
            int next = LevelSessionState.SelectedStageIndex + 1;
            if (next < totalStages && LevelSessionState.IsStageUnlocked(next, unlockAllStagesForTesting))
            {
                LevelSessionState.SelectedStageIndex = next;
            }
            else
            {
                LevelSessionState.IsStageMode = false;
            }
        }

        RefreshSelectorLabels();
    }

    public void CyclePreviousStageOrMode()
    {
        int totalStages = LevelSessionState.RegisteredStages.Count;
        if (totalStages == 0)
        {
            LevelSessionState.IsStageMode = false;
            RefreshSelectorLabels();
            return;
        }

        if (!LevelSessionState.IsStageMode)
        {
            LevelSessionState.IsStageMode = true;
            int lastUnlocked = 0;
            for (int i = totalStages - 1; i >= 0; i--)
            {
                if (LevelSessionState.IsStageUnlocked(i, unlockAllStagesForTesting))
                {
                    lastUnlocked = i;
                    break;
                }
            }
            LevelSessionState.SelectedStageIndex = lastUnlocked;
        }
        else
        {
            int prev = LevelSessionState.SelectedStageIndex - 1;
            if (prev >= 0)
            {
                LevelSessionState.SelectedStageIndex = prev;
            }
            else
            {
                LevelSessionState.IsStageMode = false;
            }
        }

        RefreshSelectorLabels();
    }

    public void CycleNextBooster()
    {
        int next = ((int)LevelSessionState.EquippedBooster + 1) % 5;
        LevelSessionState.EquippedBooster = (CupheadBoosterType)next;
        RefreshSelectorLabels();
    }

    public void CyclePreviousBooster()
    {
        int prev = ((int)LevelSessionState.EquippedBooster + 4) % 5;
        LevelSessionState.EquippedBooster = (CupheadBoosterType)prev;
        RefreshSelectorLabels();
    }

    private void RefreshSelectorLabels()
    {
        string stageCoreText;
        if (LevelSessionState.RegisteredStages.Count == 0)
        {
            stageCoreText = "MODE: ENDLESS (NO STAGES)";
        }
        else if (LevelSessionState.IsStageMode && LevelSessionState.CurrentStageData != null)
        {
            int idx = LevelSessionState.SelectedStageIndex + 1;
            string title = LevelSessionState.CurrentStageData.levelTitle.ToUpperInvariant();
            stageCoreText = $"STAGE {idx}/{LevelSessionState.RegisteredStages.Count}: {title}";
        }
        else
        {
            stageCoreText = "MODE: ENDLESS ARCADE";
        }

        string boosterCoreText = $"BOOSTER: {LevelSessionState.GetBoosterDisplayName(LevelSessionState.EquippedBooster).ToUpperInvariant()}";

        if (stageLabelTmp != null)
        {
            stageLabelTmp.text = selectedModalIndex == 0 ? $"< {stageCoreText} >" : stageCoreText;
            stageLabelTmp.color = selectedModalIndex == 0 ? SelectedCrimsonText : NormalInkText;
        }

        if (boosterLabelTmp != null)
        {
            boosterLabelTmp.text = selectedModalIndex == 1 ? $"< {boosterCoreText} >" : boosterCoreText;
            boosterLabelTmp.color = selectedModalIndex == 1 ? SelectedCrimsonText : NormalInkText;
        }

        if (playLabelTmp != null)
        {
            playLabelTmp.text = "PLAY";
            playLabelTmp.color = selectedModalIndex == 2 ? SelectedCrimsonText : NormalInkText;
        }

        if (backLabelTmp != null)
        {
            backLabelTmp.text = "BACK";
            backLabelTmp.color = selectedModalIndex == 3 ? SelectedCrimsonText : NormalInkText;
        }
    }

    void Update()
    {
        if (isStarting) return;

        if (homeBgmInstance.isValid())
        {
            homeBgmInstance.setVolume(GetEffectiveHomeBgmVolume());
        }

        if (Time.timeScale <= 0.01f)
        {
            unpauseCooldownTimer = 0.15f;
            return;
        }

        if (unpauseCooldownTimer > 0f)
        {
            unpauseCooldownTimer -= Time.unscaledDeltaTime;
            return;
        }

        if (Time.unscaledTime - enterSceneUnscaledTime < 0.25f) return;

        // Màn hình đầu HomeScene -> bấm phím bất kỳ hoặc chạm để sang MainScene
        if (isTitleHomeScene)
        {
            if (CheckAnyKeyPressed() || (tapAnywhereToStart && CheckScreenTapOrClick()))
            {
                GoToMainMenuScene();
            }
            return;
        }

        // Điều hướng bàn phím trong thẻ giấy chọn Stage & Booster (giống Settings)
        if (isMainScreenScene && IsStageBoosterSelectionOpen)
        {
            if (Time.unscaledTime - stageBoosterOpenedTime < 0.2f) return;

            if (CheckEscapeKeyPressed())
            {
                CloseStageBoosterSelection();
                return;
            }

            if (CheckUpKeyPressed())
            {
                selectedModalIndex = (selectedModalIndex + 3) % 4;
                RefreshSelectorLabels();
                return;
            }

            if (CheckDownKeyPressed())
            {
                selectedModalIndex = (selectedModalIndex + 1) % 4;
                RefreshSelectorLabels();
                return;
            }

            if (CheckLeftKeyPressed())
            {
                if (selectedModalIndex == 0) CyclePreviousStageOrMode();
                else if (selectedModalIndex == 1) CyclePreviousBooster();
                return;
            }

            if (CheckRightKeyPressed())
            {
                if (selectedModalIndex == 0) CycleNextStageOrMode();
                else if (selectedModalIndex == 1) CycleNextBooster();
                return;
            }

            if (CheckConfirmKeyPressed())
            {
                if (selectedModalIndex == 0) CycleNextStageOrMode();
                else if (selectedModalIndex == 1) CycleNextBooster();
                else if (selectedModalIndex == 2) LaunchGameplay();
                else if (selectedModalIndex == 3) CloseStageBoosterSelection();
                return;
            }
            return;
        }

        if (hasCenterMenuController) return;

        if (CheckConfirmKeyPressed())
        {
            StartGame();
            return;
        }

        if (tapAnywhereToStart && CheckScreenTapOrClick())
        {
            StartGame();
        }
    }

    private bool CheckUpKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            (Keyboard.current.wKey.wasPressedThisFrame || Keyboard.current.upArrowKey.wasPressedThisFrame))
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow))
            return true;
#endif
        return false;
    }

    private bool CheckDownKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            (Keyboard.current.sKey.wasPressedThisFrame || Keyboard.current.downArrowKey.wasPressedThisFrame))
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            return true;
#endif
        return false;
    }

    private bool CheckLeftKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            (Keyboard.current.aKey.wasPressedThisFrame || Keyboard.current.leftArrowKey.wasPressedThisFrame))
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow))
            return true;
#endif
        return false;
    }

    private bool CheckRightKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            (Keyboard.current.dKey.wasPressedThisFrame || Keyboard.current.rightArrowKey.wasPressedThisFrame))
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow))
            return true;
#endif
        return false;
    }

    private bool CheckAnyKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame)
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.anyKeyDown && !Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1) && !Input.GetMouseButtonDown(2))
        {
            return true;
        }
#endif
        return false;
    }

    private bool CheckConfirmKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
        {
            return true;
        }
#endif
        return false;
    }

    private bool CheckEscapeKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            return true;
        }
#endif
        return false;
    }

    private bool CheckScreenTapOrClick()
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current != null)
        {
            var touches = Touchscreen.current.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                TouchControl touch = touches[i];
                if (touch.press.wasPressedThisFrame)
                {
                    return !IsPointerOverInteractiveUI(touch.position.ReadValue());
                }
            }
        }

        var activePointer = UnityEngine.InputSystem.Pointer.current;
        if (activePointer != null && activePointer.press.wasPressedThisFrame)
        {
            Vector2 pointerPos = activePointer.position.ReadValue();
            return !IsPointerOverInteractiveUI(pointerPos);
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        for (int i = 0; i < Input.touchCount; i++)
        {
            UnityEngine.Touch t = Input.GetTouch(i);
            if (t.phase == UnityEngine.TouchPhase.Began)
            {
                return !IsPointerOverInteractiveUI(t.position);
            }
        }

        if (Input.GetMouseButtonDown(0))
        {
            return !IsPointerOverInteractiveUI(Input.mousePosition);
        }
#endif
        return false;
    }

    private void StartHomeBGM()
    {
        if (homeBgmEvent.IsNull) return;

        StopHomeBGM();
        homeBgmInstance = RuntimeManager.CreateInstance(homeBgmEvent);
        if (homeBgmInstance.isValid())
        {
            homeBgmInstance.setVolume(GetEffectiveHomeBgmVolume());
            homeBgmInstance.start();
        }
    }

    private void StopHomeBGM()
    {
        if (homeBgmInstance.isValid())
        {
            homeBgmInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            homeBgmInstance.release();
            homeBgmInstance = default;
        }
    }

    private float GetEffectiveHomeBgmVolume()
    {
        float savedMult = 1f;
        if (syncWithSavedBgmVolume)
        {
            if (PlayerPrefs.HasKey("BGMVolume")) savedMult = PlayerPrefs.GetFloat("BGMVolume", 1f);
            else if (PlayerPrefs.HasKey("BgmVolume")) savedMult = PlayerPrefs.GetFloat("BgmVolume", 1f);
            else if (PlayerPrefs.HasKey("UserBgmVolume")) savedMult = PlayerPrefs.GetFloat("UserBgmVolume", 1f);
            else if (PlayerPrefs.HasKey("MusicVolume")) savedMult = PlayerPrefs.GetFloat("MusicVolume", 1f);
        }
        return Mathf.Clamp01(homeBgmVolume * savedMult);
    }

    private bool IsPointerOverInteractiveUI(Vector2 screenPosition)
    {
        if (EventSystem.current == null) return false;

        PointerEventData pointerData = new PointerEventData(EventSystem.current)
        {
            position = screenPosition
        };

        uiRaycastResults.Clear();
        EventSystem.current.RaycastAll(pointerData, uiRaycastResults);

        for (int i = 0; i < uiRaycastResults.Count; i++)
        {
            GameObject hitObj = uiRaycastResults[i].gameObject;
            if (hitObj == null || !hitObj.activeInHierarchy) continue;

            CanvasGroup cg = hitObj.GetComponentInParent<CanvasGroup>();
            if (cg != null && (!cg.blocksRaycasts || cg.alpha <= 0.05f))
                continue;

            Selectable interactive = hitObj.GetComponentInParent<Selectable>();
            if (interactive != null && interactive.IsActive() && interactive.IsInteractable())
            {
                return true;
            }
        }

        return false;
    }

    public void GoToMainMenuScene()
    {
        if (isStarting) return;
        isStarting = true;
        IsStageBoosterSelectionOpen = false;

        StopHomeBGM();
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        string targetMenu = string.IsNullOrEmpty(mainMenuSceneName) ? "MainScene" : mainMenuSceneName;
        string targetMenuPath = mainMenuScenePath;

        if (stageBoosterCanvasRoot != null) Destroy(stageBoosterCanvasRoot);
        Destroy(gameObject);

        if (useLoadingScreen)
        {
            CupheadLoadingTransition.LoadScene(targetMenu, targetMenuPath, false);
        }
        else
        {
            if (!string.IsNullOrEmpty(targetMenuPath) && Application.CanStreamedLevelBeLoaded(targetMenuPath))
                SceneManager.LoadScene(targetMenuPath, LoadSceneMode.Single);
            else
                SceneManager.LoadScene(targetMenu, LoadSceneMode.Single);
        }
    }

    public void ReturnToTitleHomeScene()
    {
        if (isStarting) return;
        isStarting = true;
        IsStageBoosterSelectionOpen = false;

        StopHomeBGM();
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        string targetHome = string.IsNullOrEmpty(titleHomeSceneName) ? "HomeScene" : titleHomeSceneName;
        string targetHomePath = titleHomeScenePath;

        if (stageBoosterCanvasRoot != null) Destroy(stageBoosterCanvasRoot);
        Destroy(gameObject);

        if (useLoadingScreen)
        {
            CupheadLoadingTransition.LoadScene(targetHome, targetHomePath, false);
        }
        else
        {
            if (!string.IsNullOrEmpty(targetHomePath) && Application.CanStreamedLevelBeLoaded(targetHomePath))
                SceneManager.LoadScene(targetHomePath, LoadSceneMode.Single);
            else
                SceneManager.LoadScene(targetHome, LoadSceneMode.Single);
        }
    }

    public void StartGame()
    {
        if (isTitleHomeScene)
        {
            GoToMainMenuScene();
            return;
        }

        if (isMainScreenScene && showCupheadStageAndBoosterBar && !IsStageBoosterSelectionOpen)
        {
            OpenStageBoosterSelection();
            return;
        }

        LaunchGameplay();
    }

    public void LaunchGameplay()
    {
        if (isStarting) return;
        isStarting = true;
        IsStageBoosterSelectionOpen = false;

        StopHomeBGM();
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        string targetToLoad = gameplaySceneName;
        string targetPath = gameplayScenePath;

        if (CupheadLoadingTransition.Instance != null)
        {
            if (!string.IsNullOrEmpty(CupheadLoadingTransition.Instance.ConfiguredGameplayScenePath))
            {
                targetPath = CupheadLoadingTransition.Instance.ConfiguredGameplayScenePath;
                targetToLoad = CupheadLoadingTransition.Instance.ConfiguredGameplaySceneName;
            }
            else if (string.IsNullOrEmpty(targetToLoad))
            {
                targetToLoad = CupheadLoadingTransition.Instance.ConfiguredGameplaySceneName;
            }
        }

        if (string.IsNullOrEmpty(targetToLoad))
        {
            targetToLoad = "MainGameplay";
        }

        if (stageBoosterCanvasRoot != null) Destroy(stageBoosterCanvasRoot);
        Destroy(gameObject);

        if (useLoadingScreen)
        {
            CupheadLoadingTransition.LoadScene(targetToLoad, targetPath, true);
        }
        else
        {
            if (!string.IsNullOrEmpty(targetPath) && Application.CanStreamedLevelBeLoaded(targetPath))
                SceneManager.LoadScene(targetPath, LoadSceneMode.Single);
            else
                SceneManager.LoadScene(targetToLoad, LoadSceneMode.Single);
        }
    }

    void OnDestroy()
    {
        IsStageBoosterSelectionOpen = false;
        StopHomeBGM();
        if (stageBoosterCanvasRoot != null) Destroy(stageBoosterCanvasRoot);
    }
}