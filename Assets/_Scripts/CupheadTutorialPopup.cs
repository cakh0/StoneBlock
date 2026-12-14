using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class CupheadTutorialPopup : MonoBehaviour
{
    public static CupheadTutorialPopup Instance { get; private set; }
    public static bool IsTutorialOpen { get; private set; }
    private static float lastClosedUnscaledTime = -10f;

    public static bool WasRecentlyClosed(float cooldownSeconds = 0.2f)
    {
        return (Time.unscaledTime - lastClosedUnscaledTime) <= cooldownSeconds;
    }

    public enum TutorialShowFrequency
    {
        OnceEverOnFirstMainScene, // Chỉ tự động hiện 1 lần duy nhất khi vào MainScene lần đầu (lưu PlayerPrefs)
        EveryTimeEnterMainScene   // Luôn hiện mỗi khi vào MainScene (tiện để test)
    }

    [Serializable]
    public class TutorialStepData
    {
        public string stepBadge = "STEP 1 / 4";
        public string stepTitle = "2-LANE RHYTHM CONTROLS";
        [Tooltip("(Tùy chọn) Kéo ảnh minh họa riêng cho bước này. Để trống sẽ dùng sơ đồ động kiểu Muse Dash!")]
        public Sprite customStepSprite;
        [TextArea(3, 5)]
        public string instructionText = "";
    }

    [Serializable]
    public class BossParryTutorialEntry
    {
        public string bossName = "KING PIGZILLA";
        public ScriptableObject bossDataAsset;
        public Sprite parryTutorialSprite;
        public Sprite bossPortraitSprite;
        public Sprite bossParryBulletSprite;
        public string customRibbonTitle = "";
        [TextArea(2, 4)]
        public string parryInstruction = "";
    }

    [Header("Cấu hình hiển thị ở MainScene (Kiểu Muse Dash 4 Bước)")]
    public TutorialShowFrequency showFrequency = TutorialShowFrequency.OnceEverOnFirstMainScene;
    public bool autoShowOnFirstMainScene = true;
    public string mainSceneName = "MainScene";
    public string gameplaySceneName = "MainGameplay";

    [Header("Nút mở lại Tutorial (Tùy chọn)")]
    public Button helpButton;

    [Header("Nội dung 4 Bước Hướng Dẫn (Muse Dash Style)")]
    public string mainRibbonTitle = "HOW TO PLAY";
    public List<TutorialStepData> tutorialSteps = new List<TutorialStepData>();

    [Header("Dữ liệu Sprite Boss (Dùng minh họa ở Bước 3)")]
    public bool flipAllBossSpritesX = true;
    public Sprite defaultBossParrySprite;
    public List<BossParryTutorialEntry> bossParryTutorials = new List<BossParryTutorialEntry>();

    [Header("Hiệu ứng Fade In / Fade Out")]
    public float fadeInDuration = 0.22f;
    public float fadeOutDuration = 0.16f;
    public bool useScalePop = true;
    public TMP_FontAsset customVintageFont;

    [Header("Bảng màu Cuphead 1930s Vintage")]
    public Color backdropDimColor = new Color(0.03f, 0.03f, 0.03f, 0.82f);
    public Color cardPaperColor = new Color(0.95f, 0.90f, 0.78f, 1f);
    public Color cardBorderColor = new Color(0.11f, 0.06f, 0.04f, 1f);
    public Color ribbonCrimsonColor = new Color(0.74f, 0.12f, 0.11f, 1f);
    public Color ribbonGoldColor = new Color(0.95f, 0.76f, 0.26f, 1f);
    public Color bodyTextColor = new Color(0.14f, 0.10f, 0.08f, 1f);

    private const string PREF_MAIN_TUTORIAL_SEEN = "Tutorial_Seen_MuseDash_4Step_v1";

    // UI References
    private Canvas targetCanvas;
    private GameObject overlayRoot;
    private Canvas overlayCanvas;
    private CanvasGroup overlayCanvasGroup;
    private GraphicRaycaster overlayRaycaster;
    private RectTransform shadowRect;
    private RectTransform cardRect;

    private TextMeshProUGUI ribbonTitleText;
    private TextMeshProUGUI subHeaderText;
    private TextMeshProUGUI descriptionText;
    private TextMeshProUGUI nextButtonText;
    private GameObject prevButtonObj;
    private Button prevButton;
    private Button nextButton;
    private Button skipButton;

    private readonly List<Image> stepDotImages = new List<Image>(4);
    private readonly List<TextMeshProUGUI> stepDotLabels = new List<TextMeshProUGUI>(4);

    private Image illustrationImage;

    // 4 khung sơ đồ động kiểu Muse Dash (tự động chạy khi không gán ảnh tĩnh)
    private GameObject[] stepDiagrams = new GameObject[4];
    private RectTransform step1AirNoteRect;
    private RectTransform step1GroundNoteRect;
    private RectTransform step2SweepMarkerRect;
    private TextMeshProUGUI step2JudgeBadgeText;
    private RectTransform step3ParryBulletRect;
    private Image step3BossImage;
    private Image step3BulletImage;

    private int currentStepIndex = 0;
    private bool isOpen = false;
    private bool isClosing = false;
    private bool pausedByTutorial = false;
    private Coroutine fadeCoroutine;
    private Coroutine delayedShowCoroutine;
    private Action onClosedCallback;
    private int initializedSceneHandle = -1;

    private static Sprite paperCardSprite;
    private static Sprite borderFrameSprite;
    private static Sprite circleBadgeSprite;

    public static CupheadTutorialPopup EnsureInstance()
    {
        if (Instance != null) return Instance;

        CupheadTutorialPopup existing = FindFirstObjectByType<CupheadTutorialPopup>(FindObjectsInactive.Include);
        if (existing != null)
        {
            Instance = existing;
            return Instance;
        }

        GameObject go = new GameObject("CupheadTutorialPopup");
        Instance = go.AddComponent<CupheadTutorialPopup>();
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        EnsureDefault4Steps();
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (delayedShowCoroutine != null)
        {
            StopCoroutine(delayedShowCoroutine);
            delayedShowCoroutine = null;
        }
        HideImmediate();
    }

    void Start()
    {
        InitializeForActiveScene(false);
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        InitializeForActiveScene(true);
    }

    private void InitializeForActiveScene(bool fromSceneLoaded)
    {
        int activeHandle = SceneManager.GetActiveScene().handle;
        if (!fromSceneLoaded && initializedSceneHandle == activeHandle && overlayRoot != null)
        {
            return;
        }
        initializedSceneHandle = activeHandle;

        if (delayedShowCoroutine != null)
        {
            StopCoroutine(delayedShowCoroutine);
            delayedShowCoroutine = null;
        }

        IsTutorialOpen = false;
        isOpen = false;
        isClosing = false;
        pausedByTutorial = false;

        EnsureDefault4Steps();
        ImportSceneBossesAtRuntime();
        BuildVintageTutorialUI();
        BindHelpButton();
        HideImmediate();

        TryAutoShowMainSceneTutorial();
    }

    private void EnsureDefault4Steps()
    {
        if (tutorialSteps != null && tutorialSteps.Count >= 4) return;

        tutorialSteps = new List<TutorialStepData>
        {
            new TutorialStepData
            {
                stepBadge = "STEP 1 / 4",
                stepTitle = "2-LANE RHYTHM CONTROLS",
                instructionText =
                    "Nhân vật tự động chạy trên 2 làn đường song song.\n" +
                    "• Làn Trên (AIR): Nhấn phím [F] hoặc chạm nửa TRÁI màn hình.\n" +
                    "• Làn Dưới (GROUND): Nhấn phím [J] hoặc chạm nửa PHẢI màn hình."
            },
            new TutorialStepData
            {
                stepBadge = "STEP 2 / 4",
                stepTitle = "TIMING JUDGMENT & COMBO",
                instructionText =
                    "Canh quái vật tiến đúng tâm vòng tròn HitZone bên trái để tấn công!\n" +
                    "• PERFECT: Đánh chuẩn nhịp, nhận điểm tối đa & tăng chuỗi COMBO.\n" +
                    "• GOOD / MISS: Lệch nhịp giảm điểm; để lọt quái sẽ bị mất máu!"
            },
            new TutorialStepData
            {
                stepBadge = "STEP 3 / 4",
                stepTitle = "BOSS FIGHT & PARRY COUNTER",
                instructionText =
                    "Khi chạm trán Kaiju Boss, hãy né đạn thường và săn đạn PARRY phát sáng!\n" +
                    "• Đợi đạn PARRY bay vào vòng HitZone rồi nhấn [F] hoặc [J] đúng làn\n" +
                    "  để phản đòn gây sát thương trực tiếp hạ gục Boss!"
            },
            new TutorialStepData
            {
                stepBadge = "STEP 4 / 4",
                stepTitle = "STAGES, BOOSTERS & OPTIONS",
                instructionText =
                    "• Bấm START ở Main Screen để chọn Stage Mode, Endless & trang bị Booster.\n" +
                    "• Bạn có thể mở lại hướng dẫn này bất cứ lúc nào trong\n" +
                    "  OPTIONS [ESC] → TUTORIAL."
            }
        };
    }

    private bool IsInMainScene()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        string targetMain = string.IsNullOrEmpty(mainSceneName) ? "MainScene" : mainSceneName;
        if (CupheadLoadingTransition.Instance != null && !string.IsNullOrEmpty(CupheadLoadingTransition.Instance.ConfiguredMainSceneName))
        {
            targetMain = CupheadLoadingTransition.Instance.ConfiguredMainSceneName;
        }
        return string.Equals(activeScene, targetMain, StringComparison.OrdinalIgnoreCase);
    }

    private void TryAutoShowMainSceneTutorial()
    {
        if (!autoShowOnFirstMainScene) return;
        if (!IsInMainScene()) return;

        if (showFrequency == TutorialShowFrequency.OnceEverOnFirstMainScene &&
            PlayerPrefs.GetInt(PREF_MAIN_TUTORIAL_SEEN, 0) == 1)
        {
            return;
        }

        if (delayedShowCoroutine != null)
        {
            StopCoroutine(delayedShowCoroutine);
        }
        delayedShowCoroutine = StartCoroutine(DelayedMainSceneTutorialRoutine());
    }

    private IEnumerator DelayedMainSceneTutorialRoutine()
    {
        yield return new WaitForSecondsRealtime(0.30f);
        delayedShowCoroutine = null;

        if (!IsInMainScene()) yield break;
        if (HomeScreenController.IsStageBoosterSelectionOpen) yield break;
        if (isOpen) yield break;

        ShowMuseDashTutorialInternal(false, null);
    }

    void Update()
    {
        if (!isOpen) return;

        // Tự động phục hồi nếu overlayRoot bị hủy hoặc tắt từ bên ngoài
        if (overlayRoot == null || !overlayRoot.activeInHierarchy)
        {
            HideImmediate();
            return;
        }

        AnimateActiveDiagram();

        if (isClosing) return;

        // SKIP bất cứ lúc nào bằng phím ESC
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            SkipTutorial();
            return;
        }

        // Quay lại bước trước bằng Mũi tên Trái hoặc A
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
        {
            GoToPreviousStep();
            return;
        }

        // Sang bước tiếp theo (hoặc hoàn tất ở bước cuối) bằng Mũi tên Phải / D / Space / Enter
        if (Input.GetKeyDown(KeyCode.RightArrow) ||
            Input.GetKeyDown(KeyCode.D) ||
            Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            GoToNextStepOrFinish();
        }
    }

    private void AnimateActiveDiagram()
    {
        float t = Time.unscaledTime;

        // Step 1: 2 nốt quái chạy lặp lại từ phải sang trái vào HitZone
        if (stepDiagrams[0] != null && stepDiagrams[0].activeSelf)
        {
            if (step1AirNoteRect != null)
            {
                float cycleAir = Mathf.Repeat(t * 0.72f, 1f);
                float xAir = Mathf.Lerp(260f, -210f, cycleAir);
                step1AirNoteRect.anchoredPosition = new Vector2(xAir, 46f);
                float pulse = Mathf.Abs(xAir - (-185f)) < 36f ? 1.25f : 1f;
                step1AirNoteRect.localScale = Vector3.Lerp(step1AirNoteRect.localScale, Vector3.one * pulse, Time.unscaledDeltaTime * 16f);
            }

            if (step1GroundNoteRect != null)
            {
                float cycleGround = Mathf.Repeat(t * 0.72f + 0.5f, 1f);
                float xGround = Mathf.Lerp(260f, -210f, cycleGround);
                step1GroundNoteRect.anchoredPosition = new Vector2(xGround, -46f);
                float pulse = Mathf.Abs(xGround - (-185f)) < 36f ? 1.25f : 1f;
                step1GroundNoteRect.localScale = Vector3.Lerp(step1GroundNoteRect.localScale, Vector3.one * pulse, Time.unscaledDeltaTime * 16f);
            }
        }

        // Step 2: Thanh nhịp chạy qua vùng GOOD -> PERFECT -> GOOD
        if (stepDiagrams[1] != null && stepDiagrams[1].activeSelf && step2SweepMarkerRect != null)
        {
            float wave = Mathf.Sin(t * 2.6f);
            float xPos = wave * 220f;
            step2SweepMarkerRect.anchoredPosition = new Vector2(xPos, 6f);

            if (step2JudgeBadgeText != null)
            {
                float absX = Mathf.Abs(xPos);
                if (absX < 48f)
                {
                    step2JudgeBadgeText.text = "PERFECT!   +100  •  COMBO UP!";
                    step2JudgeBadgeText.color = ribbonGoldColor;
                }
                else if (absX < 135f)
                {
                    step2JudgeBadgeText.text = "GOOD!   +50  •  KEEP RHYTHM";
                    step2JudgeBadgeText.color = new Color(0.45f, 0.92f, 0.55f, 1f);
                }
                else
                {
                    step2JudgeBadgeText.text = "MISS ZONE  —  WAIT FOR CENTER!";
                    step2JudgeBadgeText.color = new Color(0.95f, 0.42f, 0.42f, 1f);
                }
            }
        }

        // Step 3: Đạn Parry bay từ Boss sang HitZone
        if (stepDiagrams[2] != null && stepDiagrams[2].activeSelf)
        {
            ApplyBossSpriteFlip(step3BossImage);
            if (step3ParryBulletRect != null)
            {
                float cycle = Mathf.Repeat(t * 0.68f, 1f);
                float xBullet = Mathf.Lerp(155f, -210f, cycle);
                step3ParryBulletRect.anchoredPosition = new Vector2(xBullet, 8f);
                float pulse = 1f + Mathf.Sin(t * 10f) * 0.12f;
                step3ParryBulletRect.localScale = new Vector3(pulse, pulse, 1f);
            }
        }
    }

    private void ApplyBossSpriteFlip(Image targetImage)
    {
        if (targetImage == null) return;
        float scaleX = flipAllBossSpritesX ? -1f : 1f;
        Vector3 s = targetImage.rectTransform.localScale;
        targetImage.rectTransform.localScale = new Vector3(
            scaleX,
            Mathf.Abs(s.y) > 0.001f ? Mathf.Abs(s.y) : 1f,
            Mathf.Abs(s.z) > 0.001f ? Mathf.Abs(s.z) : 1f
        );
    }

    // =========================================================================
    // PUBLIC API (MỞ TỪ MAINSCENE / SETTINGS / GIỮ TƯƠNG THÍCH SCRIPT CŨ)
    // =========================================================================

    public static void OpenTutorialFromSettings(Action onClosed = null)
    {
        CupheadTutorialPopup inst = EnsureInstance();
        inst.ShowMuseDashTutorialInternal(true, onClosed);
    }

    public static void ShowGameplayTutorial(bool forceShow = false, Action onClosed = null)
    {
        if (Instance == null)
        {
            if (!forceShow)
            {
                onClosed?.Invoke();
                return;
            }
            EnsureInstance();
        }

        if (!forceShow && !Instance.IsInMainScene())
        {
            onClosed?.Invoke();
            return;
        }

        Instance.ShowMuseDashTutorialInternal(forceShow, onClosed);
    }

    // Gỡ bỏ hoàn toàn popup Tutorial theo từng Boss/Stage trong gameplay (giữ chữ ký để tương thích compile)
    public static void ShowBossParryTutorial(BossController bossCtrl, bool forceShow = false, Action onClosed = null)
    {
        onClosed?.Invoke();
    }

    public static void ShowBossParryTutorial(string bossName, bool forceShow = false, Action onClosed = null)
    {
        onClosed?.Invoke();
    }

    public static void ShowBossParryTutorial(ScriptableObject bossData, bool forceShow = false, Action onClosed = null)
    {
        onClosed?.Invoke();
    }

    private void ShowMuseDashTutorialInternal(bool forceShow, Action onClosed)
    {
        if (!forceShow &&
            showFrequency == TutorialShowFrequency.OnceEverOnFirstMainScene &&
            PlayerPrefs.GetInt(PREF_MAIN_TUTORIAL_SEEN, 0) == 1)
        {
            onClosed?.Invoke();
            return;
        }

        PlayerPrefs.SetInt(PREF_MAIN_TUTORIAL_SEEN, 1);
        PlayerPrefs.Save();

        EnsureDefault4Steps();
        if (overlayRoot == null) BuildVintageTutorialUI();

        currentStepIndex = 0;
        RefreshStepUI();
        OpenOverlayWithFade(onClosed);
    }

    public void GoToStep(int stepIndex)
    {
        if (tutorialSteps == null || tutorialSteps.Count == 0) return;
        currentStepIndex = Mathf.Clamp(stepIndex, 0, tutorialSteps.Count - 1);
        RefreshStepUI();
    }

    public void GoToPreviousStep()
    {
        if (currentStepIndex > 0)
        {
            currentStepIndex--;
            RefreshStepUI();
        }
    }

    public void GoToNextStepOrFinish()
    {
        if (tutorialSteps == null || tutorialSteps.Count == 0)
        {
            CloseTutorial();
            return;
        }

        if (currentStepIndex < tutorialSteps.Count - 1)
        {
            currentStepIndex++;
            RefreshStepUI();
        }
        else
        {
            CloseTutorial();
        }
    }

    public void SkipTutorial()
    {
        PlayerPrefs.SetInt(PREF_MAIN_TUTORIAL_SEEN, 1);
        PlayerPrefs.Save();
        CloseTutorial();
    }

    private void RefreshStepUI()
    {
        if (tutorialSteps == null || tutorialSteps.Count == 0) return;

        int total = tutorialSteps.Count;
        currentStepIndex = Mathf.Clamp(currentStepIndex, 0, total - 1);
        TutorialStepData step = tutorialSteps[currentStepIndex];

        if (ribbonTitleText != null)
            ribbonTitleText.text = string.IsNullOrWhiteSpace(mainRibbonTitle) ? "HOW TO PLAY" : mainRibbonTitle.ToUpperInvariant();

        string badge = string.IsNullOrWhiteSpace(step.stepBadge) ? $"STEP {currentStepIndex + 1} / {total}" : step.stepBadge.ToUpperInvariant();
        string title = string.IsNullOrWhiteSpace(step.stepTitle) ? "" : step.stepTitle.ToUpperInvariant();
        if (subHeaderText != null)
            subHeaderText.text = $"{badge}   •   {title}";

        if (descriptionText != null)
            descriptionText.text = step.instructionText;

        // Cập nhật 4 chấm chỉ báo bước
        for (int i = 0; i < stepDotImages.Count; i++)
        {
            bool active = (i == currentStepIndex);
            if (stepDotImages[i] != null)
                stepDotImages[i].color = active ? ribbonCrimsonColor : new Color(0.24f, 0.19f, 0.15f, 0.85f);
            if (i < stepDotLabels.Count && stepDotLabels[i] != null)
                stepDotLabels[i].color = active ? ribbonGoldColor : cardPaperColor;
        }

        // Hiển thị ảnh tĩnh (nếu có) hoặc khung sơ đồ Muse Dash tương ứng của bước hiện tại
        if (step.customStepSprite != null)
        {
            if (illustrationImage != null)
            {
                illustrationImage.gameObject.SetActive(true);
                illustrationImage.sprite = step.customStepSprite;
                illustrationImage.preserveAspect = true;
            }
            for (int i = 0; i < stepDiagrams.Length; i++)
            {
                if (stepDiagrams[i] != null) stepDiagrams[i].SetActive(false);
            }
        }
        else
        {
            if (illustrationImage != null) illustrationImage.gameObject.SetActive(false);
            for (int i = 0; i < stepDiagrams.Length; i++)
            {
                if (stepDiagrams[i] != null) stepDiagrams[i].SetActive(i == currentStepIndex);
            }
        }

        // Cập nhật nút PREV & NEXT / GOT IT!
        if (prevButtonObj != null)
            prevButtonObj.SetActive(currentStepIndex > 0);

        if (nextButtonText != null)
        {
            bool isLastStep = (currentStepIndex >= total - 1);
            nextButtonText.text = isLastStep ? "GOT IT!  [ENTER]" : "NEXT  [D / SPACE] ►";
        }
    }

    // =========================================================================
    // FADE IN / FADE OUT ANIMATION (ĐÃ FIX KẸT RAYCAST Ở LẦN MỞ/TẮT THỨ 2)
    // =========================================================================

    private void OpenOverlayWithFade(Action onClosed)
    {
        onClosedCallback = onClosed;

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        isClosing = false;
        isOpen = true;
        IsTutorialOpen = true;

        if (overlayRoot != null && !overlayRoot.activeSelf)
            overlayRoot.SetActive(true);

        if (overlayCanvas != null)
            overlayCanvas.enabled = true;

        if (overlayRaycaster != null)
            overlayRaycaster.enabled = true;

        if (overlayCanvasGroup != null)
        {
            overlayCanvasGroup.blocksRaycasts = true;
            overlayCanvasGroup.interactable = true;
        }

        if (overlayRoot != null)
            overlayRoot.transform.SetAsLastSibling();

        // Chỉ pause timeScale nếu đang ở MainGameplay; ở MainScene giữ timeScale = 1f để UI mượt mà
        if (!IsInMainScene() && Time.timeScale > 0f)
        {
            Time.timeScale = 0f;
            pausedByTutorial = true;
        }
        else
        {
            if (IsInMainScene() && Time.timeScale <= 0f)
                Time.timeScale = 1f;
            pausedByTutorial = false;
        }

        if (fadeInDuration > 0f && gameObject.activeInHierarchy)
        {
            fadeCoroutine = StartCoroutine(AnimateFade(true));
        }
        else
        {
            if (overlayCanvasGroup != null) overlayCanvasGroup.alpha = 1f;
            SetCardScale(1f);
        }
    }

    public void CloseTutorial()
    {
        if (!isOpen && !isClosing)
        {
            HideImmediate();
            return;
        }

        if (isClosing) return;

        lastClosedUnscaledTime = Time.unscaledTime;

        // Tắt chặn tia chạm ngay lập tức để không bao giờ nuốt click trên Main Screen
        if (overlayRaycaster != null)
            overlayRaycaster.enabled = false;

        if (overlayCanvasGroup != null)
        {
            overlayCanvasGroup.blocksRaycasts = false;
            overlayCanvasGroup.interactable = false;
        }

        if (fadeOutDuration <= 0f || !gameObject.activeInHierarchy || overlayRoot == null || !overlayRoot.activeInHierarchy)
        {
            HideImmediate();
            RestoreTimeScaleAfterClose();
            Action cb = onClosedCallback;
            onClosedCallback = null;
            cb?.Invoke();
            return;
        }

        isClosing = true;

        if (fadeCoroutine != null)
            StopCoroutine(fadeCoroutine);

        fadeCoroutine = StartCoroutine(AnimateFade(false));
    }

    private void RestoreTimeScaleAfterClose()
    {
        if (pausedByTutorial)
        {
            Time.timeScale = 1f;
            pausedByTutorial = false;
        }
        else if (IsInMainScene() && Time.timeScale <= 0f)
        {
            Time.timeScale = 1f;
        }
    }

    private void HideImmediate()
    {
        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }

        isClosing = false;
        isOpen = false;
        IsTutorialOpen = false;

        if (overlayCanvasGroup != null)
        {
            overlayCanvasGroup.alpha = 0f;
            overlayCanvasGroup.blocksRaycasts = false;
            overlayCanvasGroup.interactable = false;
        }
        if (overlayRaycaster != null) overlayRaycaster.enabled = false;
        if (overlayCanvas != null) overlayCanvas.enabled = false;

        // Quan trọng: SetActive(false) để backdropImg không rơi về parent Canvas và chặn click lần 2
        if (overlayRoot != null && overlayRoot.activeSelf)
        {
            overlayRoot.SetActive(false);
        }
    }

    private IEnumerator AnimateFade(bool fadeIn)
    {
        float duration = fadeIn ? Mathf.Max(0.01f, fadeInDuration) : Mathf.Max(0.01f, fadeOutDuration);
        float startAlpha = overlayCanvasGroup != null ? overlayCanvasGroup.alpha : (fadeIn ? 0f : 1f);
        float targetAlpha = fadeIn ? 1f : 0f;

        float startScale = fadeIn ? 0.93f : 1f;
        float targetScale = fadeIn ? 1f : 0.96f;

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float rawT = Mathf.Clamp01(elapsed / duration);
            float easedT = Mathf.SmoothStep(0f, 1f, rawT);

            if (overlayCanvasGroup != null)
                overlayCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, easedT);

            if (useScalePop)
                SetCardScale(Mathf.Lerp(startScale, targetScale, easedT));

            yield return null;
        }

        if (overlayCanvasGroup != null)
            overlayCanvasGroup.alpha = targetAlpha;

        if (useScalePop)
            SetCardScale(targetScale);

        fadeCoroutine = null;

        if (!fadeIn)
        {
            lastClosedUnscaledTime = Time.unscaledTime;
            HideImmediate();
            RestoreTimeScaleAfterClose();

            Action cb = onClosedCallback;
            onClosedCallback = null;
            cb?.Invoke();
        }
    }

    private void SetCardScale(float uniformScale)
    {
        Vector3 s = new Vector3(uniformScale, uniformScale, 1f);
        if (cardRect != null) cardRect.localScale = s;
        if (shadowRect != null) shadowRect.localScale = s;
    }

    // =========================================================================
    // DỰNG GIAO DIỆN THẺ CỔ ĐIỂN CUPHEAD 1930s + SƠ ĐỒ MUSE DASH 4 BƯỚC
    // =========================================================================

    private void BuildVintageTutorialUI()
    {
        targetCanvas = ResolveMainHudCanvas();
        if (targetCanvas == null)
        {
            GameObject canvasObj = new GameObject("Canvas");
            targetCanvas = canvasObj.AddComponent<Canvas>();
            targetCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObj.AddComponent<CanvasScaler>();
            canvasObj.AddComponent<GraphicRaycaster>();
        }

        if (customVintageFont == null)
        {
            TextMeshProUGUI existingTmp = targetCanvas.GetComponentInChildren<TextMeshProUGUI>(true);
            if (existingTmp != null) customVintageFont = existingTmp.font;
        }

        Transform oldOverlay = targetCanvas.transform.Find("VintageTutorialOverlay");
        if (oldOverlay != null)
        {
            oldOverlay.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(oldOverlay.gameObject);
            else DestroyImmediate(oldOverlay.gameObject);
        }

        overlayRoot = new GameObject("VintageTutorialOverlay");
        overlayRoot.transform.SetParent(targetCanvas.transform, false);
        RectTransform overlayRect = overlayRoot.AddComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        overlayCanvas = overlayRoot.AddComponent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = 115;

        overlayCanvasGroup = overlayRoot.AddComponent<CanvasGroup>();
        overlayCanvasGroup.alpha = 0f;
        overlayCanvasGroup.blocksRaycasts = false;
        overlayCanvasGroup.interactable = false;

        overlayRaycaster = overlayRoot.AddComponent<GraphicRaycaster>();

        Image backdropImg = overlayRoot.AddComponent<Image>();
        backdropImg.color = backdropDimColor;
        backdropImg.raycastTarget = true;

        Vector2 cardSize = new Vector2(920f, 595f);

        GameObject shadowPlate = new GameObject("CardShadowPlate");
        shadowPlate.transform.SetParent(overlayRoot.transform, false);
        shadowRect = shadowPlate.AddComponent<RectTransform>();
        shadowRect.anchorMin = new Vector2(0.5f, 0.5f);
        shadowRect.anchorMax = new Vector2(0.5f, 0.5f);
        shadowRect.sizeDelta = cardSize;
        shadowRect.anchoredPosition = new Vector2(12f, -14f);
        Image shadowImg = shadowPlate.AddComponent<Image>();
        shadowImg.color = new Color(0f, 0f, 0f, 0.68f);
        shadowImg.raycastTarget = false;

        GameObject cardObj = new GameObject("VintageTutorialCard");
        cardObj.transform.SetParent(overlayRoot.transform, false);
        cardRect = cardObj.AddComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = cardSize;
        cardRect.anchoredPosition = Vector2.zero;

        Image paperImg = cardObj.AddComponent<Image>();
        paperImg.sprite = GetPaperTextureSprite();
        paperImg.type = Image.Type.Simple;
        paperImg.color = cardPaperColor;
        paperImg.raycastTarget = false;

        GameObject borderObj = new GameObject("InnerCardBorder");
        borderObj.transform.SetParent(cardObj.transform, false);
        RectTransform borderRect = borderObj.AddComponent<RectTransform>();
        borderRect.anchorMin = Vector2.zero;
        borderRect.anchorMax = Vector2.one;
        borderRect.offsetMin = new Vector2(16f, 16f);
        borderRect.offsetMax = new Vector2(-16f, -16f);

        Image borderImg = borderObj.AddComponent<Image>();
        borderImg.sprite = GetBorderFrameSprite();
        borderImg.type = Image.Type.Sliced;
        borderImg.color = cardBorderColor;
        borderImg.raycastTarget = false;

        // Dải ruy-băng tiêu đề chính
        GameObject ribbonObj = new GameObject("HeaderRibbon");
        ribbonObj.transform.SetParent(cardObj.transform, false);
        RectTransform ribbonRect = ribbonObj.AddComponent<RectTransform>();
        ribbonRect.anchorMin = new Vector2(0.5f, 1f);
        ribbonRect.anchorMax = new Vector2(0.5f, 1f);
        ribbonRect.pivot = new Vector2(0.5f, 0.5f);
        ribbonRect.sizeDelta = new Vector2(540f, 60f);
        ribbonRect.anchoredPosition = new Vector2(0f, -14f);
        ribbonRect.localRotation = Quaternion.Euler(0f, 0f, -1.0f);

        Image ribbonBg = ribbonObj.AddComponent<Image>();
        ribbonBg.color = ribbonCrimsonColor;
        ribbonBg.raycastTarget = false;

        Outline ribbonOutline = ribbonObj.AddComponent<Outline>();
        ribbonOutline.effectColor = cardBorderColor;
        ribbonOutline.effectDistance = new Vector2(3f, -3f);

        ribbonTitleText = CreateVintageText("RibbonTitle", ribbonObj.transform, "HOW TO PLAY", 32f, ribbonGoldColor, FontStyles.Bold | FontStyles.Italic);
        ribbonTitleText.characterSpacing = 4f;
        RectTransform rTitleRect = ribbonTitleText.GetComponent<RectTransform>();
        rTitleRect.anchorMin = Vector2.zero;
        rTitleRect.anchorMax = Vector2.one;
        rTitleRect.offsetMin = new Vector2(16f, 4f);
        rTitleRect.offsetMax = new Vector2(-16f, -4f);

        // Nút SKIP [ESC] góc trên bên phải
        GameObject skipObj = new GameObject("SkipTutorialBtn");
        skipObj.transform.SetParent(cardObj.transform, false);
        RectTransform skipRect = skipObj.AddComponent<RectTransform>();
        skipRect.anchorMin = new Vector2(1f, 1f);
        skipRect.anchorMax = new Vector2(1f, 1f);
        skipRect.pivot = new Vector2(1f, 1f);
        skipRect.sizeDelta = new Vector2(148f, 38f);
        skipRect.anchoredPosition = new Vector2(-26f, -24f);

        Image skipBg = skipObj.AddComponent<Image>();
        skipBg.color = new Color(0.20f, 0.16f, 0.13f, 0.95f);
        skipBg.raycastTarget = true;

        Outline skipOutline = skipObj.AddComponent<Outline>();
        skipOutline.effectColor = cardBorderColor;
        skipOutline.effectDistance = new Vector2(2f, -2f);

        skipButton = skipObj.AddComponent<Button>();
        skipButton.onClick.AddListener(SkipTutorial);

        TextMeshProUGUI skipLbl = CreateVintageText("SkipLabel", skipObj.transform, "SKIP [ESC]", 17f, cardPaperColor, FontStyles.Bold);
        skipLbl.characterSpacing = 1.5f;
        RectTransform skipLblRect = skipLbl.GetComponent<RectTransform>();
        skipLblRect.anchorMin = Vector2.zero;
        skipLblRect.anchorMax = Vector2.one;
        skipLblRect.offsetMin = Vector2.zero;
        skipLblRect.offsetMax = Vector2.zero;

        // Thanh Step Dots (1 - 2 - 3 - 4) + SubHeader
        BuildStepDotsBar(cardObj.transform);

        subHeaderText = CreateVintageText("SubHeader", cardObj.transform, "STEP 1 / 4  •  2-LANE RHYTHM CONTROLS", 20f, ribbonCrimsonColor, FontStyles.Bold);
        subHeaderText.characterSpacing = 2f;
        RectTransform subRect = subHeaderText.GetComponent<RectTransform>();
        subRect.anchorMin = new Vector2(0.5f, 1f);
        subRect.anchorMax = new Vector2(0.5f, 1f);
        subRect.pivot = new Vector2(0.5f, 1f);
        subRect.sizeDelta = new Vector2(820f, 30f);
        subRect.anchoredPosition = new Vector2(0f, -86f);

        // Khung minh họa trung tâm
        GameObject frameObj = new GameObject("IllustrationFrame");
        frameObj.transform.SetParent(cardObj.transform, false);
        RectTransform frameRect = frameObj.AddComponent<RectTransform>();
        frameRect.anchorMin = new Vector2(0.5f, 1f);
        frameRect.anchorMax = new Vector2(0.5f, 1f);
        frameRect.pivot = new Vector2(0.5f, 1f);
        frameRect.sizeDelta = new Vector2(810f, 228f);
        frameRect.anchoredPosition = new Vector2(0f, -120f);

        Image frameBg = frameObj.AddComponent<Image>();
        frameBg.color = new Color(0.12f, 0.09f, 0.07f, 0.96f);
        frameBg.raycastTarget = false;

        Outline frameOutline = frameObj.AddComponent<Outline>();
        frameOutline.effectColor = cardBorderColor;
        frameOutline.effectDistance = new Vector2(3f, -3f);

        GameObject imgObj = new GameObject("CustomStepSpriteImage");
        imgObj.transform.SetParent(frameObj.transform, false);
        RectTransform imgRect = imgObj.AddComponent<RectTransform>();
        imgRect.anchorMin = Vector2.zero;
        imgRect.anchorMax = Vector2.one;
        imgRect.offsetMin = new Vector2(10f, 10f);
        imgRect.offsetMax = new Vector2(-10f, -10f);

        illustrationImage = imgObj.AddComponent<Image>();
        illustrationImage.preserveAspect = true;
        illustrationImage.raycastTarget = false;
        illustrationImage.gameObject.SetActive(false);

        BuildMuseDash4StepDiagrams(frameObj.transform);

        // Văn bản mô tả từng bước
        descriptionText = CreateVintageText("DescriptionText", cardObj.transform, "", 20.5f, bodyTextColor, FontStyles.Bold);
        descriptionText.textWrappingMode = TextWrappingModes.Normal;
        descriptionText.alignment = TextAlignmentOptions.Center;
        descriptionText.lineSpacing = 5f;
        RectTransform descRect = descriptionText.GetComponent<RectTransform>();
        descRect.anchorMin = new Vector2(0.5f, 0f);
        descRect.anchorMax = new Vector2(0.5f, 0f);
        descRect.pivot = new Vector2(0.5f, 0f);
        descRect.sizeDelta = new Vector2(810f, 122f);
        descRect.anchoredPosition = new Vector2(0f, 106f);

        // Cụm nút PREV & NEXT / GOT IT!
        BuildNavigationButtons(cardObj.transform);

        // Footer cổ điển
        TextMeshProUGUI footerTmp = CreateVintageText(
            "CardFooter",
            cardObj.transform,
            "© 1954,  KAIJU INC. FIELD MANUAL  —  PRINTED IN U.S.A.",
            12f,
            new Color(cardBorderColor.r, cardBorderColor.g, cardBorderColor.b, 0.78f),
            FontStyles.Bold
        );
        RectTransform fRect = footerTmp.GetComponent<RectTransform>();
        fRect.anchorMin = new Vector2(0.5f, 0f);
        fRect.anchorMax = new Vector2(0.5f, 0f);
        fRect.pivot = new Vector2(0.5f, 0f);
        fRect.sizeDelta = new Vector2(780f, 22f);
        fRect.anchoredPosition = new Vector2(0f, 18f);
    }

    private void BuildStepDotsBar(Transform cardParent)
    {
        stepDotImages.Clear();
        stepDotLabels.Clear();

        GameObject barObj = new GameObject("StepDotsBar");
        barObj.transform.SetParent(cardParent, false);
        RectTransform barRect = barObj.AddComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0.5f, 1f);
        barRect.anchorMax = new Vector2(0.5f, 1f);
        barRect.pivot = new Vector2(0.5f, 1f);
        barRect.sizeDelta = new Vector2(220f, 28f);
        barRect.anchoredPosition = new Vector2(0f, -52f);

        HorizontalLayoutGroup hlg = barObj.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        int count = tutorialSteps != null ? tutorialSteps.Count : 4;
        for (int i = 0; i < count; i++)
        {
            int capturedIdx = i;
            GameObject dotObj = new GameObject($"StepDot_{i + 1}");
            dotObj.transform.SetParent(barObj.transform, false);
            RectTransform dRect = dotObj.AddComponent<RectTransform>();
            dRect.sizeDelta = new Vector2(36f, 26f);

            Image dImg = dotObj.AddComponent<Image>();
            dImg.color = new Color(0.24f, 0.19f, 0.15f, 0.85f);
            dImg.raycastTarget = true;

            Outline dOutline = dotObj.AddComponent<Outline>();
            dOutline.effectColor = cardBorderColor;
            dOutline.effectDistance = new Vector2(1.5f, -1.5f);

            Button dBtn = dotObj.AddComponent<Button>();
            dBtn.onClick.AddListener(() => GoToStep(capturedIdx));

            TextMeshProUGUI dLbl = CreateVintageText("Num", dotObj.transform, (i + 1).ToString(), 15f, cardPaperColor, FontStyles.Bold);
            RectTransform lblRect = dLbl.GetComponent<RectTransform>();
            lblRect.anchorMin = Vector2.zero;
            lblRect.anchorMax = Vector2.one;
            lblRect.offsetMin = Vector2.zero;
            lblRect.offsetMax = Vector2.zero;

            stepDotImages.Add(dImg);
            stepDotLabels.Add(dLbl);
        }
    }

    private void BuildNavigationButtons(Transform cardParent)
    {
        // Nút PREV [A] bên trái
        prevButtonObj = new GameObject("PrevStepBtn");
        prevButtonObj.transform.SetParent(cardParent, false);
        RectTransform prevRect = prevButtonObj.AddComponent<RectTransform>();
        prevRect.anchorMin = new Vector2(0.5f, 0f);
        prevRect.anchorMax = new Vector2(0.5f, 0f);
        prevRect.pivot = new Vector2(0.5f, 0f);
        prevRect.sizeDelta = new Vector2(230f, 48f);
        prevRect.anchoredPosition = new Vector2(-235f, 46f);

        Image prevBg = prevButtonObj.AddComponent<Image>();
        prevBg.color = new Color(0.24f, 0.19f, 0.15f, 1f);
        prevBg.raycastTarget = true;

        Outline prevOutline = prevButtonObj.AddComponent<Outline>();
        prevOutline.effectColor = cardBorderColor;
        prevOutline.effectDistance = new Vector2(2.5f, -2.5f);

        prevButton = prevButtonObj.AddComponent<Button>();
        prevButton.onClick.AddListener(GoToPreviousStep);

        TextMeshProUGUI prevLbl = CreateVintageText("PrevLabel", prevButtonObj.transform, "◄ PREV  [A]", 21f, cardPaperColor, FontStyles.Bold);
        prevLbl.characterSpacing = 2f;
        RectTransform prevLblRect = prevLbl.GetComponent<RectTransform>();
        prevLblRect.anchorMin = Vector2.zero;
        prevLblRect.anchorMax = Vector2.one;
        prevLblRect.offsetMin = Vector2.zero;
        prevLblRect.offsetMax = Vector2.zero;

        // Nút NEXT / GOT IT! bên phải
        GameObject nextObj = new GameObject("NextStepBtn");
        nextObj.transform.SetParent(cardParent, false);
        RectTransform nextRect = nextObj.AddComponent<RectTransform>();
        nextRect.anchorMin = new Vector2(0.5f, 0f);
        nextRect.anchorMax = new Vector2(0.5f, 0f);
        nextRect.pivot = new Vector2(0.5f, 0f);
        nextRect.sizeDelta = new Vector2(360f, 48f);
        nextRect.anchoredPosition = new Vector2(115f, 46f);

        Image nextBg = nextObj.AddComponent<Image>();
        nextBg.color = ribbonCrimsonColor;
        nextBg.raycastTarget = true;

        Outline nextOutline = nextObj.AddComponent<Outline>();
        nextOutline.effectColor = cardBorderColor;
        nextOutline.effectDistance = new Vector2(2.5f, -2.5f);

        nextButton = nextObj.AddComponent<Button>();
        nextButton.onClick.AddListener(GoToNextStepOrFinish);

        nextButtonText = CreateVintageText("NextLabel", nextObj.transform, "NEXT  [D / SPACE] ►", 22f, ribbonGoldColor, FontStyles.Bold);
        nextButtonText.characterSpacing = 2f;
        RectTransform nextLblRect = nextButtonText.GetComponent<RectTransform>();
        nextLblRect.anchorMin = Vector2.zero;
        nextLblRect.anchorMax = Vector2.one;
        nextLblRect.offsetMin = Vector2.zero;
        nextLblRect.offsetMax = Vector2.zero;
    }

    private void BuildMuseDash4StepDiagrams(Transform frameParent)
    {
        for (int i = 0; i < 4; i++)
        {
            GameObject d = new GameObject($"StepDiagram_{i + 1}");
            d.transform.SetParent(frameParent, false);
            RectTransform r = d.AddComponent<RectTransform>();
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = new Vector2(18f, 12f);
            r.offsetMax = new Vector2(-18f, -12f);
            stepDiagrams[i] = d;
        }

        BuildStep1TwoLaneDiagram(stepDiagrams[0].transform);
        BuildStep2TimingDiagram(stepDiagrams[1].transform);
        BuildStep3BossParryDiagram(stepDiagrams[2].transform);
        BuildStep4ModesDiagram(stepDiagrams[3].transform);
    }

    private void BuildStep1TwoLaneDiagram(Transform parent)
    {
        CreateTrackLine(parent, 46f, new Color(0.35f, 0.80f, 1f, 0.35f));
        CreateTrackLine(parent, -46f, new Color(1f, 0.65f, 0.28f, 0.35f));

        TextMeshProUGUI airTag = CreateVintageText("AirTag", parent, "AIR LANE  [F] / LEFT TAP", 16f, new Color(0.45f, 0.86f, 1f, 1f), FontStyles.Bold);
        airTag.alignment = TextAlignmentOptions.Right;
        RectTransform airTagRect = airTag.GetComponent<RectTransform>();
        airTagRect.anchorMin = new Vector2(0.5f, 0.5f);
        airTagRect.anchorMax = new Vector2(0.5f, 0.5f);
        airTagRect.sizeDelta = new Vector2(320f, 26f);
        airTagRect.anchoredPosition = new Vector2(190f, 76f);

        TextMeshProUGUI groundTag = CreateVintageText("GroundTag", parent, "GROUND LANE  [J] / RIGHT TAP", 16f, new Color(1f, 0.72f, 0.34f, 1f), FontStyles.Bold);
        groundTag.alignment = TextAlignmentOptions.Right;
        RectTransform groundTagRect = groundTag.GetComponent<RectTransform>();
        groundTagRect.anchorMin = new Vector2(0.5f, 0.5f);
        groundTagRect.anchorMax = new Vector2(0.5f, 0.5f);
        groundTagRect.sizeDelta = new Vector2(340f, 26f);
        groundTagRect.anchoredPosition = new Vector2(180f, -76f);

        CreateHitZoneNode(parent, new Vector2(-185f, 46f), "HIT\n[F]", new Color(0.24f, 0.76f, 0.98f, 0.42f));
        CreateHitZoneNode(parent, new Vector2(-185f, -46f), "HIT\n[J]", new Color(0.96f, 0.52f, 0.22f, 0.42f));

        step1AirNoteRect = CreateMovingNoteNode(parent, new Vector2(140f, 46f), "AIR", new Color(0.32f, 0.85f, 1f, 1f));
        step1GroundNoteRect = CreateMovingNoteNode(parent, new Vector2(20f, -46f), "GND", new Color(1f, 0.65f, 0.24f, 1f));
    }

    private void BuildStep2TimingDiagram(Transform parent)
    {
        CreateZoneBlock(parent, 0f, 520f, 46f, new Color(0.85f, 0.24f, 0.24f, 0.35f), "MISS");
        CreateZoneBlock(parent, 0f, 270f, 54f, new Color(0.32f, 0.82f, 0.45f, 0.50f), "GOOD");
        CreateZoneBlock(parent, 0f, 96f, 64f, new Color(0.95f, 0.76f, 0.26f, 0.88f), "PERFECT!");

        GameObject markerObj = new GameObject("BeatSweepMarker");
        markerObj.transform.SetParent(parent, false);
        step2SweepMarkerRect = markerObj.AddComponent<RectTransform>();
        step2SweepMarkerRect.anchorMin = new Vector2(0.5f, 0.5f);
        step2SweepMarkerRect.anchorMax = new Vector2(0.5f, 0.5f);
        step2SweepMarkerRect.sizeDelta = new Vector2(14f, 86f);
        step2SweepMarkerRect.anchoredPosition = new Vector2(0f, 6f);
        Image mImg = markerObj.AddComponent<Image>();
        mImg.color = Color.white;
        mImg.raycastTarget = false;

        step2JudgeBadgeText = CreateVintageText("JudgeLiveText", parent, "PERFECT!   +100  •  COMBO UP!", 21f, ribbonGoldColor, FontStyles.Bold);
        RectTransform jRect = step2JudgeBadgeText.GetComponent<RectTransform>();
        jRect.anchorMin = new Vector2(0.5f, 0.5f);
        jRect.anchorMax = new Vector2(0.5f, 0.5f);
        jRect.sizeDelta = new Vector2(680f, 34f);
        jRect.anchoredPosition = new Vector2(0f, -68f);
    }

    private void BuildStep3BossParryDiagram(Transform parent)
    {
        CreateTrackLine(parent, 8f, new Color(1f, 0.42f, 0.78f, 0.35f));
        CreateHitZoneNode(parent, new Vector2(-210f, 8f), "PARRY\n[F] / [J]", new Color(1f, 0.35f, 0.72f, 0.45f));

        TextMeshProUGUI arrowTmp = CreateVintageText("ParryFlowArrow", parent, "◄── PARRY BULLET ──", 20f, new Color(1f, 0.55f, 0.85f, 1f), FontStyles.Bold);
        RectTransform aRect = arrowTmp.GetComponent<RectTransform>();
        aRect.anchorMin = new Vector2(0.5f, 0.5f);
        aRect.anchorMax = new Vector2(0.5f, 0.5f);
        aRect.sizeDelta = new Vector2(300f, 30f);
        aRect.anchoredPosition = new Vector2(-25f, 64f);

        GameObject bulletObj = new GameObject("ParryBulletDemo");
        bulletObj.transform.SetParent(parent, false);
        step3ParryBulletRect = bulletObj.AddComponent<RectTransform>();
        step3ParryBulletRect.anchorMin = new Vector2(0.5f, 0.5f);
        step3ParryBulletRect.anchorMax = new Vector2(0.5f, 0.5f);
        step3ParryBulletRect.sizeDelta = new Vector2(66f, 66f);
        step3ParryBulletRect.anchoredPosition = new Vector2(40f, 8f);

        step3BulletImage = bulletObj.AddComponent<Image>();
        step3BulletImage.raycastTarget = false;
        Sprite importedBullet = GetFirstImportedParryBulletSprite();
        if (importedBullet != null)
        {
            step3BulletImage.sprite = importedBullet;
            step3BulletImage.color = Color.white;
        }
        else
        {
            step3BulletImage.sprite = GetCircleBadgeSprite();
            step3BulletImage.color = new Color(1f, 0.32f, 0.72f, 1f);
        }
        step3BulletImage.preserveAspect = true;

        GameObject bossObj = new GameObject("BossDemoSprite");
        bossObj.transform.SetParent(parent, false);
        RectTransform bRect = bossObj.AddComponent<RectTransform>();
        bRect.anchorMin = new Vector2(0.5f, 0.5f);
        bRect.anchorMax = new Vector2(0.5f, 0.5f);
        bRect.sizeDelta = new Vector2(140f, 140f);
        bRect.anchoredPosition = new Vector2(245f, 8f);

        step3BossImage = bossObj.AddComponent<Image>();
        step3BossImage.raycastTarget = false;
        Sprite importedBoss = GetFirstImportedBossSprite();
        if (importedBoss != null)
        {
            step3BossImage.sprite = importedBoss;
            step3BossImage.color = Color.white;
            ApplyBossSpriteFlip(step3BossImage);
        }
        else
        {
            step3BossImage.sprite = GetCircleBadgeSprite();
            step3BossImage.color = new Color(0.74f, 0.12f, 0.11f, 0.85f);
            TextMeshProUGUI bTxt = CreateVintageText("BossFallbackLbl", bossObj.transform, "KAIJU\nBOSS", 22f, ribbonGoldColor, FontStyles.Bold);
            RectTransform btRect = bTxt.GetComponent<RectTransform>();
            btRect.anchorMin = Vector2.zero;
            btRect.anchorMax = Vector2.one;
            btRect.offsetMin = Vector2.zero;
            btRect.offsetMax = Vector2.zero;
        }
        step3BossImage.preserveAspect = true;
    }

    private void BuildStep4ModesDiagram(Transform parent)
    {
        CreateMiniFeatureCard(parent, -245f, "STAGE & ENDLESS", "Chinh phục từng Kaiju\nhoặc đua điểm Endless", ribbonGoldColor);
        CreateMiniFeatureCard(parent, 0f, "BOOSTER EQUIP", "Trang bị Khiên, Nhân điểm\ntrước mỗi trận đấu", new Color(0.45f, 0.88f, 1f, 1f));
        CreateMiniFeatureCard(parent, 245f, "OPTIONS [ESC]", "Mở lại mục TUTORIAL\nbất cứ lúc nào", new Color(0.55f, 0.95f, 0.62f, 1f));
    }

    private void CreateTrackLine(Transform parent, float yOffset, Color color)
    {
        GameObject line = new GameObject("TrackLine");
        line.transform.SetParent(parent, false);
        RectTransform r = line.AddComponent<RectTransform>();
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(680f, 4f);
        r.anchoredPosition = new Vector2(0f, yOffset);
        Image img = line.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    private void CreateHitZoneNode(Transform parent, Vector2 pos, string text, Color fillColor)
    {
        GameObject circle = new GameObject("HitZoneNode");
        circle.transform.SetParent(parent, false);
        RectTransform r = circle.AddComponent<RectTransform>();
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(74f, 74f);
        r.anchoredPosition = pos;

        Image img = circle.AddComponent<Image>();
        img.sprite = GetCircleBadgeSprite();
        img.color = fillColor;
        img.raycastTarget = false;

        TextMeshProUGUI lbl = CreateVintageText("Label", circle.transform, text, 15f, cardPaperColor, FontStyles.Bold);
        RectTransform lr = lbl.GetComponent<RectTransform>();
        lr.anchorMin = Vector2.zero;
        lr.anchorMax = Vector2.one;
        lr.offsetMin = Vector2.zero;
        lr.offsetMax = Vector2.zero;
    }

    private RectTransform CreateMovingNoteNode(Transform parent, Vector2 pos, string text, Color fillColor)
    {
        GameObject note = new GameObject("MovingNote");
        note.transform.SetParent(parent, false);
        RectTransform r = note.AddComponent<RectTransform>();
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(54f, 54f);
        r.anchoredPosition = pos;

        Image img = note.AddComponent<Image>();
        img.sprite = GetCircleBadgeSprite();
        img.color = fillColor;
        img.raycastTarget = false;

        TextMeshProUGUI lbl = CreateVintageText("Label", note.transform, text, 14f, cardBorderColor, FontStyles.Bold);
        RectTransform lr = lbl.GetComponent<RectTransform>();
        lr.anchorMin = Vector2.zero;
        lr.anchorMax = Vector2.one;
        lr.offsetMin = Vector2.zero;
        lr.offsetMax = Vector2.zero;

        return r;
    }

    private void CreateZoneBlock(Transform parent, float xPos, float width, float height, Color color, string label)
    {
        GameObject box = new GameObject($"Zone_{label}");
        box.transform.SetParent(parent, false);
        RectTransform r = box.AddComponent<RectTransform>();
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(width, height);
        r.anchoredPosition = new Vector2(xPos, 6f);

        Image img = box.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;

        if (label == "PERFECT!")
        {
            TextMeshProUGUI txt = CreateVintageText("Lbl", box.transform, label, 15f, cardBorderColor, FontStyles.Bold);
            RectTransform tr = txt.GetComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;
        }
    }

    private void CreateMiniFeatureCard(Transform parent, float xPos, string header, string body, Color titleColor)
    {
        GameObject card = new GameObject($"MiniCard_{header}");
        card.transform.SetParent(parent, false);
        RectTransform r = card.AddComponent<RectTransform>();
        r.anchorMin = new Vector2(0.5f, 0.5f);
        r.anchorMax = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(226f, 156f);
        r.anchoredPosition = new Vector2(xPos, 0f);

        Image bg = card.AddComponent<Image>();
        bg.color = new Color(0.20f, 0.15f, 0.12f, 0.95f);
        bg.raycastTarget = false;

        Outline outline = card.AddComponent<Outline>();
        outline.effectColor = titleColor;
        outline.effectDistance = new Vector2(2f, -2f);

        TextMeshProUGUI hTmp = CreateVintageText("Header", card.transform, header, 17f, titleColor, FontStyles.Bold);
        RectTransform hr = hTmp.GetComponent<RectTransform>();
        hr.anchorMin = new Vector2(0.5f, 1f);
        hr.anchorMax = new Vector2(0.5f, 1f);
        hr.pivot = new Vector2(0.5f, 1f);
        hr.sizeDelta = new Vector2(210f, 34f);
        hr.anchoredPosition = new Vector2(0f, -14f);

        TextMeshProUGUI bTmp = CreateVintageText("Body", card.transform, body, 15f, cardPaperColor, FontStyles.Bold);
        bTmp.textWrappingMode = TextWrappingModes.Normal;
        RectTransform br = bTmp.GetComponent<RectTransform>();
        br.anchorMin = new Vector2(0.5f, 0f);
        br.anchorMax = new Vector2(0.5f, 0f);
        br.pivot = new Vector2(0.5f, 0f);
        br.sizeDelta = new Vector2(206f, 92f);
        br.anchoredPosition = new Vector2(0f, 14f);
    }

    private Sprite GetFirstImportedBossSprite()
    {
        if (bossParryTutorials != null)
        {
            for (int i = 0; i < bossParryTutorials.Count; i++)
            {
                if (bossParryTutorials[i] != null && bossParryTutorials[i].bossPortraitSprite != null)
                    return bossParryTutorials[i].bossPortraitSprite;
            }
        }
        return null;
    }

    private Sprite GetFirstImportedParryBulletSprite()
    {
        if (bossParryTutorials != null)
        {
            for (int i = 0; i < bossParryTutorials.Count; i++)
            {
                if (bossParryTutorials[i] != null && bossParryTutorials[i].bossParryBulletSprite != null)
                    return bossParryTutorials[i].bossParryBulletSprite;
            }
        }
        return null;
    }

    private TextMeshProUGUI CreateVintageText(string name, Transform parent, string content, float fontSize, Color color, FontStyles style)
    {
        GameObject obj = new GameObject(name);
        obj.transform.SetParent(parent, false);
        obj.AddComponent<RectTransform>();

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        if (customVintageFont != null) tmp.font = customVintageFont;
        tmp.text = content;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        return tmp;
    }

    private void BindHelpButton()
    {
        if (helpButton != null)
        {
            helpButton.onClick.RemoveListener(OnHelpButtonClicked);
            helpButton.onClick.AddListener(OnHelpButtonClicked);
        }
    }

    private void OnHelpButtonClicked()
    {
        ShowMuseDashTutorialInternal(true, null);
    }

    private Canvas ResolveMainHudCanvas()
    {
        Canvas[] allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Canvas bestCanvas = null;
        int bestScore = int.MinValue;

        for (int i = 0; i < allCanvases.Length; i++)
        {
            Canvas c = allCanvases[i];
            if (c == null || !c.isRootCanvas) continue;
            if (c.gameObject.name == "CupheadFilmOverlayCanvas") continue;
            if (c.gameObject.name == "CupheadLoadingOverlayCanvas") continue;
            if (c.gameObject.name == "CupheadStageBoosterCanvas") continue;

            int score = 0;
            if (c.renderMode == RenderMode.ScreenSpaceOverlay) score += 20;
            if (c.GetComponent<GraphicRaycaster>() != null) score += 25;
            if (c.gameObject.name == "HomeCanvas" || c.gameObject.name == "Canvas") score += 15;

            if (score > bestScore)
            {
                bestScore = score;
                bestCanvas = c;
            }
        }

        return bestCanvas;
    }

    // =========================================================================
    // IMPORT DỮ LIỆU BOSS (DÙNG CHO BƯỚC 3) & REFLECTION HELPERS
    // =========================================================================

    private void ImportSceneBossesAtRuntime()
    {
        BossController[] sceneBosses = FindObjectsByType<BossController>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < sceneBosses.Length; i++)
        {
            RegisterOrUpdateFromBossController(sceneBosses[i]);
        }
    }

    public BossParryTutorialEntry RegisterOrUpdateFromBossData(ScriptableObject bossData)
    {
        if (bossData == null) return null;
        string bName = ExtractStringFieldOrProperty(bossData, "bossName", "title", "name");
        if (string.IsNullOrWhiteSpace(bName)) bName = bossData.name;
        bName = bName.Trim();

        Sprite bSprite = ExtractSpriteFieldOrProperty(bossData, "bossSprite", "portraitSprite", "icon");
        Sprite pBullet = ExtractSpriteFieldOrProperty(bossData, "parryBulletSprite", "parrySprite");

        BossParryTutorialEntry existing = FindMatchingBossEntry(bName, bossData);
        if (existing == null)
        {
            existing = new BossParryTutorialEntry
            {
                bossName = bName,
                bossDataAsset = bossData,
                bossPortraitSprite = bSprite,
                bossParryBulletSprite = pBullet
            };
            bossParryTutorials.Add(existing);
        }
        else
        {
            if (existing.bossPortraitSprite == null && bSprite != null) existing.bossPortraitSprite = bSprite;
            if (existing.bossParryBulletSprite == null && pBullet != null) existing.bossParryBulletSprite = pBullet;
        }
        return existing;
    }

    public BossParryTutorialEntry RegisterOrUpdateFromBossController(BossController bossCtrl)
    {
        if (bossCtrl == null) return null;
        string bName = !string.IsNullOrWhiteSpace(bossCtrl.bossDisplayName) ? bossCtrl.bossDisplayName.Trim() : bossCtrl.gameObject.name.Replace("(Clone)", "").Trim();
        SpriteRenderer sr = bossCtrl.GetComponentInChildren<SpriteRenderer>(true);
        Sprite bSprite = sr != null ? sr.sprite : null;
        Sprite pBullet = bossCtrl.parryBulletSprite;

        BossParryTutorialEntry existing = FindMatchingBossEntry(bName, null);
        if (existing == null)
        {
            existing = new BossParryTutorialEntry
            {
                bossName = bName,
                bossPortraitSprite = bSprite,
                bossParryBulletSprite = pBullet
            };
            bossParryTutorials.Add(existing);
        }
        else
        {
            if (existing.bossPortraitSprite == null && bSprite != null) existing.bossPortraitSprite = bSprite;
            if (existing.bossParryBulletSprite == null && pBullet != null) existing.bossParryBulletSprite = pBullet;
        }
        return existing;
    }

    private BossParryTutorialEntry FindMatchingBossEntry(string bossName, ScriptableObject bossDataAsset)
    {
        if (bossParryTutorials == null) return null;
        for (int i = 0; i < bossParryTutorials.Count; i++)
        {
            BossParryTutorialEntry entry = bossParryTutorials[i];
            if (entry == null) continue;
            if (bossDataAsset != null && entry.bossDataAsset == bossDataAsset) return entry;
            if (!string.IsNullOrWhiteSpace(bossName) && string.Equals(entry.bossName?.Trim(), bossName.Trim(), StringComparison.OrdinalIgnoreCase))
                return entry;
        }
        return null;
    }

#if UNITY_EDITOR
    [ContextMenu("Auto-Import Tất Cả Boss Trong Project")]
    public void AutoImportAllBossesInProject()
    {
        Undo.RecordObject(this, "Auto Import Bosses");
        string[] dataGuids = AssetDatabase.FindAssets("t:BossData");
        for (int i = 0; i < dataGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(dataGuids[i]);
            ScriptableObject dataAsset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (dataAsset != null) RegisterOrUpdateFromBossData(dataAsset);
        }
        EditorUtility.SetDirty(this);
    }
#endif

    private static string ExtractStringFieldOrProperty(object obj, params string[] names)
    {
        if (obj == null) return "";
        Type t = obj.GetType();
        for (int i = 0; i < names.Length; i++)
        {
            FieldInfo f = t.GetField(names[i], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f != null && f.FieldType == typeof(string))
            {
                string val = f.GetValue(obj) as string;
                if (!string.IsNullOrWhiteSpace(val)) return val;
            }
            PropertyInfo p = t.GetProperty(names[i], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p != null && p.PropertyType == typeof(string))
            {
                string val = p.GetValue(obj) as string;
                if (!string.IsNullOrWhiteSpace(val)) return val;
            }
        }
        return obj is UnityEngine.Object uObj ? uObj.name : "";
    }

    private static Sprite ExtractSpriteFieldOrProperty(object obj, params string[] names)
    {
        if (obj == null) return null;
        Type t = obj.GetType();
        for (int i = 0; i < names.Length; i++)
        {
            FieldInfo f = t.GetField(names[i], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (f != null && f.FieldType == typeof(Sprite))
            {
                Sprite s = f.GetValue(obj) as Sprite;
                if (s != null) return s;
            }
            PropertyInfo p = t.GetProperty(names[i], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p != null && p.PropertyType == typeof(Sprite))
            {
                Sprite s = p.GetValue(obj) as Sprite;
                if (s != null) return s;
            }
        }
        return null;
    }

    private static Sprite GetPaperTextureSprite()
    {
        if (paperCardSprite != null) return paperCardSprite;

        int w = 64, h = 64;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[w * h];

        UnityEngine.Random.State oldState = UnityEngine.Random.state;
        UnityEngine.Random.InitState(1930);

        for (int y = 0; y < h; y++)
        {
            float edgeY = Mathf.Abs((y / (float)(h - 1)) * 2f - 1f);
            for (int x = 0; x < w; x++)
            {
                float grain = UnityEngine.Random.Range(0.95f, 1.0f);
                float edgeX = Mathf.Abs((x / (float)(w - 1)) * 2f - 1f);
                float vignette = 1f - 0.06f * Mathf.Pow(Mathf.Max(edgeX, edgeY), 3f);
                byte shade = (byte)Mathf.RoundToInt(Mathf.Clamp01(grain * vignette) * 255f);
                pixels[y * w + x] = new Color32(shade, shade, shade, 255);
            }
        }
        UnityEngine.Random.state = oldState;

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        paperCardSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        return paperCardSprite;
    }

    private static Sprite GetBorderFrameSprite()
    {
        if (borderFrameSprite != null) return borderFrameSprite;

        int size = 32, thickness = 4;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        Color32 white = new Color32(255, 255, 255, 255);
        Color32 clear = new Color32(0, 0, 0, 0);

        for (int y = 0; y < size; y++)
        {
            bool yBorder = y < thickness || y >= size - thickness;
            for (int x = 0; x < size; x++)
            {
                bool isBorder = yBorder || x < thickness || x >= size - thickness;
                pixels[y * size + x] = isBorder ? white : clear;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        borderFrameSprite = Sprite.Create(
            tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(thickness, thickness, thickness, thickness));
        return borderFrameSprite;
    }

    private static Sprite GetCircleBadgeSprite()
    {
        if (circleBadgeSprite != null) return circleBadgeSprite;

        int size = 64;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;
        float radius = size * 0.48f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = Vector2.Distance(new Vector2(x, y), new Vector2(center, center));
                float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        circleBadgeSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        return circleBadgeSprite;
    }

    [ContextMenu("Xem trước: Tutorial (4 Bước Muse Dash)")]
    public void PreviewTutorial()
    {
        EnsureDefault4Steps();
        BuildVintageTutorialUI();
        ShowMuseDashTutorialInternal(true, null);
    }

    [ContextMenu("Reset lịch sử đã xem Tutorial (PlayerPrefs)")]
    public void ResetTutorialSeenPrefs()
    {
        PlayerPrefs.DeleteKey(PREF_MAIN_TUTORIAL_SEEN);
        PlayerPrefs.Save();
        Debug.Log("[CupheadTutorialPopup] Đã xóa lịch sử đã xem Tutorial!");
    }

    void OnDestroy()
    {
        if (pausedByTutorial)
        {
            Time.timeScale = 1f;
            pausedByTutorial = false;
        }
        IsTutorialOpen = false;
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(CupheadTutorialPopup))]
public class CupheadTutorialPopupEditor : Editor
{
    public override void OnInspectorGUI()
    {
        CupheadTutorialPopup script = (CupheadTutorialPopup)target;

        EditorGUILayout.Space(6);
        GUI.backgroundColor = new Color(0.95f, 0.78f, 0.28f, 1f);
        if (GUILayout.Button("XEM TRƯỚC TUTORIAL (4 BƯỚC MUSE DASH)", GUILayout.Height(32)))
        {
            script.PreviewTutorial();
        }
        GUI.backgroundColor = Color.white;

        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Auto-Import Boss Sprite", GUILayout.Height(24)))
        {
            script.AutoImportAllBossesInProject();
        }
        if (GUILayout.Button("Reset Lịch Sử Đã Xem", GUILayout.Height(24)))
        {
            script.ResetTutorialSeenPrefs();
        }
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.Space(8);

        DrawDefaultInspector();
    }
}
#endif
