using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif
using FMODUnity;
using FMOD.Studio;

public class HomeScreenController : MonoBehaviour, ISerializationCallbackReceiver
{
    [Header("1. Kéo thả Scene màn chơi vào đây")]
#if UNITY_EDITOR
    [Tooltip("Kéo trực tiếp file Scene MainGameplay vào đây (hoặc kéo vào Cuphead Loading Transition)")]
    public UnityEditor.SceneAsset gameplayScene;
#endif
    [SerializeField, HideInInspector] private string gameplaySceneName = "MainGameplay";
    [SerializeField, HideInInspector] private string gameplayScenePath = "";

    [Header("2. Nhạc nền (BGM) màn hình Home (FMOD)")]
    public EventReference homeBgmEvent;
    [Range(0f, 1f)] public float homeBgmVolume = 1.0f;
    [Tooltip("Tự động nhân với mức âm lượng BGM đã lưu trong Settings")]
    public bool syncWithSavedBgmVolume = true;

    [Header("3. Chạm màn hình & Khóa ngang Mobile")]
    [Tooltip("Cho phép bấm/chạm bất kỳ vùng nào trên màn hình (trừ nút Pause/Settings) để vào game")]
    public bool tapAnywhereToStart = true;
    [Tooltip("Tự động khóa màn hình xoay ngang trên Android/iOS")]
    public bool forceLandscapeOrientation = true;
    public Button startButton;

    [Header("4. Bật màn hình Loading khi chuyển cảnh")]
    public bool useLoadingScreen = true;

    private bool isStarting = false;
    private float enterSceneUnscaledTime = 0f;
    private float unpauseCooldownTimer = 0f;
    private EventInstance homeBgmInstance;
    private readonly List<RaycastResult> uiRaycastResults = new List<RaycastResult>();

    public void SetFallbackGameplayTarget(string sceneName, string scenePath)
    {
        if (!string.IsNullOrEmpty(sceneName)) gameplaySceneName = sceneName;
        if (!string.IsNullOrEmpty(scenePath)) gameplayScenePath = scenePath;
    }

    public void OnBeforeSerialize()
    {
#if UNITY_EDITOR
        if (gameplayScene != null)
        {
            gameplaySceneName = gameplayScene.name;
            gameplayScenePath = UnityEditor.AssetDatabase.GetAssetPath(gameplayScene);
        }
#endif
    }

    public void OnAfterDeserialize() { }

#if UNITY_EDITOR
    void OnValidate()
    {
        if (gameplayScene != null)
        {
            gameplaySceneName = gameplayScene.name;
            gameplayScenePath = UnityEditor.AssetDatabase.GetAssetPath(gameplayScene);
            EnsureSceneInBuildSettings(gameplayScenePath);
        }
    }

    private static void EnsureSceneInBuildSettings(string scenePath)
    {
        if (string.IsNullOrEmpty(scenePath)) return;

        var scenes = new List<UnityEditor.EditorBuildSettingsScene>(UnityEditor.EditorBuildSettings.scenes);
        for (int i = 0; i < scenes.Count; i++)
        {
            if (scenes[i].path == scenePath)
            {
                if (!scenes[i].enabled)
                {
                    scenes[i].enabled = true;
                    UnityEditor.EditorBuildSettings.scenes = scenes.ToArray();
                }
                return;
            }
        }

        scenes.Add(new UnityEditor.EditorBuildSettingsScene(scenePath, true));
        UnityEditor.EditorBuildSettings.scenes = scenes.ToArray();
    }
#endif

    void Awake()
    {
        if (forceLandscapeOrientation)
        {
            ApplyLandscapeLock();
        }
    }

    void Start()
    {
        if (forceLandscapeOrientation)
        {
            ApplyLandscapeLock();
        }

        ResetInteractionState();
        StartHomeBGM();

        if (startButton != null)
        {
            startButton.onClick.RemoveListener(StartGame);
            startButton.onClick.AddListener(StartGame);
        }
    }

    public void ResetInteractionState()
    {
        isStarting = false;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;
        enterSceneUnscaledTime = Time.unscaledTime;
        unpauseCooldownTimer = 0f;
    }

    private void ApplyLandscapeLock()
    {
        Screen.autorotateToPortrait = false;
        Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = true;
        Screen.autorotateToLandscapeRight = true;
        Screen.orientation = ScreenOrientation.LandscapeLeft;
    }

    void Update()
    {
        if (isStarting) return;

        if (homeBgmInstance.isValid())
        {
            homeBgmInstance.setVolume(GetEffectiveHomeBgmVolume());
        }

        if (Time.timeScale <= 0.01f)
        {
            unpauseCooldownTimer = 0.15f;
            return;
        }

        if (unpauseCooldownTimer > 0f)
        {
            unpauseCooldownTimer -= Time.unscaledDeltaTime;
            return;
        }

        if (Time.unscaledTime - enterSceneUnscaledTime < 0.15f) return;

        if (CheckConfirmKeyPressed())
        {
            StartGame();
            return;
        }

        if (tapAnywhereToStart && CheckScreenTapOrClick())
        {
            StartGame();
        }
    }

    private bool CheckConfirmKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame))
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space))
        {
            return true;
        }
#endif
        return false;
    }

    private bool CheckScreenTapOrClick()
    {
#if ENABLE_INPUT_SYSTEM
        if (Touchscreen.current != null)
        {
            var touches = Touchscreen.current.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                TouchControl touch = touches[i];
                if (touch.press.wasPressedThisFrame)
                {
                    return !IsPointerOverPauseOrSettings(touch.position.ReadValue());
                }
            }
        }

        var activePointer = UnityEngine.InputSystem.Pointer.current;
        if (activePointer != null && activePointer.press.wasPressedThisFrame)
        {
            Vector2 pointerPos = activePointer.position.ReadValue();
            return !IsPointerOverPauseOrSettings(pointerPos);
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        for (int i = 0; i < Input.touchCount; i++)
        {
            UnityEngine.Touch t = Input.GetTouch(i);
            if (t.phase == UnityEngine.TouchPhase.Began)
            {
                return !IsPointerOverPauseOrSettings(t.position);
            }
        }

        if (Input.GetMouseButtonDown(0))
        {
            return !IsPointerOverPauseOrSettings(Input.mousePosition);
        }
#endif
        return false;
    }

    private void StartHomeBGM()
    {
        if (homeBgmEvent.IsNull) return;

        StopHomeBGM();
        homeBgmInstance = RuntimeManager.CreateInstance(homeBgmEvent);
        if (homeBgmInstance.isValid())
        {
            homeBgmInstance.setVolume(GetEffectiveHomeBgmVolume());
            homeBgmInstance.start();
        }
    }

    private void StopHomeBGM()
    {
        if (homeBgmInstance.isValid())
        {
            homeBgmInstance.stop(FMOD.Studio.STOP_MODE.IMMEDIATE);
            homeBgmInstance.release();
            homeBgmInstance = default;
        }
    }

    private float GetEffectiveHomeBgmVolume()
    {
        float savedMult = 1f;
        if (syncWithSavedBgmVolume)
        {
            if (PlayerPrefs.HasKey("BGMVolume")) savedMult = PlayerPrefs.GetFloat("BGMVolume", 1f);
            else if (PlayerPrefs.HasKey("BgmVolume")) savedMult = PlayerPrefs.GetFloat("BgmVolume", 1f);
            else if (PlayerPrefs.HasKey("UserBgmVolume")) savedMult = PlayerPrefs.GetFloat("UserBgmVolume", 1f);
            else if (PlayerPrefs.HasKey("MusicVolume")) savedMult = PlayerPrefs.GetFloat("MusicVolume", 1f);
        }
        return Mathf.Clamp01(homeBgmVolume * savedMult);
    }

    private bool IsPointerOverPauseOrSettings(Vector2 screenPosition)
    {
        if (EventSystem.current == null) return false;

        PointerEventData pointerData = new PointerEventData(EventSystem.current)
        {
            position = screenPosition
        };

        uiRaycastResults.Clear();
        EventSystem.current.RaycastAll(pointerData, uiRaycastResults);

        for (int i = 0; i < uiRaycastResults.Count; i++)
        {
            GameObject hitObj = uiRaycastResults[i].gameObject;
            if (hitObj == null || !hitObj.activeInHierarchy) continue;

            CanvasGroup cg = hitObj.GetComponentInParent<CanvasGroup>();
            if (cg != null && (!cg.blocksRaycasts || cg.alpha <= 0.05f))
                continue;

            Selectable interactive = hitObj.GetComponentInParent<Selectable>();
            if (interactive != null && interactive.IsActive() && interactive.IsInteractable())
            {
                string n = interactive.gameObject.name.ToLower();
                string rootName = interactive.transform.root.name.ToLower();
                if (rootName.Contains("cupheadsettings") ||
                    n.Contains("pause") || n.Contains("setting") || n.Contains("option") ||
                    n.Contains("quit") || n.Contains("exit") || n.Contains("audio") || n.Contains("sound"))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public void StartGame()
    {
        if (isStarting) return;
        isStarting = true;

        StopHomeBGM();
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
        AudioListener.pause = false;

        string targetToLoad = gameplaySceneName;
        string targetPath = gameplayScenePath;

        if (CupheadLoadingTransition.Instance != null)
        {
            if (!string.IsNullOrEmpty(CupheadLoadingTransition.Instance.ConfiguredGameplayScenePath))
            {
                targetPath = CupheadLoadingTransition.Instance.ConfiguredGameplayScenePath;
                targetToLoad = CupheadLoadingTransition.Instance.ConfiguredGameplaySceneName;
            }
            else if (string.IsNullOrEmpty(targetToLoad))
            {
                targetToLoad = CupheadLoadingTransition.Instance.ConfiguredGameplaySceneName;
            }
        }

        if (string.IsNullOrEmpty(targetToLoad))
        {
            targetToLoad = "MainGameplay";
        }

        Destroy(gameObject);

        if (useLoadingScreen)
        {
            CupheadLoadingTransition.LoadScene(targetToLoad, targetPath, true);
        }
        else
        {
            if (!string.IsNullOrEmpty(targetPath) && Application.CanStreamedLevelBeLoaded(targetPath))
                SceneManager.LoadScene(targetPath, LoadSceneMode.Single);
            else
                SceneManager.LoadScene(targetToLoad, LoadSceneMode.Single);
        }
    }

    void OnDestroy()
    {
        StopHomeBGM();
    }
}