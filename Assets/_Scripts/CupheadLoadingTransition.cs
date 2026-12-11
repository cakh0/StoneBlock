using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using TMPro;

public class CupheadLoadingTransition : MonoBehaviour, ISerializationCallbackReceiver
{
    public static CupheadLoadingTransition Instance { get; private set; }

    [Header("1. Kéo thả Scene Gameplay, Main Screen & Home vào đây")]
#if UNITY_EDITOR
    [Tooltip("Kéo trực tiếp file Scene MainGameplay vào đây")]
    public UnityEditor.SceneAsset gameplaySceneAsset;
#endif
    public string gameplaySceneName = "MainGameplay";
    [SerializeField, HideInInspector] private string gameplayScenePath = "";

#if UNITY_EDITOR
    [Tooltip("Kéo trực tiếp file Scene MainScene (màn START / chọn Stage & Booster) vào đây")]
    public UnityEditor.SceneAsset mainSceneAsset;
#endif
    public string mainSceneName = "MainScene";
    [SerializeField, HideInInspector] private string mainScenePath = "";

#if UNITY_EDITOR
    [Tooltip("Kéo trực tiếp file Scene HomeScene (màn hình tiêu đề mở đầu) vào đây")]
    public UnityEditor.SceneAsset homeSceneAsset;
#endif
    public string homeSceneName = "HomeScene";
    [SerializeField, HideInInspector] private string homeScenePath = "";

    [Header("2. Tự Custom nhân vật Loading (Chọn 1 trong 3 cách)")]
    [Tooltip("Cách 1: Kéo 1 ảnh Sprite nhân vật đồng hồ (tự động nhún kiểu Cuphead)")]
    public Sprite customCharacterSprite;

    [Tooltip("Cách 2: Kéo danh sách nhiều frame Sprite nếu muốn chạy hoạt ảnh từng khung hình")]
    public Sprite[] customAnimationFrames;
    [Range(1f, 60f)] public float animationFps = 12f;

    [Tooltip("Cách 3: Kéo UI Prefab nhân vật có Animator riêng (ưu tiên cao nhất nếu được gắn)")]
    public GameObject customCharacterPrefab;
    [Tooltip("Giữ nguyên kích thước gốc của Prefab thay vì ép theo Character Size")]
    public bool keepPrefabNativeSize = false;

    [Header("3. Kích thước, Vị trí & Hiệu ứng màn Loading")]
    [Tooltip("Kích thước khung hiển thị nhân vật ở góc dưới bên phải")]
    public Vector2 characterSize = new Vector2(220f, 260f);
    [Tooltip("Khoảng cách lề góc dưới bên phải (X: cách mép phải, Y: cách mép dưới)")]
    public Vector2 bottomRightMargin = new Vector2(85f, 65f);
    [Tooltip("Thời gian hiển thị tối thiểu của màn hình Loading (giây)")]
    [Range(0.5f, 6f)] public float minLoadingDuration = 2.0f;
    [Tooltip("Hiệu ứng hạt bụi phim cổ điển nhấp nháy trên nền đen")]
    public bool showFilmDustSpecks = true;
    [Tooltip("Hiển thị thêm dòng chữ LOADING... bên cạnh nhân vật")]
    public bool showLoadingText = false;
    public string loadingLabelText = "NOW LOADING...";

    [Header("4. Tự động bắt nút Home trong MainGameplay")]
    [Tooltip("Tự động gắn màn hình Loading cho mọi nút bấm Home khi đang trong trận")]
    public bool autoHookHomeButtonsInGameplay = true;
    [Tooltip("Tick chọn để nút Home trong trận đấu quay về MainScene (màn chọn Stage). Bỏ tick để quay về HomeScene.")]
    public bool homeButtonRoutesToMainScreen = true;

    public string ConfiguredGameplaySceneName => string.IsNullOrEmpty(gameplaySceneName) ? "MainGameplay" : gameplaySceneName;
    public string ConfiguredGameplayScenePath => gameplayScenePath;
    public string ConfiguredMainSceneName => string.IsNullOrEmpty(mainSceneName) ? "MainScene" : mainSceneName;
    public string ConfiguredMainScenePath => mainScenePath;
    public string ConfiguredHomeSceneName => string.IsNullOrEmpty(homeSceneName) ? "HomeScene" : homeSceneName;
    public string ConfiguredHomeScenePath => homeScenePath;

    private bool isTransitioning = false;
    private float hookScanTimer = 0f;
    private bool wasPausedLastFrame = false;

    private GameObject overlayRoot;
    private CanvasGroup overlayCanvasGroup;
    private RectTransform characterHolderRect;
    private Image characterImage;
    private readonly List<RectTransform> dustSpecks = new List<RectTransform>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoBootstrapIfNeeded()
    {
        if (Instance == null)
        {
            CupheadLoadingTransition existing = FindFirstObjectByType<CupheadLoadingTransition>();
            if (existing == null)
            {
                GameObject host = new GameObject("CupheadLoadingTransition_Host");
                host.AddComponent<CupheadLoadingTransition>();
            }
        }
    }

    public void OnBeforeSerialize()
    {
#if UNITY_EDITOR
        if (gameplaySceneAsset != null)
        {
            gameplaySceneName = gameplaySceneAsset.name;
            gameplayScenePath = UnityEditor.AssetDatabase.GetAssetPath(gameplaySceneAsset);
        }
        if (mainSceneAsset != null)
        {
            mainSceneName = mainSceneAsset.name;
            mainScenePath = UnityEditor.AssetDatabase.GetAssetPath(mainSceneAsset);
        }
        if (homeSceneAsset != null)
        {
            homeSceneName = homeSceneAsset.name;
            homeScenePath = UnityEditor.AssetDatabase.GetAssetPath(homeSceneAsset);
        }
#endif
    }

    public void OnAfterDeserialize() { }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (gameplaySceneAsset != null)
        {
            gameplaySceneName = gameplaySceneAsset.name;
            gameplayScenePath = UnityEditor.AssetDatabase.GetAssetPath(gameplaySceneAsset);
            EnsureSceneInBuildSettings(gameplayScenePath);
        }
        if (mainSceneAsset != null)
        {
            mainSceneName = mainSceneAsset.name;
            mainScenePath = UnityEditor.AssetDatabase.GetAssetPath(mainSceneAsset);
            EnsureSceneInBuildSettings(mainScenePath);
        }
        if (homeSceneAsset != null)
        {
            homeSceneName = homeSceneAsset.name;
            homeScenePath = UnityEditor.AssetDatabase.GetAssetPath(homeSceneAsset);
            EnsureSceneInBuildSettings(homeScenePath);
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
        if (Instance != null && Instance != this)
        {
            if ((Instance.customCharacterSprite == null && customCharacterSprite != null) ||
                (string.IsNullOrEmpty(Instance.mainScenePath) && !string.IsNullOrEmpty(mainScenePath)))
            {
                Instance.CopyConfigFrom(this);
            }
            Destroy(this);
            return;
        }

        if (GetComponent<HomeScreenController>() != null || GetComponents<Component>().Length > 2 || transform.parent != null)
        {
            GameObject dedicatedHost = new GameObject("CupheadLoadingTransition_Host");
            DontDestroyOnLoad(dedicatedHost);
            CupheadLoadingTransition clone = dedicatedHost.AddComponent<CupheadLoadingTransition>();
            clone.CopyConfigFrom(this);
            Destroy(this);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void CopyConfigFrom(CupheadLoadingTransition src)
    {
#if UNITY_EDITOR
        gameplaySceneAsset = src.gameplaySceneAsset;
        mainSceneAsset = src.mainSceneAsset;
        homeSceneAsset = src.homeSceneAsset;
#endif
        gameplaySceneName = src.gameplaySceneName;
        gameplayScenePath = src.gameplayScenePath;
        mainSceneName = src.mainSceneName;
        mainScenePath = src.mainScenePath;
        homeSceneName = src.homeSceneName;
        homeScenePath = src.homeScenePath;
        customCharacterSprite = src.customCharacterSprite;
        customAnimationFrames = src.customAnimationFrames;
        animationFps = src.animationFps;
        customCharacterPrefab = src.customCharacterPrefab;
        keepPrefabNativeSize = src.keepPrefabNativeSize;
        characterSize = src.characterSize;
        bottomRightMargin = src.bottomRightMargin;
        minLoadingDuration = src.minLoadingDuration;
        showFilmDustSpecks = src.showFilmDustSpecks;
        showLoadingText = src.showLoadingText;
        loadingLabelText = src.loadingLabelText;
        autoHookHomeButtonsInGameplay = src.autoHookHomeButtonsInGameplay;
        homeButtonRoutesToMainScreen = src.homeButtonRoutesToMainScreen;
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        BossProjectile.ResetSceneCache();
        wasPausedLastFrame = false;

        if (autoHookHomeButtonsInGameplay && IsGameplayScene(scene.name))
        {
            HookAllHomeButtonsInActiveScene();
        }
    }

    void Update()
    {
        if (isTransitioning || !autoHookHomeButtonsInGameplay) return;

        bool isPaused = Time.timeScale <= 0.01f;
        if (!isPaused)
        {
            wasPausedLastFrame = false;
            return;
        }

        if (!wasPausedLastFrame)
        {
            wasPausedLastFrame = true;
            hookScanTimer = 0f;
            if (IsGameplayScene(SceneManager.GetActiveScene().name))
            {
                HookAllHomeButtonsInActiveScene();
            }
            return;
        }

        hookScanTimer += Time.unscaledDeltaTime;
        if (hookScanTimer >= 0.75f)
        {
            hookScanTimer = 0f;
            if (IsGameplayScene(SceneManager.GetActiveScene().name))
            {
                HookAllHomeButtonsInActiveScene();
            }
        }
    }

    private bool IsGameplayScene(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName)) return false;
        return string.Equals(sceneName, ConfiguredGameplaySceneName, StringComparison.OrdinalIgnoreCase);
    }

    private void HookAllHomeButtonsInActiveScene()
    {
        Button[] allButtons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allButtons.Length; i++)
        {
            Button btn = allButtons[i];
            if (btn == null) continue;

            if (IsHomeButtonCandidate(btn.gameObject))
            {
                if (btn.GetComponent<CupheadHomeButtonProxy>() == null)
                {
                    btn.gameObject.AddComponent<CupheadHomeButtonProxy>();
                }
                btn.onClick.RemoveListener(ReturnFromGameplayToMenu);
                btn.onClick.AddListener(ReturnFromGameplayToMenu);
            }
        }
    }

    private static bool IsHomeButtonCandidate(GameObject go)
    {
        string objName = go.name.ToLower();
        if (objName.Contains("home") || objName.Contains("mainmenu") || objName.Contains("main_menu") || objName.Contains("exittotitle"))
            return true;

        TextMeshProUGUI tmp = go.GetComponentInChildren<TextMeshProUGUI>(true);
        if (tmp != null && !string.IsNullOrEmpty(tmp.text))
        {
            string label = tmp.text.Trim().ToLower();
            if (label == "home" || label == "main menu" || label == "exit to home" || label == "back to home")
                return true;
        }

        Text legacyText = go.GetComponentInChildren<Text>(true);
        if (legacyText != null && !string.IsNullOrEmpty(legacyText.text))
        {
            string label = legacyText.text.Trim().ToLower();
            if (label == "home" || label == "main menu" || label == "exit to home" || label == "back to home")
                return true;
        }

        return false;
    }

    public static void LoadScene(string targetSceneName, string targetScenePath = "", bool startGameplayFlowAfterLoad = false)
    {
        if (Instance == null)
        {
            GameObject host = new GameObject("CupheadLoadingTransition_Host");
            host.AddComponent<CupheadLoadingTransition>();
        }

        string resolvedName = !string.IsNullOrEmpty(targetSceneName)
            ? targetSceneName
            : Instance.ConfiguredGameplaySceneName;
        string resolvedPath = targetScenePath;

        if (string.IsNullOrEmpty(resolvedPath))
        {
            if (string.Equals(resolvedName, Instance.ConfiguredGameplaySceneName, StringComparison.OrdinalIgnoreCase))
                resolvedPath = Instance.gameplayScenePath;
            else if (string.Equals(resolvedName, Instance.ConfiguredMainSceneName, StringComparison.OrdinalIgnoreCase))
                resolvedPath = Instance.mainScenePath;
            else if (string.Equals(resolvedName, Instance.ConfiguredHomeSceneName, StringComparison.OrdinalIgnoreCase))
                resolvedPath = Instance.homeScenePath;
        }

        Instance.BeginTransition(resolvedName, resolvedPath, startGameplayFlowAfterLoad);
    }

    public static void RestartCurrentScene()
    {
        if (Instance == null)
        {
            GameObject host = new GameObject("CupheadLoadingTransition_Host");
            host.AddComponent<CupheadLoadingTransition>();
        }

        Instance.ReloadCurrentGameplayScene();
    }

    public static void LoadMain()
    {
        if (Instance == null)
        {
            GameObject host = new GameObject("CupheadLoadingTransition_Host");
            host.AddComponent<CupheadLoadingTransition>();
        }

        Instance.LoadMainScene();
    }

    public static void LoadHome()
    {
        if (Instance == null)
        {
            GameObject host = new GameObject("CupheadLoadingTransition_Host");
            host.AddComponent<CupheadLoadingTransition>();
        }

        Instance.LoadHomeScene();
    }

    public static void LoadFromGameplayHomeButton()
    {
        if (Instance == null)
        {
            GameObject host = new GameObject("CupheadLoadingTransition_Host");
            host.AddComponent<CupheadLoadingTransition>();
        }

        Instance.ReturnFromGameplayToMenu();
    }

    public void LoadGameplayScene()
    {
        BeginTransition(ConfiguredGameplaySceneName, gameplayScenePath, true);
    }

    public void LoadMainScene()
    {
        BeginTransition(ConfiguredMainSceneName, mainScenePath, false);
    }

    public void LoadHomeScene()
    {
        BeginTransition(ConfiguredHomeSceneName, homeScenePath, false);
    }

    public void ReturnFromGameplayToMenu()
    {
        if (homeButtonRoutesToMainScreen)
            LoadMainScene();
        else
            LoadHomeScene();
    }

    public void ReloadCurrentGameplayScene()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        string targetName = !string.IsNullOrEmpty(activeScene.name) ? activeScene.name : ConfiguredGameplaySceneName;
        string targetPath = !string.IsNullOrEmpty(activeScene.path) ? activeScene.path : gameplayScenePath;
        BeginTransition(targetName, targetPath, true);
    }

    public void BeginTransition(string targetSceneName, string targetScenePath, bool startGameplayFlowAfterLoad)
    {
        if (isTransitioning) return;
        isTransitioning = true;

        if (string.IsNullOrEmpty(targetScenePath))
        {
            if (string.Equals(targetSceneName, ConfiguredGameplaySceneName, StringComparison.OrdinalIgnoreCase))
                targetScenePath = gameplayScenePath;
            else if (string.Equals(targetSceneName, ConfiguredMainSceneName, StringComparison.OrdinalIgnoreCase))
                targetScenePath = mainScenePath;
            else if (string.Equals(targetSceneName, ConfiguredHomeSceneName, StringComparison.OrdinalIgnoreCase))
                targetScenePath = homeScenePath;
        }

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.StopAndReleaseEndAudio(true);
            GameFlowManager.Instance.StopBGMImmediate();
        }

        DestroyGameplayPersistentObjects();

        BuildOrRebuildOverlay();
        StartCoroutine(TransitionRoutine(targetSceneName, targetScenePath, startGameplayFlowAfterLoad));
    }

    private void DestroyGameplayPersistentObjects()
    {
        GameFlowManager[] flows = FindObjectsByType<GameFlowManager>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < flows.Length; i++)
        {
            if (flows[i] != null)
            {
                flows[i].StopAndReleaseEndAudio(true);
                flows[i].StopBGMImmediate();
                if (flows[i].transform.root.gameObject != gameObject)
                {
                    Destroy(flows[i].transform.root.gameObject);
                }
            }
        }

        Spawner[] spawners = FindObjectsByType<Spawner>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < spawners.Length; i++)
        {
            if (spawners[i] != null)
            {
                spawners[i].StopSpawning();
                if (spawners[i].transform.root.gameObject != gameObject)
                {
                    Destroy(spawners[i].transform.root.gameObject);
                }
            }
        }

        GameObject staleGm = GameObject.Find("GameManager");
        if (staleGm != null && staleGm != gameObject)
        {
            Destroy(staleGm);
        }

        Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allCanvases.Length; i++)
        {
            Canvas c = allCanvases[i];
            if (c == null || c.transform.root.gameObject == gameObject) continue;
            string rootName = c.transform.root.name.ToLower();
            if (rootName.Contains("cupheadsettings") || rootName.Contains("gamemanager"))
            {
                Destroy(c.transform.root.gameObject);
            }
        }
    }

    private void BuildOrRebuildOverlay()
    {
        if (overlayRoot != null)
        {
            Destroy(overlayRoot);
            overlayRoot = null;
        }

        overlayRoot = new GameObject("CupheadLoadingOverlayCanvas");
        overlayRoot.transform.SetParent(transform, false);

        Canvas canvas = overlayRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10000;

        CanvasScaler scaler = overlayRoot.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        overlayRoot.AddComponent<GraphicRaycaster>();

        overlayCanvasGroup = overlayRoot.AddComponent<CanvasGroup>();
        overlayCanvasGroup.alpha = 1f;
        overlayCanvasGroup.blocksRaycasts = true;

        GameObject bgObj = new GameObject("BlackBackdrop");
        bgObj.transform.SetParent(overlayRoot.transform, false);
        RectTransform bgRect = bgObj.AddComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;

        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = Color.black;
        bgImg.raycastTarget = true;

        dustSpecks.Clear();
        if (showFilmDustSpecks)
        {
            Sprite speckSprite = CreateSolidSprite(4, 4, Color.white);
            for (int i = 0; i < 16; i++)
            {
                GameObject speckObj = new GameObject($"FilmSpeck_{i}");
                speckObj.transform.SetParent(bgObj.transform, false);
                RectTransform sRect = speckObj.AddComponent<RectTransform>();
                sRect.anchorMin = new Vector2(0.5f, 0.5f);
                sRect.anchorMax = new Vector2(0.5f, 0.5f);
                float sz = UnityEngine.Random.Range(2f, 5f);
                sRect.sizeDelta = new Vector2(sz, sz);
                sRect.anchoredPosition = new Vector2(
                    UnityEngine.Random.Range(-1250f, 1250f),
                    UnityEngine.Random.Range(-540f, 540f)
                );

                Image sImg = speckObj.AddComponent<Image>();
                sImg.sprite = speckSprite;
                sImg.color = new Color(0.88f, 0.84f, 0.76f, UnityEngine.Random.Range(0.12f, 0.36f));
                sImg.raycastTarget = false;
                dustSpecks.Add(sRect);
            }
        }

        GameObject holderObj = new GameObject("CustomLoadingCharacterHolder");
        holderObj.transform.SetParent(bgObj.transform, false);
        characterHolderRect = holderObj.AddComponent<RectTransform>();
        characterHolderRect.anchorMin = new Vector2(1f, 0f);
        characterHolderRect.anchorMax = new Vector2(1f, 0f);
        characterHolderRect.pivot = new Vector2(0.5f, 0.5f);
        characterHolderRect.sizeDelta = characterSize;
        characterHolderRect.anchoredPosition = new Vector2(
            -(bottomRightMargin.x + characterSize.x * 0.5f),
            bottomRightMargin.y + characterSize.y * 0.5f
        );

        characterImage = null;

        if (customCharacterPrefab != null)
        {
            GameObject customInstance = Instantiate(customCharacterPrefab, holderObj.transform, false);
            RectTransform prefabRect = customInstance.GetComponent<RectTransform>();
            if (prefabRect != null)
            {
                prefabRect.anchorMin = new Vector2(0.5f, 0.5f);
                prefabRect.anchorMax = new Vector2(0.5f, 0.5f);
                prefabRect.anchoredPosition = Vector2.zero;
                if (!keepPrefabNativeSize)
                {
                    prefabRect.sizeDelta = characterSize;
                }
            }

            foreach (Graphic g in customInstance.GetComponentsInChildren<Graphic>(true))
            {
                g.raycastTarget = false;
            }
        }
        else
        {
            characterImage = holderObj.AddComponent<Image>();
            characterImage.preserveAspect = true;
            characterImage.raycastTarget = false;

            if (customAnimationFrames != null && customAnimationFrames.Length > 0 && customAnimationFrames[0] != null)
            {
                characterImage.sprite = customAnimationFrames[0];
            }
            else if (customCharacterSprite != null)
            {
                characterImage.sprite = customCharacterSprite;
            }
            else
            {
                characterImage.sprite = CreateFallbackHourglassSprite();
            }
        }

        if (showLoadingText)
        {
            GameObject textObj = new GameObject("LoadingLabel");
            textObj.transform.SetParent(bgObj.transform, false);
            RectTransform tRect = textObj.AddComponent<RectTransform>();
            tRect.anchorMin = new Vector2(1f, 0f);
            tRect.anchorMax = new Vector2(1f, 0f);
            tRect.pivot = new Vector2(1f, 0.5f);
            tRect.sizeDelta = new Vector2(420f, 60f);
            tRect.anchoredPosition = new Vector2(-(bottomRightMargin.x + characterSize.x + 24f), bottomRightMargin.y + 42f);

            TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
            tmp.text = loadingLabelText;
            tmp.fontSize = 36f;
            tmp.fontStyle = FontStyles.Bold | FontStyles.Italic;
            tmp.alignment = TextAlignmentOptions.Right;
            tmp.color = new Color(0.96f, 0.90f, 0.74f, 0.92f);
            tmp.raycastTarget = false;
        }
    }

    private IEnumerator TransitionRoutine(string targetSceneName, string targetScenePath, bool startGameplayFlowAfterLoad)
    {
        float elapsed = 0f;
        float frameTimer = 0f;
        int currentFrame = 0;
        float speckTimer = 0f;

        Vector2 baseHolderPos = characterHolderRect != null ? characterHolderRect.anchoredPosition : Vector2.zero;
        bool useCustomPrefab = customCharacterPrefab != null;
        bool hasMultiFrames = !useCustomPrefab && customAnimationFrames != null && customAnimationFrames.Length > 1;
        float targetFps = Mathf.Max(1f, animationFps);

        yield return null;

        AsyncOperation asyncLoad = (!string.IsNullOrEmpty(targetScenePath) && Application.CanStreamedLevelBeLoaded(targetScenePath))
            ? SceneManager.LoadSceneAsync(targetScenePath, LoadSceneMode.Single)
            : SceneManager.LoadSceneAsync(targetSceneName, LoadSceneMode.Single);

        if (asyncLoad != null)
        {
            asyncLoad.allowSceneActivation = false;
        }

        while (true)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt;

            if (showFilmDustSpecks && dustSpecks.Count > 0)
            {
                speckTimer += dt;
                if (speckTimer >= (1f / 24f))
                {
                    speckTimer = 0f;
                    for (int i = 0; i < dustSpecks.Count; i++)
                    {
                        if (dustSpecks[i] != null && UnityEngine.Random.value < 0.35f)
                        {
                            dustSpecks[i].anchoredPosition = new Vector2(
                                UnityEngine.Random.Range(-1250f, 1250f),
                                UnityEngine.Random.Range(-540f, 540f)
                            );
                        }
                    }
                }
            }

            if (!useCustomPrefab && characterHolderRect != null && characterImage != null)
            {
                if (hasMultiFrames)
                {
                    frameTimer += dt;
                    if (frameTimer >= (1f / targetFps))
                    {
                        frameTimer = 0f;
                        currentFrame = (currentFrame + 1) % customAnimationFrames.Length;
                        if (customAnimationFrames[currentFrame] != null)
                        {
                            characterImage.sprite = customAnimationFrames[currentFrame];
                        }
                    }
                }
                else
                {
                    float bounce = Mathf.Abs(Mathf.Sin(elapsed * 5.2f));
                    float squashX = 1f + (0.06f * (1f - bounce));
                    float stretchY = 1f - (0.06f * (1f - bounce));
                    float tilt = Mathf.Sin(elapsed * 2.6f) * 5.5f;

                    characterHolderRect.localScale = new Vector3(squashX, stretchY, 1f);
                    characterHolderRect.localRotation = Quaternion.Euler(0f, 0f, tilt);
                    characterHolderRect.anchoredPosition = baseHolderPos + new Vector2(0f, bounce * 14f);
                }
            }

            bool sceneReady = asyncLoad == null || asyncLoad.progress >= 0.9f;
            if (sceneReady && elapsed >= Mathf.Max(0.2f, minLoadingDuration))
            {
                break;
            }

            yield return null;
        }

        if (asyncLoad != null)
        {
            asyncLoad.allowSceneActivation = true;
            while (!asyncLoad.isDone)
            {
                yield return null;
            }
        }

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        yield return null;

        if (startGameplayFlowAfterLoad)
        {
            EnsureGameplayInitialized();
            yield return null;
        }
        else
        {
            EnsureMenuScreenInteractive();
            yield return null;
        }

        if (overlayCanvasGroup != null)
        {
            overlayCanvasGroup.blocksRaycasts = false;
            float fadeDuration = 0.25f;
            float fadeElapsed = 0f;
            while (fadeElapsed < fadeDuration)
            {
                fadeElapsed += Time.unscaledDeltaTime;
                overlayCanvasGroup.alpha = Mathf.Clamp01(1f - (fadeElapsed / fadeDuration));
                yield return null;
            }
        }

        if (overlayRoot != null)
        {
            Destroy(overlayRoot);
            overlayRoot = null;
        }

        isTransitioning = false;
    }

    private void EnsureMenuScreenInteractive()
    {
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        EventSystem[] eventSystems = FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (eventSystems.Length == 0)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
        }
        else
        {
            for (int i = 0; i < eventSystems.Length; i++)
            {
                if (eventSystems[i] != null)
                {
                    eventSystems[i].gameObject.SetActive(true);
                    eventSystems[i].enabled = true;
                }
            }
        }

        string activeScene = SceneManager.GetActiveScene().name;
        bool isMainScreen = string.Equals(activeScene, ConfiguredMainSceneName, StringComparison.OrdinalIgnoreCase);

        HomeScreenController homeCtrl = FindFirstObjectByType<HomeScreenController>(FindObjectsInactive.Include);
        if (homeCtrl != null)
        {
            homeCtrl.gameObject.SetActive(true);
            homeCtrl.enabled = true;
            homeCtrl.ResetInteractionState();
        }
        else if (!isMainScreen)
        {
            GameObject fallbackHome = new GameObject("HomeManager_Fallback");
            homeCtrl = fallbackHome.AddComponent<HomeScreenController>();
            homeCtrl.SetFallbackGameplayTarget(gameplaySceneName, gameplayScenePath);
            homeCtrl.useLoadingScreen = true;
            homeCtrl.ResetInteractionState();
        }
    }

    private void EnsureGameplayInitialized()
    {
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        GameFlowManager flow = GameFlowManager.Instance != null
            ? GameFlowManager.Instance
            : FindFirstObjectByType<GameFlowManager>();

        if (flow != null)
        {
            flow.gameObject.SetActive(true);
            flow.enabled = true;
            flow.PlayCommonBGM();
        }

        Spawner spawner = Spawner.Instance != null
            ? Spawner.Instance
            : FindFirstObjectByType<Spawner>();

        if (spawner != null)
        {
            spawner.gameObject.SetActive(true);
            spawner.enabled = true;
        }
    }

    private static Sprite CreateSolidSprite(int w, int h, Color color)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color[] pixels = new Color[w * h];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = color;
        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CreateFallbackHourglassSprite()
    {
        int w = 64;
        int h = 80;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;

        Color clear = new Color(0, 0, 0, 0);
        Color brass = new Color(0.68f, 0.56f, 0.24f, 1f);
        Color glass = new Color(0.75f, 0.85f, 0.88f, 0.45f);
        Color sand = new Color(0.95f, 0.86f, 0.62f, 1f);

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                tex.SetPixel(x, y, clear);
                if (x >= 16 && x <= 48 && ((y >= 10 && y <= 15) || (y >= 65 && y <= 70)))
                {
                    tex.SetPixel(x, y, brass);
                }
                else if (y > 15 && y < 65)
                {
                    float normY = Mathf.Abs((y - 40f) / 25f);
                    int halfSpan = Mathf.RoundToInt(Mathf.Lerp(3f, 14f, normY));
                    if (Mathf.Abs(x - 32) <= halfSpan)
                    {
                        tex.SetPixel(x, y, y < 34 ? sand : glass);
                    }
                }
            }
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 32f);
    }
}

public class CupheadHomeButtonProxy : MonoBehaviour, IPointerDownHandler, IPointerClickHandler
{
    private Button cachedButton;

    void Awake()
    {
        cachedButton = GetComponent<Button>();
    }

    void OnEnable()
    {
        RebindButton();
    }

    void LateUpdate()
    {
        RebindButton();
    }

    private void RebindButton()
    {
        if (cachedButton == null) cachedButton = GetComponent<Button>();
        if (cachedButton != null)
        {
            cachedButton.onClick.RemoveAllListeners();
            cachedButton.onClick.AddListener(TriggerHomeLoading);
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        RebindButton();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        TriggerHomeLoading();
    }

    private void TriggerHomeLoading()
    {
        CupheadLoadingTransition.LoadFromGameplayHomeButton();
    }
}