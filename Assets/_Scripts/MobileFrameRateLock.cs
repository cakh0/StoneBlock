using UnityEngine;

public class MobileFrameRateLock : MonoBehaviour
{
    [Header("Cấu hình FPS Mobile")]
    [Range(30, 120)]
    public int targetFPS = 60;

    [Tooltip("Tắt chế độ tự khóa màn hình khi đang chơi")]
    public bool preventScreenSleep = true;

    void Awake()
    {
        ApplyFrameRateSettings();
    }

    void Start()
    {
        ApplyFrameRateSettings();
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            ApplyFrameRateSettings();
        }
    }

    void OnApplicationPause(bool pauseStatus)
    {
        if (!pauseStatus)
        {
            ApplyFrameRateSettings();
        }
    }

    public void ApplyFrameRateSettings()
    {
        // Bắt buộc tắt VSync để Android không tự ép chia đôi FPS (60 -> 30)
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = targetFPS;

        if (preventScreenSleep)
        {
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }
    }
}