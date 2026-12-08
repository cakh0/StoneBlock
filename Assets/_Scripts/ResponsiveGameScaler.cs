using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
public class ResponsiveGameScaler : MonoBehaviour
{
    [Header("1. Tỉ lệ thiết kế gốc (16:9 Full HD)")]
    public Vector2 referenceResolution = new Vector2(1920f, 1080f);
    [Tooltip("Orthographic Size chuẩn của Main Camera ở màn hình 16:9")]
    public float referenceOrthoSize = 5f;

    [Header("2. Tự động căn Camera & UI Canvas")]
    public bool autoScaleCamera = true;
    public bool autoConfigureUiCanvases = true;

    private Camera targetCam;
    private int lastScreenW = -1;
    private int lastScreenH = -1;

    void Awake()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        ForceAndroidEdgeToEdge();
#endif
    }

    void OnEnable()
    {
        ApplyResponsiveScale(true);
    }

    void Update()
    {
        if (Screen.width != lastScreenW || Screen.height != lastScreenH)
        {
            ApplyResponsiveScale(true);
        }
    }

    public void ApplyResponsiveScale(bool configureCanvases)
    {
        lastScreenW = Screen.width;
        lastScreenH = Screen.height;

        if (targetCam == null)
        {
            targetCam = GetComponent<Camera>();
            if (targetCam == null) targetCam = Camera.main;
        }

        if (autoScaleCamera && targetCam != null)
        {
            // Khóa Viewport Rect phủ kín 100% khung hình, tránh bị bóp 16:9 bởi cài đặt cũ
            targetCam.rect = new Rect(0f, 0f, 1f, 1f);

            if (targetCam.orthographic && Screen.height > 0)
            {
                float targetAspect = referenceResolution.x / referenceResolution.y;
                float currentAspect = (float)Screen.width / Screen.height;

                if (currentAspect < targetAspect)
                {
                    targetCam.orthographicSize = referenceOrthoSize * (targetAspect / currentAspect);
                }
                else
                {
                    targetCam.orthographicSize = referenceOrthoSize;
                }
            }
        }

        if (configureCanvases && autoConfigureUiCanvases)
        {
            ConfigureAllHudCanvases();
        }
    }

    private void ConfigureAllHudCanvases()
    {
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas c = canvases[i];
            if (c == null || !c.isRootCanvas) continue;

            CanvasScaler scaler = c.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = c.gameObject.AddComponent<CanvasScaler>();

            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = referenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static void ForceAndroidEdgeToEdge()
    {
        try
        {
            if (Display.main != null && Display.main.systemWidth > 0 && Display.main.systemHeight > 0)
            {
                int fullW = Mathf.Max(Display.main.systemWidth, Display.main.systemHeight);
                int fullH = Mathf.Min(Display.main.systemWidth, Display.main.systemHeight);
                if (Screen.width != fullW || Screen.height != fullH)
                {
                    Screen.SetResolution(fullW, fullH, FullScreenMode.FullScreenWindow);
                }
            }

            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                if (activity != null)
                {
                    activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                    {
                        try
                        {
                            using (AndroidJavaObject window = activity.Call<AndroidJavaObject>("getWindow"))
                            {
                                if (window != null)
                                {
                                    using (AndroidJavaObject layoutParams = window.Call<AndroidJavaObject>("getAttributes"))
                                    {
                                        if (layoutParams != null)
                                        {
                                            // LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES = 1
                                            layoutParams.Set<int>("layoutInDisplayCutoutMode", 1);
                                            window.Call("setAttributes", layoutParams);
                                        }
                                    }
                                }
                            }
                        }
                        catch { }
                    }));
                }
            }
        }
        catch { }
    }
#endif
}