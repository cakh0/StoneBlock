using System;
using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;
using FMODUnity;
using FMOD.Studio;

public class CupheadRestartController : MonoBehaviour
{
    [Header("Điều hướng Scene")]
    public string homeSceneName = "HomeScene";

    [Header("Tự động cấu hình nút Restart & Home")]
    public bool overrideAllRestartButtons = true;
    [Tooltip("Tự động tạo thêm nút HOME cạnh nút RESTART trong màn hình Lose nếu chưa có")]
    public bool autoCreateHomeButtonOnLose = true;
    public KeyCode quickRestartKey = KeyCode.None;

    private bool isTransitioning = false;

    IEnumerator Start()
    {
        yield return null;
        if (overrideAllRestartButtons)
        {
            BindRestartAndHomeButtons();
        }
    }

    void Update()
    {
        if (quickRestartKey != KeyCode.None && Input.GetKeyDown(quickRestartKey))
        {
            RestartStage();
        }
    }

    private void BindRestartAndHomeButtons()
    {
        Button[] allButtons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Button foundRestartBtn = null;
        bool hasHomeBtn = false;

        foreach (Button btn in allButtons)
        {
            if (btn == null) continue;

            string objName = btn.gameObject.name.ToLower();
            TextMeshProUGUI tmp = btn.GetComponentInChildren<TextMeshProUGUI>(true);
            string labelText = tmp != null ? tmp.text.ToLower() : "";

            bool isRestartBtn = objName.Contains("restart") || objName.Contains("retry") ||
                                labelText.Contains("restart") || labelText.Contains("retry");

            bool isHomeBtn = objName.Contains("home") || objName.Contains("menu") ||
                             labelText.Contains("home") || labelText.Contains("main menu");

            if (isRestartBtn)
            {
                btn.onClick = new Button.ButtonClickedEvent();
                btn.onClick.AddListener(RestartStage);
                if (foundRestartBtn == null) foundRestartBtn = btn;
            }
            else if (isHomeBtn)
            {
                btn.onClick = new Button.ButtonClickedEvent();
                btn.onClick.AddListener(GoToHomeScreen);
                hasHomeBtn = true;
            }
        }

        if (autoCreateHomeButtonOnLose && !hasHomeBtn && foundRestartBtn != null)
        {
            CreateHomeButtonNextToRestart(foundRestartBtn);
        }
    }

    private void CreateHomeButtonNextToRestart(Button restartBtn)
    {
        Transform parent = restartBtn.transform.parent;
        if (parent == null) return;

        GameObject homeObj = Instantiate(restartBtn.gameObject, parent);
        homeObj.name = "HomeButton";

        TextMeshProUGUI homeTmp = homeObj.GetComponentInChildren<TextMeshProUGUI>(true);
        if (homeTmp != null) homeTmp.text = "HOME";

        Text legacyTxt = homeObj.GetComponentInChildren<Text>(true);
        if (legacyTxt != null) legacyTxt.text = "HOME";

        Button homeBtn = homeObj.GetComponent<Button>();
        if (homeBtn != null)
        {
            homeBtn.onClick = new Button.ButtonClickedEvent();
            homeBtn.onClick.AddListener(GoToHomeScreen);
        }

        // Nếu không dùng LayoutGroup tự động, đặt 2 nút RESTART (trái) và HOME (phải) cạnh nhau
        if (parent.GetComponent<LayoutGroup>() == null)
        {
            RectTransform restartRect = restartBtn.GetComponent<RectTransform>();
            RectTransform homeRect = homeObj.GetComponent<RectTransform>();
            if (restartRect != null && homeRect != null)
            {
                float btnWidth = Mathf.Min(restartRect.sizeDelta.x, 280f);
                float halfSpacing = (btnWidth * 0.5f) + 25f;

                restartRect.sizeDelta = new Vector2(btnWidth, restartRect.sizeDelta.y);
                homeRect.sizeDelta = new Vector2(btnWidth, restartRect.sizeDelta.y);

                float baseY = restartRect.anchoredPosition.y;
                restartRect.anchoredPosition = new Vector2(-halfSpacing, baseY);
                homeRect.anchoredPosition = new Vector2(halfSpacing, baseY);
            }
        }
    }

    public void RestartStage()
    {
        LoadCleanScene(SceneManager.GetActiveScene().name);
    }

    public void GoToHomeScreen()
    {
        if (string.IsNullOrWhiteSpace(homeSceneName)) return;
        LoadCleanScene(homeSceneName);
    }

    private void LoadCleanScene(string targetSceneName)
    {
        if (isTransitioning) return;
        isTransitioning = true;

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.StopBGMImmediate();
        }
        StopAllFmodAudioSafe();

        DestroyAllDontDestroyOnLoadImmediate();
        ResetProjectStaticState();

        SceneManager.LoadScene(targetSceneName, LoadSceneMode.Single);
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
        Assembly gameAssembly = typeof(CupheadRestartController).Assembly;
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