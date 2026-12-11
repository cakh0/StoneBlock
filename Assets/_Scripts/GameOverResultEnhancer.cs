using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using FMODUnity;
using FMOD.Studio;

public class GameOverResultEnhancer : MonoBehaviour
{
    [Header("1. Sprite hiển thị trên bảng THE RESULT")]
    [Tooltip("Kéo Sprite nhân vật/poster vào đây (để trống sẽ tự lấy Sprite từ Player)")]
    public Sprite resultCharacterSprite;
    [Tooltip("Kéo trực tiếp khung trắng bên trái trên GameOverPanel vào đây (tự tìm nếu để trống)")]
    public Graphic targetPortraitGraphic;

    [Header("2. GameOverPanel & 2 nút RESTART / HOME")]
    [Tooltip("Kéo GameOverPanel vào đây (tự tìm nếu để trống)")]
    public RectTransform gameOverPanelRect;
    public Button restartButton;
    public Button homeButton;
    public string homeSceneName = "HomeScene";
#if UNITY_EDITOR
    public UnityEditor.SceneAsset homeSceneAsset;
#endif
    [SerializeField, HideInInspector] private string homeScenePath = "";

    [Header("3. Tỉ lệ kích thước & khoảng cách tính theo GameOverPanel")]
    [Tooltip("Tỉ lệ chiều rộng mỗi nút so với chiều rộng GameOverPanel (VD: 0.14 = 14%)")]
    [Range(0.05f, 0.45f)] public float buttonWidthRatio = 0.14f;
    [Tooltip("Tỉ lệ chiều cao mỗi nút so với chiều cao GameOverPanel (0 = giữ chiều cao nút gốc)")]
    [Range(0f, 0.25f)] public float buttonHeightRatio = 0.09f;
    [Tooltip("Tỉ lệ khoảng cách giữa 2 nút so với chiều rộng GameOverPanel (VD: 0.025 = 2.5%)")]
    [Range(0.005f, 0.15f)] public float spacingRatio = 0.025f;
    [Tooltip("Tỉ lệ dịch chuyển trục Y của cặp nút so với chiều cao GameOverPanel (0 = giữ vị trí Y hiện tại)")]
    [Range(-0.5f, 0.5f)] public float verticalOffsetRatio = 0f;

    [Header("Giới hạn an toàn (px)")]
    public float minButtonWidth = 130f;
    public float maxButtonWidth = 360f;
    public float minSpacing = 16f;
    public float maxSpacing = 120f;

    private bool isTransitioning = false;
    private bool layoutApplied = false;

#if UNITY_EDITOR
    void OnValidate()
    {
        if (homeSceneAsset != null)
        {
            homeSceneName = homeSceneAsset.name;
            homeScenePath = UnityEditor.AssetDatabase.GetAssetPath(homeSceneAsset);
        }
        layoutApplied = false;
    }
#endif

    void Start()
    {
        CupheadRestartController oldRestart = GetComponent<CupheadRestartController>();
        if (oldRestart != null)
        {
            oldRestart.enabled = false;
        }

        SetupResultPanelElements();
    }

    void LateUpdate()
    {
        if (gameOverPanelRect == null || restartButton == null || homeButton == null)
        {
            FindGameOverReferences();
        }

        if (gameOverPanelRect != null && gameOverPanelRect.gameObject.activeInHierarchy)
        {
            EnsurePortraitHasSprite();

            if (!layoutApplied || restartButton == null || homeButton == null)
            {
                ArrangeRestartAndHomeByPanel();
                layoutApplied = true;
            }
        }
        else
        {
            layoutApplied = false;
        }
    }

    public void SetupResultPanelElements()
    {
        FindGameOverReferences();
        EnsurePortraitHasSprite();
        ArrangeRestartAndHomeByPanel();
        layoutApplied = true;
    }

    private void FindGameOverReferences()
    {
        if (gameOverPanelRect == null && GameFlowManager.Instance != null && GameFlowManager.Instance.gameOverPanel != null)
        {
            gameOverPanelRect = GameFlowManager.Instance.gameOverPanel.GetComponent<RectTransform>();
        }

        if (gameOverPanelRect == null)
        {
            GameObject foundPanel = GameObject.Find("GameOverPanel");
            if (foundPanel != null) gameOverPanelRect = foundPanel.GetComponent<RectTransform>();
        }

        // Lấy trực tiếp từ GameFlowManager nếu đã gán sẵn
        if (GameFlowManager.Instance != null)
        {
            if (restartButton == null && GameFlowManager.Instance.restartButton != null)
                restartButton = GameFlowManager.Instance.restartButton;
            if (homeButton == null && GameFlowManager.Instance.homeButton != null)
                homeButton = GameFlowManager.Instance.homeButton;
        }

        // Tìm theo tên hoặc nhãn trong toàn bộ Button
        Button[] allButtons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Button btn in allButtons)
        {
            if (btn == null) continue;
            string objName = btn.gameObject.name.ToLower();
            TextMeshProUGUI tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            string label = tmp != null ? tmp.text.ToLower() : "";

            if (restartButton == null && (objName.Contains("restart") || label.Contains("restart")))
            {
                restartButton = btn;
            }
            else if (homeButton == null && (objName.Contains("home") || label.Contains("home")))
            {
                if (btn.transform.parent != null &&
                    (btn.transform.parent.name.ToLower().Contains("gameover") ||
                     btn.transform.parent.name.ToLower().Contains("result")))
                {
                    homeButton = btn;
                }
            }
        }

        Button anchorBtn = restartButton != null ? restartButton : homeButton;
        if (gameOverPanelRect == null && anchorBtn != null)
        {
            Transform current = anchorBtn.transform.parent;
            while (current != null)
            {
                string n = current.name.ToLower();
                if (n.Contains("gameover") || n.Contains("result") || n.Contains("endpanel"))
                {
                    gameOverPanelRect = current.GetComponent<RectTransform>();
                    break;
                }
                if (current.GetComponent<Canvas>() != null)
                {
                    gameOverPanelRect = current.GetComponent<RectTransform>();
                    break;
                }
                current = current.parent;
            }
        }

        // Fallback: Lấy 2 nút con (Button và Button (1)) nằm trực tiếp trong GameOverPanel
        if (gameOverPanelRect != null && (restartButton == null || homeButton == null))
        {
            Button[] panelButtons = gameOverPanelRect.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < panelButtons.Length; i++)
            {
                Button b = panelButtons[i];
                if (b == null) continue;
                if (restartButton == null && b != homeButton)
                {
                    restartButton = b;
                }
                else if (homeButton == null && b != restartButton)
                {
                    homeButton = b;
                    break;
                }
            }
        }

        if (targetPortraitGraphic == null && gameOverPanelRect != null)
        {
            Graphic[] graphics = gameOverPanelRect.GetComponentsInChildren<Graphic>(true);
            float bestArea = 0f;

            foreach (Graphic g in graphics)
            {
                if (g == null || g.rectTransform == gameOverPanelRect) continue;
                if (g is TextMeshProUGUI || g is Text) continue;
                if (g.GetComponent<Button>() != null || g.GetComponentInParent<Button>() != null) continue;

                RectTransform rt = g.rectTransform;
                float w = Mathf.Abs(rt.rect.width);
                float h = Mathf.Abs(rt.rect.height);

                if (w > 1300f && h > 750f) continue;

                bool hasNoTexture = (g is Image img && img.sprite == null) ||
                                    (g is RawImage raw && raw.texture == null);

                float area = w * h;
                if (hasNoTexture && area > 15000f && area > bestArea)
                {
                    bestArea = area;
                    targetPortraitGraphic = g;
                }
            }
        }
    }

    private void EnsurePortraitHasSprite()
    {
        if (targetPortraitGraphic == null) return;

        Sprite chosenSprite = resultCharacterSprite;

        if (chosenSprite == null)
        {
            GameObject playerObj = GameObject.Find("Player");
            if (playerObj != null)
            {
                SpriteRenderer[] renderers = playerObj.GetComponentsInChildren<SpriteRenderer>(true);
                for (int i = 0; i < renderers.Length; i++)
                {
                    if (renderers[i] != null && renderers[i].sprite != null &&
                        !renderers[i].gameObject.name.ToLower().Contains("shadow"))
                    {
                        chosenSprite = renderers[i].sprite;
                        break;
                    }
                }
            }
        }

        if (chosenSprite == null) return;

        if (targetPortraitGraphic is Image img)
        {
            img.sprite = chosenSprite;
            img.color = Color.white;
            img.preserveAspect = true;
            img.enabled = true;
        }
        else if (targetPortraitGraphic is RawImage raw && chosenSprite.texture != null)
        {
            raw.texture = chosenSprite.texture;
            raw.color = Color.white;
            raw.enabled = true;
        }
    }

    private void ArrangeRestartAndHomeByPanel()
    {
        if (restartButton == null && homeButton == null) return;

        if (restartButton == null && homeButton != null)
        {
            GameObject restartObj = Instantiate(homeButton.gameObject, homeButton.transform.parent);
            restartObj.name = "RestartButton";
            SetButtonLabel(restartObj, "RESTART");
            restartButton = restartObj.GetComponent<Button>();
        }

        if (homeButton == null && restartButton != null)
        {
            GameObject homeObj = Instantiate(restartButton.gameObject, restartButton.transform.parent);
            homeObj.name = "HomeButton";
            SetButtonLabel(homeObj, "HOME");
            homeButton = homeObj.GetComponent<Button>();
        }

        EnsureButtonVisible(restartButton);
        EnsureButtonVisible(homeButton);

        RectTransform rRect = restartButton.GetComponent<RectTransform>();
        RectTransform hRect = homeButton.GetComponent<RectTransform>();
        RectTransform parentRect = rRect.parent as RectTransform;

        if (rRect.localScale.sqrMagnitude < 0.001f) rRect.localScale = Vector3.one;
        hRect.localScale = rRect.localScale;

        float panelW = gameOverPanelRect != null && Mathf.Abs(gameOverPanelRect.rect.width) > 10f
            ? Mathf.Abs(gameOverPanelRect.rect.width)
            : (parentRect != null ? Mathf.Abs(parentRect.rect.width) : Screen.width);

        float panelH = gameOverPanelRect != null && Mathf.Abs(gameOverPanelRect.rect.height) > 10f
            ? Mathf.Abs(gameOverPanelRect.rect.height)
            : (parentRect != null ? Mathf.Abs(parentRect.rect.height) : Screen.height);

        float computedBtnWidth = Mathf.Clamp(panelW * buttonWidthRatio, minButtonWidth, maxButtonWidth);
        float computedBtnHeight = buttonHeightRatio > 0f
            ? Mathf.Clamp(panelH * buttonHeightRatio, 44f, 140f)
            : Mathf.Max(48f, rRect.sizeDelta.y);
        float computedSpacing = Mathf.Clamp(panelW * spacingRatio, minSpacing, maxSpacing);

        float centerX = 0f;
        if (gameOverPanelRect != null && parentRect != null && gameOverPanelRect != parentRect)
        {
            Vector3 panelWorldCenter = gameOverPanelRect.TransformPoint(gameOverPanelRect.rect.center);
            Vector3 localInParent = parentRect.InverseTransformPoint(panelWorldCenter);
            centerX = localInParent.x;
        }
        else
        {
            centerX = (rRect.anchoredPosition.x + hRect.anchoredPosition.x) * 0.5f;
        }

        float posY = rRect.anchoredPosition.y + (panelH * verticalOffsetRatio);
        float halfSpan = (computedBtnWidth * 0.5f) + (computedSpacing * 0.5f);

        float anchorY = Mathf.Approximately(rRect.anchorMin.y, rRect.anchorMax.y) ? rRect.anchorMin.y : 0.5f;

        rRect.anchorMin = new Vector2(0.5f, anchorY);
        rRect.anchorMax = new Vector2(0.5f, anchorY);
        rRect.pivot = new Vector2(0.5f, 0.5f);
        rRect.sizeDelta = new Vector2(computedBtnWidth, computedBtnHeight);
        rRect.anchoredPosition = new Vector2(centerX - halfSpan, posY);

        hRect.anchorMin = rRect.anchorMin;
        hRect.anchorMax = rRect.anchorMax;
        hRect.pivot = rRect.pivot;
        hRect.sizeDelta = new Vector2(computedBtnWidth, computedBtnHeight);
        hRect.anchoredPosition = new Vector2(centerX + halfSpan, posY);

        SetButtonLabel(restartButton.gameObject, "RESTART");
        SetButtonLabel(homeButton.gameObject, "HOME");

        restartButton.onClick = new Button.ButtonClickedEvent();
        restartButton.onClick.AddListener(RestartGameplayClean);

        homeButton.onClick = new Button.ButtonClickedEvent();
        homeButton.onClick.AddListener(GoToHomeScene);
    }

    private void EnsureButtonVisible(Button btn)
    {
        if (btn == null) return;
        btn.gameObject.SetActive(true);
        btn.interactable = true;
        btn.transform.SetAsLastSibling();

        Image img = btn.GetComponent<Image>();
        if (img != null)
        {
            img.enabled = true;
            img.raycastTarget = true;
            if (img.color.a < 0.05f)
            {
                Color c = img.color;
                c.a = 1f;
                img.color = c;
            }
        }
    }

    private void SetButtonLabel(GameObject btnObj, string text)
    {
        TextMeshProUGUI tmp = btnObj.GetComponentInChildren<TextMeshProUGUI>(true);
        if (tmp != null)
        {
            tmp.gameObject.SetActive(true);
            tmp.enabled = true;
            tmp.text = text;
            if (tmp.color.a < 0.05f)
            {
                Color c = tmp.color;
                c.a = 1f;
                tmp.color = c;
            }
            return;
        }
        Text legacy = btnObj.GetComponentInChildren<Text>(true);
        if (legacy != null)
        {
            legacy.gameObject.SetActive(true);
            legacy.enabled = true;
            legacy.text = text;
        }
    }

    public void RestartGameplayClean()
    {
        if (isTransitioning) return;
        isTransitioning = true;

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.StopAndReleaseEndAudio(true);
            GameFlowManager.Instance.StopBGMImmediate();
        }
        StopAllFmodAudioSafe();

        CupheadLoadingTransition.RestartCurrentScene();
    }

    public void GoToHomeScene()
    {
        string targetName = !string.IsNullOrEmpty(homeSceneName) ? homeSceneName : "HomeScene";
        LoadCleanScene(targetName, homeScenePath);
    }

    private void LoadCleanScene(string sceneName, string scenePath)
    {
        if (isTransitioning) return;
        isTransitioning = true;

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.StopAndReleaseEndAudio(true);
            GameFlowManager.Instance.StopBGMImmediate();
        }
        StopAllFmodAudioSafe();

        DestroyAllDontDestroyOnLoadImmediate();
        ResetProjectStaticState();

        if (!string.IsNullOrEmpty(scenePath) && Application.CanStreamedLevelBeLoaded(scenePath))
        {
            SceneManager.LoadScene(scenePath, LoadSceneMode.Single);
        }
        else
        {
            SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
        }
    }

    private void StopAllFmodAudioSafe()
    {
        try
        {
            Bus masterBus = RuntimeManager.GetBus("bus:/");
            if (masterBus.isValid())
            {
                masterBus.stopAllEvents(FMOD.Studio.STOP_MODE.IMMEDIATE);
            }
        }
        catch { }
    }

    private void DestroyAllDontDestroyOnLoadImmediate()
    {
        GameObject probe = new GameObject("_DdolCleanupProbe");
        DontDestroyOnLoad(probe);
        Scene ddolScene = probe.scene;
        DestroyImmediate(probe);

        if (!ddolScene.IsValid()) return;

        GameObject[] rootObjects = ddolScene.GetRootGameObjects();
        for (int i = 0; i < rootObjects.Length; i++)
        {
            GameObject root = rootObjects[i];
            if (root == null || root == gameObject) continue;

            root.SetActive(false);
            DestroyImmediate(root);
        }

        if (gameObject != null && gameObject.scene.name == "DontDestroyOnLoad")
        {
            gameObject.SetActive(false);
            DestroyImmediate(gameObject);
        }
    }

    private void ResetProjectStaticState()
    {
        Assembly gameAssembly = typeof(GameOverResultEnhancer).Assembly;
        BindingFlags staticFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

        foreach (Type type in gameAssembly.GetTypes())
        {
            if (type == null || type.IsEnum || type.IsInterface) continue;

            foreach (FieldInfo field in type.GetFields(staticFlags))
            {
                if (field.IsLiteral || field.IsInitOnly) continue;

                Type fType = field.FieldType;
                string lowerName = field.Name.ToLower();

                if (typeof(UnityEngine.Object).IsAssignableFrom(fType) || typeof(Delegate).IsAssignableFrom(fType))
                {
                    field.SetValue(null, null);
                }
                else if (fType == typeof(bool) &&
                         (lowerName.Contains("gameover") || lowerName.Contains("dead") ||
                          lowerName.Contains("pause") || lowerName.Contains("start") ||
                          lowerName.Contains("play") || lowerName.Contains("boss") ||
                          lowerName.Contains("recover") || lowerName.Contains("shown")))
                {
                    field.SetValue(null, false);
                }
                else if (fType == typeof(int) &&
                         (lowerName.Contains("score") || lowerName.Contains("combo") ||
                          lowerName.Contains("wave") || lowerName.Contains("kill") ||
                          lowerName.Contains("count")))
                {
                    field.SetValue(null, 0);
                }
            }
        }
    }
}