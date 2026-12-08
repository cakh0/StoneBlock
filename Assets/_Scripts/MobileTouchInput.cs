using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using TMPro;

public class MobileTouchInput : MonoBehaviour
{
    public enum TouchSplitMode
    {
        LeftAir_RightGround, // Chạm nửa trái = Air (F), nửa phải = Ground (J)
        TopAir_BottomGround  // Chạm nửa trên = Air (F), nửa dưới = Ground (J)
    }

    public static MobileTouchInput Instance { get; private set; }

    public static bool AirPressedThisFrame { get; private set; }
    public static bool GroundPressedThisFrame { get; private set; }
    public static bool AirHeld { get; private set; }
    public static bool GroundHeld { get; private set; }

    [Header("Chế độ chia 2 nửa màn hình Mobile")]
    public TouchSplitMode splitMode = TouchSplitMode.LeftAir_RightGround;
    [Tooltip("Cho phép click chuột trái vào nửa trái/phải cửa sổ Game trong Unity Editor để test")]
    public bool testTouchWithMouseInEditor = true;

    [Header("Đường chia & hướng dẫn 2 nửa màn hình lúc vào trận")]
    public bool showZoneGuideOnStart = true;
    [Range(0.5f, 4f)] public float guideDuration = 2.0f;

    private int lastProcessedFrame = -1;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        if (showZoneGuideOnStart)
        {
            StartCoroutine(ShowTemporaryMobileZoneGuide());
        }
    }

    void Update()
    {
        ProcessTouchInputsIfNeeded();
    }

    public static bool GetLaneDown(bool isAirLane)
    {
        if (Instance != null)
        {
            Instance.ProcessTouchInputsIfNeeded();
        }
        return isAirLane ? AirPressedThisFrame : GroundPressedThisFrame;
    }

    public static bool GetLaneHeld(bool isAirLane)
    {
        if (Instance != null)
        {
            Instance.ProcessTouchInputsIfNeeded();
        }
        return isAirLane ? AirHeld : GroundHeld;
    }

    private void ProcessTouchInputsIfNeeded()
    {
        if (lastProcessedFrame == Time.frameCount) return;
        lastProcessedFrame = Time.frameCount;

        AirPressedThisFrame = false;
        GroundPressedThisFrame = false;
        AirHeld = false;
        GroundHeld = false;

        if (Time.timeScale <= 0.001f) return;

        bool handledByNewInput = false;

        // 1. Đọc đa điểm chạm 2 nửa màn hình qua New Input System Touchscreen
        if (Touchscreen.current != null)
        {
            var touches = Touchscreen.current.touches;
            if (touches.Count > 0)
            {
                handledByNewInput = true;
                for (int i = 0; i < touches.Count; i++)
                {
                    TouchControl tc = touches[i];
                    int fingerId = tc.touchId.ReadValue();
                    if (IsPointerOverUI(fingerId)) continue;

                    bool pressed = tc.press.wasPressedThisFrame;
                    bool isDown = tc.press.isPressed;
                    if (!pressed && !isDown) continue;

                    Vector2 pos = tc.position.ReadValue();
                    RegisterHalfScreenTouch(pos, pressed, isDown);
                }
            }
        }

        // 2. Fallback Legacy Input.touches (ghi rõ UnityEngine.TouchPhase để tránh trùng namespace)
        if (!handledByNewInput && Input.touchCount > 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                UnityEngine.Touch t = Input.GetTouch(i);
                if (IsPointerOverUI(t.fingerId)) continue;

                bool pressed = (t.phase == UnityEngine.TouchPhase.Began);
                bool isDown = (t.phase == UnityEngine.TouchPhase.Began ||
                               t.phase == UnityEngine.TouchPhase.Moved ||
                               t.phase == UnityEngine.TouchPhase.Stationary);
                if (!pressed && !isDown) continue;

                RegisterHalfScreenTouch(t.position, pressed, isDown);
            }
        }

#if UNITY_EDITOR
        // 3. Test click chuột vào nửa trái / nửa phải màn hình Game trong Unity Editor
        if (testTouchWithMouseInEditor && Input.touchCount == 0)
        {
            if (!IsPointerOverUI(-1))
            {
                bool mouseDown = Input.GetMouseButtonDown(0);
                bool mouseHeld = Input.GetMouseButton(0);
                if (mouseDown || mouseHeld)
                {
                    RegisterHalfScreenTouch(Input.mousePosition, mouseDown, mouseHeld);
                }
            }
        }
#endif
    }

    private void RegisterHalfScreenTouch(Vector2 screenPos, bool isDownThisFrame, bool isHeld)
    {
        bool isAirZone = (splitMode == TouchSplitMode.LeftAir_RightGround)
            ? (screenPos.x < Screen.width * 0.5f)
            : (screenPos.y >= Screen.height * 0.5f);

        if (isAirZone)
        {
            if (isDownThisFrame) AirPressedThisFrame = true;
            if (isHeld) AirHeld = true;
        }
        else
        {
            if (isDownThisFrame) GroundPressedThisFrame = true;
            if (isHeld) GroundHeld = true;
        }
    }

    private bool IsPointerOverUI(int fingerId)
    {
        if (EventSystem.current == null) return false;
        return EventSystem.current.IsPointerOverGameObject(fingerId) ||
               EventSystem.current.IsPointerOverGameObject();
    }

    private IEnumerator ShowTemporaryMobileZoneGuide()
    {
        GameObject guideCanvasObj = new GameObject("MobileTouchGuideCanvas");
        Canvas c = guideCanvasObj.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 40;

        CanvasGroup cg = guideCanvasObj.AddComponent<CanvasGroup>();
        cg.alpha = 0.85f;
        cg.interactable = false;
        cg.blocksRaycasts = false;

        GameObject lineObj = new GameObject("CenterDividerLine");
        lineObj.transform.SetParent(guideCanvasObj.transform, false);
        RectTransform lineRect = lineObj.AddComponent<RectTransform>();

        if (splitMode == TouchSplitMode.LeftAir_RightGround)
        {
            lineRect.anchorMin = new Vector2(0.5f, 0f);
            lineRect.anchorMax = new Vector2(0.5f, 1f);
            lineRect.sizeDelta = new Vector2(3f, 0f);

            CreateZoneHintText(guideCanvasObj.transform, "TAP LEFT\nAIR ATTACK", new Vector2(0.25f, 0.5f));
            CreateZoneHintText(guideCanvasObj.transform, "TAP RIGHT\nGROUND ATTACK", new Vector2(0.75f, 0.5f));
        }
        else
        {
            lineRect.anchorMin = new Vector2(0f, 0.5f);
            lineRect.anchorMax = new Vector2(1f, 0.5f);
            lineRect.sizeDelta = new Vector2(0f, 3f);

            CreateZoneHintText(guideCanvasObj.transform, "TAP TOP: AIR ATTACK", new Vector2(0.5f, 0.72f));
            CreateZoneHintText(guideCanvasObj.transform, "TAP BOTTOM: GROUND ATTACK", new Vector2(0.5f, 0.28f));
        }

        Image lineImg = lineObj.AddComponent<Image>();
        lineImg.color = new Color(1f, 0.85f, 0.3f, 0.45f);
        lineImg.raycastTarget = false;

        yield return new WaitForSeconds(guideDuration);

        float fadeTime = 0.45f;
        float elapsed = 0f;
        while (elapsed < fadeTime)
        {
            elapsed += Time.deltaTime;
            cg.alpha = Mathf.Lerp(0.85f, 0f, elapsed / fadeTime);
            yield return null;
        }

        Destroy(guideCanvasObj);
    }

    private void CreateZoneHintText(Transform parent, string label, Vector2 anchorPos)
    {
        GameObject obj = new GameObject(label.Replace("\n", "_"));
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = anchorPos;
        rect.anchorMax = anchorPos;
        rect.sizeDelta = new Vector2(540f, 110f);

        TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
        tmp.text = label;
        tmp.fontSize = 30f;
        tmp.fontStyle = FontStyles.Bold | FontStyles.Italic;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(1f, 0.92f, 0.65f, 0.85f);
        tmp.raycastTarget = false;
    }
}