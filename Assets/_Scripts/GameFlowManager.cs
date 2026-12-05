using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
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

    [Header("FMOD Nhạc nền (BGM) chung, Player Roar & Kết thúc")]
    [FormerlySerializedAs("bgmEvent")]
    [Tooltip("1 bản nhạc nền chung phát trước khi Boss xuất hiện và sau khi hết theme của Boss")]
    public EventReference commonBgmEvent;
    [Tooltip("Tiếng gầm đáp trả của người chơi sau khi Boss gầm xong")]
    public EventReference playerRoarEvent;
    public EventReference winEvent;
    public EventReference gameOverEvent;

    [Header("Điều chỉnh âm lượng riêng trên GameManager")]
    [Range(0f, 1f)] public float masterVolume = 1.0f;
    [Range(0f, 1f)] public float commonBgmVolume = 0.65f;
    [Range(0f, 1f)] public float bossBgmVolume = 0.75f;
    [Range(0f, 1f)] public float hitSfxVolume = 0.35f;
    [Range(0f, 1f)] public float gameplaySfxVolume = 0.65f;
    [Range(0f, 1f)] public float bossSfxVolume = 0.85f;
    [Range(0f, 1f)] public float uiEndVolume = 0.8f;

    [Header("UI Bảng Game Over")]
    public GameObject gameOverPanel;
    public TextMeshProUGUI finalScoreText;
    public TextMeshProUGUI highScoreText;
    public GameObject newBestBadge;
    public Button restartButton;

    [Header("UI Bảng Win (Chiến thắng)")]
    public GameObject winPanel;
    public TextMeshProUGUI winFinalScoreText;
    public TextMeshProUGUI winHighScoreText;
    public GameObject winNewBestBadge;
    public Button winRestartButton;

    public bool isPlaying => !isRunEnded;
    public bool isGameStarted => !isRunEnded;
    public bool isGameEnded => isRunEnded;
    public bool isPaused => Time.timeScale == 0f;

    private const string HIGH_SCORE_KEY = "Endless_HighScore";
    private bool isRunEnded = false;
    private EventInstance bgmInstance;
    private EventInstance endAudioInstance;
    private FMOD.GUID currentBgmGuid;
    private bool isPlayingBossTheme = false;
    private float bgmDuckMultiplier = 1f;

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
        bgmDuckMultiplier = 1f;

        StopAndReleaseEndAudio(true);

        if (spawner == null) spawner = GetComponent<Spawner>();
        AutoBindPanels();

        if (gameOverPanel != null) gameOverPanel.SetActive(false);
        if (newBestBadge != null) newBestBadge.SetActive(false);
        if (winPanel != null) winPanel.SetActive(false);
        if (winNewBestBadge != null) winNewBestBadge.SetActive(false);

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
            if (Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Return))
            {
                RestartGame();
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
        if (canvas != null)
        {
            if (gameOverPanel == null)
                gameOverPanel = canvas.transform.Find("GameOverPanel")?.gameObject;

            if (winPanel == null)
                winPanel = canvas.transform.Find("WinPanel")?.gameObject;
        }

        if (gameOverPanel != null)
        {
            if (finalScoreText == null)
                finalScoreText = gameOverPanel.transform.Find("FinalScoreText")?.GetComponent<TextMeshProUGUI>();
            if (highScoreText == null)
                highScoreText = gameOverPanel.transform.Find("HighScoreText")?.GetComponent<TextMeshProUGUI>();
            if (newBestBadge == null)
                newBestBadge = gameOverPanel.transform.Find("NewBestBadge")?.gameObject;
            if (restartButton == null)
                restartButton = gameOverPanel.GetComponentInChildren<Button>(true);

            if (restartButton != null)
            {
                restartButton.onClick.RemoveListener(RestartGame);
                restartButton.onClick.AddListener(RestartGame);
            }
        }

        if (winPanel != null)
        {
            if (winFinalScoreText == null)
                winFinalScoreText = winPanel.transform.Find("FinalScoreText")?.GetComponent<TextMeshProUGUI>();
            if (winHighScoreText == null)
                winHighScoreText = winPanel.transform.Find("HighScoreText")?.GetComponent<TextMeshProUGUI>();
            if (winNewBestBadge == null)
                winNewBestBadge = winPanel.transform.Find("NewBestBadge")?.gameObject;
            if (winRestartButton == null)
                winRestartButton = winPanel.GetComponentInChildren<Button>(true);

            if (winRestartButton != null)
            {
                winRestartButton.onClick.RemoveListener(RestartGame);
                winRestartButton.onClick.AddListener(RestartGame);
            }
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
        SwitchBGM(commonBgmEvent, false);
    }

    public void SwitchToBossBGM(EventReference bossThemeEvent)
    {
        if (bossThemeEvent.IsNull) return;
        bgmDuckMultiplier = 1f;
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

    public void TriggerWin()
    {
        if (isRunEnded) return;
        isRunEnded = true;

        AutoBindPanels();

        if (spawner != null) spawner.StopSpawning();
        StopAndReleaseBGM(true);

        PlayEndAudio(winEvent);

        EvaluateHighScore(out int currentScore, out int savedHighScore, out bool isNewBest);

        if (winPanel == null && gameOverPanel != null)
        {
            GameObject clonedWin = Instantiate(gameOverPanel, gameOverPanel.transform.parent);
            clonedWin.name = "WinPanel";
            winPanel = clonedWin;

            Button btn = clonedWin.GetComponentInChildren<Button>(true);
            winRestartButton = btn;

            foreach (TextMeshProUGUI tmp in clonedWin.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (tmp.gameObject.name == "FinalScoreText") winFinalScoreText = tmp;
                else if (tmp.gameObject.name == "HighScoreText") winHighScoreText = tmp;
                else if (btn != null && tmp.transform.IsChildOf(btn.transform)) continue;
                else if (tmp.gameObject.name == "NewBestBadge" || (tmp.transform.parent != null && tmp.transform.parent.name == "NewBestBadge")) continue;
                else
                {
                    tmp.text = "YOU WIN!";
                    tmp.color = new Color(1f, 0.85f, 0.15f, 1f);
                }
            }

            Transform badgeTrans = clonedWin.transform.Find("NewBestBadge");
            if (badgeTrans != null) winNewBestBadge = badgeTrans.gameObject;

            if (winRestartButton != null)
            {
                winRestartButton.onClick.RemoveListener(RestartGame);
                winRestartButton.onClick.AddListener(RestartGame);
            }
        }

        if (winFinalScoreText != null) winFinalScoreText.text = $"SCORE: {currentScore}";
        if (winHighScoreText != null) winHighScoreText.text = $"HIGH SCORE: {savedHighScore}";

        if (winPanel != null)
        {
            winPanel.SetActive(true);
            winPanel.transform.SetAsLastSibling();
        }

        if (winNewBestBadge != null)
        {
            winNewBestBadge.SetActive(isNewBest);
        }

        Time.timeScale = 0f;
    }

    public void TriggerGameOver()
    {
        if (isRunEnded) return;
        isRunEnded = true;

        AutoBindPanels();

        if (spawner != null) spawner.StopSpawning();
        StopAndReleaseBGM(true);

        PlayEndAudio(gameOverEvent);

        EvaluateHighScore(out int currentScore, out int savedHighScore, out bool isNewBest);

        if (finalScoreText != null) finalScoreText.text = $"SCORE: {currentScore}";
        if (highScoreText != null) highScoreText.text = $"HIGH SCORE: {savedHighScore}";

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            gameOverPanel.transform.SetAsLastSibling();
        }

        if (newBestBadge != null)
        {
            newBestBadge.SetActive(isNewBest);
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
        // Dừng ngay lập tức nhạc nền và nhạc Win/GameOver trước khi tải lại Scene
        StopAndReleaseEndAudio(true);
        StopAndReleaseBGM(true);

        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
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
        // Cập nhật trực tiếp EventInstance nhạc nền đang chạy trong GameFlowManager
        // (Đổi tên "bgmInstance" / "currentBgmInstance" cho khớp biến EventInstance BGM trong file của bạn)
        foreach (var field in GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic))
        {
            if (field.FieldType == typeof(FMOD.Studio.EventInstance))
            {
                FMOD.Studio.EventInstance inst = (FMOD.Studio.EventInstance)field.GetValue(this);
                if (inst.isValid())
                {
                    inst.getPlaybackState(out FMOD.Studio.PLAYBACK_STATE state);
                    if (state == FMOD.Studio.PLAYBACK_STATE.PLAYING || state == FMOD.Studio.PLAYBACK_STATE.STARTING)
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