using UnityEngine;

public class MobileFrameRateLock : MonoBehaviour
{
    private const bool SHOW_FPS_COUNTER = true;

    private static MobileFrameRateLock instance;
    private float deltaTime = 0f;
    private float refreshTimer = 0f;
    private string cachedFpsLabel = "FPS: 60";
    private GUIStyle fpsStyle;
    private int lastScreenHeight = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void LockTo60Fps()
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;

        if (SHOW_FPS_COUNTER && instance == null)
        {
            MobileFrameRateLock existing = FindFirstObjectByType<MobileFrameRateLock>();
            if (existing != null)
            {
                instance = existing;
                return;
            }

            GameObject monitorObj = new GameObject("MobileFpsMonitor");
            DontDestroyOnLoad(monitorObj);
            instance = monitorObj.AddComponent<MobileFrameRateLock>();
        }
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
        }
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (dt > 0f && dt < 0.5f)
        {
            deltaTime += (dt - deltaTime) * 0.1f;
        }

        if (!SHOW_FPS_COUNTER) return;

        refreshTimer += dt;
        if (refreshTimer >= 0.25f)
        {
            refreshTimer = 0f;
            float fps = deltaTime > 0f ? (1.0f / deltaTime) : 60f;
            cachedFpsLabel = $"FPS: {Mathf.RoundToInt(fps)}";
        }
    }

    void OnGUI()
    {
        if (!SHOW_FPS_COUNTER) return;
        if (Event.current == null || Event.current.type != EventType.Repaint) return;

        if (fpsStyle == null || lastScreenHeight != Screen.height)
        {
            lastScreenHeight = Screen.height;
            fpsStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(22, Screen.height / 32),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.UpperRight
            };
            fpsStyle.normal.textColor = new Color(0.2f, 1f, 0.35f, 0.9f);
        }

        Rect rect = new Rect(Screen.width - 240f, 18f, 220f, 50f);
        GUI.Label(rect, cachedFpsLabel, fpsStyle);
    }
}