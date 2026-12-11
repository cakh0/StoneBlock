using System.Collections;
using UnityEngine;
using UnityEngine.UI;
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
        if (isTransitioning) return;
        isTransitioning = true;

        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.StopAndReleaseEndAudio(true);
            GameFlowManager.Instance.StopBGMImmediate();
        }
        StopAllFmodAudioSafe();

        CupheadLoadingTransition.RestartCurrentScene();
    }

    public void GoToHomeScreen()
    {
        if (isTransitioning) return;
        isTransitioning = true;

        if (GameFlowManager.Instance != null)
        {
            GameFlowManager.Instance.StopAndReleaseEndAudio(true);
            GameFlowManager.Instance.StopBGMImmediate();
        }
        StopAllFmodAudioSafe();

        CupheadLoadingTransition.LoadHome();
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
}