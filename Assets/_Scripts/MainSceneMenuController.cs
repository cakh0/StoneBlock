using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;
using FMODUnity;
using FMOD.Studio;

public class MainSceneMenuController : MonoBehaviour
{
    [Header("Scene khi bấm START (Vào trận đấu) & ESC (Quay về HomeScene)")]
    public string gameplaySceneName = "MainGameplay";
    public string titleHomeSceneName = "HomeScene";

    [Header("Tự động tạo UI START / OPTIONS / EXIT chính giữa màn hình")]
    public bool autoBuildCupheadCenterMenu = true;
    public Canvas targetCanvas;
    [Tooltip("Dịch chuyển vị trí cụm menu so với tâm màn hình")]
    public Vector2 menuCenterOffset = new Vector2(0f, 95f);
    public TMP_FontAsset vintageFont;
    public float menuFontSize = 54f;
    public float itemSpacing = 10f;

    [Header("Tùy chọn: Gán sẵn 3 nút nếu muốn tự dựng tay")]
    public Button startButton;
    public Button optionsButton;
    public Button exitButton;

    [Header("Kết nối bảng Options")]
    public GameObject optionsPanel;
    public MonoBehaviour cupheadSettingsComponent;

    [Header("Màu chữ chuẩn Cuphead")]
    public Color selectedTextColor = new Color(1f, 0.99f, 0.95f, 1f);
    public Color unselectedTextColor = new Color(0.54f, 0.51f, 0.47f, 1f);

    [Header("Âm thanh FMOD Menu (Tùy chọn)")]
    public EventReference menuMoveSfx;
    public EventReference menuConfirmSfx;
    public EventReference menuBackSfx;

    private Button[] menuButtons;
    private TextMeshProUGUI[] menuLabels;
    private RectTransform[] menuItemRects;
    private int currentIndex = 0;
    private bool isTransitioning = false;

    void OnEnable()
    {
        isTransitioning = false;
        Time.timeScale = 1f;
    }

    void Start()
    {
        isTransitioning = false;
        Time.timeScale = 1f;
        EnsureSingleActiveEventSystem();

        ResolveCanvasAndFont();
        ResolveCupheadSettings();

        // Ẩn tiêu đề EGGJIRA và "Press Any Button" của HomeScene nếu còn sót trong MainScene
        if (targetCanvas != null)
        {
            Transform legacyRoot = targetCanvas.transform.Find("CupheadHomeRoot");
            if (legacyRoot != null) legacyRoot.gameObject.SetActive(false);
        }

        if (autoBuildCupheadCenterMenu && (startButton == null || optionsButton == null || exitButton == null))
        {
            BuildCenteredCupheadMenu();
        }

        BindMenuItems();
    }

    private void EnsureSingleActiveEventSystem()
    {
        EventSystem[] systems = FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (systems.Length == 0)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
            return;
        }

        EventSystem primary = EventSystem.current != null ? EventSystem.current : systems[0];
        if (!primary.gameObject.activeSelf) primary.gameObject.SetActive(true);
        primary.enabled = true;

        for (int i = 0; i < systems.Length; i++)
        {
            if (systems[i] != null && systems[i] != primary)
            {
                systems[i].gameObject.SetActive(false);
            }
        }
    }

    void Update()
    {
        if (isTransitioning) return;

        // Khóa điều hướng khi Tutorial đang mở (hoặc vừa đóng trong 0.2s) hoặc bảng chọn Stage/Booster đang mở
        if (CupheadTutorialPopup.IsTutorialOpen || CupheadTutorialPopup.WasRecentlyClosed(0.2f))
            return;

        if (HomeScreenController.IsStageBoosterSelectionOpen)
            return;

        if (IsOptionsOpen())
            return;

        if (Input.GetKeyDown(KeyCode.Escape) && !string.IsNullOrEmpty(titleHomeSceneName))
        {
            PlayOneShot(menuBackSfx);
            isTransitioning = true;
            CupheadLoadingTransition.LoadScene(titleHomeSceneName);
            return;
        }

        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
            MoveSelection(-1);
        else if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
            MoveSelection(1);
        else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Z))
            TriggerSelection();
    }

    private void ResolveCanvasAndFont()
    {
        if (targetCanvas == null)
        {
            GameObject hc = GameObject.Find("HomeCanvas");
            if (hc != null) targetCanvas = hc.GetComponent<Canvas>();
        }

        if (targetCanvas == null)
        {
            Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Canvas c in canvases)
            {
                if (c != null && c.isRootCanvas && c.gameObject.name != "CupheadFilmOverlayCanvas" && c.gameObject.name != "CupheadStageBoosterCanvas")
                {
                    targetCanvas = c;
                    break;
                }
            }
        }

        if (vintageFont == null && targetCanvas != null)
        {
            TextMeshProUGUI sample = targetCanvas.GetComponentInChildren<TextMeshProUGUI>(true);
            if (sample != null) vintageFont = sample.font;
        }
    }

    private void ResolveCupheadSettings()
    {
        if (cupheadSettingsComponent == null)
        {
            MonoBehaviour[] allScripts = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (MonoBehaviour mb in allScripts)
            {
                if (mb != null && mb.GetType().Name.IndexOf("CupheadSettings", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    cupheadSettingsComponent = mb;
                    break;
                }
            }
        }

        if (optionsPanel == null && targetCanvas != null)
        {
            Transform pauseTf = targetCanvas.transform.Find("Pause");
            if (pauseTf != null) optionsPanel = pauseTf.gameObject;
        }
    }

    private void BuildCenteredCupheadMenu()
    {
        if (targetCanvas == null) return;

        Transform existing = targetCanvas.transform.Find("CupheadCenterMainMenu");
        if (existing != null) Destroy(existing.gameObject);

        GameObject rootObj = new GameObject("CupheadCenterMainMenu");
        rootObj.transform.SetParent(targetCanvas.transform, false);

        RectTransform rootRect = rootObj.AddComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = menuCenterOffset;
        rootRect.sizeDelta = new Vector2(460f, 260f);

        VerticalLayoutGroup vlg = rootObj.AddComponent<VerticalLayoutGroup>();
        vlg.childAlignment = TextAnchor.MiddleCenter;
        vlg.spacing = itemSpacing;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = true;

        startButton = CreateCupheadTextButton(rootObj.transform, "StartButton", "START");
        optionsButton = CreateCupheadTextButton(rootObj.transform, "OptionsButton", "OPTIONS");
        exitButton = CreateCupheadTextButton(rootObj.transform, "ExitButton", "EXIT");

        if (targetCanvas.transform.Find("CupheadConfirmPrompt") == null)
        {
            GameObject confirmObj = new GameObject("CupheadConfirmPrompt");
            confirmObj.transform.SetParent(targetCanvas.transform, false);
            RectTransform cRect = confirmObj.AddComponent<RectTransform>();
            cRect.anchorMin = new Vector2(1f, 0f);
            cRect.anchorMax = new Vector2(1f, 0f);
            cRect.pivot = new Vector2(1f, 0f);
            cRect.sizeDelta = new Vector2(400f, 56f);
            cRect.anchoredPosition = new Vector2(-42f, 28f);

            TextMeshProUGUI cTmp = confirmObj.AddComponent<TextMeshProUGUI>();
            if (vintageFont != null) cTmp.font = vintageFont;
            cTmp.text = "CONFIRM [ENTER]";
            cTmp.fontSize = 28f;
            cTmp.fontStyle = FontStyles.Bold;
            cTmp.alignment = TextAlignmentOptions.BottomRight;
            cTmp.color = new Color(0.95f, 0.92f, 0.85f, 0.92f);
            cTmp.raycastTarget = false;

            Shadow cShadow = confirmObj.AddComponent<Shadow>();
            cShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            cShadow.effectDistance = new Vector2(2f, -2f);
        }
    }

    private Button CreateCupheadTextButton(Transform parent, string objName, string labelText)
    {
        GameObject btnObj = new GameObject(objName);
        btnObj.transform.SetParent(parent, false);

        Image hitImg = btnObj.AddComponent<Image>();
        hitImg.color = new Color(0f, 0f, 0f, 0f);

        Button btn = btnObj.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;

        GameObject txtObj = new GameObject("Label");
        txtObj.transform.SetParent(btnObj.transform, false);
        RectTransform txtRect = txtObj.AddComponent<RectTransform>();
        txtRect.anchorMin = Vector2.zero;
        txtRect.anchorMax = Vector2.one;
        txtRect.offsetMin = Vector2.zero;
        txtRect.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = txtObj.AddComponent<TextMeshProUGUI>();
        if (vintageFont != null) tmp.font = vintageFont;
        tmp.text = labelText;
        tmp.fontSize = menuFontSize;
        tmp.fontStyle = FontStyles.Bold;
        tmp.characterSpacing = 4f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = unselectedTextColor;
        tmp.raycastTarget = false;

        Shadow shadow = txtObj.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
        shadow.effectDistance = new Vector2(3f, -3f);

        Outline outline = txtObj.AddComponent<Outline>();
        outline.effectColor = new Color(0.05f, 0.04f, 0.03f, 0.85f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        return btn;
    }

    private void BindMenuItems()
    {
        menuButtons = new Button[] { startButton, optionsButton, exitButton };
        menuLabels = new TextMeshProUGUI[menuButtons.Length];
        menuItemRects = new RectTransform[menuButtons.Length];

        for (int i = 0; i < menuButtons.Length; i++)
        {
            Button btn = menuButtons[i];
            if (btn == null) continue;

            menuLabels[i] = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            menuItemRects[i] = btn.GetComponent<RectTransform>();

            int capturedIdx = i;
            EventTrigger trigger = btn.gameObject.GetComponent<EventTrigger>();
            if (trigger == null) trigger = btn.gameObject.AddComponent<EventTrigger>();
            trigger.triggers.Clear();

            EventTrigger.Entry enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enterEntry.callback.AddListener(_ => SetSelectedIndex(capturedIdx, true));
            trigger.triggers.Add(enterEntry);
        }

        if (startButton != null)
        {
            startButton.onClick.RemoveAllListeners();
            startButton.onClick.AddListener(OnClickStart);
        }
        if (optionsButton != null)
        {
            optionsButton.onClick.RemoveAllListeners();
            optionsButton.onClick.AddListener(OnClickOptions);
        }
        if (exitButton != null)
        {
            exitButton.onClick.RemoveAllListeners();
            exitButton.onClick.AddListener(OnClickExit);
        }

        SetSelectedIndex(0, false);
    }

    private void MoveSelection(int delta)
    {
        if (menuButtons == null || menuButtons.Length == 0) return;
        int next = (currentIndex + delta + menuButtons.Length) % menuButtons.Length;
        SetSelectedIndex(next, true);
    }

    private void SetSelectedIndex(int index, bool playSfx)
    {
        if (menuButtons == null || index < 0 || index >= menuButtons.Length) return;
        bool changed = currentIndex != index;
        currentIndex = index;

        for (int i = 0; i < menuButtons.Length; i++)
        {
            bool isSelected = (i == currentIndex);
            if (menuLabels[i] != null)
                menuLabels[i].color = isSelected ? selectedTextColor : unselectedTextColor;
            if (menuItemRects[i] != null)
                menuItemRects[i].localScale = isSelected ? Vector3.one * 1.06f : Vector3.one;
        }

        if (changed && playSfx) PlayOneShot(menuMoveSfx);
    }

    private void TriggerSelection()
    {
        if (menuButtons == null || currentIndex < 0 || currentIndex >= menuButtons.Length) return;
        if (menuButtons[currentIndex] != null) menuButtons[currentIndex].onClick.Invoke();
    }

    public void OnClickStart()
    {
        if (isTransitioning) return;

        PlayOneShot(menuConfirmSfx);

        // Gọi qua HomeScreenController để mở chọn Stage/Booster hoặc vào trận
        HomeScreenController stageController = FindFirstObjectByType<HomeScreenController>();
        if (stageController != null)
        {
            stageController.StartGame();
            // Chỉ khóa isTransitioning nếu thực sự đang chuyển scene (không mở popup chọn màn)
            if (!HomeScreenController.IsStageBoosterSelectionOpen)
            {
                isTransitioning = true;
            }
            return;
        }

        isTransitioning = true;
        CupheadLoadingTransition.LoadScene(gameplaySceneName, "", true);
    }

    public void OnClickOptions()
    {
        PlayOneShot(menuConfirmSfx);
        ResolveCupheadSettings();

        if (cupheadSettingsComponent != null)
        {
            string[] openMethodNames = { "OpenSettings", "ShowSettings", "ToggleSettings", "Open", "Show", "OpenPanel" };
            Type t = cupheadSettingsComponent.GetType();
            foreach (string mName in openMethodNames)
            {
                MethodInfo m = t.GetMethod(mName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (m != null && m.GetParameters().Length == 0)
                {
                    m.Invoke(cupheadSettingsComponent, null);
                    return;
                }
            }
        }

        if (optionsPanel != null)
        {
            optionsPanel.SetActive(true);
            optionsPanel.transform.SetAsLastSibling();
        }
    }

    private bool IsOptionsOpen()
    {
        if (optionsPanel != null && optionsPanel.activeInHierarchy) return true;

        if (cupheadSettingsComponent != null)
        {
            Type t = cupheadSettingsComponent.GetType();
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

            PropertyInfo prop = t.GetProperty("IsOpen", flags) ?? t.GetProperty("isOpen", flags);
            if (prop != null && prop.PropertyType == typeof(bool))
                return (bool)prop.GetValue(cupheadSettingsComponent);

            FieldInfo field = t.GetField("isOpen", flags) ?? t.GetField("IsOpen", flags);
            if (field != null && field.FieldType == typeof(bool))
                return (bool)field.GetValue(cupheadSettingsComponent);
        }

        return false;
    }

    private void CloseOptions()
    {
        PlayOneShot(menuBackSfx);

        if (cupheadSettingsComponent != null)
        {
            string[] closeMethodNames = { "CloseSettings", "HideSettings", "Close", "Hide", "ClosePanel" };
            Type t = cupheadSettingsComponent.GetType();
            foreach (string mName in closeMethodNames)
            {
                MethodInfo m = t.GetMethod(mName, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (m != null && m.GetParameters().Length == 0)
                {
                    m.Invoke(cupheadSettingsComponent, null);
                    return;
                }
            }
        }

        if (optionsPanel != null) optionsPanel.SetActive(false);
    }

    public void OnClickExit()
    {
        PlayOneShot(menuConfirmSfx);
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void PlayOneShot(EventReference sfx)
    {
        if (sfx.IsNull) return;
        try
        {
            EventInstance inst = RuntimeManager.CreateInstance(sfx);
            if (inst.isValid())
            {
                inst.start();
                inst.release();
            }
        }
        catch { }
    }
}
