using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Serialization;
using TMPro;
using FMODUnity;
using FMOD.Studio;

public class GameFlowManager : MonoBehaviour
{
    public static GameFlowManager Instance { get; private set; }
    public static GameFlowManager instance => Instance;

    [Header("Tham chiếu hệ thống")]
    public Spawner spawner;
    public TextMeshProUGUI liveScoreText;

    [Header("FMOD Nhạc nền (BGM) chung & Kết thúc")]
    [FormerlySerializedAs("bgmEvent")]
    [Tooltip("1 bản nhạc nền chung phát trước khi Boss xuất hiện và sau khi hết theme của Boss")]
    public EventReference commonBgmEvent;
    public EventReference gameOverEvent;
    [Tooltip("SFX/Nhạc chiến thắng khi hạ Boss")]
    public EventReference stageWinEvent;

    [Header("Điều chỉnh âm lượng riêng trên GameManager")]
    [Range(0f, 1f)] public float masterVolume = 1.0f;
    [Range(0f, 1f)] public float commonBgmVolume = 0.65f;
    [Range(0f, 1f)] public float bossBgmVolume = 0.75f;
    [Range(0f, 1f)] public float hitSfxVolume = 0.35f;
    [Range(0f, 1f)] public float gameplaySfxVolume = 0.65f;
    [Range(0f, 1f)] public float bossSfxVolume = 0.85f;
    [Range(0f, 1f)] public float uiEndVolume = 0.8f;

    [Header("UI Bảng Game Over / Result")]
    public GameObject gameOverPanel;
    public TextMeshProUGUI resultTitleText;
    public TextMeshProUGUI finalScoreText;
    public TextMeshProUGUI highScoreText;
    public GameObject newBestBadge;
    public Button restartButton;
    public Button homeButton;

    [Header("Hiệu ứng & Điều hướng")]
    public TMP_FontAsset knockoutFont;
    public float knockoutBannerDuration = 1.9f;
    public string mainSceneName = "MainScene";

    public bool isPlaying => !isRunEnded;
    public bool isGameStarted => !isRunEnded;
    public bool isGameEnded => isRunEnded;
    public bool isPaused => Time.timeScale == 0f;
    public bool IsVictory { get; private set; } = false;
    public bool isVictory => IsVictory;
    public bool IsPlayingBossTheme => isPlayingBossTheme;

    private const string HIGH_SCORE_KEY = "Endless_HighScore";
    private bool isRunEnded = false;
    private EventInstance bgmInstance;
    private EventInstance endAudioInstance;
    private FMOD.GUID currentBgmGuid;
    private bool isPlayingBossTheme = false;
    private float bgmDuckMultiplier = 1f;
    private string defaultResultTitle = "GAME OVER";

    public float EffectiveBgmVolume => Mathf.Clamp01(
        masterVolume * (isPlayingBossTheme ? bossBgmVolume : commonBgmVolume) * bgmDuckMultiplier
    );
    public float EffectiveHitSfxVolume => Mathf.Clamp01(masterVolume * hitSfxVolume);
    public float EffectiveGameplaySfxVolume => Mathf.Clamp01(masterVolume * gameplaySfxVolume);
    public float EffectiveBossSfxVolume => Mathf.Clamp01(masterVolume * bossSfxVolume);
    public float EffectiveUiEndVolume => Mathf.Clamp01(masterVolume * uiEndVolume);

    void Awake()
    {
        Instance = this;
        isRunEnded = false;
        IsVictory = false;
        Time.timeScale = 1f;
        PreloadFmodSampleData();
    }

    private void PreloadFmodSampleData()
    {
        try
        {
            RuntimeManager.LoadBank("Master", true);
        }
        catch { }
    }

    void Start()
    {
        isRunEnded = false;
        IsVictory = false;
        bgmDuckMultiplier = 1f;

        StopAndReleaseEndAudio(true);

        if (spawner == null) spawner = GetComponent<Spawner>();
        AutoBindPanels();

        if (CupheadYouDiedEffect.Instance != null)
        {
            CupheadYouDiedEffect.Instance.interceptGameOverPanel = true;
        }

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (newBestBadge != null) newBestBadge.SetActive(false);

        PlayCommonBGM();
    }

    void OnValidate()
    {
        ApplyCurrentBgmVolume();
    }

    void Update()
    {
        if (isRunEnded)
        {
            if (gameOverPanel != null && gameOverPanel.activeInHierarchy)
            {
                if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    RestartGame();
                }
            }
            return;
        }

        if (isPlayingBossTheme && bgmInstance.isValid())
        {
            bgmInstance.getPlaybackState(out PLAYBACK_STATE state);
            if (state == PLAYBACK_STATE.STOPPED)
            {
                RestoreCommonBGM();
            }
        }
    }

    private void AutoBindPanels()
    {
        Canvas canvas = FindFirstObjectByType<Canvas>();
        if (canvas != null && gameOverPanel == null)
        {
            gameOverPanel = canvas.transform.Find("GameOverPanel")?.gameObject;
        }

        if (gameOverPanel == null) return;

        if (finalScoreText == null)
            finalScoreText = gameOverPanel.transform.Find("FinalScoreText")?.GetComponent<TextMeshProUGUI>();
        if (highScoreText == null)
            highScoreText = gameOverPanel.transform.Find("HighScoreText")?.GetComponent<TextMeshProUGUI>();
        if (newBestBadge == null)
            newBestBadge = gameOverPanel.transform.Find("NewBestBadge")?.gameObject;

        if (resultTitleText == null)
        {
            TextMeshProUGUI[] tmps = gameOverPanel.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < tmps.Length; i++)
            {
                TextMeshProUGUI t = tmps[i];
                if (t == null || t == finalScoreText || t == highScoreText) continue;
                if (t.GetComponentInParent<Button>() != null) continue;
                if (newBestBadge != null && t.transform.IsChildOf(newBestBadge.transform)) continue;

                resultTitleText = t;
                if (!string.IsNullOrWhiteSpace(t.text) && t.text != "New Text")
                {
                    defaultResultTitle = t.text;
                }
                break;
            }
        }

        Button[] buttons = gameOverPanel.GetComponentsInChildren<Button>(true);
        if (restartButton == null && buttons.Length > 0)
        {
            restartButton = buttons[0];
        }
        if (homeButton == null && buttons.Length > 1)
        {
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] != null && buttons[i] != restartButton)
                {
                    homeButton = buttons[i];
                    break;
                }
            }
        }

        if (restartButton != null)
        {
            restartButton.onClick.RemoveListener(RestartGame);
            restartButton.onClick.AddListener(RestartGame);
        }

        if (homeButton != null)
        {
            homeButton.onClick.RemoveListener(ReturnToHomeScene);
            homeButton.onClick.AddListener(ReturnToHomeScene);
        }
    }

    private void ActivatePanelChildren(bool isNewBest)
    {
        if (gameOverPanel == null) return;

        if (FindFirstObjectByType<EventSystem>(FindObjectsInactive.Exclude) == null)
        {
            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<StandaloneInputModule>();
        }

        for (int i = 0; i < gameOverPanel.transform.childCount; i++)
        {
            GameObject child = gameOverPanel.transform.GetChild(i).gameObject;
            if (newBestBadge != null && child == newBestBadge)
            {
                child.SetActive(isNewBest);
            }
            else
            {
                child.SetActive(true);
            }
        }

        CanvasGroup[] groups = gameOverPanel.GetComponentsInChildren<CanvasGroup>(true);
        for (int i = 0; i < groups.Length; i++)
        {
            if (groups[i] == null) continue;
            groups[i].alpha = 1f;
            groups[i].interactable = true;
            groups[i].blocksRaycasts = true;
        }
    }

    public static void PlayFmodOneShot(EventReference eventRef, float volume)
    {
        if (eventRef.IsNull || volume <= 0.001f) return;

        EventInstance inst = RuntimeManager.CreateInstance(eventRef);
        if (inst.isValid())
        {
            inst.setVolume(Mathf.Clamp01(volume));
            inst.start();
            inst.release();
        }
    }

    private void PlayEndAudio(EventReference eventRef)
    {
        StopAndReleaseEndAudio(true);
        if (eventRef.IsNull || EffectiveUiEndVolume <= 0.001f) return;

        endAudioInstance = RuntimeManager.CreateInstance(eventRef);
        if (endAudioInstance.isValid())
        {
            endAudioInstance.setVolume(EffectiveUiEndVolume);
            endAudioInstance.start();
        }
    }

    public void StopAndReleaseEndAudio(bool immediate = true)
    {
        if (endAudioInstance.isValid())
        {
            endAudioInstance.stop(immediate ? FMOD.Studio.STOP_MODE.IMMEDIATE : FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            endAudioInstance.release();
        }
    }

    public void PlayCommonBGM()
    {
        isPlayingBossTheme = false;
        bgmDuckMultiplier = 1f;
        if (ScoreManager.Instance != null) ScoreManager.Instance.SetBossEncounterActive(false);
        SwitchBGM(commonBgmEvent, false);
    }

    public void SwitchToBossBGM(EventReference bossThemeEvent)
    {
        if (bossThemeEvent.IsNull) return;
        bgmDuckMultiplier = 1f;
        if (ScoreManager.Instance != null) ScoreManager.Instance.SetBossEncounterActive(true);
        SwitchBGM(bossThemeEvent, true);
    }

    public void StopBGMImmediate()
    {
        StopAndReleaseBGM(true);
    }

    public void RestoreCommonBGM()
    {
        PlayCommonBGM();
    }

    public void RestoreDefaultBGM()
    {
        PlayCommonBGM();
    }

    public void SwitchBGM(EventReference targetBgmEvent, bool isBossTheme = false)
    {
        if (targetBgmEvent.IsNull) return;

        if (bgmInstance.isValid() && currentBgmGuid == targetBgmEvent.Guid)
        {
            bgmInstance.getPlaybackState(out PLAYBACK_STATE state);
            if (state != PLAYBACK_STATE.STOPPED)
            {
                isPlayingBossTheme = isBossTheme;
                ApplyCurrentBgmVolume();
                return;
            }
        }

        StopAndReleaseBGM(false);
        isPlayingBossTheme = isBossTheme;
        bgmInstance = RuntimeManager.CreateInstance(targetBgmEvent);
        if (bgmInstance.isValid())
        {
            currentBgmGuid = targetBgmEvent.Guid;
            ApplyCurrentBgmVolume();
            bgmInstance.start();
        }
    }

    public void SetBGMVolumeMultiplier(float multiplier)
    {
        bgmDuckMultiplier = Mathf.Clamp01(multiplier);
        ApplyCurrentBgmVolume();
    }

    public void ApplyCurrentBgmVolume()
    {
        if (bgmInstance.isValid())
        {
            bgmInstance.setVolume(EffectiveBgmVolume);
        }
    }

    private void StopAndReleaseBGM(bool immediate = false)
    {
        if (bgmInstance.isValid())
        {
            bgmInstance.stop(immediate ? FMOD.Studio.STOP_MODE.IMMEDIATE : FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
            bgmInstance.release();
        }
        currentBgmGuid = default;
    }

    private void EvaluateHighScore(out int currentScore, out int savedHighScore, out bool isNewBest)
    {
        currentScore = GetCurrentScore();
        savedHighScore = PlayerPrefs.GetInt(HIGH_SCORE_KEY, 0);
        isNewBest = false;

        if (currentScore > savedHighScore)
        {
            savedHighScore = currentScore;
            PlayerPrefs.SetInt(HIGH_SCORE_KEY, savedHighScore);
            PlayerPrefs.Save();
            isNewBest = true;
        }
    }

    private void ClearRemainingHazardsOnWin()
    {
        BossProjectile[] projectiles = FindObjectsByType<BossProjectile>(FindObjectsSortMode.None);
        for (int i = 0; i < projectiles.Length; i++)
        {
            if (projectiles[i] != null) Destroy(projectiles[i].gameObject);
        }

        EnemyMovement[] enemies = FindObjectsByType<EnemyMovement>(FindObjectsSortMode.None);
        for (int i = 0; i < enemies.Length; i++)
        {
            if (enemies[i] != null) Destroy(enemies[i].gameObject);
        }
    }

    private IEnumerator ShowWinPanelAfterKnockout(bool isNewBest)
    {
        // Đảm bảo CupheadKnockoutEffect đã chạy xong hoàn toàn trước khi mở bảng kết quả
        Canvas hostCanvas = gameOverPanel != null ? gameOverPanel.GetComponentInParent<Canvas>() : FindFirstObjectByType<Canvas>();
        if (hostCanvas != null)
        {
            Transform knockoutOverlay = hostCanvas.transform.Find("CupheadKnockoutOverlay");
            float safetyTimer = 0f;
            while (knockoutOverlay != null && knockoutOverlay.gameObject.activeInHierarchy && safetyTimer < 4f)
            {
                safetyTimer += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            gameOverPanel.transform.SetAsLastSibling();
            ActivatePanelChildren(isNewBest);
        }
    }

    // =========================================================================
    // TRIGGER WIN (Dùng 1 lần A KNOCKOUT! từ CupheadKnockoutEffect -> STAGE CLEAR!)
    // =========================================================================
    public void TriggerWin()
    {
        if (isRunEnded) return;
        isRunEnded = true;
        IsVictory = true;

        if (CupheadYouDiedEffect.Instance != null)
        {
            CupheadYouDiedEffect.Instance.interceptGameOverPanel = false;
            CupheadYouDiedEffect.Instance.StopAllCoroutines();
        }

        ClearRemainingHazardsOnWin();
        AutoBindPanels();

        if (spawner != null) spawner.StopSpawning();
        StopAndReleaseBGM(true);

        if (!stageWinEvent.IsNull)
        {
            PlayEndAudio(stageWinEvent);
        }

        EvaluateHighScore(out int currentScore, out int savedHighScore, out bool isNewBest);

        if (resultTitleText != null)
        {
            resultTitleText.gameObject.SetActive(true);
            resultTitleText.text = "STAGE CLEAR!";
        }

        if (finalScoreText != null) finalScoreText.text = $"SCORE: {currentScore}";
        if (highScoreText != null) highScoreText.text = $"HIGH SCORE: {savedHighScore}";

        Time.timeScale = 0f;

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        StartCoroutine(ShowWinPanelAfterKnockout(isNewBest));
    }

    // =========================================================================
    // TRIGGER GAME OVER
    // =========================================================================
    public void TriggerGameOver()
    {
        if (isRunEnded || IsVictory) return;
        isRunEnded = true;
        IsVictory = false;

        if (CupheadYouDiedEffect.Instance != null)
        {
            CupheadYouDiedEffect.Instance.interceptGameOverPanel = true;
        }

        AutoBindPanels();

        if (spawner != null) spawner.StopSpawning();
        StopAndReleaseBGM(true);

        if (!gameOverEvent.IsNull)
        {
            PlayEndAudio(gameOverEvent);
        }

        EvaluateHighScore(out int currentScore, out int savedHighScore, out bool isNewBest);

        if (resultTitleText != null)
        {
            resultTitleText.gameObject.SetActive(true);
            resultTitleText.text = defaultResultTitle;
        }

        if (finalScoreText != null) finalScoreText.text = $"SCORE: {currentScore}";
        if (highScoreText != null) highScoreText.text = $"HIGH SCORE: {savedHighScore}";

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            gameOverPanel.transform.SetAsLastSibling();
            ActivatePanelChildren(isNewBest);
        }

        Time.timeScale = 0f;
    }

    public void GameOver() => TriggerGameOver();
    public void EndGame() => TriggerGameOver();

    private int GetCurrentScore()
    {
        if (ScoreManager.Instance != null)
        {
            return ScoreManager.Instance.CurrentScore;
        }

        if (liveScoreText == null) return 0;
        string digits = Regex.Replace(liveScoreText.text, @"\D", "");
        return int.TryParse(digits, out int result) ? result : 0;
    }

    public void RestartGame()
    {
        StopAndReleaseEndAudio(true);
        StopAndReleaseBGM(true);

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        CupheadLoadingTransition.RestartCurrentScene();
    }

    public void ReturnToHomeScene()
    {
        StopAndReleaseEndAudio(true);
        StopAndReleaseBGM(true);

        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        string targetMain = !string.IsNullOrEmpty(mainSceneName) ? mainSceneName : "MainScene";
        CupheadLoadingTransition.LoadScene(targetMain, "", false);
    }

    void OnDestroy()
    {
        StopAndReleaseEndAudio(true);
        StopAndReleaseBGM(true);
    }

    [Header("Hệ số âm lượng từ Settings (0 - 1)")]
    [Range(0f, 1f)] public float userBgmVolume = 1f;
    [Range(0f, 1f)] public float userSfxVolume = 1f;

    public void SetUserBgmVolume(float volume)
    {
        userBgmVolume = Mathf.Clamp01(volume);
        foreach (var field in GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (field.FieldType == typeof(EventInstance))
            {
                EventInstance inst = (EventInstance)field.GetValue(this);
                if (inst.isValid())
                {
                    inst.getPlaybackState(out PLAYBACK_STATE state);
                    if (state == PLAYBACK_STATE.PLAYING || state == PLAYBACK_STATE.STARTING)
                    {
                        inst.setVolume(commonBgmVolume * masterVolume * userBgmVolume);
                    }
                }
            }
        }
    }

    public void SetUserSfxVolume(float volume)
    {
        userSfxVolume = Mathf.Clamp01(volume);
    }
}