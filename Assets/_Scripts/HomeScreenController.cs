using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using TMPro;
using FMODUnity;
using FMOD.Studio;

public class HomeScreenController : MonoBehaviour
{
    [Header("Chuyển sang Scene chơi chính")]
    public string gameplaySceneName = "MainGameplay";
    [Tooltip("Bấm phím bất kỳ hoặc click chuột để vào thẳng game")]
    public bool pressAnyButtonToStart = true;
    public float transitionDuration = 0.65f;

    [Header("Tham chiếu UI chỉnh tay trên HomeCanvas (Tùy chọn)")]
    [Tooltip("Kéo CanvasGroup màn đen chuyển cảnh vào đây nếu có")]
    public CanvasGroup fadeOverlayGroup;
    [Tooltip("Kéo chữ Press Any Button vào đây nếu muốn hiệu ứng nhấp nháy")]
    public TextMeshProUGUI promptLabel;

    [Header("Nhạc nền & SFX FMOD của Home Scene (Tùy chọn)")]
    public EventReference titleBgmEvent;
    [Range(0f, 1f)] public float baseBgmVolume = 0.85f;
    public EventReference startConfirmSfxEvent;
    [Range(0f, 1f)] public float baseSfxVolume = 0.9f;

    private EventInstance titleBgmInstance;
    private bool isTransitioning = false;
    private float inputUnlockTimer = 0.25f;

    void Start()
    {
        Time.timeScale = 1f;
        if (fadeOverlayGroup != null)
        {
            fadeOverlayGroup.alpha = 0f;
            fadeOverlayGroup.blocksRaycasts = false;
        }
        StartTitleBgm();
    }

    void Update()
    {
        if (promptLabel != null)
        {
            float pulse = Mathf.Lerp(0.45f, 1f, (Mathf.Sin(Time.unscaledTime * 4.5f) + 1f) * 0.5f);
            Color c = promptLabel.color;
            c.a = pulse;
            promptLabel.color = c;
            promptLabel.transform.localScale = Vector3.one * Mathf.Lerp(0.98f, 1.03f, pulse);
        }

        if (titleBgmInstance.isValid())
        {
            float userBgm = PlayerPrefs.GetFloat(CupheadSettingsUI.BGM_PREF_KEY, 1f);
            titleBgmInstance.setVolume(baseBgmVolume * userBgm);
        }

        if (isTransitioning) return;

        // Không nhận phím vào game khi bảng Settings đang mở (Time.timeScale == 0)
        if (Time.timeScale == 0f) return;

        if (inputUnlockTimer > 0f)
        {
            inputUnlockTimer -= Time.unscaledDeltaTime;
            return;
        }

        if (!pressAnyButtonToStart) return;

        // Bỏ qua khi trỏ chuột đang nằm trên UI Button/Slider/Panel
        if (Input.GetMouseButtonDown(0) && EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        if (Input.GetKeyDown(KeyCode.Escape))
            return;

        if (Input.anyKeyDown || Input.GetMouseButtonDown(0))
        {
            StartGameTransition();
        }
    }

    public void StartGameTransition()
    {
        if (isTransitioning) return;
        isTransitioning = true;

        float userSfx = PlayerPrefs.GetFloat(CupheadSettingsUI.SFX_PREF_KEY, 1f);
        if (!startConfirmSfxEvent.IsNull && userSfx > 0.001f)
        {
            EventInstance sfx = RuntimeManager.CreateInstance(startConfirmSfxEvent);
            if (sfx.isValid())
            {
                sfx.setVolume(baseSfxVolume * userSfx);
                sfx.start();
                sfx.release();
            }
        }

        StartCoroutine(TransitionToGameplayCoroutine());
    }

    private IEnumerator TransitionToGameplayCoroutine()
    {
        float elapsed = 0f;
        float startBgmVol = baseBgmVolume * PlayerPrefs.GetFloat(CupheadSettingsUI.BGM_PREF_KEY, 1f);

        while (elapsed < transitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / transitionDuration);

            if (fadeOverlayGroup != null)
            {
                fadeOverlayGroup.alpha = t;
            }

            if (titleBgmInstance.isValid())
            {
                titleBgmInstance.setVolume(Mathf.Lerp(startBgmVol, 0f, t));
            }

            yield return null;
        }

        StopTitleBgm();
        SceneManager.LoadScene(gameplaySceneName);
    }

    private void StartTitleBgm()
    {
        if (titleBgmEvent.IsNull) return;
        float userBgm = PlayerPrefs.GetFloat(CupheadSettingsUI.BGM_PREF_KEY, 1f);

        titleBgmInstance = RuntimeManager.CreateInstance(titleBgmEvent);
        if (titleBgmInstance.isValid())
        {
            titleBgmInstance.setVolume(baseBgmVolume * userBgm);
            titleBgmInstance.start();
        }
    }

    private void StopTitleBgm()
    {
        if (titleBgmInstance.isValid())
        {
            titleBgmInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            titleBgmInstance.release();
        }
    }

    void OnDestroy()
    {
        StopTitleBgm();
    }
}