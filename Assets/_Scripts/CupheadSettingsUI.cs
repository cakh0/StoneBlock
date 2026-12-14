using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;
using FMODUnity;
using FMOD.Studio;

public class CupheadSettingsUI : MonoBehaviour
{
    // Giữ lại 2 hằng số cũ để tương thích với CupheadYouDiedEffect.cs và các script khác
    public const string BGM_PREF_KEY = "Settings_BGM_Volume";
    public const string SFX_PREF_KEY = "Settings_SFX_Volume";

    public const string MASTER_PREF_KEY = "Settings_Master_Volume";
    public const string COMMON_BGM_PREF_KEY = "Settings_Common_BGM_Volume";
    public const string BOSS_BGM_PREF_KEY = "Settings_Boss_BGM_Volume";
    public const string HIT_SFX_PREF_KEY = "Settings_Hit_SFX_Volume";
    public const string GAMEPLAY_SFX_PREF_KEY = "Settings_Gameplay_SFX_Volume";
    public const string BOSS_SFX_PREF_KEY = "Settings_Boss_SFX_Volume";
    public const string UI_END_PREF_KEY = "Settings_UI_End_Volume";
    public const string SHADOW_PREF_KEY = "Settings_Character_Shadow";

    private enum MenuPage
    {
        Main,
        Audio,
        Visual,
        Controls
    }

    private class AudioSliderRow
    {
        public Slider slider;
        public TextMeshProUGUI titleLabel;
        public Image handleImage;
    }

    [Header("Nút Pause trên UI Canvas")]
    [Tooltip("Kéo Button Pause trong Canvas chính vào đây (tự tìm theo tên Pause nếu để trống)")]
    public Button pauseButton;

    [Header("Điều hướng Scene (Dòng RESTART & HOME chỉ hiện trong MainGameplay)")]
    public string gameplaySceneName = "MainGameplay";
    public string mainSceneName = "MainScene";

    [Header("Phím mở/đóng & Font chữ")]
    public KeyCode togglePauseKey = KeyCode.Escape;
    [Tooltip("Tự động lấy font từ Text trên Canvas nếu để trống")]
    public TMP_FontAsset customVintageFont;
    public bool pauseGameWhenOpen = true;

    [Header("Hiệu ứng Fade In / Fade Out")]
    [Tooltip("Thời gian hiện lên khi mở bảng Settings (giây)")]
    public float fadeInDuration = 0.22f;
    [Tooltip("Thời gian biến mất khi đóng bảng Settings (giây)")]
    public float fadeOutDuration = 0.18f;
    [Tooltip("Tổng thời gian chuyển đổi (Fade Out + Fade In) giữa các trang Setting (giây)")]
    public float pageTransitionDuration = 0.22f;
    [Tooltip("Bật hiệu ứng phóng nhẹ khi mở/đóng và chuyển trang")]
    public bool useScalePop = true;

    [Header("Màu sắc & Chất liệu thẻ cổ điển")]
    public Color backdropDimColor = new Color(0.03f, 0.03f, 0.03f, 0.78f);
    public Color cardPaperColor = new Color(0.92f, 0.87f, 0.77f, 1f);
    public Color cardBorderColor = new Color(0.17f, 0.15f, 0.13f, 1f);
    public Color normalItemColor = new Color(0.17f, 0.19f, 0.23f, 1f);
    public Color selectedItemColor = new Color(0.79f, 0.15f, 0.15f, 1f);

    [Header("Chữ chân thẻ (Footer Copyright)")]
    public string footerLeftText = "© 1954,";
    public string footerCenterText = "KAIJU INC., Pause";
    public string footerRightText = "PRINTED IN U.S.A.";

    [Header("FMOD VCA (Tùy chọn)")]
    public string bgmVcaPath = "";
    public string sfxVcaPath = "";

    private Canvas targetCanvas;
    private GameObject overlayRoot;
    private Canvas overlayCanvas;
    private CanvasGroup overlayCanvasGroup;
    private GraphicRaycaster overlayRaycaster;
    private RectTransform shadowRect;
    private RectTransform cardRect;

    private GameObject mainPageContainer;
    private GameObject audioPageContainer;
    private GameObject visualPageContainer;
    private GameObject controlsPageContainer;

    private CanvasGroup mainPageGroup;
    private CanvasGroup audioPageGroup;
    private CanvasGroup visualPageGroup;
    private CanvasGroup controlsPageGroup;

    private readonly List<TextMeshProUGUI> mainMenuLabels = new List<TextMeshProUGUI>(6);
    private readonly List<string> activeMainMenuItems = new List<string>(6);
    private readonly List<AudioSliderRow> audioRows = new List<AudioSliderRow>(7);
    private int selectedMainIndex = 0;
    private int selectedAudioRow = 0;
    private MenuPage currentPage = MenuPage.Main;
    public bool IsOpen => isOpen;
    private bool isOpen = false;
    private bool isClosing = false;
    private bool isSwitchingPage = false;
    private Coroutine fadeCoroutine;
    private Coroutine pageSwitchCoroutine;

    private TextMeshProUGUI shadowToggleLabel;

    private float masterVolume = 1f;
    private float commonBgmVolume = 1f;
    private float bossBgmVolume = 1f;
    private float hitSfxVolume = 0.47f;
    private float gameplaySfxVolume = 0.48f;
    private float bossSfxVolume = 0.48f;
    private float uiEndVolume = 1f;
    private bool shadowsEnabled = true;

    private bool hasCachedVcas = false;
    private VCA cachedBgmVca;
    private VCA cachedSfxVca;

    private static Sprite paperCardSprite;
    private static Sprite borderFrameSprite;
    private static Sprite dashedTrackSprite;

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
        LoadAudioPreferences();
        if (overlayRoot != null)
        {
            BuildVintageSettingsUI();
            BindCanvasPauseButton();
            ApplyAudioSettings();
            ApplyShadowSetting();
            CloseSettings(false, true);
        }
    }

    void Start()
    {
        LoadAudioPreferences();
        shadowsEnabled = PlayerPrefs.GetInt(SHADOW_PREF_KEY, 1) == 1;

        BuildVintageSettingsUI();
        BindCanvasPauseButton();
        ApplyAudioSettings();
        ApplyShadowSetting();
        CloseSettings(false, true);
    }

    private void LoadAudioPreferences()
    {
        GameFlowManager gfm = GameFlowManager.Instance;

        float defaultMaster = gfm != null ? gfm.masterVolume : 1f;
        float defaultCommonBgm = gfm != null ? gfm.commonBgmVolume : 1f;
        float defaultBossBgm = gfm != null ? gfm.bossBgmVolume : 1f;
        float defaultHitSfx = gfm != null ? gfm.hitSfxVolume : 0.47f;
        float defaultGameplaySfx = gfm != null ? gfm.gameplaySfxVolume : 0.48f;
        float defaultBossSfx = gfm != null ? gfm.bossSfxVolume : 0.48f;
        float defaultUiEnd = gfm != null ? gfm.uiEndVolume : 1f;

        masterVolume = PlayerPrefs.HasKey(MASTER_PREF_KEY) ? PlayerPrefs.GetFloat(MASTER_PREF_KEY) : defaultMaster;
        commonBgmVolume = PlayerPrefs.HasKey(COMMON_BGM_PREF_KEY) ? PlayerPrefs.GetFloat(COMMON_BGM_PREF_KEY) : defaultCommonBgm;
        bossBgmVolume = PlayerPrefs.HasKey(BOSS_BGM_PREF_KEY) ? PlayerPrefs.GetFloat(BOSS_BGM_PREF_KEY) : defaultBossBgm;
        hitSfxVolume = PlayerPrefs.HasKey(HIT_SFX_PREF_KEY) ? PlayerPrefs.GetFloat(HIT_SFX_PREF_KEY) : defaultHitSfx;
        gameplaySfxVolume = PlayerPrefs.HasKey(GAMEPLAY_SFX_PREF_KEY) ? PlayerPrefs.GetFloat(GAMEPLAY_SFX_PREF_KEY) : defaultGameplaySfx;
        bossSfxVolume = PlayerPrefs.HasKey(BOSS_SFX_PREF_KEY) ? PlayerPrefs.GetFloat(BOSS_SFX_PREF_KEY) : defaultBossSfx;
        uiEndVolume = PlayerPrefs.HasKey(UI_END_PREF_KEY) ? PlayerPrefs.GetFloat(UI_END_PREF_KEY) : defaultUiEnd;
    }

    private bool IsInMainGameplayScene()
    {
        string activeScene = SceneManager.GetActiveScene().name;
        if (string.IsNullOrEmpty(activeScene)) return false;

        string configuredGameplay = !string.IsNullOrEmpty(gameplaySceneName) ? gameplaySceneName : "MainGameplay";
        if (string.Equals(activeScene, configuredGameplay, StringComparison.OrdinalIgnoreCase))
            return true;

        if (CupheadLoadingTransition.Instance != null &&
            !string.IsNullOrEmpty(CupheadLoadingTransition.Instance.ConfiguredGameplaySceneName) &&
            string.Equals(activeScene, CupheadLoadingTransition.Instance.ConfiguredGameplaySceneName, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    [ContextMenu("Tạo sẵn UI trong Scene để xem trước")]
    public void BuildInEditorPreview()
    {
        BuildVintageSettingsUI();
        SetOverlayVisible(true);
        if (overlayCanvasGroup != null) overlayCanvasGroup.alpha = 1f;
        SwitchPage(MenuPage.Main, true);
    }

    private void SetOverlayVisible(bool visible)
    {
        if (overlayRoot == null) return;

        if (!overlayRoot.activeSelf)
            overlayRoot.SetActive(true);

        if (overlayCanvas != null)
            overlayCanvas.enabled = visible;

        if (overlayRaycaster != null)
            overlayRaycaster.enabled = visible;

        if (!visible && overlayCanvasGroup != null)
            overlayCanvasGroup.alpha = 0f;
    }

    private Canvas ResolveMainHudCanvas()
    {
        if (pauseButton != null)
        {
            Canvas btnCanvas = pauseButton.GetComponentInParent<Canvas>();
            if (btnCanvas != null) return btnCanvas.rootCanvas;
        }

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
            if (IsChildOfNamedObject(c.transform, "BG")) score -= 100;
            if (c.renderMode == RenderMode.ScreenSpaceOverlay) score += 20;
            if (c.GetComponent<GraphicRaycaster>() != null) score += 25;
            if (FindChildCaseInsensitive(c.transform, "Pause") != null) score += 40;
            if (FindChildCaseInsensitive(c.transform, "ScoreText") != null) score += 30;
            if (c.gameObject.name == "Canvas" || c.gameObject.name == "HomeCanvas") score += 15;

            if (score > bestScore)
            {
                bestScore = score;
                bestCanvas = c;
            }
        }

        return bestCanvas;
    }

    private bool IsChildOfNamedObject(Transform target, string ancestorName)
    {
        Transform current = target.parent;
        while (current != null)
        {
            if (string.Equals(current.name, ancestorName, StringComparison.OrdinalIgnoreCase))
                return true;
            current = current.parent;
        }
        return false;
    }

    private Transform FindChildCaseInsensitive(Transform parent, string targetName)
    {
        if (parent == null) return null;
        Transform[] children = parent.GetComponentsInChildren<Transform>(true);
        for (int i = 0; i < children.Length; i++)
        {
            Transform child = children[i];
            if (child != parent && string.Equals(child.name, targetName, StringComparison.OrdinalIgnoreCase))
                return child;
        }
        return null;
    }

    private void BindCanvasPauseButton()
    {
        if (pauseButton == null && targetCanvas != null)
        {
            string[] candidateNames = { "Pause", "PauseButton", "PAUSE", "PauseBtn" };
            for (int i = 0; i < candidateNames.Length; i++)
            {
                Transform found = FindChildCaseInsensitive(targetCanvas.transform, candidateNames[i]);
                if (found != null)
                {
                    pauseButton = found.GetComponent<Button>();
                    if (pauseButton != null) break;
                }
            }
        }

        if (pauseButton != null)
        {
            pauseButton.onClick.RemoveListener(ToggleSettings);
            pauseButton.onClick.AddListener(ToggleSettings);
        }
    }

    void Update()
    {
        if (Input.GetKeyDown(togglePauseKey))
        {
            if (HomeScreenController.IsStageBoosterSelectionOpen) return;
            if (CupheadTutorialPopup.IsTutorialOpen || CupheadTutorialPopup.WasRecentlyClosed(0.2f)) return;

            if (!isOpen || isClosing)
            {
                OpenSettings();
            }
            else if (currentPage != MenuPage.Main)
            {
                SwitchPage(MenuPage.Main, false);
            }
            else
            {
                CloseSettings(true, false);
            }
            return;
        }

        if (!isOpen || isClosing || isSwitchingPage) return;

        if (currentPage == MenuPage.Main)
        {
            HandleMainMenuKeyboard();
        }
        else if (currentPage == MenuPage.Audio)
        {
            HandleAudioPageKeyboard();
        }
        else if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.X))
        {
            SwitchPage(MenuPage.Main, false);
        }
    }

    private void HandleMainMenuKeyboard()
    {
        if (mainMenuLabels.Count == 0) return;

        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
        {
            selectedMainIndex = (selectedMainIndex - 1 + mainMenuLabels.Count) % mainMenuLabels.Count;
            RefreshMainMenuHighlight();
        }
        else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
        {
            selectedMainIndex = (selectedMainIndex + 1) % mainMenuLabels.Count;
            RefreshMainMenuHighlight();
        }
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Z))
        {
            ExecuteMainMenuSelection(selectedMainIndex);
        }
    }

    private void HandleAudioPageKeyboard()
    {
        if (audioRows.Count == 0) return;

        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
        {
            selectedAudioRow = (selectedAudioRow - 1 + audioRows.Count) % audioRows.Count;
            RefreshAudioRowHighlight();
        }
        else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
        {
            selectedAudioRow = (selectedAudioRow + 1) % audioRows.Count;
            RefreshAudioRowHighlight();
        }
        else if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A))
        {
            AdjustSelectedSlider(-0.05f);
        }
        else if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D))
        {
            AdjustSelectedSlider(0.05f);
        }
        else if (Input.GetKeyDown(KeyCode.Backspace) || Input.GetKeyDown(KeyCode.X))
        {
            SwitchPage(MenuPage.Main, false);
        }
    }

    private void AdjustSelectedSlider(float delta)
    {
        if (selectedAudioRow < 0 || selectedAudioRow >= audioRows.Count) return;
        Slider activeSlider = audioRows[selectedAudioRow].slider;
        if (activeSlider != null)
        {
            activeSlider.value = Mathf.Clamp01(activeSlider.value + delta);
        }
    }

    private void RefreshAudioRowHighlight()
    {
        for (int i = 0; i < audioRows.Count; i++)
        {
            bool isSelected = (i == selectedAudioRow);
            if (audioRows[i].titleLabel != null)
                audioRows[i].titleLabel.color = isSelected ? selectedItemColor : normalItemColor;
            if (audioRows[i].handleImage != null)
                audioRows[i].handleImage.color = isSelected ? selectedItemColor : cardBorderColor;
        }
    }

    public void ToggleSettings()
    {
        if (isOpen && !isClosing)
            CloseSettings(true, false);
        else
            OpenSettings();
    }

    public void OpenSettings()
    {
        StopAllTransitionCoroutines();

        LoadAudioPreferences();
        ApplyAudioSettings();

        bool shouldShowGameplayItems = IsInMainGameplayScene();
        bool hasRestartCurrently = activeMainMenuItems.Contains("RESTART");
        bool hasHomeCurrently = activeMainMenuItems.Contains("HOME");

        if (overlayRoot == null || shouldShowGameplayItems != hasRestartCurrently || shouldShowGameplayItems != hasHomeCurrently)
        {
            BuildVintageSettingsUI();
        }
        else
        {
            SyncSlidersWithCurrentValues();
        }

        isClosing = false;
        isSwitchingPage = false;
        isOpen = true;
        SetOverlayVisible(true);
        overlayRoot.transform.SetAsLastSibling();
        selectedMainIndex = 0;

        // Mở trang Main ngay lập tức trong khi toàn bộ Overlay đang Fade In
        SwitchPage(MenuPage.Main, true);

        if (pauseGameWhenOpen)
        {
            Time.timeScale = 0f;
        }

        if (overlayCanvasGroup != null)
        {
            if (fadeInDuration > 0f && gameObject.activeInHierarchy)
            {
                fadeCoroutine = StartCoroutine(AnimateOverlayFade(true, false));
            }
            else
            {
                overlayCanvasGroup.alpha = 1f;
                SetCardScale(1f);
            }
        }
    }

    private void SyncSlidersWithCurrentValues()
    {
        float[] values =
        {
            masterVolume,
            commonBgmVolume,
            bossBgmVolume,
            hitSfxVolume,
            gameplaySfxVolume,
            bossSfxVolume,
            uiEndVolume
        };

        for (int i = 0; i < audioRows.Count && i < values.Length; i++)
        {
            if (audioRows[i].slider != null)
                audioRows[i].slider.SetValueWithoutNotify(values[i]);
        }
    }

    public void CloseSettings(bool savePrefs = true, bool instant = false)
    {
        if (savePrefs)
        {
            PlayerPrefs.Save();
        }

        if (pageSwitchCoroutine != null)
        {
            StopCoroutine(pageSwitchCoroutine);
            pageSwitchCoroutine = null;
        }
        isSwitchingPage = false;

        if (instant || overlayRoot == null || overlayCanvasGroup == null || fadeOutDuration <= 0f || !gameObject.activeInHierarchy)
        {
            if (fadeCoroutine != null)
            {
                StopCoroutine(fadeCoroutine);
                fadeCoroutine = null;
            }

            isClosing = false;
            isOpen = false;
            SetOverlayVisible(false);

            if (pauseGameWhenOpen)
            {
                Time.timeScale = 1f;
            }
            return;
        }

        if (isClosing) return;

        isClosing = true;
        if (overlayRaycaster != null)
            overlayRaycaster.enabled = false;

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
        }
        fadeCoroutine = StartCoroutine(AnimateOverlayFade(false, pauseGameWhenOpen));
    }

    private void StopAllTransitionCoroutines()
    {
        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
            fadeCoroutine = null;
        }
        if (pageSwitchCoroutine != null)
        {
            StopCoroutine(pageSwitchCoroutine);
            pageSwitchCoroutine = null;
        }
        isSwitchingPage = false;
    }

    private IEnumerator AnimateOverlayFade(bool fadeIn, bool unpauseAfterFadeOut)
    {
        float duration = fadeIn ? Mathf.Max(0.01f, fadeInDuration) : Mathf.Max(0.01f, fadeOutDuration);
        float startAlpha = overlayCanvasGroup != null ? overlayCanvasGroup.alpha : (fadeIn ? 0f : 1f);
        float targetAlpha = fadeIn ? 1f : 0f;

        float startScale = fadeIn ? 0.94f : 1f;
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
            isClosing = false;
            isOpen = false;
            SetOverlayVisible(false);

            if (unpauseAfterFadeOut)
            {
                Time.timeScale = 1f;
            }
        }
    }

    private void SetCardScale(float uniformScale)
    {
        Vector3 s = new Vector3(uniformScale, uniformScale, 1f);
        if (cardRect != null) cardRect.localScale = s;
        if (shadowRect != null) shadowRect.localScale = s;
    }

    private GameObject GetPageObject(MenuPage page)
    {
        switch (page)
        {
            case MenuPage.Main: return mainPageContainer;
            case MenuPage.Audio: return audioPageContainer;
            case MenuPage.Visual: return visualPageContainer;
            case MenuPage.Controls: return controlsPageContainer;
            default: return mainPageContainer;
        }
    }

    private CanvasGroup GetPageCanvasGroup(MenuPage page)
    {
        switch (page)
        {
            case MenuPage.Main: return mainPageGroup;
            case MenuPage.Audio: return audioPageGroup;
            case MenuPage.Visual: return visualPageGroup;
            case MenuPage.Controls: return controlsPageGroup;
            default: return mainPageGroup;
        }
    }

    private Vector2 GetCardSizeForPage(MenuPage page)
    {
        return (page == MenuPage.Audio) ? new Vector2(740f, 540f) : new Vector2(720f, 430f);
    }

    private void ApplyPageImmediateState(MenuPage page)
    {
        currentPage = page;

        MenuPage[] allPages = { MenuPage.Main, MenuPage.Audio, MenuPage.Visual, MenuPage.Controls };
        for (int i = 0; i < allPages.Length; i++)
        {
            MenuPage p = allPages[i];
            bool active = (p == page);
            GameObject pageObj = GetPageObject(p);
            CanvasGroup cg = GetPageCanvasGroup(p);

            if (pageObj != null)
            {
                pageObj.SetActive(active);
                pageObj.transform.localScale = Vector3.one;
            }
            if (cg != null)
            {
                cg.alpha = active ? 1f : 0f;
                cg.interactable = active;
                cg.blocksRaycasts = active;
            }
        }

        Vector2 targetCardSize = GetCardSizeForPage(page);
        if (cardRect != null) cardRect.sizeDelta = targetCardSize;
        if (shadowRect != null) shadowRect.sizeDelta = targetCardSize;

        if (page == MenuPage.Main)
        {
            RefreshMainMenuHighlight();
        }
        else if (page == MenuPage.Audio)
        {
            selectedAudioRow = 0;
            RefreshAudioRowHighlight();
        }
    }

    private void SwitchPage(MenuPage targetPage, bool instant = false)
    {
        if (instant || pageTransitionDuration <= 0f || !gameObject.activeInHierarchy || currentPage == targetPage)
        {
            if (pageSwitchCoroutine != null)
            {
                StopCoroutine(pageSwitchCoroutine);
                pageSwitchCoroutine = null;
            }
            isSwitchingPage = false;
            ApplyPageImmediateState(targetPage);
            return;
        }

        if (isSwitchingPage) return;

        pageSwitchCoroutine = StartCoroutine(AnimatePageSwitch(currentPage, targetPage));
    }

    private IEnumerator AnimatePageSwitch(MenuPage fromPage, MenuPage toPage)
    {
        isSwitchingPage = true;

        GameObject fromObj = GetPageObject(fromPage);
        CanvasGroup fromGroup = GetPageCanvasGroup(fromPage);
        GameObject toObj = GetPageObject(toPage);
        CanvasGroup toGroup = GetPageCanvasGroup(toPage);

        Vector2 startCardSize = cardRect != null ? cardRect.sizeDelta : GetCardSizeForPage(fromPage);
        Vector2 endCardSize = GetCardSizeForPage(toPage);

        float halfDuration = Mathf.Max(0.02f, pageTransitionDuration * 0.5f);

        // Khóa tương tác cả 2 trang trong lúc chuyển cảnh
        if (fromGroup != null)
        {
            fromGroup.interactable = false;
            fromGroup.blocksRaycasts = false;
        }
        if (toGroup != null)
        {
            toGroup.interactable = false;
            toGroup.blocksRaycasts = false;
        }

        // Giai đoạn 1: Fade Out trang hiện tại + bắt đầu co giãn kích thước thẻ
        float elapsedOut = 0f;
        while (elapsedOut < halfDuration)
        {
            elapsedOut += Time.unscaledDeltaTime;
            float rawT = Mathf.Clamp01(elapsedOut / halfDuration);
            float easedT = Mathf.SmoothStep(0f, 1f, rawT);

            if (fromGroup != null)
                fromGroup.alpha = Mathf.Lerp(1f, 0f, easedT);

            if (useScalePop && fromObj != null)
            {
                float s = Mathf.Lerp(1f, 0.96f, easedT);
                fromObj.transform.localScale = new Vector3(s, s, 1f);
            }

            // Nửa đầu của quá trình co giãn thẻ (0 -> 0.5)
            Vector2 currentSize = Vector2.Lerp(startCardSize, endCardSize, easedT * 0.5f);
            if (cardRect != null) cardRect.sizeDelta = currentSize;
            if (shadowRect != null) shadowRect.sizeDelta = currentSize;

            yield return null;
        }

        // Đổi trang tại điểm giữa khi alpha đã về 0
        if (fromObj != null)
        {
            fromObj.SetActive(false);
            fromObj.transform.localScale = Vector3.one;
        }

        currentPage = toPage;
        if (toPage == MenuPage.Main)
        {
            RefreshMainMenuHighlight();
        }
        else if (toPage == MenuPage.Audio)
        {
            selectedAudioRow = 0;
            RefreshAudioRowHighlight();
        }

        if (toObj != null)
        {
            toObj.SetActive(true);
            toObj.transform.localScale = useScalePop ? new Vector3(0.96f, 0.96f, 1f) : Vector3.one;
        }
        if (toGroup != null)
        {
            toGroup.alpha = 0f;
        }

        // Giai đoạn 2: Fade In trang mới + hoàn tất co giãn kích thước thẻ
        float elapsedIn = 0f;
        while (elapsedIn < halfDuration)
        {
            elapsedIn += Time.unscaledDeltaTime;
            float rawT = Mathf.Clamp01(elapsedIn / halfDuration);
            float easedT = Mathf.SmoothStep(0f, 1f, rawT);

            if (toGroup != null)
                toGroup.alpha = Mathf.Lerp(0f, 1f, easedT);

            if (useScalePop && toObj != null)
            {
                float s = Mathf.Lerp(0.96f, 1f, easedT);
                toObj.transform.localScale = new Vector3(s, s, 1f);
            }

            // Nửa sau của quá trình co giãn thẻ (0.5 -> 1.0)
            Vector2 currentSize = Vector2.Lerp(startCardSize, endCardSize, 0.5f + easedT * 0.5f);
            if (cardRect != null) cardRect.sizeDelta = currentSize;
            if (shadowRect != null) shadowRect.sizeDelta = currentSize;

            yield return null;
        }

        // Chốt trạng thái cuối cùng
        if (cardRect != null) cardRect.sizeDelta = endCardSize;
        if (shadowRect != null) shadowRect.sizeDelta = endCardSize;

        if (toObj != null)
            toObj.transform.localScale = Vector3.one;

        if (toGroup != null)
        {
            toGroup.alpha = 1f;
            toGroup.interactable = true;
            toGroup.blocksRaycasts = true;
        }

        pageSwitchCoroutine = null;
        isSwitchingPage = false;
    }

    private void RefreshMainMenuHighlight()
    {
        for (int i = 0; i < mainMenuLabels.Count; i++)
        {
            TextMeshProUGUI lbl = mainMenuLabels[i];
            if (lbl == null) continue;

            bool isSelected = (i == selectedMainIndex);
            lbl.color = isSelected ? selectedItemColor : normalItemColor;
            lbl.transform.localScale = isSelected ? new Vector3(1.06f, 1.06f, 1f) : Vector3.one;
        }
    }

    private void ExecuteMainMenuSelection(int index)
    {
        if (isSwitchingPage || isClosing) return;
        if (index < 0 || index >= activeMainMenuItems.Count) return;

        string action = activeMainMenuItems[index];
        switch (action)
        {
            case "AUDIO":
                SwitchPage(MenuPage.Audio, false);
                break;
            case "VISUAL":
                SwitchPage(MenuPage.Visual, false);
                break;
            case "CONTROLS":
                SwitchPage(MenuPage.Controls, false);
                break;
            case "TUTORIAL":
                CloseSettings(true, true);
                CupheadTutorialPopup.OpenTutorialFromSettings(() =>
                {
                    if (this != null && gameObject.activeInHierarchy)
                    {
                        OpenSettings();
                    }
                });
                break;
            case "RESTART":
                PlayerPrefs.Save();
                StopAllTransitionCoroutines();
                isClosing = false;
                isOpen = false;
                Time.timeScale = 1f;
                Time.fixedDeltaTime = 0.02f;
                AudioListener.pause = false;
                CupheadLoadingTransition.RestartCurrentScene();
                break;
            case "HOME":
                ReturnToMainScene();
                break;
            case "BACK":
                CloseSettings(true, false);
                break;
        }
    }

    public void ReturnToMainScene()
    {
        CloseSettings(true, true);

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        string targetMain = !string.IsNullOrEmpty(mainSceneName) ? mainSceneName : "MainScene";
        if (CupheadLoadingTransition.Instance != null && !string.IsNullOrEmpty(CupheadLoadingTransition.Instance.ConfiguredMainSceneName))
        {
            targetMain = CupheadLoadingTransition.Instance.ConfiguredMainSceneName;
        }

        CupheadLoadingTransition.LoadScene(targetMain, "", false);
    }

    private void BuildVintageSettingsUI()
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

        Transform oldOverlay = targetCanvas.transform.Find("VintageSettingsOverlay");
        if (oldOverlay != null)
        {
            if (Application.isPlaying) Destroy(oldOverlay.gameObject);
            else DestroyImmediate(oldOverlay.gameObject);
        }

        overlayRoot = new GameObject("VintageSettingsOverlay");
        overlayRoot.transform.SetParent(targetCanvas.transform, false);
        RectTransform overlayRect = overlayRoot.AddComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;

        overlayCanvas = overlayRoot.AddComponent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = 100;

        overlayCanvasGroup = overlayRoot.AddComponent<CanvasGroup>();
        overlayCanvasGroup.alpha = 0f;

        overlayRaycaster = overlayRoot.AddComponent<GraphicRaycaster>();

        Image backdropImg = overlayRoot.AddComponent<Image>();
        backdropImg.color = backdropDimColor;
        backdropImg.raycastTarget = true;

        GameObject shadowPlate = new GameObject("CardShadowPlate");
        shadowPlate.transform.SetParent(overlayRoot.transform, false);
        shadowRect = shadowPlate.AddComponent<RectTransform>();
        shadowRect.anchorMin = new Vector2(0.5f, 0.5f);
        shadowRect.anchorMax = new Vector2(0.5f, 0.5f);
        shadowRect.sizeDelta = new Vector2(720f, 430f);
        shadowRect.anchoredPosition = new Vector2(10f, -12f);
        Image shadowImg = shadowPlate.AddComponent<Image>();
        shadowImg.color = new Color(0f, 0f, 0f, 0.65f);
        shadowImg.raycastTarget = false;

        GameObject cardObj = new GameObject("VintageTitleCard");
        cardObj.transform.SetParent(overlayRoot.transform, false);
        cardRect = cardObj.AddComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(720f, 430f);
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

        BuildCardFooter(cardObj.transform);

        mainPageContainer = CreatePageContainer("MainMenuPage", cardObj.transform, out mainPageGroup);
        audioPageContainer = CreatePageContainer("AudioPage", cardObj.transform, out audioPageGroup);
        visualPageContainer = CreatePageContainer("VisualPage", cardObj.transform, out visualPageGroup);
        controlsPageContainer = CreatePageContainer("ControlsPage", cardObj.transform, out controlsPageGroup);

        BuildMainMenuPage(mainPageContainer.transform);
        BuildAudioPage(audioPageContainer.transform);
        BuildVisualPage(visualPageContainer.transform);
        BuildControlsPage(controlsPageContainer.transform);
    }

    private GameObject CreatePageContainer(string pageName, Transform parent, out CanvasGroup pageGroup)
    {
        GameObject page = new GameObject(pageName);
        page.transform.SetParent(parent, false);
        RectTransform rect = page.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(36f, 54f);
        rect.offsetMax = new Vector2(-36f, -26f);

        pageGroup = page.AddComponent<CanvasGroup>();
        pageGroup.alpha = 1f;
        return page;
    }

    private void BuildCardFooter(Transform cardParent)
    {
        GameObject footer = new GameObject("CardFooter");
        footer.transform.SetParent(cardParent, false);
        RectTransform rect = footer.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(0f, 36f);
        rect.anchoredPosition = new Vector2(0f, 18f);

        Color footerColor = new Color(cardBorderColor.r, cardBorderColor.g, cardBorderColor.b, 0.82f);

        TextMeshProUGUI leftTmp = CreateVintageText("CopyrightLeft", footer.transform, footerLeftText, 16f, footerColor, FontStyles.Bold);
        leftTmp.alignment = TextAlignmentOptions.Left;
        RectTransform lRect = leftTmp.GetComponent<RectTransform>();
        lRect.anchorMin = new Vector2(0f, 0f);
        lRect.anchorMax = new Vector2(0.32f, 1f);
        lRect.offsetMin = new Vector2(30f, 0f);
        lRect.offsetMax = Vector2.zero;

        TextMeshProUGUI centerTmp = CreateVintageText("StudioCenter", footer.transform, footerCenterText, 17f, footerColor, FontStyles.Bold);
        centerTmp.alignment = TextAlignmentOptions.Center;
        RectTransform cRect = centerTmp.GetComponent<RectTransform>();
        cRect.anchorMin = new Vector2(0.28f, 0f);
        cRect.anchorMax = new Vector2(0.72f, 1f);
        cRect.offsetMin = Vector2.zero;
        cRect.offsetMax = Vector2.zero;

        TextMeshProUGUI rightTmp = CreateVintageText("PrintedRight", footer.transform, footerRightText, 11.5f, footerColor, FontStyles.Bold);
        rightTmp.alignment = TextAlignmentOptions.Right;
        RectTransform rRect = rightTmp.GetComponent<RectTransform>();
        rRect.anchorMin = new Vector2(0.68f, 0f);
        rRect.anchorMax = new Vector2(1f, 1f);
        rRect.offsetMin = Vector2.zero;
        rRect.offsetMax = new Vector2(-30f, 0f);
    }

    private void BuildMainMenuPage(Transform parent)
    {
        mainMenuLabels.Clear();
        activeMainMenuItems.Clear();

        bool showGameplayOptions = IsInMainGameplayScene();

        activeMainMenuItems.Add("AUDIO");
        activeMainMenuItems.Add("VISUAL");
        activeMainMenuItems.Add("CONTROLS");
        if (showGameplayOptions)
        {
            activeMainMenuItems.Add("RESTART");
            activeMainMenuItems.Add("HOME");
        }
        else
        {
            activeMainMenuItems.Add("TUTORIAL");
        }
        activeMainMenuItems.Add("BACK");

        int itemCount = activeMainMenuItems.Count;
        VerticalLayoutGroup vlg = parent.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = itemCount >= 6 ? 5f : (itemCount == 5 ? 8f : 12f);
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        float rowHeight = itemCount >= 6 ? 45f : (itemCount == 5 ? 50f : 56f);
        float itemFontSize = itemCount >= 6 ? 34f : (itemCount == 5 ? 36f : 38f);

        for (int i = 0; i < activeMainMenuItems.Count; i++)
        {
            int capturedIndex = i;
            string itemLabel = activeMainMenuItems[i];

            GameObject itemObj = new GameObject($"Item_{itemLabel}");
            itemObj.transform.SetParent(parent, false);
            RectTransform itemRect = itemObj.AddComponent<RectTransform>();
            itemRect.sizeDelta = new Vector2(560f, rowHeight);

            Image hitArea = itemObj.AddComponent<Image>();
            hitArea.color = new Color(1f, 1f, 1f, 0.005f);
            hitArea.raycastTarget = true;

            Button btn = itemObj.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                if (isSwitchingPage || isClosing) return;
                selectedMainIndex = capturedIndex;
                RefreshMainMenuHighlight();
                ExecuteMainMenuSelection(capturedIndex);
            });

            EventTrigger trigger = itemObj.AddComponent<EventTrigger>();
            EventTrigger.Entry enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enterEntry.callback.AddListener(_ =>
            {
                if (isSwitchingPage || isClosing) return;
                selectedMainIndex = capturedIndex;
                RefreshMainMenuHighlight();
            });
            trigger.triggers.Add(enterEntry);

            TextMeshProUGUI label = CreateVintageText("Label", itemObj.transform, itemLabel, itemFontSize, normalItemColor, FontStyles.Bold);
            label.characterSpacing = 3f;
            RectTransform lblRect = label.GetComponent<RectTransform>();
            lblRect.anchorMin = Vector2.zero;
            lblRect.anchorMax = Vector2.one;
            lblRect.offsetMin = Vector2.zero;
            lblRect.offsetMax = Vector2.zero;

            mainMenuLabels.Add(label);
        }

        RefreshMainMenuHighlight();
    }

    private void BuildAudioPage(Transform parent)
    {
        audioRows.Clear();

        VerticalLayoutGroup vlg = parent.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = 7f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        AddAudioSliderRow(parent, "MASTER", masterVolume, val =>
        {
            masterVolume = val;
            PlayerPrefs.SetFloat(MASTER_PREF_KEY, masterVolume);
            ApplyAudioSettings();
        });

        AddAudioSliderRow(parent, "COMMON BGM", commonBgmVolume, val =>
        {
            commonBgmVolume = val;
            PlayerPrefs.SetFloat(COMMON_BGM_PREF_KEY, commonBgmVolume);
            ApplyAudioSettings();
        });

        AddAudioSliderRow(parent, "BOSS BGM", bossBgmVolume, val =>
        {
            bossBgmVolume = val;
            PlayerPrefs.SetFloat(BOSS_BGM_PREF_KEY, bossBgmVolume);
            ApplyAudioSettings();
        });

        AddAudioSliderRow(parent, "HIT SFX", hitSfxVolume, val =>
        {
            hitSfxVolume = val;
            PlayerPrefs.SetFloat(HIT_SFX_PREF_KEY, hitSfxVolume);
            ApplyAudioSettings();
        });

        AddAudioSliderRow(parent, "GAMEPLAY SFX", gameplaySfxVolume, val =>
        {
            gameplaySfxVolume = val;
            PlayerPrefs.SetFloat(GAMEPLAY_SFX_PREF_KEY, gameplaySfxVolume);
            ApplyAudioSettings();
        });

        AddAudioSliderRow(parent, "BOSS SFX", bossSfxVolume, val =>
        {
            bossSfxVolume = val;
            PlayerPrefs.SetFloat(BOSS_SFX_PREF_KEY, bossSfxVolume);
            ApplyAudioSettings();
        });

        AddAudioSliderRow(parent, "UI END", uiEndVolume, val =>
        {
            uiEndVolume = val;
            PlayerPrefs.SetFloat(UI_END_PREF_KEY, uiEndVolume);
            ApplyAudioSettings();
        });

        GameObject spacer = new GameObject("Spacer");
        spacer.transform.SetParent(parent, false);
        spacer.AddComponent<RectTransform>().sizeDelta = new Vector2(640f, 12f);

        CreateSubMenuBackButton(parent, 48f, 34f);
        RefreshAudioRowHighlight();
    }

    private void AddAudioSliderRow(Transform parent, string titleText, float initialValue, UnityEngine.Events.UnityAction<float> onChanged)
    {
        int rowIndex = audioRows.Count;

        GameObject row = new GameObject($"Row_{titleText}");
        row.transform.SetParent(parent, false);
        RectTransform rowRect = row.AddComponent<RectTransform>();
        rowRect.sizeDelta = new Vector2(640f, 38f);

        Image rowHit = row.AddComponent<Image>();
        rowHit.color = new Color(1f, 1f, 1f, 0.002f);
        rowHit.raycastTarget = true;

        EventTrigger trigger = row.AddComponent<EventTrigger>();
        EventTrigger.Entry enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enterEntry.callback.AddListener(_ =>
        {
            selectedAudioRow = rowIndex;
            RefreshAudioRowHighlight();
        });
        trigger.triggers.Add(enterEntry);

        TextMeshProUGUI titleLabel = CreateVintageText("Title", row.transform, $"{titleText}:", 26f, normalItemColor, FontStyles.Bold);
        titleLabel.alignment = TextAlignmentOptions.Right;
        titleLabel.characterSpacing = 1.5f;
        RectTransform nameRect = titleLabel.GetComponent<RectTransform>();
        nameRect.anchorMin = new Vector2(0f, 0f);
        nameRect.anchorMax = new Vector2(0.55f, 1f);
        nameRect.offsetMin = Vector2.zero;
        nameRect.offsetMax = Vector2.zero;

        GameObject sliderObj = new GameObject("Slider");
        sliderObj.transform.SetParent(row.transform, false);
        RectTransform sliderRect = sliderObj.AddComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0.57f, 0.12f);
        sliderRect.anchorMax = new Vector2(0.86f, 0.88f);
        sliderRect.offsetMin = Vector2.zero;
        sliderRect.offsetMax = Vector2.zero;

        Slider slider = sliderObj.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.transition = Selectable.Transition.None;

        Image sliderHitArea = sliderObj.AddComponent<Image>();
        sliderHitArea.color = new Color(1f, 1f, 1f, 0.002f);
        sliderHitArea.raycastTarget = true;

        GameObject bgObj = new GameObject("DashedTrack");
        bgObj.transform.SetParent(sliderObj.transform, false);
        RectTransform bgRect = bgObj.AddComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0f, 0.5f);
        bgRect.anchorMax = new Vector2(1f, 0.5f);
        bgRect.pivot = new Vector2(0.5f, 0.5f);
        bgRect.sizeDelta = new Vector2(0f, 6f);
        bgRect.anchoredPosition = Vector2.zero;

        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.sprite = GetDashedTrackSprite();
        bgImg.type = Image.Type.Tiled;
        bgImg.pixelsPerUnitMultiplier = 1f;
        bgImg.color = new Color(cardBorderColor.r, cardBorderColor.g, cardBorderColor.b, 0.92f);
        bgImg.raycastTarget = false;

        GameObject handleArea = new GameObject("HandleSlideArea");
        handleArea.transform.SetParent(sliderObj.transform, false);
        RectTransform handleAreaRect = handleArea.AddComponent<RectTransform>();
        handleAreaRect.anchorMin = Vector2.zero;
        handleAreaRect.anchorMax = Vector2.one;
        handleAreaRect.offsetMin = Vector2.zero;
        handleAreaRect.offsetMax = Vector2.zero;

        GameObject handleObj = new GameObject("NeedleHandle");
        handleObj.transform.SetParent(handleArea.transform, false);
        RectTransform handleRect = handleObj.AddComponent<RectTransform>();
        handleRect.sizeDelta = new Vector2(4f, 28f);

        Image handleImg = handleObj.AddComponent<Image>();
        handleImg.color = cardBorderColor;
        handleImg.raycastTarget = true;

        slider.handleRect = handleRect;
        slider.targetGraphic = handleImg;

        slider.SetValueWithoutNotify(initialValue);
        slider.onValueChanged.AddListener(v =>
        {
            selectedAudioRow = rowIndex;
            RefreshAudioRowHighlight();
            onChanged?.Invoke(v);
        });

        audioRows.Add(new AudioSliderRow
        {
            slider = slider,
            titleLabel = titleLabel,
            handleImage = handleImg
        });
    }

    private void BuildVisualPage(Transform parent)
    {
        VerticalLayoutGroup vlg = parent.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = 22f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        TextMeshProUGUI title = CreateVintageText("Header", parent, "VISUAL", 38f, selectedItemColor, FontStyles.Bold);
        title.characterSpacing = 3f;
        title.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 52f);

        GameObject shadowBtnObj = new GameObject("ShadowToggleBtn");
        shadowBtnObj.transform.SetParent(parent, false);
        shadowBtnObj.AddComponent<RectTransform>().sizeDelta = new Vector2(560f, 56f);
        Image bg = shadowBtnObj.AddComponent<Image>();
        bg.color = new Color(1f, 1f, 1f, 0.005f);
        bg.raycastTarget = true;

        shadowToggleLabel = CreateVintageText(
            "Label",
            shadowBtnObj.transform,
            shadowsEnabled ? "SHADOWS:  < ON >" : "SHADOWS:  < OFF >",
            32f,
            normalItemColor,
            FontStyles.Bold
        );
        RectTransform lblRect = shadowToggleLabel.GetComponent<RectTransform>();
        lblRect.anchorMin = Vector2.zero;
        lblRect.anchorMax = Vector2.one;
        lblRect.offsetMin = Vector2.zero;
        lblRect.offsetMax = Vector2.zero;

        Button btn = shadowBtnObj.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() =>
        {
            shadowsEnabled = !shadowsEnabled;
            PlayerPrefs.SetInt(SHADOW_PREF_KEY, shadowsEnabled ? 1 : 0);
            shadowToggleLabel.text = shadowsEnabled ? "SHADOWS:  < ON >" : "SHADOWS:  < OFF >";
            ApplyShadowSetting();
        });

        CreateSubMenuBackButton(parent);
    }

    private void BuildControlsPage(Transform parent)
    {
        VerticalLayoutGroup vlg = parent.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = 12f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        TextMeshProUGUI title = CreateVintageText("Header", parent, "CONTROLS", 36f, selectedItemColor, FontStyles.Bold);
        title.characterSpacing = 3f;
        title.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 46f);

        TextMeshProUGUI line1 = CreateVintageText("Line1", parent, "AIR ZONE / PARRY  :   [ F ]", 26f, normalItemColor, FontStyles.Bold);
        line1.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 38f);

        TextMeshProUGUI line2 = CreateVintageText("Line2", parent, "GROUND ZONE / PARRY  :   [ J ]", 26f, normalItemColor, FontStyles.Bold);
        line2.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 38f);

        TextMeshProUGUI line3 = CreateVintageText("Line3", parent, "PAUSE / SETTINGS  :   [ ESC ]", 26f, normalItemColor, FontStyles.Bold);
        line3.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 38f);

        CreateSubMenuBackButton(parent);
    }

    private void CreateSubMenuBackButton(Transform parent, float height = 52f, float fontSize = 34f)
    {
        GameObject backObj = new GameObject("BackBtn");
        backObj.transform.SetParent(parent, false);
        backObj.AddComponent<RectTransform>().sizeDelta = new Vector2(560f, height);

        Image hit = backObj.AddComponent<Image>();
        hit.color = new Color(1f, 1f, 1f, 0.005f);
        hit.raycastTarget = true;

        TextMeshProUGUI lbl = CreateVintageText("Label", backObj.transform, "BACK", fontSize, selectedItemColor, FontStyles.Bold);
        lbl.characterSpacing = 3f;
        RectTransform lblRect = lbl.GetComponent<RectTransform>();
        lblRect.anchorMin = Vector2.zero;
        lblRect.anchorMax = Vector2.one;
        lblRect.offsetMin = Vector2.zero;
        lblRect.offsetMax = Vector2.zero;

        Button btn = backObj.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => SwitchPage(MenuPage.Main, false));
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

    private void EnsureVcasCached()
    {
        if (hasCachedVcas) return;
        hasCachedVcas = true;

        if (!string.IsNullOrEmpty(bgmVcaPath))
        {
            try { cachedBgmVca = RuntimeManager.GetVCA(bgmVcaPath); } catch { }
        }
        if (!string.IsNullOrEmpty(sfxVcaPath))
        {
            try { cachedSfxVca = RuntimeManager.GetVCA(sfxVcaPath); } catch { }
        }
    }

    private void ApplyAudioSettings()
    {
        // 1. Điều chỉnh trực tiếp Master Bus gốc của FMOD ("bus:/") -> có tác dụng ngay ở MỌI Scene
        try
        {
            FMOD.Studio.Bus masterBus = RuntimeManager.GetBus("bus:/");
            if (masterBus.isValid())
            {
                masterBus.setVolume(Mathf.Clamp01(masterVolume));
            }
        }
        catch { }

        // 2. Cập nhật GameFlowManager & nhạc nền đang phát trong MainGameplay
        if (GameFlowManager.Instance != null)
        {
            GameFlowManager gfm = GameFlowManager.Instance;
            gfm.masterVolume = masterVolume;
            gfm.commonBgmVolume = commonBgmVolume;
            gfm.bossBgmVolume = bossBgmVolume;
            gfm.hitSfxVolume = hitSfxVolume;
            gfm.gameplaySfxVolume = gameplaySfxVolume;
            gfm.bossSfxVolume = bossSfxVolume;
            gfm.uiEndVolume = uiEndVolume;

            gfm.ApplyCurrentBgmVolume();
            UpdateActiveEventInstancesOnObject(gfm, commonBgmVolume, bossBgmVolume);
        }

        // 3. Cập nhật nhạc nền đang phát trên HomeScreenController (ở HomeScene & MainScene)
        HomeScreenController homeCtrl = FindFirstObjectByType<HomeScreenController>(FindObjectsInactive.Include);
        if (homeCtrl != null)
        {
            homeCtrl.homeBgmVolume = commonBgmVolume;
            UpdateActiveEventInstancesOnObject(homeCtrl, commonBgmVolume, bossBgmVolume);
        }

        // 4. Cập nhật nhạc nền Boss nếu BossController đang giữ EventInstance riêng
        MonoBehaviour[] allBehaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < allBehaviours.Length; i++)
        {
            if (allBehaviours[i] != null && allBehaviours[i].GetType().Name == "BossController")
            {
                UpdateActiveEventInstancesOnObject(allBehaviours[i], bossBgmVolume, bossBgmVolume);
            }
        }

        // 5. Lưu ngay PlayerPrefs để các SFX kế tiếp lấy đúng giá trị mới
        PlayerPrefs.SetFloat(MASTER_PREF_KEY, masterVolume);
        PlayerPrefs.SetFloat(COMMON_BGM_PREF_KEY, commonBgmVolume);
        PlayerPrefs.SetFloat(BOSS_BGM_PREF_KEY, bossBgmVolume);
        PlayerPrefs.SetFloat(HIT_SFX_PREF_KEY, hitSfxVolume);
        PlayerPrefs.SetFloat(GAMEPLAY_SFX_PREF_KEY, gameplaySfxVolume);
        PlayerPrefs.SetFloat(BOSS_SFX_PREF_KEY, bossSfxVolume);
        PlayerPrefs.SetFloat(UI_END_PREF_KEY, uiEndVolume);
        PlayerPrefs.SetFloat(BGM_PREF_KEY, Mathf.Clamp01(masterVolume * commonBgmVolume));
        PlayerPrefs.SetFloat(SFX_PREF_KEY, Mathf.Clamp01(masterVolume * uiEndVolume));

        EnsureVcasCached();
        if (cachedBgmVca.isValid()) cachedBgmVca.setVolume(Mathf.Clamp01(commonBgmVolume));
        if (cachedSfxVca.isValid()) cachedSfxVca.setVolume(Mathf.Clamp01(gameplaySfxVolume));
    }

    private void UpdateActiveEventInstancesOnObject(object target, float defaultBgmVol, float bossVol)
    {
        if (target == null) return;
        FieldInfo[] fields = target.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        for (int i = 0; i < fields.Length; i++)
        {
            if (fields[i].FieldType == typeof(EventInstance))
            {
                EventInstance inst = (EventInstance)fields[i].GetValue(target);
                if (inst.isValid())
                {
                    bool isBoss = fields[i].Name.IndexOf("boss", StringComparison.OrdinalIgnoreCase) >= 0;
                    inst.setVolume(Mathf.Clamp01(isBoss ? bossVol : defaultBgmVol));
                }
            }
        }
    }

    private void ApplyShadowSetting()
    {
        CharacterShadow[] allShadows = FindObjectsByType<CharacterShadow>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allShadows.Length; i++)
        {
            if (allShadows[i] != null) allShadows[i].enabled = shadowsEnabled;
        }
    }

    private static Sprite GetDashedTrackSprite()
    {
        if (dashedTrackSprite != null) return dashedTrackSprite;

        int w = 16;
        int h = 6;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Repeat;

        Color32[] pixels = new Color32[w * h];
        Color32 white = new Color32(255, 255, 255, 255);
        Color32 clear = new Color32(0, 0, 0, 0);

        for (int y = 0; y < h; y++)
        {
            bool yVisible = (y >= 1 && y <= 4);
            for (int x = 0; x < w; x++)
            {
                pixels[y * w + x] = (yVisible && x < 10) ? white : clear;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        dashedTrackSprite = Sprite.Create(
            tex,
            new Rect(0, 0, w, h),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect
        );
        return dashedTrackSprite;
    }

    private static Sprite GetPaperTextureSprite()
    {
        if (paperCardSprite != null) return paperCardSprite;

        int w = 64;
        int h = 64;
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

        int size = 32;
        int borderThickness = 4;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[size * size];
        Color32 white = new Color32(255, 255, 255, 255);
        Color32 clear = new Color32(0, 0, 0, 0);

        for (int y = 0; y < size; y++)
        {
            bool yBorder = y < borderThickness || y >= size - borderThickness;
            for (int x = 0; x < size; x++)
            {
                bool isBorder = yBorder || x < borderThickness || x >= size - borderThickness;
                pixels[y * size + x] = isBorder ? white : clear;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        borderFrameSprite = Sprite.Create(
            tex,
            new Rect(0, 0, size, size),
            new Vector2(0.5f, 0.5f),
            100f,
            0,
            SpriteMeshType.FullRect,
            new Vector4(borderThickness, borderThickness, borderThickness, borderThickness)
        );
        return borderFrameSprite;
    }

    void OnDestroy()
    {
        if (isOpen && pauseGameWhenOpen)
        {
            Time.timeScale = 1f;
        }
    }
}