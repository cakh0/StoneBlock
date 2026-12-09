using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;
using FMODUnity;
using FMOD.Studio;

public class CupheadSettingsUI : MonoBehaviour
{
    public const string BGM_PREF_KEY = "Settings_BGM_Volume";
    public const string SFX_PREF_KEY = "Settings_SFX_Volume";
    public const string SHADOW_PREF_KEY = "Settings_Character_Shadow";

    private enum MenuPage
    {
        Main,
        Audio,
        Visual,
        Controls
    }

    [Header("Nút Pause trên UI Canvas")]
    [Tooltip("Kéo Button Pause trong Canvas chính vào đây (tự tìm theo tên Pause nếu để trống)")]
    public Button pauseButton;

    [Header("Phím mở/đóng & Font chữ")]
    public KeyCode togglePauseKey = KeyCode.Escape;
    [Tooltip("Tự động lấy font từ Text trên Canvas nếu để trống")]
    public TMP_FontAsset customVintageFont;
    public bool pauseGameWhenOpen = true;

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
    private GraphicRaycaster overlayRaycaster;

    private GameObject mainPageContainer;
    private GameObject audioPageContainer;
    private GameObject visualPageContainer;
    private GameObject controlsPageContainer;

    private readonly List<TextMeshProUGUI> mainMenuLabels = new List<TextMeshProUGUI>(5);
    private int selectedMainIndex = 0;
    private int selectedAudioRow = 0;
    private MenuPage currentPage = MenuPage.Main;
    private bool isOpen = false;

    private Slider bgmSlider;
    private Slider sfxSlider;
    private TextMeshProUGUI bgmTitleLabel;
    private TextMeshProUGUI sfxTitleLabel;
    private TextMeshProUGUI bgmValueLabel;
    private TextMeshProUGUI sfxValueLabel;
    private TextMeshProUGUI shadowToggleLabel;

    private float bgmVolume = 1f;
    private float sfxVolume = 1f;
    private bool shadowsEnabled = true;

    private bool hasCapturedBaseVolumes = false;
    private float baseCommonBgm = 1f;
    private float baseBossBgm = 1f;
    private float baseHitSfx = 1f;
    private float baseGameplaySfx = 1f;
    private float baseBossSfx = 1f;
    private float baseUiEndSfx = 1f;

    private bool hasCachedVcas = false;
    private VCA cachedBgmVca;
    private VCA cachedSfxVca;

    private static Sprite paperCardSprite;
    private static Sprite borderFrameSprite;

    void Start()
    {
        bgmVolume = PlayerPrefs.GetFloat(BGM_PREF_KEY, 1f);
        sfxVolume = PlayerPrefs.GetFloat(SFX_PREF_KEY, 1f);
        shadowsEnabled = PlayerPrefs.GetInt(SHADOW_PREF_KEY, 1) == 1;

        BuildVintageSettingsUI();
        BindCanvasPauseButton();
        ApplyAudioSettings();
        ApplyShadowSetting();
        CloseSettings(false);
    }

    [ContextMenu("Tạo sẵn UI trong Scene để xem trước")]
    public void BuildInEditorPreview()
    {
        BuildVintageSettingsUI();
        SetOverlayVisible(true);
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
            if (string.Equals(current.name, ancestorName, System.StringComparison.OrdinalIgnoreCase))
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
            if (child != parent && string.Equals(child.name, targetName, System.StringComparison.OrdinalIgnoreCase))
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
            if (!isOpen)
            {
                OpenSettings();
            }
            else if (currentPage != MenuPage.Main)
            {
                SwitchPage(MenuPage.Main);
            }
            else
            {
                CloseSettings(true);
            }
            return;
        }

        if (!isOpen) return;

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
            SwitchPage(MenuPage.Main);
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
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W) ||
            Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
        {
            selectedAudioRow = 1 - selectedAudioRow;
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
            SwitchPage(MenuPage.Main);
        }
    }

    private void AdjustSelectedSlider(float delta)
    {
        if (selectedAudioRow == 0 && bgmSlider != null)
            bgmSlider.value = Mathf.Clamp01(bgmSlider.value + delta);
        else if (selectedAudioRow == 1 && sfxSlider != null)
            sfxSlider.value = Mathf.Clamp01(sfxSlider.value + delta);
    }

    private void RefreshAudioRowHighlight()
    {
        if (bgmTitleLabel != null)
            bgmTitleLabel.color = (selectedAudioRow == 0) ? selectedItemColor : normalItemColor;
        if (sfxTitleLabel != null)
            sfxTitleLabel.color = (selectedAudioRow == 1) ? selectedItemColor : normalItemColor;
    }

    public void ToggleSettings()
    {
        if (isOpen) CloseSettings(true);
        else OpenSettings();
    }

    public void OpenSettings()
    {
        if (overlayRoot == null) BuildVintageSettingsUI();

        SetOverlayVisible(true);
        overlayRoot.transform.SetAsLastSibling();
        isOpen = true;
        selectedMainIndex = 0;
        SwitchPage(MenuPage.Main);

        if (pauseGameWhenOpen)
        {
            Time.timeScale = 0f;
        }
    }

    public void CloseSettings(bool savePrefs = true)
    {
        SetOverlayVisible(false);

        isOpen = false;
        if (pauseGameWhenOpen)
        {
            Time.timeScale = 1f;
        }

        if (savePrefs)
        {
            PlayerPrefs.Save();
        }
    }

    private void SwitchPage(MenuPage page)
    {
        currentPage = page;
        if (mainPageContainer != null) mainPageContainer.SetActive(page == MenuPage.Main);
        if (audioPageContainer != null) audioPageContainer.SetActive(page == MenuPage.Audio);
        if (visualPageContainer != null) visualPageContainer.SetActive(page == MenuPage.Visual);
        if (controlsPageContainer != null) controlsPageContainer.SetActive(page == MenuPage.Controls);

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
        switch (index)
        {
            case 0: // AUDIO
                SwitchPage(MenuPage.Audio);
                break;
            case 1: // VISUAL
                SwitchPage(MenuPage.Visual);
                break;
            case 2: // CONTROLS
                SwitchPage(MenuPage.Controls);
                break;
            case 3: // RESTART
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                break;
            case 4: // BACK
                CloseSettings(true);
                break;
        }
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

        // 1. Tách Sub-Canvas riêng để thao tác trong Settings không làm rebuild Canvas HUD chính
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
        overlayRaycaster = overlayRoot.AddComponent<GraphicRaycaster>();

        Image backdropImg = overlayRoot.AddComponent<Image>();
        backdropImg.color = backdropDimColor;
        backdropImg.raycastTarget = true;

        // 2. Viền bóng nhẹ phía sau thẻ (thay cho component Shadow tốn gấp đôi đỉnh lưới)
        GameObject shadowPlate = new GameObject("CardShadowPlate");
        shadowPlate.transform.SetParent(overlayRoot.transform, false);
        RectTransform shadowRect = shadowPlate.AddComponent<RectTransform>();
        shadowRect.anchorMin = new Vector2(0.5f, 0.5f);
        shadowRect.anchorMax = new Vector2(0.5f, 0.5f);
        shadowRect.sizeDelta = new Vector2(720f, 430f);
        shadowRect.anchoredPosition = new Vector2(10f, -12f);
        Image shadowImg = shadowPlate.AddComponent<Image>();
        shadowImg.color = new Color(0f, 0f, 0f, 0.65f);
        shadowImg.raycastTarget = false;

        // 3. Thẻ giấy cổ điển ở chính giữa màn hình
        GameObject cardObj = new GameObject("VintageTitleCard");
        cardObj.transform.SetParent(overlayRoot.transform, false);
        RectTransform cardRect = cardObj.AddComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.sizeDelta = new Vector2(720f, 430f);
        cardRect.anchoredPosition = Vector2.zero;

        Image paperImg = cardObj.AddComponent<Image>();
        paperImg.sprite = GetPaperTextureSprite();
        paperImg.type = Image.Type.Simple;
        paperImg.color = cardPaperColor;
        paperImg.raycastTarget = false;

        // 4. Khung viền đôi bên trong thẻ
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

        // 5. Dòng bản quyền chân thẻ
        BuildCardFooter(cardObj.transform);

        // 6. Các trang nội dung bên trong thẻ
        mainPageContainer = CreatePageContainer("MainMenuPage", cardObj.transform);
        audioPageContainer = CreatePageContainer("AudioPage", cardObj.transform);
        visualPageContainer = CreatePageContainer("VisualPage", cardObj.transform);
        controlsPageContainer = CreatePageContainer("ControlsPage", cardObj.transform);

        BuildMainMenuPage(mainPageContainer.transform);
        BuildAudioPage(audioPageContainer.transform);
        BuildVisualPage(visualPageContainer.transform);
        BuildControlsPage(controlsPageContainer.transform);
    }

    private GameObject CreatePageContainer(string pageName, Transform parent)
    {
        GameObject page = new GameObject(pageName);
        page.transform.SetParent(parent, false);
        RectTransform rect = page.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(36f, 54f);
        rect.offsetMax = new Vector2(-36f, -26f);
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
        VerticalLayoutGroup vlg = parent.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = 8f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        string[] items = { "AUDIO", "VISUAL", "CONTROLS", "RESTART", "BACK" };

        for (int i = 0; i < items.Length; i++)
        {
            int capturedIndex = i;
            GameObject itemObj = new GameObject($"Item_{items[i]}");
            itemObj.transform.SetParent(parent, false);
            RectTransform itemRect = itemObj.AddComponent<RectTransform>();
            itemRect.sizeDelta = new Vector2(560f, 52f);

            Image hitArea = itemObj.AddComponent<Image>();
            hitArea.color = new Color(1f, 1f, 1f, 0.005f);
            hitArea.raycastTarget = true;

            Button btn = itemObj.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                selectedMainIndex = capturedIndex;
                RefreshMainMenuHighlight();
                ExecuteMainMenuSelection(capturedIndex);
            });

            EventTrigger trigger = itemObj.AddComponent<EventTrigger>();
            EventTrigger.Entry enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enterEntry.callback.AddListener(_ =>
            {
                selectedMainIndex = capturedIndex;
                RefreshMainMenuHighlight();
            });
            trigger.triggers.Add(enterEntry);

            TextMeshProUGUI label = CreateVintageText("Label", itemObj.transform, items[i], 38f, normalItemColor, FontStyles.Bold);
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
        VerticalLayoutGroup vlg = parent.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = 18f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        TextMeshProUGUI title = CreateVintageText("Header", parent, "AUDIO", 38f, selectedItemColor, FontStyles.Bold);
        title.characterSpacing = 3f;
        title.GetComponent<RectTransform>().sizeDelta = new Vector2(560f, 50f);

        bgmSlider = CreateVintageSliderRow(parent, "BGM", bgmVolume, out bgmTitleLabel, out bgmValueLabel, val =>
        {
            selectedAudioRow = 0;
            RefreshAudioRowHighlight();
            bgmVolume = val;
            PlayerPrefs.SetFloat(BGM_PREF_KEY, bgmVolume);
            ApplyAudioSettings();
        });

        sfxSlider = CreateVintageSliderRow(parent, "SFX", sfxVolume, out sfxTitleLabel, out sfxValueLabel, val =>
        {
            selectedAudioRow = 1;
            RefreshAudioRowHighlight();
            sfxVolume = val;
            PlayerPrefs.SetFloat(SFX_PREF_KEY, sfxVolume);
            ApplyAudioSettings();
        });

        CreateSubMenuBackButton(parent);
    }

    private Slider CreateVintageSliderRow(Transform parent, string titleText, float initialValue, out TextMeshProUGUI titleLabel, out TextMeshProUGUI percentText, UnityEngine.Events.UnityAction<float> onChanged)
    {
        GameObject row = new GameObject($"Row_{titleText}");
        row.transform.SetParent(parent, false);
        RectTransform rowRect = row.AddComponent<RectTransform>();
        rowRect.sizeDelta = new Vector2(560f, 54f);

        titleLabel = CreateVintageText("Title", row.transform, titleText, 30f, normalItemColor, FontStyles.Bold);
        titleLabel.alignment = TextAlignmentOptions.Left;
        RectTransform nameRect = titleLabel.GetComponent<RectTransform>();
        nameRect.anchorMin = new Vector2(0f, 0f);
        nameRect.anchorMax = new Vector2(0.24f, 1f);
        nameRect.offsetMin = Vector2.zero;
        nameRect.offsetMax = Vector2.zero;

        GameObject sliderObj = new GameObject("Slider");
        sliderObj.transform.SetParent(row.transform, false);
        RectTransform sliderRect = sliderObj.AddComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0.26f, 0.2f);
        sliderRect.anchorMax = new Vector2(0.80f, 0.8f);
        sliderRect.offsetMin = Vector2.zero;
        sliderRect.offsetMax = Vector2.zero;

        Slider slider = sliderObj.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;

        GameObject bgObj = new GameObject("TrackBackground");
        bgObj.transform.SetParent(sliderObj.transform, false);
        RectTransform bgRect = bgObj.AddComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0f, 0.35f);
        bgRect.anchorMax = new Vector2(1f, 0.65f);
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        Image bgImg = bgObj.AddComponent<Image>();
        bgImg.color = new Color(cardBorderColor.r, cardBorderColor.g, cardBorderColor.b, 0.28f);
        bgImg.raycastTarget = true;

        GameObject fillArea = new GameObject("FillArea");
        fillArea.transform.SetParent(sliderObj.transform, false);
        RectTransform fillAreaRect = fillArea.AddComponent<RectTransform>();
        fillAreaRect.anchorMin = new Vector2(0f, 0.35f);
        fillAreaRect.anchorMax = new Vector2(1f, 0.65f);
        fillAreaRect.offsetMin = Vector2.zero;
        fillAreaRect.offsetMax = Vector2.zero;

        GameObject fillObj = new GameObject("Fill");
        fillObj.transform.SetParent(fillArea.transform, false);
        RectTransform fillRect = fillObj.AddComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        Image fillImg = fillObj.AddComponent<Image>();
        fillImg.color = selectedItemColor;
        fillImg.raycastTarget = false;
        slider.fillRect = fillRect;

        GameObject handleArea = new GameObject("HandleSlideArea");
        handleArea.transform.SetParent(sliderObj.transform, false);
        RectTransform handleAreaRect = handleArea.AddComponent<RectTransform>();
        handleAreaRect.anchorMin = Vector2.zero;
        handleAreaRect.anchorMax = Vector2.one;
        handleAreaRect.offsetMin = Vector2.zero;
        handleAreaRect.offsetMax = Vector2.zero;

        GameObject handleObj = new GameObject("Handle");
        handleObj.transform.SetParent(handleArea.transform, false);
        RectTransform handleRect = handleObj.AddComponent<RectTransform>();
        handleRect.sizeDelta = new Vector2(22f, 36f);
        Image handleImg = handleObj.AddComponent<Image>();
        handleImg.color = cardBorderColor;
        handleImg.raycastTarget = true;
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImg;

        percentText = CreateVintageText("Value", row.transform, $"{Mathf.RoundToInt(initialValue * 100f)}%", 26f, normalItemColor, FontStyles.Bold);
        percentText.alignment = TextAlignmentOptions.Right;
        RectTransform valRect = percentText.GetComponent<RectTransform>();
        valRect.anchorMin = new Vector2(0.82f, 0f);
        valRect.anchorMax = new Vector2(1f, 1f);
        valRect.offsetMin = Vector2.zero;
        valRect.offsetMax = Vector2.zero;

        TextMeshProUGUI capturedPercentText = percentText;
        slider.SetValueWithoutNotify(initialValue);
        slider.onValueChanged.AddListener(v =>
        {
            if (capturedPercentText != null)
                capturedPercentText.text = $"{Mathf.RoundToInt(v * 100f)}%";
            onChanged?.Invoke(v);
        });

        return slider;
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

    private void CreateSubMenuBackButton(Transform parent)
    {
        GameObject backObj = new GameObject("BackBtn");
        backObj.transform.SetParent(parent, false);
        backObj.AddComponent<RectTransform>().sizeDelta = new Vector2(560f, 52f);

        Image hit = backObj.AddComponent<Image>();
        hit.color = new Color(1f, 1f, 1f, 0.005f);
        hit.raycastTarget = true;

        TextMeshProUGUI lbl = CreateVintageText("Label", backObj.transform, "BACK", 34f, selectedItemColor, FontStyles.Bold);
        lbl.characterSpacing = 3f;
        RectTransform lblRect = lbl.GetComponent<RectTransform>();
        lblRect.anchorMin = Vector2.zero;
        lblRect.anchorMax = Vector2.one;
        lblRect.offsetMin = Vector2.zero;
        lblRect.offsetMax = Vector2.zero;

        Button btn = backObj.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(() => SwitchPage(MenuPage.Main));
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
        if (GameFlowManager.Instance != null)
        {
            GameFlowManager gfm = GameFlowManager.Instance;
            if (!hasCapturedBaseVolumes)
            {
                baseCommonBgm = Mathf.Max(0.01f, gfm.commonBgmVolume);
                baseBossBgm = Mathf.Max(0.01f, gfm.bossBgmVolume);
                baseHitSfx = Mathf.Max(0.01f, gfm.hitSfxVolume);
                baseGameplaySfx = Mathf.Max(0.01f, gfm.gameplaySfxVolume);
                baseBossSfx = Mathf.Max(0.01f, gfm.bossSfxVolume);
                baseUiEndSfx = Mathf.Max(0.01f, gfm.uiEndVolume);
                hasCapturedBaseVolumes = true;
            }

            gfm.commonBgmVolume = baseCommonBgm * bgmVolume;
            gfm.bossBgmVolume = baseBossBgm * bgmVolume;
            gfm.hitSfxVolume = baseHitSfx * sfxVolume;
            gfm.gameplaySfxVolume = baseGameplaySfx * sfxVolume;
            gfm.bossSfxVolume = baseBossSfx * sfxVolume;
            gfm.uiEndVolume = baseUiEndSfx * sfxVolume;

            gfm.ApplyCurrentBgmVolume();
        }

        EnsureVcasCached();
        if (cachedBgmVca.isValid()) cachedBgmVca.setVolume(bgmVolume);
        if (cachedSfxVca.isValid()) cachedSfxVca.setVolume(sfxVolume);
    }

    private void ApplyShadowSetting()
    {
        CharacterShadow[] allShadows = FindObjectsByType<CharacterShadow>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allShadows.Length; i++)
        {
            if (allShadows[i] != null) allShadows[i].enabled = shadowsEnabled;
        }
    }

    private static Sprite GetPaperTextureSprite()
    {
        if (paperCardSprite != null) return paperCardSprite;

        int w = 64;
        int h = 64;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[w * h];

        Random.State oldState = Random.state;
        Random.InitState(1930);

        for (int y = 0; y < h; y++)
        {
            float edgeY = Mathf.Abs((y / (float)(h - 1)) * 2f - 1f);
            for (int x = 0; x < w; x++)
            {
                float grain = Random.Range(0.95f, 1.0f);
                float edgeX = Mathf.Abs((x / (float)(w - 1)) * 2f - 1f);
                float vignette = 1f - 0.06f * Mathf.Pow(Mathf.Max(edgeX, edgeY), 3f);
                byte shade = (byte)Mathf.RoundToInt(Mathf.Clamp01(grain * vignette) * 255f);
                pixels[y * w + x] = new Color32(shade, shade, shade, 255);
            }
        }
        Random.state = oldState;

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